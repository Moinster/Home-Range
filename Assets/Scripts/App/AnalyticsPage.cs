using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    public class AnalyticsPage : Page
    {
        // Kept while the app runs, so coming back shows the same thing
        static string time = "session", device, ball, club, by = "ball", metric = "carry"; static bool tests; static readonly HashSet<string> picked = new HashSet<string>();
        static readonly string[] Times = { "session", "7", "30", "all", "pick" }, TimeNames = { "This session", "Last 7 days", "Last 30 days", "All time", "Chosen sessions" }, Bys = { "ball", "session", "device", "club", "tag" }, ByNames = { "Golf ball", "Session", "Launch monitor", "Club (all clubs)", "Wedge matrix swing" };
        public AnalyticsPage(RangeApp app) : base(app) { }
        void Set(Action a) { a(); App.Hud.Refresh(); }
        IRangeStore Store => App.Store;

        bool Fits(Shot s) => !s.Excluded && !s.IsDemo && (tests || !s.IsTest) && (device == null || s.SeenBy(device)) && (ball == null || s.Ball == ball);
        List<Shot> Filtered()
        {
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); const long day = 86400000;
            return Store.Shots.Where(s => Fits(s) && (time == "all" || time == "session" && s.SessionId == Store.SessionId || time == "7" && now - s.Ts <= 7 * day || time == "30" && now - s.Ts <= 30 * day || time == "pick" && picked.Contains(s.SessionId))).ToList();
        }

        public override void Draw(VisualElement p)
        {
            var all = Store.Shots.Where(s => !s.IsDemo).ToList(); var shots = Filtered(); var byClub = shots.GroupBy(s => s.Key).OrderBy(g => Club.Order(g.Key)).Select(g => (code: g.Key, list: g.ToList())).ToList();
            if (club == null || !byClub.Any(b => b.code == club)) club = byClub.Count > 0 ? byClub[0].code : club ?? "I7";
            if (!App.Source.Connected && all.Count == 0) { Ui.Text(p, "Analytics", "h1"); Ui.Text(p, "Your saved shots come from the Home Range app. Start it with start.bat and they'll appear here.", "para"); return; }
            var top = Ui.Row(p, null, Justify.SpaceBetween); Ui.Text(top, "Analytics", "h1"); Ui.Btn(top, "Save all shots as CSV", false, () => App.ExportCsv(), "plain");
            var f = Ui.Row(p, "filters"); f.style.flexWrap = Wrap.Wrap; Ui.Pick(f, "time", TimeNames, Array.IndexOf(Times, time), i => Set(() => time = Times[i]));
            var devs = all.SelectMany(s => s.Readings.Count > 0 ? s.Readings.Select(r => r.Device) : new[] { s.Device }).Where(d => d != null).Distinct().ToList(); devs.Insert(0, "All devices"); Ui.Pick(f, "device", devs.Select(Named.Device).ToList(), device == null ? 0 : devs.IndexOf(device), i => Set(() => device = i == 0 ? null : devs[i]));
            var balls = all.Select(s => s.Ball).Where(b => !string.IsNullOrEmpty(b)).Distinct().ToList(); balls.Insert(0, "All balls"); Ui.Pick(f, "aball", balls, ball == null ? 0 : balls.IndexOf(ball), i => Set(() => ball = i == 0 ? null : balls[i]));
            Ui.Choice(f, "tests", new[] { "Real shots", "Include test shots" }, tests ? 1 : 0, i => Set(() => tests = i == 1)); Ui.Text(f, $"{shots.Count} shots", "dim");
            if (time == "pick") { var c = Ui.Row(p, "filters"); c.style.flexWrap = Wrap.Wrap; foreach (var s in Store.Sessions.Reverse()) Ui.Btn(c, $"{s.Name} ({all.Count(x => x.SessionId == s.Id)})", picked.Contains(s.Id), () => Set(() => { if (!picked.Remove(s.Id)) picked.Add(s.Id); }), "small", "sess/" + s.Id); }

            Ui.Text(p, "Bag and gapping", "h2"); var g = Pair(p); Gapping(Card(g), Card(g), byClub);
            Ui.Text(p, "Compare", "h2"); var q = Ui.Row(p, "filters"); if (byClub.Count > 0) Ui.Pick(q, "cclub", byClub.Select(b => Club.NameOf(b.code)).ToList(), byClub.FindIndex(b => b.code == club), i => Set(() => club = byClub[i].code), "Club: "); Ui.Pick(q, "cby", ByNames, Array.IndexOf(Bys, by), i => Set(() => by = Bys[i]), "By: "); Compare(Pair(p), shots);
            Ui.Text(p, "LM connector vs R10 on the same swings", "h2"); Both(Card(p), shots);
            Ui.Text(p, "Progress over time", "h2"); var t = Ui.Row(p, "filters"); Ui.Pick(t, "metric", Metric.All.Select(m => m.Label).ToList(), Array.FindIndex(Metric.All, m => m.Key == metric), i => Set(() => metric = Metric.All[i].Key)); Ui.Text(t, $"{Club.NameOf(club)} average in each session (device and ball filters apply)", "dim"); Trend(Card(p));
            Ui.Text(p, "Takeaways", "h2"); var k = Card(p); var tips = Tips.Takeaways(shots, Store.Settings.Handed); if (tips.Count == 0) Ui.Text(k, "Needs at least 4 shots with a club.", "dim"); foreach (var x in tips) Ui.Text(k, "•  " + x, "para");
        }
        // The plain name, or for a club with a brand and model its short name with those behind it in small print
        static string Make(string c) { string m = MyBag.Find(c)?.Make; return string.IsNullOrEmpty(m) ? null : m.Length > 18 ? m.Substring(0, 17).Trim() + "…" : m; }
        static string Label(string c) => Make(c) == null && Club.Tag(c) == Club.Short(c) ? Club.NameOf(c) : Club.Tag(c);
        static string Spread(double? sd) => sd == null ? "" : " ±" + F(sd);
        static VisualElement Pair(VisualElement p) { var r = Ui.Row(p); r.style.alignItems = Align.FlexStart; r.style.flexWrap = Wrap.Wrap; return r; }
        static VisualElement Card(VisualElement p) => Ui.Box(p, "chartcard");

        void Gapping(VisualElement p, VisualElement chart, List<(string code, List<Shot> list)> byClub)
        {
            if (byClub.Count == 0) { Ui.Text(p, "No shots match these filters.", "dim"); chart.style.display = DisplayStyle.None; return; }
            double? prev = null; var rows = new List<object[]>(); Summary S(string k, List<Shot> l) => Metric.Of(k).Over(l);
            foreach (var (c, l) in byClub)
            {
                var carry = S("carry", l); double? gap = prev - carry.Avg; prev = carry.Avg;
                rows.Add(new object[] { Ui.Named(BallView.ClubColor(c), Label(c), Make(c)), l.Count.ToString(), F(carry.Avg) + Spread(carry.Sd), F(S("total", l).Avg), gap == null ? "" : (object)(F(gap), gap < 7 || gap > 20 ? Ui.Warn : Ui.Ink), Spread(S("offline", l).Sd).Trim(), F(S("ballSpeed", l).Avg, 1), F(S("clubSpeed", l).Avg, 1), F(S("smash", l).Avg, 2), F(S("vla", l).Avg, 1), F(S("spin", l).Avg), F(S("apex", l).Avg), F(S("descent", l).Avg) });
            }
            Ui.Table(p, new float[] { 170, 44, 76, 46, 40, 48, 52, 52, 50, 54, 56, 44, 44 }, new[] { "Club", "Shots", "Carry", "Total", "Gap", "Side", "Ball", "Club", "Smash", "Launch", "Spin", "Apex", "Land°" }, rows);
            Ui.Text(p, "± is one standard deviation: about two thirds of your shots land inside it. Gaps under 7 or over 20 yards are highlighted.", "note");
            const float W = 560, rowH = 26, L = 116; float H = byClub.Count * rowH + 26; var ch = new Chart(W, H); chart.Add(ch); double max = Math.Max(50, byClub.Max(b => b.list.Max(s => s.Total))) * 1.05; float X(double v) => L + (float)(v / max) * (W - L - 34);
            for (int t = 0; t <= max; t += 50) { ch.Line(Ui.Line, X(t), 0, X(t), H - 20); ch.Say(t.ToString(), X(t), H - 9); }
            for (int i = 0; i < byClub.Count; i++)
            {
                var (c, l) = byClub[i]; var a = S("carry", l); double m = a.Avg.Value, d = a.Sd ?? 0, tot = S("total", l).Avg.Value; float y = i * rowH + 4; var col = BallView.ClubColor(c); var faint = col; faint.a = .38f; col.a = .9f;
                ch.Say(Label(c), L - 8, y + 9, 1); ch.Rect(col, X(0), y + 2, X(m) - X(0), 14); ch.Rect(faint, X(m), y + 5, X(tot) - X(m), 8); ch.Line(Color.white, X(m - d), y + 9, X(m + d), y + 9, 1.5f); ch.Say(F(m), Mathf.Max(X(tot), X(m + d)) + 6, y + 9, -1);
            }
            Ui.Text(chart, "Solid bar is carry, faded bar is roll, white line is one standard deviation either side.", "note");
        }

        string Key(Shot s) => by == "ball" ? s.Ball ?? "—" : by == "session" ? s.SessionId : by == "device" ? s.Device : by == "club" ? s.Key : s.Swing ?? "Not in matrix";
        string Name(string k) => by == "session" ? Store.Sessions.FirstOrDefault(s => s.Id == k)?.Name ?? "Session" : by == "club" ? Club.NameOf(k) : k;
        void Compare(VisualElement p, List<Shot> shots)
        {
            var from = by == "club" ? shots : shots.Where(s => s.Key == club).ToList(); List<(string key, List<Reading> list)> groups;
            // By launch monitor, each device's own reading counts, so both can be compared directly
            if (by == "device") groups = from.SelectMany(s => s.Readings.Count > 0 ? s.Readings : new List<Reading> { s }).GroupBy(r => r.Device ?? "?").Select(g => (g.Key, g.ToList())).ToList(); else groups = from.GroupBy(Key).Select(g => (g.Key, g.Cast<Reading>().ToList())).ToList();
            var order = Store.Sessions.Select(s => s.Id).ToList(); if (by == "club") groups = groups.OrderBy(g => Club.Order(g.key)).ToList(); if (by == "session") groups = groups.OrderBy(g => order.IndexOf(g.key)).ToList(); if (groups.Count > 8) groups = groups.Skip(groups.Count - 8).ToList();
            var t = Card(p); if (groups.Count == 0) { Ui.Text(t, "No shots to compare.", "dim"); return; }
            Color Col(int i) => by == "club" ? BallView.ClubColor(groups[i].key) : Ui.Palette[i % Ui.Palette.Length]; float w = Mathf.Clamp(620f / groups.Count, 84, 150);
            var head = Ui.Row(t, "thead"); Ui.Text(head, "", "th").style.width = 120; for (int i = 0; i < groups.Count; i++) { var c = Ui.Box(head); c.style.width = w; c.style.alignItems = Align.FlexEnd; var n = Ui.Row(c); Ui.Swatch(n, Col(i)); var nm = Ui.Text(n, by == "device" ? Named.Device(groups[i].key) : Name(groups[i].key), "td"); nm.style.maxWidth = w - 18; nm.style.overflow = Overflow.Hidden; nm.style.textOverflow = TextOverflow.Ellipsis; nm.style.whiteSpace = WhiteSpace.NoWrap; Ui.Text(c, $"{groups[i].list.Count} shots", "dimsmall"); }
            Ui.Table(t, new[] { 120f }.Concat(groups.Select(_ => w)).ToArray(), null, new[] { "carry", "total", "offline", "ballSpeed", "clubSpeed", "smash", "vla", "spin", "spinAxis", "apex", "descent", "aoa", "path", "faceToPath" }.Select(k => { var m = Metric.Of(k); return new object[] { $"{m.Label} {m.Unit}" }.Concat(groups.Select(g => { var s = m.Over(g.list); return (object)(F(s.Avg, m.Dp) + (s.Sd != null && (k == "carry" || k == "total" || k == "offline" || k == "spin") ? $" ±{F(s.Sd, m.Dp)}" : "")); })).ToArray(); }));
            Dispersion(Card(p), groups.Select((g, i) => (Col(i), g.list)).ToList());
        }
        void Dispersion(VisualElement p, List<(Color col, List<Reading> list)> series)
        {
            var all = series.SelectMany(s => s.list).ToList(); const float W = 460, H = 420, P = 34; double ymax = Math.Max(30, all.Max(s => s.Total)) * 1.08, ymin = Math.Max(0, all.Min(s => s.Carry) * .85), xmax = Math.Max(15, all.Max(s => Math.Abs(s.Offline))) * 1.15;
            float X(double v) => W / 2 + (float)(v / xmax) * (W / 2 - P); float Y(double v) => H - P - (float)((v - ymin) / (ymax - ymin)) * (H - 2 * P); Ui.Text(p, "Where they finished, seen from above (total distance)", "dim"); var c = new Chart(W, H); p.Add(c);
            c.Line(new Color(1, 1, 1, .25f), X(0), P / 2, X(0), H - P); int step = ymax - ymin > 120 ? 50 : ymax - ymin > 50 ? 20 : 10; for (double t = Math.Ceiling(ymin / step) * step; t <= ymax; t += step) { c.Line(Ui.Line, P, Y(t), W - P / 2, Y(t)); c.Say(F(t), P - 5, Y(t), 1); }
            c.Say($"left {F(xmax * .9)}", X(-xmax * .9), H - 14, -1); c.Say($"right {F(xmax * .9)}", X(xmax * .9), H - 14, 1);
            foreach (var (col, l) in series)
            {
                var x = Metric.Of("offline").Over(l); var y = Metric.Of("total").Over(l); if (l.Count >= 3) c.Oval(col, X(x.Avg.Value), Y(y.Avg.Value), Mathf.Abs(X(x.Sd.Value) - X(0)), Mathf.Max(1, Mathf.Abs(Y(0) - Y(y.Sd.Value))));
                var d = col; d.a = .88f; foreach (var s in l) c.Dot(d, X(s.Offline), Y(s.Total), 3.5f);
            }
            Ui.Text(p, "Each oval is one standard deviation.", "note");
        }

        void Both(VisualElement p, List<Shot> shots)
        {
            var paired = shots.Where(s => s.Key == club && s.Readings.Count >= 2).ToList(); if (paired.Count == 0) { Ui.Text(p, $"No {Club.NameOf(club)} swings were seen by both launch monitors yet. Run both at the same time and every swing is recorded by both.", "dim"); return; }
            var d = paired.SelectMany(s => s.Readings.Select(r => r.Device)).Distinct().Take(2).ToArray(); var both = paired.Select(s => (a: s.Readings.Find(r => r.Device == d[0]), b: d.Length > 1 ? s.Readings.Find(r => r.Device == d[1]) : null)).Where(x => x.a != null && x.b != null).ToList(); var rows = new List<object[]>();
            foreach (var k in new[] { "ballSpeed", "vla", "hla", "spin", "spinAxis", "carry", "total", "offline", "clubSpeed", "smash", "aoa", "path", "face" })
            {
                var m = Metric.Of(k); double? Get(Reading r) => k == "smash" ? r.ClubSpeed > 0 ? r.Launch.BallSpeedMph / r.ClubSpeed : null : m.Get(r); var a = Summary.Of(both.Select(x => Get(x.a))); var b = Summary.Of(both.Select(x => Get(x.b))); if (a.N == 0 && b.N == 0) continue;
                rows.Add(new object[] { $"{m.Label} {m.Unit}", F(a.Avg, m.Dp), F(b.Avg, m.Dp), F(Summary.Of(both.Select(x => Get(x.a) - Get(x.b))).Avg, m.Dp, true), F(Summary.Of(both.Select(x => { var v = Get(x.a) - Get(x.b); return v == null ? v : Math.Abs(v.Value); })).Avg, m.Dp) });
            }
            Ui.Table(p, new float[] { 220, 130, 130, 130, 130 }, new[] { $"{both.Count} swings of {Club.NameOf(club)}", Named.Device(d[0]), d.Length > 1 ? Named.Device(d[1]) : "", "Avg difference", "Typical gap" }, rows);
            Ui.Text(p, $"Average difference is {Named.Device(d[0])} minus {(d.Length > 1 ? Named.Device(d[1]) : "")}: a steady offset means one reads higher. Typical gap is how far apart they are on a single swing.", "note");
        }

        void Trend(VisualElement p)
        {
            var m = Metric.Of(metric); var use = Store.Shots.Where(s => Fits(s) && s.Key == club).ToList(); var pts = Store.Sessions.Select(s => (s.Name, sum: m.Over(use.Where(x => x.SessionId == s.Id)))).Where(x => x.sum.N > 0).ToList(); if (pts.Count < 2) { Ui.Text(p, "Needs this club in at least two sessions.", "dim"); return; }
            const float W = 1040, H = 260, P = 50; double Sd(Summary s) => s.Sd ?? 0; double lo = pts.Min(x => x.sum.Avg.Value - Sd(x.sum)), hi = pts.Max(x => x.sum.Avg.Value + Sd(x.sum)), pad = (hi - lo) * .1; if (pad == 0) pad = 1; lo -= pad; hi += pad;
            float X(int i) => P + i / (pts.Count - 1f) * (W - 2 * P); float Y(double v) => H - P - (float)((v - lo) / (hi - lo)) * (H - 2 * P); var c = new Chart(W, H); p.Add(c); for (int i = 0; i <= 4; i++) { double v = lo + (hi - lo) * i / 4; c.Line(Ui.Line, P, Y(v), W - P, Y(v)); c.Say(F(v, m.Dp), P - 6, Y(v), 1); }
            var band = Ui.Good; band.a = .13f; var line = pts.Select((x, i) => new Vector2(X(i), Y(x.sum.Avg.Value))).ToArray();
            for (int i = 0; i + 1 < pts.Count; i++) { var a = pts[i].sum; var b = pts[i + 1].sum; c.Path(band, 0, new[] { new Vector2(X(i), Y(a.Avg.Value + Sd(a))), new Vector2(X(i + 1), Y(b.Avg.Value + Sd(b))), new Vector2(X(i + 1), Y(b.Avg.Value - Sd(b))), new Vector2(X(i), Y(a.Avg.Value - Sd(a))) }, true); }
            c.Path(Ui.Good, 2, line); for (int i = 0; i < pts.Count; i++) { c.Dot(Ui.Good, X(i), line[i].y, 4); if (pts.Count > 12) continue; c.Say(F(pts[i].sum.Avg, m.Dp), X(i), line[i].y - 14, 0, "axisv"); string n = pts[i].Name; c.Say(n.Length > 14 ? n.Substring(0, 14) : n, X(i), H - 24); c.Say($"{pts[i].sum.N} shots", X(i), H - 9); }
        }
    }
}
