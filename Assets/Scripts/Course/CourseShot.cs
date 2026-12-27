using System;
using System.Collections.Generic;
using HomeRange.Flight;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>One shot over real ground: where the ball goes from here, and what stopped it.</summary>
    public class CourseShot
    {
        public Vector3[] Path; public float[] Times; public int Landing;
        public Vector3 From, Rest; public string Surface; /// <summary>What it hit, when that has a name of its own: "the flagstick".</summary>
        public string HitWhat; public bool HitTree, HitBuilding, Holed, OutOfBounds;
        public float Metres => Vector2.Distance(new Vector2(From.x, From.z), new Vector2(Rest.x, Rest.z));

        const float Radius = .02134f, G = 9.81f, Step = .02f;
        /// <summary>How quickly each surface stops a rolling ball (m/s²), and how much of its run a landing ball keeps.</summary>
        static readonly Dictionary<string, (float slow, float keep)> Ground = new Dictionary<string, (float, float)> { ["fairway"] = (2f, 1), ["tee"] = (2f, 1), ["fringe"] = (1.6f, .9f), ["green"] = (.65f, .9f), ["semi"] = (3.2f, .6f), ["lawn"] = (4.2f, .45f), ["rough"] = (5.5f, .3f), ["sand"] = (14, .03f), ["path"] = (1.3f, 1.4f), ["woodland"] = (6, .35f), ["native"] = (10, .08f), ["water"] = (80, 0), ["road"] = (1.2f, 1.5f), ["walk"] = (1.2f, 1.5f), ["rock"] = (2.2f, 1.5f), ["beach"] = (14, .03f) };
        /// <summary>Yards the wind added along the shot, and pushed it to the right.</summary>
        public float WindLong, WindSide;
        /// <summary>What the ball lay on, yards the lie added (or took, when below 0), and what the slope added and pushed to the right.</summary>
        public string FromLie; public float LieLong, SlopeLong, SlopeSide; public int TreeAt = -1;
        /// <summary>Everything the ball touched except the ground, for the sounds: at which point of its path, what it was, and how fast (m/s) it went.</summary>
        public readonly List<(int at, string what, float speed)> Hits = new List<(int, string, float)>();

        /// <summary>Green speed as golfers give it: feet a ball rolls from a stimpmeter.</summary>
        public static float Stimp = 10;
        /// <summary>How firm the fairways are: 1 is normal, more lets the ball run on. Rain takes its share off on top.</summary>
        public static float Firm = 1;
        static bool Mown(string surface) => surface == "fairway" || surface == "tee" || surface == "semi";
        public static float Slow(string surface) => surface == "green" ? 5.494f / Stimp : Ground.TryGetValue(surface, out var g) ? Mown(surface) ? g.slow / Firm : g.slow : 5.5f;

        public static CourseShot Play(LaunchData launch, Conditions env, double scale, Vector3 from, float heading, CourseBuilder land, TreeMap trees, Vector2 pin, int seed)
        {
            var rng = new System.Random(seed); var turn = Quaternion.Euler(0, heading, 0); var s = new CourseShot { From = from }; float k = (float)scale; const float Yd = .9144f;
            Vector3 At(double down, double right) => from + turn * new Vector3((float)right * k, 0, (float)down * k);
            var f = BallFlight.Simulate(launch, env, Step, (d, r) => { var p = At(d, r); return land.HeightAt(p.x, p.z) + Radius - from.y; });
            if (env.WindDown != 0 || env.WindRight != 0) { var still = env; still.WindDown = still.WindRight = 0; var g = BallFlight.Simulate(launch, still, Step, (d, r) => { var p = At(d, r); return land.HeightAt(p.x, p.z) + Radius - from.y; }); var a = f.Points[f.LandingIndex]; var b = g.Points[g.LandingIndex]; s.WindLong = (float)(a.Down - b.Down) * k; s.WindSide = (float)(a.Right - b.Right) * k; }
            var path = new List<Vector3>(); var times = new List<float>(); bool indoors = land.Town?.Blocks(from + Vector3.up * .1f) == true; double leaves = 0, stopAt = 1.5 + rng.NextDouble() * 9; bool among = false;      // a thin edge of a tree can be lucky
            for (int i = 0; i <= f.LandingIndex; i++)
            {
                var q = f.Points[i]; var p = At(q.Down * Yd, q.Right * Yd); p.y = from.y + (float)q.Up * Yd; path.Add(p); times.Add((float)q.T);
                if (i == 0) continue; if (land.Town != null && !indoors && land.Town.Between(path[i - 1], p, out _) || land.Solid(path[i - 1], p, out _)) { Bounce(s, path, times, land); Roll(s, path, times, s.after, Mathf.Min(3, new Vector2(s.after.x, s.after.z).magnitude), 0, land, pin); return s.Done(path, times, land); }
                float thick = trees?.Inside(p) ?? 0, fast = Vector3.Distance(p, path[i - 1]) / Step; if (thick > 0 && !among) s.Hits.Add((i, "leaves", fast)); among = thick > 0; leaves += thick * Vector3.Distance(p, path[i - 1]); if (leaves < stopAt) continue; s.Hits.Add((i, thick >= 20 ? "trunk" : "branch", fast));
                // Caught in a tree: it drops out near where it went in
                s.HitTree = true; s.Landing = s.TreeAt = i; var v = (p - path[i - 1]) / Step * .1f; v.y = 0; v += new Vector3((float)rng.NextDouble() - .5f, 0, (float)rng.NextDouble() - .5f) * 2; float vy = 0, t = times[i];
                while (true) { vy -= G * Step; if (land.Solid(p, p + v * Step, out _)) v *= -.3f; p += v * Step; p.y += vy * Step; t += Step; float g = land.HeightAt(p.x, p.z) + Radius; if (p.y <= g) { p.y = g; path.Add(p); times.Add(t); break; } path.Add(p); times.Add(t); }
                s.Landing = path.Count - 1; Roll(s, path, times, v, .5f, 0, land, pin); return s.Done(path, times, land);
            }
            s.Landing = path.Count - 1; var end = path[s.Landing]; string onto = land.SurfaceAt(end.x, end.z); var on = Ground[onto]; on.slow = Slow(onto); float run = (float)f.Roll * Yd, give = Mown(onto) ? Firm : 1; run = run > 0 ? run * give : run / give; var way = turn * new Vector3((float)f.RollRight, 0, (float)f.RollDown);
            Roll(s, path, times, way * Mathf.Sign(run), Mathf.Sqrt(2 * on.slow * Mathf.Abs(run) * on.keep), on.slow > 10 ? 0 : Mathf.Min(2.2f, (float)f.LandSpeed * .045f) * Mathf.Sqrt(give) * (1 - (float)f.Steep * .5f), land, pin); return s.Done(path, times, land);
        }
        Vector3 after;
        /// <summary>Off a wall or a roof, as often as it takes, and down to the ground.</summary>
        static void Bounce(CourseShot s, List<Vector3> path, List<float> times, CourseBuilder land)
        {
            s.HitBuilding = true; int n = path.Count - 1; var v = (path[n] - path[n - 1]) / Step; path.RemoveAt(n); times.RemoveAt(n); var p = path[n - 1]; float t = times[n - 1]; int idle = 0; bool down = false;
            for (int i = 0; i < 1500; i++)
            {
                v.y -= G * Step; var q = p + v * Step; t += Step; float fast = v.magnitude; if (land.Against(p, q, ref v)) { if (s.Hits.Count == 0 || s.HitWhat == null && !s.HitTree) { s.HitWhat = land.MetSaid; if (land.MetTree) { s.HitTree = true; s.HitBuilding = false; } } s.Hits.Add((path.Count, land.Met, fast)); q = p; if (v.magnitude < .9f && ++idle > 8) break; }
                p = q; float g = land.HeightAt(p.x, p.z) + Radius; if (p.y <= g) { p.y = g; path.Add(p); times.Add(t); down = true; break; } path.Add(p); times.Add(t);
            }
            var e = down ? land.Town?.Out(p) ?? p : land.Town != null && land.Town.OnDeck(p.x, p.z, p.y, out _) ? p : land.Open(p); if (e != p) { e.y = land.HeightAt(e.x, e.z) + Radius; path.Add(e); times.Add(t + .3f); } s.Landing = path.Count - 1; s.after = new Vector3(v.x, 0, v.z) * .4f;
        }
        internal CourseShot Done(List<Vector3> path, List<float> times, CourseBuilder land)
        {
            if (land.Town != null && !Holed && land.Town.OnDeck(path[path.Count - 1].x, path[path.Count - 1].z, path[path.Count - 1].y, out _)) { var o = land.Town.Out(path[path.Count - 1]); o.y = land.HeightAt(o.x, o.z) + Radius; path.Add(o); times.Add(times[times.Count - 1] + .3f); } if (land.Made != null && !Holed && land.Made.Low(path[path.Count - 1])) { var o = land.Open(path[path.Count - 1]); o.y = land.HeightAt(o.x, o.z) + Radius; path.Add(o); times.Add(times[times.Count - 1] + .3f); } if ((land.Plants != null || land.Forest != null || land.Own != null) && !Holed) { var o = path[path.Count - 1]; if (land.Plants != null) o = land.Plants.Beside(o); if (land.Forest != null) o = land.Forest.Beside(o); if (land.Own != null) o = land.Own.Out(o, land); if (o != path[path.Count - 1]) { o.y = land.HeightAt(o.x, o.z) + Radius; path.Add(o); times.Add(times[times.Count - 1] + .3f); } }
            Path = path.ToArray(); Times = times.ToArray(); Rest = Path[Path.Length - 1]; Surface = land.SurfaceAt(Rest.x, Rest.z); OutOfBounds = !Holed && Rules.Bounds && land.Edge != null && land.Edge.Out(Rest); return this;
        }

        /// <summary>Over the edge and down to the floor of the cup, against the far side, beside the flagstick.</summary>
        internal static void Drop(List<Vector3> path, List<float> times, Vector3 p, float t, Vector2 pin)
        {
            var side = new Vector2(p.x, p.z) - pin; side = side.sqrMagnitude > 1e-6f ? side.normalized * -.0305f : new Vector2(.0305f, 0); var end = new Vector3(pin.x + side.x, p.y, pin.y + side.y); const int N = 8;
            for (int i = 1; i <= N; i++) { float u = i / (float)N; var q = Vector3.Lerp(p, end, u * 1.6f); q.y = p.y - CourseBuilder.CupDepth * u * u; path.Add(q); times.Add(t + .15f * u); }
        }
        static void Roll(CourseShot s, List<Vector3> path, List<float> times, Vector3 way, float speed, float hop, CourseBuilder land, Vector2 pin)
        {
            var p = path[path.Count - 1]; float t = times[times.Count - 1], t0 = t; way.y = 0; var v = way.normalized * speed; float Floor(float x, float z, float y) => land.Town != null && land.Town.OnDeck(x, z, y, out float top) ? top : land.HeightAt(x, z);
            for (int i = 0; i < 1200; i++)
            {
                const float d = .25f; float gx = (Floor(p.x + d, p.z, p.y) - Floor(p.x - d, p.z, p.y)) / (2 * d), gz = (Floor(p.x, p.z + d, p.y) - Floor(p.x, p.z - d, p.y)) / (2 * d); bool deck = land.Town != null && land.Town.OnDeck(p.x, p.z, p.y, out _); if (deck) gx = Mathf.Clamp(gx, -.3f, .3f); if (deck) gz = Mathf.Clamp(gz, -.3f, .3f); var pull = new Vector3(-gx, 0, -gz) * G * .7f; float slow = Slow(deck ? "path" : land.SurfaceAt(p.x, p.z)), sp = v.magnitude;
                if (sp < slow * Step + .02f && pull.magnitude <= slow) break;
                v += pull * Step; sp = v.magnitude; v = sp > slow * Step ? v * (1 - slow * Step / sp) : Vector3.zero; var step = v * Step; if (land.Town != null && land.Town.Blocks(p + step) && !land.Town.Blocks(p)) { v = land.Town.Off(p, p + step, v); s.Hits.Add((path.Count, land.Town.Met, sp)); v.y = 0; step = Vector3.zero; } t += Step; float air = t - t0, bounce = hop * Mathf.Abs(Mathf.Sin(air * 6)) * Mathf.Exp(-air * 3.2f);
                if (land.Solids) { var a = path[path.Count - 1]; var b = p + step; b.y = land.HeightAt(b.x, b.z) + Radius + bounce; if (land.Solid(a, b, out _)) { land.Against(a, b, ref v); s.Hits.Add((path.Count, land.Met, sp)); v.y = 0; path.Add(a); times.Add(t); continue; } } p += step;
                p.y = Floor(p.x, p.z, p.y) + Radius; path.Add(p + Vector3.up * bounce); times.Add(t);
                if (sp < 1.8f && bounce < .03f && Vector2.Distance(new Vector2(p.x, p.z), pin) < .085f) { s.Holed = true; Drop(path, times, p, t, pin); return; }
            }
            if (path[path.Count - 1].y > p.y + .001f) { if (land.Solid(path[path.Count - 1], p, out _)) { p = land.Open(p); p.y = land.HeightAt(p.x, p.z) + Radius; t += .25f; }       // the last hop ended over the edge of a model: beside it, not through it
                path.Add(p); times.Add(t + .05f); }
        }

        public static bool Inside(float[][] poly, float x, float z)
        {
            bool r = false; for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++) if (poly[i][1] > z != poly[j][1] > z && x < (poly[j][0] - poly[i][0]) * (z - poly[i][1]) / (poly[j][1] - poly[i][1]) + poly[i][0]) r = !r; return r;
        }
    }

    /// <summary>Where the trees are, so shots can hit them.</summary>
    public class TreeMap
    {
        public static readonly float[] Height = { 15, 12.5f, 18, 4.2f, 10.2f }; const float Cell = 12, Lean = 4;
        readonly Dictionary<(int, int), List<(float x, float z, float r, float h, float y)>> cells = new Dictionary<(int, int), List<(float, float, float, float, float)>>();
        public TreeMap(CourseFile c, CourseBuilder land, bool plain = false) { var wood = !plain && land.Forest != null && land.Forest.Trees.Length == c.trees.Length ? land.Forest.Trees : null; for (int i = 0; i < c.trees.Length; i++) { var t = c.trees[i]; if (wood != null && wood[i].look >= 0) { var s = wood[i]; float y = land.HeightAt(t[1], t[2]); var b = s.body; if (t[0] == 4) { Stand(s.footX, s.footZ, s.size, y, new Plants.Body(0, b.low, 0, b.trunk, 0)); b.trunk = 0; } Stand(s.x, s.z, s.size, y, b); continue; } var k = ((int)Mathf.Floor(t[1] / Cell), (int)Mathf.Floor(t[2] / Cell)); if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<(float, float, float, float, float)>(); var at = new Vector2(t[1], t[2]); if (t[0] == 4) { float a = t[4] * Mathf.Deg2Rad; at += new Vector2(-Mathf.Cos(a), Mathf.Sin(a)) * Lean * t[3]; }      // a cypress carries its crown downwind of its foot
            l.Add((at.x, at.y, c.crown[(int)t[0]] * t[3] * .9f, Height[(int)t[0]] * t[3], land.HeightAt(t[1], t[2]))); }
            if (land.Plants != null) foreach (var p in land.Plants.Growing()) if (Plants.Bodies.TryGetValue(p.kind, out var b) && b.top > 0) Stand(p.x, p.z, p.size, land.HeightAt(p.x, p.z), new Plants.Body(b.r, b.top * p.tall, b.low * p.tall, b.trunk, b.hold));
            if (land.Own != null) foreach (var s in land.Own.Stands) if (s.shape.Leaves && s.shape.Body.hold > 0) { float a = s.turn * Mathf.Deg2Rad, cos = Mathf.Cos(a), sin = Mathf.Sin(a), x = s.x + (s.shape.X * cos + s.shape.Z * sin) * s.size, z = s.z + (s.shape.Z * cos - s.shape.X * sin) * s.size; Stand(x, z, s.size, land.HeightAt(s.x, s.z) + s.up, s.shape.Body, Mathf.Max(0, Mathf.CeilToInt(s.shape.Body.r * s.size / Cell) - 1)); } }
        void Stand(float x, float z, float size, float y, Plants.Body b, int far = 0) { for (int i = -far; i <= far; i++) for (int j = -far; j <= far; j++) { var k = ((int)Mathf.Floor(x / Cell) + i, (int)Mathf.Floor(z / Cell) + j); if (!plants.TryGetValue(k, out var l)) plants[k] = l = new List<(float, float, float, float, Plants.Body)>(); l.Add((x, z, size, y, b)); } }
        readonly Dictionary<(int, int), List<(float x, float z, float size, float y, Plants.Body b)>> plants = new Dictionary<(int, int), List<(float, float, float, float, Plants.Body)>>();
        /// <summary>1 inside leaves or a trunk, 0 in the open.</summary>
        public float Inside(Vector3 p)
        {
            int cx = (int)Mathf.Floor(p.x / Cell), cz = (int)Mathf.Floor(p.z / Cell);
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (cells.TryGetValue((cx + i, cz + j), out var l)) foreach (var t in l)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.x, t.z)), up = p.y - t.y; if (d > t.r || up > t.h) continue;
                if (d < .3f && up < t.h * .5f) return 20; float dy = (up - t.h * .62f) / (t.h * .4f); if (d * d / (t.r * t.r) + dy * dy < 1) return 1;
            }
            if (plants.Count > 0) for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) if (plants.TryGetValue((cx + i, cz + j), out var l)) foreach (var t in l)
            {
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(t.x, t.z)) / t.size, up = (p.y - t.y) / t.size; if (up > t.b.top) continue; if (d < t.b.trunk && up < Mathf.Max(t.b.low, t.b.r > 0 ? 0 : t.b.top)) return 20;
                float half = (t.b.top - t.b.low) / 2, dy = (up - t.b.low - half) / half; if (t.b.r > 0 && d * d / (t.b.r * t.b.r) + dy * dy < 1) return t.b.hold;
            }
            return 0;
        }
    }
}
