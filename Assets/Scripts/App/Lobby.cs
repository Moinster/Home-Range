using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using HomeRange.Net;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The pages for playing with others: join a game, the room before the first tee, and who is in the round.</summary>
    public class Lobby
    {
        enum Page { None, Join, Room, Players }
        readonly RangeApp app; readonly VisualElement root; VisualElement scrim; ScrollView body; Page page; bool stale, hostRows; string address, password = "", routerAsked; Vector2 scroll; Finder finder; readonly Dictionary<string, (JObject about, float seen)> found = new Dictionary<string, (JObject, float)>(); readonly Dictionary<Golfer, string> typed = new Dictionary<Golfer, string>(); Label part; VisualElement partBar;
        public Lobby(RangeApp app, VisualElement root) { this.app = app; this.root = root; }
        public bool IsOpen => page != Page.None;
        /// <summary>Joining, or waiting to start: a swing at the range behind it leaves the page alone.</summary>
        public bool Joining => page == Page.Join || page == Page.Room;
        public void Join() { address ??= app.Options.joinAddress ?? ""; Online.Error = null; Match.Ready(app.Options); Show(Page.Join); }
        public void Room() { Show(Page.Room); }
        public void Players() { Match.Ready(app.Options); hostRows = false; Show(Page.Players); }
        public void Refresh() => stale = true;
        public void Close() { Commit(); page = Page.None; Look(false); scrim?.RemoveFromHierarchy(); scrim = null; app.Hud.Refresh(); }
        public void Back()
        {
            if (page == Page.Room) { Leave(); return; } if (page == Page.Join) { if (Online.IsGuest) Online.Stop(); Close(); app.Hud.Start.Open(); return; } if (hostRows) { hostRows = false; Draw(); return; } Close();
        }
        void Leave() => app.Hud.Ask("Leave this game?", "The others play on without you. You can join again later.", "Leave the game", _ => { Online.Stop(); Close(); if (app.Round == null) app.Hud.Start.Open(); });
        /// <summary>The game online is over: say why on the page that was open.</summary>
        public void Ended(string why) { if (page == Page.Room) { if (why != null) Show(Page.Join); } else Refresh(); }

        void Show(Page p) { app.Hud.Start.Close(); app.Hud.Menu.Close(); app.Hud.Pins.Close(); Ui.CloseList(root); if (page != p) scroll = Vector2.zero; page = p; Look(p == Page.Join); Draw(); }
        /// <summary>Asks around on the home network for as long as the page is open.</summary>
        void Look(bool on)
        {
            if (!on) { finder?.Dispose(); finder = null; return; } if (finder != null) return; lock (found) found.Clear();
            finder = Finder.Look(Online.FindPort, (ip, a) => { if ((string)a["app"] != "Home Range" || !((int?)a["port"] is int port) || port < 1 || port > 65535) return; lock (found) { if (found.Count > 200) return; string k = ip + ":" + port; bool same = found.TryGetValue(k, out var was) && JToken.DeepEquals(was.about, a); found[k] = (a, Environment.TickCount / 1000f); if (!same) stale = true; } });
        }
        bool Typing => root.panel?.focusController?.focusedElement is VisualElement f && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null);
        void Tick()
        {
            if (!IsOpen) return; if (part != null && Online.Now?.Fetching == true) { float p = Online.Now.Part; part.text = Progress(); partBar.style.width = Length.Percent(p * 100); }
            if (page == Page.Join) lock (found) foreach (var k in found.Where(x => Environment.TickCount / 1000f - x.Value.seen > 7).Select(x => x.Key).ToList()) { found.Remove(k); stale = true; }
            if (stale && !Typing && !Input.GetMouseButton(0) && root.Q("list") == null) Draw();
        }
        string Progress() { var c = Online.Now?.Course; return c == null ? "" : $"{Online.Now.Part * c.Size / 1048576f:0.0} of {c.Size / 1048576f:0.0} MB"; }

        void Draw()
        {
            Commit(); stale = false; if (body != null) scroll = body.scrollOffset; scrim?.RemoveFromHierarchy(); part = null; scrim = Ui.Box(root, "scrim"); scrim.name = "lobby"; Ui.Fill(scrim); scrim.style.backgroundColor = new Color(.03f, .055f, .04f, .88f); scrim.style.alignItems = Align.Center; scrim.style.justifyContent = Justify.Center; scrim.schedule.Execute(Tick).Every(150);
            var card = Ui.Box(scrim, "card"); card.style.width = 680; card.style.maxHeight = Length.Percent(94); Ui.Text(card, page == Page.Join ? "Join a game" : page == Page.Room ? Online.Now?.Name ?? "Online game" : "Players and online", "menutitle"); body = new ScrollView(); body.style.flexShrink = 1; card.Add(body); var foot = Ui.Row(card, null, Justify.FlexEnd); foot.style.marginTop = 16; foot.style.flexShrink = 0;
            if (page == Page.Join) JoinPage(body, foot); else if (page == Page.Room) RoomPage(body, foot); else PlayersPage(body, foot); var keep = scroll; var b = body; b.schedule.Execute(() => b.scrollOffset = keep); root.Q("dialog")?.BringToFront(); app.Hud.ToastFront();
        }
        static TextField Live(VisualElement p, string id, string value, float width, Action<string> set, bool hidden = false) { var f = new TextField { value = value ?? "", name = id, isPasswordField = hidden, maxLength = 100 }; f.AddToClassList("field"); f.style.width = width; p.Add(f); f.RegisterValueChangedCallback(e => set(e.newValue)); return f; }
        static VisualElement Line(VisualElement c, string text) { var r = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r, text, "optlabel"); return r; }
        static Label Warn(VisualElement c, string text) { var l = Ui.Text(c, text, "para"); l.style.color = Ui.Warn; return l; }

        // ---- The people at this PC ----
        /// <summary>Takes over names that were typed but not finished with Enter.</summary>
        public void Commit() { if (typed.Count == 0) return; var l = typed.ToList(); typed.Clear(); foreach (var (g, n) in l.Select(x => (x.Key, x.Value))) if (Match.All.Contains(g) && !string.IsNullOrWhiteSpace(n) && Golfer.Clean(n) != (g.Asked ?? g.Name)) app.RenamePlayer(g, n); }
        /// <summary>One line for each player at this PC. tees: the choices, or null when they can't be picked here.</summary>
        public void PlayerRows(VisualElement c, string[] tees, bool firstToo, Action redraw)
        {
            Match.Ready(app.Options); var here = Match.Here.ToList(); for (int i = 0; i < here.Count; i++)
            {
                var g = here[i]; string id = "player/" + i; var r = Ui.Row(c, "optrow"); r.style.flexWrap = Wrap.Wrap; Ui.Swatch(r, g.Color); var f = Live(r, id + "/name", g.Asked ?? g.Name, 170, v => typed[g] = v); f.maxLength = 20; f.RegisterCallback<FocusOutEvent>(e => Commit());
                if (tees != null && (i > 0 || firstToo)) { var names = tees.ToList(); if (g.Tees == null || !names.Contains(g.Tees)) g.Tees = here[0].Tees != null && names.Contains(here[0].Tees) ? here[0].Tees : names[Mathf.Min(1, names.Count - 1)]; Ui.Pick(r, id + "/tees", names, names.IndexOf(g.Tees), n => { g.Tees = names[n]; redraw(); }, "Tees: "); }
                string hand = g.Hand ?? app.Store.Settings.Handed; Ui.Pick(r, id + "/hand", new[] { "Right-handed", "Left-handed" }, hand == "LH" ? 1 : 0, n => { app.TurnHand(g, n == 1 ? "LH" : "RH"); redraw(); }); if (here.Count > 1) Ui.Btn(r, "Remove", false, () => { app.RemovePlayer(g); redraw(); }, "plain", id + "/remove");
            }
            Ui.Btn(c, "Add a player", false, () => { app.AddPlayer(); redraw(); }, "plain", "addplayer").style.alignSelf = Align.FlexStart;
            if (here.Count > 1) Ui.Text(c, $"You take turns at this PC and share its launch monitor and bag. Only {here[0].Name}'s shots count in the statistics; the others are kept with their names.", "note");
        }
        // ---- Hosting ----
        /// <summary>The choices for a game that others can join.</summary>
        public void HostRows(VisualElement c, Action redraw)
        {
            var o = app.Options; void Set(Action a) { a(); o.Save(); redraw(); }
            Live(Line(c, "Name of the game"), "hostname", o.hostName ?? "", 220, v => o.hostName = v); Live(Line(c, "Password (optional)"), "hostpassword", Online.Password, 220, v => Online.Password = v); Live(Line(c, "Port"), "hostport", o.hostPort.ToString(), 90, v => { if (int.TryParse(v, out int p) && p >= 1024 && p <= 65535) o.hostPort = p; });
            Ui.Choice(Line(c, "Order of play"), "order", new[] { "Take turns", "Everyone at once" }, o.hostTogether ? 1 : 0, i => Set(() => o.hostTogether = i == 1));
            Ui.Choice(Line(c, "Players may download the course from you"), "share", new[] { "Yes", "No" }, o.hostShare ? 0 : 1, i => Set(() => o.hostShare = i == 0));
            Ui.Choice(Line(c, "Open the port in my router"), "router", new[] { "Yes", "No" }, o.hostRouter ? 0 : 1, i => Set(() => o.hostRouter = i == 0));
            Ui.Text(c, "Players connect straight to this PC. On your home network that works at once; Windows may ask to let Home Range through. For players elsewhere the port has to be open in your router: let the game ask the router, or forward the TCP port to this PC yourself. The game closes the port again when you stop hosting.", "note");
        }
        /// <summary>Opens the game for others. Returns what went wrong, or null.</summary>
        public string Host() { Commit(); app.Options.Save(); return Online.Host(app); }

        // ---- Pages ----
        void JoinPage(VisualElement c, VisualElement foot)
        {
            var on = Online.Now; bool calling = on != null && !on.Hosting && on.State != "password"; if (Online.Error != null) Warn(c, Online.Error).name = "joinerror";
            Ui.Text(c, "Games on your home network", "optlabel"); KeyValuePair<string, (JObject about, float seen)>[] l; lock (found) l = found.OrderBy(x => x.Key).ToArray(); var seen = new HashSet<string>();
            foreach (var x in l) { var a = x.Value.about; string key = x.Key; string S(string k) { string v = new string(((string)a[k] ?? "").Where(ch => !char.IsControl(ch)).ToArray()); return v.Length > 40 ? v.Substring(0, 40) : v; } if (!seen.Add(S("name") + a["port"] + S("course"))) continue; var r = Ui.Row(c, "optrow", Justify.SpaceBetween); var t = Ui.Box(r); t.style.flexShrink = 1; Ui.Text(t, S("name"), "coursename"); Ui.Text(t, $"{(S("course") == "" ? "Choosing a course" : S("course"))}  ·  {(int?)a["players"] ?? 0} player{((int?)a["players"] == 1 ? "" : "s")}{((bool?)a["pass"] == true ? "  ·  password" : "")}", "courseplace"); var b = Ui.Btn(r, "Join", false, () => { address = key; Go(); }, "accent", "join/" + a["port"]); b.SetEnabled(!calling); }
            if (l.Length == 0) Ui.Text(c, "Looking… Nothing found so far.", "note");
            var ad = Line(c, "Or the host's address"); ad.style.marginTop = 10; Live(ad, "joinaddress", address, 300, v => address = v); Ui.Text(c, $"The host sees it under Menu, Players and online. Without a port, {Wire.DefaultPort} is used.", "note"); Live(Line(c, "Password, if there is one"), "joinpassword", password, 220, v => password = v);
            Ui.Text(c, "Playing at this PC", "optlabel").style.marginTop = 14; PlayerRows(c, null, false, Draw); if (calling) Ui.Text(c, "Connecting…", "para");
            Ui.Btn(foot, "Back", false, Back, "plain", "joinback"); Ui.Btn(foot, "Join", false, Go, "accent", "joingo").SetEnabled(!calling);
        }
        void Go()
        {
            Commit(); if (!Wire.Address((address ?? "").Trim(), out string h, out int p)) { Online.Error = "Type the address the host gave you, such as 192.168.1.20 or 192.168.1.20:9210."; Draw(); return; } app.Options.joinAddress = address.Trim(); app.Options.Save();
            void Do() { Online.Join(app, h, p, password); Draw(); } if (Online.IsHost && Online.Now.PCs > 0) app.Hud.Ask("Close your own game?", "You are hosting. It closes for everyone who joined.", "Close it and join", _ => Do()); else Do();
        }
        void RoomPage(VisualElement c, VisualElement foot)
        {
            var on = Online.Now; if (!Online.IsGuest) { Ui.Text(c, "The game is over.", "para"); Ui.Btn(foot, "Back", false, () => { Close(); if (app.Round == null) app.Hud.Start.Open(); }, "plain", "roomback"); return; }
            var q = on.Course; if (on.Waiting || q == null) Ui.Text(c, "The host is choosing a course. One moment…", "para");
            else
            {
                Ui.Text(c, q.name, "coursename"); Ui.Text(c, $"{q.place}  ·  {q.holes} holes, par {q.par}", "courseplace"); if (on.Looking) Ui.Text(c, "Looking whether you have this course…", "para");
                else if (on.Folder == null)
                {
                    string size = $"{q.Size / 1048576f:0.0} MB"; if (on.Fetching) { Ui.Text(c, "Downloading the course from the host", "para"); var rail = Ui.Box(c); rail.style.height = 8; rail.style.marginTop = rail.style.marginBottom = 8; rail.style.backgroundColor = new Color(1, 1, 1, .15f); partBar = Ui.Box(rail); partBar.style.height = 8; partBar.style.backgroundColor = Ui.Good; partBar.style.width = Length.Percent(on.Part * 100); part = Ui.Text(c, Progress(), "note"); }
                    else if (on.CanFetch) Ui.Text(c, $"You don't have this version of the course. You can download it straight from the host ({size}).", "para").name = "needcourse";
                    else { Warn(c, "You don't have this course, and the host has turned downloads off. Get it somewhere else, put its folder in your courses folder, and press Look again. It has to be the same version as the host's.").name = "nocourse"; }
                    if (on.FetchSays != null && !on.Fetching) Warn(c, on.FetchSays);
                }
                else Ui.Text(c, "You have this course.", "note");
            }
            if (on.People.Count > 0) { Ui.Text(c, "In the game", "optlabel").style.marginTop = 12; Ui.Text(c, string.Join(",  ", on.People.Take(60).Select(x => x.name)) + (on.People.Count > 60 ? $" and {on.People.Count - 60} more" : ""), "para"); }
            Ui.Text(c, "Playing at this PC", "optlabel").style.marginTop = 14; PlayerRows(c, q?.tees, true, Draw);
            Ui.Btn(foot, "Leave", false, Leave, "plain", "roomleave"); if (on.Waiting || q == null || on.Looking) return;
            if (on.Folder != null) Ui.Btn(foot, "Tee off", false, () => { Commit(); on.Play(); }, "accent", "roomplay"); else if (on.Fetching) Ui.Btn(foot, "Stop the download", false, on.StopFetch, "plain", "roomstop");
            else { Ui.Btn(foot, "Open my courses folder", false, () => { Directory.CreateDirectory(Studio.Home); if (RangeApp.Arg("-capture") == null) Application.OpenURL("file:///" + Studio.Home.Replace('\\', '/')); }, "plain", "roomfolder"); Ui.Btn(foot, "Look again", false, on.LookFor, "plain", "roomlook"); if (on.CanFetch) Ui.Btn(foot, "Download the course", false, on.Fetch, "accent", "roomfetch"); }
        }
        void PlayersPage(VisualElement c, VisualElement foot)
        {
            var on = Online.Now; if (Online.Error != null && on == null) Warn(c, Online.Error); Ui.Text(c, "At this PC", "optlabel"); PlayerRows(c, null, false, Draw);
            var far = Match.All.Where(g => !g.Here).ToList(); if (far.Count > 0) { Ui.Text(c, "At other PCs", "optlabel").style.marginTop = 14; foreach (var g in far) { var r = Ui.Row(c, "optrow", Justify.SpaceBetween); var n = Ui.Row(r); Ui.Swatch(n, g.Color); Ui.Text(n, g.Name + "  ·  " + Match.Where(g), "para"); if (Online.IsHost) Ui.Btn(r, "Remove", false, () => app.Hud.Ask($"Take {g.Name} out of the game?", "Everyone at that PC leaves with them.", "Remove", _ => { Online.Now?.Remove(g); Draw(); }), "plain", "kick/" + g.Name); } }
            if (Online.IsHost)
            {
                Ui.Text(c, "You are hosting", "optlabel").style.marginTop = 14; string near = Companion.Address() + ":" + on.Port, away = on.Outside == null ? null : on.Outside + ":" + on.Port;
                void Give(string what, string a, string id) { var r = Line(c, what + "  " + a); Ui.Btn(r, "Copy", false, () => { GUIUtility.systemCopyBuffer = a; app.Hud.Say("Copied"); }, "plain", id); } Give("On your home network:", near, "copynear");
                if (app.Options.hostRouter) { if (on.RouterSays == null) Ui.Text(c, "Asking your router to open the port…", "note"); else if (on.RouterSays != "") Warn(c, on.RouterSays); else if (on.Behind) Warn(c, "The port is open in your router, but your internet provider shares one address between several homes, so players elsewhere can't reach you. A private network such as a VPN between you gets around that."); else if (away != null) Give("From elsewhere:", away, "copyaway"); }
                else Ui.Text(c, $"For players elsewhere, forward TCP port {on.Port} in your router to this PC and give them your internet address.", "note");
                Ui.Choice(Line(c, "Players may download the course from you"), "share", new[] { "Yes", "No" }, on.Share ? 0 : 1, i => { app.Options.hostShare = on.Share = i == 0; app.Options.Save(); Draw(); }); Ui.Btn(foot, "Stop hosting", false, () => app.Hud.Ask("Stop hosting?", "The game closes for the others. They can finish their round on their own.", "Stop hosting", _ => { Online.Stop(); Draw(); }), "danger", "stophost");
            }
            else if (Online.IsGuest) { Ui.Text(c, on.State == "lost" ? "The connection to the host is gone. Trying again…" : "You are in " + on.Name + ". The host sets the rules, the weather and the pins.", "para").style.marginTop = 14; Ui.Btn(foot, "Leave the game", false, () => app.Hud.Ask("Leave this game?", "You can finish your round on your own.", "Leave the game", _ => { Online.Stop(); Draw(); }), "danger", "leavegame"); }
            else if (app.Round != null) { if (!hostRows) { var b = Ui.Btn(c, "Let others join online", false, () => { hostRows = true; Online.Error = null; Draw(); }, "plain", "openhost"); b.style.marginTop = 14; b.style.alignSelf = Align.FlexStart; } else { Ui.Text(c, "Host this round", "optlabel").style.marginTop = 14; HostRows(c, Draw); Ui.Btn(foot, "Start hosting", false, () => { Online.Error = Host(); hostRows = Online.Error != null; Draw(); }, "accent", "starthost"); } }
            Ui.Btn(foot, "Done", false, Close, "plain", "playersdone");
        }
    }
}
