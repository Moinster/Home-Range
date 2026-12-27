using System.Collections.Generic;
using System.Threading.Tasks;
using HomeRange.Making;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>What the waves need to know about a seashore: how far every spot lies from it, how gentle or rocky the shore is there, and how open the sea. Waves, foam on the beach, wet rock and spray all read the same map, so they agree.</summary>
    public class Coast
    {
        public const float Out = 48; const int N = 1024;
        /// <summary>The level of the sea above the lowest point of the land.</summary>
        public readonly float Level; readonly float[] far, soft, open; readonly float size, step; readonly List<(Vector2 at, Vector2 to, float open)> rocks = new List<(Vector2, Vector2, float)>();
        public Texture2D Map { get; }

        /// <summary>sea, h, top: on the height grid of m points, hc metres apart. fine = metres inside the water, exact near the line.</summary>
        public Coast(bool[] sea, float[] h, float[] top, float[] fine, int m, float hc, float size)
        {
            this.size = size; step = size / N; var levels = new List<float>(); for (int i = 0; i < sea.Length; i += 37) if (sea[i] && !float.IsNaN(top[i])) levels.Add(top[i]); levels.Sort(); Level = levels.Count > 0 ? levels[levels.Count / 2] : 0;
            var land = new bool[m * m]; for (int i = 0; i < land.Length; i++) land[i] = !sea[i]; var toLand = Raster.Distance(land, m, hc); var toSea = Raster.Distance(sea, m, hc);
            int At(int x, int z) => Mathf.Min(m - 1, Mathf.RoundToInt((z + .5f) * step / hc)) * m + Mathf.Min(m - 1, Mathf.RoundToInt((x + .5f) * step / hc));
            far = new float[N * N]; var wide = new float[N * N]; open = new float[N * N]; var line = new float[N * N]; var flat = new float[N * N];
            Parallel.For(0, N, z => { for (int x = 0; x < N; x++) {
                int i = At(x, z), o = z * N + x; float d = sea[i] ? toLand[i] - hc * .5f : hc * .5f - toSea[i]; far[o] = Mathf.Clamp(d, -40, 90); open[o] = sea[i] ? 1 : 0;
                // The land just behind the line tells whether it is a beach or a cliff
                if (sea[i] || toSea[i] > 6 || toSea[i] < 2) continue; line[o] = 1; flat[o] = 1 - Mathf.SmoothStep(0, 1, ((h[i] - Level) / toSea[i] - .22f) / .33f); } });
            wide = Blur(Blur(far, 4), 4); for (int i = 0; i < far.Length; i++) far[i] = Mathf.Lerp(far[i], wide[i], Mathf.SmoothStep(0, 1, (far[i] - 5) / 14));       // farther out the wave fronts straighten
            int near = Mathf.CeilToInt(9 / step), wideR = Mathf.CeilToInt(26 / step); float[] a = Blur(Blur(flat, near), near), b = Blur(Blur(line, near), near), c = Blur(Blur(flat, wideR), wideR), e = Blur(Blur(line, wideR), wideR); soft = new float[N * N]; for (int i = 0; i < soft.Length; i++) soft[i] = (a[i] + c[i] * .05f + .0005f) / (b[i] + e[i] * .05f + .001f);
            int bay = Mathf.CeilToInt(45 / step); open = Blur(open, bay); for (int i = 0; i < open.Length; i++) open[i] = Mathf.SmoothStep(0, 1, (open[i] - .16f) / .34f);
            var px = new ushort[N * N * 4]; Parallel.For(0, N * N, i => { px[i * 4] = Mathf.FloatToHalf(far[i]); px[i * 4 + 1] = Mathf.FloatToHalf(soft[i]); px[i * 4 + 2] = Mathf.FloatToHalf(open[i]); }); Map = new Texture2D(N, N, TextureFormat.RGBAHalf, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Coast" }; Map.SetPixelData(px, 0); Map.Apply(false, true);
            // Where waves run into rock
            var rng = new System.Random(11); float chance = hc / 2.6f; for (int z = 2; z < m - 2; z++) for (int x = 2; x < m - 2; x++) { int i = z * m + x; if (!sea[i] || fine[i] > hc * 1.05f || rng.NextDouble() > chance) continue; var p = new Vector2(x * hc, z * hc); int o = Cell(p); if (soft[o] > .62f || open[o] < .3f) continue; float gx = toLand[i + 2] - toLand[i - 2] - toSea[i + 2] + toSea[i - 2], gz = toLand[i + 2 * m] - toLand[i - 2 * m] - toSea[i + 2 * m] + toSea[i - 2 * m]; var g = new Vector2(gx, gz); if (g.sqrMagnitude < .01f) continue; rocks.Add((p, g.normalized, open[o] * (1 - soft[o]))); }
        }
        int Cell(Vector2 p) => Mathf.Clamp((int)(p.y / step), 0, N - 1) * N + Mathf.Clamp((int)(p.x / step), 0, N - 1);
        /// <summary>Metres from the shore, out to sea above 0. x and z from the south-west corner.</summary>
        public float Far(float x, float z) => far[Cell(new Vector2(x, z))];
        public float Gentle(float x, float z) => soft[Cell(new Vector2(x, z))];
        public float Open(float x, float z) => open[Cell(new Vector2(x, z))];
        public int Rocks => rocks.Count;

        static float[] Blur(float[] v, int r)
        {
            var t = new float[v.Length]; var o = new float[v.Length]; float k = 1f / (2 * r + 1); int C(int i) => i < 0 ? 0 : i >= N ? N - 1 : i;
            Parallel.For(0, N, z => { float s = 0; for (int i = -r; i <= r; i++) s += v[z * N + C(i)]; for (int x = 0; x < N; x++) { t[z * N + x] = s * k; s += v[z * N + C(x + r + 1)] - v[z * N + C(x - r)]; } });
            Parallel.For(0, N, x => { float s = 0; for (int i = -r; i <= r; i++) s += t[C(i) * N + x]; for (int z = 0; z < N; z++) { o[z * N + x] = s * k; s += t[C(z + r + 1) * N + x] - t[C(z - r) * N + x]; } }); return o;
        }

        /// <summary>One mesh with a handful of puffs for each spot where waves hit rock; the shader throws them up when the wave arrives. In pieces, so that only what is in view is drawn.</summary>
        public void Spray(Vector3 corner, Material look, Transform parent)
        {
            const int Puffs = 9; const float Piece = 128; var groups = new Dictionary<(int, int), List<(Vector2 at, Vector2 to, float open)>>(); foreach (var r in rocks) { var k = ((int)(r.at.x / Piece), (int)(r.at.y / Piece)); if (!groups.TryGetValue(k, out var l)) groups[k] = l = new List<(Vector2, Vector2, float)>(); l.Add(r); }
            var rng = new System.Random(5); float R() => (float)rng.NextDouble(); foreach (var g in groups)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector4>(); var se = new List<Vector4>(); var t = new List<int>();
                foreach (var (at, to, op) in g.Value) { var p = corner + new Vector3(at.x, Level, at.y); for (int i = 0; i < Puffs; i++) { var seed = new Vector4(R(), R(), R(), R()); int k = v.Count; for (int q = 0; q < 4; q++) { v.Add(p); n.Add(new Vector3(to.x, op, to.y)); uv.Add(new Vector4(q % 2 * 2 - 1, q / 2 * 2 - 1, i / (float)Puffs, 0)); se.Add(seed); } t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3); } }
                var m = new Mesh { name = "Sea spray", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetUVs(1, se); m.SetTriangles(t, 0); m.RecalculateBounds(); var b = m.bounds; b.Expand(new Vector3(12, 20, 12)); m.bounds = b;
                var o = new GameObject("Sea spray", typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)); o.transform.SetParent(parent); o.GetComponent<MeshFilter>().sharedMesh = m; var r = o.GetComponent<MeshRenderer>(); r.sharedMaterial = look; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }
    }
}
