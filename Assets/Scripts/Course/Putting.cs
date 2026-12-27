using System.Collections.Generic;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>How a putt has to be hit: AimInches right (+) or left (-) of the hole, and how long it would be on a flat green.</summary>
    public struct PuttRead { public float AimInches, PlaysFeet, Degrees, Speed; public bool Found; }

    /// <summary>A ball rolling along the ground from the start.</summary>
    public static class Putting
    {
        public const float Radius = .02134f, Hole = .054f, Mph = .44704f; const float G = 9.81f, Fast = 1.6f;      // faster than this it runs over the hole
        /// <summary>Metres per second to roll this many feet on a flat green of the chosen speed.</summary>
        public static float SpeedFor(float feet) => Mathf.Sqrt(2 * CourseShot.Slow("green") * Mathf.Max(0, feet) * .3048f);

        public static CourseShot Roll(float speed, Vector3 from, float heading, CourseBuilder land, Vector2 pin, float step = .01f, bool cup = true)
        {
            var s = new CourseShot { From = from }; var path = new List<Vector3>(); var times = new List<float>(); var p = from; p.y = land.HeightAt(p.x, p.z) + Radius; path.Add(p); times.Add(0); var v = Quaternion.Euler(0, heading, 0) * Vector3.forward * speed; float t = 0; bool caught = false;
            for (int i = 1; i < 40 / step; i++)
            {
                const float d = .3f; float gx = (land.HeightAt(p.x + d, p.z) - land.HeightAt(p.x - d, p.z)) / (2 * d), gz = (land.HeightAt(p.x, p.z + d) - land.HeightAt(p.x, p.z - d)) / (2 * d); var pull = new Vector3(-gx, 0, -gz) * G * (5 / 7f); float slow = CourseShot.Slow(land.SurfaceAt(p.x, p.z)), sp = v.magnitude;
                if (sp < slow * step + .01f && pull.magnitude <= slow) break;
                v += pull * step; sp = v.magnitude; v = sp > slow * step ? v * (1 - slow * step / sp) : Vector3.zero; p += v * step; t += step; p.y = land.HeightAt(p.x, p.z) + Radius;
                if (i % 2 == 0) { path.Add(p); times.Add(t); }
                if (!cup) continue; var to = pin - new Vector2(p.x, p.z); float off = to.magnitude; if (off > Hole) { caught = false; continue; }
                if (sp < Fast * (1.15f - .55f * off / Hole)) { s.Holed = true; CourseShot.Drop(path, times, p, t, pin); break; }
                if (!caught) { caught = true; s.Hits.Add((path.Count - 1, "lip", sp)); v = Quaternion.Euler(0, Mathf.Sign(v.x * to.y - v.z * to.x) * -9 * off / Hole, 0) * v * .8f; }      // too fast: it catches the edge and slows
            }
            if (!s.Holed) { path.Add(p); times.Add(t + .001f); }
            s.Landing = 0; return s.Done(path, times, land);
        }

        /// <summary>Finds the line and pace that die just past the hole.</summary>
        public static PuttRead Read(Vector3 from, CourseBuilder land, Vector2 pin)
        {
            var b = new Vector2(from.x, from.z); float dist = Vector2.Distance(b, pin), slow = CourseShot.Slow("green"), at = Mathf.Atan2(pin.x - b.x, pin.y - b.y) * Mathf.Rad2Deg, v = SpeedFor(dist / .3048f + 1), a = 0, best = 9; var r = new PuttRead(); if (dist < .1f) return r;
            for (int n = 0; n < 30; n++)
            {
                var p = Roll(v, from, at + a, land, pin, .02f, false).Path; float run = 0, to = -1, miss = 0;
                for (int i = 1; i < p.Length; i++) { var q = new Vector2(p[i].x, p[i].z); run += Vector2.Distance(q, new Vector2(p[i - 1].x, p[i - 1].z)); if (to < 0 && Vector2.Distance(b, q) >= dist) { to = run; miss = Mathf.DeltaAngle(at, Mathf.Atan2(q.x - b.x, q.y - b.y) * Mathf.Rad2Deg); } }
                if (to < 0) { var e = p[p.Length - 1]; v = Mathf.Sqrt(v * v + 2 * slow * Mathf.Max(.15f, dist - Vector2.Distance(b, new Vector2(e.x, e.z)))); a -= .4f * Mathf.DeltaAngle(at, Mathf.Atan2(e.x - b.x, e.z - b.y) * Mathf.Rad2Deg); continue; }
                float side = Mathf.Abs(miss) * Mathf.Deg2Rad * dist, past = run - to - .35f, cost = side + Mathf.Abs(past) * .05f;
                if (cost < best) { best = cost; r = new PuttRead { AimInches = Mathf.Tan(a * Mathf.Deg2Rad) * dist / .0254f, PlaysFeet = v * v / (2 * slow) / .3048f, Degrees = a, Speed = v, Found = side < .04f }; if (side < .008f && Mathf.Abs(past) < .15f) break; }
                a -= miss * .8f; v = Mathf.Sqrt(Mathf.Max(.05f, v * v - 2 * slow * past * .45f));
            }
            return r;
        }

        /// <summary>Slope over a green: x, z, and the downhill direction times its steepness in percent.</summary>
        public static List<Vector4> Slopes(float[][] green, CourseBuilder land, float gap)
        {
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f; foreach (var g in green) { x0 = Mathf.Min(x0, g[0]); x1 = Mathf.Max(x1, g[0]); z0 = Mathf.Min(z0, g[1]); z1 = Mathf.Max(z1, g[1]); } var l = new List<Vector4>(); const float d = .5f;
            for (float z = z0; z <= z1; z += gap) for (float x = x0; x <= x1; x += gap) if (CourseShot.Inside(green, x, z)) l.Add(new Vector4(x, z, (land.HeightAt(x - d, z) - land.HeightAt(x + d, z)) * 100 / (2 * d), (land.HeightAt(x, z - d) - land.HeightAt(x, z + d)) * 100 / (2 * d)));
            return l;
        }
        public static Color Steep(float percent) { var flat = new Color(.75f, 1, .8f, .55f); var some = new Color(1, .85f, .2f, .6f); return percent < 2.5f ? Color.Lerp(flat, some, percent / 2.5f) : Color.Lerp(some, new Color(1, .2f, .1f, .7f), (percent - 2.5f) / 2.5f); }

        /// <summary>Small arrows on the green that point downhill. Longer and redder is steeper.</summary>
        public static GameObject Arrows(float[][] green, CourseBuilder land, Material m, Vector2 pin)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); Vector3 On(Vector2 p) => new Vector3(p.x, land.HeightAt(p.x, p.y) + .03f, p.y);
            foreach (var s in Slopes(green, land, .9f))
            {
                var dir = new Vector2(s.z, s.w); float k = dir.magnitude; dir = k > .01f ? dir / k : Vector2.up; var n = new Vector2(-dir.y, dir.x); var o = new Vector2(s.x, s.y); if (Vector2.Distance(o, pin) < .4f) continue; float len = Mathf.Lerp(.08f, .5f, k / 5); var col = Steep(k); int i = v.Count; var tail = o - dir * len / 2; var neck = o + dir * (len / 2 - .1f);
                v.Add(On(tail - n * .016f)); v.Add(On(tail + n * .016f)); v.Add(On(neck + n * .016f)); v.Add(On(neck - n * .016f)); v.Add(On(neck - n * .045f)); v.Add(On(neck + n * .045f)); v.Add(On(o + dir * len / 2)); for (int q = 0; q < 7; q++) c.Add(col);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i + 4, i + 5, i + 6, i, i + 2, i + 1, i, i + 3, i + 2, i + 4, i + 6, i + 5 });
            }
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(t, 0); var g = new GameObject("Green slopes", typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = mesh; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g;
        }
    }
}
