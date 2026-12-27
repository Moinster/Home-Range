using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    public class ScorecardPage : Page
    {
        public ScorecardPage(RangeApp app) : base(app) { }
        public override void Draw(VisualElement p)
        {
            if (Match.Several) { All(p); return; } var r = App.Round; Ui.Text(p, r.File.name, "h1"); Ui.Text(p, $"{r.Tees} tees  ·  Pins: {App.PinSet}  ·  {(r.Played == 0 ? "no holes finished yet" : $"{CourseRound.Vs(r.OverPar)} after {r.Played}")}", "para"); var pair = Ui.Row(p); pair.style.alignItems = Align.FlexStart;
            for (int half = 0; half * 9 < r.File.holes.Length; half++)
            {
                int from = half * 9; var hs = r.File.holes.Skip(from).Take(9).ToList(); var rows = new List<object[]>(); int sum = 0, done = 0;
                for (int i = 0; i < hs.Count; i++) { var h = hs[i]; var c = r.CardFor(from + i); if (c.Done) { sum += c.Total; done++; } rows.Add(new object[] { h.number + (from + i == r.Index && !c.Done ? "  (playing)" : ""), h.par.ToString(), h.card[r.Tees].ToString(), h.handicap.ToString(), c.Done ? c.Putts.ToString() : "", c.Done ? (c.Total.ToString(), c.Total < h.par ? Ui.Good : c.Total > h.par ? Ui.Warn : Ui.Ink) : (object)"" }); }
                rows.Add(new object[] { from == 0 ? "Out" : "In", hs.Sum(h => h.par).ToString(), hs.Sum(h => h.card[r.Tees]).ToString("#,0"), "", "", done > 0 ? sum.ToString() : "" }); int n = hs.Count;
                Ui.Table(Ui.Box(pair, "chartcard"), new float[] { 120, 60, 80, 80, 60, 70 }, new[] { "Hole", "Par", "Yards", "Handicap", "Putts", "Score" }, rows, i => { if (i < n) Jump(from + i); }, i => from + i == r.Index && i < n ? "sel" : null);
            }
            Ui.Text(p, "Click a hole to play it now. Scores aren't kept after you leave the course.", "note"); Ui.Text(p, r.File.credit, "note");
        }
        /// <summary>Everyone's card: a row for each player.</summary>
        void All(VisualElement p)
        {
            var r = App.Round; Ui.Text(p, r.File.name, "h1"); Ui.Text(p, $"Pins: {App.PinSet}  ·  {Match.All.Count} players" + (Match.Over ? "  ·  round over" : ""), "para");
            for (int half = 0; half * 9 < r.File.holes.Length; half++)
            {
                int from = half * 9; var hs = r.File.holes.Skip(from).Take(9).ToList(); bool last = (half + 1) * 9 >= r.File.holes.Length; var w = new List<float> { 230 }; w.AddRange(hs.Select(_ => 48f)); w.Add(60); if (last) { w.Add(66); w.Add(110); } var head = new List<string> { "Hole" }; head.AddRange(hs.Select(h => h.number.ToString())); head.Add(from == 0 ? "Out" : "In"); if (last) { head.Add("Total"); head.Add(""); }
                var rows = new List<object[]>(); var par = new List<object> { "Par" }; par.AddRange(hs.Select(h => (object)h.par.ToString())); par.Add(hs.Sum(h => h.par).ToString()); if (last) { par.Add(r.File.Par.ToString()); par.Add(""); } rows.Add(par.ToArray());
                foreach (var g in Match.All)
                {
                    var q = g.Round; var row = new List<object> { Ui.Named(g.Color, g.Name + (g.Away ? g.Coming ? " (joining)" : " (left)" : ""), q?.Tees) }; int sum = 0, done = 0;
                    for (int i = 0; i < hs.Count; i++) { var c = q?.CardFor(from + i); if (c?.Done == true) { sum += c.Total; done++; row.Add((c.Total.ToString(), c.Total < hs[i].par ? Ui.Good : c.Total > hs[i].par ? Ui.Warn : Ui.Ink)); } else row.Add(""); }
                    row.Add(done > 0 ? sum.ToString() : ""); if (last) { int all = q == null ? 0 : Enumerable.Range(0, r.File.holes.Length).Sum(i => q.CardFor(i).Done ? q.CardFor(i).Total : 0); row.Add(all > 0 ? all.ToString() : ""); row.Add(q == null || q.Played == 0 ? "" : $"{CourseRound.Vs(q.OverPar)} after {q.Played}"); } rows.Add(row.ToArray());
                }
                Ui.Table(Ui.Box(p, "chartcard"), w.ToArray(), head.ToArray(), rows);
            }
            if (Match.Decides) { var go = Ui.Row(p); Ui.Text(go, Online.IsHost && Match.Together ? "Play a hole at this PC: " : "Take everyone to a hole: ", "para"); Ui.Pick(go, "gohole", r.File.holes.Select(h => $"Hole {h.number}").ToList(), r.Index, i => Jump(i)); }
            Ui.Text(p, "Scores aren't kept after you leave the course.", "note"); Ui.Text(p, r.File.credit, "note");
        }
        void Jump(int i) { if (Match.Several) { bool any = Match.Group.Any(g => g.Round.CardFor(i).Done), busy = Match.Group.Any(g => g.Round.Score.Strokes > 0 && !g.Round.Score.Done); if (any || busy) App.Hud.Ask($"Play hole {i + 1}?", any ? "The scores on that hole will be cleared." : "You'll leave the hole you're on.", "Play it", _ => App.GoToHole(i)); else App.GoToHole(i); return; } if (App.Round.CardFor(i).Done || App.Round.Score.Strokes > 0 && !App.Round.Score.Done) App.Hud.Ask($"Play hole {i + 1}?", App.Round.CardFor(i).Done ? "Your score on that hole will be cleared." : "You'll leave the hole you're on.", "Play it", _ => App.GoToHole(i)); else App.GoToHole(i); }
    }
}
