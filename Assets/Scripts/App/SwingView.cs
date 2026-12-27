using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Shots;
using UnityEngine;
using UnityEngine.UIElements;

namespace HomeRange.App
{
    /// <summary>The swing drawn out: club path and face from above, and where the ball met the face.</summary>
    public static class SwingView
    {
        static readonly Color PathCol = new Color(1, .74f, .36f), FaceCol = new Color(.42f, .72f, 1);
        public static bool Has(Reading s) => s != null && (s.Path != null || s.Face != null || s.ImpactH != null);
        /// <summary>The strike can come from the other launch monitor's reading of the same swing.</summary>
        static Reading Strike(Shot s) => s.ImpactH != null ? s : s.Readings.FirstOrDefault(r => r.ImpactH != null);

        public static void Draw(VisualElement p, Shot s, IEnumerable<Shot> session, string handed, bool swapped, Action swap)
        {
            var hit = Strike(s); if (!Has(s) && hit == null) { Ui.Text(p, $"{Named.Device(s.Device) ?? "The launch monitor"} sent no club data for this swing.", "note"); return; }
            float side = handed == "LH" ? -1 : 1;
            if (s.Path != null || s.Face != null) { Ui.Text(p, "From above", "optlabel"); Above(p, s, side); }
            if (hit != null) { Face(p, s, hit, session, side, swapped); Ui.Btn(p, "Toe and heel look swapped? Switch them", false, swap, "tiny", "swapstrike"); }
            else Ui.Text(p, "No strike point for this swing. Some launch monitors send one, the R10 doesn't.", "note");
            string from = s.ClubFrom ?? s.Device ?? ""; if (!s.IsDemo && (from.Contains("SkyTrak") || hit != null)) Ui.Text(p, "Many launch monitors work out their club numbers from the ball flight, so use them as a guide.", "note");
        }

        static string Side(double v) => Math.Abs(v) < .05 ? "straight" : $"{Math.Abs(v):0.0}° {(v > 0 ? "right" : "left")}";
        static void Above(VisualElement p, Shot s, float side)
        {
            const float W = 296, H = 150, X = W / 2, Y = 92; var c = new Chart(W, H); p.Add(c); for (float y = 8; y < H - 6; y += 12) c.Line(new Color(1, 1, 1, .28f), X, y, X, y + 6); c.Say("target", X + 8, 10, -1);
            Vector2 Dir(double deg) { float a = Mathf.Clamp((float)deg * 2.5f, -48, 48) * Mathf.Deg2Rad; return new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); }      // drawn 2.5 times larger
            var at = new Vector2(X, Y);
            if (s.Path != null) { var d = Dir(s.Path.Value); Vector2 a = at - d * 52, b = at + d * 70, n = new Vector2(-d.y, d.x); c.Path(PathCol, 3, new[] { a, b }); c.Path(PathCol, 0, new[] { b + d * 9, b - n * 6, b + n * 6 }, true); }
            if (s.Face != null) { var d = Dir(s.Face.Value); var n = new Vector2(-d.y, d.x); var f = at - d * 9; c.Path(FaceCol, 5, new[] { f - n * 25, f + n * 25 }); for (int i = 0; i < 5; i++) c.Path(FaceCol, 2, new[] { at + d * (10 + i * 12), at + d * (16 + i * 12) }); }
            c.Dot(Color.white, X, Y, 6);
            void Key(Color col, string name, string text) { var r = Ui.Row(p, "row", Justify.SpaceBetween); var l = Ui.Row(r); Ui.Swatch(l, col); Ui.Text(l, name, "k"); Ui.Text(r, text, "v"); }
            if (s.Path != null) Key(PathCol, "Path", Side(s.Path.Value) + (Math.Abs(s.Path.Value) < .5 ? "" : s.Path.Value * side > 0 ? ", in to out" : ", out to in")); if (s.Face != null) Key(FaceCol, "Face to target", Side(s.Face.Value));
            if (s.Path == null || s.Face == null) return; double ftp = s.Face.Value - s.Path.Value; Key(Color.white, "Face to path", Math.Abs(ftp) < .5 ? "square" : $"{Math.Abs(ftp):0.0}° {(ftp * side > 0 ? "open" : "closed")}");
            string start = Math.Abs(s.Face.Value) < 1 ? "starts near the target line" : $"starts {(s.Face.Value > 0 ? "right" : "left")}", bend = Math.Abs(ftp) < 1 ? "flies nearly straight" : $"curves {(ftp > 0 ? "right" : "left")}"; Ui.Text(p, $"A centred strike {start} and {bend}. Angles are drawn larger than real.", "note");
        }

        static void Face(VisualElement p, Shot s, Reading hit, IEnumerable<Shot> session, float side, bool swapped)
        {
            double h0 = hit.ImpactH.Value * (swapped ? -1 : 1); Ui.Text(p, "Where it met the face", "optlabel"); Ui.Text(p, "This swing: " + Words(h0, hit.ImpactV ?? 0), "para"); const float W = 296, H = 150, K = 2.2f, X = W / 2, Y = 72; bool wood = s.Club == "DR" || (s.Club ?? "").StartsWith("W") || (s.Club ?? "").StartsWith("H"); var c = new Chart(W, H); p.Add(c); var line = new Color(1, 1, 1, .5f); var fill = new Color(1, 1, 1, .07f);
            // Seen from in front of the club: for a right-hander the toe is on the left
            float toe = -side; Vector2 At(double h, double v) => new Vector2(X + toe * Mathf.Clamp((float)h, -52, 52) * K, Y - Mathf.Clamp((float)v, -32, 32) * K);
            var o = new List<Vector2>(); if (wood) { float w = s.Club == "DR" ? 52 : 40, h = s.Club == "DR" ? 27 : 18; for (int i = 0; i < 40; i++) { float a = i * Mathf.PI / 20, q = Mathf.Cos(a), r = Mathf.Sin(a); o.Add(At(w * Mathf.Sign(q) * Mathf.Pow(Mathf.Abs(q), .8f), h * Mathf.Sign(r) * Mathf.Pow(Mathf.Abs(r), .8f) + (q > 0 ? 2 * q : 0))); } }
            else foreach (var (h, v) in new[] { (-38f, -19f), (-30f, -24f), (20f, -25f), (36f, -21f), (42f, -8f), (42f, 14f), (36f, 27f), (26f, 30f), (8f, 21f), (-20f, 8f), (-38f, 1f) }) o.Add(At(h, v));
            c.Path(fill, 0, o, true); o.Add(o[0]); c.Path(line, 2, o); if (!wood) for (int g = -20; g <= 8; g += 5) { Vector2 a = At(-22, g), b = At(26, g); c.Line(new Color(1, 1, 1, .14f), a.x, a.y, b.x, b.y); }
            Vector2 l0 = At(-7, 0), l1 = At(7, 0), l2 = At(0, -7), l3 = At(0, 7); c.Line(line, l0.x, l0.y, l1.x, l1.y); c.Line(line, l2.x, l2.y, l3.x, l3.y); c.Say("Toe", toe < 0 ? 4 : W - 4, H - 10, toe < 0 ? -1 : 1); c.Say("Heel", toe < 0 ? W - 4 : 4, H - 10, toe < 0 ? 1 : -1);
            float flip = swapped ? -1 : 1; var faint = BallView.ClubColor(s.Key); faint.a = .35f; var list = session.Where(x => x.Key == s.Key && !x.Excluded && x.IsDemo == s.IsDemo).Select(Strike).Where(r => r != null).ToList();
            foreach (var r in list.Skip(Math.Max(0, list.Count - 30))) { var q = At(r.ImpactH.Value * flip, r.ImpactV ?? 0); c.Dot(faint, q.x, q.y, 4); }
            double hh = hit.ImpactH.Value * flip, vv = hit.ImpactV ?? 0; var z = At(hh, vv); c.Dot(Color.white, z.x, z.y, 8); c.Dot(BallView.ClubColor(s.Key), z.x, z.y, 6);
            if (list.Count >= 3) Ui.Text(p, $"Average of {list.Count} this session: {Words(list.Average(r => r.ImpactH.Value) * flip, list.Average(r => r.ImpactV ?? 0))}", "note");
        }
        static string Words(double h, double v)
        {
            string a = Math.Abs(h) < 1.5 ? "" : $"{Math.Abs(h):0} mm toward the {(h > 0 ? "toe" : "heel")}", b = Math.Abs(v) < 1.5 ? "" : $"{Math.Abs(v):0} mm {(v > 0 ? "high" : "low")}"; return a == "" && b == "" ? "centred" : a == "" ? b : b == "" ? a : a + ", " + b;
        }
    }
}
