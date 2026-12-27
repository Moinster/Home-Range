using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Tee boxes are built flat. Measured ground is not: it has old bumps, and the outline on the map is often a metre or two off, so an edge hangs over a bank.
    /// When a course opens, every tee box is levelled, in steps where the ground falls a lot along it, and the ground around it runs out to where it was. The files of the course stay as they are.</summary>
    public static class Tees
    {
        const byte Tee = 9; const float Pad = 3.1f, Fall = .7f, Short = 8;       // Pad = the room around a ball on the tee, with its markers; Fall = more than this gets a step; Short = the shortest step
        class Box { public short Tag; public List<Vector2> In = new List<Vector2>(), Rim = new List<Vector2>(), Spots = new List<Vector2>(); public Vector2 Mid, Play, Axis, Lo, Hi; public float From, Length; public float[] Level, Cut, Soft;
            public float At(Vector2 p) { float s = Vector2.Dot(p - Mid, Axis) - From, y = Level[0]; for (int i = 0; i < Cut.Length; i++) y = Mathf.Lerp(y, Level[i + 1], Mathf.SmoothStep(0, 1, (s - Cut[i]) / Soft[i] + .5f)); return y; }
            public float Off(Vector2 p) { float d = float.MaxValue; foreach (var q in Rim) d = Mathf.Min(d, (q - p).sqrMagnitude); return Mathf.Sqrt(d); } }

        /// <summary>raw = the 16-bit heights, changed in place. map = the kinds of ground, n squares wide. The last channel of edge gets the direction each box is mown in. Tees too close to the side of their box move in.</summary>
        public static void Level(byte[] raw, byte[] map, int n, CourseFile c, byte[] edge)
        {
            if (!c.Playable || c.holes == null) return; var watch = System.Diagnostics.Stopwatch.StartNew(); int hn = c.heightResolution; float cell = c.size / n, hc = c.size / (hn - 1), up = c.heightRange / 65535f, near = Mathf.Max(.8f, hc * 1.45f); var from = new Vector2(c.tee[0], c.tee[1]);
            var h = new float[hn * hn]; for (int i = 0; i < h.Length; i++) h[i] = (raw[i * 2] | raw[i * 2 + 1] << 8) * up;
            float High(Vector2 p) { float x = Mathf.Clamp(p.x / hc, 0, hn - 1.001f), z = Mathf.Clamp(p.y / hc, 0, hn - 1.001f); int i = (int)x, k = (int)z; x -= i; z -= k; return Mathf.Lerp(Mathf.Lerp(h[k * hn + i], h[k * hn + i + 1], x), Mathf.Lerp(h[(k + 1) * hn + i], h[(k + 1) * hn + i + 1], x), z); }
            byte Kind(Vector2 p) => map[Mathf.Clamp((int)(p.y / cell), 0, n - 1) * n + Mathf.Clamp((int)(p.x / cell), 0, n - 1)]; bool Keep(byte k) => k == 2 || k == 3 || k == 12 || k == 15 || k == 16;
            // The tee boxes, each with the squares it covers
            var tag = new short[n * n]; var boxes = new List<Box>(); var todo = new Stack<int>(); int tags = 0;
            for (int i = 0; i < map.Length; i++)
            {
                if (map[i] != Tee || tag[i] != 0) continue; var b = new Box { Tag = (short)++tags }; todo.Push(i); tag[i] = b.Tag;
                while (todo.Count > 0) { int j = todo.Pop(), x = j % n, z = j / n; var p = new Vector2((x + .5f) * cell, (z + .5f) * cell); b.In.Add(p); bool rim = false; for (int dz = -1; dz <= 1; dz++) for (int dx = -1; dx <= 1; dx++) { int a = x + dx, q = z + dz; if (a < 0 || q < 0 || a >= n || q >= n) continue; int k = q * n + a; if (map[k] != Tee) { rim = true; continue; } if (tag[k] == 0) { tag[k] = b.Tag; todo.Push(k); } } if (rim) b.Rim.Add(p); }
                if (b.In.Count * cell * cell > 4) boxes.Add(b);
            }
            foreach (var q in c.holes) foreach (var t in q.tees.Values)
            {
                var p = new Vector2(t[0], t[1]) + from; int own = tag[Mathf.Clamp((int)(p.y / cell), 0, n - 1) * n + Mathf.Clamp((int)(p.x / cell), 0, n - 1)]; var b = own > 0 ? boxes.FirstOrDefault(x => x.Tag == own) : boxes.OrderBy(x => x.Off(p)).FirstOrDefault(); if (b == null) continue;
                var ahead = (q.way.Select(w => new Vector2(w[0], w[1]) + from).Append(new Vector2(q.pin[0], q.pin[1]) + from).First(w => Vector2.Distance(w, p) > 40) - p).normalized; if (b.Play == default) b.Play = ahead;
                if (own > 0) { float Room(Vector2 d) { float s = 0; while (s < 12 && Kind(p + d * s) == Tee) s += .2f; return s; } void In(Vector2 d, float plus, float minus) { float u = Room(d), v = Room(-d); p += d * (u + v < plus + minus ? (u - v) / 2 : u < plus ? u - plus : v < minus ? minus - v : 0); } var side = new Vector2(ahead.y, -ahead.x); for (int i = 0; i < 2; i++) { In(side, 2.9f, 2.9f); In(ahead, 1.4f, 1.6f); } t[0] = p.x - from.x; t[1] = p.y - from.y; }
                b.Spots.Add(p);
            }
            foreach (var b in boxes)
            {
                foreach (var p in b.In) b.Mid += p; b.Mid /= b.In.Count; float xx = 0, zz = 0, xz = 0; foreach (var p in b.In) { var d = p - b.Mid; xx += d.x * d.x; zz += d.y * d.y; xz += d.x * d.y; } float turn = .5f * Mathf.Atan2(2 * xz, xx - zz); b.Axis = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn));
                var on = b.In.Select(p => (s: Vector2.Dot(p - b.Mid, b.Axis), y: High(p))).OrderBy(q => q.s).ToList(); b.From = on[0].s; b.Length = Mathf.Max(.5f, on[on.Count - 1].s - b.From); float Middle(float a, float z) { var l = on.Where(q => q.s - b.From >= a && q.s - b.From <= z).Select(q => q.y).OrderBy(y => y).ToList(); return l.Count == 0 ? float.NaN : l[l.Count / 2]; }
                var line = new List<float>(); for (float s = 0; s < b.Length; s += 1) { float y = Middle(s, s + 1); if (!float.IsNaN(y)) line.Add(y); } line.Sort(); int steps = Mathf.Clamp(Mathf.CeilToInt((line[line.Count - 1 - line.Count / 12] - line[line.Count / 12]) / Fall), 1, Mathf.Max(1, (int)(b.Length / Short)));
                // Steps never cross the place where somebody stands
                var cuts = new List<float>(); const float soft = 2.4f; var stand = b.Spots.Select(p => Vector2.Dot(p - b.Mid, b.Axis) - b.From).ToList(); for (int i = 1; i < steps; i++) { float want = b.Length * i / steps, best = float.NaN; for (float s = 3; s <= b.Length - 3; s += .25f) if (stand.All(q => Mathf.Abs(q - s) > Pad + soft / 2) && cuts.All(q => s - q > 5) && (float.IsNaN(best) || Mathf.Abs(s - want) < Mathf.Abs(best - want))) best = s; if (!float.IsNaN(best)) cuts.Add(best); }
                b.Cut = cuts.ToArray(); var ends = new[] { 0f }.Concat(cuts).Append(b.Length + .01f).ToList(); b.Level = Enumerable.Range(0, cuts.Count + 1).Select(i => Middle(ends[i], ends[i + 1])).ToArray(); float all = Middle(0, b.Length + 1); for (int i = 0; i < b.Level.Length; i++) if (float.IsNaN(b.Level[i])) b.Level[i] = i > 0 ? b.Level[i - 1] : all;
                b.Soft = cuts.Select((q, i) => Mathf.Clamp(4 * Mathf.Abs(b.Level[i + 1] - b.Level[i]), soft, Mathf.Max(soft, Mathf.Min(6, stand.Count == 0 ? 6 : 2 * (stand.Min(v => Mathf.Abs(v - q)) - Pad))))).ToArray();       // a high step is a longer bank
                foreach (var p in b.Spots) for (int a = 0; a < 24; a++) { var q = p + new Vector2(Mathf.Cos(a * Mathf.PI / 12), Mathf.Sin(a * Mathf.PI / 12)) * (Pad - near); if (Kind(q) != Tee && !Keep(Kind(q))) b.Rim.Add(q); }
                // Mown along the box when it is longer than wide, and along the hole otherwise
                var mow = b.Play == default || b.Length > 1.5f * b.In.Count * cell * cell / b.Length ? b.Axis : b.Play; byte to = (byte)Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(mow.x, mow.y) / Mathf.PI, 1) * 255); foreach (var p in b.In) { int x = (int)(p.x / cell), z = (int)(p.y / cell); for (int dz = -4; dz <= 4; dz += 2) for (int dx = -4; dx <= 4; dx += 2) for (int e = 0; e < 4; e++) { int a = x + dx + (e & 1), k = z + dz + (e >> 1); if (a >= 0 && k >= 0 && a < n && k < n && (tag[k * n + a] == 0 || tag[k * n + a] == b.Tag)) edge[(k * n + a) * 4 + 3] = to; } }
                b.Lo = new Vector2(b.Rim.Min(p => p.x), b.Rim.Min(p => p.y)); b.Hi = new Vector2(b.Rim.Max(p => p.x), b.Rim.Max(p => p.y));
            }
            // Level inside, and out to where the ground was within a few metres
            const float Far = 9; float moved = 0; var o = (float[])h.Clone(); foreach (var b in boxes)
            {
                var others = boxes.Where(x => x != b && x.Lo.x < b.Hi.x + 12 && x.Hi.x > b.Lo.x - 12 && x.Lo.y < b.Hi.y + 12 && x.Hi.y > b.Lo.y - 12).ToList();
                for (int z = Mathf.Max(0, (int)((b.Lo.y - Far) / hc)); z <= Mathf.Min(hn - 1, (int)((b.Hi.y + Far) / hc)); z++) for (int x = Mathf.Max(0, (int)((b.Lo.x - Far) / hc)); x <= Mathf.Min(hn - 1, (int)((b.Hi.x + Far) / hc)); x++)
                {
                    var p = new Vector2(x * hc, z * hc); bool inside = tag[Mathf.Clamp((int)(p.y / cell), 0, n - 1) * n + Mathf.Clamp((int)(p.x / cell), 0, n - 1)] == b.Tag, stood = b.Spots.Any(q => (q - p).sqrMagnitude < Pad * Pad) && !Keep(Kind(p)); float d = inside || stood ? 0 : b.Off(p); if (d > Far) continue; float y = b.At(p), by = Mathf.Abs(y - h[z * hn + x]), reach = Mathf.Clamp(by * 3, 2, Far - near), w = d <= near ? 1 : 1 - Mathf.SmoothStep(0, 1, (d - near) / reach); if (w <= 0) continue;
                    if (!inside && !stood) foreach (var q in others) w *= Mathf.Clamp01((q.Off(p) - near) / 1.5f); if (d > near && w > 0) { float k = 2.5f; for (float a = -2.5f; a <= 2.5f; a += .5f) for (float e = -2.5f; e <= 2.5f; e += .5f) { float far = Mathf.Sqrt(a * a + e * e); if (far < k && Keep(Kind(p + new Vector2(a, e)))) k = far; } w *= Mathf.Clamp01((k - .5f) / 2); }
                    int i = z * hn + x; o[i] = Mathf.Lerp(o[i], y, w); moved = Mathf.Max(moved, Mathf.Abs(o[i] - h[i]));
                }
            }
            for (int i = 0; i < h.Length; i++) if (o[i] != h[i]) { int v = Mathf.Clamp(Mathf.RoundToInt(o[i] / up), 0, 65535); raw[i * 2] = (byte)v; raw[i * 2 + 1] = (byte)(v >> 8); }
            Debug.Log($"[ground] {boxes.Count} tee boxes made level, {boxes.Count(b => b.Cut.Length > 0)} of them in steps, by {moved:0.00} m at most, in {watch.ElapsedMilliseconds} ms");
        }
    }
}
