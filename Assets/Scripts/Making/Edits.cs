using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>One change on top of the map. They are kept in draft.json in the order they were made, so any of them can be taken back.</summary>
    public class Edit
    {
        public int id; public string what, kind, note; public float[][] points; public int hole; public float width, amount, soft; public string roof, wall;       // points: metres east and north of the middle of the course
        [Newtonsoft.Json.JsonIgnore] public Vector2[] Line => points.Select(p => new Vector2(p[0], p[1])).ToArray();
        public static readonly string[] Kinds = { "rough", "lawn", "fairway", "bunker", "water", "native", "woodland", "rock", "path", "green", "tee" }, Trees = { "broadleaf_a", "broadleaf_b", "conifer", "shrub", "cypress" }, Buildings = { "house", "clubhouse", "large", "shed", "pier" }, Roofs = { "pitched", "flat" }, Walls = { "white", "cream", "grey", "tan", "brown", "brick" };
    }

    public partial class CourseMaker
    {
        List<Edit> edits = new List<Edit>(); readonly Dictionary<Edit, Vector2[]> drawn = new Dictionary<Edit, Vector2[]>(); bool applied;
        public int Lost { get; private set; }         // planted trees that had no room

        static Vector2[] Ring(Vector2[] p) => p[0] == p[p.Length - 1] ? p : p.Append(p[0]).ToArray();
        /// <summary>Rounds the corners off, the way a mower or a digger would.</summary>
        static Vector2[] Round(Vector2[] p) { var a = p[0] == p[p.Length - 1] ? p.Take(p.Length - 1).ToArray() : p; for (int k = 0; k < 3 && a.Length < 300; k++) { var b = new List<Vector2>(); for (int i = 0; i < a.Length; i++) { var q = a[(i + 1) % a.Length]; b.Add(Vector2.Lerp(a[i], q, .25f)); b.Add(Vector2.Lerp(a[i], q, .75f)); } a = b.ToArray(); } return Ring(a); }
        public bool Has(Edit e) => edits.Contains(e);
        public Vector2[] Outline(Edit e) => drawn.TryGetValue(e, out var o) ? o : e.Line;

        /// <summary>Takes the edits over, one after another. Throws, in words for a person, when one can't be done.</summary>
        public void Apply(IEnumerable<Edit> list)
        {
            if (applied) return; applied = true; foreach (var e in list) { if (plan != null && e.id <= plan.upTo && (e.what == "area" || e.what == "path" || e.what == "pin" || e.what == "ground")) continue; Add(e); edits.Add(e); }
        }
        Line HoleOf(Edit e) => holes.FirstOrDefault(h => h.Number == e.hole) ?? throw new Exception($"This course has no hole {e.hole}.");
        void Add(Edit e)
        {
            if (e.points == null || e.points.Length == 0 || e.points.Any(p => p == null || p.Length != 2 || float.IsNaN(p[0]) || float.IsNaN(p[1]))) throw new Exception("Each point has to be two numbers: metres east and metres north of the middle of the course."); if (e.points.Length > 400) throw new Exception("That is more than 400 points."); float far = Size / 2 - 10; if (e.points.Any(p => Mathf.Abs(p[0]) > far || Mathf.Abs(p[1]) > far)) throw new Exception($"A point lies off the land that was built. It reaches {far:0} metres each way from the middle.");
            bool shape = e.what == "area" || e.what == "clear_trees" || e.what == "clear_buildings" || e.what == "ground"; if (shape) { if (e.points.Length < 3) throw new Exception("An area needs at least three points."); bool soft = e.what == "area" && e.kind != "tee"; var o = soft ? Round(e.Line) : Ring(e.Line); if (Area(o) < 4) throw new Exception("That area is smaller than 4 square metres."); drawn[e] = o; }
            if (e.what == "area")
            {
                if (!Edit.Kinds.Contains(e.kind)) throw new Exception("Ground can be: " + string.Join(", ", Edit.Kinds) + "."); var o = drawn[e]; var s = new Shape { Rings = new List<Vector2[]> { o }, Middle = Mean(o), Size = Area(o) };
                if (e.kind == "green") { var h = HoleOf(e); if (s.Size < 60 || s.Size > 4000) throw new Exception($"That green is {s.Size:0} square metres. It has to be 60 to 4,000."); var old = h.Green; h.Green = s; if (h.Pin == null || !In(o, h.Pin.Value)) h.Pin = Within(o, s.Middle); if (!holes.Any(x => x.Green == old)) Of("green").Remove(old); }
                foreach (var h in holes)
                {
                    if (e.kind != "green" && In(o, Pin(h))) throw new Exception($"That would cover the pin on hole {h.Number}. Draw a new green for the hole first, or move the pin."); if (e.kind == "tee") continue;
                    var gone = h.Tees.Where(t => In(o, t.Middle)).ToList(); if (gone.Count == 0) continue; if (gone.Count == h.Tees.Count) throw new Exception($"That would cover the only tee left on hole {h.Number}. Draw another tee for it first."); foreach (var t in gone) { h.Tees.Remove(t); if (!holes.Any(x => x.Tees.Contains(t))) Of("tee").Remove(t); }
                }
                if (e.kind == "tee") { var h = HoleOf(e); if (s.Size < 12 || s.Size > 3000) throw new Exception($"That tee is {s.Size:0} square metres. It has to be 12 to 3,000."); h.Tees.Add(s); }
                if (e.kind == "water") Put("water", s);
            }
            else if (e.what == "path") { if (e.points.Length < 2) throw new Exception("A path needs at least two points."); if (e.width < 1 || e.width > 30) throw new Exception("The width has to be 1 to 30 metres."); if (e.kind != "path" && e.kind != "water") throw new Exception("A line can be a path or water."); foreach (var h in holes) { if (Off(e.Line, Pin(h), Long(e.Line)) < e.width / 2 + 2) throw new Exception($"That would run over the pin on hole {h.Number}."); } }
            else if (e.what == "pin") { var h = HoleOf(e); var p = e.Line[0]; if (!In(h.Green.Outline, p)) throw new Exception($"That spot is not on the green of hole {h.Number}. Its middle is at {h.Green.Middle.x:0.0}, {h.Green.Middle.y:0.0}."); var r = Ring(h.Green.Outline); if (Off(r, p, Long(r)) < 2) throw new Exception("The pin has to be at least 2 metres from the edge of the green."); h.Pin = p; }
            else if (e.what == "trees") { if (!Edit.Trees.Contains(e.kind) && e.kind != "mixed") throw new Exception("Trees can be: mixed, " + string.Join(", ", Edit.Trees) + "."); if (e.amount < .4f || e.amount > 2) throw new Exception("The size of trees has to be 0.4 to 2."); }
            else if (e.what == "ground") { if (e.kind != "raise" && e.kind != "level") throw new Exception("Ground can be raised (or lowered) or levelled."); if (Mathf.Abs(e.amount) > 15) throw new Exception("Ground can go up or down by 15 metres at most."); if (e.soft < 0 || e.soft > 60) throw new Exception("The slope at the edge has to be 0 to 60 metres wide."); }
            else if (e.what == "building") AddHouse(e);
            else if (e.what == "clear_buildings") houses.RemoveAll(h => In(drawn[e], Mean(h.Line)));
            else if (e.what != "clear_trees") throw new Exception("There is no edit called " + e.what + ".");
        }

        /// <summary>Everything a shape or line covers becomes its kind of ground. The sea stays the sea.</summary>
        void Paint(Dictionary<string, bool[]> ground)
        {
            var m = new bool[SR * SR]; foreach (var e in edits)
            {
                if (e.what != "area" && e.what != "path") continue; Array.Clear(m, 0, m.Length); if (e.what == "area") Raster.Fill(m, SR, Size, new[] { drawn[e] }); else Raster.Stroke(m, SR, Size, e.Line, e.width);
                bool path = e.kind == "path"; var g = ground["green"]; var t = ground["tee"]; foreach (var k in ground) { bool me = k.Key == e.kind; var a = k.Value; System.Threading.Tasks.Parallel.For(0, SR, z => { for (int i = z * SR; i < z * SR + SR; i++) if (m[i] && (e.what == "area" || !g[i] && !t[i])) a[i] = me; }); }
            }
        }
        /// <summary>Raises, lowers and levels the ground.</summary>
        void Shape2(float[] H, float hc)
        {
            float half = Size / 2; int I(float v) => Mathf.Clamp(Mathf.RoundToInt((v + half) / hc), 0, HR - 1); foreach (var e in edits)
            {
                if (e.what != "ground") continue; var o = drawn[e]; int x0 = I(o.Min(p => p.x)), x1 = I(o.Max(p => p.x)), z0 = I(o.Min(p => p.y)), z1 = I(o.Max(p => p.y)); double sum = 0; int n = 0; var f = new float[(x1 - x0 + 1) * (z1 - z0 + 1)];
                System.Threading.Tasks.Parallel.For(z0, z1 + 1, z => { for (int x = x0; x <= x1; x++) { var q = new Vector2(x * hc - half, z * hc - half); if (!In(o, q)) continue; float d = float.MaxValue; for (int i = 1; i < o.Length; i++) { var v = o[i] - o[i - 1]; d = Mathf.Min(d, (q - o[i - 1] - v * Mathf.Clamp01(Vector2.Dot(q - o[i - 1], v) / Mathf.Max(v.sqrMagnitude, 1e-6f))).sqrMagnitude); } f[(z - z0) * (x1 - x0 + 1) + x - x0] = e.soft <= 0 ? 1 : Mathf.SmoothStep(0, 1, Mathf.Sqrt(d) / e.soft); } });
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (f[(z - z0) * (x1 - x0 + 1) + x - x0] > 0) { sum += H[z * HR + x]; n++; } if (n == 0) continue; float mean = (float)(sum / n);
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { float w = f[(z - z0) * (x1 - x0 + 1) + x - x0]; if (w > 0) H[z * HR + x] = e.kind == "level" ? Mathf.Lerp(H[z * HR + x], mean + e.amount, w) : H[z * HR + x] + e.amount * w; }
            }
        }
        /// <summary>Takes away the trees in cleared areas and adds the planted ones.</summary>
        void Gardener(List<float[]> list, Func<float, float, bool> free, bool west)
        {
            Lost = 0; foreach (var e in edits)
            {
                if (e.what == "clear_trees") { var o = drawn[e]; list.RemoveAll(t => In(o, new Vector2(t[1], t[2]))); continue; } if (e.what != "trees") continue; var rng = new System.Random(e.id * 7919 + 11);
                foreach (var p in e.Line) { double a = rng.NextDouble(), b = rng.NextDouble(), c = rng.NextDouble(); if (!free(p.x, p.y)) { Lost++; continue; } int k = e.kind == "mixed" ? SeaWind && a < .45 ? 4 : a < (west ? .7 : .35) ? 2 : a < .7 ? 0 : 1 : Array.IndexOf(Edit.Trees, e.kind); list.Add(new[] { k, (float)Math.Round(p.x, 2), (float)Math.Round(p.y, 2), (float)Math.Round(e.amount * (.88f + .24f * b), 3), k == 4 ? Downwind(c) : (float)Math.Round(c * 360, 1) }); }
            }
        }
    }
}
