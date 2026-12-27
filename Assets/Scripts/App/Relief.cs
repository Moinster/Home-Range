using System;
using System.Collections.Generic;
using System.Linq;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.App
{
    /// <summary>What a player may do about a ball that is out of bounds, in a penalty area or can't be played, as the Rules of Golf have it (rules 16.1, 17, 18.2 and 19, and Model Local Rule E-5).
    /// The ball always lies at the choice that is picked, so the next swing can come at any time; another choice moves it.</summary>
    public partial class CourseRound
    {
        public class Choice { public string Id, Label, Say, Lie; public int Strokes; public Vector3 Ball; public bool Plugged; public float? Heading; }
        public class Relief { public string What, Tail; public List<Choice> Choices = new List<Choice>(); public int Picked, Before; public float Back; public Vector2 Edge; public bool InSand; public Choice Now => Choices[Picked]; public bool Show = true; }
        /// <summary>The choices for this ball, or null.</summary>
        public Relief Options { get; private set; }
        Vector2? entry;                                     // where the ball in a penalty area went into it
        (Vector3 ball, string lie, float heading)? dry;     // the last spot outside a penalty area that a stroke was made from

        float PinOff(Vector2 p) => Vector2.Distance(p, Pin); static Vector2 Flat(Vector3 p) => new Vector2(p.x, p.z);
        bool Wet(Vector2 p) => CourseEdge.Hazard(land.SurfaceAt(p.x, p.y)); bool On(Vector2 p) => !Rules.Bounds || land.Edge.Has(p.x, p.y);
        static string Cost(int n) => !Rules.Count || n == 0 ? "no penalty" : n == 1 ? "one penalty stroke" : "two penalty strokes";
        public static string Short(Choice c) => c.Label + (Rules.Count && c.Strokes > 0 ? $"  +{c.Strokes}" : "");
        static bool Hard(string s) => s == "path" || s == "road" || s == "walk";

        Vector3 Ground3(Vector2 p) => new Vector3(p.x, land.HeightAt(p.x, p.y) + .0214f, p.y);
        float Steep(Vector2 p) { const float d = .6f; return Mathf.Max(Mathf.Abs(land.HeightAt(p.x + d, p.y) - land.HeightAt(p.x - d, p.y)), Mathf.Abs(land.HeightAt(p.x, p.y + d) - land.HeightAt(p.x, p.y - d))) / (2 * d); }
        /// <summary>May a ball be dropped here? sand: only in a bunker, or never in one.</summary>
        bool Good(Vector2 p, bool sand) { string s = land.SurfaceAt(p.x, p.y); if (sand ? s != "sand" : s == "sand" || s == "green" || Hard(s) || CourseEdge.Hazard(s)) return false; if (!On(p)) return false; var q = Ground3(p); return land.Open(q) == q; }
        static float Rank(string s) => s == "fairway" || s == "fringe" || s == "tee" ? 0 : s == "semi" ? 1 : s == "lawn" ? 1.5f : s == "rough" ? 2 : s == "woodland" ? 3 : 4;
        /// <summary>The best place to drop within reach of a spot, no nearer the hole. Where nothing in reach can be played, such as on a cliff, it looks further away.</summary>
        Vector2? Near(Vector2 at, float reach, bool sand = false, float most = 40)
        {
            float least = PinOff(at);
            for (float r = reach; r <= most; r *= 1.5f)
            {
                Vector2? best = null; float low = float.MaxValue; for (float d = 0; d <= r + .01f; d += Mathf.Max(.39f, r / 8)) { int n = d == 0 ? 1 : 24; for (int i = 0; i < n; i++) { float a = i * Mathf.PI * 2 / n; var p = at + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * d; if (PinOff(p) < least - .001f || !Good(p, sand)) continue; float tilt = Steep(p); if (tilt > .6f) continue; float score = Rank(land.SurfaceAt(p.x, p.y)) + tilt * 4 + d / r * .3f; if (score < low) { low = score; best = p; } } }
                if (best.HasValue) return best;
            }
            return null;
        }
        /// <summary>The first place at least so far behind a spot, in line with the hole.</summary>
        Vector2? Behind(Vector2 at, float least, bool sand = false)
        {
            var d = (at - Pin).normalized; for (float s = Mathf.Max(least, .3f); s < (sand ? 40 : 450); s += .5f) { var p = at + d * s; if (Good(p, sand) && Steep(p) < .6f) return p; if (sand && s > least + 1 && land.SurfaceAt(p.x, p.y) != "sand") return null; } return null;
        }
        /// <summary>The nearest fairway of this hole, no nearer the green, and two club-lengths into it.</summary>
        Vector2? Fairway(Vector2 at)
        {
            float least = PinOff(at), low = float.MaxValue; Vector2? best = null; var lines = File.holes.Select(LineOf).ToArray(); var tee = lines[Index][0]; var ahead = lines[Index][1] - tee;
            for (float z = -200; z <= 200; z += 2) for (float x = -200; x <= 200; x += 2) { float d = Mathf.Sqrt(x * x + z * z); if (d >= low || d > 200) continue; var p = at + new Vector2(x, z); if (PinOff(p) < least || Vector2.Dot(p - tee, ahead) < 0 || land.SurfaceAt(p.x, p.y) != "fairway" || !Good(p, false)) continue; float mine = CourseEdge.Off(lines[Index], p); if (lines.Any(l => CourseEdge.Off(l, p) < mine - .01f)) continue; low = d; best = p; }
            if (best == null) return null; var way = (best.Value - at).normalized; var q = best.Value + way * Rules.Club * 2; q = Pin + (q - Pin).normalized * Mathf.Max(PinOff(q), least); return land.SurfaceAt(q.x, q.y) == "fairway" && Good(q, false) ? q : best;
        }
        Vector2[] LineOf(CourseFile.Hole h) => new[] { h.tees.TryGetValue(Tees, out var t) ? t : h.tees.Values.First() }.Concat(h.way).Concat(new[] { h.pin }).Select(p => new Vector2(p[0], p[1])).ToArray();

        /// <summary>The last place on the way of the ball where this was still so, to a few centimetres.</summary>
        static Vector2? LastPlace(Vector3[] path, Func<Vector2, bool> ok)
        {
            for (int i = path.Length - 1; i > 0; i--) { Vector2 a = Flat(path[i - 1]), b = Flat(path[i]); int n = Mathf.Clamp(Mathf.CeilToInt(Vector2.Distance(a, b) / .5f), 1, 40); for (int k = n; k >= 0; k--) { var p = Vector2.Lerp(a, b, k / (float)n); if (!ok(p)) continue; var q = k == n ? p : Vector2.Lerp(a, b, (k + 1f) / n); for (int s = 0; s < 6; s++) { var m = (p + q) / 2; if (ok(m)) p = m; else q = m; } return p; } }
            return null;
        }

        void Add(Relief o, string id, string label, int strokes, Vector2? at, string say) { if (at is Vector2 p) o.Choices.Add(new Choice { Id = id, Label = label, Strokes = strokes, Ball = Ground3(p), Lie = land.SurfaceAt(p.x, p.y), Say = say }); }
        void Again(Relief o, Before b, int strokes = 1) => o.Choices.Add(new Choice { Id = "again", Label = b.Lie == "tee" ? "Hit again from the tee" : "Hit again from the last spot", Strokes = strokes, Ball = b.Ball, Lie = b.Lie, Heading = b.Heading, Plugged = b.Plugged, Say = "you play again from the same spot" });
        void AsItLies(Relief o, Vector3 p, string lie, bool plugged) => o.Choices.Add(new Choice { Id = "lies", Label = "Play it as it lies", Ball = p, Lie = lie, Plugged = plugged, Say = "you play it as it lies" });

        void WentOut()
        {
            var b = back.Peek(); var o = new Relief { What = "Out of bounds", Before = Score.Penalties }; Again(o, b); var at = LastPlace(Last.Path, p => land.Edge.Has(p.x, p.y)) ?? Flat(b.Ball); o.Edge = at;
            if (Wet(Flat(b.Ball)) && entry.HasValue) { Add(o, "drop", "Drop outside the penalty area", 2, Near(entry.Value, Rules.Club * 2), "you drop where the ball first went into the penalty area"); }
            else if (Rules.DropForTwo) { if (Fairway(at) is Vector2 f) Add(o, "fairway", "Drop on the fairway", 2, f, "you drop on the fairway, level with where it went out"); else Add(o, "fairway", "Drop where it went out", 2, Near(at, Rules.Club * 2), "you drop where it went out"); }
            Offer(o, Rules.After == Rules.Then.Drop && o.Choices.Count > 1 ? 1 : 0, Rules.After == Rules.Then.Ask);
        }
        void InHazard()
        {
            var b = back.Peek(); string s = Last.Surface; var from = Flat(b.Ball); bool inside = Wet(from); var edge = LastPlace(Last.Path, p => !Wet(p)); if (edge == null && inside) edge = entry; else if (edge.HasValue) entry = edge;
            var o = new Relief { What = s == "water" ? "In the water" : s == "rock" ? "On the rocks" : "On the beach", Before = Score.Penalties }; Penalty(o, edge ?? from, b, inside); if (s != "water") AsItLies(o, Last.Rest, s, false);
            int drop = Mathf.Max(0, o.Choices.FindIndex(c => c.Id == "drop" || c.Id == "line")), again = o.Choices.FindIndex(c => c.Id == "again"); Offer(o, Rules.After == Rules.Then.Replay && again >= 0 ? again : drop, Rules.After == Rules.Then.Ask);
        }
        /// <summary>The ways out of a penalty area. Its colour isn't on any map, and one without a colour counts as red.</summary>
        void Penalty(Relief o, Vector2 edge, Before b, bool inside)
        {
            o.Edge = edge; Add(o, "drop", "Drop where it went in", 1, Near(edge, Rules.Club * 2), "you drop where it went in"); Add(o, "line", "Drop back on the line", 1, Behind(edge, 0), "you drop further back, in line with the hole");
            if (b != null) Again(o, b); if (inside && dry.HasValue) o.Choices.Add(new Choice { Id = "outside", Label = "Hit from the last spot outside it", Strokes = 1, Ball = dry.Value.ball, Lie = dry.Value.lie, Heading = dry.Value.heading, Say = "you play from the last spot outside the penalty area" });
        }
        /// <summary>A ball on a cart path or a road on the course may be dropped beside it for free.</summary>
        void OnPath() { if (Rules.After != Rules.Then.Ask || !On(Flat(Ball))) return; var o = new Relief { What = Note, Before = Score.Penalties }; AsItLies(o, Ball, Lie, false); o.Choices[0].Say = null; FreeDrop(o); if (o.Choices.Count > 1) Offer(o, 0, true); }
        void FreeDrop(Relief o)
        {
            // The nearest spot where the ball and the player's feet are off it, then the best lie within a club-length
            var me = Flat(Ball); float least = PinOff(me); for (float r = .3f; r < 25; r += .25f) for (int i = 0; i < 32; i++) { float a = i * Mathf.PI / 16; var p = me + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * r; if (PinOff(p) < least || !Good(p, false) || Steep(p) > .6f) continue; bool clear = true; for (int k = 0; k < 8 && clear; k++) { float c = k * Mathf.PI / 4; clear = !Hard(land.SurfaceAt(p.x + Mathf.Sin(c) * .7f, p.y + Mathf.Cos(c) * .7f)); } if (!clear) continue; Add(o, "free", "Free drop beside it", 0, p, "you drop beside it, no penalty"); return; }
        }

        public bool CanDrop => !Score.Done && Options == null && Lie != "tee" && !Putting && Lie != "othergreen";
        /// <summary>The player can't or won't play this ball where it lies.</summary>
        public void Unplayable()
        {
            if (!CanDrop) return; var me = Flat(Ball); var b = back.FirstOrDefault(x => x.ShotId != null); var o = new Relief { What = "Your ball " + LieName(Lie), Before = Score.Penalties, Edge = me }; AsItLies(o, Ball, Lie, plugged);
            if (Wet(me)) Penalty(o, entry ?? me, b, b != null && Wet(Flat(b.Ball)));
            else
            {
                bool sand = Lie == "sand"; if (Hard(Lie)) FreeDrop(o); o.InSand = sand; string where = sand ? " in the bunker" : ""; Add(o, "drop", sand ? "Drop near it in the bunker" : "Drop near it", 1, Near(me, Rules.Club * 2, sand, sand ? 3 : 40), "you drop within two club-lengths" + where); Add(o, "line", sand ? "Drop back in the bunker" : "Drop back on the line", 1, Behind(me, sand ? .5f : 1, sand), "you drop further back" + where + ", in line with the hole");
                if (b != null) Again(o, b); if (sand) Add(o, "outline", "Drop back outside the bunker", 2, Behind(me, 0), "you drop behind the bunker, in line with the hole");
            }
            if (o.Choices.Count > 1) Offer(o, 0, true); Tell();
        }

        void Offer(Relief o, int first, bool show) { Options = o; o.Show = show; Take(first); }
        void Take(int i)
        {
            var o = Options; o.Picked = i; var c = o.Now; Score.Penalties = o.Before + (Rules.Count ? c.Strokes : 0); Put(c.Ball, c.Lie); plugged = c.Plugged; if (c.Heading.HasValue) Heading = c.Heading.Value; else Aim();
            string cost = Cost(c.Strokes); Note = c.Say == null ? o.What : $"{o.What}. {char.ToUpper(cost[0]) + cost.Substring(1)}, and {c.Say}" + (c.Id == "lies" || c.Id == "again" || c.Id == "free" || c.Id == "fairway" && c.Lie == "fairway" || o.InSand && c.Id != "outline" ? "" : ", " + LieName(c.Lie)); if (o.Tail != null) Note = Note.TrimEnd('.') + ". " + o.Tail;
        }
        public void Pick(string id) { if (Options == null) return; int i = Options.Choices.FindIndex(c => c.Id == id); if (i < 0) return; Take(i); Tell(); }
        public bool CanGoBack => Options != null && (Options.Now.Id == "line" || Options.Now.Id == "outline");
        /// <summary>Further back on the line, or closer again: as far as the player likes.</summary>
        public void GoBack(float metres)
        {
            if (!CanGoBack) return; var c = Options.Now; bool sand = Options.InSand && c.Id == "line"; float now = Vector2.Distance(Flat(c.Ball), Options.Edge); var p = Behind(Options.Edge, Mathf.Max(0, now + metres), sand); if (p == null || metres > 0 && Vector2.Distance(p.Value, Options.Edge) < now + .1f) return; c.Ball = Ground3(p.Value); c.Lie = land.SurfaceAt(p.Value.x, p.Value.y); Take(Options.Picked); Tell();
        }
    }
}
