using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HomeRange.Shots;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The player's own clubs: what is in the bag, what isn't, and how far each one goes. A club keeps its shots whether it is in the bag or not.</summary>
    public class BagPage : Page
    {
        static readonly string[] Brands = { "Ping", "TaylorMade", "Callaway", "Titleist", "Cobra", "Mizuno", "Srixon", "Cleveland", "PXG", "Wilson", "Odyssey", "Scotty Cameron", "Bettinardi", "Honma", "Miura", "Takomo", "Sub 70" };
        static bool total;                       // which distance the cards show
        string open; OwnClub draft; bool apart;      // apart: earlier shots of the kind don't go to the new club
        public BagPage(RangeApp app) : base(app) { }
        IRangeStore Store => App.Store;

        /// <summary>A club's own numbers: real shots, without the ones left out and without part swings from the wedge matrix.</summary>
        List<Shot> All(string id) => Store.Shots.Where(s => s.Key == id && !s.IsDemo && !s.IsTest && !s.Excluded).ToList();
        static List<Shot> Full(List<Shot> l) => l.Where(s => s.Swing == null || s.Swing == "Full").ToList();
        static List<OwnClub> Mine => MyBag.All.Where(c => !c.Generic).Select(c => c.Copy()).ToList();
        void Save(List<OwnClub> own, bool? onlyMine = null)
        {
            var g = Store.Settings; bool only = onlyMine ?? g.OnlyMine; Store.SaveSettings(new JObject { ["clubs"] = new JArray(own.Select(c => c.Json())), ["bag"] = new JArray(OwnClub.Codes(OwnClub.Fill(own, g.Generic, only))), ["generic"] = new JArray(g.Generic), ["onlyMine"] = only }); App.Hud.Refresh();
        }
        void Change(string id, Action<OwnClub> a) { var l = Mine; var o = l.Find(c => c.Id == id); if (o == null) return; a(o); if (!OwnClub.Fill(l, Store.Settings.Generic, Store.Settings.OnlyMine).Any(c => c.InBag)) { App.Hud.Say("The bag needs at least one club"); App.Hud.Refresh(); return; } Save(l); }
        static bool Loft(string t, out double? v) { v = null; t = (t ?? "").Replace("°", "").Replace(',', '.').Trim(); if (t == "") return true; if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || !(d >= 0 && d <= 80)) return false; v = Math.Round(d, 2); return true; }
        static string Clean(string t) { t = (t ?? "").Trim(); return t.Length > 40 ? t.Substring(0, 40).Trim() : t; }

        public override void Draw(VisualElement p)
        {
            Ui.Text(p, "My bag", "h1"); if (!App.Source.Connected) { Ui.Text(p, "Your clubs are kept by the Home Range app. Start it with start.bat to change them.", "para"); return; }
            var mine = MyBag.All.Where(c => c.InBag && !c.Generic).ToList(); var rest = MyBag.All.Where(c => !c.InBag && !c.Generic).ToList(); var early = MyBag.All.Where(c => !c.InBag && c.Generic && mine.Concat(rest).Any(o => o.Type == c.Type)).ToList(); if (open != null && MyBag.Find(open) == null) open = null;
            var top = Ui.Row(p, "filters"); Ui.Btn(top, "Add a club", false, () => { draft = new OwnClub { Type = "DR", InBag = true }; apart = false; open = null; App.Hud.Refresh(); }, "accent", "addclub").style.marginLeft = 0; Ui.Choice(top, "bagdist", new[] { "Carry", "Total" }, total ? 1 : 0, i => { total = i == 1; App.Hud.Refresh(); }).style.marginLeft = 12;
            if (mine.Count > 0) Ui.Choice(top, "generic", new[] { "Generic clubs fill the gaps", "Only my clubs" }, Store.Settings.OnlyMine ? 1 : 0, i => Save(Mine, i == 1)).style.marginLeft = 12;
            Ui.Text(top, mine.Count == 0 ? "Empty so far" : $"{mine.Count} club{(mine.Count == 1 ? "" : "s")} in the bag" + (mine.Count > 14 ? ". The rules allow 14 in a round." : ""), "dim");
            if (App.Own == null) Ui.Text(p, "Your shots now go through the old web app, which can't tell two clubs of the same kind apart. Close start.bat and open the game again, and every club keeps its own numbers.", "note").style.color = Ui.Warn;
            var r = Ui.Row(p); r.style.alignItems = Align.FlexStart; var left = Ui.Box(r); left.style.flexGrow = 1; left.style.flexShrink = 1; double max = Math.Max(50, MyBag.All.Select(c => Far(All(c.Id)) ?? 0).DefaultIfEmpty(0).Max());
            if (mine.Count + rest.Count == 0) { Ui.Text(left, "Your bag is empty", "h2"); Ui.Text(left, "Add the clubs you own. Until then you play with the generic clubs, as before. When you add a club, it takes the place of the generic one of its kind.", "para"); if (draft != null) Add(Side(r)); return; }
            Cards(left, mine, max); if (rest.Count > 0) { Ui.Text(left, "Not in the bag", "h2"); Ui.Text(left, "These keep their shots and numbers. Put one back whenever you like.", "note"); Cards(left, rest, max); }
            if (early.Count > 0) { Ui.Text(left, "Earlier shots with a generic club", "h2"); Ui.Text(left, "Open one to move its shots to the club that hit them.", "note"); Cards(left, early, max); }
            Ui.Text(left, "Distances are averages of your full swings. Demo shots, test shots and shots you left out don't count.", "note"); if (draft != null) Add(Side(r)); else if (open != null) Edit(Side(r), MyBag.Find(open));
        }
        static VisualElement Side(VisualElement r) { var c = Ui.Box(r, "chartcard"); c.style.width = 440; c.style.flexShrink = 0; return c; }
        static double? Far(List<Shot> l) => Metric.Of(total ? "total" : "carry").Over(Full(l)).Avg;

        void Cards(VisualElement p, List<OwnClub> clubs, double max)
        {
            var g = Ui.Row(p); g.style.flexWrap = Wrap.Wrap; g.style.alignItems = Align.FlexStart;
            foreach (var c in clubs)
            {
                string id = c.Id; var l = All(id); double? far = Far(l), side = Metric.Of("offline").Over(Full(l)).Avg; var b = Ui.Btn(g, "", open == id, () => { open = open == id ? null : id; draft = null; App.Hud.Refresh(); }, "bagcard", "bagcard/" + id); if (!c.InBag) b.style.opacity = .7f;
                var row = Ui.Row(b); row.style.height = 76; var n = Ui.Text(row, Club.Short(id), "bagname"); n.style.color = BallView.ClubColor(id); if (Club.Short(id).Length > 4) n.style.fontSize = 25; var mid = Ui.Box(row); mid.style.flexGrow = 1; mid.style.flexShrink = 1; mid.style.width = 0;
                Ui.Text(mid, c.Make == "" ? Club.Get(id).Name : c.Make, "bagmake"); Ui.Text(mid, (c.Make == "" ? "" : Club.Get(id).Name) + (c.Loft == null ? "" : (c.Make == "" ? "" : ", ") + OwnClub.Degrees(c.Loft.Value)), "bagsub"); Ui.Text(mid, l.Count == 0 ? "No shots yet" : $"{l.Count} shot{(l.Count == 1 ? "" : "s")}", "bagsub");
                var end = Ui.Box(row); end.style.alignItems = Align.FlexEnd; end.style.flexShrink = 0; var d = Ui.Row(end); d.style.alignItems = Align.FlexEnd; Ui.Text(d, F(far), "bagfar"); if (far != null) Ui.Text(d, "yd", "bagyd"); if (side != null) Ui.Text(end, Math.Abs(side.Value) < .5 ? "straight" : $"{Math.Abs(side.Value):0}y {(side > 0 ? "R" : "L")}", "bagsub"); Ui.Text(row, "›", "bagchev");
                var rail = Ui.Box(b, "bagrail"); var bar = Ui.Box(rail, "bagbar"); bar.style.width = Length.Percent((float)Math.Min(100, 100 * (far ?? 0) / max)); foreach (var e in b.Query<VisualElement>().ToList()) if (e != b) e.pickingMode = PickingMode.Ignore;
            }
        }

        static VisualElement Line(VisualElement p, string label) { var r = Ui.Row(p, "optrow", Justify.SpaceBetween); Ui.Text(r, label, "optlabel"); return Ui.Row(r); }
        void Leave() => (App.Hud.GetComponent<UIDocument>().rootVisualElement.panel?.focusController?.focusedElement as VisualElement)?.Blur();
        void Edit(VisualElement p, OwnClub c)
        {
            string id = c.Id; Ui.Text(p, Club.Get(id).Name, "menutitle").style.marginBottom = 4;
            var r = Ui.Row(p); if (!c.Generic)
            {
            var b = Line(p, "Brand"); Ui.Field(b, "clubbrand", c.Brand, t => Change(id, o => o.Brand = Clean(t)), 150); Common(b, c.Brand, t => Change(id, o => o.Brand = t));
            Ui.Field(Line(p, "Model"), "clubmodel", c.Model, t => Change(id, o => o.Model = Clean(t)), 238); Ui.Field(Line(p, "Loft (degrees, if you like)"), "clubloft", c.Loft?.ToString("0.##", CultureInfo.InvariantCulture), t => { if (Loft(t, out var v)) Change(id, o => o.Loft = v); else Bad(); }, 90);
            r = Ui.Row(p); r.style.marginTop = 12; r.style.flexWrap = Wrap.Wrap; if (c.InBag) Ui.Btn(r, "Hit with this club", false, () => { App.Practice.SelectClub(id); App.Hud.Back(); }, "accent", "hitclub").style.marginLeft = 0;
            Ui.Btn(r, c.InBag ? "Take out of the bag" : "Put in the bag", false, () => Change(id, o => o.InBag = !o.InBag), c.InBag ? "plain" : "accent", "inbag").style.marginLeft = 0;
            }
            var l = All(id); var every = Store.Shots.Where(s => s.Key == id && !s.IsDemo).Select(s => s.Id).ToList(); var full = Full(l);
            if (every.Count == 0) { Ui.Btn(r, "Delete", false, () => { open = null; Save(Mine.Where(o => o.Id != id).ToList()); }, "danger", "deleteclub"); Ui.Text(p, "No shots with this club yet.", "note"); return; }
            Ui.Text(p, "Its numbers", "h2"); if (full.Count == 0) Ui.Text(p, "No full swings to average yet.", "note");
            else
            {
                object[] R(string k) { var m = Metric.Of(k); var s = m.Over(full); return s.N == 0 ? null : new object[] { $"{m.Label} {m.Unit}", F(s.Avg, m.Dp), s.Sd == null ? "" : "±" + F(s.Sd, m.Dp), F(s.Max, m.Dp) }; }
                Ui.Table(p, new float[] { 160, 72, 72, 72 }, new[] { $"{full.Count} full swing{(full.Count == 1 ? "" : "s")}", "Average", "Spread", "Highest" }, new[] { "carry", "total", "offline", "ballSpeed", "clubSpeed", "smash", "vla", "spin", "apex", "descent" }.Select(R).Where(x => x != null));
            }
            var to = MyBag.All.Where(o => !o.Generic && o.Id != id && o.Type == c.Type).Concat(MyBag.All.Where(o => !o.Generic && o.Type != c.Type)).ToList(); if (App.Own == null || to.Count == 0) return;
            Ui.Text(p, "Were these shots hit with another club?", "h2"); Ui.Pick(p, "moveshots", to.Select(o => Club.Line(o.Id)).ToList(), -1, i => App.Hud.Ask("Move the shots?", $"{every.Count} shot{(every.Count == 1 ? "" : "s")} of {Club.Line(id)} will count for {Club.Line(to[i].Id)} instead.", "Move them", _ => Store.PutOnClub(every, to[i].Id)), "Move all to: ").style.alignSelf = Align.FlexStart;
            Ui.Text(p, "To move one shot, pick another club for it under Sessions.", "note");
        }
        void Bad() { App.Hud.Say("Loft: use a number of degrees, like 10.5"); App.Hud.Refresh(); }
        static void Common(VisualElement p, string now, Action<string> pick) { var b = Ui.Pick(p, "brands", Brands, Array.IndexOf(Brands, now), i => pick(Brands[i])); b.text = "List  ▾"; }
        void Add(VisualElement p)
        {
            var d = draft; Ui.Text(p, "Add a club", "menutitle").style.marginBottom = 4; var kinds = Club.All.Select(c => c.Name).ToList(); Ui.Pick(Line(p, "Club"), "clubkind", kinds, Array.FindIndex(Club.All, c => c.Code == d.Type), i => { d.Type = Club.All[i].Code; App.Hud.Refresh(); });
            var b = Line(p, "Brand"); var brand = Ui.Field(b, "clubbrand", d.Brand, t => d.Brand = Clean(t), 150); Common(b, d.Brand, t => { d.Brand = t; App.Hud.Refresh(); }); var model = Ui.Field(Line(p, "Model"), "clubmodel", d.Model, t => d.Model = Clean(t), 238);
            var loft = Ui.Field(Line(p, "Loft (degrees, if you like)"), "clubloft", d.Loft?.ToString("0.##", CultureInfo.InvariantCulture), t => { if (Loft(t, out var v)) d.Loft = v; else Bad(); }, 90);
            int before = MyBag.Find(d.Type)?.Generic == false ? 0 : Store.Shots.Count(s => s.Key == d.Type && !s.IsDemo); if (before > 0) { Ui.Text(p, $"You have {before} earlier {Club.Get(d.Type).Name} shot{(before == 1 ? "" : "s")}. Were they hit with this club?", "note"); Ui.Choice(p, "earlier", new[] { "Yes, count them", "No, keep apart" }, apart ? 1 : 0, i => { apart = i == 1; d.Brand = Clean(brand.value); d.Model = Clean(model.value); if (Loft(loft.value, out var x)) d.Loft = x; App.Hud.Refresh(); }).style.alignSelf = Align.FlexStart; }
            var r = Ui.Row(p); r.style.marginTop = 12; Ui.Btn(r, "Add to the bag", false, () =>
            {
                if (!Loft(loft.value, out var v)) { Bad(); return; } d.Brand = Clean(brand.value); d.Model = Clean(model.value); d.Loft = v; Leave();
                // The first of a kind gets the plain code, which the web app understands too and which earlier shots have
                d.Id = MyBag.Find(d.Type)?.Generic != false && !(before > 0 && apart) ? d.Type : "c-" + Guid.NewGuid().ToString("N").Substring(0, 8); d.InBag = true; draft = null; open = d.Id; Save(Mine.Append(d).ToList());
            }, "accent", "saveclub").style.marginLeft = 0; Ui.Btn(r, "Cancel", false, () => { Leave(); draft = null; App.Hud.Refresh(); }, "plain", "cancelclub");
            Ui.Text(p, "Two clubs of the same kind are fine. Each one gets its own button and its own numbers.", "note");
        }
    }
}
