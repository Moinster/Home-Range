using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>What Ultra changes on the course itself: fuller crowns, plants on the floor of the woods, and a map of the shade under trees. None of it changes how the ball plays.</summary>
    public static class Lush
    {
        /// <summary>Crowns with about twice the leaves, swapped into the models while Ultra is on. True when something changed.</summary>
        public static bool Crowns(CourseArt art, bool full)
        {
            bool any = false; if (art.full != null) foreach (var f in art.full) { if (!f.part || !f.dense) continue; var m = f.part.GetComponent<MeshFilter>(); var want = full ? f.dense : f.plain; if (m.sharedMesh != want) { m.sharedMesh = want; any = true; } } return any;
        }

        /// <summary>Ferns, seedlings and low brush between the trees of a wood, never on ground that is mown and never higher than the knee.</summary>
        public static List<(string kind, float x, float z, float size, float turn)> Floor(CourseFile c, CourseBuilder land, Forest forest)
        {
            const int Most = 45000; var o = new List<(string, float, float, float, float)>(); if (forest == null) return o; var rng = new System.Random(12); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            bool shore = c.trees.Count(t => t[0] == 4) > c.trees.Length * .05f; int each = Mathf.Clamp(Most / Mathf.Max(1, c.trees.Length), 1, 9);
            for (int i = 0; i < c.trees.Length; i++)
            {
                var t = c.trees[i]; if (t[0] == 3) continue; for (int k = 0; k < each; k++)
                {
                    float a = R(0, 6.283f), d = R(.7f, 6.5f), x = t[1] + Mathf.Cos(a) * d, z = t[2] + Mathf.Sin(a) * d; if (land.SurfaceAt(x, z) != "woodland") continue; float grove = Mathf.PerlinNoise(x / 14 + 300, z / 14 + 300); if (R(0, 1) > .25f + grove) continue;
                    bool fern = !shore && Mathf.PerlinNoise(x / 9 + 900, z / 9 + 40) > .42f; o.Add((fern ? "fern" : "wildbush", x, z, fern ? R(.6f, 1.05f) : R(.14f, .30f), a * 3.7f));
                }
            }
            return o;
        }

        /// <summary>How much of the sky the trees hide, seen from the ground: 0 in the open, 1 deep in the woods.</summary>
        public static Texture2D Shade(CourseFile c, Forest forest, Plants plants)
        {
            const int N = 1024; var v = new float[N * N]; void Crown(float x, float z, float r)
            {
                r *= 1.25f; float s = N / c.size, px = (x + c.tee[0]) * s, pz = (z + c.tee[1]) * s, pr = Mathf.Max(1.2f, r * s); int x0 = Mathf.Max(0, (int)(px - pr)), x1 = Mathf.Min(N - 1, (int)(px + pr) + 1), z0 = Mathf.Max(0, (int)(pz - pr)), z1 = Mathf.Min(N - 1, (int)(pz + pr) + 1);
                for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++) { float d = Mathf.Sqrt((i + .5f - px) * (i + .5f - px) + (j + .5f - pz) * (j + .5f - pz)) / pr; if (d < 1) v[j * N + i] = 1 - (1 - v[j * N + i]) * (1 - .62f * Mathf.SmoothStep(1, 0, d)); }
            }
            if (forest != null) for (int i = 0; i < forest.Trees.Length; i++) { var t = forest.Trees[i]; if (t.look >= 0 && t.body.trunk > 0) Crown(t.x, t.z, t.body.r * t.size); else if (t.look < 0 && c.trees[i][0] != 3) Crown(c.trees[i][1], c.trees[i][2], 4.5f * t.size); }
            if (plants != null) foreach (var p in plants.Growing()) if (Plants.Bodies.TryGetValue(p.kind, out var b) && b.trunk > 0 && b.r > 1) Crown(p.x, p.z, b.r * p.size);
            var tex = new Texture2D(N, N, TextureFormat.R8, true, true) { name = "Shade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear }; tex.SetPixelData(v.Select(q => (byte)(q * 255 + .5f)).ToArray(), 0); tex.Apply(true, true); return tex;
        }
    }
}
