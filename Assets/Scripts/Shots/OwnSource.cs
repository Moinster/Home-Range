using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using HomeRange.Flight;
using Newtonsoft.Json.Linq;

namespace HomeRange.Shots
{
    /// <summary>What to use and where. Folders and ports can be changed for tests.</summary>
    public class OwnSetup
    {
        public string Folder;                  // shots, sessions, settings
        public string Log;                     // connections.log, or null
        public string Backups;                 // a folder for daily copies, or null
        public string R10, R10Arguments;       // the Bluetooth helper
        public int? OpenConnectPort, GolfAppPort; public int GuardPort = 3000;      // 0 = none
        public Func<bool> AutoR10 = () => false;
    }

    /// <summary>
    /// The game's own launch monitor link: it receives the SkyTrak's shots (GSPro Open Connect) and the R10's (Bluetooth, or the Garmin Golf app),
    /// joins two readings of one swing, and keeps the history. This is everything the web app's server and browser tab did.
    /// There is one for as long as the game runs. Opening a course starts the scene again, but the launch monitors stay connected and a shot hit meanwhile waits.
    /// </summary>
    public class OwnSource : IShotSource, IRangeStore
    {
        static OwnSource one;
        readonly OwnSetup setup; readonly ShotFiles files; readonly OpenConnect open; GarminGolf golf; public readonly R10Link R10; TcpListener guard;
        readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>(); readonly List<string> lines = new List<string>(); readonly object logGate = new object();
        List<Shot> shots; List<Session> sessions; JObject next;      // next: a session that gets written with its first shot
        string mode = "range", tag; double[] target; int testNo = 1; readonly Dictionary<string, long> recent = new Dictionary<string, long>(); string problem; long problemAt;

        public string SetupUrl => null; public bool Connected => true;
        public string Club { get; private set; } public string ClubId { get; private set; } public string Ball { get; private set; } public string SessionId { get; private set; } public string[] Addresses { get; private set; } = new string[0]; public GolfSettings Settings { get; private set; }
        public IReadOnlyList<Shot> Shots => shots; public IReadOnlyList<Session> Sessions => sessions; public string Folder => files.Folder; public bool Unsaved => files.Waiting > 0;
        public event Action<Shot> ShotReceived; public event Action<Shot, bool> ShotUpdated; public event Action Changed, DataChanged; public event Action<string> Failed;
        /// <summary>A program on this PC started sending shots: its path.</summary>
        public event Action<string> ConnectorSeen;

        public static OwnSource Open(Func<OwnSetup> setup)
        {
            if (one == null) one = new OwnSource(setup()); one.ShotReceived = null; one.ShotUpdated = null; one.Changed = null; one.DataChanged = null; one.Failed = null; one.ConnectorSeen = null; one.shots.RemoveAll(s => s.IsDemo); return one;
        }
        public static bool IsOpen => one != null;
        public static void Shut() { one?.Close(); one = null; }

        OwnSource(OwnSetup s)
        {
            setup = s; Log("---- started, shots in " + s.Folder); if (s.Backups != null) ShotFiles.Backup(s.Folder, s.Backups, Log); files = new ShotFiles(s.Folder, Log); files.Reloaded = () => { TakeAll(); fresh = true; }; TakeAll();
            ClubId = Settings.Bag[0]; Club = MyBag.TypeOf(ClubId); Ball = Settings.Balls[0]; Pick(); void Redraw() => main.Enqueue(() => Changed?.Invoke());
            open = new OpenConnect(s.OpenConnectPort ?? Settings.OpenConnectPort, Log) { Changed = Redraw, Shot = (m, ts) => main.Enqueue(() => Take(m, ts)), Came = from => { string exe = null; try { exe = Connector.Program(from); } catch (Exception e) { Log("which program: " + e.Message); } if (exe != null) { Log("that is " + exe); main.Enqueue(() => ConnectorSeen?.Invoke(exe)); } } };
            Tell(Settings.Handed); open.Start(); Golf();
            R10 = new R10Link(s.R10, s.R10Arguments, Log) { Changed = Redraw, Shot = (m, ts) => main.Enqueue(() => Take(m, ts)), Problem = t => main.Enqueue(() => { problem = t; problemAt = Now; Failed?.Invoke("Garmin R10: " + t); Changed?.Invoke(); }) }; if (s.AutoR10()) R10.Connect(Settings, false);
            if (s.GuardPort > 0) Guard(s.GuardPort); Task.Run(() => { var l = Home(); main.Enqueue(() => { Addresses = l; Changed?.Invoke(); }); });
        }
        void Close() { Log("---- closed"); open.Dispose(); golf?.Dispose(); R10.Dispose(); try { guard?.Stop(); } catch (Exception) { } files.Tick(); }
        public void Dispose() { }              // stays for the next scene; Shut ends it

        static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        void Golf() { if (Settings.E6Enabled == (golf != null)) return; if (golf != null) { golf.Dispose(); golf = null; return; } golf = new GarminGolf(setup.GolfAppPort ?? Settings.E6Port, t => Log("Garmin Golf app: " + t)) { Changed = () => main.Enqueue(() => Changed?.Invoke()), Shot = (m, ts) => main.Enqueue(() => Take(m, ts)) }; golf.Start(); }

        /// <summary>Holds the web app's address while the game runs, so start.bat can't write to the same files at the same time, and says so to a browser that comes by.</summary>
        void Guard(int port)
        {
            try { guard = new TcpListener(IPAddress.Loopback, port) { ExclusiveAddressUse = true }; guard.Start(); } catch (SocketException) { guard = null; return; }
            var l = guard; Task.Run(async () =>
            {
                while (true)
                {
                    TcpClient c; try { c = await l.AcceptTcpClientAsync(); } catch (Exception) { return; }
                    _ = Task.Run(async () => { using (c) try { var s = c.GetStream(); var b = new byte[4096]; await s.ReadAsync(b, 0, b.Length); string page = "<!doctype html><meta charset=utf-8><title>Home Range</title><body style='font:18px system-ui;margin:12vh auto;max-width:34em;padding:0 1em'><h1>Home Range is open</h1><p>The game now receives your shots by itself, so this page isn't needed. Close the game if you want to use the old web version."; var o = Encoding.UTF8.GetBytes($"HTTP/1.1 503 Home Range is open\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {Encoding.UTF8.GetByteCount(page)}\r\nConnection: close\r\n\r\n{page}"); await s.WriteAsync(o, 0, o.Length); } catch (Exception) { } });
                }
            });
        }
        /// <summary>Is the web app running on this PC? Something else may be using its address.</summary>
        public static bool WebAppRunning(string host = "127.0.0.1:3000")
        {
            var a = host.Split(':'); try { var l = new TcpListener(IPAddress.Parse(a[0]), int.Parse(a[1])) { ExclusiveAddressUse = true }; l.Start(); l.Stop(); return false; } catch (SocketException) { }      // nobody there: quicker than asking
            try { var t = Task.Run(async () => { using (var h = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(3) }) return await h.GetStringAsync($"http://{host}/api/bootstrap"); }); return t.Wait(3500) && JObject.Parse(t.Result)["settings"] is JObject; } catch (Exception) { return false; }
        }
        static string[] Home()
        {
            try { return NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel).Select(n => n.GetIPProperties()).OrderByDescending(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0")).SelectMany(p => p.UnicastAddresses).Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => a.Address.ToString()).Where(a => !a.StartsWith("169.254.")).ToArray(); } catch (Exception) { return new string[0]; }
        }

        public void Log(string text)
        {
            lock (logGate)
            {
                lines.Add($"{DateTime.Now:HH:mm:ss} {text}"); if (lines.Count > 200) lines.RemoveAt(0); if (setup.Log == null) return;
                try { var i = new FileInfo(setup.Log); if (i.Exists && i.Length > 2000000) { File.Delete(setup.Log + ".old"); File.Move(setup.Log, setup.Log + ".old"); } File.AppendAllText(setup.Log, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {text}\n"); } catch (Exception) { }
            }
        }
        public string[] LastLines(int n) { lock (logGate) return lines.Skip(Math.Max(0, lines.Count - n)).ToArray(); }

        // ---- What is connected ----
        public class Device { public string Name, Text; public bool Good; }
        public List<Device> Devices()
        {
            var l = new List<Device>(); foreach (var (id, ready) in open.List()) { string n = ShotMaker.Device(id); l.Add(new Device { Name = Named.Device(n.StartsWith("Test") ? id : n), Text = ready == false ? "Connected, not ready" : "Connected", Good = ready != false }); }
            for (int i = golf?.Count ?? 0; i > 0; i--) l.Add(new Device { Name = "Garmin R10", Text = "Connected through the Garmin Golf app", Good = true });
            if (R10.Status == "connected") { bool bad = R10.State == "ERROR" || problem != null && Now - problemAt < 15000; l.Add(new Device { Name = "Garmin R10", Text = "Connected by Bluetooth" + (R10.Battery != null ? $", battery {R10.Battery}%" : "") + (bad ? ". " + (problem ?? "It reports a problem") : ""), Good = !bad }); } return l;
        }
        public string Status
        {
            get
            {
                if (open.Busy) return $"Port {open.Port} is busy: close GSPro"; var l = Devices().Select(d => d.Name + (d.Good ? "" : " (not ready)") + (d.Name == "Garmin R10" && R10.Status == "connected" && R10.Battery != null ? $" {R10.Battery}%" : "")).Distinct().ToList();
                if (R10.Status == "connecting") l.Add("R10 connecting…"); return l.Count == 0 ? "Waiting for LM connector or R10" : string.Join("  +  ", l);
            }
        }

        // ---- Shots ----
        bool fresh;
        void TakeAll()
        {
            Settings = new GolfSettings(files.Settings); var demos = shots?.Where(s => s.IsDemo).ToList(); shots = files.Shots.Select(s => HomeRangeSource.Parse(s)).ToList(); if (demos != null) shots.AddRange(demos); MyBag.Use(Settings.Clubs, shots); TakeSessions();
        }
        void TakeSessions() => sessions = files.Sessions.Select(s => new Session { Id = (string)s["id"], Name = (string)s["name"] ?? "Session", Note = (string)s["note"] ?? "", StartedAt = (long?)s["startedAt"] ?? 0 }).ToList();
        void Put(Shot s) { int i = shots.FindIndex(x => x.Id == s.Id); if (i >= 0) shots[i] = s; else shots.Add(s); }
        static JObject NewOne(string name) { var d = DateTime.Now; return new JObject { ["id"] = Guid.NewGuid().ToString(), ["name"] = string.IsNullOrEmpty(name) ? d.ToString("M/d/yyyy, h:mm:ss tt", System.Globalization.CultureInfo.InvariantCulture) : name, ["startedAt"] = Now, ["lastShotAt"] = null, ["shotCount"] = 0, ["note"] = "" }; }
        /// <summary>The session shots go into: the last one, or a new one after three hours without shots.</summary>
        void Pick()
        {
            var l = files.Sessions.LastOrDefault(); if (l != null && Now - ((long?)l["lastShotAt"] ?? (long?)l["startedAt"] ?? 0) < 3 * 3600000L) { next = null; SessionId = (string)l["id"]; return; }
            if (next == null) next = NewOne(null); SessionId = (string)next["id"];
        }

        void Take(JObject msg, long ts)
        {
            string key = $"{(string)msg["DeviceID"]}|{msg["ShotNumber"]}|{msg["BallData"]?["Speed"]}"; if (recent.TryGetValue(key, out long before) && ts - before < 5000) return; if (recent.Count > 200) recent.Clear(); recent[key] = ts;      // some connectors send a shot twice
            Shot shot; bool update = false, replay = false; string session = SessionId; Pick();
            try
            {
                var s = ShotMaker.Make(msg, ts, SessionId, Club, Ball, mode, mode == "matrix" ? tag : null, mode == "target" ? target : null, Settings.Conditions); if (ClubId != Club) s["clubId"] = ClubId; if (visitor != null) { s["player"] = visitor; s["excluded"] = true; } var with = ShotMaker.Partner(files.Shots, s, Settings);
                if (with != null) { ((JObject)with["readings"])[(string)s["device"]] = ShotMaker.Reading(s); replay = ShotMaker.Merge(with, Settings); files.Replace(with); shot = HomeRangeSource.Parse(with); update = true; }
                else { ShotMaker.Alone(s); files.Add(s, next ?? NewOne(null)); if (next != null) { next = null; TakeSessions(); } shot = HomeRangeSource.Parse(s); }
            }
            catch (Exception e) { Log("a shot could not be read: " + e); Failed?.Invoke("A shot came in that could not be read."); return; }
            fresh = false; Put(shot); MyBag.Meet(shot); Log($"{(update ? "joined" : "shot")}: {shot.Device} {shot.Club} {shot.Launch.BallSpeedMph:0.0} mph, {shot.Carry:0.0} yd carry"); if (session != SessionId) Changed?.Invoke(); DataChanged?.Invoke(); if (update) ShotUpdated?.Invoke(shot, replay); else ShotReceived?.Invoke(shot);
        }

        string visitor, hand;
        /// <summary>Someone else swings: the name goes with the shot, and the shot stays out of the player's own numbers. Null: the player.</summary>
        public string Visitor { get => visitor; set => visitor = value; }
        /// <summary>RH or LH while someone else swings; null = as in the settings.</summary>
        public string Hand { get => hand; set { if (hand == value) return; string was = hand ?? Settings.Handed; hand = value; if (was != (hand ?? Settings.Handed)) Tell(Settings.Handed); } }
        void Tell(string handed) => open.SetPlayer(hand ?? handed, HomeRange.Shots.Club.ForLaunchMonitor(Club));
        public void SelectClub(string id) { if (MyBag.Find(id) == null) id = MyBag.Any(id); string was = Club; ClubId = id; Club = MyBag.TypeOf(id); MyBag.Picked(id); if (Club != was) Tell(Settings.Handed); Changed?.Invoke(); }
        /// <summary>A club that was taken out of the bag can't stay in hand.</summary>
        void Hold() { if (MyBag.InBag(ClubId) || Club == "PT") return; string id = MyBag.Any(Club); if (!MyBag.InBag(id)) id = Settings.Bag[0]; string was = Club; ClubId = id; Club = MyBag.TypeOf(id); if (Club != was) Tell(Settings.Handed); }
        public void SelectBall(string ball) { Ball = ball; Changed?.Invoke(); }
        public void SetMode(string mode, string tag, double[] target) { this.mode = mode; this.tag = tag; this.target = target; }
        public void AddDemo(Shot s) { shots.Add(s); DataChanged?.Invoke(); }
        public void ClearDemos() { if (shots.RemoveAll(s => s.IsDemo) > 0) DataChanged?.Invoke(); }

        void After() { fresh = false; TakeAll(); if (!files.Sessions.Any(s => (string)s["id"] == SessionId) && (next == null || (string)next["id"] != SessionId)) { next = null; Pick(); } Hold(); Changed?.Invoke(); DataChanged?.Invoke(); }
        public void NewSession(string name) { var s = NewOne(name); files.AddSession(s); next = null; SessionId = (string)s["id"]; After(); }
        public void EditSession(string id, string key, string value) { files.EditSession(id, key, value); After(); }
        public void DeleteSession(string id) { files.DeleteSession(id); After(); }
        public void EditShot(string id, string key, JToken value) { files.EditShot(id, key, value); After(); }
        public void PutOnClub(ICollection<string> ids, string club) { files.PutOnClub(ids, club, MyBag.TypeOf(club)); After(); }
        public void DeleteShot(string id) { files.DeleteShot(id); After(); }
        public void SaveSettings(JObject values) { files.Set(values); After(); }
        public void SaveSetting(string key, JToken value)
        {
            string hand = Settings.Handed; files.Set(key, value); After(); if (hand != Settings.Handed) Tell(Settings.Handed); Golf(); if (R10.On && new[] { "r10TeeDistanceFt", "r10AutoWake", "r10CalibrateTilt", "altitudeFt", "temperatureF" }.Contains(key)) R10.Connect(Settings, false);
        }
        public void SendTestPair() { var (a, b) = ShotMaker.TestPair(Club, tag, testNo++); Take(a, Now); Task.Delay(700).ContinueWith(_ => { long ts = Now; main.Enqueue(() => Take(b, ts)); }); }
        public void ExportCsv(string file, Action done)
        {
            var names = sessions.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First().Name); string[] ball = { "speed", "vla", "hla", "totalSpin", "backSpin", "sideSpin", "spinAxis" }, club = { "aoa", "path", "face" }, res = { "faceToPath", "carry", "total", "offline", "apex", "descent" };
            string E(object v) { string t = v is JToken j ? j.Type == JTokenType.Null ? "" : ((JValue)j).ToString(System.Globalization.CultureInfo.InvariantCulture) : v?.ToString() ?? ""; return t.IndexOfAny(new[] { ',', '"', '\n' }) >= 0 ? "\"" + t.Replace("\"", "\"\"") + "\"" : t; } var b = new StringBuilder("date,session,device,club,ball,mode,tag,ballSpeed,launch,direction,totalSpin,backSpin,sideSpin,spinAxis,clubSpeed,smash,aoa,path,face,faceToPath,carry,total,offline,apexFt,descent,clubName,clubLoft");
            foreach (var s in files.Shots)
            {
                JToken d = s["data"], c = s["clubData"], r = s["result"]; var v = new List<object> { DateTimeOffset.FromUnixTimeMilliseconds((long)s["ts"]).UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'"), names.TryGetValue((string)s["sessionId"] ?? "", out var n) ? n : "", Named.Device((string)s["device"]), s["club"], s["ball"], s["mode"], s["tag"] };
                v.AddRange(ball.Select(k => (object)d[k])); v.Add(c?["speed"]); v.Add(r["smash"]); v.AddRange(club.Select(k => (object)c?[k])); v.AddRange(res.Select(k => (object)r[k])); string own = (string)s["clubId"] ?? (string)s["club"]; v.Add(HomeRange.Shots.Club.NameOf(own)); v.Add(MyBag.Find(own)?.Loft?.ToString(System.Globalization.CultureInfo.InvariantCulture)); b.Append('\n').Append(string.Join(",", v.Select(E)));
            }
            try { Directory.CreateDirectory(Path.GetDirectoryName(file)); File.WriteAllText(file, b.ToString(), new UTF8Encoding(true)); done(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Failed?.Invoke(e.Message); }
        }

        public void Tick() { while (main.TryDequeue(out var a)) a(); files.Tick(); if (fresh) { fresh = false; Changed?.Invoke(); DataChanged?.Invoke(); } }
    }
}
