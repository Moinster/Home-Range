using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Which model each tree of a course gets. A course only says "broadleaf", "conifer", "shrub" or "cypress" and where it stands; here that becomes a maple, an oak or a birch,
    /// each in several shapes, by what grows around it, and never the shape its neighbor has. The same course always gets the same trees. No model is taller or wider than the tree it stands for,
    /// so what was cleared for the tee shots stays clear.</summary>
    public class Forest
    {
        enum Setting { North, Mountain, South, Coast }
        static readonly Dictionary<(int kind, Setting at), (string kind, float share)[]> Mix = new Dictionary<(int, Setting), (string, float)[]>
        {
            [(0, Setting.North)] = new[] { ("maple", .45f), ("oak", .38f), ("birch", .17f) }, [(1, Setting.North)] = new[] { ("maple", .32f), ("oak", .38f), ("birch", .30f) }, [(2, Setting.North)] = new[] { ("spruce", .36f), ("conifer", .24f), ("pine", .40f) },
            [(0, Setting.Mountain)] = new[] { ("birch", .85f), ("maple", .15f) }, [(1, Setting.Mountain)] = new[] { ("birch", 1f) }, [(2, Setting.Mountain)] = new[] { ("spruce", .52f), ("conifer", .36f), ("pine", .12f) },
            [(0, Setting.South)] = new[] { ("oak", .62f), ("maple", .38f) }, [(1, Setting.South)] = new[] { ("oak", .5f), ("maple", .5f) }, [(2, Setting.South)] = new[] { ("pine", 1f) },
            [(0, Setting.Coast)] = new[] { ("oak", 1f) }, [(1, Setting.Coast)] = new[] { ("oak", 1f) }, [(2, Setting.Coast)] = new[] { ("pine", 1f) },
        };
        /// <summary>For the ball: middle of the crown, and its body as it stands.</summary>
        public struct Stand { public int look; public float size, x, z, footX, footZ; public Plants.Body body; }
        public readonly Stand[] Trees;

        public static string Family(string name) => name.Length > 2 && name[name.Length - 2] == '_' && char.IsDigit(name[name.Length - 1]) ? name.Substring(0, name.Length - 2) : name;
        static float Dice(float x, float z, int n) { unchecked { uint h = (uint)Mathf.RoundToInt(x * 100) * 73856093u ^ (uint)Mathf.RoundToInt(z * 100) * 19349663u ^ (uint)n * 83492791u; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return (h & 0xffffff) / 16777216f; } }

        /// <summary>Hands out the shapes of one kind so that plants standing together differ.</summary>
        class Dealer
        {
            const float Near = 16; readonly Dictionary<(int, int), List<(float x, float z, int look)>> grid = new Dictionary<(int, int), List<(float, float, int)>>();
            public int Deal(float x, float z, int[] of)
            {
                int cx = Mathf.FloorToInt(x / Near), cz = Mathf.FloorToInt(z / Near); int best = of[0]; float least = float.MaxValue; for (int k = 0; k < of.Length; k++)
                {
                    float cost = Dice(x, z, 7 + k) * .02f; for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) if (grid.TryGetValue((cx + i, cz + j), out var l)) foreach (var t in l) if (t.look == of[k]) { float q = (t.x - x) * (t.x - x) + (t.z - z) * (t.z - z); cost += 100 / (1 + q * q); }        // the nearest counts by far the most
                    if (cost < least) { least = cost; best = of[k]; }
                }
                if (!grid.TryGetValue((cx, cz), out var c)) grid[(cx, cz)] = c = new List<(float, float, int)>(); c.Add((x, z, best)); return best;
            }
        }
        static Dictionary<string, int[]> Families(CourseArt art) => art.looks.Select((l, i) => (f: Family(l.name), i)).GroupBy(p => p.f).ToDictionary(g => g.Key, g => g.Select(p => p.i).ToArray());

        public Forest(CourseFile c, CourseArt art, Plants plants)
        {
            var kinds = Families(art); var deal = new Dictionary<string, Dealer>(); const float Cell = 60; var seen = new Dictionary<(int, int), float[]>(); float[] At(float x, float z) { var k = (Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)); if (!seen.TryGetValue(k, out var v)) seen[k] = v = new float[4]; return v; }
            foreach (var t in c.trees) { int k = (int)t[0]; if (k != 3) At(t[1], t[2])[k == 4 ? 2 : k == 2 ? 1 : 0]++; }          // broadleaves, conifers, cypresses, plants of the south
            if (plants != null) foreach (var p in plants.Growing()) if (p.kind.StartsWith("azalea") || p.kind.StartsWith("dogwood") || p.kind.StartsWith("palm") || p.kind.StartsWith("fanpalm") || p.kind == "hibiscus" || p.kind.StartsWith("liveoak")) At(p.x, p.z)[3]++;
            bool shore = (plants == null || plants.Groups.All(g => Family(g.kind) == "eighteen")) && c.trees.Count(t => t[0] == 4) > c.trees.Length * .05f; var around = new Dictionary<(int, int), Setting>();
            Setting Where(float x, float z)
            {
                var k = (Mathf.FloorToInt(x / Cell), Mathf.FloorToInt(z / Cell)); if (around.TryGetValue(k, out var s)) return s; var n = new float[4]; for (int i = -2; i < 3; i++) for (int j = -2; j < 3; j++) if (seen.TryGetValue((k.Item1 + i, k.Item2 + j), out var v)) for (int q = 0; q < 4; q++) if (q < 2 || Mathf.Abs(i) < 2 && Mathf.Abs(j) < 2) n[q] += v[q];
                return around[k] = shore || n[2] > 1 ? Setting.Coast : n[3] > 2 ? Setting.South : n[1] > 6 && n[1] > .72f * (n[0] + n[1]) ? Setting.Mountain : Setting.North;
            }
            Trees = new Stand[c.trees.Length]; for (int i = 0; i < Trees.Length; i++)
            {
                var t = c.trees[i]; int k = (int)t[0]; float x = t[1], z = t[2]; string kind = k == 3 ? "wildbush" : k == 4 ? "cypress" : null; if (kind == null)
                {
                    // Kinds stand in loose groups, as they seed themselves
                    float most = float.MinValue; int n = 0; foreach (var (name, share) in Mix[(k, Where(x, z))]) { n++; float v = Mathf.Log(share) + 5 * (Mathf.PerlinNoise(x / 55 + n * 37.1f + 500, z / 55 + n * 71.7f + 500) - .5f) - Mathf.Log(-Mathf.Log(Mathf.Clamp(Dice(x, z, n), 1e-5f, .99999f))) * .8f; if (v > most && kinds.ContainsKey(name)) { most = v; kind = name; } }
                }
                if (kind == null || !kinds.TryGetValue(kind, out var of)) { Trees[i] = new Stand { look = -1, size = t[3] }; continue; }
                if (!deal.TryGetValue(kind, out var d)) deal[kind] = d = new Dealer(); bool tight = Beside(c, x, z); if (tight && k == 4) of = of.Where(i => art.looks[i].name == "cypress").ToArray(); int look = d.Deal(x, z, of); var l = art.looks[look]; float size = t[3] * Fit(l, k, c, tight), a = t[4] * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
                Trees[i] = new Stand { look = look, size = size, footX = x, footZ = z, x = x + (l.x * cos + l.z * sin) * size, z = z + (l.z * cos - l.x * sin) * size, body = new Plants.Body(l.r, l.top, l.low, k == 3 ? 0 : Trunk, k == 3 ? 4 : 1) };
            }
        }
        public const float Trunk = .28f;
        /// <summary>The same spot, or the nearest one beside the trunk when it is inside one.</summary>
        public Vector3 Beside(Vector3 p)
        {
            foreach (var t in Trees) if (t.look >= 0 && t.body.trunk > 0) { float dx = p.x - t.footX, dz = p.z - t.footZ, r = t.body.trunk * t.size + .04f; if (dx > r || dx < -r || dz > r || dz < -r) continue; float d = Mathf.Sqrt(dx * dx + dz * dz); if (d >= r) continue; if (d < .001f) { dx = 1; dz = 0; d = 1; } return new Vector3(t.footX + dx / d * r, p.y, t.footZ + dz / d * r); }
            return p;
        }
        /// <summary>Whether a tree stands by the line of a tee shot, where the leaves may not reach farther than those the tee was cleared for.</summary>
        public static bool Beside(CourseFile c, float x, float z)
        {
            if (c.holes == null) return false; foreach (var h in c.holes) { var to = h.way != null && h.way.Length > 0 ? h.way[0] : h.pin; foreach (var t in h.tees.Values) { float dx = to[0] - t[0], dz = to[1] - t[1], d = Mathf.Max(1, Mathf.Sqrt(dx * dx + dz * dz)); dx /= d; dz /= d; float along = (x - t[0]) * dx + (z - t[1]) * dz, off = Mathf.Abs((x - t[0]) * dz - (z - t[1]) * dx); if (along > -5 && along < 110 && off < 14 + along * .07f) return true; } }
            return false;
        }
        static readonly float[] Crowns = { 5.4f, 5.2f, 3.2f, 2.1f, 6.2f };
        /// <summary>How large a model may be drawn where a tree of this kind belongs.</summary>
        public static float Fit(CourseArt.Look l, int kind, CourseFile c, bool tight = false) => Mathf.Min(TreeMap.Height[kind] / l.top, (c.crown != null && c.crown.Length > kind ? c.crown[kind] : Crowns[kind]) * (tight ? 1 : kind == 2 ? 1.25f : 1.05f) / l.r);

        static readonly Dictionary<string, string[]> Beds = new Dictionary<string, string[]> { ["palm"] = new[] { "palm", "palm", "fanpalm" } };
        /// <summary>The shapes that plants of a course get, in their order: a palm becomes one of several.</summary>
        public static string[][] Vary(Plants.Group[] groups, CourseArt art)
        {
            var kinds = Families(art); var deal = new Dictionary<string, Dealer>(); return groups.Select(g => g.at.Select(a =>
            {
                string kind = g.kind; if (a.Length >= 6) return kind; if (Beds.TryGetValue(kind, out var of)) kind = of[Mathf.Min(of.Length - 1, (int)(Dice(a[0], a[1], 3) * of.Length))]; if (!kinds.TryGetValue(kind, out var looks)) return g.kind; if (!deal.TryGetValue(kind, out var d)) deal[kind] = d = new Dealer(); return art.looks[d.Deal(a[0], a[1], looks)].name;
            }).ToArray()).ToArray();
        }
    }
}
