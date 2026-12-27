using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using HomeRange.Course;
using HomeRange.Flight;
using HomeRange.Net;
using HomeRange.Shots;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>A game with other PCs. One player hosts and the others connect straight to that PC; nothing else is in between and nothing is kept anywhere.
    /// Every PC works out the shots of its own players. The host passes them on, and says whose turn it is.</summary>
    public class Online
    {
        public static Online Now { get; private set; }
        public static bool IsGuest => Now != null && !Now.Hosting; public static bool IsHost => Now != null && Now.Hosting;
        /// <summary>What went wrong last, for the page that is open.</summary>
        public static string Error;
        public readonly bool Hosting; RangeApp app; readonly ConcurrentQueue<Action> main = new ConcurrentQueue<Action>(); bool over; static bool quitting;
        Online(RangeApp app, bool hosting) { this.app = app; Hosting = hosting; if (!quitting) { quitting = true; Application.quitting += () => Stop(null, true); } }
        /// <summary>Call once per frame. It goes on while another course opens.</summary>
        public static void Tick(RangeApp app) { var o = Now; if (o == null) return; o.app = app; while (Now == o && o.main.TryDequeue(out var a)) try { a(); } catch (Exception e) when (!(e is OutOfMemoryException)) { Debug.LogWarning("[online] " + e); } if (Now == o) { if (o.Hosting) o.HostTick(); else o.GuestTick(); o.Tell(); } }

        // ---------------- Hosting ----------------
        public static string Password = ""; public string Name { get; private set; } public int Port { get; private set; } public bool Share { get => share; set { share = value; Changed(); } } volatile bool share;
        Door door; Finder finder; Router router; readonly List<Link> links = new List<Link>(); readonly ConcurrentDictionary<string, Link> tickets = new ConcurrentDictionary<string, Link>(); volatile CoursePack pack; volatile string password = "", matchNow = "", courseNow = ""; volatile int count; JObject table; string rules; float nextRules, nextLease; int opened;
        /// <summary>What came of asking the router: null while it is asked, "" when the port is open.</summary>
        public string RouterSays { get; private set; } public string Outside => router?.Outside; public bool Behind => router?.Shared == true;
        public int PCs => links.Count;

        /// <summary>Opens the door. Returns what went wrong, or null.</summary>
        public static string Host(RangeApp app)
        {
            Stop(); var o = app.Options; var n = new Online(app, true) { Name = string.IsNullOrWhiteSpace(o.hostName) ? Match.Here.FirstOrDefault()?.Name + "'s game" : Golfer.Clean(o.hostName), Port = o.hostPort, share = o.hostShare, password = Password ?? "" }; bool together = o.hostTogether;
            try { n.door = new Door(o.hostPort, Local) { Hello = n.Hello, Came = n.Came }; } catch (SocketException) { return $"Port {o.hostPort} is in use by another program. Pick another one."; }
            n.Port = n.door.Port; Match.Together = together; n.door.Start(); Now = n; n.finder = Finder.Answer(n.About, FindPort, Local); if (o.hostRouter) n.OpenRouter(); Debug.Log("[online] hosting on port " + n.Port); if (app.Round != null && !app.Leaving) n.Opened(); return null;
        }
        static bool Local => RangeApp.Arg("-localonly") != null;       // only for tests: nobody but this PC can connect
        public static int FindPort => int.TryParse(RangeApp.Arg("-findport"), out int p) ? p : Wire.FindPort;      // only for tests
        async void OpenRouter() { RouterSays = null; router = new Router(); var r = router; string bad; try { bad = await Task.Run(() => r.Open(Port, RangeApp.Arg("-router"))); } catch (Exception e) { bad = "Your router didn't answer. (" + e.GetType().Name + ")"; } if (over) { _ = Task.Run(r.Close); return; } RouterSays = bad ?? ""; nextLease = Time.unscaledTime + 3600; app.Hud.Refresh(); app.Hud.Lobby.Refresh(); }
        JObject Hello() => new JObject { ["name"] = Name, ["pass"] = password != "", ["match"] = matchNow, ["course"] = courseNow, ["players"] = count };
        JObject About() { var a = Hello(); a.Remove("match"); a["app"] = "Home Range"; a["v"] = Wire.Version; a["port"] = Port; return a; }

        /// <summary>Someone at the door. Not on the game's own thread.</summary>
        async Task<bool> Came(TcpClient c, Stream s, JObject m, string nonce)
        {
            Task No(string text, string why = null) => Wire.Write(s, new JObject { ["t"] = "no", ["why"] = why, ["text"] = text }); string t = (string)m["t"];
            if ((int?)m["v"] != Wire.Version) { await No("The host has another version of Home Range.", "version").ConfigureAwait(false); return false; }
            if (t == "course")
            {
                if (!tickets.ContainsKey((string)m["ticket"] ?? "")) { await No("Join the game first.").ConfigureAwait(false); return false; } if (!share) { await No("The host has turned course downloads off.").ConfigureAwait(false); return false; }
                var p = pack; if (p == null || p.id != (string)m["id"]) { await No("The host has changed the course. Try again.").ConfigureAwait(false); return false; }
                var have = new HashSet<string>((m["have"] as JArray)?.Take(1000).Select(x => (string)x) ?? new string[0]); await Wire.Write(s, new JObject { ["t"] = "files" }).ConfigureAwait(false); await p.Give(c, s, have, () => !over && share).ConfigureAwait(false); return false;
            }
            if (t != "join") return false; if (password != "" && !Wire.Same((string)m["proof"], Wire.Proof(nonce, password))) { await Task.Delay(1500).ConfigureAwait(false); await No("That password isn't right.", "password").ConfigureAwait(false); return false; }
            var l = new Link(c); l.Got = (x, o) => main.Enqueue(() => FromPlayer(x, o)); l.Gone = x => main.Enqueue(() => Left(x)); main.Enqueue(() => Joined(l, m)); l.Start(Wire.FromPlayer); return true;
        }
        void Joined(Link l, JObject m)
        {
            links.Add(l); tickets[l.Ticket] = l; l.Send(new JObject { ["t"] = "welcome", ["ticket"] = l.Ticket, ["name"] = Name }); Own(l, m["golfers"] as JArray); if (table != null) l.Send(Aged(table)); else Wait(l); SendGolfers();
            app.Hud.Say(Names(l) + " joined"); Debug.Log("[online] joined: " + Names(l)); app.Hud.Refresh(); app.Hud.Lobby.Refresh();
        }
        static string Names(Link l) { var n = Match.All.Where(g => g.LinkId == l.Id).Select(g => g.Name).ToList(); return n.Count == 0 ? "Someone" : n.Count < 4 ? string.Join(" and ", n) : $"{n[0]} and {n.Count - 1} others"; }
        static void Wait(Link l) => l.Send(new JObject { ["t"] = "wait" });
        /// <summary>The golfers at a player's PC: new ones come in, and one who was here before gets the same card back.</summary>
        void Own(Link l, JArray a)
        {
            if (a == null) return; var keep = new HashSet<string>(); foreach (var j in a.OfType<JObject>().Take(200))
            {
                string id = (string)j["id"], key = (string)j["key"]; if (id == null || key == null || id.Length > 40 || id.Length < 8 || key.Length > 40 || key.Length < 8) continue; var g = Match.All.FirstOrDefault(x => x.Id == id); if (g != null && (g.Here || !Wire.Same(g.Key, key))) continue; keep.Add(id);
                if (g == null) { g = new Golfer { Id = id, Key = key, Here = false, Away = true, Coming = true }; Match.All.Add(g); } else if (g.LinkId != l.Id) { g.Away = g.Coming = true; }
                g.LinkId = l.Id; g.Tees = Short((string)j["tees"], 30) ?? g.Tees; g.Hand = (string)j["hand"] == "LH" ? "LH" : "RH"; string name = Golfer.Clean((string)j["name"]); if (g.Asked != name) { g.Asked = name; string n = name; for (int i = 2; Match.All.Any(x => x != g && x.Name == n); i++) n = (name.Length > 16 ? name.Substring(0, 16).Trim() : name) + " " + i; g.Name = n; }
            }
            foreach (var g in Match.All.Where(x => x.LinkId == l.Id && !keep.Contains(x.Id)).ToList()) Gone(g);
        }
        static string Short(string s, int n) => s == null ? null : new string(s.Where(c => !char.IsControl(c)).Take(n).ToArray());
        /// <summary>A golfer left. The card stays on the list, unless there is nothing on it.</summary>
        void Gone(Golfer g) { g.LinkId = null; g.Away = true; g.Coming = false; g.Later = null; if (g.Round == null || g.Round.Played == 0 && g.Round.Score.Total == 0) Match.Remove(g); if (Match.Turn == g) app.Skip(g.Name + " left"); }
        void Left(Link l) { if (!links.Remove(l)) return; tickets.TryRemove(l.Ticket, out _); string n = Names(l); foreach (var g in Match.All.Where(x => x.LinkId == l.Id).ToList()) Gone(g); app.Hud.Say(n + " left"); Debug.Log("[online] left: " + n); SendGolfers(); app.Hud.Refresh(); app.Hud.Lobby.Refresh(); }
        public void Remove(Golfer g) { var l = links.FirstOrDefault(x => x.Id == g.LinkId); if (l == null) { Match.Remove(g); SendGolfers(); app.Hud.Refresh(); return; } l.Send(new JObject { ["t"] = "no", ["why"] = "removed", ["text"] = "The host took you out of the game." }); l.End(); Left(l); }

        void FromPlayer(Link l, JObject o)
        {
            if (!links.Contains(l)) return; string t = (string)o["t"]; if (t == "leave") { l.Close(); Left(l); return; } if (t == "mine") { Own(l, o["golfers"] as JArray); SendGolfers(); app.Hud.Refresh(); return; }
            if ((string)o["m"] != Match.Id || app.Round == null) return;
            if (t == "ready")
            {
                Own(l, o["golfers"] as JArray); bool few = Match.Group.Count == 1; foreach (var g in Match.All.Where(x => x.LinkId == l.Id && x.Coming).ToList())
                {
                    if (few && !Match.Together) { Match.Follow(); few = false; } if (g.Round == null || !g.Round.File.teeSets.Contains(g.Tees ?? "") || g.Round.Tees != g.Tees) { if (g.Round != null) g.Keep = g.Round.Save(); Match.Seat(g); } else if (!Match.Together && g.Round.Index != Match.Hole) g.Round.GoTo(Match.Hole);
                    g.Away = g.Coming = false;
                }
                SendGolfers(); SendTurn(l); app.Came(); app.Hud.Refresh(); return;
            }
            var who = Match.All.FirstOrDefault(x => x.Id == (string)o["id"] && x.LinkId == l.Id); if (who?.Round == null || who.Away) return;
            if (t == "state") { if (!Match.Together && (int?)o["s"]?["hole"] != Match.Hole) return; if (Heard(who, o)) Pass(o, l); } else if (t == "shot") { if (!Match.Together && who != Match.Turn) return; if (Seen(who, o)) Pass(o, l); } else if (t == "ask" && !Match.Together) app.GiveTurn(who);
        }
        void Pass(JObject o, Link but) { if (links.Count < 2) return; var b = Wire.Pack(o); foreach (var l in links) if (l != but) l.Send(b); }
        void Cast(JObject o) { if (links.Count == 0) return; var b = Wire.Pack(o); foreach (var l in links) l.Send(b); }
        void SendGolfers() { count = Match.All.Count(g => !g.Away || g.Coming); Cast(Golfers()); }
        JObject Golfers() => new JObject { ["t"] = "golfers", ["m"] = Match.Id, ["walks"] = Match.Walks, ["hole"] = Match.Hole, ["all"] = new JArray(Match.All.Select(g => new JObject { ["id"] = g.Id, ["name"] = g.Name, ["tees"] = g.Tees, ["hand"] = g.Hand, ["away"] = g.Away, ["coming"] = g.Coming, ["s"] = g.Round == null ? null : JObject.FromObject(g.Round.Save()) })) };
        JObject TurnNow() => new JObject { ["t"] = "turn", ["m"] = Match.Id, ["id"] = Match.Turn?.Id, ["hole"] = Match.Hole, ["walks"] = Match.Walks, ["over"] = Match.Over, ["order"] = new JArray(Match.Order) };
        void SendTurn(Link l) { if (!Match.Together && app.Round != null) l.Send(TurnNow()); }
        /// <summary>The host's word on whose turn it is and on which hole.</summary>
        public void TurnChanged() { if (Hosting && !Match.Together && table != null) Cast(TurnNow()); }
        /// <summary>Golfers at this PC were added, renamed or taken away.</summary>
        public void PlayersChanged() { if (Hosting) SendGolfers(); else if (link != null && ticket != null) { if (State == "playing") SendReady(); else link.Send(new JObject { ["t"] = "mine", ["golfers"] = Mine() }); } }

        /// <summary>The host goes to another course: everyone waits for its name.</summary>
        public void Moving() { if (!Hosting) return; opened++; pack = null; table = null; matchNow = ""; courseNow = ""; foreach (var l in links) Wait(l); }
        /// <summary>The course is open on this PC.</summary>
        public void Opened(RangeApp now) { app = now; Opened(); }
        async void Opened()
        {
            if (!Hosting) { if (State != "room") return; if (Match.Id != (string)table?["m"]) { app.Hud.Lobby.Room(); return; } State = "playing"; SendReady(); return; }
            if (app.Round == null) return; matchNow = Match.Id; courseNow = app.Round.File.name; string folder = app.Round.File.Folder, id = Match.Id; int n = ++opened; CoursePack p; try { p = await Task.Run(() => CoursePack.Of(folder)); } catch (Exception e) { Debug.LogWarning("[online] reading the course: " + e); app.Hud.Say("This course can't be used for an online game."); return; }
            if (over || n != opened || Match.Id != id) return; pack = p; Changed(); SendGolfers(); Debug.Log($"[online] the course is ready for others: {p.name}, {p.files.Count} files, {p.Size / 1048576f:0.0} MB");
        }
        /// <summary>Rules, flags or the switches of the game changed: everyone gets them.</summary>
        public void Changed()
        {
            var p = pack; if (!Hosting || p == null || app.Round == null) return; var j = new JObject { ["t"] = "table", ["m"] = Match.Id, ["together"] = Match.Together, ["share"] = share, ["wind"] = Match.Wind, ["house"] = JObject.Parse(House.Of(app.Options, app.Store.Settings).Text), ["pins"] = new JArray(app.Round.File.holes.Select(h => new JArray(h.pin[0], h.pin[1]))), ["pinset"] = app.PinSet, ["course"] = JObject.FromObject(p) };
            string now = j.ToString(Newtonsoft.Json.Formatting.None); if (now == rules && table != null) return; rules = now; table = j; Cast(Aged(j)); app.Hud.Lobby.Refresh();
        }
        /// <summary>How old the sky is right now goes along, so the sun and the clouds stand in the same place everywhere.</summary>
        static JObject Aged(JObject t) { t["sky"] = Match.SkyAge; return t; }
        void HostTick()
        {
            if (Time.unscaledTime > nextRules) { nextRules = Time.unscaledTime + 1; Changed(); }
            if (nextLease > 0 && Time.unscaledTime > nextLease) { nextLease = Time.unscaledTime + 3600; var r = router; if (r?.Opened == true) _ = Task.Run(r.Renew); }
        }

        // ---------------- Joining ----------------
        /// <summary>calling, password, room (waiting or choosing tees), playing, lost.</summary>
        public string State { get; private set; } = "calling"; public bool Joinable => Folder != null; public string Folder { get; private set; } public CoursePack Course { get; private set; } public bool CanFetch { get; private set; } public bool Looking { get; private set; } public bool Waiting => table == null;
        /// <summary>The golfers in the game, before the course is open here: name, and whether they are playing.</summary>
        public List<(string name, bool here)> People { get; private set; } = new List<(string, bool)>();
        string host, ticket; int port, tries, call; Link link; float again, lostAt; JObject golfers, turn;
        public static void Join(RangeApp app, string host, int port, string password) { Stop(); Error = null; Now = new Online(app, false) { host = host, port = port, password = password ?? "", Name = host }; Now.Call(); }
        void Call()
        {
            int me = ++call; string h = host; int p = port; bool pass = password != ""; Task.Run(async () =>
            {
                TcpClient c = null; try
                {
                    c = await Wire.Dial(h, p, 8000).ConfigureAwait(false); var s = c.GetStream(); JObject hi; try { hi = await Wire.Within(Wire.Read(s, Wire.Small), 8000, c).ConfigureAwait(false); } catch (Exception e) when (e is EndOfStreamException || e is InvalidDataException || e is Newtonsoft.Json.JsonException) { throw new Told("Nobody hosts a Home Range game at that address."); }
                    if ((string)hi["app"] != "Home Range") throw new Told("Nobody hosts a Home Range game at that address."); int v = (int?)hi["v"] ?? 0; if (v != Wire.Version) throw new Told(v > Wire.Version ? "The host has a newer version of Home Range. Update yours to join." : "The host has an older version of Home Range. It has to be updated before you can join.");
                    var line = c; main.Enqueue(() => { if (over || me != call) { line.Close(); return; } if ((bool?)hi["pass"] == true && !pass) { line.Close(); State = "password"; Error = "This game has a password."; app.Hud.Lobby.Refresh(); return; } Greet(line, hi); });
                }
                catch (Exception e) { c?.Close(); string say = e is Told ? e.Message : e is TimeoutException ? "The host didn't answer. The PC may be off, or its router or firewall lets nobody in." : e is SocketException x && x.SocketErrorCode == SocketError.ConnectionRefused ? "Nobody hosts a game at that address and port right now." : e is SocketException y && (y.SocketErrorCode == SocketError.HostNotFound || y.SocketErrorCode == SocketError.NoData) ? "There is no PC with that name or address." : "The host can't be reached."; bool final = e is Told; main.Enqueue(() => { if (over || me != call) return; if (State == "lost" && !final) { again = Time.unscaledTime + 3; return; } Stop(say); }); }
            });
        }
        class Told : Exception { public Told(string m) : base(m) { } }
        void Greet(TcpClient c, JObject hi)
        {
            Name = Short((string)hi["name"], 40) ?? host; Back((string)hi["match"]); var l = new Link(c); link = l; l.Got = (x, o) => main.Enqueue(() => { if (x == link) FromHost(o); }); l.Gone = x => main.Enqueue(() => { if (x == link) Lost(); });
            l.Send(new JObject { ["t"] = "join", ["v"] = Wire.Version, ["proof"] = password == "" ? null : Wire.Proof((string)hi["nonce"], password), ["golfers"] = Mine() }); l.Start(Wire.FromHost);
        }
        static JArray Mine() => new JArray(Match.Here.Select(g => new JObject { ["id"] = g.Id, ["key"] = g.Key, ["name"] = g.Asked ?? g.Name, ["tees"] = g.Tees, ["hand"] = g.Hand ?? "RH" }));
        /// <summary>After the game was closed in the middle of a round: the same golfers go on with their cards.</summary>
        void Back(string match) { var p = (app.Options.rejoin ?? "").Split('\n'); if (string.IsNullOrEmpty(match) || p[0] != match || Match.Id == match) return; foreach (var x in p.Skip(1).Select(x => x.Split('\t')).Where(x => x.Length == 3)) if (Match.Here.FirstOrDefault(g => (g.Asked ?? g.Name) == x[2]) is Golfer g) { g.Id = x[0]; g.Key = x[1]; } }
        void Remember() { app.Options.rejoin = Match.Id + "\n" + string.Join("\n", Match.Here.Select(g => g.Id + "\t" + g.Key + "\t" + (g.Asked ?? g.Name))); app.Options.Save(); }

        void FromHost(JObject o)
        {
            string t = (string)o["t"]; if (t == "no") { if ((string)o["why"] == "password") { link = null; State = "password"; Error = (string)o["text"]; app.Hud.Lobby.Refresh(); return; } Stop(Short((string)o["text"], 200) ?? "The host ended the connection."); return; }
            if (t == "bye") { Stop("The host has closed the game."); return; }
            if (t == "welcome") { ticket = (string)o["ticket"]; if (State != "lost") { State = "room"; Error = null; app.Hud.Lobby.Room(); } return; }
            if (t == "wait") { table = null; Course = null; Folder = null; golfers = turn = null; State = "room"; app.Hud.Lobby.Room(); return; }
            if (t == "table") { Laid(o); return; }
            if (t == "golfers") { People = ((o["all"] as JArray) ?? new JArray()).OfType<JObject>().Select(g => (Golfer.Clean((string)g["name"]), (bool?)g["away"] != true)).ToList(); golfers = o; if (Playing(o)) Sit(o); app.Hud.Lobby.Refresh(); return; }
            if (t == "turn") { turn = o; return; }
            if (!Playing(o)) return; var who = Match.All.FirstOrDefault(g => g.Id == (string)o["id"] && !g.Here); if (who?.Round == null) return; if (t == "state") Heard(who, o); else if (t == "shot") Seen(who, o);
        }
        bool Playing(JObject o) => State == "playing" && app.Round != null && (string)o["m"] == Match.Id;
        void Laid(JObject o)
        {
            CoursePack p = CoursePack.Read(o["course"]); House h = null; try { h = JsonUtility.FromJson<House>(o["house"]?.ToString() ?? ""); } catch (ArgumentException) { } var pins = (o["pins"] as JArray)?.Select(x => new[] { (float?)x[0] ?? 0, (float?)x[1] ?? 0 }).ToArray(); string id = (string)o["m"];
            if (p == null || h == null || pins == null || pins.Length != p.holes || pins.Any(x => x.Any(v => float.IsNaN(v) || Math.Abs(v) > 20000)) || id == null || id.Length > 40) { Stop("The host's course or rules can't be read."); return; }
            bool same = (State == "playing" || State == "lost") && Match.Id == id && app.Round != null; table = o; CanFetch = (bool?)o["share"] == true; h.Clamp(); Match.Pins = pins; Match.PinName = Short((string)o["pinset"], 28) ?? "The host's"; float wind = (float?)o["wind"] ?? 0; Match.Wind = float.IsNaN(wind) || Math.Abs(wind) > 1000 ? 0 : wind; double age = (double?)o["sky"] ?? 0; Match.SkyAge = double.IsNaN(age) || age < 0 || age > 1e6 ? 0 : age;
            if (same) { bool lost = State == "lost"; State = "playing"; Match.House = h; app.HouseChanged(); if (lost) { SendReady(); app.Hud.Say("Connected again"); } app.Hud.Lobby.Refresh(); return; }
            next = h; together = (bool?)o["together"] == true; State = "room"; if (Course?.id != p.id) { Course = p; Folder = null; LookFor(); } app.Hud.Lobby.Room();
        }
        House next; bool together;
        /// <summary>Is the host's course on this PC already?</summary>
        public async void LookFor()
        {
            var p = Course; if (p == null) return; Looking = true; Folder = null; app.Hud.Lobby.Refresh(); string a = Path.Combine(Application.streamingAssetsPath, "Courses"), b = Studio.Home; string f = await Task.Run(() => p.Find(new[] { a, b }.Where(Directory.Exists).SelectMany(Directory.GetDirectories))); if (Course != p || over) return; Looking = false; Folder = f; app.Hud.Lobby.Refresh();
        }
        /// <summary>Opens the host's course here, with the host's rules and flags.</summary>
        public void Play()
        {
            if (Folder == null || State != "room" || table == null) return; Match.House = next; Match.Together = together; string id = (string)table["m"]; int hole = 0; foreach (var g in Match.Here) { g.Keep = null; var j = (golfers?["all"] as JArray)?.OfType<JObject>().FirstOrDefault(x => (string)x["id"] == g.Id); if (j?["s"] is JObject s) try { g.Keep = s.ToObject<CourseRound.Saved>(); } catch (Newtonsoft.Json.JsonException) { } }
            if (golfers != null && (string)golfers["m"] == id) hole = Mathf.Clamp((int?)golfers["hole"] ?? 0, 0, Course.holes - 1); Match.Walks = (int?)golfers?["walks"] ?? 0; string root = Path.GetFullPath(Path.Combine(Application.streamingAssetsPath, "Courses")), at = Path.GetFullPath(Folder); app.Open(at.StartsWith(root) ? Path.GetFileName(at) : Folder, Match.Here.First().Tees, hole, null, id);
        }
        void SendReady() { if (link == null) return; foreach (var g in Match.Here) g.Dirty = true; Remember(); link.Send(new JObject { ["t"] = "ready", ["m"] = Match.Id, ["golfers"] = Mine() }); if (golfers != null && Playing(golfers)) Sit(golfers); }
        /// <summary>Brings the golfers here in line with the host's list.</summary>
        void Sit(JObject o)
        {
            var l = (o["all"] as JArray)?.OfType<JObject>().Take(5000).ToList(); if (l == null) return; var known = new HashSet<string>(); foreach (var j in l)
            {
                string id = (string)j["id"]; if (id == null || !known.Add(id)) continue; CourseRound.Saved s = null; try { s = j["s"] is JObject x ? x.ToObject<CourseRound.Saved>() : null; } catch (Newtonsoft.Json.JsonException) { } var g = Match.All.FirstOrDefault(x => x.Id == id); string name = Golfer.Clean((string)j["name"]);
                if (g != null && g.Here) { g.Asked ??= g.Name; g.Name = name; if (!Match.Together && s != null && g.Round != null && s.hole != g.Round.Index && (int?)o["walks"] >= Match.Walks) g.Round.Load(s); continue; }
                bool fresh = g == null; if (fresh) { g = new Golfer { Id = id, Here = false }; Match.All.Add(g); } g.Name = name; g.Hand = (string)j["hand"]; g.Away = (bool?)j["away"] == true; g.Coming = (bool?)j["coming"] == true; string tees = (string)j["tees"]; if (s == null) continue; if (g.Round == null || g.Round.Tees != tees) { g.Tees = tees; g.Keep = s; Match.Seat(g); } else if (!app.Watching(g) && !g.Later.HasValue) g.Round.Load(s);
            }
            foreach (var g in Match.All.Where(x => !x.Here && !known.Contains(x.Id)).ToList()) Match.Remove(g); var spot = l.Select((j, i) => ((string)j["id"], i)).GroupBy(x => x.Item1 ?? "").ToDictionary(x => x.Key, x => x.First().i); Match.All.Sort((a, b) => (spot.TryGetValue(a.Id, out int i) ? i : 9999).CompareTo(spot.TryGetValue(b.Id, out int k) ? k : 9999)); if (!Match.Together) { Match.Hole = Mathf.Clamp((int?)o["hole"] ?? 0, 0, app.Round.File.holes.Length - 1); Match.Walks = (int?)o["walks"] ?? 0; } app.Hud.Refresh();
        }
        /// <summary>Breaks the connection, for the tests.</summary>
        public void Cut() => link?.Close();
        void Lost()
        {
            link = null; ticket = null; if (over) return; if (State == "playing") { State = "lost"; lostAt = Time.unscaledTime; again = Time.unscaledTime + 1; tries = 0; app.Hud.Say("The connection to the host is gone. Trying again…"); app.Hud.Refresh(); return; } if (State == "lost") { again = Time.unscaledTime + 3; return; } if (State != "password") Stop("The connection to the host is gone.");
        }
        void GuestTick()
        {
            if (State == "lost" && link == null && again > 0 && Time.unscaledTime > again) { again = 0; if (Time.unscaledTime - lostAt > 180) { Stop("The host didn't come back."); return; } tries++; Call(); }
            if (app.Settled) TakeTurn();
        }
        void TakeTurn()
        {
            if (turn != null && Playing(turn)) { var o = turn; turn = null; var order = (o["order"] as JArray)?.Select(x => (string)x).ToList(); app.HostSays((string)o["id"], (int?)o["hole"] ?? 0, (int?)o["walks"] ?? 0, (bool?)o["over"] == true, order); }
        }
        /// <summary>Asks the host for the turn of one of this PC's golfers.</summary>
        public void Ask(Golfer g) => link?.Send(new JObject { ["t"] = "ask", ["m"] = Match.Id, ["id"] = g.Id });

        // ---- The course, straight from the host ----
        CancellationTokenSource fetch; CoursePack fetching; public bool Fetching => fetch != null; public float Part => fetching == null || fetching.Size == 0 ? 0 : (float)((double)fetching.Got / fetching.Size); public string FetchSays { get; private set; }
        public async void Fetch()
        {
            if (fetch != null || Course == null || ticket == null) return; var p = Course; fetching = p; FetchSays = null; var stop = fetch = new CancellationTokenSource(); app.Hud.Lobby.Refresh(); string h = host, tk = ticket, from = Name, home = Studio.Home, inbox = Path.Combine(Options.Folder ?? Application.temporaryCachePath, "incoming"), got = null, bad = null; int pt = port;
            try { got = await Task.Run(() => p.Fetch(h, pt, tk, home, inbox, from, stop.Token)); } catch (Exception e) { bad = stop.IsCancellationRequested ? "The download was stopped. What has arrived is kept for next time." : e is TimeoutException || e is EndOfStreamException || e is SocketException || e is ObjectDisposedException ? "The connection broke off. Try again: it goes on where it stopped." : e is IOException || e is UnauthorizedAccessException ? e.Message : "The download failed. " + e.GetType().Name; Debug.LogWarning("[online] download: " + e.Message); }
            stop.Dispose(); fetch = null; fetching = null; if (over) return; FetchSays = bad; if (got != null) { Debug.Log("[online] course downloaded to " + got); app.Hud.Start.Reload(); if (Course == p) Folder = got; } app.Hud.Lobby.Refresh();
        }
        public void StopFetch() => fetch?.Cancel();

        // ---------------- What happens on the course ----------------
        /// <summary>Passes on what the golfers at this PC did.</summary>
        void Tell()
        {
            if (app.Round == null || Hosting && table == null || !Hosting && State != "playing") return; foreach (var g in Match.All) { if (!g.Here || !g.Dirty || g.Round == null || Time.unscaledTime - g.Sent < .15f || app.InAir(g)) continue; g.Dirty = false; g.Sent = Time.unscaledTime; var o = new JObject { ["t"] = "state", ["m"] = Match.Id, ["id"] = g.Id, ["did"] = g.Did, ["choose"] = g.Round.Options?.Show == true, ["s"] = JObject.FromObject(g.Round.Save()) }; g.Did = null; if (Hosting) Cast(o); else link?.Send(o); }
        }
        /// <summary>A golfer somewhere else did something: where the ball lies now, and the card. False when it can't be true.</summary>
        bool Heard(Golfer g, JObject o)
        {
            CourseRound.Saved s; try { s = o["s"].ToObject<CourseRound.Saved>(); } catch (Exception e) when (e is Newtonsoft.Json.JsonException || e is NullReferenceException || e is FormatException || e is OverflowException) { return false; } if (!g.Round.Fits(s)) return false; string did = (string)o["did"]; bool choose = (bool?)o["choose"] == true;
            if (app.Watching(g)) g.Later = (s, did, choose); else app.Heard(g, s, did, choose); return true;
        }
        /// <summary>A golfer somewhere else hit a shot. It flies here the way it flew there.</summary>
        bool Seen(Golfer g, JObject o) { var (c, s) = Unpack(o); if (c == null) return false; if (!Hosting && (string)turn?["id"] == g.Id) TakeTurn(); s.PlayerId = g.Id; app.Watch(g, c, s); return true; }
        /// <summary>A shot of a golfer at this PC, for the others.</summary>
        public void Hit(Golfer g, Shot s, CourseShot c)
        {
            if (Hosting ? links.Count == 0 : link == null) return; int n = c.Path.Length; var f = new float[n * 4]; for (int i = 0; i < n; i++) { f[i * 4] = c.Path[i].x; f[i * 4 + 1] = c.Path[i].y; f[i * 4 + 2] = c.Path[i].z; f[i * 4 + 3] = c.Times[i]; } var b = new byte[n * 16]; Buffer.BlockCopy(f, 0, b, 0, b.Length); double R(double v) => Math.Round(v, 3);
            var o = new JObject { ["t"] = "shot", ["m"] = Match.Id, ["id"] = g.Id, ["shot"] = s.Id, ["club"] = s.Club, ["path"] = Convert.ToBase64String(b), ["land"] = c.Landing, ["surface"] = c.Surface, ["lie"] = c.FromLie, ["hit"] = c.HitWhat, ["tree"] = c.HitTree, ["house"] = c.HitBuilding, ["holed"] = c.Holed, ["out"] = c.OutOfBounds, ["treeAt"] = c.TreeAt, ["hits"] = new JArray(c.Hits.Take(200).Select(h => new JArray(h.at, h.what, R(h.speed)))), ["launch"] = new JArray(R(s.Launch.BallSpeedMph), R(s.Launch.LaunchDeg), R(s.Launch.DirectionDeg), R(s.Launch.SpinRpm), R(s.Launch.SpinAxisDeg)), ["numbers"] = new JArray(R(s.Carry), R(s.Total), R(s.Offline), R(s.ApexFt), R(s.Descent), s.ClubSpeed == null ? null : (JToken)R(s.ClubSpeed.Value), s.Smash == null ? null : (JToken)R(s.Smash.Value)), ["wind"] = new JArray(R(c.WindLong), R(c.WindSide)) };
            if (Hosting) Cast(o); else link.Send(o);
        }
        static (CourseShot, Shot) Unpack(JObject o)
        {
            try
            {
                var b = Convert.FromBase64String((string)o["path"]); int n = b.Length / 16; if (n < 1 || n > 12000 || b.Length % 16 != 0) return default; var f = new float[n * 4]; Buffer.BlockCopy(b, 0, f, 0, b.Length); var c = new CourseShot { Path = new Vector3[n], Times = new float[n] };
                for (int i = 0; i < n; i++) { for (int k = 0; k < 4; k++) if (float.IsNaN(f[i * 4 + k]) || Math.Abs(f[i * 4 + k]) > 20000) return default; c.Path[i] = new Vector3(f[i * 4], f[i * 4 + 1], f[i * 4 + 2]); c.Times[i] = f[i * 4 + 3]; if (i > 0 && c.Times[i] < c.Times[i - 1]) return default; } if (c.Times[n - 1] - c.Times[0] > 90) return default;
                bool Y(string k) => (bool?)o[k] == true; string S(string k) { string v = (string)o[k]; return CourseRound.IsLie(v) ? v : "rough"; } double D(JToken t) { double v = (double?)t ?? 0; return double.IsNaN(v) || double.IsInfinity(v) ? 0 : Math.Max(-20000, Math.Min(20000, v)); } double? M(JToken t) => t == null || t.Type == JTokenType.Null ? (double?)null : D(t);
                c.Landing = Mathf.Clamp((int?)o["land"] ?? 0, 0, n - 1); c.From = c.Path[0]; c.Rest = c.Path[n - 1]; c.Surface = S("surface"); c.FromLie = S("lie"); c.HitWhat = Short((string)o["hit"], 40); c.HitTree = Y("tree"); c.HitBuilding = Y("house"); c.Holed = Y("holed"); c.OutOfBounds = Y("out"); c.TreeAt = Mathf.Clamp((int?)o["treeAt"] ?? -1, -1, n - 1); c.WindLong = (float)D(o["wind"]?[0]); c.WindSide = (float)D(o["wind"]?[1]);
                foreach (var h in ((o["hits"] as JArray) ?? new JArray()).Take(200)) { string what = Short((string)h[1], 60); if (!string.IsNullOrEmpty(what)) c.Hits.Add((Mathf.Clamp((int)h[0], 0, n - 1), what, (float)D(h[2]))); } string club = (string)o["club"]; if (!Club.IsType(club)) club = "I7"; string id = Short((string)o["shot"], 60); if (string.IsNullOrEmpty(id)) return default; var l = o["launch"]; var r = o["numbers"];
                return (c, new Shot { Id = id, Club = club, Device = "Online", Ts = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Launch = new LaunchData { BallSpeedMph = D(l?[0]), LaunchDeg = D(l?[1]), DirectionDeg = D(l?[2]), SpinRpm = D(l?[3]), SpinAxisDeg = D(l?[4]) }, Carry = D(r?[0]), Total = D(r?[1]), Offline = D(r?[2]), ApexFt = D(r?[3]), Descent = D(r?[4]), ClubSpeed = M(r?[5]), Smash = M(r?[6]) });
            }
            catch (Exception e) when (e is FormatException || e is ArgumentException || e is InvalidCastException || e is OverflowException || e is NullReferenceException || e is InvalidOperationException) { return default; }
        }

        // ---------------- The end ----------------
        /// <summary>Leaves the game, or closes it for everyone. The players at this PC can finish their round.</summary>
        public static void Stop(string why = null, bool quit = false)
        {
            var o = Now; if (o == null) return; Now = null; o.over = true; Error = why; o.fetch?.Cancel(); foreach (var l in o.links) { l.Send(new JObject { ["t"] = "bye" }); l.End(); } if (o.link != null) { o.link.Gone = null; o.link.Send(new JObject { ["t"] = "leave" }); o.link.End(); } o.door?.Dispose(); o.finder?.Dispose(); var r = o.router; if (r?.Opened == true) { var t = Task.Run(r.Close); if (quit) t.Wait(2500); }
            if (quit) { Thread.Sleep(150); return; } Debug.Log("[online] ended" + (why == null ? "" : ": " + why)); Match.Together = false; Match.Pins = null; Match.PinName = null; foreach (var g in Match.All) { if (g.Here) { g.Name = g.Asked ?? g.Name; g.Asked = null; continue; } g.LinkId = null; g.Away = true; g.Coming = false; g.Later = null; } Match.All.RemoveAll(g => !g.Here && g.Round == null); o.app.OnlineEnded(why); o.app.Hud.Lobby.Ended(why);
        }
    }
}
