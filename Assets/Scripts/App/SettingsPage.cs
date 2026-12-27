using System;
using System.Globalization;
using System.Linq;
using HomeRange.Shots;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The web app's settings. Each one saves as soon as it's changed.</summary>
    public class SettingsPage : Page
    {
        public SettingsPage(RangeApp app) : base(app) { }
        public override void Draw(VisualElement p)
        {
            var st = App.Store; var g = st.Settings; Ui.Text(p, "Golf settings", "h1");
            if (!App.Source.Connected) { Ui.Text(p, "These are kept by the Home Range app. Start it with start.bat to change them.", "para"); return; }
            Ui.Text(p, "Changes save by themselves. Graphics, screen and text size are under Menu, Options.", "note");
            void Save(string k, JToken v) => st.SaveSetting(k, v);
            VisualElement Line(VisualElement c, string label) { var r = Ui.Row(c, "optrow", Justify.SpaceBetween); Ui.Text(r, label, "optlabel"); return r; }
            void Pick(VisualElement c, string label, string key, string[] names, JToken[] vals, JToken now) => Ui.Choice(Line(c, label), key, names, Array.FindIndex(vals, v => JToken.DeepEquals(v, now) || v.Type == JTokenType.Float && Math.Abs((double)v - ((double?)now ?? 0)) < .001), i => Save(key, vals[i]));
            void YesNo(VisualElement c, string label, string key, bool on) => Pick(c, label, key, new[] { "Yes", "No" }, new JToken[] { true, false }, on);
            void Num(VisualElement c, string label, string key, double now, double min, double max) => Ui.Field(Line(c, label), key, now.ToString("0.##", CultureInfo.InvariantCulture), t => { if (double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v >= min && v <= max) Save(key, v); else { App.Hud.Say($"{label}: use a number from {min} to {max}"); App.Hud.Refresh(); } }, 90);
            string[] Split(string t) => t.Split(',').Select(x => x.Trim()).Where(x => x != "").Distinct().ToArray();
            void List(VisualElement c, string label, string key, string[] now, Func<string[], string> bad, Action<string[]> save) => Ui.Field(Line(c, label), key, string.Join(", ", now), t => { var v = Split(t); string e = v.Length == 0 ? "needs at least one" : bad?.Invoke(v); if (e != null) { App.Hud.Say($"{label}: {e}"); App.Hud.Refresh(); } else save(v); }, 300);

            var two = Ui.Row(p); two.style.alignItems = Align.FlexStart; two.style.flexWrap = Wrap.Wrap; var a = Ui.Box(two, "chartcard"); a.style.width = 590; var b = Ui.Box(two, "chartcard"); b.style.width = 590;
            Ui.Text(a, "You and the conditions", "h2"); Pick(a, "Handedness", "handed", new[] { "Right", "Left" }, new JToken[] { "RH", "LH" }, g.Handed); Num(a, "Altitude (feet)", "altitudeFt", g.AltitudeFt, -1500, 15000); Num(a, "Temperature (°F)", "temperatureF", g.TemperatureF, -20, 130);
            Pick(a, "Ground", "firmness", new[] { "Soft", "Normal", "Firm" }, new JToken[] { .6, 1.0, 1.4 }, g.Firmness); Num(a, "Driving fairway width (yd)", "fairwayWidth", g.FairwayWidth, 10, 100); List(a, "Golf balls", "balls", g.Balls, null, v => Save("balls", new JArray(v)));
            Ui.Text(a, "Your clubs", "h2"); var mine = Ui.Row(a); Ui.Btn(mine, "Open My bag", false, () => App.Hud.Go("bag"), "plain", "openbag").style.marginLeft = 0; Ui.Text(mine, $"{(g.Clubs.Count(c => c.InBag && !c.Generic) is int filled && filled > 0 ? filled + " in the bag" : "Empty so far")}. Add clubs there, with brand, model and loft.", "dim");
            Ui.Text(a, "Wedge matrix", "h2"); Ui.Text(a, "Clubs in the matrix", "optlabel"); void Matrix(string[] c, string[] s) => st.SaveSettings(new JObject { ["matrix"] = new JObject { ["clubs"] = new JArray(GolfSettings.WebKinds(c.Select(MyBag.TypeOf))), ["swings"] = new JArray(s) }, ["matrixClubs"] = new JArray(c) });
            var mx = Ui.Row(a); mx.style.flexWrap = Wrap.Wrap; var inIt = g.MatrixClubs; foreach (var c in g.Bag.Where(x => MyBag.TypeOf(x) != "PT").Union(inIt).OrderBy(Club.Order)) { bool on = inIt.Contains(c); Ui.Btn(mx, Club.Tag(c), on, () => { var n = (on ? inIt.Where(x => x != c) : inIt.Append(c)).OrderBy(Club.Order).ToArray(); if (n.Length > 0) Matrix(n, g.MatrixSwings); }, "small", "mx/" + c); }
            List(a, "Swings", "mxswings", g.MatrixSwings, v => v.Any(x => x.Contains("|")) ? "can't contain |" : null, v => Matrix(g.MatrixClubs, v));

            var own = App.Own; if (own != null) Links(b, own, g, Line); Ui.Text(b, own != null ? "Shots from both" : "Launch monitors", "h2"); YesNo(b, "Join LM connector and R10 into one shot", "pairShots", g.PairShots); Num(b, "How close together (seconds)", "pairWindowSec", g.PairWindowSec, .5, 30);
            Pick(b, "Ball data from", "ballSource", new[] { "LM connector", "Garmin R10" }, new JToken[] { "SkyTrak", "R10" }, g.BallSource); Pick(b, "Club data from", "clubSource", new[] { "LM connector", "Garmin R10" }, new JToken[] { "SkyTrak", "R10" }, g.ClubSource); Num(b, "R10 distance behind the ball (ft)", "r10TeeDistanceFt", g.R10TeeDistanceFt, 3, 15);
            YesNo(b, "Wake the R10 when it sleeps", "r10AutoWake", g.R10AutoWake); YesNo(b, "Calibrate R10 tilt when connecting", "r10CalibrateTilt", g.R10CalibrateTilt); YesNo(b, "Accept shots from the Garmin Golf app", "e6Enabled", g.E6Enabled); if (own == null) Ui.Text(b, "R10 choices apply the next time it connects. The Garmin Golf choice applies after start.bat is restarted.", "note");
            var row = Ui.Row(b); row.style.marginTop = 8; if (own == null) Ui.Btn(row, "Open the connection page", false, () => Application.OpenURL(App.Source.SetupUrl), "plain"); Ui.Btn(row, "Send a test swing from both", false, () => { App.Hud.Go("range"); st.SendTestPair(); }, "plain"); Ui.Text(b, "The test swing is saved like a real one but marked as a test, so Analytics leaves it out unless you ask.", "note");
            if (own != null) { Below(b, own, g); return; }
            Ui.Text(b, "Connecting them", "h2");
            foreach (var t in new[] { $"LM connector: start the program that connects your launch monitor to GSPro, such as Rela. It sends shots to port {g.OpenConnectPort}. Close GSPro first, because only one program can use that port.", "Garmin R10: open the connection page in Chrome or Edge, press Connect R10, and leave that tab open while you hit. The Bluetooth link and its log live in that tab.", $"Garmin R10 through the Garmin Golf app: choose E6 Connect and enter {(st.Addresses.Length > 0 ? string.Join(" or ", st.Addresses) : "this PC's address")}, port {g.E6Port}.", "Both at once: put the R10 6 to 8 feet behind the ball and the other launch monitor where its maker says. Each swing becomes one shot, and both sets of numbers are kept." }) Ui.Text(b, t, "para");
        }

        /// <summary>What is connected now, and the few things to press.</summary>
        void Links(VisualElement b, OwnSource own, GolfSettings g, Func<VisualElement, string, VisualElement> line)
        {
            var o = App.Options; void Dot(string name, string text, int good) { var r = Ui.Row(b); r.style.marginTop = 6; var d = Ui.Text(r, "●", "dot"); d.style.color = good == 2 ? Ui.Good : good == 1 ? Ui.Warn : new Color(1, 1, 1, .3f); var t = Ui.Text(r, name, "optlabel"); t.style.width = 110; t.style.flexShrink = 0; var s = Ui.Text(r, text, "para"); s.style.flexShrink = 1; s.name = "link/" + name; }
            void Choose(string label, string id, bool on, Action<bool> set) => Ui.Choice(line(b, label), id, new[] { "Yes", "No" }, on ? 0 : 1, i => { set(i == 0); o.Save(); App.Hud.Refresh(); });
            Ui.Text(b, "Launch monitors", "h2"); var all = own.Devices(); var sky = all.Where(d => d.Name != "Garmin R10").ToList(); var r10 = all.Where(d => d.Name == "Garmin R10").ToList(); string prog = string.IsNullOrEmpty(o.connector) ? null : System.IO.Path.GetFileNameWithoutExtension(o.connector); bool busy = own.Status.StartsWith("Port");
            if (sky.Count == 0) Dot("LM connector", busy ? own.Status + ". Only one program can use that port." : prog != null ? $"Waiting for {prog}." : "Not connected. Start the program that connects your launch monitor, such as Rela, and choose GSPro as its simulator.", busy ? 1 : 0); foreach (var d in sky) Dot(d.Name, d.Text, d.Good ? 2 : 1);
            if (prog != null) { Choose($"Start {prog} with Home Range", "startconnector", o.startConnector, v => o.startConnector = v); if (sky.Count == 0) { var s = Ui.Row(b); Ui.Btn(s, $"Start {prog} now", false, App.StartConnector, "plain"); } }
            var link = own.R10; string now = link.Status; bool up = now == "connected", trying = link.On && now != "not-paired"; foreach (var d in r10) Dot(d.Name, d.Text, d.Good ? 2 : 1);
            if (r10.Count == 0) Dot("Garmin R10", now == "off" ? "Not connected." : now == "not-paired" ? link.Detail + ". Pair it once in Windows, under Bluetooth & devices, then press Connect R10." : now == "asleep" ? "Not found yet. Turn it on, and close the Garmin Golf app on your phone: the R10 talks to one device at a time." : link.Detail + ".", now == "off" || now == "not-paired" ? 0 : 1);
            var row = Ui.Row(b); row.style.marginTop = 4; if (trying) Ui.Btn(row, "Disconnect R10", false, () => { link.Disconnect(); App.Hud.Refresh(); }, "plain"); else Ui.Btn(row, "Connect R10", false, () => { link.Connect(g, true); App.Hud.Refresh(); }, "accent"); Ui.Btn(row, "Windows Bluetooth settings", false, () => Application.OpenURL("ms-settings:bluetooth"), "plain");
            Choose("Connect to the R10 by itself", "autor10", o.autoR10, v => { o.autoR10 = v; if (v && !link.On) link.Connect(g, false); });
        }
        void Below(VisualElement b, OwnSource own, GolfSettings g)
        {
            Ui.Text(b, "Good to know", "h2");
            foreach (var t in new[] { "Both at once: put the R10 6 to 8 feet behind the ball and the other launch monitor where its maker says. Each swing becomes one shot, and both sets of numbers are kept.", $"R10 through the Garmin Golf app instead of Bluetooth: choose E6 Connect there and enter {(own.Addresses.Length > 0 ? string.Join(" or ", own.Addresses.Take(3)) : "this PC's address")}, port {g.E6Port}.", $"Any launch monitor that can connect to GSPro works: Home Range listens on port {g.OpenConnectPort}. Close GSPro first, because only one program can use that port." }) Ui.Text(b, t, "para");
            Ui.Text(b, "Shot history", "h2"); Ui.Text(b, "Your shots, sessions and golf settings are in this folder. The old web app uses the same one, so keep it." + (own.Unsaved ? " Some changes can't be saved yet, and will be as soon as the files are free." : ""), "para");
            var f = Ui.Field(b, "history", own.Folder, v => { v = v.Trim().Trim('"'); if (v == own.Folder) return; if (System.IO.Directory.Exists(v)) App.UseHistory(v); else { App.Hud.Say("There is no folder with that name"); App.Hud.Refresh(); } }); var r = Ui.Row(b); r.style.marginTop = 6; Ui.Btn(r, "Open the folder", false, () => Application.OpenURL("file:///" + own.Folder.Replace('\\', '/')), "plain");
            Ui.Text(b, "What the links say", "h2"); foreach (var l in own.LastLines(12)) Ui.Text(b, l.Length > 150 ? l.Substring(0, 150) + "…" : l, "note").style.marginBottom = 0;
        }
    }
}
