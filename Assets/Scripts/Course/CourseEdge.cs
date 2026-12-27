using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>How the player wants penalties handled. Set from the options.</summary>
    public static class Rules
    {
        public enum Then { Ask, Drop, Replay }
        /// <summary>Is there out of bounds; may a player drop for two strokes instead of going back (Model Local Rule E-5); do penalty strokes count.</summary>
        public static bool Bounds = true, DropForTwo = true, Count = true; public static Then After = Then.Ask;
        /// <summary>The longest club but the putter, in metres (46 inches).</summary>
        public const float Club = 1.17f;
    }

    /// <summary>Where the course ends: the outline from the map, with the shore of a coast course added, and white stakes along it.</summary>
    public class CourseEdge
    {
        const float Cell = 4, Ball = .02134f; readonly float[][] ring; readonly CourseBuilder land; readonly float half; readonly int n; readonly bool[] shore; readonly List<Vector2[]> odd = new List<Vector2[]>();
        public GameObject Stakes { get; private set; } public GameObject Line { get; private set; } public int StakeCount { get; private set; }

        public static bool Hazard(string surface) => surface == "water" || surface == "rock" || surface == "beach";

        public CourseEdge(CourseFile c, CourseBuilder land)
        {
            ring = c.boundary != null && c.boundary.Length > 2 ? c.boundary : null; this.land = land; half = c.size / 2; n = Mathf.CeilToInt(c.size / Cell); if (ring == null) return;
            // A hole that is drawn partly outside the outline still belongs to the course
            foreach (var h in c.holes ?? new CourseFile.Hole[0]) if (!In(h.pin) || h.tees.Values.Any(t => !In(t))) foreach (var t in h.tees.Values) odd.Add(new[] { t }.Concat(h.way).Concat(new[] { h.pin }).Select(p => new Vector2(p[0], p[1])).ToArray());
            if (c.coast) shore = Shore();
        }
        bool In(float[] p) => CourseShot.Inside(ring, p[0], p[1]);
        Vector2 Middle(int i) => new Vector2((i % n + .5f) * Cell - half, (i / n + .5f) * Cell - half);

        /// <summary>Outlines on the map run along the top of the cliffs. The sea, the rocks and beaches beside it, and the strip up to them, are part of the course: a penalty area, not out of bounds.</summary>
        bool[] Shore()
        {
            var bad = new bool[n * n]; var wet = new List<int>(); float level = float.MaxValue; var high = new float[n * n];
            for (int i = 0; i < bad.Length; i++) { var p = Middle(i); string s = land.SurfaceAt(p.x, p.y); bad[i] = Hazard(s); if (s == "water") { wet.Add(i); high[i] = land.HeightAt(p.x, p.y); level = Mathf.Min(level, high[i]); } }
            var sea = Reach(wet.Where(i => high[i] < level + .6f), 15, i => bad[i]); var near = Reach(Enumerable.Range(0, bad.Length).Where(i => sea[i]), 10, _ => true);
            var edge = new List<int>(); for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++) { var a = new Vector2(ring[j][0], ring[j][1]); var b = new Vector2(ring[i][0], ring[i][1]); int k = Mathf.CeilToInt(Vector2.Distance(a, b) / Cell); for (int s = 0; s <= k; s++) { int q = At(Vector2.Lerp(a, b, k == 0 ? 0 : s / (float)k)); if (q >= 0) edge.Add(q); } }
            var close = Reach(edge, 10, _ => true); var o = new bool[n * n]; for (int i = 0; i < o.Length; i++) o[i] = sea[i] || near[i] && close[i]; return o;
        }
        /// <summary>Every square within so many steps of the first ones.</summary>
        bool[] Reach(IEnumerable<int> from, int steps, System.Func<int, bool> ok)
        {
            var o = new bool[n * n]; var now = from.Distinct().ToList(); foreach (int i in now) o[i] = true;
            for (int s = 0; s < steps && now.Count > 0; s++) { var next = new List<int>(); foreach (int i in now) for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { int x = i % n + dx, z = i / n + dz; if (x < 0 || z < 0 || x >= n || z >= n) continue; int k = z * n + x; if (!o[k] && ok(k)) { o[k] = true; next.Add(k); } } now = next; }
            return o;
        }
        int At(Vector2 p) { int x = Mathf.FloorToInt((p.x + half) / Cell), z = Mathf.FloorToInt((p.y + half) / Cell); return x < 0 || z < 0 || x >= n || z >= n ? -1 : z * n + x; }
        public static float Off(Vector2[] line, Vector2 p) { float m = float.MaxValue; for (int i = 1; i < line.Length; i++) { var d = line[i] - line[i - 1]; float t = d.sqrMagnitude < 1e-6f ? 0 : Mathf.Clamp01(Vector2.Dot(p - line[i - 1], d) / d.sqrMagnitude); m = Mathf.Min(m, Vector2.Distance(p, line[i - 1] + d * t)); } return m; }

        /// <summary>Is this spot on the course?</summary>
        public bool Has(float x, float z)
        {
            if (ring == null || CourseShot.Inside(ring, x, z)) return true; var p = new Vector2(x, z); if (shore != null) { int i = At(p); if (i < 0 ? land.Map.Sea(Mathf.Clamp(x, 1 - half, half - 1), Mathf.Clamp(z, 1 - half, half - 1)) : shore[i]) return true; }
            foreach (var l in odd) if (Off(l, p) < 45) return true; return false;
        }
        /// <summary>A ball is out only when all of it is out.</summary>
        public bool Out(Vector3 p) => ring != null && !Has(p.x, p.z) && !Has(p.x + Ball, p.z) && !Has(p.x - Ball, p.z) && !Has(p.x, p.z + Ball) && !Has(p.x, p.z - Ball);

        /// <summary>White stakes every 25 metres, and a white line for the view from above.</summary>
        public void Mark(Transform root, Material solid, Material line)
        {
            if (ring == null) return; var v = new List<Vector3>(); var t = new List<int>(); var lv = new List<Vector3>(); var lt = new List<int>(); float next = 0; Vector3? last = null;
            for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
            {
                var a = new Vector2(ring[j][0], ring[j][1]); var b = new Vector2(ring[i][0], ring[i][1]); float len = Vector2.Distance(a, b); if (len < .01f) continue; var d = (b - a) / len; var side = new Vector2(-d.y, d.x);
                for (float s = 0; s < len; s += 2.5f)
                {
                    var p = a + d * s; bool one = Has(p.x + side.x * 3, p.y + side.y * 3), two = Has(p.x - side.x * 3, p.y - side.y * 3); next -= Mathf.Min(2.5f, len - s); if (one == two) { last = null; continue; }        // only where the course really ends
                    var q = new Vector3(p.x, land.HeightAt(p.x, p.y), p.y); if (last.HasValue && Vector3.Distance(last.Value, q) < 12) { var w = new Vector3(side.x, 0, side.y) * .7f; var up = Vector3.up * .8f; int k = lv.Count; lv.Add(last.Value - w + up); lv.Add(last.Value + w + up); lv.Add(q + w + up); lv.Add(q - w + up); lt.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3, k, k + 2, k + 1, k, k + 3, k + 2 }); } last = q;
                    if (next > 0) continue; string on = land.SurfaceAt(p.x, p.y); if (Hazard(on) || on == "road" || on == "walk" || on == "path" || on == "green" || on == "tee" || land.Open(q) != q) continue; next = 25; Stake(v, t, q); StakeCount++;
                }
            }
            Stakes = Make("Boundary stakes", root, v, t, solid); Line = Make("Boundary line", root, lv, lt, line); Line.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; Line.SetActive(false);
        }
        static void Stake(List<Vector3> v, List<int> t, Vector3 at)
        {
            const float w = .045f, h = 1.05f; Vector3 P(int x, int y, int z) => at + new Vector3(x * w, y == 0 ? -.3f : h, z * w);
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { int k = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            Face(P(-1, 0, -1), P(-1, 1, -1), P(1, 1, -1), P(1, 0, -1)); Face(P(1, 0, -1), P(1, 1, -1), P(1, 1, 1), P(1, 0, 1)); Face(P(1, 0, 1), P(1, 1, 1), P(-1, 1, 1), P(-1, 0, 1)); Face(P(-1, 0, 1), P(-1, 1, 1), P(-1, 1, -1), P(-1, 0, -1)); Face(P(-1, 1, -1), P(-1, 1, 1), P(1, 1, 1), P(1, 1, -1));
        }
        static GameObject Make(string name, Transform root, List<Vector3> v, List<int> t, Material m)
        {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetTriangles(t, 0); mesh.SetColors(Enumerable.Repeat(Color.white, v.Count).ToList()); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var o = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)); o.transform.SetParent(root); o.GetComponent<MeshFilter>().sharedMesh = mesh; o.GetComponent<MeshRenderer>().sharedMaterial = m; return o;
        }
    }
}
