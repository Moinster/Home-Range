using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using HomeRange.Course;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>A course as a designer drew it in Blender or Unity: every shape on the ground, the holes, single trees and the ground's own form.
    /// It lies in the course's folder as layout.json and relief.gz, and takes the place of what the map says. Edits made later lie on top.</summary>
    public class Layout
    {
        /// <summary>rings = the outline in metres from the middle, then holes in it. Each ends where it starts.</summary>
        public class Area { public string kind, name; public float[][][] rings; [JsonIgnore] public List<Vector2[]> Lines => rings.Select(r => r.Select(p => new Vector2(p[0], p[1])).ToArray()).ToList(); }
        /// <summary>tees = the ones that somebody put in place by hand; the others go where their yardage fits. stood = where all of them stood in an export.</summary>
        public class Hole { public int number; public float[] pin; public float[][] corners = new float[0][]; public Dictionary<string, float[]> tees = new Dictionary<string, float[]>(), stood; }
        public string file, stamp; public List<string> sets; public int upTo; public float size; public List<Area> areas = new List<Area>(); public List<Hole> holes = new List<Hole>(); public List<float[]> trees = new List<float[]>();
        /// <summary>Which sets of tees got another name on the scorecard since this was saved. sets = their names at that time.</summary>
        public Dictionary<string, string> Renamed(List<string> tees) { var o = new Dictionary<string, string>(); if (sets == null) return o; var gone = sets.Except(tees).ToList(); var fresh = tees.Except(sets).ToList(); for (int i = 0; i < Mathf.Min(gone.Count, fresh.Count); i++) o[gone[i]] = fresh[i]; return o; }
        public static Dictionary<string, T> Under<T>(Dictionary<string, T> tees, Dictionary<string, string> names) => tees.ToDictionary(t => names.TryGetValue(t.Key, out var n) ? n : t.Key, t => t.Value);
        public static readonly string[] Kinds = { "fairway", "green", "bunker", "tee", "water", "stream", "path", "lawn", "native", "woodland", "rock", "beach", "rough", "sea" };

        const string Main = "layout.json", Form = "relief.gz"; static readonly string[] Files = { Main, Form, "draft.json", "models.glb", "models.json" };
        public static Layout Load(string folder) { string f = Path.Combine(folder, Main); return File.Exists(f) ? JsonConvert.DeserializeObject<Layout>(File.ReadAllText(f)) : null; }
        public void Save(string folder) => File.WriteAllText(Path.Combine(folder, Main), JsonConvert.SerializeObject(this));
        public static void Drop(string folder) { File.Delete(Path.Combine(folder, Main)); File.Delete(Path.Combine(folder, Form)); }

        /// <summary>How much higher or lower the designer made the ground, in metres, on the course's height grid. Null when it was left as it is.</summary>
        public static float[] Relief(string folder) => Grid(Path.Combine(folder, Form));
        /// <summary>The same with the edits to the ground on top, as the course was last built.</summary>
        public static float[] Shaped(string folder) => Grid(Path.Combine(folder, ShapedFile)); public const string ShapedFile = "shaped.gz"; public static void SaveShaped(string folder, float[] h) => Write(Path.Combine(folder, ShapedFile), h); public static void SaveRelief(string folder, float[] h) => Write(Path.Combine(folder, Form), h);
        static float[] Grid(string f)
        {
            if (!File.Exists(f)) return null; var b = Unpack(f); var o = new float[b.Length / 2]; for (int i = 0; i < o.Length; i++) o[i] = BitConverter.ToInt16(b, i * 2) * .005f; return o;
        }
        static void Write(string f, float[] h) { if (h == null || h.All(v => v == 0)) { File.Delete(f); return; } var b = new byte[h.Length * 2]; for (int i = 0; i < h.Length; i++) { short v = (short)Mathf.Clamp(Mathf.RoundToInt(h[i] / .005f), -32000, 32000); b[i * 2] = (byte)v; b[i * 2 + 1] = (byte)(v >> 8); } Pack(f, b); }
        internal static void Pack(string f, byte[] b) { using var s = File.Create(f); using var z = new GZipStream(s, System.IO.Compression.CompressionLevel.Fastest); z.Write(b, 0, b.Length); }
        internal static byte[] Unpack(string f) { using var s = File.OpenRead(f); using var z = new GZipStream(s, CompressionMode.Decompress); var m = new MemoryStream(); z.CopyTo(m); return m.ToArray(); }

        // Until a changed course has been built, everything it replaced is kept
        static string Before(string folder) => Path.Combine(folder, "before");
        public static void Keep(string folder) { string b = Before(folder); Done(folder); Directory.CreateDirectory(b); foreach (var f in Files) if (File.Exists(Path.Combine(folder, f))) File.Copy(Path.Combine(folder, f), Path.Combine(b, f)); string l = Own.Dir(folder); if (Directory.Exists(l)) { Directory.CreateDirectory(Own.Dir(b)); foreach (var f in Directory.GetFiles(l)) File.Copy(f, Path.Combine(Own.Dir(b), Path.GetFileName(f))); } }
        public static void Done(string folder) { if (Directory.Exists(Before(folder))) Directory.Delete(Before(folder), true); }
        /// <summary>Puts back what an import replaced, because the course could not be built from it.</summary>
        public static bool Undo(string folder) { string b = Before(folder); if (!Directory.Exists(b)) return false; foreach (var f in Files) { File.Delete(Path.Combine(folder, f)); if (File.Exists(Path.Combine(b, f))) File.Move(Path.Combine(b, f), Path.Combine(folder, f)); } string l = Own.Dir(folder); if (Directory.Exists(Own.Dir(b))) { Directory.CreateDirectory(l); foreach (var f in Directory.GetFiles(Own.Dir(b))) File.Copy(f, Path.Combine(l, Path.GetFileName(f)), true); } else if (File.Exists(Path.Combine(l, Own.Main))) File.WriteAllText(Path.Combine(l, Own.Main), "{\n}\n"); Done(folder); File.Delete(Path.Combine(folder, "changed")); return true; }
    }

    public partial class CourseMaker
    {
        Layout plan; bool[] wasSand; public bool Scratch { get; } static string Key(string kind) => kind == "woodland" ? "wood" : kind;
        readonly Dictionary<int, Dictionary<string, Vector2>> put = new Dictionary<int, Dictionary<string, Vector2>>();
        static Vector2 V(float[] p) => new Vector2(p[0], p[1]);

        /// <summary>A course that is not on any map. Everything comes from its layout.</summary>
        CourseMaker(Draft d) { Scratch = true; Origin = new Spot(d.lat, d.lon); Size = d.size; float e = Size / 2 - 45; Edge = new[] { new Vector2(-e, -e), new Vector2(e, -e), new Vector2(e, e), new Vector2(-e, e), new Vector2(-e, -e) }; }
        /// <summary>The course in this folder, with what a designer changed, but without its edits.</summary>
        public bool Planned => plan != null; public static CourseMaker Open(string folder, Draft d, MapData map) { var m = d.scratch ? new CourseMaker(d) : new CourseMaker(map, d.lat, d.lon, d.osm, d.loop); m.Take(Layout.Load(folder), d.edits); return m; }

        /// <summary>The layout takes the place of the map. Throws, in words for a person, when a hole can't be played.</summary>
        public void Take(Layout l, IEnumerable<Edit> all)
        {
            if (l == null) { if (Scratch) throw new Exception("The layout of this course is missing."); return; } plan = l;
            if (!Scratch) { wasSand = Mask("bunker"); foreach (var e in all) if (e.id <= l.upTo && e.what == "area" && e.kind == "bunker") Raster.Fill(wasSand, SR, Size, new[] { Round(e.Line) }); }
            foreach (var k in Layout.Kinds) areas[Key(k)] = new List<Shape>(); streams.Clear(); carts.AddRange(paths); paths.Clear(); var named = new Dictionary<int, Shape>();
            foreach (var a in l.areas) { var r = a.Lines.Select(Ring).ToList(); var s = new Shape { Rings = r, Middle = Mean(r[0]), Size = Area(r[0]) }; Put(Key(a.kind), s); if (a.kind == "green") { var m = System.Text.RegularExpressions.Regex.Match(a.name ?? "", @"green (\d+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase); if (m.Success && int.TryParse(m.Groups[1].Value, out int no) && !named.ContainsKey(no)) named[no] = s; } }
            var old = holes.ToDictionary(h => h.Number); holes.Clear(); if (l.holes.Count == 0) throw new Exception("There are no holes. Each hole needs a pin, such as \"HR hole 1 pin\".");
            foreach (var q in l.holes.OrderBy(h => h.number))
            {
                old.TryGetValue(q.number, out var o); var h = new Line { Number = q.number, Par = o?.Par ?? 0, Handicap = o?.Handicap ?? 0, Card = o?.Card ?? new Dictionary<string, float>() }; var pin = V(q.pin); var g = Of("green").FirstOrDefault(s => In(s.Outline, pin));
                if (g == null) { g = named.TryGetValue(q.number, out var own) ? own : Of("green").Where(s => Vector2.Distance(s.Middle, pin) < 40).OrderBy(s => Vector2.Distance(s.Middle, pin)).FirstOrDefault(); if (g != null) { pin = Within(g.Outline, pin); Problems.Add($"The pin of hole {q.number} was not on its green, so it was moved there."); } }
                if (g == null) { var c = pin; g = new Shape { Rings = new List<Vector2[]> { Enumerable.Range(0, 25).Select(i => c + new Vector2(Mathf.Cos(i * Mathf.PI / 12), Mathf.Sin(i * Mathf.PI / 12)) * (11 + 1.5f * Mathf.Sin(i * Mathf.PI / 6))).ToArray() }, Middle = c, Size = 380 }; Put("green", g); Problems.Add($"Hole {q.number} has no green around its pin, so a plain round one was added."); }
                h.Green = g; h.Pin = pin; var mine = put[q.number] = q.tees.ToDictionary(t => t.Key, t => V(t.Value)); var from = o != null && (mine.Count == 0 || !Scratch && q.stood == null && mine.Count < 2) ? o.Way[0] : mine.Count > 0 ? mine.Values.OrderByDescending(t => Vector2.Distance(t, pin)).First() : (Vector2?)null;
                if (from == null) throw new Exception($"Hole {q.number} has no tee. Add an empty object called \"HR hole {q.number} tee Back\" where it starts."); if (Vector2.Distance(from.Value, pin) < 30) throw new Exception($"The tee of hole {q.number} is less than 30 metres from its pin."); h.Way = new[] { from.Value }.Concat(q.corners.Select(V)).Append(pin).ToArray(); holes.Add(h);
            }
            foreach (var t in Of("tee")) { var h = holes.OrderBy(x => Off(x.Way, t.Middle, Mathf.Min(Long(x.Way) * .45f, 170))).First(); if (Off(h.Way, t.Middle, Mathf.Min(Long(h.Way) * .45f, 170)) < 70) h.Tees.Add(t); }
            void Tee(Line h, Vector2 c) { var u = (h.Way[1] - h.Way[0]).normalized; var v = new Vector2(-u.y, u.x); var s = new Shape { Rings = new List<Vector2[]> { new[] { c - u * 5 - v * 4, c + u * 5 - v * 4, c + u * 5 + v * 4, c - u * 5 + v * 4, c - u * 5 - v * 4 } }, Middle = c, Size = 80 }; h.Tees.Add(s); Put("tee", s); }
            foreach (var h in holes)
            {
                foreach (string k in put[h.Number].Keys.ToList()) { var p = put[h.Number][k]; if (Of("tee").FirstOrDefault(t => In(t.Outline, p)) is Shape on) { if (!h.Tees.Contains(on)) h.Tees.Add(on); continue; } var near = h.Tees.Select(t => (t, at: Within(t.Outline, p))).OrderBy(t => Vector2.Distance(t.at, p)).FirstOrDefault(); if (near.t != null && Vector2.Distance(near.at, p) < 12) put[h.Number][k] = near.at; else Tee(h, p); }
                if (h.Tees.Count == 0) { Tee(h, h.Way[0]); Problems.Add($"Hole {h.Number} has no tee left, so one was added where the hole starts."); }
            }
        }
        /// <summary>Tees that were put in place by hand stay there when the scorecard gives them another name.</summary>
        void Rename(Draft d) { var n = plan?.Renamed(d.tees); if (n == null || n.Count == 0) return; foreach (int h in put.Keys.ToList()) put[h] = Layout.Under(put[h], n); plan.sets = plan.sets.Select(s => n.TryGetValue(s, out var x) ? x : s).ToList(); }
        /// <summary>Brings the scorecard in line with the holes and tees of the layout. What a person typed stays.</summary>
        public void Sync(Draft d)
        {
            if (plan == null) return; Rename(d); d.holes.RemoveAll(h => !holes.Any(x => x.Number == h.number)); if (Scratch)
            {
                var sets = put.Values.SelectMany(p => p.Keys).Distinct().ToList(); float Far(string s) => holes.Average(h => Yards(h, Mark(h, s))); sets = sets.OrderByDescending(Far).ToList(); if (sets.Count > 5) throw new Exception("There are more than five sets of tees: " + string.Join(", ", sets) + "."); if (sets.FirstOrDefault(s => s.Length > 14) is string name) throw new Exception($"The name of the {name} tees is longer than 14 letters."); if (!sets.SequenceEqual(d.tees)) { foreach (var h in d.holes) foreach (var s in d.tees.Except(sets)) h.yards.Remove(s); d.tees = sets; }
            }
            foreach (var h in holes)
            {
                var q = d.holes.FirstOrDefault(x => x.number == h.Number); bool fresh = q == null; if (fresh) d.holes.Add(q = new Draft.Hole { number = h.Number }); foreach (string s in d.tees) if (!q.yards.ContainsKey(s) || !d.typed && put[h.Number].ContainsKey(s)) q.yards[s] = Mathf.RoundToInt(Yards(h, Mark(h, s))); int y = q.yards[d.tees[0]]; if (fresh) q.par = h.Par >= 3 && h.Par <= 6 ? h.Par : y < 245 ? 3 : y < 475 ? 4 : 5;
                foreach (string s in d.tees) if (q.yards[s] < 40 || q.yards[s] > 800) throw new Exception($"Hole {h.Number} is {q.yards[s]} yards from the {s} tees. It has to be 40 to 800.");
            } d.holes = d.holes.OrderBy(h => h.number).ToList();
        }
        Vector2 Mark(Line h, string set) => put.TryGetValue(h.Number, out var p) && p.Count > 0 ? p.TryGetValue(set, out var v) ? v : p.Values.OrderByDescending(t => Yards(h, t)).First() : h.Way[0];

        // ---- What is on the ground ----
        class Ground { public bool[] Fairway, Green, Sand, Tee, Wild, Wood, Water, Stream, Path, Inside, Lawn, Beach, Rock, Sea; public float[] ToSea; }
        /// <summary>A picture of the land for each kind of ground, with all edits done.</summary>
        Ground Cover(Draft d)
        {
            float half = Size / 2, cell = Size / SR; int Px(float v) => Mathf.Clamp((int)((v + half) / cell), 0, SR - 1); var g = new Ground();
            g.Fairway = Mask("fairway"); if (Of("fairway").Count == 0) foreach (var h in holes) { float l = Long(h.Way), from = Mathf.Min(l * .35f, 120); if (d.holes.First(x => x.number == h.Number).par < 4) continue; var mid = new List<Vector2>(); for (float t = from; t < l - 12; t += 10) mid.Add(Along(h.Way, t)); if (mid.Count > 1) Raster.Stroke(g.Fairway, SR, Size, mid.ToArray(), 30); }
            g.Green = Mask("green"); g.Sand = Mask("bunker"); g.Tee = Mask("tee"); g.Wild = Mask("native"); g.Wood = Mask("wood"); g.Water = Mask("water"); g.Stream = Mask("stream"); foreach (var (l, w) in streams) Raster.Stroke(g.Stream, SR, Size, l, w); for (int i = 0; i < g.Water.Length; i++) { if (g.Water[i]) g.Stream[i] = false; else g.Water[i] = g.Stream[i]; } g.Path = Mask("path"); foreach (var p in paths) Raster.Stroke(g.Path, SR, Size, p, 2.4f); g.Inside = new bool[SR * SR]; if (Scratch) Array.Fill(g.Inside, true); else Raster.Fill(g.Inside, SR, Size, new[] { Edge });
            g.Lawn = Mask("lawn"); g.Beach = Mask("beach"); g.Rock = Mask("rock"); if (Of("rough").Count > 0) { var r = Mask("rough"); for (int i = 0; i < r.Length; i++) if (r[i]) g.Fairway[i] = g.Wild[i] = g.Wood[i] = g.Lawn[i] = g.Beach[i] = g.Rock[i] = false; } if (coast.Count > 0)
            {
                var wall = new bool[SR * SR]; List<int> right = new List<int>(), left = new List<int>(); foreach (var c in coast) { Raster.Stroke(wall, SR, Size, c, cell * 1.6f); for (int i = 1; i < c.Length; i++) { var v = c[i] - c[i - 1]; float l = v.magnitude; if (l < .5f) continue; var side = new Vector2(v.y, -v.x) / l * (cell * 3); for (float t = l / 2 % 6; t < l; t += 6) { var p = c[i - 1] + v * (t / l); foreach (var (q, to) in new[] { (p + side, right), (p - side, left) }) if (Mathf.Abs(q.x) < half && Mathf.Abs(q.y) < half) to.Add(Px(q.y) * SR + Px(q.x)); } } }
                g.Sea = Raster.Sides(wall, SR, right, left); var wide = Raster.Grow(g.Sea, SR, 2); for (int i = 0; i < g.Sea.Length; i++) g.Sea[i] = g.Sea[i] || wall[i] && wide[i];
            }
            else if (Of("sea").Count > 0) g.Sea = Mask("sea"); if (g.Sea != null) g.ToSea = Raster.Distance(g.Sea, SR, cell);
            if (edits.Count > 0) { var before = (bool[])g.Water.Clone(); Paint(new Dictionary<string, bool[]> { ["fairway"] = g.Fairway, ["green"] = g.Green, ["bunker"] = g.Sand, ["tee"] = g.Tee, ["native"] = g.Wild, ["woodland"] = g.Wood, ["water"] = g.Water, ["path"] = g.Path, ["beach"] = g.Beach, ["rock"] = g.Rock, ["lawn"] = g.Lawn }); if (edits.Any(e => e.what == "path" && e.kind == "water")) { var pond = Mask("water"); for (int i = 0; i < pond.Length; i++) if (g.Water[i] && !before[i] && !pond[i]) g.Stream[i] = true; } }
            return g;
        }
        /// <summary>The course as it is now, as shapes a designer can change. Drawn new from the ground only where edits were made since the last import.</summary>
        public Layout Plan(Draft d)
        {
            var o = new Layout { upTo = d.last }; if (plan != null) o.trees = plan.trees; if (plan != null && plan.areas.Count > 0 && !edits.Any(e => e.what == "area" || e.what == "path") && Of("fairway").Count > 0) { o.areas = plan.areas; return o; }
            var g = Cover(d); float cell = Size / SR; for (int i = 0; i < g.Stream.Length; i++) { if (g.Green[i] || g.Tee[i] || g.Sand[i]) g.Water[i] = false; if (g.Stream[i]) { g.Stream[i] = g.Water[i]; g.Water[i] = false; } if (g.Green[i]) g.Sand[i] = g.Sand[i]; }
            // Where the map leaves a gap in the fairway for a bunker, the fairway goes on beneath it, so that no gap is left when the bunker is moved
            Under(g.Fairway, i => g.Sand[i] || g.Green[i] || g.Tee[i] || g.Water[i]);
            var kinds = new (string kind, bool[] m, float slack)[] { ("fairway", g.Fairway, .1f), ("green", g.Green, .05f), ("bunker", g.Sand, .05f), ("tee", g.Tee, .04f), ("water", g.Water, .1f), ("stream", g.Stream, .08f), ("path", g.Path, .06f), ("lawn", g.Lawn, .1f), ("native", g.Wild, .2f), ("woodland", g.Wood, .3f), ("rock", g.Rock, .2f), ("beach", g.Beach, .2f) }; if (Scratch && g.Sea != null) kinds = kinds.Append(("sea", g.Sea, .2f)).ToArray(); var got = new List<List<Vector2[]>>[kinds.Length]; Parallel.For(0, kinds.Length, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => got[i] = Contour.Trace(kinds[i].m, SR, Size, kinds[i].slack));
            for (int k = 0; k < kinds.Length; k++)
            {
                int n = 0; var used = new Dictionary<string, int>(); foreach (var s in got[k])
                {
                    var mid = Mean(s[0]); string name = (++n).ToString(); if (kinds[k].kind == "green" || kinds[k].kind == "tee") { var h = kinds[k].kind == "green" ? holes.FirstOrDefault(x => In(s[0], Pin(x))) : holes.Where(x => x.Tees.Any(t => In(s[0], t.Middle) || In(t.Outline, mid))).OrderBy(x => Off(x.Way, mid, Mathf.Min(Long(x.Way) * .45f, 170))).FirstOrDefault(); if (h == null) name = "spare " + n; else { string a = h.Number.ToString(); used.TryGetValue(a, out int c); used[a] = ++c; name = c == 1 ? a : a + (char)('a' + Mathf.Min(25, c - 1)); } }
                    o.areas.Add(new Layout.Area { kind = kinds[k].kind, name = $"{kinds[k].kind} {name}", rings = s.Select(r => Flat(Ring(r), 3)).ToArray() });
                }
            } return o;
        }
        /// <summary>Fills gaps that lie completely under something else.</summary>
        static void Under(bool[] m, Func<int, bool> on)
        {
            int n = SR; var seen = new bool[m.Length]; var q = new List<int>(); for (int s = 0; s < m.Length; s++) { if (m[s] || seen[s] || !on(s)) continue; q.Clear(); q.Add(s); seen[s] = true; bool all = true; for (int i = 0; i < q.Count; i++) { int c = q[i], x = c % n; void Go(int e, bool ok) { if (!ok) { all = false; return; } if (m[e] || seen[e]) return; if (!on(e)) { all = false; return; } seen[e] = true; q.Add(e); } Go(c - 1, x > 0); Go(c + 1, x < n - 1); Go(c - n, c >= n); Go(c + n, c + n < m.Length); } if (all) foreach (int c in q) m[c] = true; }
        }
        /// <summary>Bunkers that were not there before are dug out: half a metre deep, with a slope at the edge.</summary>
        void Dig(float[] H, float hc, float cell)
        {
            if (plan == null) return; float half = Size / 2; int P(float v) => Mathf.Clamp((int)((v + half) / cell), 0, SR - 1); bool[] fresh = null, one = new bool[SR * SR]; foreach (var s in Of("bunker")) { var o = s.Outline; int x0 = P(o.Min(p => p.x)), x1 = P(o.Max(p => p.x)), z0 = P(o.Min(p => p.y)), z1 = P(o.Max(p => p.y)), all = 0, old = 0; Raster.Fill(one, SR, Size, s.Rings); for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) if (one[z * SR + x]) { all++; if (wasSand != null && wasSand[z * SR + x]) old++; } bool dig = old < all * .3f; if (dig) fresh ??= new bool[SR * SR]; for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) { int i = z * SR + x; if (one[i] && dig) fresh[i] = true; one[i] = false; } }
            if (fresh == null) return; for (int i = 0; i < fresh.Length; i++) fresh[i] = !fresh[i]; var d = Raster.Distance(fresh, SR, cell); Parallel.For(0, HR, z => { for (int x = 0; x < HR; x++) { float e = Raster.At(d, SR, SR, x * hc / cell - .5f, z * hc / cell - .5f); if (e > 0) H[z * HR + x] -= .5f * Mathf.SmoothStep(0, 1, e / 1.8f); } });
        }
    }
}
