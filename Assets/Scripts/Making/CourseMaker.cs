using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HomeRange.Course;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>What a person can change before a course is made. Kept next to the course, so it can be changed later and made again.</summary>
    public class Draft
    {
        public string name, place, osm, loop, grass; public double lat, lon; public bool scratch; public float size; public bool mapped, typed;           // scratch = not on any map, size metres across; typed = the yardages come from a scorecard
        public List<Hole> holes = new List<Hole>(); public List<string> tees = new List<string>(); public List<Edit> edits = new List<Edit>(); public int last;        // the highest edit number used, so none is used twice
        public class Hole { public int number, par, handicap; public Dictionary<string, int> yards = new Dictionary<string, int>(); }
        public static Draft Load(string folder) { string f = Path.Combine(folder, "draft.json"); return File.Exists(f) ? JsonConvert.DeserializeObject<Draft>(File.ReadAllText(f)) : null; }
        public void Save(string folder) => File.WriteAllText(Path.Combine(folder, "draft.json"), JsonConvert.SerializeObject(this, Formatting.Indented));
    }

    /// <summary>Makes a course folder from a map, ground heights and an aerial photo. Runs on a background thread; nothing here touches the scene.</summary>
    public partial class CourseMaker
    {
        const float Yd = .9144f; const int HR = 2049, SR = 4096; static readonly float[] Crown = { 5.4f, 5.2f, 3.2f, 2.1f, 6.2f };
        static readonly string[] Names = { "rough", "fairway_light", "green", "sand", "woodland", "fringe", "path", "tee", "semi", "fairway_dark", "native", "water", "rock", "beach", "sea", "surf", "lawn", "road", "walk" };
        public class Shape { public List<Vector2[]> Rings; public Vector2 Middle; public float Size; public Vector2[] Outline => Rings[0]; }
        class Line { public Dictionary<string, float> Card; public int Number, Par, Handicap; public Vector2[] Way; public Shape Green; public List<Shape> Tees = new List<Shape>(); public Vector2? Pin; }

        readonly MapData map; public readonly Spot Origin; public readonly float Size; public Vector2[] Edge { get; private set; } public readonly List<string> Problems = new List<string>(), Loops = new List<string>();
        readonly Dictionary<string, List<Shape>> areas = new Dictionary<string, List<Shape>>(); readonly List<Vector2[]> paths = new List<Vector2[]>(); readonly List<Line> holes = new List<Line>();
        public Action<string> Say = _ => { };
        /// <summary>How far things stand up from the ground, where a survey measured that, and who measured the ground when it was not the US survey.</summary>
        public Sheet Above; public string Credit;

        // ---- Reading the map ----
        static float Area(Vector2[] p) { double s = 0; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) s += (double)p[j].x * p[i].y - (double)p[i].x * p[j].y; return (float)Math.Abs(s / 2); }
        static bool In(Vector2[] p, Vector2 q) { bool r = false; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) if (p[i].y > q.y != p[j].y > q.y && q.x < (p[j].x - p[i].x) * (q.y - p[i].y) / (p[j].y - p[i].y) + p[i].x) r = !r; return r; }
        static Vector2 Mean(Vector2[] p) { var s = Vector2.zero; int n = p[0] == p[p.Length - 1] ? p.Length - 1 : p.Length; for (int i = 0; i < n; i++) s += p[i]; return s / n; }
        static float Long(Vector2[] p) { float s = 0; for (int i = 1; i < p.Length; i++) s += Vector2.Distance(p[i - 1], p[i]); return s; }
        static Vector2 Along(Vector2[] p, float d) { for (int i = 1; i < p.Length; i++) { float l = Vector2.Distance(p[i - 1], p[i]); if (d <= l) return Vector2.Lerp(p[i - 1], p[i], l > 0 ? d / l : 0); d -= l; } return p[p.Length - 1]; }
        static float Off(Vector2[] p, Vector2 q, float upTo) { float m = 1e9f; for (float d = 0; d < upTo; d += 2) m = Mathf.Min(m, Vector2.Distance(Along(p, d), q)); return m; }

        /// <summary>Several rings as one: the line runs from ring to ring and back the same way, which leaves inside and outside as they were.</summary>
        static (double, double)[] Join(List<(double, double)[]> rings) { var o = new List<(double, double)>(rings[0]); foreach (var r in rings.Skip(1)) { o.AddRange(r); o.Add(rings[0][0]); } return o.ToArray(); }

        bool guessed;
        /// <summary>osm is the course's own id on the map ("way/123"); empty takes the course nearest to the middle.</summary>
        public CourseMaker(MapData map, double lat, double lon, string osm = null, string loop = null)
        {
            this.map = map; var rough = new Spot(lat, lon); Vector2[] Flat(Spot s, (double lat, double lon)[] p) => p.Select(q => s.To(q.lat, q.lon)).ToArray();
            var courses = map.Areas.Where(a => a.Tag("leisure") == "golf_course").ToList(); var me = courses.FirstOrDefault(a => a.Id == osm) ?? courses.OrderBy(a => { var p = Flat(rough, a.Rings[0]); return In(p, Vector2.zero) ? 0 : p.Min(v => v.magnitude); }).FirstOrDefault();
            var line = map.Lines.Where(a => a.Tag("golf") == "hole").ToList(); if (me == null) { if (line.Count == 0) throw new Exception("There is no golf course on the map here."); Problems.Add("The map has no boundary for this course, so one was drawn around its holes."); guessed = true; }
            var ring = me != null ? Join(me.Rings.OrderByDescending(r => Area(Flat(rough, r))).ToList()) : null; if (ring != null) line = line.Where(a => { var p = Flat(rough, a.Rings[0]); var e = Flat(rough, ring); return In(e, p[0]) || In(e, p[p.Length - 1]) || In(e, Along(p, Long(p) / 2)); }).ToList();
            string LoopOf(MapData.Area a) => a.Tag("golf:course:name") ?? a.Tag("golf:course") ?? a.Tag("course:name") ?? ""; Loops.AddRange(line.Select(LoopOf).Where(s => s != "").Distinct().OrderBy(s => s)); if (Loops.Count > 1) { if (!Loops.Contains(loop)) loop = Loops[0]; line = line.Where(a => LoopOf(a) == loop || LoopOf(a) == "").ToList(); } else loop = null; Loop = loop;
            if (line.Count == 0) throw new Exception("The map shows this course, but nobody has drawn its holes yet. It can be made once they are on OpenStreetMap.");
            var span = (ring ?? new (double, double)[0]).Concat(line.SelectMany(a => a.Rings[0])).ToList(); Origin = new Spot((span.Min(p => p.Item1) + span.Max(p => p.Item1)) / 2, (span.Min(p => p.Item2) + span.Max(p => p.Item2)) / 2);
            Edge = ring != null ? Flat(Origin, ring) : Around(line.SelectMany(a => Flat(Origin, a.Rings[0])).ToArray(), 45); float reach = Edge.Concat(line.SelectMany(a => Flat(Origin, a.Rings[0]))).Max(p => Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y))) + 45; if (reach > 1500) throw new Exception("This course covers more land than the app can hold (3 km across)."); Size = reach <= 512 ? 1024 : Mathf.Ceil(reach / 128) * 256;
            // Everything else that is drawn on this land. Coastlines have the land on their left and the sea on their right
            foreach (var a in map.Lines.Concat(map.Areas)) if (a.Tag("natural") == "coastline") coast.Add(Flat(Origin, a.Rings[0])); if (!coast.Any(c => c.Any(p => Mathf.Abs(p.x) < Size / 2 && Mathf.Abs(p.y) < Size / 2))) coast.Clear();
            foreach (var c in coast) if (c[0] == c[c.Length - 1] && Area(c) < 4000) Put("rock", new Shape { Rings = new List<Vector2[]> { c }, Middle = Mean(c), Size = Area(c) });      // rocks in the sea
            foreach (var a in map.Areas)
            {
                string g = a.Tag("golf")?.Split(';').Last().Trim(), n = a.Tag("natural"), l = a.Tag("landuse"), k = g == "lateral_water_hazard" && coast.Count > 0 ? null : n == "coastline" ? null : g == null && (n == "beach" || n == "sand" || n == "shingle" || n == "shoal") ? "beach" : n == "bare_rock" || n == "rock" || n == "scree" ? "rock" : g == "green" || g == "bunker" || g == "tee" || g == "fairway" ? g : g == "water_hazard" || g == "lateral_water_hazard" || n == "water" || n == "wetland" && a.Tag("wetland") != "marsh" ? "water" : n == "scrub" || n == "heath" || n == "grassland" || n == "wetland" ? "native" : n == "wood" || l == "forest" ? "wood" : null; if (k == null) continue;
                var rs = a.Rings.Select(r => Flat(Origin, r)).OrderByDescending(Area).ToList(); if (rs[0].All(p => Mathf.Abs(p.x) > Size / 2 || Mathf.Abs(p.y) > Size / 2) && Area(rs[0]) < Size * Size / 4) continue; Put(k, new Shape { Rings = rs, Middle = Mean(rs[0]), Size = Area(rs[0]) });
            }
            foreach (var a in map.Lines) if (a.Tag("golf") == "cartpath" || a.Tag("golf") == "path" || a.Tag("golf_cart") == "designated") paths.Add(Flat(Origin, a.Rings[0])); else if (a.Tag("waterway") == "stream" || a.Tag("waterway") == "river" || a.Tag("waterway") == "canal" || a.Tag("waterway") == "ditch" && a.Tag("intermittent") != "yes") if (a.Tag("tunnel") == null || a.Tag("tunnel") == "no") streams.Add((Flat(Origin, a.Rings[0]), a.Tag("waterway") == "river" ? 9 : a.Tag("waterway") == "canal" ? 6 : 1.8f));
            foreach (var a in Of("fairway").Where(f => f.Size < 650).ToList()) { areas["fairway"].Remove(a); Put("tee", a); }        // some tees are drawn as fairway
            var greens = Of("green"); var pins = map.Pins.Select(p => Origin.To(p.lat, p.lon)).ToList(); int Num(string s) => int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : 0;
            foreach (var a in line.OrderBy(a => Num(a.Tag("ref"))))
            {
                int n = Num(a.Tag("ref")); if (n < 1 || n > 36) { Problems.Add("One hole has no number on the map, so it is left out."); continue; } if (holes.Any(h => h.Number == n)) { Problems.Add($"Hole {n} is on the map twice; the first one is used."); continue; }
                var p = Flat(Origin, a.Rings[0]); var end = p[p.Length - 1]; var g = greens.OrderBy(s => In(s.Outline, end) ? 0 : 1).ThenBy(s => Vector2.Distance(s.Middle, end)).FirstOrDefault(); if (g != null && !In(g.Outline, end) && Vector2.Distance(g.Middle, end) > 40)
                { var g0 = greens.OrderBy(s => Vector2.Distance(s.Middle, p[0])).First(); if (In(g0.Outline, p[0]) || Vector2.Distance(g0.Middle, p[0]) < 25) { Array.Reverse(p); g = g0; end = p[p.Length - 1]; } else g = null; }       // drawn from green to tee
                if (g == null) { g = new Shape { Rings = new List<Vector2[]> { Enumerable.Range(0, 25).Select(i => end + new Vector2(Mathf.Cos(i * Mathf.PI / 12), Mathf.Sin(i * Mathf.PI / 12)) * (11 + 1.5f * Mathf.Sin(i * Mathf.PI / 6))).ToArray() }, Middle = end, Size = 380 }; Put("green", g); Problems.Add($"Hole {n} has no green on the map, so a plain round one was added."); }
                var h2 = new Line { Number = n, Par = Num(a.Tag("par")), Handicap = Num(a.Tag("handicap") ?? a.Tag("handicap:men")), Card = Card(a), Way = p, Green = g }; foreach (var q in pins.OrderBy(q => Vector2.Distance(q, end))) if (In(g.Outline, q)) { h2.Pin = q; break; } holes.Add(h2);
            }
            // Two holes on one green, as at St Andrews: without two flags on the map, each flag stands where its own hole ends
            foreach (var two in holes.GroupBy(h => h.Green).Where(q => q.Count() > 1)) if (two.Select(h => h.Pin).Distinct().Count() < two.Count() || two.Any(h => h.Pin == null)) foreach (var h in two) { var end = h.Way[h.Way.Length - 1]; h.Pin = In(h.Green.Outline, end) ? Within(h.Green.Outline, end, 4) : h.Green.Middle; }
            if (holes.Count == 0) throw new Exception("None of the holes on the map have numbers, so the app can't tell them apart.");
            foreach (var t in Of("tee")) { var h = holes.OrderBy(x => Off(x.Way, t.Middle, Mathf.Min(Long(x.Way) * .45f, 170))).First(); if (Off(h.Way, t.Middle, Mathf.Min(Long(h.Way) * .45f, 170)) < 70) h.Tees.Add(t); }
            for (int i = 0; i < holes.Count; i++) { var h = holes[i]; if (h.Tees.Count == 0) { Problems.Add($"Hole {h.Number} has no tee on the map, so one was added where the hole starts."); var u = (h.Way[1] - h.Way[0]).normalized; var v = new Vector2(-u.y, u.x); var c = h.Way[0]; var s = new Shape { Rings = new List<Vector2[]> { new[] { c - u * 6 - v * 4, c + u * 6 - v * 4, c + u * 6 + v * 4, c - u * 6 + v * 4, c - u * 6 - v * 4 } }, Middle = c, Size = 96 }; h.Tees.Add(s); Put("tee", s); } }
            int top = holes.Max(h => h.Number); for (int n = 1; n <= top; n++) if (!holes.Any(h => h.Number == n)) Problems.Add($"Hole {n} is not on the map, so it is left out."); if (Of("fairway").Count == 0) Problems.Add("The map has no fairways here, so they were drawn along each hole."); if (Of("bunker").Count == 0) Problems.Add("The map has no bunkers here.");
        }
        readonly List<Vector2[]> coast = new List<Vector2[]>(); public bool Coast => coast.Count > 0 || Of("sea").Count > 0;
        public string Loop { get; private set; } readonly List<(Vector2[] line, float width)> streams = new List<(Vector2[], float)>();
        List<Shape> Of(string k) => areas.TryGetValue(k, out var l) ? l : areas[k] = new List<Shape>(); void Put(string k, Shape s) => Of(k).Add(s);
        static Vector2[] Around(Vector2[] p, float room)
        {
            var big = p.SelectMany(q => Enumerable.Range(0, 12).Select(i => q + room * new Vector2(Mathf.Cos(i * Mathf.PI / 6), Mathf.Sin(i * Mathf.PI / 6)))).OrderBy(q => q.x).ThenBy(q => q.y).ToList(); float Turn(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            List<Vector2> Half(IEnumerable<Vector2> s) { var h = new List<Vector2>(); foreach (var q in s) { while (h.Count > 1 && Turn(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); } h.RemoveAt(h.Count - 1); return h; } var o = Half(big).Concat(Half(Enumerable.Reverse(big))).ToList(); o.Add(o[0]); return o.ToArray();
        }
        Vector2 Pin(Line h) => h.Pin ?? h.Green.Middle; static IEnumerable<Vector2> Corners(Line h) => h.Way.Skip(1).Take(h.Way.Length - 2);
        /// <summary>Yards from a spot to the pin, around the corners that are still ahead.</summary>
        float Yards(Line h, Vector2 a) { var u = (h.Way[1] - h.Way[0]).normalized; float s = 0; var at = a; foreach (var w in Corners(h)) if (Vector2.Dot(w - a, u) > 5) { s += Vector2.Distance(at, w); at = w; } return (s + Vector2.Distance(at, Pin(h))) / Yd; }

        /// <summary>Yardages that somebody already put on the map, such as dist:blue = 444 yd.</summary>
        static Dictionary<string, float> Card(MapData.Area a)
        {
            var o = new Dictionary<string, float>(); foreach (var t in a.Tags) { if (!t.Key.StartsWith("dist:")) continue; string v = t.Value.Trim().ToLowerInvariant(), num = new string(v.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()), name = t.Key.Substring(5).Replace('_', ' ').Trim(); if (name == "" || name.Length > 14 || !float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float d)) continue; string unit = v.Substring(num.Length).Trim(); if (unit.StartsWith("m")) d /= Yd; else if (!unit.StartsWith("y")) continue; o[char.ToUpperInvariant(name[0]) + name.Substring(1)] = d; } return o;
        }
        /// <summary>A first scorecard, measured from the map. A person can replace it with the real one.</summary>
        public Draft Suggest(string name, string place, string osm)
        {
            var d = new Draft { name = name, place = place, osm = osm, loop = Loop, lat = Origin.Lat, lon = Origin.Lon }; if (Scratch) { d.scratch = true; d.size = Size; Sync(d); return d; } int most = holes.Max(h => h.Tees.Count); d.tees = most >= 3 ? new List<string> { "Back", "Middle", "Front" } : most == 2 ? new List<string> { "Back", "Front" } : new List<string> { "Tees" };
            foreach (var h in holes)
            {
                var y = h.Tees.Select(t => Mathf.RoundToInt(Yards(h, t.Middle))).OrderByDescending(v => v).ToList(); var o = new Draft.Hole { number = h.Number, par = h.Par >= 3 && h.Par <= 6 ? h.Par : y[0] < 245 ? 3 : y[0] < 475 ? 4 : 5, handicap = h.Handicap }; for (int i = 0; i < d.tees.Count; i++) o.yards[d.tees[i]] = y[d.tees.Count == 1 ? 0 : Mathf.RoundToInt((y.Count - 1) * i / (d.tees.Count - 1f))]; d.holes.Add(o);
            }
            var sets = holes[0].Card.Keys.Where(k => holes.All(h => h.Card.TryGetValue(k, out float v) && v >= 40 && v <= 800)).OrderByDescending(k => holes.Sum(h => h.Card[k])).Take(5).ToList(); if (sets.Count > 0) { d.tees = sets; d.typed = d.mapped = true; for (int i = 0; i < holes.Count; i++) d.holes[i].yards = sets.ToDictionary(k => k, k => Mathf.RoundToInt(holes[i].Card[k])); }
            if (holes.Any(h => h.Par == 0)) Problems.Add("Some pars are not on the map. They were guessed from the length: please check them."); return d;
        }

        /// <summary>Points for drawing the course on a page: outline, areas and hole lines in metres.</summary>
        public IEnumerable<(string kind, Vector2[] line, int number)> Sketch() { foreach (var c in coast) yield return ("coast", c, 0); foreach (var k in plan == null ? new[] { "beach", "rock", "water", "native", "fairway", "tee", "green", "bunker" } : new[] { "sea", "wood", "lawn", "path", "stream", "beach", "rock", "water", "native", "fairway", "tee", "green", "bunker" }) foreach (var s in Of(k)) yield return (k, s.Outline, 0); foreach (var h in houses) yield return (h.Kind == "pier" ? "pier" : "building", Ring(h.Line), 0); foreach (var h in holes) yield return ("hole", h.Way, h.Number); }

        public IEnumerable<(int number, Vector2[] way, List<Vector2> tees, Vector2 pin, Vector2 green)> Holes() => holes.Select(h => (h.Number, h.Way, h.Tees.Select(t => t.Middle).ToList(), Pin(h), h.Green.Middle));

        // ---- Making the folder ----
        Vector2 Within(Vector2[] p, Vector2 q, float gap = 1.5f)         // the nearest place to q that is properly on the tee
        {
            var g = new List<(Vector2 at, float room)>(); float x0 = p.Min(v => v.x), x1 = p.Max(v => v.x), y0 = p.Min(v => v.y), y1 = p.Max(v => v.y), step = Mathf.Max(.5f, (x1 - x0) * (y1 - y0) > 4000 ? 1.5f : .5f);
            for (float x = x0; x <= x1; x += step) for (float y = y0; y <= y1; y += step) { var a = new Vector2(x, y); if (!In(p, a)) continue; float r = gap; for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) { var d = p[i] - p[j]; r = Mathf.Min(r, (a - p[j] - d * Mathf.Clamp01(Vector2.Dot(a - p[j], d) / Mathf.Max(d.sqrMagnitude, 1e-6f))).magnitude); } g.Add((a, r)); }
            if (g.Count == 0) return Mean(p); float m = g.Max(v => v.room); return g.Where(v => v.room >= m - .01f).OrderBy(v => (v.at - q).sqrMagnitude).First().at;
        }
        bool[] Mask(string kind) { var m = new bool[SR * SR]; foreach (var s in Of(kind)) Raster.Fill(m, SR, Size, s.Rings); return m; }
        static float[][] Flat(IEnumerable<Vector2> p, int digits = 2) => p.Select(v => new[] { (float)Math.Round(v.x, digits), (float)Math.Round(v.y, digits) }).ToArray();

        /// <summary>relief = how a designer changed the ground. A course from scratch has no ground height or photo of its own.</summary>
        public void Make(Draft d, Sheet ground, Sheet photo, string folder, float[] relief = null)
        { Rename(d);
            var rng = new System.Random(5); float half = Size / 2, cell = Size / SR, hc = Size / (HR - 1); Directory.CreateDirectory(folder);
            int Px(float v) => Mathf.Clamp((int)((v + half) / cell), 0, SR - 1);
            // Areas
            Say("Drawing fairways, greens and bunkers"); var on = Cover(d); bool[] fw = on.Fairway, green = on.Green, sand = on.Sand, tee = on.Tee, wild = on.Wild, wood = on.Wood, water = on.Water, path = on.Path, inside = on.Inside, lawn = on.Lawn, beach = on.Beach, rock = on.Rock, sea = on.Sea; var toSea = on.ToSea;
            var mown = new bool[SR * SR]; for (int i = 0; i < mown.Length; i++) { if (green[i] || tee[i] || sand[i]) water[i] = false; mown[i] = fw[i] || green[i] || tee[i]; if (sea != null && sea[i]) { if (mown[i] || sand[i]) sea[i] = false; else water[i] = true; } }
            var toGreen = Raster.Distance(green, SR, cell); var toIn = Raster.Distance(inside, SR, cell); var toMown = Raster.Distance(mown, SR, cell); var toWater = Raster.Distance(water, SR, cell);
            carts.RemoveAll(c => c == null); Follow(); if (paths.Count > 0) { carts.Clear(); carts.AddRange(paths); } carts.AddRange(edits.Where(e => e.what == "path" && e.kind == "path").Select(e => e.Line)); bool Open(Vector2 v) { int i = Px(v.y) * SR + Px(v.x); return !green[i] && !tee[i] && !sand[i] && !water[i] && toMown[i] > .6f; } bool Away(Vector2 v) { int i = Px(v.y) * SR + Px(v.x); return !green[i] && !tee[i] && !sand[i] && !(water[i] && !on.Stream[i]); }
            var town = Settle(fw, sea, cell, out var under); var toHouse = town.Length > 0 ? Raster.Distance(under, SR, cell) : null; bool By(int i, float d) => toHouse != null && toHouse[i] < d;
            // Heights
            Say("Shaping the ground"); var H = new float[HR * HR]; if (!Scratch) {
            Heal(ground); var gb = Raster.Blur(ground.Height, ground.W, ground.H, .6f); Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { var (la, lo) = Origin.From(x * hc - half, z * hc - half); var (u, v) = ground.Cell(la, lo); H[z * HR + x] = Raster.At(gb, ground.W, ground.H, u, v); } });
            float On(float[] a, int x, int z) => Raster.At(a, SR, SR, x * hc / cell - .5f, z * hc / cell - .5f); var calm = Raster.Blur(H, HR, HR, 1.5f / hc); var hill = new float[9 * 9]; for (int i = 0; i < 81; i++) hill[i] = (float)rng.NextDouble(); hill = Raster.Blur(hill, 9, 9, .7f); var mine = new List<float>(); for (int z = 0; z < HR; z += 8) for (int x = 0; x < HR; x += 8) if (On(toIn, x, z) == 0) mine.Add(H[z * HR + x]); mine.Sort(); float mid0 = mine[mine.Count / 2]; bool real = Coast || Surrounded || mine[mine.Count * 98 / 100] - mine[mine.Count / 50] > 15; var broad = real ? Surrounded ? calm : Raster.Blur(H, HR, HR, 5 / hc) : null;
            Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { int i = z * HR + x; float s = Mathf.Clamp01(1 - On(toGreen, x, z) / 3); H[i] = Mathf.Lerp(H[i], calm[i], s); float f = Mathf.Clamp01((On(toIn, x, z) - 6) / 50); if (real) { if (toSea != null) f *= Mathf.Clamp01((On(toSea, x, z) - 60) / 60); H[i] = Mathf.Lerp(H[i], broad[i], f); continue; } H[i] = Mathf.Lerp(H[i], mid0 + f * (1.5f + 5 * Raster.At(hill, 9, 9, x * 8f / (HR - 1), z * 8f / (HR - 1))), f); } });
            // Pot bunkers are only a few metres wide and steep. The Scottish heights are fine enough to show it, so their floors are not smoothed away
            if (Above != null) { var bank = new bool[SR * SR]; for (int i = 0; i < bank.Length; i++) bank[i] = !sand[i]; var into = Raster.Distance(bank, SR, cell); Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { float wx = x * hc - half, wz = z * hc - half; if (!sand[Px(wz) * SR + Px(wx)]) continue; float least = float.MaxValue; for (int b = -1; b < 2; b++) for (int a = -1; a < 2; a++) { float px = wx + a * hc * .5f, pz = wz + b * hc * .5f; if (!sand[Px(pz) * SR + Px(px)]) continue; var (la, lo) = Origin.From(px, pz); var (u, v) = ground.Cell(la, lo); least = Mathf.Min(least, Raster.At(ground.Height, ground.W, ground.H, u, v)); } int at = z * HR + x; H[at] = Mathf.Lerp(H[at], Mathf.Min(H[at], least), Mathf.SmoothStep(0, 1, into[Px(wz) * SR + Px(wx)] / 1.2f)); } }); }
            } var plain = relief != null || edits.Any(e => e.what == "ground") ? (float[])H.Clone() : null; if (relief != null) for (int i = 0; i < H.Length; i++) H[i] += relief[i]; Shape2(H, hc); if (plain != null) { for (int i = 0; i < H.Length; i++) plain[i] = H[i] - plain[i]; Layout.SaveShaped(folder, plain); } if (Surrounded) { Driveways(v => { int i = Px(v.y) * SR + Px(v.x); return !inside[i] && toMown[i] > 4 && !water[i]; }); Overpasses(H, hc); } Grade(H, hc, Open); Dig(H, hc, cell); Ponds(H, water, toWater, hc, cell); bool[] crag = Coast ? Shore(H, sea, rock, toSea, toMown, hc, cell) : null; if (crag != null) for (int i = 0; i < crag.Length; i++) if (crag[i]) water[i] = false;
            var spans = Spans(H, hc, water, sea, path); BridgeCount = spans.Count; foreach (var s in streets.Where(s => s.Bridge)) spans.Add(new CourseFile.Bridge { kind = "concrete", width = s.W + .8f, line = Flat(s.P), up = s.Up.Select(v => (float)Math.Round(v, 2)).ToArray() });
            float low = H.Min() - 1, range = Mathf.Ceil(H.Max() - low + 1); var raw = new byte[HR * HR * 2]; for (int i = 0; i < H.Length; i++) { int v = Mathf.RoundToInt((H[i] - low) / range * 65535); raw[i * 2] = (byte)v; raw[i * 2 + 1] = (byte)(v >> 8); } File.WriteAllBytes(Path.Combine(folder, "height.r16"), raw);
            // Holes and tees
            var outHoles = new List<CourseFile.Hole>();
            foreach (var h in holes)
            {
                var x = d.holes.First(q => q.number == h.Number); var pin = Pin(h); var u = (h.Way[1] - h.Way[0]).normalized; string first = d.tees[0]; var at = new Dictionary<string, float[]>(); var card = new Dictionary<string, int>();
                foreach (string s in d.tees)
                {
                    int want = x.yards.TryGetValue(s, out int y) ? y : 0; bool lead = s == first && d.typed; var aim = lead ? h.Way[0] - u * 6 : Along(h.Way, Mathf.Max(0, (x.yards.TryGetValue(first, out int y0) ? y0 : want) - want) * Yd); if (!d.typed) aim = h.Tees.OrderBy(t => Mathf.Abs(Yards(h, t.Middle) - want)).First().Middle;
                    var best = put.TryGetValue(h.Number, out var mine) && mine.TryGetValue(s, out var own) ? own : h.Tees.Select(t => Within(t.Outline, aim)).OrderBy(v => lead ? Vector2.Distance(v, aim) : Mathf.Abs(Yards(h, v) - want)).First();
                    // The hole's line on the map can start at a tee in front of the back one: then the tee that fits the scorecard clearly better is taken
                    if (lead && (mine == null || !mine.ContainsKey(s)) && want - Yards(h, best) > 15) { var other = h.Tees.Select(t => Within(t.Outline, aim)).OrderBy(v => Mathf.Abs(Yards(h, v) - want)).First(); if (Mathf.Abs(Yards(h, other) - want) < Mathf.Abs(Yards(h, best) - want) - 10) best = other; }
                    at[s] = Flat(new[] { best })[0]; card[s] = d.typed ? want : Mathf.RoundToInt(Yards(h, best));
                }
                outHoles.Add(new CourseFile.Hole { number = h.Number, par = x.par, handicap = x.handicap, pin = Flat(new[] { pin })[0], way = Flat(Corners(h)), green = Flat(h.Green.Outline), tees = at, card = card });
            }
            // Mowing stripes follow each hole
            Say("Mowing"); var light = new bool[SR * SR]; var legs = holes.SelectMany(h => Enumerable.Range(1, h.Way.Length - 1).Select(i => (a: h.Way[i - 1], b: h.Way[i]))).Where(l => l.a != l.b).Select(l => (l.a, v: (l.b - l.a).normalized, l: Vector2.Distance(l.a, l.b))).ToArray();
            Parallel.For(0, SR, z => { for (int x = 0; x < SR; x++) { int i = z * SR + x; if (!fw[i]) continue; var p = new Vector2((x + .5f) * cell - half, (z + .5f) * cell - half); float near = float.MaxValue, across = 0; foreach (var g in legs) { var q = p - g.a; float t = Mathf.Clamp(Vector2.Dot(q, g.v), 0, g.l), e = (q - g.v * t).sqrMagnitude; if (e < near) { near = e; across = -q.x * g.v.y + q.y * g.v.x; } } light[i] = (Mathf.FloorToInt(across / 6.5f) & 1) == 0; } });
            // Roads, and what lies around the houses: yards and lawns, and woods only where trees really stand close
            var seen = photo != null ? FindTrees(photo) : Above != null ? Standing(under) : null; bool[] hard = null, slab = null, thick = null, yard = null; float[] toHard = null; if (Surrounded)
            {
                hard = new bool[SR * SR]; slab = new bool[SR * SR]; yard = new bool[SR * SR]; foreach (var s in streets) if (!s.Bridge && s.Kind != "crossing") foreach (var r in Runs(s.P, Away)) Strip(s.Paved ? hard : slab, r, Mathf.Max(.9f, s.W - .5f)); foreach (var (_, r) in lots) Raster.Fill(hard, SR, Size, new[] { Ring(r) }); foreach (var r in homes) Raster.Fill(yard, SR, Size, new[] { Ring(r) });
                for (int i = 0; i < hard.Length; i++) { if (hard[i]) slab[i] = false; if ((hard[i] || slab[i]) && on.Stream[i]) water[i] = false; } var both = new bool[SR * SR]; for (int i = 0; i < both.Length; i++) both[i] = hard[i] || slab[i]; toHard = Raster.Distance(both, SR, cell); if (seen != null) thick = Thick(seen);
            } bool Woods(int i) => (wood[i] || thick != null && thick[i]) && !By(i, 6) && toHard[i] > 2.5f;
            var R = new byte[SR * SR]; Parallel.For(0, R.Length, i => R[i] = sand[i] ? (byte)3 : green[i] ? (byte)2 : tee[i] ? (byte)7 : sea != null && sea[i] ? (byte)14 : water[i] ? (byte)11 : hard != null && hard[i] ? (byte)17 : slab != null && slab[i] ? (byte)18 : toGreen[i] < 1.6f ? (byte)5 : fw[i] ? light[i] ? (byte)1 : (byte)9 : path[i] ? (byte)6 : crag != null && crag[i] || rock[i] ? (byte)12 : beach[i] ? (byte)13 : lawn[i] ? (byte)16 : !inside[i] && toSea != null && toSea[i] < 45 && !(Surrounded && By(i, 12)) ? (byte)10 : !inside[i] && Surrounded ? Woods(i) ? (byte)4 : yard[i] || By(i, 40) ? (byte)16 : (byte)0 : !inside[i] ? toIn[i] > 5 && !By(i, 12) ? (byte)4 : (byte)0 : toMown[i] < 4 ? (byte)8 : wild[i] ? (byte)10 : wood[i] && !By(i, 3) ? (byte)4 : (byte)0);
            if (Coast) Surf(R, H, toSea, hc, cell);
            var flip = new byte[R.Length]; for (int z = 0; z < SR; z++) Buffer.BlockCopy(R, z * SR, flip, (SR - 1 - z) * SR, SR); File.WriteAllBytes(Path.Combine(folder, "surface.png"), ImageConversion.EncodeArrayToPNG(flip, UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm, SR, SR));
            // Trees
            Say("Planting trees"); var trees = Plant(seen, toHard, outHoles, R, toIn, toMown, sand, water, wood, inside, toSea, rng, Px, By, H, hc);
            // Pictures for the phone and the pin editor: the photo, and a drawn map
            Say("Drawing the maps"); Vector2 lo2 = new Vector2(Edge.Min(p => p.x), Edge.Min(p => p.y)) - Vector2.one * 45, hi2 = new Vector2(Edge.Max(p => p.x), Edge.Max(p => p.y)) + Vector2.one * 45; if (Scratch) { lo2 = Vector2.one * -half; hi2 = -lo2; } float K = Mathf.Min(3, 4000 / Mathf.Max(hi2.x - lo2.x, hi2.y - lo2.y)); int W = (int)((hi2.x - lo2.x) * K), T = (int)((hi2.y - lo2.y) * K); var pic = new byte[W * T * 3]; var drawn = new byte[W * T * 3];
            var pal = new[] { 84, 116, 62, 124, 180, 88, 168, 222, 128, 232, 214, 160, 58, 76, 46, 112, 166, 84, 176, 176, 172, 130, 192, 110, 98, 134, 68, 112, 168, 80, 168, 152, 92, 88, 140, 176, 134, 126, 112, 226, 208, 164, 46, 98, 138, 168, 196, 208, 108, 156, 80, 98, 100, 104, 188, 186, 180 };
            Parallel.For(0, T, y => { for (int x = 0; x < W; x++) { float wx = lo2.x + (x + .5f) / K, wz = lo2.y + (y + .5f) / K; int o = (y * W + x) * 3; if (photo != null) { var (la, lg) = Origin.From(wx, wz); var c = See(photo, la, lg); pic[o] = c.r; pic[o + 1] = c.g; pic[o + 2] = c.b; } int hx = Mathf.Clamp((int)((wx + half) / hc), 1, HR - 2), hz = Mathf.Clamp((int)((wz + half) / hc), 1, HR - 2); float sh = Mathf.Clamp(1 + (H[hz * HR + hx + 1] - H[hz * HR + hx - 1] - H[(hz + 1) * HR + hx] + H[(hz - 1) * HR + hx]) / hc * .5f, .75f, 1.25f); int k = R[Px(wz) * SR + Px(wx)] * 3; for (int j = 0; j < 3; j++) drawn[o + j] = (byte)Mathf.Clamp(pal[k + j] * sh, 0, 255); } });
            void Disc(float cx, float cy, float r, int a, int b, int c) { for (int y = Mathf.Max(0, (int)(cy - r)); y <= Mathf.Min(T - 1, (int)(cy + r)); y++) for (int x = Mathf.Max(0, (int)(cx - r)); x <= Mathf.Min(W - 1, (int)(cx + r)); x++) if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) { int o = (y * W + x) * 3; drawn[o] = (byte)a; drawn[o + 1] = (byte)b; drawn[o + 2] = (byte)c; } }
            foreach (var b in town) { bool pier = b.kind == "pier"; float x0 = b.outline.Min(p => p[0]), x1 = b.outline.Max(p => p[0]), y0 = b.outline.Min(p => p[1]), y1 = b.outline.Max(p => p[1]); for (int y = Mathf.Max(0, (int)((y0 - lo2.y) * K)); y <= Mathf.Min(T - 1, (int)((y1 - lo2.y) * K) + 1); y++) for (int x = Mathf.Max(0, (int)((x0 - lo2.x) * K)); x <= Mathf.Min(W - 1, (int)((x1 - lo2.x) * K) + 1); x++) if (CourseShot.Inside(b.outline, lo2.x + (x + .5f) / K, lo2.y + (y + .5f) / K)) { int o = (y * W + x) * 3; drawn[o] = (byte)(pier ? 150 : 206); drawn[o + 1] = (byte)(pier ? 122 : 196); drawn[o + 2] = (byte)(pier ? 92 : 186); } }
            foreach (var b in spans) for (int q = 1; q < b.line.Length; q++) for (float t = 0; t <= 1; t += .05f) { var v = Vector2.Lerp(V(b.line[q - 1]), V(b.line[q]), t); bool w = b.kind == "wood"; Disc((v.x - lo2.x) * K, (v.y - lo2.y) * K, b.width / 2 * K, w ? 150 : 112, w ? 122 : 114, w ? 92 : 118); }
            foreach (var t in trees) { float r = t[3] * Crown[(int)t[0]] * K, x = (t[1] - lo2.x) * K, y = (t[2] - lo2.y) * K; Disc(x + 3, y - 3, r, 50, 72, 38); if (t[0] == 2 || t[0] == 4) Disc(x, y, r, 34, 74, 48); else Disc(x, y, r, 46, 92, 44); }
            if (photo == null) pic = drawn; File.WriteAllBytes(Path.Combine(folder, "photo.jpg"), ImageConversion.EncodeArrayToJPG(pic, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)W, (uint)T, 0, 80)); File.WriteAllBytes(Path.Combine(folder, "map.jpg"), ImageConversion.EncodeArrayToJPG(drawn, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8_SRGB, (uint)W, (uint)T, 0, 82));
            var file = new CourseFile { format = 2, name = d.name, place = d.place, grass = d.grass, coast = Coast, credit = Scratch ? "Your own design." : Credit != null ? "Map data © OpenStreetMap contributors. " + Credit : "Map data © OpenStreetMap contributors. Ground height and photo: US Geological Survey.", kind = "course", boundaryFrom = Scratch ? "own" : guessed ? "holes" : "map", size = Size, low = low, heightRange = range, heightResolution = HR, tee = new[] { half, half }, surfaces = Names, treeKinds = new[] { "broadleaf_a", "broadleaf_b", "conifer", "shrub", "cypress" }, crown = Crown, teeSets = d.tees.ToArray(), boundary = Flat(Edge, 1), holes = outHoles.ToArray(), objects = new CourseFile.Item[0], trees = trees.ToArray(), buildings = town, roads = Paving(Away), lots = lots.Select(l => new CourseFile.Lot { kind = l.kind, outline = Flat(l.ring) }).ToArray(), bridges = spans.ToArray(), picture = new[] { lo2.x, lo2.y, lo2.x + W / K, lo2.y + T / K } };
            File.WriteAllText(Path.Combine(folder, "course.json"), JsonConvert.SerializeObject(file)); d.Save(folder); Say("Done");      // course.json last: a folder without it is not a course yet
        }

        /// <summary>Fills gaps in the height data from the ground beside them.</summary>
        static void Heal(Sheet g)
        {
            bool Bad(float v) => float.IsNaN(v) || v < -500 || v > 9000; int bad = g.Height.Count(Bad); if (bad == 0) return; if (bad > g.Height.Length * .4f) throw new Exception("There is no detailed ground height for this place. The open surveys do not cover it.");
            var a = g.Height; int w = g.W, h = g.H; for (int i = 0; i < a.Length; i++) if (Bad(a[i])) a[i] = float.NaN;
            for (int pass = 0; pass < w + h && bad > 0; pass++) { var b = (float[])a.Clone(); bad = 0; for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { int i = y * w + x; if (!float.IsNaN(a[i])) continue; float s = 0; int n = 0; void Add(int k, bool ok) { if (ok && !float.IsNaN(a[k])) { s += a[k]; n++; } } Add(i - 1, x > 0); Add(i + 1, x < w - 1); Add(i - w, y > 0); Add(i + w, y < h - 1); if (n > 0) b[i] = s / n; else bad++; } a = b; } g.Height = a;
        }
        /// <summary>Water lies flat: each pond takes the height of its lowest bank. Streams follow the ground.</summary>
        void Ponds(float[] H, bool[] water, float[] toWater, float hc, float cell)
        {
            float half = Size / 2; foreach (var s in Of("water"))
            {
                if (s.Size < 40) continue; int I(float v) => Mathf.Clamp(Mathf.RoundToInt((v + half) / hc), 0, HR - 1); var o = s.Outline; var bank = new List<float>(); float l = Long(o); for (float t = 0; t < l; t += 2) { var p = Along(o, t); bank.Add(H[I(p.y) * HR + I(p.x)]); } bank.Sort(); float level = bank[bank.Count / 12] - .15f;
                if (bank[bank.Count * 9 / 10] - level > 6 && s.Size > 20000) continue;         // a river that runs downhill stays as it is
                for (int z = I(o.Min(p => p.y)) ; z <= I(o.Max(p => p.y)); z++) for (int x = I(o.Min(p => p.x)); x <= I(o.Max(p => p.x)); x++) { var q = new Vector2(x * hc - half, z * hc - half); bool wet = false; foreach (var r in s.Rings) if (In(r, q)) wet = !wet; if (wet) H[z * HR + x] = level; }
            }
        }
        /// <summary>The sea lies flat, rocks stand out of it, and steep or bare ground by the water is stone or beach. Returns the stone.</summary>
        bool[] Shore(float[] H, bool[] sea, bool[] rock, float[] toSea, float[] toMown, float hc, float cell)
        {
            float On(float[] a, int x, int z) => Raster.At(a, SR, SR, x * hc / cell - .5f, z * hc / cell - .5f); int S(int v) => Mathf.Clamp((int)(v * hc / cell), 0, SR - 1);
            var open = new List<float>(); for (int z = 0; z < HR; z += 4) for (int x = 0; x < HR; x += 4) if (sea[S(z) * SR + S(x)]) open.Add(H[z * HR + x]); open.Sort(); float level = open.Count > 0 ? open[open.Count / 2] : 0; Level = level;
            var was = (float[])H.Clone(); var steep = new float[HR * HR]; Parallel.For(1, HR - 1, z => { for (int x = 1; x < HR - 1; x++) { int i = z * HR + x; steep[i] = new Vector2(was[i + 1] - was[i - 1], was[i + HR] - was[i - HR]).magnitude / (2 * hc); } });
            float Rough(float x, float z) => (Mathf.PerlinNoise(x * .21f + 50, z * .21f + 50) - .5f) * 1.5f + (Mathf.PerlinNoise(x * .55f + 90, z * .55f + 10) - .5f) * .8f; var stone = new bool[HR * HR];
            Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { int i = z * HR + x; bool wet = sea[S(z) * SR + S(x)]; if (wet) { if (was[i] > level + .7f) { stone[i] = true; H[i] = was[i] + Rough(x * hc, z * hc) * .6f; } else H[i] = level; continue; } float d = On(toSea, x, z); if (rock[S(z) * SR + S(x)] && was[i] < level + 1) { stone[i] = true; H[i] = level + Mathf.Min(d * .55f, 3.2f) + Rough(x * hc * 2, z * hc * 2) * .7f; continue; } if (d > 110 || On(toMown, x, z) < 2) { H[i] = Mathf.Max(H[i], level + .15f); continue; } stone[i] = steep[i] > .62f || was[i] < level + 3.5f && steep[i] > .22f && d < 40; if (stone[i]) H[i] += Rough(x * hc, z * hc) * Mathf.Clamp01(steep[i]); H[i] = Mathf.Max(H[i], level + .1f + Mathf.Min(d, 10) * .02f); } });
            var o = new bool[SR * SR]; Parallel.For(0, SR, z => { for (int x = 0; x < SR; x++) { int i = z * SR + x; int hx = Mathf.Clamp(Mathf.RoundToInt((x + .5f) * cell / hc), 0, HR - 1), hz = Mathf.Clamp(Mathf.RoundToInt((z + .5f) * cell / hc), 0, HR - 1); o[i] = stone[hz * HR + hx]; if (o[i]) sea[i] = false; } }); return o;
        }
        /// <summary>Height of the sea in the height data.</summary>
        public float Level { get; private set; }
        /// <summary>Low bare ground at the water's edge is beach, but low links land behind the dunes is not, and waves break where the sea meets the land.</summary>
        void Surf(byte[] R, float[] H, float[] toSea, float hc, float cell)
        {
            var land = new bool[SR * SR]; for (int i = 0; i < land.Length; i++) land[i] = R[i] != 14; var d = Raster.Distance(land, SR, cell); int edge = Mathf.CeilToInt(8 / cell); var low = Level + 2.6f;
            Parallel.For(0, SR, z => { for (int x = 0; x < SR; x++) { int i = z * SR + x; if (R[i] == 14) { if (d[i] < 7 && x > edge && z > edge && x < SR - edge && z < SR - edge) R[i] = 15; } else if (!Scratch && toSea[i] < 60 && (R[i] == 10 || R[i] == 0 || R[i] == 4) && Raster.At(H, HR, HR, (x + .5f) * cell / hc, (z + .5f) * cell / hc) < low) R[i] = 13; } });
        }
        static Color32 See(Sheet p, double lat, double lon)
        {
            var (u, v) = p.Cell(lat, lon); if (u < -.5f || v < -.5f || u > p.W - .5f || v > p.H - .5f) return new Color32(0, 0, 0, 255); u = Mathf.Clamp(u, 0, p.W - 1.001f); v = Mathf.Clamp(v, 0, p.H - 1.001f); int x = (int)u, y = (int)v, i = y * p.W + x; return Color32.Lerp(Color32.Lerp(p.Photo[i], p.Photo[i + 1], u - x), Color32.Lerp(p.Photo[i + p.W], p.Photo[i + p.W + 1], u - x), v - y);
        }

        // ---- Trees, from the photo ----
        List<float[]> Plant(List<(float x, float z, float r, float blue)> photo, float[] toHard, List<CourseFile.Hole> file, byte[] R, float[] toIn, float[] toMown, bool[] sand, bool[] water, bool[] wood, bool[] inside, float[] toSea, System.Random rng, Func<float, int> px, Func<int, float, bool> by, float[] H, float hc)
        {
            var list = new List<float[]>(); var grid = new Dictionary<(int, int), List<float[]>>(); float half = Size / 2;
            void Add(int k, float x, float z, float s, double turn) { var t = new[] { k, (float)Math.Round(x, 2), (float)Math.Round(z, 2), (float)Math.Round(s, 3), (float)Math.Round(turn * 360, 1) }; list.Add(t); var c = ((int)Mathf.Floor(x / 10), (int)Mathf.Floor(z / 10)); if (!grid.TryGetValue(c, out var l)) grid[c] = l = new List<float[]>(); l.Add(t); }
            bool Room(float x, float z, float gap) { int cx = (int)Mathf.Floor(x / 10), cz = (int)Mathf.Floor(z / 10); for (int i = -1; i < 2; i++) for (int j = -1; j < 2; j++) if (grid.TryGetValue((cx + i, cz + j), out var l)) foreach (var t in l) if ((t[1] - x) * (t[1] - x) + (t[2] - z) * (t[2] - z) < gap * gap) return false; return true; }
            bool Clear(float x, float z, float r)          // nothing may stand on a tee or right in front of it, and the camera needs room behind it
            {
                foreach (var h in file) foreach (var t in h.tees.Values) { var a = new Vector2(t[0], t[1]); var to = h.way.Length > 0 ? new Vector2(h.way[0][0], h.way[0][1]) : new Vector2(h.pin[0], h.pin[1]); to = (to - a).normalized; var d = new Vector2(x, z) - a; float f = Vector2.Dot(d, to), side = Mathf.Abs(d.x * to.y - d.y * to.x); if (d.magnitude < r + 2.5f || f > 0 && f < 45 && side < r * .6f + 2 || f > -13 && f <= 0 && side < r + 2.5f) return false; } return true;
            }
            bool west = Origin.Lon < -114;        // pines, firs and cypress rather than autumn leaves
            if (photo != null) foreach (var (x, z, r, blue) in photo) { double d1 = rng.NextDouble(), d2 = rng.NextDouble(), d3 = rng.NextDouble(); int i = px(z) * SR + px(x); if (toMown[i] < .5f || toHard != null && toHard[i] < .8f || sand[i] || water[i] || R[i] >= 12 && R[i] != 16 || Coast && toSea[i] < 30 || by(i, Mathf.Min(3, r * .6f)) || !Clear(x, z, r)) continue; int k = blue < -50 ? 3 : west ? d1 < .7 ? 2 : 0 : r < 4.2f && blue > -2 && d1 < .6 ? 2 : d2 < .45 ? 1 : 0; Add(k, x, z, Mathf.Clamp(r / Crown[k], .5f, 1.6f), d3); }
            bool far(float d, double dice) => d > 110 && dice < Mathf.Min(.93f, (d - 60) / 250); Found = list.Count(t => inside[px(t[2]) * SR + px(t[1])]); int tries = Above != null ? 0 : (int)(14000 * (Size / 1024) * (Size / 1024));       // where heights show every plant, none is made up
            // Woods on the map are filled in, and what lies beyond the fence is only a backdrop
            for (int n = 0; n < tries; n++) { float x = (float)rng.NextDouble() * (Size - 12) - half + 6, z = (float)rng.NextDouble() * (Size - 12) - half + 6; double d1 = rng.NextDouble(), d2 = rng.NextDouble(), d3 = rng.NextDouble(), d4 = rng.NextDouble(), d5 = rng.NextDouble(); int i = px(z) * SR + px(x); bool own = inside[i] && wood[i]; float d = toIn[i]; if (toHard != null) { bool rim = Above == null && half - Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) < 22; if (toHard[i] < 2 || !own && R[i] != 4 && !(rim && !by(i, 5))) continue; if (rim && R[i] == 16) { if (toMown[i] < 5 || !Room(x, z, 6) || !Clear(x, z, 5)) continue; Add(d2 < (west ? .8 : .3) ? 2 : d3 < .45 ? 1 : 0, x, z, .8f + (float)d4 * .5f, d5); continue; } } if (!own && d < 7 || water[i] || R[i] >= 11 || Coast && !own && (toSea[i] < 40 || far(d, d1)) || toMown[i] < 5 || by(i, 4) || by(i, 13) && d1 < .7 || !Room(x, z, own ? 5 : d < 40 ? Size > 1100 ? 6.5f : 5 : Size > 1100 ? 10 : 7.5f) || !Clear(x, z, 5)) continue; Add(d2 < (west ? .8 : .3) ? 2 : d3 < .45 ? 1 : 0, x, z, .8f + (float)d4 * .5f, d5); }
            if (SeaWind) Cypresses(list, t => toSea[px(t[2]) * SR + px(t[1])]); Cut = OffTheTees(list, file, H, hc); Gardener(list, (x, z) => { int i = px(z) * SR + px(x); return toMown[i] >= .5f && R[i] != 3 && R[i] != 6 && R[i] != 11 && (R[i] < 14 || R[i] == 16) && (toHard == null || toHard[i] > .3f) && !by(i, 1.5f) && Clear(x, z, 3); }, west);
            if (plan != null) foreach (var t in plan.trees) { byte r = R[px(t[2]) * SR + px(t[1])]; if (r != 2 && r != 7 && r != 11 && r != 14 && r != 15 && r != 17) list.Add(t); else Lost++; }
            return list;
        }
        /// <summary>Trees taken out of the way of the tee shots.</summary>
        public int Cut { get; private set; }
        /// <summary>No tree from the photo or the woods stands in the way of a tee shot: 3 m to each side of the line, 3 degrees wider with the distance, up to 120 m from the tee, and beyond that straight on the line. One that a low shot clears by 4 m may stay, and a shrub by 1 m. No crown hangs over the ball or the player, up to 5 m behind it.
        /// Trees that a player, an agent or a designer planted are meant to be there and stay.</summary>
        int OffTheTees(List<float[]> list, List<CourseFile.Hole> holes, float[] H, float hc)
        {
            const float Yd = .9144f; float half = Size / 2, wider = Mathf.Tan(3 * Mathf.Deg2Rad); float High(float x, float z) => H[Mathf.Clamp(Mathf.RoundToInt((z + half) / hc), 0, HR - 1) * HR + Mathf.Clamp(Mathf.RoundToInt((x + half) / hc), 0, HR - 1)];
            var lines = new List<(Vector2 a, Vector2 to, float far, float y)>(); foreach (var h in holes) foreach (var t in h.tees.Values)
            {
                var a = new Vector2(t[0], t[1]); var pin = new Vector2(h.pin[0], h.pin[1]); var at = pin; float all = Vector2.Distance(a, pin); if (all > 230 * Yd) foreach (var w in h.way) { var c = new Vector2(w[0], w[1]); if (Vector2.Distance(a, c) > 110 * Yd && Vector2.Distance(c, pin) < all - 40 * Yd) { at = c; break; } }      // as CourseRound.Aim
                lines.Add((a, (at - a).normalized, Vector2.Distance(a, at), High(a.x, a.y)));
            }
            return list.RemoveAll(t =>
            {
                int k = (int)t[0]; float r = Crown[k] * t[3], top = High(t[1], t[2]) + TreeMap.Height[k] * t[3]; foreach (var (a, to, far, y) in lines)
                {
                    var d = new Vector2(t[1], t[2]) - a; float f = Vector2.Dot(d, to), side = Mathf.Abs(d.x * to.y - d.y * to.x), on = Mathf.Max(0, f); if (Mathf.Sqrt(side * side + Mathf.Pow(Mathf.Max(0, Mathf.Max(f, -5 - f)), 2)) < r + 1.5f) return true; if (f <= -2 || f >= Mathf.Min(far - 15, 215) || side - r > 3 + (f < 120 ? on * wider : 0)) continue;
                    float reach = Mathf.Clamp(far, 60, 215), p = Mathf.Max(0, f - r), low = p < reach ? p * Mathf.Tan((far > 190 ? 10 : far > 130 ? 14 : 20) * Mathf.Deg2Rad) * (1 - p * p / (reach * reach)) : 0; if (top - y >= low - (k == 3 ? 1 : 4)) return true;
                } return false;
            });
        }
        /// <summary>The coast of California, where cypresses stand by the sea and lean away from the wind off it.</summary>
        bool SeaWind => Coast && Origin.Lon < -116.5 && Origin.Lat > 32 && Origin.Lat < 41;
        /// <summary>Which way a cypress is turned: its crown points south-east, give or take.</summary>
        static float Downwind(double dice) => (float)Math.Round(200 + 50 * dice, 1);
        /// <summary>Nearly all trees at the water's edge are cypresses, and fewer the farther inland they stand. Has its own dice, so everything else stays where it was.</summary>
        void Cypresses(List<float[]> list, Func<float[], float> sea)
        {
            var dice = new System.Random(23); foreach (var t in list) { double a = dice.NextDouble(), b = dice.NextDouble(); float d = sea(t); if (a > Mathf.Lerp(.92f, .16f, (d - 60) / 500)) continue; float r = t[3] * Crown[(int)t[0]]; t[0] = 4; t[3] = (float)Math.Round(Mathf.Clamp(r * 1.25f / Crown[4], .5f, 1.3f) * Mathf.Lerp(.75f, 1, d / 150), 3); t[4] = Downwind(b); }
        }
        /// <summary>Trees seen in the photo on the course itself.</summary>
        public int Found { get; private set; }
        /// <summary>Trees and bushes from the height of what stands on the ground, away from houses, whose roofs often reach past their outline on the map. Bushes such as gorse are marked with blue = -99.</summary>
        List<(float x, float z, float r, float blue)> Standing(bool[] under)
        {
            int n = Mathf.RoundToInt(Size * 1.5f); float mpp = Size / n, half = Size / 2; var up = new float[n * n]; var near = under != null ? Raster.Distance(under, SR, Size / SR) : null; int S(int v) => Mathf.Clamp((int)((v + .5f) * SR / n), 0, SR - 1);
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { var (la, lo) = Origin.From((x + .5f) * mpp - half, (y + .5f) * mpp - half); var (u, v) = Above.Cell(la, lo); float a = Raster.At(Above.Height, Above.W, Above.H, u, v); up[y * n + x] = near != null && near[S(y) * SR + S(x)] < (a > 3 ? 7 : 2.5f) ? 0 : a; } });
            // Fences, people, parked cars and wires are small or thin: what is left after shrinking and growing again is a plant
            var tall = new bool[n * n]; for (int i = 0; i < tall.Length; i++) tall[i] = up[i] > .45f; tall = Raster.Grow(Raster.Grow(tall, n, 1, true), n, 1); Raster.DropSmall(tall, n, (int)(4 / (mpp * mpp))); for (int i = 0; i < up.Length; i++) if (!tall[i]) up[i] = 0;
            var s = Raster.Blur(up, n, n, .8f / mpp); var top = Raster.Highest(s, n, (int)(4.5f / mpp) | 1); var o = new List<(float x, float z, float r, float blue)>(); var dice = new System.Random(41);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = y * n + x; if (s[i] > 3 && s[i] >= top[i]) o.Add(((x + .5f) * mpp - half, (y + .5f) * mpp - half, Mathf.Clamp(s[i] * .32f, 1.4f, 7), -9)); }
            int gap = Mathf.Max(2, Mathf.RoundToInt(2.2f / mpp)); for (int y = gap; y < n - gap; y += gap) for (int x = gap; x < n - gap; x += gap) { int a = x + dice.Next(gap) - gap / 2, b = y + dice.Next(gap) - gap / 2, i = b * n + a; float t = s[i]; if (t > .4f && t <= 3 && top[i] <= 3.4f) o.Add(((a + .5f) * mpp - half, (b + .5f) * mpp - half, Mathf.Clamp(t * .95f, 1, 2.6f), -99)); }
            return o;
        }
        /// <summary>Crowns are dark, greener than their shadow, and grainy. Shadows are dark and flat.</summary>
        List<(float x, float z, float r, float blue)> FindTrees(Sheet photo)
        {
            int n = Mathf.RoundToInt(Size * 2); float mpp = Size / n, half = Size / 2; int m = n * n; var lum = new float[m]; var gr = new float[m]; var seen = new bool[m]; var blue = new float[m];
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { var (la, lo) = Origin.From((x + .5f) * mpp - half, (y + .5f) * mpp - half); var c = See(photo, la, lo); int i = y * n + x; lum[i] = (c.r + c.g + c.b) / 3f; gr[i] = c.g - (c.r + c.b) / 2f; blue[i] = c.b - c.r; seen[i] = lum[i] > 0; } });
            seen = Raster.Grow(seen, n, 6, true); var L = Raster.Blur(lum, n, n, .9f / mpp); var gs = Raster.Blur(gr, n, n, .9f / mpp); var soft = Raster.Blur(lum, n, n, .7f / mpp); var grain = new float[m]; for (int i = 0; i < m; i++) grain[i] = Mathf.Abs(lum[i] - soft[i]); grain = Raster.Blur(grain, n, n, 1.2f / mpp);
            var dark = new bool[m]; var crown = new bool[m]; for (int i = 0; i < m; i++) { dark[i] = L[i] < 96 && seen[i]; crown[i] = dark[i] && !(L[i] < 77 && gs[i] < 9.5f && grain[i] < 4.2f) && gs[i] > 4; }
            crown = Raster.Grow(Raster.Grow(crown, n, 2), n, 2, true); crown = Raster.Grow(Raster.Grow(crown, n, 3, true), n, 3); Raster.DropSmall(crown, n, (int)(9 / (mpp * mpp))); int west = Mathf.RoundToInt(1.5f / mpp); var full = new bool[m]; for (int i = 0; i < m; i++) full[i] = crown[i] || i % n + west < n && crown[i + west] && dark[i]; crown = full;       // and the shaded side of the crown
            var not = new bool[m]; for (int i = 0; i < m; i++) not[i] = !crown[i]; var s = Raster.Blur(Raster.Distance(not, n, mpp), n, n, 1 / mpp); var top = Raster.Highest(s, n, (int)(6 / mpp) | 1); var o = new List<(float x, float z, float r, float blue)>();
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { int i = y * n + x; if (s[i] <= 1.1f || s[i] < top[i]) continue; float shade = 999; for (int b = Math.Max(0, y - 3); b < Math.Min(n, y + 8); b++) for (int a = Math.Max(0, x - (int)(11 / mpp)); a <= x; a++) shade = Mathf.Min(shade, L[b * n + a]); if (shade >= 71) continue; float bl = 0; int c = 0; for (int b = Math.Max(0, y - 3); b < Math.Min(n, y + 4); b++) for (int a = Math.Max(0, x - 3); a < Math.Min(n, x + 4); a++, c++) bl += blue[b * n + a]; o.Add(((x + .5f) * mpp - half, (y + .5f) * mpp - half, Mathf.Min(9, s[i] * 1.45f + 1), bl / c)); }
            var keep = new List<(float x, float z, float r, float blue)>(); var near = new Dictionary<(int, int), List<int>>(); foreach (var t in o.OrderByDescending(t => t.r)) { int cx = (int)Mathf.Floor(t.x / 10), cz = (int)Mathf.Floor(t.z / 10); bool ok = true; for (int i = -1; i < 2 && ok; i++) for (int j = -1; j < 2 && ok; j++) if (near.TryGetValue((cx + i, cz + j), out var l)) foreach (int q in l) { var k = keep[q]; float g = (t.r + k.r) * .55f; if ((t.x - k.x) * (t.x - k.x) + (t.z - k.z) * (t.z - k.z) <= g * g) { ok = false; break; } } if (!ok) continue; if (!near.TryGetValue((cx, cz), out var w)) near[(cx, cz)] = w = new List<int>(); w.Add(keep.Count); keep.Add(t); }
            return keep;
        }
    }
}
