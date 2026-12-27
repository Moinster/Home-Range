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
using HomeRange.Course;
using HomeRange.Shots;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A small web server on the home network, so a phone can show the hole and set the shot. Off until it is turned on in the menu.
    /// Everything but the empty page needs the key from the QR code.</summary>
    public class Companion : MonoBehaviour
    {
        public const int DefaultPort = 3030;
        RangeApp app; TcpListener listener; readonly ConcurrentQueue<JObject> asked = new ConcurrentQueue<JObject>(); string pageFile, courseDir, key; int port; long lastSeen; float next, nextClubs; int greenHole = -1, clubShots = -1; JArray clubs = new JArray();
        volatile string state = "{}", course = "{}", green = "{}";
        public string Error { get; private set; }
        public bool On => listener != null;
        public bool PhoneConnected => DateTime.UtcNow.Ticks - System.Threading.Interlocked.Read(ref lastSeen) < TimeSpan.TicksPerSecond * 5;
        public string Url => $"http://{Address()}:{port}/?k={key}";

        public void Init(RangeApp app)
        {
            this.app = app; pageFile = Path.Combine(Application.streamingAssetsPath, "Companion", "index.html"); courseDir = app.Course.Info.Folder;
            if (string.IsNullOrEmpty(app.Options.phoneKey)) { const string abc = "abcdefghjkmnpqrstuvwxyz23456789"; var r = new byte[8]; using (var g = System.Security.Cryptography.RandomNumberGenerator.Create()) g.GetBytes(r); app.Options.phoneKey = new string(r.Select(b => abc[b % abc.Length]).ToArray()); app.Options.Save(); }
            key = RangeApp.Arg("-phonekey") ?? app.Options.phoneKey; if (int.TryParse(RangeApp.Arg("-phone"), out var p)) { port = p; Listen(); } else { port = DefaultPort; if (app.Options.phone && RangeApp.Arg("-capture") == null) Listen(); }
        }
        public void Set(bool on) { app.Options.phone = on; app.Options.Save(); if (on) Listen(); else Close(); app.Hud.Refresh(); }
        void Listen()
        {
            if (listener != null) return; Error = null; CourseChanged();
            try { listener = new TcpListener(IPAddress.Any, port); listener.Start(); var l = listener; _ = Task.Run(() => Accept(l)); Debug.Log("[phone] listening on port " + port); } catch (SocketException e) { listener = null; Error = $"Port {port} is in use by another program."; Debug.LogWarning("[phone] " + e.Message); }
        }
        long pins;       // different for every change, also after a new start
        /// <summary>Tells the phone to fetch the course again.</summary>
        public void CourseChanged() { if (app.Round != null) { var j = JObject.FromObject(app.Round.File); foreach (var x in new[] { "trees", "objects", "crown", "surfaces" }) j.Remove(x); j["tees"] = app.Round.Tees; j["pinset"] = app.PinSet; if (!app.Options.outOfBounds) j.Remove("boundary"); j["pins"] = pins = DateTime.UtcNow.Ticks / 10000; course = j.ToString(Newtonsoft.Json.Formatting.None); } }
        void Close() { try { listener?.Stop(); } catch (SocketException) { } listener = null; }
        void OnDestroy() => Close();

        /// <summary>This PC's address on the home network: a real adapter that leads to a router.</summary>
        public static string Address()
        {
            try
            {
                var l = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
                    .SelectMany(n => n.GetIPProperties().UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork).Select(a => (ip: a.Address.ToString(), score: (n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && g.Address.ToString() != "0.0.0.0") ? 4 : 0) + (n.Description.ToLowerInvariant().Contains("virtual") || n.Name.StartsWith("vEthernet") ? 0 : 2) + (a.Address.ToString().StartsWith("192.168.") ? 1 : 0)))).OrderByDescending(a => a.score).ToList(); if (l.Count > 0) return l[0].ip;
            }
            catch (Exception e) { Debug.LogWarning("[phone] " + e.Message); }
            return "127.0.0.1";
        }

        // ---- Talking to the phone (not on the game's own thread) ----
        async Task Accept(TcpListener l) { while (true) { TcpClient c; try { c = await l.AcceptTcpClientAsync(); } catch (Exception) { return; } _ = Task.Run(() => Serve(c)); } }
        async Task Serve(TcpClient c)
        {
            try
            {
                using (c) using (var s = c.GetStream())
                {
                    var limit = Task.Delay(8000); var work = Answer(s); if (await Task.WhenAny(work, limit) == work) await work;
                }
            }
            catch (Exception) { }          // a phone that went to sleep mid-request
        }
        async Task Answer(NetworkStream s)
        {
            var buf = new byte[16384]; int n = 0, head = -1; while (head < 0 && n < buf.Length) { int r = await s.ReadAsync(buf, n, buf.Length - n); if (r <= 0) return; n += r; head = Encoding.ASCII.GetString(buf, 0, n).IndexOf("\r\n\r\n", StringComparison.Ordinal); }
            if (head < 0) return; var lines = Encoding.ASCII.GetString(buf, 0, head).Split(new[] { "\r\n" }, StringSplitOptions.None); var first = lines[0].Split(' '); if (first.Length < 2) return; string path = first[1], query = ""; int q = path.IndexOf('?'); if (q >= 0) { query = path.Substring(q + 1); path = path.Substring(0, q); }
            if (path == "/") { await Send(s, 200, "text/html; charset=utf-8", File.ReadAllBytes(pageFile)); return; }
            if (!query.Split('&').Contains("k=" + key)) { await Send(s, 403, "text/plain", Encoding.ASCII.GetBytes("Scan the code on the big screen again")); return; }
            if (path.StartsWith("/api/")) System.Threading.Interlocked.Exchange(ref lastSeen, DateTime.UtcNow.Ticks);
            if (path == "/api/state") await Text(s, state); else if (path == "/api/course") await Text(s, course); else if (path == "/api/green") await Text(s, green);
            else if (path == "/photo.jpg" || path == "/map.jpg") { string f = Path.Combine(courseDir, path.Substring(1)); if (File.Exists(f)) await Send(s, 200, "image/jpeg", File.ReadAllBytes(f), true); else await Send(s, 404, "text/plain", new byte[0]); }
            else if (path == "/api/do" && first[0] == "POST")
            {
                int want = 0; foreach (var l in lines) if (l.StartsWith("content-length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(l.Substring(15).Trim(), out want); int at = head + 4; if (want <= 0 || at + want > buf.Length) { await Send(s, 400, "text/plain", new byte[0]); return; }
                while (n < at + want) { int r = await s.ReadAsync(buf, n, buf.Length - n); if (r <= 0) return; n += r; } try { asked.Enqueue(JObject.Parse(Encoding.UTF8.GetString(buf, at, want))); } catch (Newtonsoft.Json.JsonException) { await Send(s, 400, "text/plain", new byte[0]); return; }
                await Text(s, "{\"ok\":true}");
            }
            else await Send(s, 404, "text/plain", new byte[0]);
        }
        static Task Text(NetworkStream s, string json) => Send(s, 200, "application/json; charset=utf-8", Encoding.UTF8.GetBytes(json));
        static async Task Send(NetworkStream s, int code, string type, byte[] body, bool keep = false)
        {
            var h = Encoding.ASCII.GetBytes($"HTTP/1.1 {code} {(code == 200 ? "OK" : "Error")}\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nCache-Control: {(keep ? "max-age=86400" : "no-store")}\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n"); await s.WriteAsync(h, 0, h.Length); await s.WriteAsync(body, 0, body.Length); await s.FlushAsync();
        }

        // ---- The game's side ----
        void Update()
        {
            if (listener == null) return; bool acted = false; while (asked.TryDequeue(out var a)) { try { Do(a); acted = true; } catch (Exception e) when (e is FormatException || e is ArgumentException || e is InvalidCastException || e is NullReferenceException) { Debug.LogWarning("[phone] ignored a bad request: " + e.Message); } }
            if (!acted && (Time.unscaledTime < next || !PhoneConnected && state != "{}")) return; next = Time.unscaledTime + .2f; state = State().ToString(Newtonsoft.Json.Formatting.None);
        }
        void Do(JObject a)
        {
            var r = app.Round; string what = (string)a["do"];
            if (what == "club") { string c = (string)a["club"]; if (MyBag.Find(c) != null || Club.IsType(c)) app.Practice.SelectClub(c); return; }
            if (what == "replay") { app.ReplayLast(); return; }
            if (r == null || app.Ball.Flying || !app.MyTurn(true)) return;
            if (what == "aim") { float x = (float)a["x"], z = (float)a["z"]; if (Mathf.Abs(x) < 2000 && Mathf.Abs(z) < 2000) r.AimAt(new Vector2(x, z)); }
            else if (what == "pin") r.AimAt(r.Pin); else if (what == "turn") app.Nudge(Mathf.Clamp((float)a["by"], -5, 5)); else if (what == "read") app.UseRead(); else if (what == "takeback") { if (r.CanUndo) app.TakeBack(); } else if (what == "next") { if (r.Score.Done) app.NextHole(); } else if (what == "pickup") app.PickUp(); else if (what == "unplayable") app.Unplayable(); else if (what == "drop") app.PickDrop((string)a["id"]); else if (what == "back") app.GoBack(Mathf.Clamp((float)a["by"], -50, 50));
        }
        static JArray P(Vector3 v) => new JArray(Math.Round(v.x, 2), Math.Round(v.z, 2));
        JObject State()
        {
            Clubs(); var s = app.Selected; var j = new JObject { ["club"] = app.Source.ClubId, ["kind"] = app.Source.Club, ["clubs"] = clubs, ["status"] = app.Source.Status, ["ready"] = app.Source.Connected, ["flying"] = app.Ball.Flying, ["replay"] = app.CanReplay };
            if (s != null) j["shot"] = new JObject { ["id"] = s.Id, ["club"] = s.Club, ["name"] = Club.NameOf(s.Key), ["demo"] = s.IsDemo, ["carry"] = Math.Round(s.Carry), ["total"] = Math.Round(s.Total), ["side"] = Math.Round(s.Offline), ["ball"] = Math.Round(s.Launch.BallSpeedMph, 1), ["launch"] = Math.Round(s.Launch.LaunchDeg, 1), ["dir"] = Math.Round(s.Launch.DirectionDeg, 1), ["spin"] = Math.Round(s.Launch.SpinRpm), ["clubSpeed"] = s.ClubSpeed, ["path"] = s.Path, ["face"] = s.Face };
            var r = app.Round; if (r == null) return j;
            if (greenHole != r.Index) { greenHole = r.Index; green = new JObject { ["hole"] = r.Index, ["slopes"] = new JArray(Putting.Slopes(r.Hole.green, app.Course, 1.6f).Select(v => new JArray(Math.Round(v.x, 1), Math.Round(v.y, 1), Math.Round(v.z, 1), Math.Round(v.w, 1)))) }.ToString(Newtonsoft.Json.Formatting.None); }
            bool help = app.Options.greenHelp > 1; var c = r.Score; j["round"] = new JObject
            {
                ["wind"] = new JArray(Air.Mph, Math.Round(Air.Toward)), ["windPlays"] = Math.Round(Air.Plays(Vector2.Distance(new Vector2(r.AimPoint.x, r.AimPoint.z), new Vector2(r.Ball.x, r.Ball.z)) / .9144f, r.Heading)), ["windWords"] = Air.Words(r.Heading), ["pins"] = pins, ["hole"] = r.Index, ["ball"] = P(r.Ball), ["heading"] = Math.Round(r.Heading, 2), ["target"] = P(r.AimPoint), ["climb"] = Math.Round((app.Course.HeightAt(r.AimPoint.x, r.AimPoint.z) - r.Ball.y) / .3048f), ["pinClimb"] = Math.Round(r.Climb), ["lie"] = r.LieText(app.Source.ClubId), ["putting"] = r.Putting && !r.CountPutts, ["note"] = app.Ball.Flying ? null : r.Note, ["fly"] = app.Ball.Flying ? P(app.Ball.Position) : null,
                ["strokes"] = c.Total, ["done"] = c.Done, ["called"] = c.Done ? CourseRound.Called(c.Total, r.Hole.par) : null, ["over"] = r.OverPar, ["played"] = r.Played, ["undo"] = r.CanUndo, ["finished"] = r.RoundOver, ["read"] = help && r.Putting && !r.CountPutts && !app.Ball.Flying ? r.ReadText : null, ["pickup"] = r.PuttsFrom(r.ToPin * 3), ["candrop"] = r.CanDrop, ["goback"] = r.CanGoBack, ["drops"] = r.Options == null || !r.Options.Show || c.Done || app.Ball.Flying ? null : new JArray(r.Options.Choices.Select(x => new JArray(x.Id, CourseRound.Short(x), x == r.Options.Now))),
                ["trail"] = new JArray(r.Trail.Select(t => new JArray(P(t.from), P(t.rest), t.club))), ["cards"] = new JArray(r.File.holes.Select((h, i) => { var k = r.CardFor(i); return k.Done ? new JArray(k.Total, k.Putts) : null; })),
            };
            return j;
        }
        int bagVersion;
        /// <summary>How far the player really hits each club: the last 30 shots, or a typical number until there are three.</summary>
        void Clubs()
        {
            int n = app.Store.Shots.Count; if (clubs.Count > 0 && (n == clubShots && MyBag.Version == bagVersion || Time.unscaledTime < nextClubs)) return; clubShots = n; bagVersion = MyBag.Version; nextClubs = Time.unscaledTime + 2; var a = new JArray();
            foreach (var c in Hud.Hand(app.Store.Settings, true))
            {
                var o = new JObject { ["c"] = c, ["t"] = MyBag.TypeOf(c), ["s"] = Club.Tag(c), ["name"] = Club.NameOf(c) }; a.Add(o); if (MyBag.TypeOf(c) == "PT") continue; var l = Practice.Real(app.Store.Shots.Where(s => s.Key == c && !s.Excluded && s.Tag == null)).OrderByDescending(s => s.Ts).Take(30).ToList(); o["n"] = l.Count;
                if (l.Count >= 3) { var t = Metric.Of("total").Over(l); var side = Metric.Of("offline").Over(l); o["carry"] = Math.Round(Metric.Of("carry").Over(l).Avg ?? 0); o["total"] = Math.Round(t.Avg ?? 0); o["sd"] = Math.Round(t.Sd ?? 0, 1); o["side"] = Math.Round(side.Avg ?? 0, 1); o["sideSd"] = Math.Round(side.Sd ?? 0, 1); }
                else { var d = DemoShots.Make(c, app.Store.Settings.Conditions, true); o["carry"] = Math.Round(d.Carry); o["total"] = Math.Round(d.Total); }
            }
            clubs = a;
        }
    }
}
