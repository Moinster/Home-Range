using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>Picture maths on plain arrays, so a course can be made on background threads. Row 0 is the south edge.</summary>
    public static class Raster
    {
        /// <summary>Fills outlines on an n by n picture of a square of land centred on 0,0. Rings inside rings are holes.</summary>
        public static void Fill(bool[] m, int n, float size, IEnumerable<Vector2[]> rings)
        {
            var e = new List<(float x0, float y0, float x1, float y1)>(); float k = n / size, h = size / 2, lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in rings) for (int i = 0, j = r.Length - 1; i < r.Length; j = i++) { float ax = (r[j].x + h) * k, ay = (r[j].y + h) * k, bx = (r[i].x + h) * k, by = (r[i].y + h) * k; if (ay == by) continue; e.Add((ax, ay, bx, by)); lo = Mathf.Min(lo, ay, by); hi = Mathf.Max(hi, ay, by); }
            var xs = new List<float>();
            for (int y = Mathf.Max(0, (int)lo - 1); y <= Mathf.Min(n - 1, (int)hi + 1); y++)
            {
                float c = y + .5f; xs.Clear(); foreach (var q in e) if (q.y0 > c != q.y1 > c) xs.Add(q.x0 + (c - q.y0) / (q.y1 - q.y0) * (q.x1 - q.x0)); xs.Sort();
                for (int i = 0; i + 1 < xs.Count; i += 2) for (int x = Mathf.Max(0, Mathf.CeilToInt(xs[i] - .5f)); x < n && x + .5f < xs[i + 1]; x++) m[y * n + x] = true;
            }
        }
        public static void Stroke(bool[] m, int n, float size, Vector2[] line, float width)
        {
            float k = n / size, h = size / 2, r = width / 2;
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1], d = b - a; float l = Mathf.Max(d.sqrMagnitude, 1e-6f); int X(float v) => Mathf.Clamp((int)((v + h) * k), 0, n - 1);
                for (int y = X(Mathf.Min(a.y, b.y) - r); y <= X(Mathf.Max(a.y, b.y) + r); y++) for (int x = X(Mathf.Min(a.x, b.x) - r); x <= X(Mathf.Max(a.x, b.x) + r); x++) { var p = new Vector2((x + .5f) / k - h, (y + .5f) / k - h); if ((p - a - d * Mathf.Clamp01(Vector2.Dot(p - a, d) / l)).sqrMagnitude <= r * r) m[y * n + x] = true; }
            }
        }
        /// <summary>Metres from every cell to the nearest marked one.</summary>
        public static float[] Distance(bool[] m, int n, float cell)
        {
            var g = new float[n * n]; const float far = 1e9f;
            Parallel.For(0, n, x => { float d = far; for (int y = 0; y < n; y++) { d = m[y * n + x] ? 0 : d + 1; g[y * n + x] = d; } d = far; for (int y = n - 1; y >= 0; y--) { d = m[y * n + x] ? 0 : d + 1; if (d < g[y * n + x]) g[y * n + x] = d; } });
            Parallel.For(0, n, () => (new int[n], new double[n + 1], new double[n]), (y, _, w) =>
            {
                var (v, z, f) = w; int k = -1; for (int x = 0; x < n; x++) { double q = g[y * n + x]; f[x] = q >= far ? -1 : q * q; }
                for (int q = 0; q < n; q++)
                {
                    if (f[q] < 0) continue; double s = double.NegativeInfinity;
                    while (k >= 0) { int p = v[k]; s = (f[q] + (double)q * q - f[p] - (double)p * p) / (2.0 * (q - p)); if (s <= z[k]) k--; else break; }
                    if (k < 0) s = double.NegativeInfinity; v[++k] = q; z[k] = s;
                }
                if (k < 0) { for (int x = 0; x < n; x++) g[y * n + x] = far; return w; }
                int c = 0; for (int x = 0; x < n; x++) { while (c < k && z[c + 1] < x) c++; double dx = x - v[c]; g[y * n + x] = (float)Math.Sqrt(dx * dx + f[v[c]]) * cell; } return w;
            }, _ => { });
            return g;
        }
        public static float[] Blur(float[] a, int w, int h, float sigma)
        {
            int r = Mathf.Max(1, Mathf.CeilToInt(sigma * 3.5f)); var k = new float[r + 1]; float sum = 0; for (int i = 0; i <= r; i++) { k[i] = Mathf.Exp(-i * i / (2 * sigma * sigma)); sum += i == 0 ? k[i] : 2 * k[i]; } for (int i = 0; i <= r; i++) k[i] /= sum;
            var b = new float[a.Length]; var c = new float[a.Length];
            Parallel.For(0, h, y => { int o = y * w; for (int x = 0; x < w; x++) { float s = a[o + x] * k[0]; for (int i = 1; i <= r; i++) s += k[i] * (a[o + Math.Max(0, x - i)] + a[o + Math.Min(w - 1, x + i)]); b[o + x] = s; } });
            Parallel.For(0, h, y => { for (int x = 0; x < w; x++) c[y * w + x] = b[y * w + x] * k[0]; for (int i = 1; i <= r; i++) { int u = Math.Max(0, y - i) * w, d = Math.Min(h - 1, y + i) * w, o = y * w; for (int x = 0; x < w; x++) c[o + x] += k[i] * (b[u + x] + b[d + x]); } });
            return c;
        }
        /// <summary>Smooth reading between cells; u and v count cells from the first cell's middle.</summary>
        public static float At(float[] a, int w, int h, float u, float v)
        {
            u = Mathf.Clamp(u, 0, w - 1.001f); v = Mathf.Clamp(v, 0, h - 1.001f); int x = (int)u, y = (int)v; float fx = u - x, fy = v - y; int i = y * w + x; return (a[i] * (1 - fx) + a[i + 1] * fx) * (1 - fy) + (a[i + w] * (1 - fx) + a[i + w + 1] * fx) * fy;
        }
        /// <summary>Grows (or shrinks) by one cell up, down, left and right, a few times.</summary>
        public static bool[] Grow(bool[] m, int n, int times, bool shrink = false)
        {
            var a = (bool[])m.Clone(); for (int t = 0; t < times; t++) { var b = new bool[a.Length]; var s = a; Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { int i = y * n + x; bool l = x > 0 && s[i - 1], r = x < n - 1 && s[i + 1], d = y > 0 && s[i - n], u = y < n - 1 && s[i + n]; b[i] = shrink ? s[i] && l && r && d && u : s[i] || l || r || d || u; } }); a = b; } return a;
        }
        /// <summary>Removes patches smaller than this many cells.</summary>
        public static void DropSmall(bool[] m, int n, int cells)
        {
            var seen = new bool[m.Length]; var q = new List<int>(); for (int s = 0; s < m.Length; s++) { if (!m[s] || seen[s]) continue; q.Clear(); q.Add(s); seen[s] = true; for (int i = 0; i < q.Count; i++) { int c = q[i], x = c % n; void Go(int d, bool ok) { if (ok && m[d] && !seen[d]) { seen[d] = true; q.Add(d); } } Go(c - 1, x > 0); Go(c + 1, x < n - 1); Go(c - n, c >= n); Go(c + n, c + n < m.Length); } if (q.Count <= cells) foreach (int c in q) m[c] = false; }
        }
        /// <summary>Which side of a line each cell is on: patches between the lines vote with the points known to lie on one side or the other.</summary>
        public static bool[] Sides(bool[] wall, int n, List<int> yes, List<int> no)
        {
            var id = new int[wall.Length]; var vote = new List<int> { 0 }; var q = new int[wall.Length]; for (int s = 0; s < wall.Length; s++) { if (wall[s] || id[s] != 0) continue; int me = vote.Count, a = 0, b = 0; vote.Add(0); q[b++] = s; id[s] = me; while (a < b) { int c = q[a++], x = c % n; void Go(int d, bool ok) { if (ok && !wall[d] && id[d] == 0) { id[d] = me; q[b++] = d; } } Go(c - 1, x > 0); Go(c + 1, x < n - 1); Go(c - n, c >= n); Go(c + n, c + n < wall.Length); } }
            foreach (int c in yes) vote[id[c]]++; foreach (int c in no) vote[id[c]]--; vote[0] = 0; var m = new bool[wall.Length]; for (int i = 0; i < m.Length; i++) m[i] = vote[id[i]] > 0; return m;
        }
        public static float[] Highest(float[] a, int n, int size)
        {
            int r = size / 2; var b = new float[a.Length]; var c = new float[a.Length];
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float m = 0; for (int i = Math.Max(0, x - r); i <= Math.Min(n - 1, x + r); i++) m = Math.Max(m, a[y * n + i]); b[y * n + x] = m; } });
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { float m = 0; for (int i = Math.Max(0, y - r); i <= Math.Min(n - 1, y + r); i++) m = Math.Max(m, b[i * n + x]); c[y * n + x] = m; } }); return c;
        }
    }
}
