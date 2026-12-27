using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>The buildings and piers of a course: their shapes on screen, and the walls and roofs a ball can hit.
    /// Built from outlines alone, so walls get windows and roofs get their slopes from the shape.</summary>
    public partial class Town
    {
        const float Cell = 128, Eave = .45f, Story = 2.9f;
        class Block { public Vector2[] O; public float Floor, Top, Rise, Slope; public bool Pier, Span; public string Side; public Vector2 A, Dir, EndA, EndB; public float Len, Y1; public float X0, X1, Z0, Z1; }
        class Part { public List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public List<Vector4> U = new List<Vector4>(); public List<Vector2> K = new List<Vector2>(); public List<Color32> C = new List<Color32>(); public List<int> T = new List<int>(); }
        readonly List<Block> all = new List<Block>(); readonly Dictionary<(int, int), List<Block>> grid = new Dictionary<(int, int), List<Block>>(); readonly Dictionary<(int, int), Part> parts = new Dictionary<(int, int), Part>(); const float Near = 24;
        public int Count => all.Count(b => !b.Span);
        static readonly Dictionary<string, Color> Walls = new Dictionary<string, Color> { ["white"] = new Color(.86f, .85f, .82f), ["cream"] = new Color(.80f, .73f, .60f), ["grey"] = new Color(.52f, .54f, .55f), ["tan"] = new Color(.64f, .54f, .42f), ["brown"] = new Color(.37f, .28f, .21f), ["brick"] = new Color(.43f, .29f, .24f) };
        static readonly Color[] Roofs = { new Color(.23f, .22f, .22f), new Color(.31f, .27f, .24f), new Color(.36f, .34f, .33f), new Color(.27f, .20f, .17f) };

        public Town(CourseFile c, CourseBuilder land, Material m, Transform root)
        {
            if (c.buildings != null) foreach (var b in Models.Left(c)) { try { Raise(b, land); } catch (Exception e) { Debug.LogWarning("[course] a building was left out: " + e.Message); } }
            if (c.bridges != null) spans = c.bridges; if (c.bridges != null) foreach (var b in c.bridges) { try { Span(b, land, c.low ?? 0); } catch (Exception e) { Debug.LogWarning("[course] a bridge was left out: " + e.Message); } }
            var home = new GameObject("Buildings").transform; home.SetParent(root); foreach (var p in parts)
            {
                var q = p.Value; var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(q.V); mesh.SetNormals(q.N); mesh.SetUVs(0, q.U); mesh.SetUVs(1, q.K); mesh.SetColors(q.C); mesh.SetTriangles(q.T, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
                var o = new GameObject($"Buildings {p.Key}", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)); o.transform.SetParent(home); o.GetComponent<MeshFilter>().sharedMesh = mesh; o.GetComponent<MeshRenderer>().sharedMaterial = m;
            }
            parts.Clear();
        }

        // ---- What a ball meets ----
        IEnumerable<Block> By(float x, float z) => grid.TryGetValue(((int)Mathf.Floor(x / Near), (int)Mathf.Floor(z / Near)), out var l) ? l : Enumerable.Empty<Block>();
        static bool In(Vector2[] p, float x, float z) { bool r = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i].y > z != p[j].y > z && x < (p[j].x - p[i].x) * (z - p[i].y) / (p[j].y - p[i].y) + p[i].x) r = !r; return r; }
        static float Edge(Vector2[] p, Vector2 q, out Vector2 at, out Vector2 wall) { float best = float.MaxValue; at = q; wall = Vector2.right; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) { var d = p[i] - p[j]; var e = p[j] + d * Mathf.Clamp01(Vector2.Dot(q - p[j], d) / Mathf.Max(d.sqrMagnitude, 1e-6f)); float m = (q - e).sqrMagnitude; if (m < best) { best = m; at = e; wall = d.normalized; } } return Mathf.Sqrt(best); }
        static float Height(Block b, Vector2 q) => b.Top + (b.Rise > 0 ? Mathf.Min(b.Rise, Edge(b.O, q, out _, out _) * b.Slope) : 0);
        Block Within(Vector3 p) { foreach (var b in By(p.x, p.z)) if (p.x > b.X0 && p.x < b.X1 && p.z > b.Z0 && p.z < b.Z1 && In(b.O, p.x, p.z)) { var q = new Vector2(p.x, p.z); if (b.Span ? p.y > Top(b, q) - Thick && p.y < Top(b, q) : b.Pier ? p.y > b.Top - .35f && p.y < b.Top : p.y < Height(b, q)) return b; } return null; }
        public bool Blocks(Vector3 p) => Within(p) != null;
        /// <summary>What Off met last: wood, wall or roof.</summary>
        public string Met { get; private set; }
        /// <summary>The way a ball goes on when the next step from p to q would take it into a building.</summary>
        public Vector3 Off(Vector3 p, Vector3 q, Vector3 v)
        {
            var b = Within(q); if (b == null) return v; Met = b.Side; Vector3 n; var g = new Vector2(p.x, p.z); if (In(b.O, p.x, p.z) || p.y > b.Top + b.Rise) { if (b.Pier && p.y < (b.Span ? Top(b, g) - Thick * .5f : b.Top)) n = Vector3.down; else { n = Vector3.up; if (b.Rise > 0) { Met = "roof"; Edge(b.O, new Vector2(q.x, q.z), out var at, out _); var o = at - new Vector2(q.x, q.z); if (o.sqrMagnitude > 1e-4f) { o.Normalize(); n = new Vector3(o.x * b.Slope, 1, o.y * b.Slope).normalized; } } } }
            else { Edge(b.O, g, out var at, out var wall); var o = g - at; n = o.sqrMagnitude > 1e-6f ? new Vector3(o.x, 0, o.y).normalized : new Vector3(-wall.y, 0, wall.x); if (Vector3.Dot(n, v) > 0) n = -n; }
            float into = Vector3.Dot(v, n); var along = v - n * into; return along * (n.y > .5f ? .8f : .6f) + n * Mathf.Max(-into * .38f, .25f);
        }
        /// <summary>The nearest place outside, for a ball that ended up in or on a building.</summary>
        public Vector3 Out(Vector3 p) { if (On(p.x, p.z, p.y) is Block d0) { var g = new Vector2(p.x, p.z); var e = (g - d0.EndA).sqrMagnitude < (g - d0.EndB).sqrMagnitude ? d0.EndA : d0.EndB; return new Vector3(e.x, p.y, e.y); } for (int k = 0; k < 4; k++) { var b = By(p.x, p.z).FirstOrDefault(x => !x.Pier && In(x.O, p.x, p.z)); if (b == null) break; var q = new Vector2(p.x, p.z); Edge(b.O, q, out var at, out _); var d = at - q; d = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right; var e = at + d * .4f; p = new Vector3(e.x, p.y, e.y); } return p; }
        /// <summary>Metres from a spot to the nearest wall, for tests; 0 inside.</summary>
        public IEnumerable<(Vector2 middle, float floor, float top, bool pier, Vector2[] outline)> List() => all.Where(b => !b.Span).Select(b => (new Vector2((b.X0 + b.X1) / 2, (b.Z0 + b.Z1) / 2), b.Floor, b.Top + b.Rise, b.Pier, b.O));

        // ---- Shapes ----
        Part here; Color32 paint;
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector2 size, int kind) { Tri(a, b, c, n, ua, ub, uc, size, kind); int k = here.V.Count; here.V.Add(d); here.N.Add(n); here.U.Add(new Vector4(ud.x, ud.y, size.x, size.y)); here.K.Add(new Vector2(kind, 0)); here.C.Add(paint); here.T.Add(k - 3); here.T.Add(k - 1); here.T.Add(k); }
        void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 size, int kind) { int k = here.V.Count; foreach (var (p, u) in new[] { (a, ua), (b, ub), (c, uc) }) { here.V.Add(p); here.N.Add(n); here.U.Add(new Vector4(u.x, u.y, size.x, size.y)); here.K.Add(new Vector2(kind, 0)); here.C.Add(paint); } here.T.Add(k); here.T.Add(k + 1); here.T.Add(k + 2); }
        static Vector3 At(Vector2 p, float y) => new Vector3(p.x, y, p.y);
        const int Wall = 0, Shingle = 1, FlatRoof = 2, Trim = 3, Deck = 4;

        void Raise(CourseFile.Building f, CourseBuilder land)
        {
            var o = f.outline.Select(p => new Vector2(p[0], p[1])).ToArray(); if (o.Length < 3) return; float turn = 0; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) turn += o[j].x * o[i].y - o[i].x * o[j].y; if (turn < 0) { Array.Reverse(o); turn = -turn; }       // counter-clockwise from above, so outside is on the right
            float lo = float.MaxValue, hi = float.MinValue, sum = 0; int n = 0; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { int k = Mathf.Max(1, (int)((o[i] - o[j]).magnitude / 3)); for (int s = 0; s < k; s++) { var p = Vector2.Lerp(o[j], o[i], s / (float)k); float h = land.HeightAt(p.x, p.y); lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h); sum += h; n++; } }
            var b = new Block { O = o, Pier = f.kind == "pier", Side = f.kind == "large" || f.wall == "brick" ? "wall" : "wood", X0 = o.Min(p => p.x), X1 = o.Max(p => p.x), Z0 = o.Min(p => p.y), Z1 = o.Max(p => p.y) }; var mid = new Vector2((b.X0 + b.X1) / 2, (b.Z0 + b.Z1) / 2); var key = ((int)Mathf.Floor(mid.x / Cell), (int)Mathf.Floor(mid.y / Cell)); if (!parts.TryGetValue(key, out here)) parts[key] = here = new Part();
            int seed = Mathf.Abs((int)(mid.x * 13.7f) * 31 + (int)(mid.y * 7.3f)); float dice = (seed % 997) / 997f, dice2 = (seed / 7 % 991) / 991f; float shade = .92f + .16f * dice2; Color32 Of(Color c) => (Color32)new Color(c.r * shade, c.g * shade, c.b * shade, 1);
            if (b.Pier) { b.Top = Mathf.Min(Mathf.Max(lo + 1.7f, hi + .15f), lo + 4.5f); b.Floor = lo; Pier(b, land); }
            else
            {
                b.Floor = Mathf.Min(Mathf.Lerp(sum / n, hi, .6f) + .15f, lo + 4); float tall = Mathf.Max(2.2f, f.height); b.Top = b.Floor + tall; var names = f.kind == "large" ? new[] { "cream", "tan", "white", "brick", "grey" } : f.kind == "shed" ? new[] { "brown", "grey", "white", "tan" } : f.kind == "clubhouse" ? new[] { "white", "cream" } : new[] { "white", "cream", "grey", "tan", "brick", "brown", "white", "cream" };
                paint = Of(Walls.TryGetValue(f.wall ?? "", out var w) ? w : Walls[names[(int)(dice * names.Length) % names.Length]]); var roof = Of(Roofs[(int)(dice2 * Roofs.Length) % Roofs.Length]); var walls = paint;
                bool flat = f.roof == "flat" || f.roof == null && (f.kind == "large" && Mathf.Min(b.X1 - b.X0, b.Z1 - b.Z0) > 24); List<(Vector2 a, Vector2 b)> rects = null; Vector2 ax = Vector2.right; if (!flat) { rects = Split(o, turn / 2, out ax); flat = rects == null && !Round(o); }
                float up = flat ? .55f : 0; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { var d = o[i] - o[j]; float l = d.magnitude; if (l < .05f) continue; var nn = new Vector3(d.y, 0, -d.x) / l; float under = lo - .6f - b.Floor; var size = new Vector2(l, tall); Quad(At(o[j], b.Floor + under), At(o[j], b.Top + up), At(o[i], b.Top + up), At(o[i], b.Floor + under), nn, new Vector2(0, under), new Vector2(0, tall + up), new Vector2(l, tall + up), new Vector2(l, under), size, Wall); }
                paint = roof; if (flat) { b.Rise = 0; paint = Of(new Color(.42f, .41f, .40f)); foreach (var (p, q, r) in Cut(o)) Tri(At(p, b.Top), At(q, b.Top), At(r, b.Top), Vector3.up, p, q, r, Vector2.one, FlatRoof); b.Top += up; }
                else if (rects != null) { b.Slope = f.kind == "large" ? .36f : .48f; b.Rise = 0; bool one = rects.Count == 1; foreach (var (p, q) in rects) b.Rise = Mathf.Max(b.Rise, Hip(p, q, ax, b.Top, b.Slope, one && dice < .55f && f.kind != "large", roof, walls)); }
                else { var m = o.Aggregate(Vector2.zero, (s, p) => s + p) / o.Length; float r = o.Average(p => (p - m).magnitude); b.Slope = .45f; b.Rise = Mathf.Min(4, r * .45f); var top = At(m, b.Top + b.Rise); for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { Vector2 p = o[j] + (o[j] - m).normalized * Eave, q = o[i] + (o[i] - m).normalized * Eave; var pa = At(p, b.Top - Eave * .45f); var qa = At(q, b.Top - Eave * .45f); var nn = Vector3.Cross(top - pa, qa - pa).normalized; if (nn.y < 0) nn = -nn; float l = (q - p).magnitude; Tri(pa, top, qa, nn, Vector2.zero, new Vector2(l / 2, r), new Vector2(l, 0), Vector2.one, Shingle); } }
            }
            all.Add(b); for (int x = (int)Mathf.Floor(b.X0 / Near); x <= (int)Mathf.Floor(b.X1 / Near); x++) for (int z = (int)Mathf.Floor(b.Z0 / Near); z <= (int)Mathf.Floor(b.Z1 / Near); z++) { if (!grid.TryGetValue((x, z), out var l)) grid[(x, z)] = l = new List<Block>(); l.Add(b); }
        }
        /// <summary>A sloping roof over one rectangle, given by two corners along the axis ax. Where two of them meet, they simply run into each other, as real roofs do.</summary>
        float Hip(Vector2 p, Vector2 q, Vector2 ax, float eave, float slope, bool gable, Color32 roof, Color32 wall)
        {
            var ay = new Vector2(-ax.y, ax.x); float x0 = p.x - Eave, x1 = q.x + Eave, y0 = p.y - Eave, y1 = q.y + Eave; if (y1 - y0 > x1 - x0) { var t = ax; ax = ay; ay = -t; (x0, x1, y0, y1) = (y0, y1, -x1, -x0); }          // ridge along the longer side
            float half = (y1 - y0) / 2, rise = Mathf.Min(half * slope, 5.5f), low = eave - Eave * slope, ym = (y0 + y1) / 2, run = gable ? 0 : Mathf.Min(half, (x1 - x0) / 2); Vector3 P(float x, float y, float h) => At(ax * x + ay * y, h); float s = Mathf.Sqrt(half * half + rise * rise);
            Vector3 a = P(x0, y0, low), b = P(x1, y0, low), c = P(x1, y1, low), d = P(x0, y1, low), r0 = P(x0 + run, ym, low + rise), r1 = P(x1 - run, ym, low + rise); Vector3 Up(Vector3 u, Vector3 v, Vector3 w) { var n = Vector3.Cross(v - u, w - u).normalized; return n.y < 0 ? -n : n; } float L = x1 - x0; paint = roof;
            Quad(a, r0, r1, b, Up(a, r0, b), Vector2.zero, new Vector2(run, s), new Vector2(L - run, s), new Vector2(L, 0), Vector2.one, Shingle); Quad(c, r1, r0, d, Up(c, r1, d), Vector2.zero, new Vector2(run, s), new Vector2(L - run, s), new Vector2(L, 0), Vector2.one, Shingle);
            if (!gable) { Tri(d, r0, a, Up(d, r0, a), Vector2.zero, new Vector2(half, s), new Vector2(half * 2, 0), Vector2.one, Shingle); Tri(b, r1, c, Up(b, r1, c), Vector2.zero, new Vector2(half, s), new Vector2(half * 2, 0), Vector2.one, Shingle); }
            else { paint = wall; foreach (var (x, n) in new[] { (x0 + Eave, -ax), (x1 - Eave, ax) }) Tri(P(x, y0 + Eave, eave), P(x, ym, low + rise), P(x, y1 - Eave, eave), new Vector3(n.x, 0, n.y), Vector2.zero, new Vector2(half, rise), new Vector2(half * 2, 0), Vector2.one, Trim + 2); }
            // the board under the edge of the roof
            paint = new Color32(214, 211, 204, 255); foreach (var (u, v) in gable ? new[] { (a, b), (c, d), (a, r0), (r0, d), (b, r1), (r1, c) } : new[] { (a, b), (b, c), (c, d), (d, a) }) { var e = v - u; var n = new Vector3(e.z, 0, -e.x).normalized; var down = Vector3.down * .2f; Quad(u + down, u, v, v + down, n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim); } return rise;
        }
        /// <summary>Cuts an outline with square corners into overlapping rectangles, as big as they go. Null when the building isn't square enough.</summary>
        static List<(Vector2, Vector2)> Split(Vector2[] o, float area, out Vector2 ax)
        {
            float cs = 0, sn = 0, len = 0; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { var d = o[i] - o[j]; float l = d.magnitude, a = Mathf.Atan2(d.y, d.x) * 4; cs += l * Mathf.Cos(a); sn += l * Mathf.Sin(a); len += l; } float t = Mathf.Atan2(sn, cs) / 4; ax = new Vector2(Mathf.Cos(t), Mathf.Sin(t)); if (Mathf.Sqrt(cs * cs + sn * sn) / len < .86f || o.Length > 40) return null;
            var x = ax; var p = o.Select(q => new Vector2(Vector2.Dot(q, x), q.y * x.x - q.x * x.y)).ToArray(); List<float> Steps(IEnumerable<float> v) { var g = new List<float>(); float s = 0; int n = 0; foreach (float q in v.OrderBy(q => q)) { if (n > 0 && q - s / n > .7f) { g.Add(s / n); s = 0; n = 0; } s += q; n++; } g.Add(s / n); return g; }
            var X = Steps(p.Select(q => q.x)); var Y = Steps(p.Select(q => q.y)); int w = X.Count - 1, h = Y.Count - 1; if (w < 1 || h < 1 || w > 16 || h > 16) return null; var full = new bool[w, h]; float got = 0; for (int i = 0; i < w; i++) for (int j = 0; j < h; j++) if (full[i, j] = In(p, (X[i] + X[i + 1]) / 2, (Y[j] + Y[j + 1]) / 2)) got += (X[i + 1] - X[i]) * (Y[j + 1] - Y[j]); if (got < area * .85f || got > area * 1.15f) return null;
            var big = new List<(int a, int b, int c, int d, float s)>(); for (int a = 0; a < w; a++) for (int b = 0; b < h; b++) { int top = h; for (int c = a; c < w; c++) { int d = b; while (d < top && full[c, d]) d++; top = d; if (top == b) break; big.Add((a, b, c + 1, top, (X[c + 1] - X[a]) * (Y[top] - Y[b]))); } }
            big = big.OrderByDescending(r => r.s).ToList(); var done = new bool[w, h]; var o2 = new List<(Vector2, Vector2)>(); foreach (var r in big) { bool fresh = false; for (int i = r.a; i < r.c; i++) for (int j = r.b; j < r.d; j++) if (!done[i, j]) { fresh = true; done[i, j] = true; } if (fresh && Mathf.Min(X[r.c] - X[r.a], Y[r.d] - Y[r.b]) > .8f) o2.Add((new Vector2(X[r.a], Y[r.b]), new Vector2(X[r.c], Y[r.d]))); } return o2.Count == 0 || o2.Count > 14 ? null : o2;
        }
        /// <summary>Does it bulge outwards all the way round?</summary>
        static bool Round(Vector2[] o) { for (int i = 0; i < o.Length; i++) { Vector2 a = o[i], b = o[(i + 1) % o.Length], c = o[(i + 2) % o.Length]; if ((b.x - a.x) * (c.y - b.y) - (b.y - a.y) * (c.x - b.x) < -.05f) return false; } return true; }
        /// <summary>Any outline in triangles.</summary>
        internal static IEnumerable<(Vector2, Vector2, Vector2)> Cut(Vector2[] o)
        {
            var l = o.ToList(); float X(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); int left = l.Count * l.Count; while (l.Count > 2 && left-- > 0) { bool cut = false; for (int i = 0; i < l.Count; i++) { Vector2 a = l[(i + l.Count - 1) % l.Count], b = l[i], c = l[(i + 1) % l.Count]; if (X(a, b, c) <= 1e-5f) { if (Mathf.Abs(X(a, b, c)) <= 1e-5f) { l.RemoveAt(i); cut = true; break; } continue; } if (l.Any(q => q != a && q != b && q != c && X(a, b, q) >= 0 && X(b, c, q) >= 0 && X(c, a, q) >= 0)) continue; yield return (a, b, c); l.RemoveAt(i); cut = true; break; } if (!cut) yield break; }
        }
        void Pier(Block b, CourseBuilder land)
        {
            paint = new Color32(128, 106, 84, 255); var o = b.O; Vector2 longest = Vector2.right; float most = 0; for (int i = 0, j = o.Length - 1; i < o.Length; j = i++) { var d = o[i] - o[j]; if (d.magnitude > most) { most = d.magnitude; longest = d.normalized; } } Vector2 Uv(Vector2 p) => new Vector2(Vector2.Dot(p, longest), p.y * longest.x - p.x * longest.y);
            foreach (var (p, q, r) in Cut(o)) Tri(At(p, b.Top), At(q, b.Top), At(r, b.Top), Vector3.up, Uv(p), Uv(q), Uv(r), Vector2.one, Deck);
            for (int i = 0, j = o.Length - 1; i < o.Length; j = i++)
            {
                var d = o[i] - o[j]; float l = d.magnitude; var n = new Vector3(d.y, 0, -d.x) / l; Quad(At(o[j], b.Top - .35f), At(o[j], b.Top), At(o[i], b.Top), At(o[i], b.Top - .35f), n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim);
                for (float s = .3f; s < l; s += 4) { var p = o[j] + d / l * s - new Vector2(n.x, n.z) * .2f; float g = land.HeightAt(p.x, p.y) - 1.5f; if (g > b.Top - .4f) continue; for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2; Vector2 u = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * .13f, v = new Vector2(-u.y, u.x); Quad(At(p + u - v, g), At(p + u - v, b.Top - .2f), At(p + u + v, b.Top - .2f), At(p + u + v, g), new Vector3(u.x, 0, u.y).normalized, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim); } }
            }
        }
    }
}
