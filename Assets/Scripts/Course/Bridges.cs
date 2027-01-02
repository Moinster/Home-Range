using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Bridges: decks with rails and posts, which a ball can land on, roll over and bounce under.</summary>
    public partial class Town
    {
        const float Thick = .45f; readonly CourseFile.Bridge[] spans;
        /// <summary>Is this spot on the roadway of another bridge at the same height? Then no wall stands there.</summary>
        bool Joins(CourseFile.Bridge me, Vector2 p, float up) { foreach (var b in spans) if (b != me && b.kind == "concrete") for (int i = 1; i < b.line.Length; i++) { Vector2 a = new Vector2(b.line[i - 1][0], b.line[i - 1][1]), d = new Vector2(b.line[i][0], b.line[i][1]) - a; float t = Vector2.Dot(p - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f); if (t < 0 || t > 1) continue; if ((p - a - d * t).magnitude < b.width / 2 - .5f && Mathf.Abs(Mathf.Lerp(b.up[i - 1], b.up[i], t) - up) < 1.2f) return true; } return false; }
        static float Top(Block b, Vector2 q) => Mathf.Lerp(b.Top, b.Y1, Vector2.Dot(q - b.A, b.Dir) / b.Len);
        Block On(float x, float z, float y) { foreach (var b in By(x, z)) if (b.Span && x >= b.X0 && x <= b.X1 && z >= b.Z0 && z <= b.Z1 && In(b.O, x, z)) { float t = Top(b, new Vector2(x, z)); if (y > t - .25f && y < t + .3f) return b; } return null; }
        /// <summary>The deck of a bridge right under a ball at this height.</summary>
        /// <summary>What the deck under this spot is made of: wood or wall; null when there is none.</summary>
        public string DeckOf(float x, float z, float y) => On(x, z, y)?.Side;
        public bool OnDeck(float x, float z, float y, out float top) { var b = On(x, z, y); top = b == null ? 0 : Top(b, new Vector2(x, z)); return b != null; }
        /// <summary>Does the way from a to b go into a building or through a deck? at = the first place that does.</summary>
        public bool Between(Vector3 a, Vector3 b, out Vector3 at)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt((b - a).magnitude / .3f), 1, 12); for (int i = 1; i <= n; i++) { at = Vector3.Lerp(a, b, i / (float)n); if (Blocks(at)) return true; } at = b; return false;
        }
        public IEnumerable<(Vector2 a, Vector2 b, float top0, float top1, Vector2 end0, Vector2 end1)> Decks() => all.Where(b => b.Span).Select(b => (b.A, b.A + b.Dir * b.Len, b.Top, b.Y1, b.EndA, b.EndB));

        /// <summary>A beam between two places: w wide, from h below to the places themselves.</summary>
        void Beam(Vector3 a, Vector3 b, float w, float h, int kind = Trim)
        {
            var d = b - a; float l = d.magnitude; if (l < .01f) return; bool up = Mathf.Abs(d.y) > .9f * l; var s = (up ? Vector3.right : Vector3.Cross(Vector3.up, d).normalized) * (w / 2); var t = up ? Vector3.forward * (h / 2) : Vector3.down * h; var o = up ? -t : Vector3.zero; var one = Vector2.one;
            Vector3 P(Vector3 at, int i) => at + o + (i == 0 || i == 3 ? -s : s) + (i > 1 ? (up ? t * 2 : t) : Vector3.zero); for (int i = 0; i < 4; i++) { int j = (i + 1) & 3; var n = i == 0 ? (up ? -t : -t) : i == 1 ? s : i == 2 ? t : -s; Quad(P(a, i), P(b, i), P(b, j), P(a, j), n.normalized, new Vector2(0, 0), new Vector2(0, l), new Vector2(w, l), new Vector2(w, 0), one, kind); }
            if (!up) foreach (var (e, n) in new[] { (a, -d.normalized), (b, d.normalized) }) Quad(P(e, 0), P(e, 1), P(e, 2), P(e, 3), n, Vector2.zero, Vector2.right, one, Vector2.up, one, kind);
        }
        /// <summary>One stretch of an old stone bridge: a cobbled deck, a low wall on each side, and a face of rough blocks that follows the arch.</summary>
        void Stones(int i, int all, Vector3 aL, Vector3 aR, Vector3 bL, Vector3 bR, Vector3 n, float gone, float l)
        {
            Color32 Tone(int k) { float r = Mathf.Repeat(Mathf.Sin(k * 12.9898f + 4.1f) * 43758.547f, 1), v = Mathf.Lerp(.93f, 1.07f, r); return new Color32((byte)(158 * v), (byte)(146 * v), (byte)(124 * v), 255); }
            float Deep(int j) { float t = (j / (float)all - .5f) / .3f; return Mathf.Abs(t) >= 1 ? 2.4f : .4f + 1.7f * (1 - Mathf.Sqrt(1 - t * t)); } float d0 = Deep(i - 1), d1 = Deep(i); var down = Vector3.down; const float Row = .26f;
            for (int c = 0; c < 4; c++) { Vector3 a0 = Vector3.Lerp(aL, aR, c / 4f), a1 = Vector3.Lerp(aL, aR, (c + 1) / 4f), b0 = Vector3.Lerp(bL, bR, c / 4f), b1 = Vector3.Lerp(bL, bR, (c + 1) / 4f); paint = Tone(i * 7 + c * 31); Quad(a0, b0, b1, a1, Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, Vector2.one, Trim); }
            foreach (int s in new[] { 1, -1 })
            {
                Vector3 a = s > 0 ? aL : aR, b = s > 0 ? bL : bR; for (int r = 0; r * Row < Mathf.Max(d0, d1); r++) { float t0 = Mathf.Min(r * Row, d0), t1 = Mathf.Min(r * Row, d1), u0 = Mathf.Min((r + 1) * Row, d0), u1 = Mathf.Min((r + 1) * Row, d1); paint = Tone(i * 13 + r * 57 + s); Quad(a + down * u0, a + down * t0, b + down * t1, b + down * u1, n * s, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim); }
                paint = Tone(i * 5 + s * 3); var inn = n * (-s * .17f); Beam(a + inn + Vector3.up * .34f, b + inn + Vector3.up * .34f, .34f, .4f);
            }
            paint = Tone(3); Quad(aL + down * d0, bL + down * d1, bR + down * d1, aR + down * d0, down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim);
        }
        void Span(CourseFile.Bridge f, CourseBuilder land, float low)
        {
            var p = f.line.Select(v => new Vector2(v[0], v[1])).ToArray(); if (p.Length < 2) return; float zero = land.Terrain.transform.position.y - low; var y = f.up.Select(v => v + zero + .02f).ToArray(); bool arch = f.kind == "stone", wood = f.kind != "concrete" && !arch; float w = f.width / 2; int last = p.Length - 1;
            // Its ends meet the ground that is really there
            foreach (int e in new[] { 0, last }) { float g = land.HeightAt(p[e].x, p[e].y) + .02f; if (wood || arch) y[e] = g; } if (wood) for (int i = 1; i < last; i++) y[i] = Mathf.Lerp(y[0], y[last], i / (float)last);
            if (arch) { const int N = 14; Vector2 p0 = p[0], p1 = p[last]; float y0 = y[0], y1 = y[last]; last = N; p = new Vector2[N + 1]; y = new float[N + 1]; float rise = Mathf.Min(.7f, (p1 - p0).magnitude * .07f); for (int i = 0; i <= N; i++) { float t = i / (float)N; p[i] = Vector2.Lerp(p0, p1, t); y[i] = Mathf.Lerp(y0, y1, t) + rise * Mathf.Sin(Mathf.PI * t); } }
            var side = new Vector2[p.Length]; for (int i = 0; i <= last; i++) { var u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized; var v = i < last ? (p[i + 1] - p[i]).normalized : u; var m = (u + v).normalized; side[i] = new Vector2(-m.y, m.x) * (w / Mathf.Max(.5f, Vector2.Dot(m, u))); }
            var mid = p[p.Length / 2]; var key = ((int)Mathf.Floor(mid.x / Cell), (int)Mathf.Floor(mid.y / Cell)); if (!parts.TryGetValue(key, out here)) parts[key] = here = new Part(); var plank = new Color32(134, 112, 88, 255); var beam = new Color32(104, 84, 64, 255); var stone = new Color32(168, 165, 158, 255);
            Vector2 endA = p[0] - (p[1] - p[0]).normalized * 1.2f, endB = p[last] + (p[last] - p[last - 1]).normalized * 1.2f; float gone = 0, post = 0, pier = wood ? 5 : 12; for (int i = 1; i <= last; i++)
            {
                Vector2 a = p[i - 1], b = p[i], d = b - a; float l = d.magnitude; if (l < .05f) continue; d /= l; float under = wood ? .3f : .7f; Vector3 aL = At(a + side[i - 1], y[i - 1]), aR = At(a - side[i - 1], y[i - 1]), bL = At(b + side[i], y[i]), bR = At(b - side[i], y[i]);
                if (arch) Stones(i, last, aL, aR, bL, bR, At(side[i].normalized, 0), gone, l); else {
                paint = wood ? plank : new Color32(98, 98, 100, 255); Quad(aL, bL, bR, aR, Vector3.up, new Vector2(gone, 0), new Vector2(gone + l, 0), new Vector2(gone + l, w * 2), new Vector2(gone, w * 2), Vector2.one, wood ? 4 : FlatRoof);
                paint = wood ? beam : stone; var dn = Vector3.down * under; var n = At(side[i].normalized, 0); Quad(aL + dn, aL, bL, bL + dn, n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim); Quad(aR + dn, aR, bR, bR + dn, -n, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim); Quad(aL + dn, bL + dn, bR + dn, aR + dn, Vector3.down, Vector2.zero, Vector2.up, Vector2.one, Vector2.right, Vector2.one, Trim);
                // Rails: posts and two boards in wood, a low wall in concrete
                foreach (float k in new[] { 1f, -1f })
                {
                    Vector3 ra = At(a + side[i - 1] * (k * .96f), y[i - 1]), rb = At(b + side[i] * (k * .96f), y[i]); if (!wood) { int cuts = Mathf.CeilToInt(l / 2); for (int q = 0; q < cuts; q++) { var r0 = Vector3.Lerp(ra, rb, q / (float)cuts); var r1 = Vector3.Lerp(ra, rb, (q + 1f) / cuts); var rm = (r0 + r1) / 2; if (!Joins(f, new Vector2(rm.x, rm.z), rm.y - zero)) Beam(r0 + Vector3.up * .85f, r1 + Vector3.up * .85f, .28f, .95f); } continue; }
                    Beam(ra + Vector3.up * 1.05f, rb + Vector3.up * 1.05f, .12f, .09f); Beam(ra + Vector3.up * .6f, rb + Vector3.up * .6f, .05f, .13f); for (float s = post; s < l; s += 1.9f) { var q = Vector3.Lerp(ra, rb, s / l); Beam(q + Vector3.down * .25f, q + Vector3.up * 1.0f, .1f, .1f); }
                }
                }
                post = Mathf.Repeat(post - l, 1.9f);
                // What holds it up
                for (; !arch && pier < gone + l; pier += wood ? 5 : 14) { float s = pier - gone; var c = a + d * s; float t = Mathf.Lerp(y[i - 1], y[i], s / l) - under; var ac = new Vector2(-d.y, d.x); if (!wood && land.SurfaceAt(c.x, c.y) == "road") continue; foreach (float k in new[] { -.75f, .75f }) { var q = c + ac * (w * k); float g = land.HeightAt(q.x, q.y); if (g > t - .3f) continue; Beam(At(q, g - .6f), At(q, t + .05f), wood ? .24f : .8f, wood ? .24f : .8f); } if (t - land.HeightAt(c.x, c.y) > .3f) Beam(At(c - ac * w * .95f, t), At(c + ac * w * .95f, t), wood ? .2f : .9f, wood ? .24f : .8f); }
                var o = new[] { a - side[i - 1], b - side[i], b + side[i], a + side[i - 1] }; var block = new Block { O = o, Pier = true, Span = true, Side = wood ? "wood" : "wall", A = a, Dir = d, Len = l, Top = y[i - 1], Y1 = y[i], EndA = endA, EndB = endB, X0 = o.Min(v => v.x), X1 = o.Max(v => v.x), Z0 = o.Min(v => v.y), Z1 = o.Max(v => v.y) }; all.Add(block);
                for (int x = (int)Mathf.Floor(block.X0 / Near); x <= (int)Mathf.Floor(block.X1 / Near); x++) for (int z = (int)Mathf.Floor(block.Z0 / Near); z <= (int)Mathf.Floor(block.Z1 / Near); z++) { if (!grid.TryGetValue((x, z), out var list)) grid[(x, z)] = list = new List<Block>(); list.Add(block); } gone += l;
            }
            // Walls that carry the ends
            if (arch) return; paint = wood ? beam : stone; foreach (int e in new[] { 0, last }) { Vector3 l0 = At(p[e] + side[e], y[e] - .05f), r0 = At(p[e] - side[e], y[e] - .05f); Beam(l0, r0, wood ? .35f : .8f, wood ? 1.2f : 4); }
        }
    }
}
