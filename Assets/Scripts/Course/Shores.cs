using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using HomeRange.Making;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Water with a surface of its own. In the files of a course, water is only a kind of ground, and beside it the ground climbs in steps of one height point. When a course opens, the bed is dug out under the water,
    /// the banks run down into it, and a flat sheet lies on top. The line where they meet is the smooth outline of the water. The files stay as they are.</summary>
    public class Shores
    {
        const float Deep = .7f, Bed = .55f, Bank = .62f, Rise = .03f; const int Block = 16;
        /// <summary>Two bytes per square of the map: how far inside the water (as in Edges), and what kind: 0 pond or stream, 128 sea, 255 surf.</summary>
        public readonly byte[] Line; readonly int n, hn; readonly float size, hc; readonly float[] top; readonly bool[] near;       // near = this square of the height grid has water in it or beside it
        public static bool Wet(byte k) => k == 12 || k == 15 || k == 16; static readonly bool[] Kinds = Edges.Set(12, 15, 16);
        /// <summary>The seashore, or null when this course lies inland.</summary>
        public Coast Coast { get; }
        public float Inside(float u, float v) => Edges.At(Line, n, 0, u, v, 2) * size / n;

        /// <summary>Null when the course has no water. raw = the 16-bit heights, changed in place; range grows when the bed would lie below the lowest height.</summary>
        public static Shores Dig(byte[] raw, ref float range, byte[] map, int n, CourseFile c) => Array.Exists(map, Wet) ? new Shores(raw, ref range, map, n, c) : null;

        Shores(byte[] raw, ref float range, byte[] map, int n, CourseFile c)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); this.n = n; hn = c.heightResolution; size = c.size; hc = size / (hn - 1); float cell = size / n, up = range / 65535f; int m = hn;
            Line = new byte[n * n * 2]; Edges.Draw(map, n, Kinds, Line, 0, 2); var dry = new bool[256]; for (int i = 0; i < 256; i++) dry[i] = !Kinds[i]; var wide = Edges.Under(map, n, dry, 6); Parallel.For(0, n * n, i => Line[i * 2 + 1] = wide[i] == 16 ? (byte)255 : wide[i] == 15 ? (byte)128 : (byte)0);
            var h = new float[m * m]; for (int i = 0; i < h.Length; i++) h[i] = (raw[i * 2] | raw[i * 2 + 1] << 8) * up;
            // How far every height point lies from the water's edge, inside above 0
            var wet = new bool[m * m]; var fine = new float[m * m]; Parallel.For(0, m, z => { for (int x = 0; x < m; x++) { float d = Inside(x * hc / cell, z * hc / cell); fine[z * m + x] = d; wet[z * m + x] = d > 0; } }); var land = new bool[m * m]; for (int i = 0; i < land.Length; i++) land[i] = !wet[i];
            var toWet = Raster.Distance(wet, m, hc); var toLand = Raster.Distance(land, m, hc); float reach = Edges.Reach * cell * .9f; float Off(int i) => Mathf.Abs(fine[i]) < reach ? fine[i] : wet[i] ? Mathf.Max(reach, toLand[i] - hc * .5f) : -Mathf.Max(reach, toWet[i] - hc * .5f);
            // The water's surface: as high as the ground was there, evened out where it isn't flat, and carried on a little way under the banks
            top = new float[m * m]; Array.Fill(top, float.NaN); for (int i = 0; i < h.Length; i++) if (fine[i] > hc * .8f || fine[i] >= reach) top[i] = h[i];
            for (int pass = 0; pass < 4; pass++) { var was = (float[])top.Clone(); Parallel.For(1, m - 1, z => { for (int x = 1; x < m - 1; x++) { int i = z * m + x; if (!wet[i] || !float.IsNaN(was[i])) continue; float s = 0; int k = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { float v = was[i + b * m + a]; if (!float.IsNaN(v)) { s += v; k++; } } if (k > 0) top[i] = s / k; } }); }      // next to a cliff the ground's own height says nothing about the water
            for (int i = 0; i < h.Length; i++) if (wet[i] && float.IsNaN(top[i])) top[i] = h[i];      // streams narrower than the height grid can tell
            // A stream runs where the ground is lowest, not half way up the bank its line on the map happens to cross
            var creek = new bool[m * m]; var bed = new float[m * m]; Parallel.For(2, m - 2, z => { for (int x = 2; x < m - 2; x++) { int i = z * m + x; if (!wet[i]) continue; float lo = float.MaxValue, a0 = float.MaxValue, a1 = float.MinValue; for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) { int j = i + b * m + a; lo = Mathf.Min(lo, h[j]); if (wet[j]) { a0 = Mathf.Min(a0, h[j]); a1 = Mathf.Max(a1, h[j]); } } creek[i] = a1 - a0 > .02f; bed[i] = lo; } });
            for (int i = 0; i < h.Length; i++) if (creek[i]) top[i] = Mathf.Min(top[i], bed[i]);
            for (int pass = 0; pass < 6; pass++)
            {
                var was = (float[])top.Clone(); bool even = pass < 3; Parallel.For(1, m - 1, z => { for (int x = 1; x < m - 1; x++) { int i = z * m + x; if (even ? !wet[i] : !float.IsNaN(was[i]) || toWet[i] > hc * 3.2f) continue; float s = 0; int k = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { float v = was[i + b * m + a]; if (!float.IsNaN(v)) { s += v; k++; } } if (k > 0) top[i] = s / k; } });
            }
            // Greens, tees, bunkers and hard ground stay as they were built; everything else may slope down to the water
            var fix = new bool[m * m]; Parallel.For(0, m, z => { for (int x = 0; x < m; x++) { byte k = map[Mathf.Min(n - 1, (int)(z * hc / cell)) * n + Mathf.Min(n - 1, (int)(x * hc / cell))]; fix[z * m + x] = k == 2 || k == 3 || k == 5 || k == 8 || k == 9 || k == 13 || k == 18 || k == 19; } }); var toFix = Raster.Distance(fix, m, hc);
            // Banks measure from the water beside them, also where that is too far away to have a surface height of its own
            var level = (float[])top.Clone(); int far = Mathf.CeilToInt(4 / hc); for (int pass = 0; pass < far; pass++) { var was = (float[])level.Clone(); Parallel.For(1, m - 1, z => { for (int x = 1; x < m - 1; x++) { int i = z * m + x; if (!float.IsNaN(was[i]) || toWet[i] > 5) continue; float s = 0; int k = 0; void Add(float v) { if (!float.IsNaN(v)) { s += v; k++; } } Add(was[i - 1]); Add(was[i + 1]); Add(was[i - m]); Add(was[i + m]); if (k > 0) level[i] = s / k; } }); }
            float least = 0; var kindAt = new byte[m * m]; Parallel.For(0, m, z => { for (int x = 0; x < m; x++) kindAt[z * m + x] = map[Mathf.Min(n - 1, (int)(z * hc / cell)) * n + Mathf.Min(n - 1, (int)(x * hc / cell))]; }); for (int i = 0; i < h.Length; i++)
            {
                if (float.IsNaN(level[i])) continue; float d = Off(i); if (d >= 0) h[i] = level[i] - Mathf.Min(Deep, d * Bed); else { float slope = level[i] + Rise - d * Bank, keep = h[i] - toFix[i] * 1.1f; if (!fix[i]) h[i] = Mathf.Lerp(h[i], Mathf.Min(h[i], Mathf.Max(slope, keep)), 1 - Mathf.SmoothStep(0, 1, (-d - 1.2f) / 3.3f)); if (kindAt[i] == 13 || kindAt[i] == 3 || !fix[i]) h[i] = Mathf.Min(h[i], level[i] + Rise - d * 6); if (-d < 1.5f) h[i] = Mathf.Max(h[i], level[i] - d * .12f); } }
            // A wall that stands in the water goes on below it just as steeply, so it meets the surface exactly on the line
            var end = (float[])h.Clone(); Parallel.For(1, m - 1, z => { for (int x = 1; x < m - 1; x++) { int i = z * m + x; float d = fine[i]; if (!wet[i] || d > hc * 1.6f) continue; float most = 0; for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) { int j = i + b * m + a; if (!wet[j] && !float.IsNaN(level[j])) most = Mathf.Max(most, (h[j] - level[i]) / Mathf.Max(-fine[j], hc * .12f)); } end[i] = Mathf.Min(h[i], level[i] - Mathf.Min(9, most * d)); } }); h = end; foreach (float q in h) least = Mathf.Min(least, q);
            if (least < 0) { range -= least; up = range / 65535f; for (int i = 0; i < h.Length; i++) h[i] -= least; for (int i = 0; i < top.Length; i++) top[i] -= least; }
            for (int i = 0; i < h.Length; i++) { int v = Mathf.Clamp(Mathf.RoundToInt(h[i] / up), 0, 65535); raw[i * 2] = (byte)v; raw[i * 2 + 1] = (byte)(v >> 8); }
            near = new bool[m * m]; for (int z = 0; z < m - 1; z++) for (int x = 0; x < m - 1; x++) { int i = z * m + x; near[i] = !float.IsNaN(top[i]) && !float.IsNaN(top[i + 1]) && !float.IsNaN(top[i + m]) && !float.IsNaN(top[i + m + 1]) && Mathf.Max(Mathf.Max(fine[i], fine[i + 1]), Mathf.Max(fine[i + m], fine[i + m + 1])) > -hc; }
            var sea = new bool[m * m]; int salt = 0; for (int i = 0; i < sea.Length; i++) if (wet[i] && (kindAt[i] == 15 || kindAt[i] == 16 || Line[(Mathf.Min(n - 1, (int)(i / m * hc / cell)) * n + Mathf.Min(n - 1, (int)(i % m * hc / cell))) * 2 + 1] > 64)) { sea[i] = true; salt++; }
            if (salt > 2000) Coast = new Coast(sea, h, top, fine, m, hc, size);
            Debug.Log($"[ground] water dug in {w.ElapsedMilliseconds} ms" + (Coast != null ? $", with a seashore and {Coast.Rocks} spots for spray" : ""));
        }

        /// <summary>The height of the water at this spot, above the lowest point of the land; NaN on dry ground. x and z in metres from the south-west corner.</summary>
        public float Top(float x, float z)
        {
            float u = x / hc, v = z / hc; if (u < 0 || v < 0 || u >= hn - 1 || v >= hn - 1) return float.NaN; int i = (int)u, k = (int)v, o = k * hn + i; if (!near[o] || Inside(x * n / size, z * n / size) <= 0) return float.NaN; u -= i; v -= k;
            return Mathf.Lerp(Mathf.Lerp(top[o], top[o + 1], u), Mathf.Lerp(top[o + hn], top[o + hn + 1], u), v);
        }
        /// <summary>The heights of all still water larger than a puddle, above the lowest point of the land. Streams that run downhill are not among them.</summary>
        public List<float> Levels()
        {
            var area = new Dictionary<int, int>(); for (int z = 0; z < hn - 1; z++) for (int x = 0; x < hn - 1; x++) { int i = z * hn + x; if (!near[i] || Mathf.Abs(top[i] - top[i + 1]) > .002f || Mathf.Abs(top[i] - top[i + hn]) > .002f) continue; int k = Mathf.RoundToInt(top[i] * 50); area.TryGetValue(k, out int a); area[k] = a + 1; }
            var o = new List<float>(); foreach (var (k, a) in System.Linq.Enumerable.OrderByDescending(System.Linq.Enumerable.Select(area, p => (p.Key, p.Value)), p => p.Value)) { if (a * hc * hc < 40 || o.Count >= 24) break; float y = k / 50f; if (!o.Exists(q => Mathf.Abs(q - y) < .03f)) o.Add(y); } return o;
        }
        /// <summary>The sheet of water in the world. corner = the south-west corner of the land; the ground's material can't move a mesh by itself.</summary>
        public Mesh Sheet(Vector3 corner)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var at = new Dictionary<int, int>(); int Dot(int x, int z) { int key = z * hn + x; if (!at.TryGetValue(key, out int i)) { at[key] = i = v.Count; v.Add(corner + new Vector3(x * hc, top[key], z * hc)); } return i; }
            void Square(int x, int z, int s) { int a = Dot(x, z), b = Dot(x, z + s), c = Dot(x + s, z + s), d = Dot(x + s, z); t.Add(a); t.Add(b); t.Add(c); t.Add(a); t.Add(c); t.Add(d); }
            bool Calm(int x, int z, int s) { float y = top[z * hn + x]; if (float.IsNaN(y)) return false; for (int b = 0; b < s; b++) for (int a = 0; a < s; a++) if (!near[(z + b) * hn + x + a]) return false; for (int b = 0; b <= s; b++) for (int a = 0; a <= s; a++) if (!(Mathf.Abs(top[(z + b) * hn + x + a] - y) < .002f)) return false; return true; }
            bool Rolls(int x, int z, int s) { if (Coast == null) return false; float d = Coast.Far((x + s * .5f) * hc, (z + s * .5f) * hc), r = s * hc * .75f; return d < Coast.Out + r && d > -3 - r; }      // waves near the shore need a fine mesh
            void Lay(int x, int z, int s) { if (x >= hn - 1 || z >= hn - 1) return; if (s == 1) { if (near[z * hn + x]) Square(x, z, 1); return; } if (x + s < hn && z + s < hn && !Rolls(x, z, s) && Calm(x, z, s)) { Square(x, z, s); return; } int q = s / 2; Lay(x, z, q); Lay(x + q, z, q); Lay(x, z + q, q); Lay(x + q, z + q, q); }
            for (int z = 0; z < hn - 1; z += Block) for (int x = 0; x < hn - 1; x += Block) Lay(x, z, Block); var m = new Mesh { name = "Water", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
        }
    }
}
