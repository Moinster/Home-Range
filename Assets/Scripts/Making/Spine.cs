using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.Making
{
    public partial class CourseMaker
    {
        /// <summary>The lines cart paths run along once a designer's shapes took the place of the map: the map's own lines where a path still lies on them, and for the rest the middle of the drawn paths. Beds and bridges follow these.</summary>
        void Follow()
        {
            if (plan == null) return; var m = Mask("path"); float half = Size / 2, cell = Size / SR; bool On(Vector2 v) { int x = (int)((v.x + half) / cell), z = (int)((v.y + half) / cell); return x >= 0 && z >= 0 && x < SR && z < SR && m[z * SR + x]; }
            carts.RemoveAll(c => { int all = 0, hit = 0; if (c == null) return true; float l = Long(c); for (float t = .5f; t < l; t += 1) { var p = Along(c, t); if (Mathf.Abs(p.x) > half - 1 || Mathf.Abs(p.y) > half - 1) continue; all++; if (On(p)) hit++; } return hit < all * .85f || all == 0; });
            var near = new HashSet<(int, int)>(); (int, int) Box(Vector2 v) => (Mathf.FloorToInt(v.x / 2), Mathf.FloorToInt(v.y / 2)); foreach (var c in carts) { float l = Long(c); for (float t = 0; t <= l; t += 1) near.Add(Box(Along(c, t))); } bool Known(Vector2 v) { var (a, b) = Box(v); for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (near.Contains((a + i, b + j))) return true; return false; }
            foreach (var line in Spine.Lines(m, SR, Size)) { int known = 0, n = 0; for (float t = 0; t <= Long(line); t += 1) { n++; if (Known(Along(line, t))) known++; } if (known < n * .6f) carts.Add(line); }
        }
    }

    /// <summary>The middle lines of long, narrow shapes.</summary>
    public static class Spine
    {
        public static List<Vector2[]> Lines(bool[] mask, int n, float size)
        {
            var o = new List<Vector2[]>(); float cell = size / n, half = size / 2; var m = (bool[])mask.Clone(); for (int i = 0; i < n; i++) m[i] = m[(n - 1) * n + i] = m[i * n] = m[i * n + n - 1] = false; int[] d = { n, n + 1, 1, 1 - n, -n, -n - 1, -1, n - 1 };       // the eight neighbours in a circle
            // Peel the shape from all sides until a line one square wide is left (Zhang and Suen)
            var live = Enumerable.Range(0, m.Length).Where(i => m[i]).ToList(); if (live.Count == 0) return o; var deep = Raster.Distance(m.Select(b => !b).ToArray(), n, cell); var gone = new List<int>();
            for (bool more = true; more;)
            {
                more = false; for (int pass = 0; pass < 2; pass++)
                {
                    gone.Clear(); foreach (int i in live)
                    {
                        int count = 0, turns = 0; for (int k = 0; k < 8; k++) { bool a = m[i + d[k]], b = m[i + d[(k + 1) & 7]]; if (a) count++; if (!a && b) turns++; } if (count < 2 || count > 6 || turns != 1) continue; bool N = m[i + n], E = m[i + 1], S = m[i - n], W = m[i - 1];
                        if (pass == 0 ? N && E && S || E && S && W : N && E && W || N && S && W) continue; gone.Add(i);
                    }
                    foreach (int i in gone) m[i] = false; if (gone.Count > 0) { more = true; live.RemoveAll(i => !m[i]); }
                }
            }
            // Corner squares that are not needed to hold the line together
            foreach (int i in live) { if ((m[i + n] || m[i - n]) && (m[i + 1] || m[i - 1])) { int count = 0; for (int k = 0; k < 8; k++) if (m[i + d[k]]) count++; if (count > 1 && Groups(m, d, i) == 1) m[i] = false; } }
            live.RemoveAll(i => !m[i]); int Ways(int i) { int c = 0; foreach (int k in d) if (m[i + k]) c++; return c; } Vector2 At(int i) => new Vector2((i % n + .5f) * cell - half, (i / n + .5f) * cell - half);
            var ends = new HashSet<int>(live.Where(i => Ways(i) != 2)); var used = new HashSet<(int, int)>(); var runs = new List<List<int>>();
            void Walk(int from, int to) { if (used.Contains((from, to))) return; var r = new List<int> { from, to }; used.Add((from, to)); int was = from, at = to; while (!ends.Contains(at) && at != from) { int next = -1; foreach (int k in d) if (m[at + k] && at + k != was) { next = at + k; break; } if (next < 0) break; was = at; at = next; r.Add(at); } used.Add((r[r.Count - 1], r[r.Count - 2])); runs.Add(r); }
            foreach (int e in ends) foreach (int k in d) if (m[e + k]) Walk(e, e + k); var seen = new HashSet<int>(runs.SelectMany(r => r)); foreach (int i in live) if (!seen.Contains(i)) { foreach (int k in d) if (m[i + k]) { Walk(i, i + k); break; } foreach (int q in runs[runs.Count - 1]) seen.Add(q); }       // closed loops last
            foreach (var r in runs)
            {
                bool loose = Ways(r[0]) == 1 || Ways(r[r.Count - 1]) == 1; float l = 0; for (int i = 1; i < r.Count; i++) l += Vector2.Distance(At(r[i - 1]), At(r[i])); if (l < (loose ? 4 : 1) || r.Average(i => deep[i]) > 3) continue;       // whiskers, and squares that are no path
                var p = r.Select(At).ToArray(); int wide = Mathf.Max(1, Mathf.RoundToInt(1.5f / cell)); var s = p.Select((q, i) => { int w = Mathf.Min(wide, Mathf.Min(i, p.Length - 1 - i)); var sum = Vector2.zero; for (int k = -w; k <= w; k++) sum += p[i + k]; return sum / (2 * w + 1); }).ToArray();
                var line = new List<Vector2> { s[0] }; float run = 0; for (int i = 1; i < s.Length; i++) { run += Vector2.Distance(s[i - 1], s[i]); if (run >= 2 || i == s.Length - 1) { line.Add(s[i]); run = 0; } } if (line.Count > 1) o.Add(line.ToArray());
            }
            // Where lines meet, the two that go straight on are one path, so a bridge can cross the joint
            for (bool more = true; more;)
            {
                more = false; for (int a = 0; a < o.Count && !more; a++) for (int e = 0; e < 2 && !more; e++)
                {
                    var A = e == 0 ? o[a].Reverse().ToArray() : o[a]; var at = A[A.Length - 1]; Vector2 Way(Vector2[] l) => (l[l.Length - 1] - l[Mathf.Max(0, l.Length - 3)]).normalized; int with = -1; bool turned = false; float best = .75f;
                    for (int b = 0; b < o.Count; b++) if (b != a) for (int f = 0; f < 2; f++) { var B = f == 0 ? o[b].Reverse().ToArray() : o[b]; if ((B[B.Length - 1] - at).sqrMagnitude > cell * cell * .1f) continue; float straight = -Vector2.Dot(Way(A), Way(B)); if (straight > best) { best = straight; with = b; turned = f == 1; } }
                    if (with < 0) continue; var C = turned ? o[with].Reverse().ToArray() : o[with]; o[a] = A.Concat(C.Skip(1)).ToArray(); o.RemoveAt(with); more = true;
                }
            }
            return o;
        }
        /// <summary>How many separate pieces the neighbours of a square would fall into without it.</summary>
        static int Groups(bool[] m, int[] d, int i)
        {
            var g = new int[8]; for (int k = 0; k < 8; k++) g[k] = m[i + d[k]] ? k + 1 : 0; for (int r = 0; r < 8; r++) for (int a = 0; a < 8; a++) for (int s = 1; s <= 2; s++) { if (s == 2 && (a & 1) == 1) continue; int b = (a + s) & 7; if (g[a] > 0 && g[b] > 0) g[a] = g[b] = Mathf.Min(g[a], g[b]); }       // two sides of a square touch at its corner
            return g.Where(x => x > 0).Distinct().Count();
        }
    }
}
