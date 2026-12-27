using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HomeRange.Course;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>Buildings and piers: from the map, and the ones an edit adds or takes away.</summary>
    public partial class CourseMaker
    {
        class House { public Vector2[] Line; public string Kind, Roof, Wall; public float Height; public bool Own; }
        readonly List<House> houses = new List<House>(); public const int Most = 6000;
        /// <summary>Buildings that were left out, because they stand on a green, a tee or a fairway.</summary>
        public int Blocked { get; private set; } public int Buildings => houses.Count;

        /// <summary>Takes the buildings of a second map over. Call it before the edits are applied.</summary>
        public void Town(MapData m)
        {
            float half = Size / 2 - 6; float Num(string s) { if (s == null) return 0; string n = new string(s.Trim().TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()); return float.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? s.Contains("ft") || s.Contains("'") ? v * .3048f : v : 0; }
            void Put(Vector2[] p, MapData.Area a, bool pier)
            {
                p = Tidy(p); if (p == null || p.Any(q => Mathf.Abs(q.x) > half || Mathf.Abs(q.y) > half)) return; float size = Area(p); if (size < 6 || size > 60000) return; string b = a.Tag("building") ?? "", f = a.Tag("golf") ?? a.Tag("amenity") ?? a.Tag("tourism") ?? "";
                string kind = pier ? "pier" : f == "clubhouse" || a.Tag("club") != null ? "clubhouse" : b == "hotel" || f == "hotel" || b == "apartments" || b == "commercial" || b == "retail" || b == "office" || b == "school" || b == "public" || b == "industrial" || b == "warehouse" || size > 900 ? "large" : size < 45 || b == "garage" || b == "garages" || b == "shed" || b == "carport" || b == "roof" || b == "hut" || b == "toilets" ? "shed" : "house";
                float h = Num(a.Tag("height")), lv = Num(a.Tag("building:levels")); if (h <= 0) h = lv > 0 ? lv * 2.9f + .3f : 0; else if (a.Tag("roof:shape") != "flat") h = Mathf.Max(2.4f, h - 1.5f); string roof = a.Tag("roof:shape"); houses.Add(new House { Line = p, Kind = kind, Height = Mathf.Min(h, 60), Roof = roof == "flat" ? "flat" : roof == null ? null : "pitched" });
            }
            foreach (var a in m.Areas) { bool pier = a.Tag("man_made") == "pier"; string b = a.Tag("building"); if (!pier && (b == null || b == "no" || b == "ruins" || b == "construction") || a.Tag("location") == "underground") continue; foreach (var r in a.Rings.OrderByDescending(q => Area(Flats(q))).Take(1)) Put(Flats(r), a, pier); }
            foreach (var a in m.Lines) if (a.Tag("man_made") == "pier") { float w = Num(a.Tag("width")); Put(Wide(Flats(a.Rings[0]), w > .5f && w < 40 ? w : 2.6f), a, true); }
            if (houses.Count > Most) { var near = houses.OrderBy(h => In(Edge, Mean(h.Line)) ? 0 : Edge.Min(e => (e - Mean(h.Line)).sqrMagnitude)).Take(Most).ToList(); houses.Clear(); houses.AddRange(near); }
        }
        Vector2[] Flats((double lat, double lon)[] p) => p.Select(q => Origin.To(q.lat, q.lon)).ToArray();
        /// <summary>Drops double points and points on a straight wall. The result is open: the last corner is not the first.</summary>
        static Vector2[] Tidy(Vector2[] p)
        {
            var o = new List<Vector2>(); foreach (var q in p) if (o.Count == 0 || (o[o.Count - 1] - q).magnitude > .25f) o.Add(q); while (o.Count > 1 && (o[0] - o[o.Count - 1]).magnitude < .25f) o.RemoveAt(o.Count - 1);
            for (int i = 0; i < o.Count && o.Count > 3; i++) { Vector2 a = o[(i + o.Count - 1) % o.Count], b = o[i], c = o[(i + 1) % o.Count], u = (b - a).normalized, v = (c - b).normalized; if (Mathf.Abs(u.x * v.y - u.y * v.x) < .03f && Vector2.Dot(u, v) > 0) o.RemoveAt(i--); } return o.Count < 3 || o.Count > 200 ? null : o.ToArray();
        }
        /// <summary>A line with a width, as an outline.</summary>
        static Vector2[] Wide(Vector2[] p, float w)
        {
            var l = new List<Vector2>(); var r = new List<Vector2>(); for (int i = 0; i < p.Length; i++) { var u = i > 0 ? (p[i] - p[i - 1]).normalized : (p[1] - p[0]).normalized; var v = i < p.Length - 1 ? (p[i + 1] - p[i]).normalized : u; var m = (u + v).sqrMagnitude < .1f ? u : (u + v).normalized; var n = new Vector2(-m.y, m.x) * (w / 2 / Mathf.Max(.5f, Vector2.Dot(m, u))); l.Add(p[i] + n); r.Add(p[i] - n); } r.Reverse(); return l.Concat(r).ToArray();
        }
        void AddHouse(Edit e)
        {
            if (!Edit.Buildings.Contains(e.kind)) throw new Exception("A building can be: " + string.Join(", ", Edit.Buildings) + "."); if (e.points.Length < 3) throw new Exception("A building needs at least three corners."); if (e.points.Length > 60) throw new Exception("A building can have 60 corners at most.");
            var p = Tidy(e.Line) ?? throw new Exception("Those corners don't make a building."); for (int i = 0; i < p.Length; i++) for (int j = i + 2; j < p.Length; j++) if ((i > 0 || j < p.Length - 1) && Cross(p[i], p[i + 1], p[j], p[(j + 1) % p.Length])) throw new Exception("The walls cross each other. Give the corners in order, going around the building.");
            float size = Area(p); if (size < 4 || size > 30000) throw new Exception($"That building covers {size:0} square metres. It has to be 4 to 30,000."); if (e.amount != 0 && (e.amount < 2 || e.amount > 60)) throw new Exception("The walls have to be 2 to 60 metres high.");
            if (e.roof != null && !Edit.Roofs.Contains(e.roof)) throw new Exception("The roof can be: " + string.Join(", ", Edit.Roofs) + "."); if (e.wall != null && !Edit.Walls.Contains(e.wall)) throw new Exception("The walls can be: " + string.Join(", ", Edit.Walls) + ".");
            if (OnPlay(p, out string what)) throw new Exception($"That building would stand on {what}."); drawn[e] = Ring(p); houses.Add(new House { Line = p, Kind = e.kind, Height = e.amount, Roof = e.roof, Wall = e.wall, Own = true });
        }
        static bool Cross(Vector2 a, Vector2 b, Vector2 c, Vector2 d) { float T(Vector2 p, Vector2 q, Vector2 r) => (q.x - p.x) * (r.y - p.y) - (q.y - p.y) * (r.x - p.x); return T(a, b, c) * T(a, b, d) < 0 && T(c, d, a) * T(c, d, b) < 0; }
        /// <summary>Would it stand on a green or a tee, or right in front of or behind a tee?</summary>
        bool OnPlay(Vector2[] p, out string what)
        {
            bool Meets(Vector2[] q) { if (q.Any(v => In(p, v)) || p.Any(v => In(q, v))) return true; for (int i = 0; i < p.Length; i++) for (int j = 1; j < q.Length; j++) if (Cross(p[i], p[(i + 1) % p.Length], q[j - 1], q[j])) return true; return false; }
            float x0 = p.Min(v => v.x) - 40, x1 = p.Max(v => v.x) + 40, y0 = p.Min(v => v.y) - 40, y1 = p.Max(v => v.y) + 40; bool Near(Vector2[] q) => q.Max(v => v.x) > x0 && q.Min(v => v.x) < x1 && q.Max(v => v.y) > y0 && q.Min(v => v.y) < y1;
            foreach (var h in holes)
            {
                if (Near(h.Green.Outline) && Meets(h.Green.Outline)) { what = "the green of hole " + h.Number; return true; }
                foreach (var t in h.Tees) { if (!Near(t.Outline)) continue; if (Meets(t.Outline)) { what = "a tee of hole " + h.Number; return true; } var u = (h.Way[1] - h.Way[0]).normalized; var s = new Vector2(-u.y, u.x) * 3; var m = t.Middle; if (Meets(new[] { m - s, m + s, m + s + u * 30, m - s + u * 30, m - s })) { what = "the line of play from a tee of hole " + h.Number; return true; } }
            } what = null; return false;
        }
        /// <summary>Leaves out what is in the way of play, and hands the rest over with a mask of the ground it covers.</summary>
        CourseFile.Building[] Settle(bool[] fairway, bool[] sea, float cell, out bool[] mask)
        {
            mask = new bool[SR * SR]; Blocked = 0; var o = new List<CourseFile.Building>(); float half = Size / 2; int P(float v) => Mathf.Clamp((int)((v + half) / cell), 0, SR - 1); foreach (var h in houses)
            {
                var m = Mean(h.Line); int i = P(m.y) * SR + P(m.x); if (!h.Own && (OnPlay(h.Line, out _) || h.Kind != "pier" && (fairway[i] || sea != null && sea[i]))) { Blocked++; continue; }
                float high = h.Height > 0 ? h.Height : h.Kind == "shed" ? 2.5f : h.Kind == "house" ? Area(h.Line) > 130 ? 5.6f : 3f : h.Kind == "clubhouse" ? 6.2f : h.Kind == "pier" ? 0 : 8.8f; o.Add(new CourseFile.Building { kind = h.Kind, outline = Flat(h.Line), height = (float)Math.Round(high, 1), roof = h.Roof, wall = h.Wall }); if (h.Kind != "pier") Raster.Fill(mask, SR, Size, new[] { Ring(h.Line) });
            } return o.ToArray();
        }
    }
}
