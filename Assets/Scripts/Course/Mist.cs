using System;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Where mist gathers on a course: over ponds, creeks and the sea, along their banks, and in the hollows of the land. One small map, made when a course opens.</summary>
    public static class Mist
    {
        /// <summary>r = the height the mist lies on (metres in the world), g = how much there is, 0-1.</summary>
        public static Texture2D Make(CourseBuilder land)
        {
            const int N = 256; var c = land.Info; float cell = c.size / N; var ground = new float[N * N]; var level = new float[N * N]; var far = new float[N * N]; var water = land.Map.Water; float floor = land.Terrain.transform.position.y;
            for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
            {
                int i = z * N + x; float a = (x + .5f) * cell, b = (z + .5f) * cell; ground[i] = land.HeightAt(a - c.tee[0], b - c.tee[1]); far[i] = 1e6f;
                if (water != null) for (int k = 0; k < 4 && far[i] > 0; k++) { float w = water.Top(a + (k % 2 - .5f) * cell * .5f, b + (k / 2 - .5f) * cell * .5f); if (!float.IsNaN(w)) { far[i] = 0; level[i] = w + floor; } }       // four looks, so that a narrow creek isn't missed
            }
            // The nearest water of every spot, there and back over the map
            void Try(int i, int x, int z, float d) { if (x < 0 || z < 0 || x >= N || z >= N) return; int j = z * N + x; if (far[j] + d < far[i]) { far[i] = far[j] + d; level[i] = level[j]; } } float s = cell * 1.4142f;
            for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { int i = z * N + x; Try(i, x - 1, z, cell); Try(i, x, z - 1, cell); Try(i, x - 1, z - 1, s); Try(i, x + 1, z - 1, s); }
            for (int z = N - 1; z >= 0; z--) for (int x = N - 1; x >= 0; x--) { int i = z * N + x; Try(i, x + 1, z, cell); Try(i, x, z + 1, cell); Try(i, x + 1, z + 1, s); Try(i, x - 1, z + 1, s); }
            var wide = Blur(Blur(ground, N, Mathf.Max(1, Mathf.RoundToInt(45 / cell))), N, Mathf.Max(1, Mathf.RoundToInt(45 / cell))); var near = Blur(ground, N, 1); var top = new float[N * N]; var much = new float[N * N];
            for (int i = 0; i < top.Length; i++) { float wet = Mathf.SmoothStep(1, 0, far[i] / 75), dip = Mathf.SmoothStep(0, 1, (wide[i] - ground[i] - .4f) / 2.6f) * .55f, all = .07f, sum = wet + dip + all; top[i] = (level[i] * wet + near[i] * (dip + all)) / sum; much[i] = Mathf.Min(1, Mathf.Max(wet, dip) + all); }
            top = Blur(top, N, 1); much = Blur(much, N, 1); var px = new Vector2[N * N]; var t = new Texture2D(N, N, TextureFormat.RGFloat, false, true) { name = "Where mist gathers", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; for (int i = 0; i < px.Length; i++) px[i] = new Vector2(top[i], much[i]); t.SetPixelData(px, 0); t.Apply(false, true); return t;
        }
        static float[] Blur(float[] a, int n, int r)
        {
            var b = new float[a.Length]; var o = new float[a.Length]; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { float s = 0; for (int k = -r; k <= r; k++) s += a[z * n + Mathf.Clamp(x + k, 0, n - 1)]; b[z * n + x] = s / (2 * r + 1); }
            for (int x = 0; x < n; x++) for (int z = 0; z < n; z++) { float s = 0; for (int k = -r; k <= r; k++) s += b[Mathf.Clamp(z + k, 0, n - 1) * n + x]; o[z * n + x] = s / (2 * r + 1); } return o;
        }
    }
}
