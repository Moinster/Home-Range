using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The range screen: tabs on top, what you're practising on the left, the shot on the right, clubs and views below.</summary>
    [RequireComponent(typeof(UIDocument))]
    public class Hud : MonoBehaviour
    {
        static readonly (string id, string name)[] CourseViews = { ("course", "Course"), ("scorecard", "Scorecard"), ("bag", "My bag"), ("analytics", "Analytics"), ("sessions", "Sessions"), ("settings", "Golf settings") };
        (string id, string name)[] Views => app.Round != null ? CourseViews : RangeViews;
        string Home => app.Round != null ? "course" : app.Practice.Mode;
        public StartScreen Start { get; private set; }
        public PinEditor Pins { get; private set; }
        public Studio Studio { get; private set; }
        public Lobby Lobby { get; private set; }
        /// <summary>Puts something behind everything else on the screen.</summary>
        public void Behind(VisualElement e) => root.Insert(0, e);
        public void ToastFront() => toast.BringToFront();
        static readonly (string id, string name)[] RangeViews = { ("range", "Range"), ("matrix", "Wedge matrix"), ("driving", "Driving"), ("target", "Target game"), ("bag", "My bag"), ("analytics", "Analytics"), ("sessions", "Sessions"), ("settings", "Golf settings") };
        RangeApp app; VisualElement root, nav, mode, side, bottom, pageBox; ScrollView sideBody, pageBody; Label status, dot, corner, toast, fly; float flyEnd; Page page; float next, toastEnd; bool dirty = true; string sideTab = "Shot", view = "range";
        public Menu Menu { get; private set; }
        public string View => view;
        bool Typing => root.panel?.focusController?.focusedElement is VisualElement f && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null);
        /// <summary>Something is open that wants the keys and the mouse.</summary>
        public bool Busy => Menu.IsOpen || Start.IsOpen || Pins.IsOpen || Studio.IsOpen || Lobby.IsOpen || page != null || root.Q("dialog") != null || root.Q("list") != null;

        public void Init(RangeApp app)
        {
            this.app = app; view = Home; root = GetComponent<UIDocument>().rootVisualElement; root.name = "hudroot"; root.style.flexGrow = 1; root.pickingMode = PickingMode.Ignore;
            pageBox = Ui.Box(root, "page"); Ui.Fill(pageBox, 70); pageBox.style.left = pageBox.style.right = pageBox.style.bottom = 20; pageBox.style.display = DisplayStyle.None; pageBody = new ScrollView(); pageBody.style.flexGrow = 1; pageBox.Add(pageBody);
            mode = Ui.Box(root, "panel"); mode.style.position = Position.Absolute; mode.style.left = 20; mode.style.top = 72; mode.style.width = 400;
            side = Ui.Box(root, "panel"); side.style.position = Position.Absolute; side.style.right = 20; side.style.top = 72; side.style.width = 344; side.style.maxHeight = Length.Percent(81);
            bottom = Ui.Row(root, "bar", Justify.SpaceBetween); bottom.style.position = Position.Absolute; bottom.style.bottom = 20; bottom.style.left = 20; bottom.style.right = 20;
            var head = Ui.Row(root, null, Justify.SpaceBetween); head.pickingMode = PickingMode.Ignore; head.style.position = Position.Absolute; head.style.top = 18; head.style.left = 20; head.style.right = 20;
            nav = Ui.Row(head); var right = Ui.Row(head); corner = Ui.Text(right, "", "corner"); var pill = Ui.Row(right, "pill"); dot = Ui.Text(pill, "●", "dot"); status = Ui.Text(pill, "", "status");
            Menu = new Menu(app, root); Start = new StartScreen(app, root); Pins = new PinEditor(app, root); Studio = new Studio(app, root); Lobby = new Lobby(app, root); toast = Ui.Text(root, "", "toast"); toast.style.position = Position.Absolute; toast.style.top = 80; toast.style.left = Length.Percent(50); toast.style.translate = new Translate(Length.Percent(-50), 0); toast.style.display = DisplayStyle.None; toast.pickingMode = PickingMode.Ignore;
            fly = Ui.Text(root, "", "pill"); fly.name = "flyhelp"; fly.pickingMode = PickingMode.Ignore; fly.style.position = Position.Absolute; fly.style.bottom = 24; fly.style.left = Length.Percent(50); fly.style.translate = new Translate(Length.Percent(-50), 0); fly.style.color = Ui.Ink; fly.style.fontSize = 15; fly.style.display = DisplayStyle.None; app.Rig.SpeedChanged += () => Fly($"Speed {app.Rig.Speed * 2.237f:0} mph", 1.5f);
            ApplyOptions();
        }
        /// <summary>The keys of the free camera, for the first seconds of a flight.</summary>
        public void FlyHelp() => Fly("Mouse: look    W A S D: fly    E and Q: up and down    Shift: faster    Wheel: speed    Esc: back", 9);
        void Fly(string text, float seconds) { fly.text = text; fly.style.display = DisplayStyle.Flex; flyEnd = Time.unscaledTime + seconds; }
        public void ApplyOptions() { GetComponent<UIDocument>().panelSettings.scale = new[] { .85f, 1f, 1.25f }[app.Options.uiSize]; corner.style.display = app.Options.showFps ? DisplayStyle.Flex : DisplayStyle.None; Refresh(); }
        /// <summary>Draw everything again at the next frame.</summary>
        public void Refresh() => dirty = true;
        public void Say(string text) { toast.text = text; toast.BringToFront(); toast.style.display = DisplayStyle.Flex; toastEnd = Time.unscaledTime + 5; }
        public void ShowSide(string tab) { sideTab = tab; Refresh(); }

        public void Go(string v)
        {
            view = v; page = v == "analytics" ? new AnalyticsPage(app) : v == "sessions" ? new SessionsPage(app) : v == "bag" ? new BagPage(app) : v == "settings" ? new SettingsPage(app) : v == "scorecard" ? new ScorecardPage(app) : (Page)null; pageBody.scrollOffset = Vector2.zero; pageBody.Clear();
            if (page == null && app.Round == null) { app.Practice.SetMode(v); app.Dress(); } Refresh();
        }
        /// <summary>A real swing always comes to the front, unless you're in the middle of typing.</summary>
        public void ShowRange() { if (Typing || Studio.IsOpen || Lobby.Joining || root.Q("dialog") != null) return; Menu.Close(); Start.Close(); Pins.Close(); if (Lobby.IsOpen) Lobby.Close(); Ui.CloseList(root); if (page != null) Go(Home); }
        public void Back() { if (Ui.CloseList(root)) return; var d = root.Q("dialog"); if (d != null) { d.RemoveFromHierarchy(); return; } if (Pins.IsOpen) { Pins.Close(); return; } if (Studio.IsOpen) { Studio.Back(); return; } if (Lobby.IsOpen) { Lobby.Back(); return; } if (Start.IsOpen) { Start.Back(); return; } if (Menu.IsOpen || page == null) Menu.Back(); else Go(Home); }

        public void Loading() { var s = Ui.Box(root, "scrim"); Ui.Fill(s); s.style.alignItems = Align.Center; s.style.justifyContent = Justify.Center; Ui.Text(s, "Loading…", "starttitle"); }

        /// <summary>Ask before something that can't be undone, or for a name.</summary>
        public void Ask(string title, string text, string yes, Action<string> done, string input = null, bool danger = false)
        {
            root.Q("dialog")?.RemoveFromHierarchy(); var s = Ui.Box(root, "scrim"); s.name = "dialog"; Ui.Fill(s); s.style.alignItems = Align.Center; s.style.justifyContent = Justify.Center; var c = Ui.Box(s, "card"); c.style.backgroundColor = new Color(.07f, .1f, .09f); Ui.Text(c, title, "menutitle"); if (text != null) Ui.Text(c, text, "para");
            TextField f = null; if (input != null) { f = Ui.Field(c, "dialogtext", input, _ => { }); f.isDelayed = false; }
            var r = Ui.Row(c, null, Justify.FlexEnd); r.style.marginTop = 18; Ui.Btn(r, "Cancel", false, () => s.RemoveFromHierarchy(), "plain"); Ui.Btn(r, yes, false, () => { string v = f?.value; s.RemoveFromHierarchy(); done(v); }, danger ? "danger" : "accent", "dialogyes");
        }
        public void AskNewSession() { if (!app.Source.Connected) { Say("Start the Home Range app first (start.bat)"); return; } Ask("New session", "Name it, or keep the date.", "Start session", n => { app.ClearShots(); app.Store.NewSession(string.IsNullOrWhiteSpace(n) ? null : n.Trim()); }, DateTime.Now.ToString("MMM d") + " practice"); }

        void Update()
        {
            if (app == null) return;
            if (Time.unscaledTime > next) { next = Time.unscaledTime + 1; corner.text = $"{app.Quality.Fps:0} fps  ·  {AutoQuality.Names[app.Quality.Level]}"; }
            if (toastEnd > 0 && Time.unscaledTime > toastEnd) { toastEnd = 0; toast.style.display = DisplayStyle.None; }
            if (flyEnd > 0 && (Time.unscaledTime > flyEnd || app.Rig.View != CameraRig.Mode.Free)) { flyEnd = 0; fly.style.display = DisplayStyle.None; }
            if (dirty && !Input.GetMouseButton(0)) { dirty = false; Draw(); }        // not halfway through a click
        }

        void Draw()
        {
            var s = app.Source; status.text = s.Status; dot.style.color = !s.Connected ? new Color(1, .45f, .4f) : s.Status.StartsWith("Waiting") || s.Status.StartsWith("Port") || s.Status.Contains("not ready") ? new Color(1, .8f, .35f) : new Color(.45f, .9f, .5f);
            nav.Clear(); Ui.Btn(nav, "Menu", false, () => Menu.Open(), "menubtn"); var tabs = Ui.Row(nav, "nav"); foreach (var (id, name) in Views) { string v = id; Ui.Btn(tabs, name, v == view, () => Go(v), "tab", "view/" + v); }
            bool range = page == null; pageBox.style.display = range ? DisplayStyle.None : DisplayStyle.Flex; bottom.style.display = range ? DisplayStyle.Flex : DisplayStyle.None;
            bool free = range && app.Rig.View == CameraRig.Mode.Free; nav.style.visibility = status.parent.style.visibility = free ? Visibility.Hidden : Visibility.Visible; if (free) { bottom.style.display = mode.style.display = side.style.display = DisplayStyle.None; Menu.Refresh(); return; }      // nothing in front of the view
            if (range) { DrawBottom(); DrawMode(); DrawSide(); } else { mode.style.display = side.style.display = DisplayStyle.None; if (!Typing) { pageBody.Clear(); page.Draw(pageBody); } else dirty = true; }
            Menu.Refresh();
        }

        /// <summary>The clubs to choose from: those in the bag, and on a course always something to putt with.</summary>
        public static IEnumerable<string> Hand(GolfSettings g, bool putter) => !putter || g.Bag.Any(c => MyBag.TypeOf(c) == "PT") ? g.Bag : g.Bag.Append(MyBag.Any("PT"));
        void DrawBottom()
        {
            bottom.Clear(); var clubs = Ui.Row(bottom); clubs.style.flexWrap = Wrap.Wrap; clubs.style.flexGrow = clubs.style.flexShrink = 1; clubs.style.flexBasis = 0; foreach (var c in Hand(app.Store.Settings, app.Round != null)) Ui.Btn(clubs, Club.Tag(c), c == app.Source.ClubId, () => app.Practice.SelectClub(c), "club", "club/" + c);
            var right = Ui.Row(bottom); right.style.flexShrink = 0; var balls = app.Store.Settings.Balls.ToList(); if (!balls.Contains(app.Store.Ball)) balls.Add(app.Store.Ball); Ui.Pick(right, "ball", balls, balls.IndexOf(app.Store.Ball), i => app.Store.SelectBall(balls[i]));
            foreach (CameraRig.Mode m in Enum.GetValues(typeof(CameraRig.Mode))) Ui.Btn(right, m.ToString(), app.Rig.View == m, () => app.SetView(m), "club"); var again = Ui.Btn(right, "Replay", false, app.ReplayLast, "plain", "replay"); again.SetEnabled(app.CanReplay); Ui.Btn(right, "Demo shot", false, app.Demo, "accent");
        }

        // ---------------- Left: what you're practising ----------------
        void DrawMode()
        {
            mode.Clear(); var p = app.Practice; mode.style.display = DisplayStyle.Flex;
            if (app.Round != null) CourseHole(app.Round); else if (p.Mode == "matrix") Matrix(p); else if (p.Mode == "driving") Driving(p); else if (p.Mode == "target") Target(p);
            else
            {
                var l = Practice.Real(p.Session.Where(s => s.Key == app.Source.ClubId && !s.Excluded)); if (l.Count < 2) { mode.style.display = DisplayStyle.None; return; }
                var c = Metric.Of("carry").Over(l); Ui.Text(mode, $"{Club.NameOf(app.Source.ClubId)} this session  ·  {l.Count} shots", "title"); Facts((F(c.Avg), "avg carry"), ("±" + F(c.Sd), "carry spread"), ("±" + F(Metric.Of("offline").Over(l).Sd), "side spread"));
            }
        }
        static string F(double? v, int dp = 0) => Summary.Fmt(v, dp);
        void Facts(params (string v, string k)[] f) { var r = Ui.Row(mode); r.style.flexWrap = Wrap.Wrap; foreach (var (v, k) in f) { var b = Ui.Box(r, "fact"); Ui.Text(b, v, "factv"); Ui.Text(b, k, "biglabel"); } }

        void CourseHole(CourseRound r)
        {
            var h = r.Hole; var c = r.Score; bool ours = app.MyTurn(), many = Match.Several; if (many) { var who = Ui.Text(mode, Match.Ours ? Match.Turn.Name : "Waiting for " + Match.Turn.Name, "title"); who.name = "whoseturn"; who.style.color = Match.Turn.Color; } bool putt = r.Putting && !r.CountPutts; Ui.Text(mode, $"Hole {h.number}  ·  par {h.par}  ·  {h.card[r.Tees]} yd {r.Tees.ToLower()}", "title");
            if (c.Done) { var big = Ui.Row(mode); big.style.alignItems = Align.FlexEnd; Ui.Text(big, c.Total.ToString(), "big"); Ui.Text(big, CourseRound.Called(c.Total, h.par), "bigunit"); }
            else if (putt)
            {
                float ft = r.ToPin * 3, up = r.Climb * 12; var big = Ui.Row(mode); big.style.alignItems = Align.FlexEnd; Ui.Text(big, app.Ball.Flying ? "…" : ft < 10 ? $"{ft:0.0}" : $"{ft:0}", "big"); Ui.Text(big, "ft to the hole" + (Mathf.Abs(up) < 1 ? "" : $", {Mathf.Abs(up):0} in {(up > 0 ? "up" : "down")}"), "bigunit");
                Ui.Text(mode, $"Putt {c.Putts + (app.Ball.Flying ? 0 : 1)}  ·  shot {c.Total + (app.Ball.Flying ? 0 : 1)}", "para"); if (!app.Ball.Flying && app.Options.greenHelp > 1 && r.ReadText is string read) Ui.Text(mode, read, "para").style.color = Ui.Good;
            }
            else
            {
                var big = Ui.Row(mode); big.style.alignItems = Align.FlexEnd; Ui.Text(big, app.Ball.Flying ? "…" : $"{r.ToPin:0}", "big"); string climb = Mathf.Abs(r.Climb) < 2 ? "" : $", {Mathf.Abs(r.Climb):0} ft {(r.Climb > 0 ? "up" : "down")}"; Ui.Text(big, "yd to the pin" + climb, "bigunit");
                Ui.Text(mode, $"Shot {c.Strokes + c.Penalties + (app.Ball.Flying ? 0 : 1)}  ·  {r.LieText(app.Source.ClubId)}", "para"); if (!app.Ball.Flying && r.TollText(app.Source.ClubId) is string toll) Ui.Text(mode, toll, "para").style.color = Ui.Warn;
                var air = Ui.Row(mode); air.name = "wind"; air.style.alignItems = Align.Center; air.style.marginTop = 4; if (HomeRange.Course.Air.Mph >= 1) WindArrow(air, Mathf.DeltaAngle(r.Heading, HomeRange.Course.Air.Toward));
                float plays = r.ToPin + r.Climb / 3 + HomeRange.Course.Air.Plays(r.ToPin, r.Heading); var say = Ui.Box(air); Ui.Text(say, "Wind: " + HomeRange.Course.Air.Words(r.Heading), "para"); if (!app.Ball.Flying && Mathf.Abs(plays - r.ToPin) >= 2) Ui.Text(say, $"Plays about {plays:0} yd", "para");
            }
            if (r.Note != null && !app.Ball.Flying) Ui.Text(mode, r.Note, "note"); if (r.Played > 0) Ui.Text(mode, $"{CourseRound.Vs(r.OverPar)} after {r.Played} hole{(r.Played > 1 ? "s" : "")}", "note");
            if (r.Options != null && r.Options.Show && !c.Done && !app.Ball.Flying && ours)
            {
                foreach (var x in r.Options.Choices) { string id = x.Id; var b = Ui.Btn(mode, CourseRound.Short(x), x == r.Options.Now, () => app.PickDrop(id), x == r.Options.Now ? null : "plain", "drop/" + id); b.style.marginLeft = 0; b.style.marginTop = 4; b.style.alignSelf = Align.FlexStart; }
                if (r.CanGoBack) { var far = Ui.Row(mode); far.style.marginTop = 4; Ui.Btn(far, "10 yd closer", false, () => app.GoBack(-9.144f), "plain", "dropcloser").style.marginLeft = 0; Ui.Btn(far, "10 yd further back", false, () => app.GoBack(9.144f), "plain", "dropfurther"); }
            }
            var row = Ui.Row(mode); row.style.marginTop = 8; row.style.flexWrap = Wrap.Wrap;
            if (many && c.Done && !(app.HoleDone && Match.Decides)) Ui.Text(row, app.HoleDone ? "The host goes on to the next hole" : "Waiting for the others", "para"); else if (!ours && !c.Done) { }
            else if (c.Done) Ui.Btn(row, (many && !Match.Alone ? Match.LastHole : r.RoundOver) ? "See the scorecard" : "Next hole", false, () => app.NextHole(), "accent", "nexthole").style.marginLeft = 0;
            else { Ui.Btn(row, "◄", false, () => app.Nudge(-1), "plain", "aimleft"); float off = r.AimOff, inch = r.AimInches; Ui.Text(row, putt ? Mathf.Abs(inch) < .5f ? "Aim: at the hole" : $"Aim: {(Mathf.Abs(inch) < 24 ? $"{Mathf.Abs(inch):0} in" : $"{Mathf.Abs(inch) / 12:0.0} ft")} {(inch > 0 ? "right" : "left")}" : Mathf.Abs(off) < .5f ? "Aim: at the pin" : $"Aim: {Mathf.Abs(off):0}° {(off > 0 ? "right" : "left")} of the pin", "para").style.marginRight = 6; Ui.Btn(row, "►", false, () => app.Nudge(1), "plain", "aimright"); }
            var undo = Ui.Btn(row, "Take back", false, app.TakeBack, "plain", "takeback"); undo.style.marginLeft = 10; undo.SetEnabled(r.CanUndo && !app.Ball.Flying && Match.Ours);
            if (r.CanDrop && ours && !app.Ball.Flying) { var drop = Ui.Btn(mode, "Take a drop", false, app.Unplayable, "plain", "unplayable"); drop.style.marginTop = 8; drop.style.marginLeft = 0; drop.style.alignSelf = Align.FlexStart; }
            if (putt && !c.Done && ours) { int n = r.PuttsFrom(r.ToPin * 3); var pick = Ui.Btn(mode, $"Pick up and count {n} putt{(n > 1 ? "s" : "")}", false, app.PickUp, "plain", "pickup"); pick.style.marginTop = 8; pick.style.marginLeft = 0; pick.style.alignSelf = Align.FlexStart; pick.SetEnabled(!app.Ball.Flying); }
            if (many) People();
        }
        Vector2 peopleAt; Golfer peopleFor;
        /// <summary>Everyone in the round, with their score and where they are. A click gives them the turn.</summary>
        void People()
        {
            var l = new ScrollView { name = "people", horizontalScrollerVisibility = ScrollerVisibility.Hidden }; l.style.maxHeight = 190; l.style.marginTop = 10; mode.Add(l); l.verticalScroller.valueChanged += v => peopleAt = l.scrollOffset; var at = peopleAt; bool turned = peopleFor != Match.Turn; peopleFor = Match.Turn; VisualElement now = null; l.schedule.Execute(() => { l.scrollOffset = at; if (turned && now != null) l.ScrollTo(now); });
            foreach (var g in Match.All) { var x = g; var b = Ui.Btn(l, "", false, () => app.GiveTurn(x), "sess", "golfer/" + g.Name); b.style.flexDirection = FlexDirection.Row; b.style.alignItems = Align.Center; b.style.justifyContent = Justify.SpaceBetween; b.style.paddingTop = b.style.paddingBottom = 4; b.style.marginLeft = b.style.marginRight = 0; if (g == Match.Turn) { now = b; b.style.backgroundColor = new Color(1, 1, 1, .14f); } if (g.Away) b.style.opacity = .5f; var a = Ui.Row(b); a.style.flexShrink = 1; Ui.Swatch(a, g.Color); Ui.Text(a, g.Name, "td"); var s = Ui.Text(b, (g.Round != null && g.Round.Played > 0 ? CourseRound.Vs(g.Round.OverPar) + "  ·  " : "") + Match.Where(g), "dimsmall"); s.style.flexShrink = 0; foreach (var e in b.Query<VisualElement>().ToList()) if (e != b) e.pickingMode = PickingMode.Ignore; }
        }

        /// <summary>Up is where the player is aiming.</summary>
        static void WindArrow(VisualElement p, float turn)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.style.width = e.style.height = 30; e.style.marginRight = 8; e.style.flexShrink = 0; p.Add(e);
            e.generateVisualContent += c => { var g = c.painter2D; float a = turn * Mathf.Deg2Rad; Vector2 At(float x, float y) => new Vector2(15 + x * Mathf.Cos(a) - y * Mathf.Sin(a), 15 + x * Mathf.Sin(a) + y * Mathf.Cos(a)); g.fillColor = new Color(.55f, .82f, 1); g.BeginPath(); g.MoveTo(At(0, -13)); g.LineTo(At(8, 0)); g.LineTo(At(2.6f, -2)); g.LineTo(At(2.6f, 12)); g.LineTo(At(-2.6f, 12)); g.LineTo(At(-2.6f, -2)); g.LineTo(At(-8, 0)); g.ClosePath(); g.Fill(); };
        }

        bool matrixSession;
        void Matrix(Practice p)
        {
            var g = app.Store.Settings; Ui.Text(mode, "Wedge matrix: average carry", "title"); Ui.Text(mode, "Pick a square, then hit shots with that club and swing.", "note"); float w = Mathf.Min(79, 316f / g.MatrixSwings.Length);
            var head = Ui.Row(mode); Ui.Text(head, "", "mxclub"); foreach (var sw in g.MatrixSwings) Ui.Text(head, sw, "mxhead").style.width = w;
            foreach (var c in g.MatrixClubs)
            {
                var r = Ui.Row(mode); string n = Club.Tag(c); if (n.Length > 6) n = Club.Short(c); var t = Ui.Text(r, n, "mxclub"); if (n.Length > 3) t.style.fontSize = 11;
                foreach (var sw in g.MatrixSwings)
                {
                    string tag = c + "|" + sw; var l = p.Cell(tag, matrixSession); var a = Metric.Of("carry").Over(l.Skip(Math.Max(0, l.Count - 20))); var b = Ui.Btn(r, "", p.Tag == tag, () => p.PickCell(c, sw), "cell", "cell/" + tag); b.style.width = w - 4;
                    Ui.Text(b, a.N > 0 ? F(a.Avg) : "—", "cellv").pickingMode = PickingMode.Ignore; Ui.Text(b, a.N > 0 ? $"±{F(a.Sd ?? 0)} · {l.Count}" : "no shots", "cellk").pickingMode = PickingMode.Ignore;
                }
            }
            Ui.Text(mode, "Last 20 shots in each square. Small print: spread and number of shots.", "note"); Ui.Choice(mode, "matrix", new[] { "All sessions", "This session" }, matrixSession ? 1 : 0, i => { matrixSession = i == 1; Refresh(); });
        }
        void Driving(Practice p)
        {
            if (app.Store.Settings.Bag.Count(c => MyBag.TypeOf(c) == "DR") > 1 && app.Source.Club == "DR") Ui.Text(mode, Club.NameOf(app.Source.ClubId), "para"); var d = p.Drives; double w = app.Store.Settings.FairwayWidth; Ui.Text(mode, d.Count == 0 ? "Driving" : $"Driving this session  ·  {d.Count}", "title");
            if (d.Count == 0) { Ui.Text(mode, $"The fairway is {w:0} yards wide. Hit some drives.", "note"); return; }
            var tot = Metric.Of("total").Over(d); var bs = Metric.Of("ballSpeed").Over(d); int fw = d.Count(s => Math.Abs(s.Offline) <= w / 2);
            Facts((F(tot.Max), "longest total"), (F(tot.Avg), "avg total"), (F(Metric.Of("carry").Over(d).Avg), "avg carry"), ($"{Math.Round(100.0 * fw / d.Count)}%", "fairways"), (F(bs.Max, 1), "top ball mph"), (F(bs.Avg, 1), "avg ball mph"));
        }
        void Target(Practice p)
        {
            Ui.Text(mode, p.Over ? "Target game: round over" : $"Target game: shot {p.Round.Count + 1} of 10", "title");
            var big = Ui.Row(mode); big.style.alignItems = Align.FlexEnd; Ui.Text(big, p.Over ? p.Score.ToString() : $"{p.Pin[0]:0}", "big"); Ui.Text(big, p.Over ? "points" + (p.NewBest ? "  ·  new best!" : "") : "yd to the pin" + (Math.Abs(p.Pin[1]) < 1 ? "" : $", {Math.Abs(p.Pin[1]):0} {(p.Pin[1] > 0 ? "right" : "left")}"), "bigunit");
            Ui.Text(mode, $"Score {p.Score}  ·  best {(p.Best > 0 ? p.Best.ToString() : "—")}  ·  out of 1000", "note");
            if (p.Round.Count > 0) Ui.Table(mode, new float[] { 100, 140, 100 }, null, p.Round.Skip(Math.Max(0, p.Round.Count - 5)).Select(t => new object[] { $"{t.Dist:0} yd", $"{t.Miss:0.0} yd away", $"{t.Points} pts" }));
            var r = Ui.Choice(mode, "band", Practice.Ranges, p.Band, i => p.NewRound(i)); r.style.marginTop = 10; Ui.Btn(mode, "New round", false, () => p.NewRound(p.Band), "plain").style.marginTop = 6;
        }

        // ---------------- Right: the shot ----------------
        void DrawSide()
        {
            var s = app.Selected; var list = app.Practice.Session.ToList(); side.style.display = s == null && list.Count == 0 && sideTab == "Shot" ? DisplayStyle.None : DisplayStyle.Flex; if (sideBody == null) { sideBody = new ScrollView { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; sideBody.style.flexShrink = 1; }
            var keep = sideBody.scrollOffset; side.Clear(); var names = new[] { "Shot", "Swing", "Tips", "Devices", "Session" }; int on = Array.IndexOf(names, sideTab); var tabs = Ui.Choice(side, "side", names, on, i => { sideTab = names[i]; sideBody.scrollOffset = Vector2.zero; Refresh(); }); tabs.style.marginBottom = 10; tabs.AddToClassList("tight");
            sideBody.Clear(); side.Add(sideBody); sideBody.scrollOffset = keep;
            if (sideTab == "Session") { SessionList(list, s); return; }
            if (s == null) { Ui.Text(sideBody, "No shots yet. Hit a ball, or press Demo shot.", "note"); return; }
            Ui.Text(sideBody, Club.NameOf(s.Key) + (s.Swing != null ? "  ·  " + s.Swing : "") + (s.IsDemo ? "  ·  demo" : ""), "title");
            if (sideTab == "Tips") { foreach (var t in Tips.For(s, app.Store.Shots.Where(x => x.Ts < s.Ts).Reverse().Take(300), app.Handed)) { var b = Ui.Box(sideBody, "tip"); b.AddToClassList("tip-" + t.Level); Ui.Text(b, t.Title, "tiptitle"); Ui.Text(b, t.Text, "para"); } }
            else if (sideTab == "Swing") SwingView.Draw(sideBody, s, app.Practice.Session, app.Handed, app.Options.swapStrike, () => { app.Options.swapStrike = !app.Options.swapStrike; app.Options.Save(); Refresh(); });
            else if (sideTab == "Devices") Devices(s); else ShotNumbers(s);
        }
        void ShotNumbers(Shot s)
        {
            bool air = app.Ball.Flying && app.Playing == s.Id; var big = Ui.Row(sideBody);
            if (s.Club == "PT") { Big(big, F(s.Launch.BallSpeedMph, 1), "ball mph"); double roll = Math.Pow(s.Launch.BallSpeedMph * .44704, 2) / 2 / HomeRange.Course.CourseShot.Slow("green") / .3048; Big(big, F(roll), "ft on a flat green"); Ui.Text(sideBody, "Started " + (Math.Abs(s.Launch.DirectionDeg) < .05 ? "on line" : Dir(s.Launch.DirectionDeg) + " of your aim"), "sub"); if (!s.IsDemo) Ui.Text(sideBody, "From " + s.Device, "note"); return; } Big(big, F(s.Carry), "carry yd"); Big(big, air ? "…" : F(s.Total), "total yd"); if (s.Target != null && !air) { Big(big, F(s.Miss(s.Target), 1), "to the pin"); big.AddToClassList("three"); foreach (var x in big.Children()) x.style.marginRight = 9; }
            Ui.Text(sideBody, Math.Abs(s.Offline) < .5 ? "On line" : $"{Math.Abs(s.Offline):0} yd {(s.Offline > 0 ? "right" : "left")}", "sub");
            void R(string a, string b) { var r = Ui.Row(sideBody, "row", Justify.SpaceBetween); Ui.Text(r, a, "k"); Ui.Text(r, b, "v"); }
            R("Ball speed", $"{F(s.Launch.BallSpeedMph, 1)} mph"); R("Launch", $"{F(s.Launch.LaunchDeg, 1)}°"); R("Direction", Dir(s.Launch.DirectionDeg)); R("Spin", $"{F(s.Launch.SpinRpm)} rpm"); R("Spin axis", Dir(s.Launch.SpinAxisDeg)); R("Apex", $"{F(s.ApexFt)} ft"); R("Descent", $"{F(s.Descent)}°");
            if (s.ClubSpeed > 0) R("Club speed", $"{F(s.ClubSpeed, 1)} mph"); if (s.Smash > 0) R("Smash", F(s.Smash, 2)); if (s.Attack != null) R("Attack", $"{Summary.Fmt(s.Attack, 1, true)}°"); if (s.Path != null) R("Path", Dir(s.Path.Value)); if (s.Face != null) R("Face", Dir(s.Face.Value));
            if (!s.IsDemo) R("Source", s.BallFrom != null && s.ClubFrom != null && s.BallFrom != s.ClubFrom ? $"{Named.Device(s.BallFrom)} + {Named.Device(s.ClubFrom)}" : Named.Device(s.Device));
            if (s.Readings.Count < 2) { bool club = s.ClubSpeed != null || s.Path != null || s.Face != null || s.Attack != null; string d = s.Device ?? ""; if (d.Contains("SkyTrak") && club) Ui.Text(sideBody, "Many launch monitors work out their club numbers from the ball flight, so use them as a guide.", "note"); else if (d.Contains("R10") && !club) Ui.Text(sideBody, "The R10 sent no club data for this swing (common on short chips).", "note"); }
        }
        static string Brief(string d) => (Named.Device(d) ?? "").Replace("Garmin ", "").Replace("Test ", "");
        void Devices(Shot s)
        {
            if (s.Readings.Count < 2) { Ui.Text(sideBody, s.IsDemo ? "A demo shot has no launch monitor behind it." : $"Only {(s.Device == "SkyTrak" ? "the " : "")}{Named.Device(s.Device)} saw this swing. When both launch monitors see one, their numbers are compared here.", "note"); return; }
            Reading a = s.Readings[0], b = s.Readings[1];
            var rows = new[] { "ballSpeed", "vla", "hla", "spin", "spinAxis", "carry", "clubSpeed", "path", "face", "aoa" }.Select(Metric.Of).Where(m => m.Get(a) != null || m.Get(b) != null).Select(m => new object[] { m.Label.Replace(" to target", "").Replace("Club path", "Path").Replace(" angle", ""), F(m.Get(a), m.Dp), F(m.Get(b), m.Dp), (Summary.Fmt(m.Get(a) - m.Get(b), m.Dp, true).Replace("—", ""), Ui.Dim) });
            Ui.Table(sideBody, new float[] { 84, 64, 64, 58 }, new[] { "", Brief(a.Device).Replace(" connector", ""), Brief(b.Device).Replace(" connector", ""), "Diff" }, rows); Ui.Text(sideBody, $"Ball data from {Brief(s.BallFrom)}, club data from {Brief(s.ClubFrom)}.", "note");
            if (s.FallbackFrom != null) { var l = Ui.Text(sideBody, $"{Brief(s.ClubFrom)} sent no {(s.FallbackFields.Length > 3 ? "club data" : string.Join("/", s.FallbackFields))} on this swing, so those come from {Brief(s.FallbackFrom)}.", "note"); l.style.color = Ui.Warn; }
        }
        void SessionList(List<Shot> list, Shot sel)
        {
            string name = app.Store.Sessions.FirstOrDefault(x => x.Id == app.Store.SessionId)?.Name; var h = Ui.Row(sideBody, null, Justify.SpaceBetween); Ui.Text(h, $"{list.Count} shots", "title"); Ui.Btn(h, "New session", false, AskNewSession, "small"); if (name != null) Ui.Text(sideBody, name, "note");
            var shown = list.OrderByDescending(x => x.Ts).Take(60).ToList();
            Ui.Table(sideBody, new float[] { 98, 42, 42, 38, 42 }, new[] { "Club", "Carry", "Total", "Off", "Ball" }, shown.Select(x => new object[] { Ui.Named(BallView.ClubColor(x.Key), Club.Tag(x.Key), x.Swing), F(x.Carry), F(x.Total), F(x.Offline), F(x.Launch.BallSpeedMph) }), i => app.Replay(shown[i]), i => shown[i] == sel ? "sel" : shown[i].Excluded ? "faded" : null);
            if (shown.Count > 0) Ui.Text(sideBody, app.Round == null ? "Click a shot to see it again." : "Click a shot to see its numbers.", "note");
        }
        static string Dir(double v) => Math.Abs(v) < .05 ? "0°" : $"{Math.Abs(v):0.0}° {(v > 0 ? "R" : "L")}";
        void Big(VisualElement p, string v, string l) { var b = Ui.Box(p); b.style.marginRight = 16; Ui.Text(b, v, "big"); Ui.Text(b, l, "biglabel"); }
    }

    public abstract class Page { protected readonly RangeApp App; protected Page(RangeApp app) { App = app; } public abstract void Draw(VisualElement p); protected static string F(double? v, int dp = 0, bool sign = false) => Summary.Fmt(v, dp, sign); }
}
