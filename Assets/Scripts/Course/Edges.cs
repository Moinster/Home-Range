using System;
using System.Collections.Generic;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Clean edges for bunkers, paths, tees and every cut of grass. The course's map is made of squares of 25 to 50 cm, which look like stairs up close. This follows the outline of
    /// each shape, smooths it without moving it more than about half a square, and writes down how far every spot nearby is from that line.</summary>
    public static class Edges
    {
        public const float Reach = 4;       // squares: how far from the line distances are kept
        class Dot { public Vector2 Home, P; public int Next = -1, Prev = -1; }

        static void Smooth(List<Dot> dots)
        {
            // Pull and push in turn: stairs go, the size and the real corners stay
            var move = new Vector2[dots.Count]; for (int round = 0; round < 120; round++)
            {
                float f = (round & 1) == 0 ? .5f : -.52f; for (int i = 0; i < move.Length; i++) { var d = dots[i]; move[i] = d.Next < 0 || d.Prev < 0 ? Vector2.zero : ((dots[d.Next].P + dots[d.Prev].P) / 2 - d.P) * f; }
                for (int i = 0; i < move.Length; i++) { var d = dots[i]; var o = d.P + move[i] - d.Home; d.P = d.Home + new Vector2(Mathf.Clamp(o.x, -.65f, .65f), Mathf.Clamp(o.y, -.65f, .65f)); }
            }
        }
        /// <summary>The same clean lines as rings, measured in squares. The marked side is on the left, so holes run the other way round. Specks are left out.</summary>
        public static List<Vector2[]> Loops(bool[] m, int n)
        {
            var dots = new List<Dot>(); var at = new Dictionary<int, int>(); bool M(int x, int z) => x >= 0 && z >= 0 && x < n && z < n && m[z * n + x]; int Of(int x, int z, int up, Vector2 home) { int key = ((z + 1) * (n + 2) + x + 1) * 2 + up; if (!at.TryGetValue(key, out int i)) { at[key] = i = dots.Count; dots.Add(new Dot { Home = home, P = home }); } return i; }
            var inside = new bool[4]; for (int z = -1; z < n; z++) for (int x = -1; x < n; x++)
            {
                bool a = M(x, z), b = M(x + 1, z), c = M(x + 1, z + 1), d = M(x, z + 1); if (a == b && b == c && c == d) continue; inside[0] = a; inside[1] = b; inside[2] = c; inside[3] = d; int cx = x, cz = z;
                int Side(int s) => s == 0 ? Of(cx, cz, 0, new Vector2(cx + 1, cz + .5f)) : s == 1 ? Of(cx + 1, cz, 1, new Vector2(cx + 1.5f, cz + 1)) : s == 2 ? Of(cx, cz + 1, 0, new Vector2(cx + 1, cz + 1.5f)) : Of(cx, cz, 1, new Vector2(cx + .5f, cz + 1));
                for (int s = 0; s < 4; s++) { if (!inside[s] || inside[(s + 1) & 3]) continue; for (int k = 1; k < 4; k++) { int t = (s - k) & 3; if (inside[t] || !inside[(t + 1) & 3]) continue; int p = Side(s), q = Side(t); dots[p].Next = q; dots[q].Prev = p; break; } }
            }
            Smooth(dots); var o = new List<Vector2[]>(); var seen = new bool[dots.Count]; for (int i = 0; i < dots.Count; i++) { if (seen[i]) continue; var l = new List<Vector2>(); int j = i; while (j >= 0 && !seen[j]) { seen[j] = true; l.Add(dots[j].P); j = dots[j].Next; } if (j == i && l.Count > 10) o.Add(l.ToArray()); } return o;
        }

        /// <summary>A list of kinds, quick to look up.</summary>
        public static bool[] Set(params int[] kinds) { var o = new bool[256]; foreach (int k in kinds) o[k] = true; return o; }
        /// <summary>Fills one channel of a picture with this many channels: 0 = Reach squares outside, 255 = Reach inside. Returns the number of points on the outlines.</summary>
        public static int Draw(byte[] map, int n, bool[] kind, byte[] into, int channel, int channels = 4)
        {
            var dots = new List<Dot>(); var at = new Dictionary<int, int>(); int Of(int cell, int up, Vector2 home) { int key = cell * 2 + up; if (!at.TryGetValue(key, out int i)) { at[key] = i = dots.Count; dots.Add(new Dot { Home = home, P = home }); } return i; }
            var inside = new bool[4]; for (int z = 0; z < n; z++) for (int x = 0, i = z * n; x < n; x++, i++)
            {
                bool a = kind[map[i]]; into[i * channels + channel] = a ? (byte)255 : (byte)0; if (x == n - 1 || z == n - 1) continue; bool b = kind[map[i + 1]], c = kind[map[i + n + 1]], d = kind[map[i + n]]; if (a == b && b == c && c == d) continue; inside[0] = a; inside[1] = b; inside[2] = c; inside[3] = d;
                // Points lie half way between two squares, the shape is on the left when going round
                int Side(int s) => s == 0 ? Of(i, 0, new Vector2(x + 1, z + .5f)) : s == 1 ? Of(i + 1, 1, new Vector2(x + 1.5f, z + 1)) : s == 2 ? Of(i + n, 0, new Vector2(x + 1, z + 1.5f)) : Of(i, 1, new Vector2(x + .5f, z + 1));
                for (int s = 0; s < 4; s++) { if (!inside[s] || inside[(s + 1) & 3]) continue; for (int k = 1; k < 4; k++) { int t = (s - k) & 3; if (inside[t] || !inside[(t + 1) & 3]) continue; int p = Side(s), q = Side(t); dots[p].Next = q; dots[q].Prev = p; break; } }
            }
            // Specks of a few squares are slips in the map, not ground: they take on what lies around them
            var seen = new bool[dots.Count]; for (int i = 0; i < dots.Count; i++)
            {
                if (seen[i]) continue; var loop = new List<int>(); int j = i; while (j >= 0 && !seen[j]) { seen[j] = true; loop.Add(j); j = dots[j].Next; } if (j != i || loop.Count > 10) continue;
                float area = 0; Vector2 lo = dots[i].Home, hi = lo; foreach (int q in loop) { Vector2 u = dots[q].Home, v = dots[dots[q].Next].Home; area += u.x * v.y - v.x * u.y; lo = Vector2.Min(lo, u); hi = Vector2.Max(hi, u); }
                bool shape = area > 0; for (int z = Mathf.Max(0, (int)lo.y); z <= Mathf.Min(n - 1, (int)hi.y); z++) for (int x = Mathf.Max(0, (int)lo.x); x <= Mathf.Min(n - 1, (int)hi.x); x++) { int k = z * n + x; if (x + .5f > lo.x - .1f && x + .5f < hi.x + .1f && z + .5f > lo.y - .1f && z + .5f < hi.y + .1f && kind[map[k]] == shape) into[k * channels + channel] = shape ? (byte)0 : (byte)255; }
                foreach (int q in loop) dots[q].Next = dots[q].Prev = -1;
            }
            Smooth(dots);
            var near = new Dictionary<int, float>(dots.Count * 8); Vector2 Left(Vector2 v) => new Vector2(-v.y, v.x).normalized;
            for (int i = 0; i < dots.Count; i++)
            {
                if (dots[i].Next < 0) continue; Vector2 a = dots[i].P, b = dots[dots[i].Next].P, ab = b - a; float l2 = ab.sqrMagnitude; if (l2 < 1e-8f) continue; var n0 = Left(ab); int before = dots[i].Prev, after = dots[dots[i].Next].Next; var na = before < 0 ? n0 : n0 + Left(a - dots[before].P); var nb = after < 0 ? n0 : n0 + Left(dots[after].P - b);
                int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - Reach - .5f)), x1 = Mathf.Min(n - 1, (int)(Mathf.Max(a.x, b.x) + Reach + .5f)), z0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - Reach - .5f)), z1 = Mathf.Min(n - 1, (int)(Mathf.Max(a.y, b.y) + Reach + .5f));
                for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector2(x + .5f, z + .5f); float t = Vector2.Dot(p - a, ab) / l2; var v = p - (t <= 0 ? a : t >= 1 ? b : a + ab * t); float d = v.magnitude; if (d > Reach) continue; int key = z * n + x; if (near.TryGetValue(key, out float was) && Mathf.Abs(was) <= d) continue; near[key] = Vector2.Dot(v, t <= 0 ? na : t >= 1 ? nb : n0) >= 0 ? d : -d;
                }
            }
            foreach (var q in near) into[q.Key * channels + channel] = (byte)Mathf.RoundToInt((q.Value / Reach * .5f + .5f) * 255); return dots.Count;
        }
        /// <summary>Distance to the line in squares, inside above 0, at a spot measured in squares.</summary>
        public static float At(byte[] f, int n, int channel, float x, float z, int channels = 4)
        {
            x = Mathf.Clamp(x - .5f, 0, n - 1.001f); z = Mathf.Clamp(z - .5f, 0, n - 1.001f); int i = (int)x, k = (int)z; x -= i; z -= k; float V(int a, int b) => f[((k + b) * n + i + a) * channels + channel]; return (Mathf.Lerp(Mathf.Lerp(V(0, 0), V(1, 0), x), Mathf.Lerp(V(0, 1), V(1, 1), x), z) / 255 - .5f) * 2 * Reach;
        }
        /// <summary>The ground as it would be without these kinds, for a few squares in from their edges.</summary>
        public static byte[] Under(byte[] map, int n, bool[] hole, int deep)
        {
            var o = (byte[])map.Clone(); var now = new List<int>(); for (int z = 1; z < n - 1; z++) for (int x = 1, i = z * n + 1; x < n - 1; x++, i++) if (hole[map[i]] && (!hole[map[i - 1]] || !hole[map[i + 1]] || !hole[map[i - n]] || !hole[map[i + n]])) now.Add(i);
            var sides = new[] { -1, 1, -n, n }; for (int r = 0; r < deep && now.Count > 0; r++)
            {
                var fill = new List<(int, byte)>(); foreach (int i in now) foreach (int s in sides) { byte k = o[i + s]; if (!hole[k]) { fill.Add((i, k)); break; } } foreach (var (i, k) in fill) o[i] = k;
                var next = new HashSet<int>(); foreach (var (i, _) in fill) foreach (int s in sides) { int j = i + s; if (hole[o[j]] && j % n > 0 && j % n < n - 1 && j >= n && j < n * (n - 1)) next.Add(j); } now = new List<int>(next);
            } return o;
        }
    }
}
