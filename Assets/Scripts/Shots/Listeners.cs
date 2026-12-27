using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>A small server that takes JSON objects from programs on this PC or the home network. Keeps trying while another program has its port.</summary>
    public abstract class Listener : IDisposable
    {
        protected class Client
        {
            public TcpClient Tcp; public string From, Id; public bool? Ready; public DateTime Since = DateTime.UtcNow; readonly Queue<string> waiting = new Queue<string>(); bool sending;
            /// <summary>One message at a time with a gap, so a connector never reads two at once.</summary>
            public void Send(JObject o, int gap)
            {
                lock (waiting) { waiting.Enqueue(o.ToString(Formatting.None)); if (sending) return; sending = true; }
                Task.Run(async () =>
                {
                    while (true)
                    {
                        string t; lock (waiting) { if (waiting.Count == 0) { sending = false; return; } t = waiting.Dequeue(); }
                        try { var b = Encoding.UTF8.GetBytes(t); await Tcp.GetStream().WriteAsync(b, 0, b.Length); } catch (Exception) { }
                        if (gap > 0) await Task.Delay(gap);
                    }
                });
            }
        }
        protected readonly List<Client> clients = new List<Client>(); readonly int port; readonly CancellationTokenSource stop = new CancellationTokenSource(); TcpListener tcp; volatile bool busy;
        protected readonly Action<string> log; public Action Changed; public Action<JObject, long> Shot;
        public bool Busy => busy; public int Port => port;
        protected Listener(int port, Action<string> log) { this.port = port; this.log = log; }
        public void Start() => _ = Task.Run(Listen);

        async Task Listen()
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    var l = new TcpListener(IPAddress.Any, port) { ExclusiveAddressUse = true }; l.Start(); tcp = l; if (busy) { busy = false; Changed?.Invoke(); }
                    log($"listening on port {port}"); while (!stop.IsCancellationRequested) { var c = await l.AcceptTcpClientAsync(); _ = Task.Run(() => Serve(c)); }
                }
                catch (Exception e)
                {
                    try { tcp?.Stop(); } catch (Exception) { } tcp = null; if (stop.IsCancellationRequested) return;
                    if (e is SocketException s && (s.SocketErrorCode == SocketError.AddressAlreadyInUse || s.SocketErrorCode == SocketError.AccessDenied) && !busy) { busy = true; log($"port {port} is taken by another program"); Changed?.Invoke(); }
                }
                try { await Task.Delay(3000, stop.Token); } catch (OperationCanceledException) { return; }
            }
        }
        async Task Serve(TcpClient tcp)
        {
            var c = new Client { Tcp = tcp }; try { tcp.NoDelay = true; c.From = tcp.Client.RemoteEndPoint.ToString(); lock (clients) clients.Add(c); log($"{c.From} connected"); Joined(c); Changed?.Invoke(); } catch (Exception) { tcp.Close(); return; }
            var split = new Splitter(); var bytes = new byte[8192]; var chars = new char[8192]; var utf = new UTF8Encoding(false).GetDecoder();
            try
            {
                var s = tcp.GetStream(); int n;
                while ((n = await s.ReadAsync(bytes, 0, bytes.Length, stop.Token)) > 0)
                    foreach (var text in split.Add(new string(chars, 0, utf.GetChars(bytes, 0, n, chars, 0))))
                    {
                        JObject m; try { m = JObject.Parse(text); } catch (JsonException) { log($"{c.From} sent something unreadable: {(text.Length > 200 ? text.Substring(0, 200) : text)}"); continue; }
                        try { Got(c, m); } catch (Exception e) { log($"{c.From}: {e.Message}"); }
                    }
            }
            catch (Exception) { }
            lock (clients) clients.Remove(c); Left(c); tcp.Close(); log($"{c.Id ?? c.From} disconnected"); Changed?.Invoke();
        }
        protected virtual void Joined(Client c) { } protected virtual void Left(Client c) { } protected abstract void Got(Client c, JObject m);
        protected bool Here(Client c) { lock (clients) return clients.Contains(c); }
        public void Dispose() { stop.Cancel(); try { tcp?.Stop(); } catch (Exception) { } lock (clients) foreach (var c in clients) c.Tcp.Close(); }

        /// <summary>Whole JSON objects out of a stream that may split or join them.</summary>
        public class Splitter
        {
            readonly StringBuilder b = new StringBuilder(); int depth; bool text, escape;
            public List<string> Add(string s)
            {
                var got = new List<string>();
                foreach (char c in s)
                {
                    if (depth == 0 && c != '{') continue; b.Append(c);
                    if (text) { if (escape) escape = false; else if (c == '\\') escape = true; else if (c == '"') text = false; }
                    else if (c == '"') text = true; else if (c == '{') depth++; else if (c == '}' && --depth == 0) { got.Add(b.ToString()); b.Clear(); }
                    if (b.Length > 1000000) { b.Clear(); depth = 0; text = escape = false; }
                }
                return got;
            }
        }
    }

    /// <summary>What GSPro's Open Connect API does: connectors for launch monitors send their shots here and hear which club is picked.</summary>
    public class OpenConnect : Listener
    {
        JObject player = new JObject { ["Handed"] = "RH", ["Club"] = "DR" }; readonly Dictionary<Client, string> last = new Dictionary<Client, string>();
        /// <summary>The network address of a program that connected. Used to find out which program on this PC it is.</summary>
        public Action<string> Came;
        public OpenConnect(int port, Action<string> log) : base(port, log) { }
        JObject Player() { lock (last) return new JObject { ["Code"] = 201, ["Message"] = "GSPro Player Information", ["Player"] = player.DeepClone() }; }
        public void SetPlayer(string handed, string club) { lock (last) player = new JObject { ["Handed"] = handed, ["Club"] = club }; lock (clients) foreach (var c in clients) Tell(c, Player()); }
        void Tell(Client c, JObject o) { log($"to {c.From}: {o.ToString(Formatting.None)}"); c.Send(o, 150); }
        protected override void Joined(Client c) { Task.Delay(1500).ContinueWith(_ => { if (Here(c)) Tell(c, Player()); }); }       // the club, once it has settled in
        protected override void Left(Client c) { lock (last) last.Remove(c); }
        protected override void Got(Client c, JObject m)
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); string text = m.ToString(Formatting.None); bool same; lock (last) { same = last.TryGetValue(c, out var before) && before == text; last[c] = text; } if (!same) log($"from {c.From}: {text}");       // connectors repeat themselves every few seconds
            bool known = c.Id != null; bool? was = c.Ready; if (m["DeviceID"] != null && (string)m["DeviceID"] != "") c.Id = (string)m["DeviceID"]; var o = m["ShotDataOptions"] as JObject ?? new JObject(); bool Is(string k) => o[k] != null && o[k].Type == JTokenType.Boolean && (bool)o[k];
            if (o["LaunchMonitorIsReady"] != null) c.Ready = Is("LaunchMonitorIsReady"); if (!known && c.Id != null) Came?.Invoke(c.From);
            if (!Is("IsHeartBeat") && (Is("ContainsBallData") || Is("ContainsClubData")) && m["BallData"] is JObject) { Tell(c, new JObject { ["Code"] = 200, ["Message"] = "Shot received successfully" }); Shot?.Invoke(m, now); }
            if (!known || was != c.Ready) Changed?.Invoke();
        }
        public List<(string id, bool? ready)> List() { lock (clients) return clients.Select(c => (c.Id ?? "Connector", c.Ready)).ToList(); }
    }

    /// <summary>Takes R10 shots from the Garmin Golf app on a phone, which can send them to "E6 Connect" on this PC.
    /// Message flow and data mapping follow gsp-r10-adapter (MIT, Copyright (c) 2022 mholow).</summary>
    public class GarminGolf : Listener
    {
        class State { public JObject Ball, Club; public bool Answered = true; public Timer Ping; }
        readonly Dictionary<Client, State> states = new Dictionary<Client, State>(); int shotNo;
        public GarminGolf(int port, Action<string> log) : base(port, log) { }
        static JObject Command(string sub) => new JObject { ["Type"] = "SimCommand", ["SubType"] = sub };
        protected override void Joined(Client c) { var s = new State(); lock (states) states[c] = s; s.Ping = new Timer(_ => { if (s.Answered) { s.Answered = false; c.Send(Command("Ping"), 0); } }, null, 10000, 10000); }
        protected override void Left(Client c) { lock (states) if (states.TryGetValue(c, out var s)) { s.Ping.Dispose(); states.Remove(c); } }
        protected override void Got(Client c, JObject m)
        {
            State s; lock (states) s = states[c]; string type = (string)m["Type"]; void Ok(string t) => c.Send(new JObject { ["Details"] = "Success.", ["SubType"] = t, ["Type"] = "ACK" }, 0); if (type != "Pong") log($"from the Garmin Golf app: {m.ToString(Formatting.None)}");
            switch (type)
            {
                case "Handshake": c.Send(new JObject { ["Type"] = "Handshake", ["Challenge"] = "", ["E6Version"] = "", ["ProtocolVersion"] = "", ["RequiredProtocolVersion"] = "" }, 0); break;
                case "Challenge": s.Answered = true; c.Send(new JObject { ["Type"] = "Authentication", ["Success"] = "true" }, 0); break;
                case "Pong": s.Answered = true; break;
                case "SetBallData": s.Ball = m["BallData"] as JObject; Ok("SetBallData"); break;
                case "SetClubData": s.Club = m["ClubData"] as JObject; Ok("SetClubData"); break;
                case "SendShot":
                    Ok("SendShot"); var ball = s.Ball; var club = s.Club; var shot = Convert(ball, club); if (shot != null) Shot?.Invoke(shot, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()); c.Send(Command("Disarm"), 0);
                    Task.Run(async () =>
                    {
                        await Task.Delay(500); var done = Command("ShotComplete"); done["Details"] = new JObject { ["Apex"] = 0, ["BallData"] = ball, ["BallInHole"] = false, ["BallLocation"] = "Fairway", ["CarryDeviationAngle"] = 0, ["TotalDeviationAngle"] = 0, ["CarryDeviationFeet"] = 0, ["TotalDeviationFeet"] = 0, ["CarryDistance"] = 0, ["TotalDistance"] = 0, ["ClubData"] = club, ["DistanceToPin"] = 0 };
                        c.Send(done, 0); s.Ball = s.Club = null; await Task.Delay(500); c.Send(Command("Arm"), 0);
                    });
                    break;
                case "Disconnect": c.Tcp.Close(); break;
                default: Ok(type ?? "Unknown"); break;
            }
        }
        JObject Convert(JObject b, JObject c)
        {
            double N(JObject o, string k) => ShotMaker.Num(o?[k]) ?? 0; double speed = N(b, "BallSpeed"); if (!(speed > 0)) return null; double axis = N(b, "SpinAxis"), spin = N(b, "TotalSpin"), rad = axis * Math.PI / 180;
            var m = new JObject
            {
                ["DeviceID"] = "Garmin R10 (E6)", ["Units"] = "Yards", ["ShotNumber"] = Interlocked.Increment(ref shotNo), ["APIversion"] = "1",
                ["BallData"] = new JObject { ["Speed"] = speed, ["VLA"] = b["LaunchAngle"], ["HLA"] = b["LaunchDirection"], ["TotalSpin"] = spin, ["SpinAxis"] = -(axis < 90 ? axis : axis - 360), ["SideSpin"] = -spin * Math.Sin(rad), ["BackSpin"] = spin * Math.Cos(rad) },
                ["ShotDataOptions"] = new JObject { ["ContainsBallData"] = true, ["ContainsClubData"] = c != null },
            };
            if (c != null) m["ClubData"] = new JObject { ["Speed"] = c["ClubHeadSpeed"], ["Path"] = c["ClubAnglePath"], ["FaceToTarget"] = c["ClubAngleFace"] }; return m;
        }
        public int Count { get { lock (clients) return clients.Count; } }
    }
}
