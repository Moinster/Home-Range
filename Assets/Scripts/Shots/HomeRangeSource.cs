using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HomeRange.Flight;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>
    /// Takes shots from the Home Range web app when that is running on this PC (start.bat): it then receives the SkyTrak and the R10 and saves everything.
    /// Without it the game does all that itself, see OwnSource.
    /// </summary>
    public class HomeRangeSource : IShotSource, IRangeStore
    {
        readonly string host;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>();
        readonly SemaphoreSlim sending = new SemaphoreSlim(1, 1);
        ClientWebSocket socket;
        readonly SemaphoreSlim calling = new SemaphoreSlim(1, 1);
        readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        List<string> devices = new List<string>(); List<Shot> shots = new List<Shot>(); List<Session> sessions = new List<Session>();
        string mode = "range", tag; double[] target; bool wantsMode, portBusy; DateTime windowStart; int resent;

        bool tried;
        public string SetupUrl => $"http://{host}/";
        public bool Connected { get; private set; }
        public string Club { get; private set; } = "DR"; public string ClubId { get; private set; } = "DR";
        public string Ball { get; private set; } = "Range ball";
        public string SessionId { get; private set; } = "";
        public string[] Addresses { get; private set; } = new string[0];
        GolfSettings settings = new GolfSettings(null); public GolfSettings Settings { get => settings; private set { settings = value; MyBag.Use(value.Clubs, shots); if (!MyBag.InBag(ClubId) && Club != "PT") ClubId = MyBag.Any(Club); } }
        public IReadOnlyList<Shot> Shots => shots;
        public IReadOnlyList<Session> Sessions => sessions;
        public string Status => !Connected ? (tried ? "Home Range app not running (start.bat)" : "Connecting…") : portBusy ? "Port 921 is busy: close GSPro" : devices.Count == 0 ? "Waiting for LM connector or R10" : string.Join("  +  ", devices);
        public event Action<Shot> ShotReceived;
        public event Action<Shot, bool> ShotUpdated;
        public event Action Changed, DataChanged;
        public event Action<string> Failed;

        public HomeRangeSource(string host = "127.0.0.1:3000") { this.host = host; _ = Task.Run(Loop); }

        async Task Loop()
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    using (var ws = new ClientWebSocket())
                    {
                        await ws.ConnectAsync(new Uri($"ws://{host}/ws"), stop.Token);
                        socket = ws;
                        await Bootstrap();
                        await Receive(ws);
                    }
                }
                catch (Exception) when (!stop.IsCancellationRequested) { }
                catch (OperationCanceledException) { return; }
                socket = null;
                main.Enqueue(() => { bool first = !tried; tried = true; if (!Connected && !first) return; Connected = false; devices.Clear(); Changed?.Invoke(); });
                try { await Task.Delay(2000, stop.Token); } catch (OperationCanceledException) { return; }
            }
        }

        async Task Receive(ClientWebSocket ws)
        {
            var chunk = new byte[16384];
            while (ws.State == WebSocketState.Open)
            {
                using (var ms = new MemoryStream())
                {
                    WebSocketReceiveResult r;
                    do { r = await ws.ReceiveAsync(new ArraySegment<byte>(chunk), stop.Token); if (r.MessageType == WebSocketMessageType.Close) return; ms.Write(chunk, 0, r.Count); } while (!r.EndOfMessage);
                    JObject msg;
                    try { msg = JObject.Parse(Encoding.UTF8.GetString(ms.ToArray())); } catch (Newtonsoft.Json.JsonException) { continue; }
                    main.Enqueue(() => Handle(msg));
                }
            }
        }

        void Handle(JObject msg)
        {
            switch ((string)msg["type"])
            {
                case "shot": { var s = Parse(msg["shot"]); Put(s); DataChanged?.Invoke(); ShotReceived?.Invoke(s); break; }
                case "shotUpdated": { var s = Parse(msg["shot"]); Put(s); DataChanged?.Invoke(); ShotUpdated?.Invoke(s, (bool?)msg["replay"] ?? false); break; }
                case "shotDeleted": shots.RemoveAll(x => x.Id == (string)msg["id"]); DataChanged?.Invoke(); break;
                case "sessions": ApplySessions(msg["sessions"]); DataChanged?.Invoke(); break;
                case "reload": _ = Task.Run(async () => { try { await Bootstrap(); } catch (Exception e) { Fail(e); } }); break;
                case "state": { string old = SessionId; ApplyState(msg["state"]); Changed?.Invoke(); if (SessionId != old) DataChanged?.Invoke(); break; }
                case "settings": Settings = new GolfSettings(msg["settings"] as JObject); Changed?.Invoke(); break;
                case "connectors": ApplyDevices(msg["list"]); Changed?.Invoke(); break;
            }
        }
        void Put(Shot s) { MyBag.Meet(s); int i = shots.FindIndex(x => x.Id == s.Id); if (i >= 0) shots[i] = s; else shots.Add(s); }

        async Task Bootstrap()
        {
            var boot = JObject.Parse(await http.GetStringAsync($"http://{host}/api/bootstrap"));
            var saved = (boot["shots"] as JArray ?? new JArray()).Select(Parse).ToList();
            main.Enqueue(() =>
            {
                Connected = true; Settings = new GolfSettings(boot["settings"] as JObject); Addresses = (boot["ips"] as JArray ?? new JArray()).Select(x => (string)x).ToArray();
                saved.AddRange(shots.Where(x => x.IsDemo)); shots = saved; MyBag.Use(settings.Clubs, shots); ApplySessions(boot["sessions"]); ApplyState(boot["state"], true); ApplyDevices(boot["connectors"]); Changed?.Invoke(); DataChanged?.Invoke();
            });
        }

        void ApplyState(JToken s, bool first = false)
        {
            if (s == null) return;
            string club = (string)s["club"]; if (club != null && club != Club) { Club = club; ClubId = MyBag.Any(club); } Ball = (string)s["ball"] ?? Ball; SessionId = (string)s["sessionId"] ?? SessionId; portBusy = (string)s["ocStatus"] == "port-busy";
            // An open browser tab also sets the practice mode (it goes back to "range" each time it loads, and picks its own target pins).
            // The mode shown here is the one being played, so put it back. Limited, so two programs can never argue endlessly.
            if (!wantsMode) return;
            var t = s["target"] as JObject; bool same = (string)s["mode"] == mode && (string)s["tag"] == tag && (mode != "target" || t != null && target != null && (double?)t["x"] == target[0] && (double?)t["z"] == target[1]);
            if (same) return; var now = DateTime.UtcNow; if (first || now - windowStart > TimeSpan.FromSeconds(10)) { windowStart = now; resent = 0; }
            if (resent++ < 4) SendMode();
        }
        void ApplySessions(JToken list) => sessions = (list as JArray ?? new JArray()).Select(s => new Session { Id = (string)s["id"], Name = (string)s["name"] ?? "Session", Note = (string)s["note"] ?? "", StartedAt = (long?)s["startedAt"] ?? 0 }).ToList();
        void ApplyDevices(JToken list)
        {
            devices = (list as JArray ?? new JArray()).Select(d =>
            {
                string id = (string)d["deviceId"] ?? "Connector", low = id.ToLowerInvariant();
                string name = low.Contains("test") ? Named.Device(id) : low.Contains("r10") || low.Contains("garmin") || low.Contains("approach") ? "Garmin R10" : "LM connector";   // same rule the web app uses
                return name + ((bool?)d["ready"] == false ? " (not ready)" : "") + (d["battery"] != null && d["battery"].Type != JTokenType.Null ? $" {d["battery"]}%" : "");
            }).Distinct().ToList();
        }

        static Reading Fill(Reading o, JToken s)
        {
            JToken d = s["data"], c = s["clubData"], r = s["result"]; double N(JToken t) => (double?)t ?? 0;
            o.Device = (string)s["device"];
            o.Launch = new LaunchData { BallSpeedMph = N(d?["speed"]), LaunchDeg = N(d?["vla"]), DirectionDeg = N(d?["hla"]), SpinRpm = N(d?["totalSpin"]), SpinAxisDeg = N(d?["spinAxis"]) };
            o.Carry = N(r?["carry"]); o.Total = N(r?["total"]); o.Offline = N(r?["offline"]); o.ApexFt = N(r?["apex"]); o.Descent = N(r?["descent"]); o.Smash = (double?)r?["smash"]; o.FaceToPath = (double?)r?["faceToPath"];
            o.ClubSpeed = (double?)c?["speed"]; o.Attack = (double?)c?["aoa"]; o.Path = (double?)c?["path"]; o.Face = (double?)c?["face"]; o.ImpactH = (double?)c?["impactH"]; o.ImpactV = (double?)c?["impactV"]; return o;
        }
        public static Shot Parse(JToken s)
        {
            JToken r = s["result"], src = s["sources"], t = s["target"], fb = src is JObject ? src["clubFallback"] : null;
            var o = new Shot
            {
                Id = (string)s["id"], Club = (string)s["club"], ClubId = (string)s["clubId"], Ts = (long?)s["ts"] ?? 0, SessionId = (string)s["sessionId"], Ball = (string)s["ball"], Mode = (string)s["mode"] ?? "range", Tag = (string)s["tag"], Excluded = (bool?)s["excluded"] ?? false,
                BallFrom = src is JObject ? (string)src["ball"] : null, ClubFrom = src is JObject ? (string)src["club"] : null, Scale = (double?)r?["scale"] ?? 1, RestDown = (double?)r?["restX"] ?? 0, RestRight = (double?)r?["restZ"] ?? 0,
                Target = t is JObject ? new[] { (double)t["x"], (double?)t["z"] ?? 0 } : null,
            };
            Fill(o, s);
            if (fb is JObject) { o.FallbackFrom = (string)fb["from"]; o.FallbackFields = (fb["fields"] as JArray ?? new JArray()).Select(x => (string)x).ToArray(); }
            if (s["readings"] is JObject rs) foreach (var p in rs.Properties()) { var x = Fill(new Reading(), p.Value); x.Device = x.Device ?? p.Name; o.Readings.Add(x); }
            return o;
        }

        // The web app only knows kinds of club, so with it two clubs of one kind can't be told apart
        public void SelectClub(string id) { if (MyBag.Find(id) == null) id = MyBag.Any(id); ClubId = id; Club = MyBag.TypeOf(id); MyBag.Picked(id); Changed?.Invoke(); Send(new JObject { ["club"] = Club }); }
        public void SelectBall(string ball) { Ball = ball; Changed?.Invoke(); Send(new JObject { ["ball"] = ball }); }
        public void SetMode(string mode, string tag, double[] target) { this.mode = mode; this.tag = tag; this.target = target; wantsMode = true; SendMode(); }
        void SendMode() => Send(new JObject { ["mode"] = mode, ["tag"] = tag, ["target"] = target == null ? null : new JObject { ["x"] = target[0], ["z"] = target[1] } });
        void Send(JObject patch)
        {
            var ws = socket; if (ws == null || !Connected) return;
            var bytes = Encoding.UTF8.GetBytes(new JObject { ["type"] = "setState", ["patch"] = patch }.ToString(Newtonsoft.Json.Formatting.None));
            _ = Task.Run(async () =>
            {
                await sending.WaitAsync();
                try { await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, stop.Token); } catch (Exception) { } finally { sending.Release(); }
            });
        }

        public void AddDemo(Shot s) { shots.Add(s); DataChanged?.Invoke(); }
        public void ClearDemos() { if (shots.RemoveAll(s => s.IsDemo) > 0) DataChanged?.Invoke(); }
        public void NewSession(string name) => Call("POST", "/api/sessions", new JObject { ["name"] = name });
        public void EditSession(string id, string key, string value) => Call("PATCH", "/api/sessions/" + id, new JObject { [key] = value });
        public void DeleteSession(string id) => Call("DELETE", "/api/sessions/" + id);
        public void EditShot(string id, string key, JToken value) => Call("PATCH", "/api/shots/" + id, new JObject { [key] = value });
        public void DeleteShot(string id) => Call("DELETE", "/api/shots/" + id);
        public void PutOnClub(ICollection<string> ids, string club) { if (club != MyBag.TypeOf(club)) { Failed?.Invoke("The web app can't keep that. Close start.bat, and the game can."); return; } foreach (var id in ids) EditShot(id, "club", club); }
        public void SaveSettings(JObject values) => Call("PUT", "/api/settings", values);
        public void SaveSetting(string key, JToken value) => Call("PUT", "/api/settings", new JObject { [key] = value });
        public void SendTestPair() => Call("POST", "/api/test-shot", new JObject { ["club"] = Club, ["paired"] = true });
        public void ExportCsv(string file, Action done) => _ = Task.Run(async () =>
        {
            try { var text = await http.GetStringAsync($"http://{host}/api/export.csv"); Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, text, new UTF8Encoding(true)); main.Enqueue(done); }
            catch (Exception e) { Fail(e); }
        });
        void Fail(Exception e) => main.Enqueue(() => Failed?.Invoke(e is HttpRequestException || e is TaskCanceledException ? "The Home Range app didn't answer, so that wasn't saved." : e.Message));
        // One at a time and in order, so two quick edits can't overtake each other. The web app then tells every screen what changed.
        void Call(string method, string path, JObject body = null) => _ = Task.Run(async () =>
        {
            await calling.WaitAsync();
            try
            {
                using (var m = new HttpRequestMessage(new HttpMethod(method), $"http://{host}{path}"))
                {
                    if (body != null) m.Content = new StringContent(body.ToString(Newtonsoft.Json.Formatting.None), Encoding.UTF8, "application/json");
                    using (var r = await http.SendAsync(m, stop.Token)) r.EnsureSuccessStatusCode();
                }
            }
            catch (Exception e) { if (!stop.IsCancellationRequested) Fail(e); }
            finally { calling.Release(); }
        });

        public void Tick() { while (main.TryDequeue(out var a)) a(); }
        public void Dispose() { stop.Cancel(); }
    }
}
