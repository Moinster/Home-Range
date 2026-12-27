using System;
using System.Threading.Tasks;
using HomeRange.Making;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Cliffs and rock. In a course's files a cliff is a smooth ramp, and where it runs across the height grid its lip looks like a saw. When a course opens, the lip is evened out along the cliff, ribs and gullies are cut into the face,
    /// and a map tells the shaders where rock shows, and how far it is up to the lip and down to the foot. The files stay as they are.</summary>
    public class Cliffs
    {
        const float Around = 10, Tall = 24, Least = 3.5f;       // metres: how far to look for the lip and the foot, the most the map can tell, and the lowest step that counts as a cliff
        public readonly Texture2D Map; readonly byte[] px; readonly int m; readonly float hc;
        static float S(float a, float b, float v) { v = Mathf.Clamp01((v - a) / (b - a)); return v * v * (3 - 2 * v); }
        static float At(float[] h, int m, float x, float z) { x = Mathf.Clamp(x, 0, m - 1.001f); z = Mathf.Clamp(z, 0, m - 1.001f); int a = (int)x, b = (int)z; float u = x - a, v = z - b; int i = b * m + a; return Mathf.Lerp(Mathf.Lerp(h[i], h[i + 1], u), Mathf.Lerp(h[i + m], h[i + m + 1], u), v); }
        static float[] Read(byte[] raw, float range, int m) { var h = new float[m * m]; float up = range / 65535f; Parallel.For(0, h.Length, i => h[i] = (raw[i * 2] | raw[i * 2 + 1] << 8) * up); return h; }
        static byte[] Kinds(byte[] map, int n, int m) { var k = new byte[m * m]; Parallel.For(0, m, z => { for (int x = 0; x < m; x++) k[z * m + x] = map[Mathf.Min(n - 1, (int)((long)z * n / (m - 1))) * n + Mathf.Min(n - 1, (int)((long)x * n / (m - 1)))]; }); return k; }
        /// <summary>The mean over a square, r points to every side.</summary>
        static float[] Blur(float[] a, int m, int r)
        {
            var t = new float[a.Length]; var o = new float[a.Length]; float w = 1f / (2 * r + 1);
            Parallel.For(0, m, z => { int q = z * m; float s = 0; for (int x = -r; x <= r; x++) s += a[q + Mathf.Clamp(x, 0, m - 1)]; for (int x = 0; x < m; x++) { t[q + x] = s * w; s += a[q + Mathf.Min(m - 1, x + r + 1)] - a[q + Mathf.Max(0, x - r)]; } });
            Parallel.For(0, m, x => { float s = 0; for (int z = -r; z <= r; z++) s += t[Mathf.Clamp(z, 0, m - 1) * m + x]; for (int z = 0; z < m; z++) { o[z * m + x] = s * w; s += t[Mathf.Min(m - 1, z + r + 1) * m + x] - t[Mathf.Max(0, z - r) * m + x]; } }); return o;
        }
        /// <summary>The highest and lowest ground around every second point.</summary>
        static void Reach(float[] h, int m, float hc, out float[] hi, out float[] lo, out int k)
        {
            int s = k = (m + 1) / 2, r = Mathf.CeilToInt(Around / hc / 2); var a = new float[s * s]; var b = new float[s * s]; var c = new float[s * s]; var d = new float[s * s];
            Parallel.For(0, s, z => { for (int x = 0; x < s; x++) { float u = float.MinValue, v = float.MaxValue; for (int q = Mathf.Max(0, x - r); q <= Mathf.Min(s - 1, x + r); q++) { float f = h[z * 2 * m + q * 2]; u = Mathf.Max(u, f); v = Mathf.Min(v, f); } a[z * s + x] = u; b[z * s + x] = v; } });
            Parallel.For(0, s, z => { for (int x = 0; x < s; x++) { float u = float.MinValue, v = float.MaxValue; for (int q = Mathf.Max(0, z - r); q <= Mathf.Min(s - 1, z + r); q++) { u = Mathf.Max(u, a[q * s + x]); v = Mathf.Min(v, b[q * s + x]); } c[z * s + x] = u; d[z * s + x] = v; } }); hi = Blur(c, s, 2); lo = Blur(d, s, 2);
        }

        /// <summary>Where a designer's models touch the ground, on the height grid. Gullies stay away from there, so that nothing is left hanging in the air.</summary>
        public static bool[] Stands(Glb.Scene s, byte[] raw, CourseFile c, float shift)
        {
            int m = c.heightResolution; float hc = c.size / (m - 1), zero = Middle(raw, c); var h = Read(raw, c.heightRange, m); var o = new bool[m * m];
            void Put(Vector3 p) { float x = (p.x + c.tee[0]) / hc, z = (p.z + c.tee[1]) / hc; if (x < 0 || z < 0 || x > m - 1 || z > m - 1) return; if (p.y + shift + zero < At(h, m, x, z) + 1) o[Mathf.RoundToInt(z) * m + Mathf.RoundToInt(x)] = true; }
            foreach (var p in s.Pieces) for (int t = 0; t + 2 < p.T.Length; t += 3) for (int e = 0; e < 3; e++) { Vector3 a = p.V[p.T[t + e]], b = p.V[p.T[t + (e + 1) % 3]]; int k = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(a, b) / hc), 1, 400); for (int i = 0; i < k; i++) Put(Vector3.Lerp(a, b, i / (float)k)); } return o;
        }
        /// <summary>The height in the middle of the course as the file has it: models hang from there.</summary>
        public static float Middle(byte[] raw, CourseFile c) { int m = c.heightResolution; float hc = c.size / (m - 1), up = c.heightRange / 65535f; float x = Mathf.Clamp(c.tee[0] / hc, 0, m - 1.001f), z = Mathf.Clamp(c.tee[1] / hc, 0, m - 1.001f); int a = (int)x, b = (int)z, i = b * m + a; float V(int q) => (raw[q * 2] | raw[q * 2 + 1] << 8) * up; return Mathf.Lerp(Mathf.Lerp(V(i), V(i + 1), x - a), Mathf.Lerp(V(i + m), V(i + m + 1), x - a), z - b); }

        /// <summary>Evens out the lip and cuts ribs into the face. Never near greens, tees, bunkers, paths and other things that are built.</summary>
        public static void Carve(byte[] raw, float range, byte[] map, int n, CourseFile c, bool[] stands = null, bool loose = false)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); int m = c.heightResolution; float hc = c.size / (m - 1); var h = Read(raw, range, m); var kind = Kinds(map, n, m); var soft = Blur(h, m, Mathf.Max(1, Mathf.RoundToInt(1.1f / hc)));
            float Slope(int i, out float gx, out float gz) { gx = (soft[i + 1] - soft[i - 1]) / (2 * hc); gz = (soft[i + m] - soft[i - m]) / (2 * hc); return Mathf.Sqrt(gx * gx + gz * gz); }
            int steep = 0; Parallel.For(2, m - 2, () => 0, (z, state, t) => { for (int x = 2; x < m - 2; x++) if (Slope(z * m + x, out float g0, out float g1) > 1) t++; return t; }, t => System.Threading.Interlocked.Add(ref steep, t)); if (steep < 60) return;
            Reach(h, m, hc, out var hi, out var lo, out int s); var built = new bool[m * m]; for (int i = 0; i < built.Length; i++) { byte k = kind[i]; built[i] = k != 0 && k != 4 && k != 11 && k != 13 && k != 14 && k != 15 && k != 16; } var free = Raster.Distance(built, m, hc); var apart = stands == null || loose ? free : Raster.Distance(stands, m, hc);
            // Along the cliff, not across it: the lip loses its teeth and stays sharp
            for (int pass = 0; pass < 2; pass++)
            {
                var was = h; var o = (float[])h.Clone(); Parallel.For(3, m - 3, z => { for (int x = 3; x < m - 3; x++) { int i = z * m + x; float g = Slope(i, out float gx, out float gz); if (g < .7f || free[i] < 1) continue; int j = z / 2 * s + x / 2; float k = S(.7f, 1.1f, g) * S(1, 2.5f, free[i]) * S(Least * .6f, Least, hi[j] - lo[j]); if (k <= 0) continue; float tx = -gz / g, tz = gx / g, sum = was[i] * 2, all = 2; for (int q = 1; q <= 3; q++) { float f = 1.6f - q * .4f; sum += f * (At(was, m, x + tx * q, z + tz * q) + At(was, m, x - tx * q, z - tz * q)); all += 2 * f; } o[i] = Mathf.Lerp(was[i], sum / all, k); } }); h = o;
            }
            var first = Read(raw, range, m); void Tell(string what, float[] now) { if (stands == null) return; int all = 0, bad = 0, up = 0; float most = 0, high = 0; for (int i = 0; i < stands.Length; i++) { if (!stands[i]) continue; all++; float d = first[i] - now[i]; if (d > .3f) bad++; if (d < -.3f) up++; most = Mathf.Max(most, d); high = Mathf.Max(high, -d); } Debug.Log($"[ground] {what}: {all} spots under models, {bad} sank more than 30 cm ({most:0.00} m at most), {up} rose ({high:0.00})"); }
            Tell("lip evened out", h);
            // Gullies: the face steps back, more at the top than at the foot, so the lip runs in and out as well
            var from = h; var cut = (float[])h.Clone(); Parallel.For(3, m - 3, z =>
            {
                for (int x = 3; x < m - 3; x++)
                {
                    int i = z * m + x, j = z / 2 * s + x / 2; float tall = hi[j] - lo[j]; if (tall < Least || free[i] < 2 || apart[i] < 1) continue; float g = Slope(i, out float gx, out float gz); if (g < .45f) continue; byte kd = kind[i]; if (kd == 14 || kd == 15 || kd == 16) continue;
                    float u = x * hc, v = z * hc, a = Mathf.PerlinNoise(u * .13f + 7, v * .13f + 3), b = Mathf.PerlinNoise(u * .37f + 31, v * .37f + 11), rib = Mathf.Clamp01(1.25f - Mathf.Abs(a * 2 - 1) * 3.2f) * .7f + Mathf.Clamp01(1.1f - Mathf.Abs(b * 2 - 1) * 2.6f) * .3f;
                    float d = rib * Mathf.Min(2.4f, tall * .16f) * S(.45f, 1, g) * S(2, 5, free[i]) * (stands == null || loose ? 1 : S(1, 4, apart[i])) / hc, low = lo[j] + tall * .3f; float to = At(from, m, x - gx / g * d, z - gz / g * d); if (h[i] > low) cut[i] = Mathf.Min(h[i], Mathf.Max(to, low));
                }
            });
            Tell("gullies cut", cut); float down = 65535f / range; Parallel.For(0, cut.Length, i => { int v = Mathf.Clamp(Mathf.RoundToInt(cut[i] * down), 0, 65535); raw[i * 2] = (byte)v; raw[i * 2 + 1] = (byte)(v >> 8); }); Debug.Log($"[ground] cliffs carved in {w.ElapsedMilliseconds} ms, {steep * hc * hc:0} m2 of steep ground");
        }

        /// <summary>The map for the shaders, from the finished heights: r = how much this is rock (it shows above one half), g = metres up to the lip, b = metres down to the foot, a = how close the sea is.</summary>
        public Cliffs(byte[] raw, float range, byte[] map, int n, CourseFile c, Coast sea)
        {
            var w = System.Diagnostics.Stopwatch.StartNew(); m = c.heightResolution; hc = c.size / (m - 1); var h = Read(raw, range, m); var kind = Kinds(map, n, m); var stone = new float[m * m]; for (int i = 0; i < stone.Length; i++) stone[i] = kind[i] == 13 ? 1 : 0; int r = Mathf.Max(1, Mathf.RoundToInt(.8f / hc)); stone = Blur(Blur(stone, m, r), m, r);
            Reach(h, m, hc, out var hi, out var lo, out int s); var lean = new float[m * m]; Parallel.For(1, m - 1, z => { for (int x = 1; x < m - 1; x++) { int i = z * m + x; float gx = (h[i + 1] - h[i - 1]) / (2 * hc), gz = (h[i + m] - h[i - m]) / (2 * hc); lean[i] = Mathf.Min(4, Mathf.Sqrt(gx * gx + gz * gz)); } }); lean = Blur(lean, m, 1);
            px = new byte[m * m * 4]; Parallel.For(0, m, z =>
            {
                for (int x = 0; x < m; x++)
                {
                    int i = z * m + x; float top = At(hi, s, x * .5f, z * .5f), foot = At(lo, s, x * .5f, z * .5f), tall = top - foot, cliff = S(Least * .7f, Least * 1.4f, tall), half = Mathf.Lerp(1.5f, 1.05f, cliff), rock = Mathf.Clamp01(.5f + (lean[i] - half) * .75f); float near = sea == null ? 0 : S(-45, -12, sea.Far(x * hc, z * hc));
                    px[i * 4] = (byte)(255 * Mathf.Max(rock, stone[i])); px[i * 4 + 1] = (byte)(255 * Mathf.Clamp01((top - h[i]) / Tall)); px[i * 4 + 2] = (byte)(255 * Mathf.Clamp01((h[i] - foot) / Tall)); px[i * 4 + 3] = (byte)(255 * near);
                }
            });
            Map = new Texture2D(m, m, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; Map.LoadRawTextureData(px); Map.Apply(false, true); Debug.Log($"[ground] map of the rock in {w.ElapsedMilliseconds} ms");
        }
        /// <summary>Mowers stay away from the edge: along the lip, and where grass still holds on the face, it grows long and dry.</summary>
        public void Wild(byte[] under, byte[] map, int n)
        {
            var wall = new bool[m * m]; Parallel.For(0, wall.Length, i => wall[i] = px[i * 4] > 128 && (px[i * 4 + 1] + px[i * 4 + 2]) / 255f * Tall > Least); if (!Array.Exists(wall, x => x)) return; var to = Raster.Distance(wall, m, hc); float cell = hc * (m - 1) / n;
            Parallel.For(0, n, z => { for (int x = 0; x < n; x++) { int i = z * n + x; byte k = under[i]; if (k != 0 && k != 4 && k != 17 || map[i] == 13) continue; float u = x * cell, v = z * cell; int j = Mathf.Min(m - 1, Mathf.RoundToInt(v / hc)) * m + Mathf.Min(m - 1, Mathf.RoundToInt(u / hc)); if (to[j] > 5) continue; if (to[j] < .7f + 2.3f * Mathf.PerlinNoise(u * .19f + 5, v * .19f + 9) + .8f * Mathf.PerlinNoise(u * .9f, v * .9f)) under[i] = 11; } });
        }

        static Texture3D grain;
        /// <summary>Noise in a cube that repeats without a seam: rgb = which way it rises, a = the noise. Rock drawn from it looks the same on every face, without streaks.</summary>
        public static Texture3D Grain()
        {
            if (grain) return grain; const int N = 64; var rng = new System.Random(5); var v = new float[N * N * N]; foreach (var (cells, much) in new[] { (8, .62f), (16, .26f), (32, .12f) })
            {
                var d = new float[cells * cells * cells]; for (int i = 0; i < d.Length; i++) d[i] = (float)rng.NextDouble(); float step = (float)cells / N; float D(int x, int y, int z) => d[(z % cells * cells + y % cells) * cells + x % cells];
                Parallel.For(0, N, z => { for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) { float a = x * step, b = y * step, c = z * step; int i = (int)a, j = (int)b, k = (int)c; a = S(0, 1, a - i); b = S(0, 1, b - j); c = S(0, 1, c - k); v[(z * N + y) * N + x] += much * Mathf.Lerp(Mathf.Lerp(Mathf.Lerp(D(i, j, k), D(i + 1, j, k), a), Mathf.Lerp(D(i, j + 1, k), D(i + 1, j + 1, k), a), b), Mathf.Lerp(Mathf.Lerp(D(i, j, k + 1), D(i + 1, j, k + 1), a), Mathf.Lerp(D(i, j + 1, k + 1), D(i + 1, j + 1, k + 1), a), b), c); } });
            }
            float V(int x, int y, int z) => v[((z & 63) * N + (y & 63)) * N + (x & 63)]; byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255), 0, 255); var o = new Color32[v.Length];
            for (int z = 0; z < N; z++) for (int y = 0; y < N; y++) for (int x = 0; x < N; x++) o[(z * N + y) * N + x] = new Color32(B(.5f + (V(x + 1, y, z) - V(x - 1, y, z)) * 2), B(.5f + (V(x, y + 1, z) - V(x, y - 1, z)) * 2), B(.5f + (V(x, y, z + 1) - V(x, y, z - 1)) * 2), B(.5f + (V(x, y, z) - .5f) * 1.5f));
            grain = new Texture3D(N, N, N, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Repeat, name = "Rock grain" }; grain.SetPixels32(o); grain.Apply(true, true); return grain;
        }
    }
}
