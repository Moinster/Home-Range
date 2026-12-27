using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>Between pictures, outlines and flat meshes: what it takes to hand a bunker to Blender and to read it back.</summary>
    public static class Contour
    {
        static float Turn(Vector2[] p) { double s = 0; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) s += (double)p[j].x * p[i].y - (double)p[i].x * p[j].y; return (float)(s / 2); }
        static bool In(Vector2[] p, Vector2 q) { bool r = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i].y > q.y != p[j].y > q.y && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) r = !r; return r; }

        /// <summary>Clean outlines around the marked squares, in metres, one list of rings per shape: the outside first, then its holes. Rings are open.</summary>
        public static List<List<Vector2[]>> Trace(bool[] m, int n, float size, float slack)
        {
            float cell = size / n, half = size / 2; var loops = Edges.Loops(m, n).Select(l => Thin(l.Select(p => new Vector2(Mathf.Clamp(p.x * cell - half, -half, half), Mathf.Clamp(p.y * cell - half, -half, half))).ToArray(), slack)).Where(l => l.Length > 2).ToList();
            var o = loops.Where(l => Turn(l) > 1).OrderBy(Turn).Select(l => new List<Vector2[]> { l }).ToList(); foreach (var h in loops.Where(l => Turn(l) < -1)) { var home = o.FirstOrDefault(s => Turn(s[0]) > -Turn(h) && In(s[0], h[0])); home?.Add(h); } o.Reverse(); return o;
        }
        /// <summary>Leaves out points that lie on the line anyway.</summary>
        static Vector2[] Thin(Vector2[] p, float slack)
        {
            if (p.Length < 5) return p; int far = 0; for (int i = 1; i < p.Length; i++) if ((p[i] - p[0]).sqrMagnitude > (p[far] - p[0]).sqrMagnitude) far = i; var keep = new bool[p.Length]; keep[0] = keep[far] = true; var todo = new Stack<(int, int)>(); todo.Push((0, far)); todo.Push((far, p.Length));
            while (todo.Count > 0) { var (a, b) = todo.Pop(); Vector2 u = p[a], v = p[b % p.Length], d = v - u; float l = Mathf.Max(d.sqrMagnitude, 1e-9f), most = slack; int at = -1; for (int i = a + 1; i < b; i++) { float e = (p[i] - u - d * Mathf.Clamp01(Vector2.Dot(p[i] - u, d) / l)).magnitude; if (e > most) { most = e; at = i; } } if (at < 0) continue; keep[at] = true; todo.Push((a, at)); todo.Push((at, b)); }
            return p.Where((q, i) => keep[i]).ToArray();
        }

        /// <summary>A flat mesh for a shape with holes. Corners are added so that it can follow the ground. False when the outline crosses itself.</summary>
        public static bool Mesh(List<Vector2[]> rings, out List<Vector2> v, out List<int> t, float most = 12)
        {
            v = new List<Vector2>(); t = new List<int>(); var V = v; (int, int) E(int a, int b) => a < b ? (a, b) : (b, a); var all = new List<List<int>>(); double want = 0;
            for (int r = 0; r < rings.Count; r++) { var p = rings[r]; float turn = Turn(p); if (r == 0 ? turn < 0 : turn > 0) p = p.Reverse().ToArray(); want += Turn(p); int at = v.Count; v.AddRange(p); var l = Enumerable.Range(at, p.Length).ToList(); all.Add(l); }
            double X(int a, int b, int c) => ((double)V[b].x - V[a].x) * ((double)V[c].y - V[a].y) - ((double)V[b].y - V[a].y) * ((double)V[c].x - V[a].x); var o = all[0];
            bool Free(int a, int b) { foreach (var l in all) for (int i = 0; i < l.Count; i++) { int c = l[i], d = l[(i + 1) % l.Count]; if (c == a || c == b || d == a || d == b) continue; if (X(a, b, c) > 0 != X(a, b, d) > 0 && X(c, d, a) > 0 != X(c, d, b) > 0) return false; } return true; }
            foreach (var h in all.Skip(1).OrderByDescending(l => l.Max(i => V[i].x)).ToList())
            {
                int hi = h.OrderByDescending(i => V[i].x).First(), at = -1; float best = float.MaxValue; for (int i = 0; i < o.Count; i++) { float d = (V[o[i]] - V[hi]).sqrMagnitude; if (d >= best) continue; int q = o[i], a = o[(i + o.Count - 1) % o.Count], b = o[(i + 1) % o.Count]; bool wide = X(a, q, b) >= 0; bool sees = wide ? X(a, q, hi) > 0 && X(q, b, hi) > 0 : X(a, q, hi) > 0 || X(q, b, hi) > 0; if (sees && Free(q, hi)) { best = d; at = i; } }
                if (at < 0) return false; int s = h.IndexOf(hi); var way = h.Skip(s).Concat(h.Take(s)).Append(hi).Append(o[at]).ToList(); o.InsertRange(at + 1, way);
            }
            // Cut off one ear after another
            int m = o.Count; var next = new int[m]; var prev = new int[m]; for (int i = 0; i < m; i++) { next[i] = (i + 1) % m; prev[i] = (i + m - 1) % m; } int cur = 0, left = m, idle = 0; var bent = new HashSet<int>(Enumerable.Range(0, m).Where(i => X(o[prev[i]], o[i], o[next[i]]) <= 0)); double got = 0;
            bool last = false; while (left > 2 && (idle <= left || !last))
            {
                // A corner on a straight side waits until the ground beside it is cut off: dropping it would leave a gap in the outline
                if (idle > left) { last = true; idle = 0; } int a = o[prev[cur]], b = o[cur], c = o[next[cur]]; double x = X(a, b, c); bool ear = last ? x >= 0 : x > 0; if (x > 0) foreach (int i in bent) { int q = o[i]; if (q == a || q == b || q == c) continue; Vector2 z = V[q]; if (z == V[a] || z == V[b] || z == V[c]) continue; if (X(a, b, q) >= 0 && X(b, c, q) >= 0 && X(c, a, q) >= 0) { ear = false; break; } }
                if (!ear) { cur = next[cur]; idle++; continue; } if (x > 0) { t.Add(a); t.Add(b); t.Add(c); got += x / 2; } int p = prev[cur], n2 = next[cur]; next[p] = n2; prev[n2] = p; bent.Remove(cur); left--; idle = 0; last = false; foreach (int i in new[] { p, n2 }) if (X(o[prev[i]], o[i], o[next[i]]) <= 0) bent.Add(i); else bent.Remove(i); cur = next[n2];
            }
            if (Math.Abs(got - want) > Math.Max(.05, want * .002)) return false;
            // Split long sides
            for (int round = 0; round < 9; round++)
            {
                var mid = new Dictionary<(int, int), int>(); for (int i = 0; i < t.Count; i += 3) for (int k = 0; k < 3; k++) { var e = E(t[i + k], t[i + (k + 1) % 3]); if (mid.ContainsKey(e) || (v[e.Item1] - v[e.Item2]).sqrMagnitude <= most * most) continue; mid[e] = v.Count; v.Add((v[e.Item1] + v[e.Item2]) / 2); }
                if (mid.Count == 0) break; var u = new List<int>(t.Count * 2); void Tri(int a, int b, int c) { u.Add(a); u.Add(b); u.Add(c); } for (int i = 0; i < t.Count; i += 3)
                {
                    int a = t[i], b = t[i + 1], c = t[i + 2]; int M(int p, int q) => mid.TryGetValue(E(p, q), out int w) ? w : -1; int ab = M(a, b), bc = M(b, c), ca = M(c, a), count = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0); if (count == 0) { Tri(a, b, c); continue; }
                    if (count == 3) { Tri(a, ab, ca); Tri(ab, b, bc); Tri(ca, bc, c); Tri(ab, bc, ca); continue; } while (count == 1 ? ab < 0 : ab < 0 || bc < 0) { (a, b, c) = (b, c, a); (ab, bc, ca) = (bc, ca, ab); } if (count == 1) { Tri(a, ab, c); Tri(ab, b, c); } else { Tri(ab, b, bc); Tri(a, ab, bc); Tri(a, bc, c); }
                } t = u;
            } return true;
        }

        /// <summary>The rim of a mesh seen from above, whatever was done to its inside. A solid block counts with its upper side. Rings are closed.</summary>
        public static List<Vector2[]> Rim(IEnumerable<Glb.Piece> pieces)
        {
            var id = new Dictionary<(long, long, long), int>(); var at = new List<Vector2>(); var tri = new List<(int, int, int, bool)>(); foreach (var p in pieces)
            {
                var to = p.V.Select(q => { var k = ((long)Math.Round(q.x * 2000.0), (long)Math.Round(q.y * 2000.0), (long)Math.Round(q.z * 2000.0)); if (!id.TryGetValue(k, out int i)) { id[k] = i = at.Count; at.Add(new Vector2(q.x, q.z)); } return i; }).ToArray();
                for (int i = 0; i + 2 < p.T.Length; i += 3) { int a = to[p.T[i]], b = to[p.T[i + 1]], c = to[p.T[i + 2]]; if (a != b && b != c && c != a) tri.Add((a, b, c, (at[b].x - at[a].x) * (at[c].y - at[a].y) - (at[b].y - at[a].y) * (at[c].x - at[a].x) < -1e-7f)); }
            }
            Dictionary<int, List<int>> Loose(IEnumerable<(int, int, int, bool)> list) { var one = new HashSet<(int, int)>(); foreach (var (a, b, c, _) in list) foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) }) { var e = p < q ? (p, q) : (q, p); if (!one.Remove(e)) one.Add(e); } var g = new Dictionary<int, List<int>>(); void Add(int p, int q) { if (!g.TryGetValue(p, out var l)) g[p] = l = new List<int>(); l.Add(q); } foreach (var (p, q) in one) { Add(p, q); Add(q, p); } return g; }
            var go = Loose(tri); if (go.Count == 0) go = Loose(tri.Where(x => x.Item4)); var o = new List<Vector2[]>();
            foreach (int s in go.Keys.ToList()) while (go[s].Count > 0) { var ring = new List<Vector2> { at[s] }; int c = s; while (true) { var l = go[c]; if (l.Count == 0) break; int d = l[l.Count - 1]; l.RemoveAt(l.Count - 1); go[d].Remove(c); ring.Add(at[d]); c = d; if (c == s) break; } ring = Straight(ring); if (ring.Count > 3 && ring[0] == ring[ring.Count - 1] && Mathf.Abs(Turn(ring.ToArray())) > .05f) o.Add(ring.ToArray()); }
            return o.OrderByDescending(r => Mathf.Abs(Turn(r))).ToList();
        }

        /// <summary>Takes points off that lie on a straight side.</summary>
        static List<Vector2> Straight(List<Vector2> p) { if (p.Count < 5 || p[0] != p[p.Count - 1]) return p; int n = p.Count - 1; bool Bent(Vector2 a, Vector2 b, Vector2 c) { var u = b - a; var v = c - a; float l = v.magnitude; return l < 1e-4f || Mathf.Abs(u.x * v.y - u.y * v.x) / l > .002f || Vector2.Dot(u, c - b) < 0; } int s = Enumerable.Range(0, n).FirstOrDefault(i => Bent(p[(i + n - 1) % n], p[i], p[(i + 1) % n])); var o = new List<Vector2> { p[s] }; for (int k = 1; k < n; k++) if (Bent(o[o.Count - 1], p[(s + k) % n], p[(s + k + 1) % n])) o.Add(p[(s + k) % n]); o.Add(o[0]); return o.Count < 4 ? p : o; }

        /// <summary>The height of a mesh at each point of an n by n grid over the land, seen from above. NaN where there is none.</summary>
        public static float[] Heights(IEnumerable<(Vector3[] v, int[] t)> mesh, int n, float size)
        {
            var o = new float[n * n]; for (int i = 0; i < o.Length; i++) o[i] = float.NaN; float hc = size / (n - 1), half = size / 2; foreach (var (v, t) in mesh) for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]]; double ax = (a.x + half) / hc, az = (a.z + half) / hc, bx = (b.x + half) / hc, bz = (b.z + half) / hc, cx = (c.x + half) / hc, cz = (c.z + half) / hc, d = (bx - ax) * (cz - az) - (bz - az) * (cx - ax); if (Math.Abs(d) < 1e-9) continue; const double e = 1e-4;
                int x0 = Math.Max(0, (int)Math.Ceiling(Math.Min(ax, Math.Min(bx, cx)) - e)), x1 = Math.Min(n - 1, (int)Math.Floor(Math.Max(ax, Math.Max(bx, cx)) + e)), z0 = Math.Max(0, (int)Math.Ceiling(Math.Min(az, Math.Min(bz, cz)) - e)), z1 = Math.Min(n - 1, (int)Math.Floor(Math.Max(az, Math.Max(bz, cz)) + e));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { double q = ((x - ax) * (cz - az) - (z - az) * (cx - ax)) / d, r = ((bx - ax) * (z - az) - (bz - az) * (x - ax)) / d; if (q < -e || r < -e || q + r > 1 + e) continue; float h = (float)(a.y + q * (b.y - a.y) + r * (c.y - a.y)); int k = z * n + x; if (!(o[k] >= h)) o[k] = h; }
            } return o;
        }
    }
}
