using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using HomeRange.Course;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Making
{
    /// <summary>A course goes out to Blender or Unity as one .glb file and comes back changed. Objects whose name starts with "HR " are the course itself:
    /// flat shapes (HR bunker 4), the ground, and marks for pins, tees and corners. Everything else is a model of the designer's own.
    /// Each export leaves a copy in the course's folder, so that a file can be compared with what was sent, however often the course changed since.</summary>
    public static class Exchange
    {
        class Sent { public Layout layout; public float range, zero; public float? level; public string basis; public int models, own; }
        public class Result { public Models.Note Models; public bool Rebuild, Ground; public List<string> Notes = new List<string>(), Changes = new List<string>(); }
        const int HR = 2049; const string Stamp = Glb.Ours + "export "; static string Shelf(string dir) => Path.Combine(dir, "exports");
        static readonly Regex Shape = new Regex(@"^HR (" + string.Join("|", Layout.Kinds) + @")s?\b", RegexOptions.IgnoreCase), OfHole = new Regex(@"^HR hole (\d+) (pin|tee|corner)\b\s*(.*)$", RegexOptions.IgnoreCase), Tree = new Regex(@"^HR tree (\w+)", RegexOptions.IgnoreCase);
        static readonly Dictionary<string, (Color c, float up)> Look = new Dictionary<string, (Color, float)> { ["woodland"] = (new Color(.03f, .1f, .03f), .08f), ["native"] = (new Color(.4f, .32f, .1f), .1f), ["rough"] = (new Color(.05f, .2f, .04f), .12f), ["lawn"] = (new Color(.1f, .4f, .08f), .14f), ["beach"] = (new Color(.8f, .65f, .4f), .16f), ["rock"] = (new Color(.3f, .27f, .23f), .18f), ["fairway"] = (new Color(.12f, .5f, .06f), .2f), ["sea"] = (new Color(.02f, .15f, .35f), .22f), ["stream"] = (new Color(.04f, .25f, .5f), .24f), ["water"] = (new Color(.04f, .25f, .5f), .24f), ["path"] = (new Color(.45f, .45f, .43f), .28f), ["tee"] = (new Color(.25f, .75f, .15f), .32f), ["green"] = (new Color(.45f, .95f, .25f), .34f), ["bunker"] = (new Color(.95f, .8f, .5f), .4f) };

        static MapData Map(string dir, Draft d) => d.scratch ? null : MapData.Read(File.ReadAllText(Path.Combine(dir, "source", "map.osm")));
        static CourseMaker Maker(string dir, Draft d) { var m = CourseMaker.Open(dir, d, Map(dir, d)); Fetch.AddTown(m, dir); m.Apply(d.edits); return m; }

        // ---- Out ----
        public static void Export(string dir, string to)
        {
            var d = Draft.Load(dir); string bf = Path.Combine(dir, "built.json"); var built = File.Exists(bf) ? JsonConvert.DeserializeObject<List<int>>(File.ReadAllText(bf)) : new List<int>(); if (!built.SequenceEqual(d.edits.Select(e => e.id))) throw new Exception("This course has changes that are not built yet. Build it first, then export it."); var c = CourseFile.Load(dir); var plan = Maker(dir, d).Plan(d); if (d.edits.Any(e => e.what == "ground") && !File.Exists(Path.Combine(dir, Layout.ShapedFile)) && c.low == null) throw new Exception("This course was built by an older version. Build it once more, then export it."); var had = Layout.Load(dir); plan.size = c.size;
            foreach (var h in c.holes) plan.holes.Add(new Layout.Hole { number = h.number, pin = h.pin, corners = h.way, stood = h.tees, tees = had?.holes.FirstOrDefault(x => x.number == h.number)?.tees is Dictionary<string, float[]> own ? Layout.Under(own, had.Renamed(d.tees)) : new Dictionary<string, float[]>() });
            string stamp = Guid.NewGuid().ToString("N").Substring(0, 8), keep = Path.Combine(Shelf(dir), stamp); var sent = new Sent { layout = plan, models = Models.Of(dir)?.pieces ?? 0, range = c.heightRange, level = Models.Level(c), basis = had?.stamp }; bool Mine(float[] t) => plan.trees.Any(q => q[1] == t[1] && q[2] == t[2]);
            Models.Export(dir, to, (w, H) =>
            {
                var bad = 0; sent.own = Own.Export(dir, w, H, c); w.Mark(Stamp + stamp, Vector3.zero); foreach (var g in plan.areas.GroupBy(a => a.kind))
                {
                    var (col, up) = Look[g.Key]; int paint = w.Paint(Glb.Ours + g.Key, col); foreach (var a in g)
                    {
                        var rings = a.Lines.Select(r => r.Take(r.Length - 1).ToArray()).ToList(); if (!Contour.Mesh(rings, out var v, out var t)) { if (!Contour.Mesh(rings.Take(1).ToList(), out v, out t)) { bad++; continue; } } var mid = new Vector2(rings[0].Average(p => p.x), rings[0].Average(p => p.y));
                        var tri = new int[t.Count]; for (int i = 0; i < t.Count; i += 3) { tri[i] = t[i]; tri[i + 1] = t[i + 2]; tri[i + 2] = t[i + 1]; } w.Mesh(Glb.Ours + a.name, v.Select(p => new Vector3(p.x, H(p.x, p.y) + up, p.y)).ToArray(), tri, paint, null, false, null, new Vector3(mid.x, H(mid.x, mid.y) + up, mid.y));
                    }
                }
                if (bad > 0) throw new Exception($"{bad} shapes of this course could not be written."); if (plan.trees.Count > 0)
                {
                    int leaf = w.Paint(Glb.Ours + "own tree", new Color(.04f, .3f, .05f)); float[] tall = { 15, 12.5f, 18, 4.2f, 10.2f }; var mesh = new int[5]; for (int k = 0; k < 5; k++) { float f = c.crown[k], y = tall[k]; var v = new[] { Vector3.zero, new Vector3(f, y * .45f, 0), new Vector3(0, y * .45f, f), new Vector3(-f, y * .45f, 0), new Vector3(0, y * .45f, -f), new Vector3(0, y, 0) }; var t = new List<int>(); for (int i = 0; i < 4; i++) { int a = 1 + i, b = 1 + (i + 1) % 4; t.AddRange(new[] { 0, a, b, 5, b, a }); } mesh[k] = w.Mesh("tree " + Edit.Trees[k], v, t.ToArray(), leaf, null, false, null, default, false); }
                    int n = 0; foreach (var t in plan.trees) w.Copy($"{Glb.Ours}tree {Edit.Trees[(int)t[0]]} {++n}", mesh[(int)t[0]], new Vector3(t[1], H(t[1], t[2]), t[2]), t[4], t[3]);
                }
            }, Mine);
            Directory.CreateDirectory(keep); var raw = File.ReadAllBytes(Path.Combine(dir, "height.r16")); float High(int i) => BitConverter.ToUInt16(raw, i * 2) / 65535f * c.heightRange; int mid0 = HR / 2 * HR + HR / 2; sent.zero = High(mid0); Layout.Pack(Path.Combine(keep, "height.gz"), raw); var form = Path.Combine(dir, Layout.ShapedFile); if (File.Exists(form)) File.Copy(form, Path.Combine(keep, Layout.ShapedFile)); File.WriteAllText(Path.Combine(keep, "sent.json"), JsonConvert.SerializeObject(sent));
            foreach (var old in new DirectoryInfo(Shelf(dir)).GetDirectories().OrderByDescending(x => x.CreationTimeUtc).Skip(30)) old.Delete(true); File.WriteAllText(Path.Combine(Path.GetDirectoryName(to), "How to change this course.txt"), Help);
        }

        // ---- And back ----
        static string Bare(string n) => Regex.Replace(n.Trim(), @"\.\d{3,}$", "");
        /// <summary>Takes a file over: the designer's models, and the course itself when its shapes, marks or ground are in it. Nothing is written when something is wrong with it.
        /// When Rebuild is true the course has to be built next, and Layout.Undo puts everything back if that fails.</summary>
        public static Result Import(string dir, string from)
        {
            var s = Models.Open(from); var r = new Result(); var d = Draft.Load(dir); bool shapes = s.Course.Any(p => Shape.IsMatch(p.Name)), pins = s.Marks.Any(m => OfHole.Match(Bare(m.Name)) is var x && x.Success && x.Groups[2].Value.ToLowerInvariant() == "pin"); Layout now = null; float[] relief = null; Sent sent = null; string keep = null;
            if (shapes && !pins) throw new Exception("This file holds only a part of the course. In Blender, export everything and not only the selected objects."); if (shapes && pins)
            {
                string stamp = s.Marks.Select(m => Bare(m.Name)).FirstOrDefault(n => n.StartsWith(Stamp))?.Substring(Stamp.Length); if (stamp == null) keep = Directory.Exists(Shelf(dir)) ? new DirectoryInfo(Shelf(dir)).GetDirectories().OrderByDescending(x => x.CreationTimeUtc).FirstOrDefault()?.FullName : null; else if (Regex.IsMatch(stamp, "^[0-9a-f]{8}$")) keep = Path.Combine(Shelf(dir), stamp);
                if (keep == null || !File.Exists(Path.Combine(keep, "sent.json"))) throw new Exception("This file was not exported from this course. Export the course from here first, then change that file."); sent = JsonConvert.DeserializeObject<Sent>(File.ReadAllText(Path.Combine(keep, "sent.json"))); now = Read(s, sent, d, r); now.file = Path.GetFileName(from); relief = Form(s, dir, keep, sent, d, r);
                var had = Layout.Load(dir); now.stamp = Guid.NewGuid().ToString("N"); bool same = r.Changes.Count == 0 && sent.basis == had?.stamp && d.edits.All(e => e.id <= sent.layout.upTo); if (same) now = null; else if (r.Changes.Count == 0) r.Changes.Add("The course is as it was when this file was exported");
            }
            float? level = sent != null ? sent.level : Models.Level(CourseFile.Load(dir)); bool whole = sent != null && sent.models > 0, own = s.Pieces.Count > 0, gone = s.Names.Any(n => n.StartsWith(Glb.Ours + "building "));
            if (now != null) { var d2 = Draft.Load(dir); var m = d2.scratch ? null : Map(dir, d2); string test = Path.Combine(dir, "trying"); if (Directory.Exists(test)) Directory.Delete(test, true); Directory.CreateDirectory(test); try { now.Save(test); var k = CourseMaker.Open(test, d2, m); k.Sync(d2); now.sets = d2.tees.ToList(); k.Apply(d2.edits); r.Notes.AddRange(k.Problems.Where(p => p.StartsWith("The pin") || p.Contains("was added") && p.Contains("Hole"))); } finally { Directory.Delete(test, true); } d = d2; Layout.Keep(dir); }
            // Trees, objects, flagsticks and tee markers of the designer's own go to the look of the course
            var ground = s.Course.Where(p => p.Name.StartsWith(Glb.Ours + "ground", StringComparison.OrdinalIgnoreCase)).Select(p => (p.V, p.T)).ToList(); Own.Change look = null; if (s.Marks.Any(m => Own.Is(m.Name)) || sent != null && sent.own > 0) { var land = CourseFile.Load(dir); int n = land.heightResolution; float[] g = ground.Count > 0 ? Contour.Heights(ground, HR, land.size) : null; var raw = File.ReadAllBytes(Path.Combine(dir, "height.r16")); float Old(int i) => BitConverter.ToUInt16(raw, i * 2) / 65535f * land.heightRange; float zero = Old(n / 2 * n + n / 2); float Spot(int x, int z, bool file) { x = Mathf.Clamp(x, 0, (file ? HR : n) - 1); z = Mathf.Clamp(z, 0, (file ? HR : n) - 1); return file ? g[z * HR + x] : Old(z * n + x) - zero; } float On(float x, float z, bool file) { float c = land.size / ((file ? HR : n) - 1), u = (x + land.size / 2) / c, v = (z + land.size / 2) / c; int a = Mathf.FloorToInt(u), b = Mathf.FloorToInt(v); u -= a; v -= b; return Mathf.Lerp(Mathf.Lerp(Spot(a, b, file), Spot(a + 1, b, file), u), Mathf.Lerp(Spot(a, b + 1, file), Spot(a + 1, b + 1, file), u), v); } look = Own.Import(dir, s, sent?.own ?? 0, (x, z) => { float h = g != null ? On(x, z, true) : float.NaN; return float.IsNaN(h) ? On(x, z, false) : h; }, land.size); if (look != null) { r.Changes.AddRange(look.Changes); r.Notes.AddRange(look.Notes); if (look.Do == null) look = null; } }
            try
            {
                if (own) r.Models = Models.Import(dir, s, Path.GetFileName(from), level); else if (gone && now == null) try { r.Models = Models.Import(dir, s, Path.GetFileName(from), level); } catch (Exception e) when (e.Message.StartsWith("There are no models")) { if (!whole && look != null) { } else if (!whole) throw new Exception("Nothing has changed: this file holds the course as it is now, and no models of your own."); else { Models.Remove(dir); r.Changes.Add("Your models are taken off, because they are not in this file"); } } else if (gone) try { r.Models = Models.Import(dir, s, Path.GetFileName(from), level); } catch (Exception e) when (e.Message.StartsWith("There are no models")) { if (whole) Models.Remove(dir); } else if (now == null && look == null) throw new Exception("There is nothing new in this file: no models of your own, and no changes to the course.");
                if (now != null) { now.Save(dir); Layout.SaveRelief(dir, relief); d.Save(dir); File.WriteAllText(Path.Combine(dir, "changed"), ""); r.Rebuild = true; }
                look?.Do();
            }
            catch { if (now != null) Layout.Undo(dir); throw; } return r;
        }
        static float[] P(Vector3 v) => new[] { (float)Math.Round(v.x, 2), (float)Math.Round(v.z, 2) };
        static bool Near(float[] a, float[] b, float by = .06f) => Mathf.Abs(a[0] - b[0]) < by && Mathf.Abs(a[1] - b[1]) < by;
        static float Turn(float[][] p) { double s = 0; for (int i = 1; i < p.Length; i++) s += (double)p[i - 1][0] * p[i][1] - (double)p[i][0] * p[i - 1][1]; return (float)Math.Abs(s / 2); }
        /// <summary>The same outline, wherever the ring starts, whichever way it runs, and however many points lie on its straight sides.</summary>
        static bool Same(Layout.Area a, Layout.Area b)
        {
            if (a.kind != b.kind || a.rings.Length != b.rings.Length) return false; var u = a.rings.OrderByDescending(Turn).ToArray(); var v = b.rings.OrderByDescending(Turn).ToArray(); float Long(float[][] r) { float l = 0; for (int i = 1; i < r.Length; i++) l += Mathf.Sqrt((r[i][0] - r[i - 1][0]) * (r[i][0] - r[i - 1][0]) + (r[i][1] - r[i - 1][1]) * (r[i][1] - r[i - 1][1])); return l; }
            for (int i = 0; i < u.Length; i++) { var p = u[i]; var q = v[i]; float l = Long(p); if (Mathf.Abs(Turn(p) - Turn(q)) > .03f + l * .001f || Mathf.Abs(l - Long(q)) > .02f + l * .001f) return false; for (int k = 0; k < 2; k++) if (Mathf.Abs(p.Min(w => w[k]) - q.Min(w => w[k])) > .01f || Mathf.Abs(p.Max(w => w[k]) - q.Max(w => w[k])) > .01f) return false; } return true;
        }
        static Layout Read(Glb.Scene s, Sent sent, Draft d, Result r)
        {
            var o = new Layout { upTo = sent.layout.upTo, size = sent.layout.size }; float half = sent.layout.size / 2; void Inside(float[] p, string name) { if (Mathf.Abs(p[0]) > half + .5f || Mathf.Abs(p[1]) > half + .5f) throw new Exception($"\"{name}\" reaches past the edge of the land, {half:0} metres from the middle."); }
            var left = sent.layout.areas.ToList(); int moved = 0, added = 0; foreach (var g in s.Course.Where(p => Shape.IsMatch(p.Name)).GroupBy(p => (p.Node, p.Name)))
            {
                string kind = Shape.Match(g.Key.Name).Groups[1].Value.ToLowerInvariant(), name = Bare(g.Key.Name).Substring(Glb.Ours.Length); var rim = Contour.Rim(g); if (rim.Count == 0) { r.Notes.Add($"\"{g.Key.Name}\" has no face to it, so it was left out."); continue; } var a = new Layout.Area { kind = kind, name = name, rings = rim.Select(q => q.Select(v => new[] { (float)Math.Round(v.x, 3), (float)Math.Round(v.y, 3) }).ToArray()).ToArray() };
                foreach (var q in a.rings) foreach (var p in q) { Inside(p, g.Key.Name); p[0] = Mathf.Clamp(p[0], -half, half); p[1] = Mathf.Clamp(p[1], -half, half); } var old = left.FirstOrDefault(x => x.name == name && Same(x, a)); if (old != null) { left.Remove(old); o.areas.Add(old); continue; } var from = left.FirstOrDefault(x => x.name == name && x.kind == kind); if (from != null && g.Key.Name == Glb.Ours + name) { left.Remove(from); moved++; } else added++; o.areas.Add(a);
            }
            void Count(int n, string what) { if (n > 0) r.Changes.Add($"{n} shape{(n == 1 ? "" : "s")} {what}"); } Count(moved, "changed"); Count(added, "added"); Count(left.Count, "taken away");
            var holes = new SortedDictionary<int, (Layout.Hole h, SortedDictionary<int, float[]> way)>(); foreach (var m in s.Marks)
            {
                var x = OfHole.Match(m.Name.Trim()); if (!x.Success) { var t = Tree.Match(m.Name); if (!t.Success) continue; int k = Array.IndexOf(Edit.Trees, t.Groups[1].Value.ToLowerInvariant()); if (k < 0) { r.Notes.Add($"\"{m.Name}\": trees can be {string.Join(", ", Edit.Trees)}."); continue; } var p0 = P(m.At); Inside(p0, m.Name); o.trees.Add(new[] { k, p0[0], p0[1], (float)Math.Round(Mathf.Clamp(m.Scale, .3f, 2.5f), 3), (float)Math.Round((m.Turn + 720) % 360, 1) }); continue; }
                int n = int.Parse(x.Groups[1].Value.Length > 3 ? "999" : x.Groups[1].Value); if (n < 1 || n > 36) throw new Exception($"\"{m.Name}\": holes can have the numbers 1 to 36."); string what = x.Groups[2].Value.ToLowerInvariant(), rest = x.Groups[3].Value; if (Regex.IsMatch(m.Name, @"\.\d{3,}$")) throw new Exception($"\"{m.Name}\" is a copy. Give it the hole and name it is meant for, such as \"HR hole {n + 1} {what}{(what == "pin" ? "" : " " + Bare(rest))}\"."); var p = P(m.At); Inside(p, m.Name);
                if (!holes.TryGetValue(n, out var h)) holes[n] = h = (new Layout.Hole { number = n }, new SortedDictionary<int, float[]>()); if (what == "pin") h.h.pin = p; else if (what == "tee") h.h.tees[rest == "" ? "Tees" : rest] = p; else h.way[int.TryParse(rest, out int c) ? c : h.way.Count + 1] = p;
            }
            int pins = 0, tees = 0, bends = 0; foreach (var (h, way) in holes.Values)
            {
                if (h.pin == null) throw new Exception($"Hole {h.number} has no pin. Add an empty object called \"HR hole {h.number} pin\", or take its tees and corners away too."); h.corners = way.Values.ToArray(); var was = sent.layout.holes.FirstOrDefault(q => q.number == h.number); if (was == null) { r.Changes.Add($"Hole {h.number} is new"); if (!d.scratch) foreach (string t in h.tees.Keys.Except(d.tees).ToList()) { r.Notes.Add($"This course has no {t} tees, so that one on hole {h.number} was left out."); h.tees.Remove(t); } o.holes.Add(h); continue; }
                if (Near(h.pin, was.pin)) h.pin = was.pin; else pins++; if (h.corners.Length == was.corners.Length && h.corners.Zip(was.corners, (a, b) => Near(a, b)).All(k => k)) h.corners = was.corners; else bends++;
                foreach (string t in h.tees.Keys.ToList()) { bool known = was.stood.TryGetValue(t, out var at); if (known && Near(h.tees[t], at)) { if (was.tees.TryGetValue(t, out var hand)) h.tees[t] = hand; else if (!d.scratch) h.tees.Remove(t); else h.tees[t] = at; } else if (!known && !d.scratch) { r.Notes.Add($"This course has no {t} tees. Add them on its scorecard first."); h.tees.Remove(t); } else tees++; } if (d.scratch && was.stood.Keys.Except(h.tees.Keys).Any()) tees++; o.holes.Add(h);
            }
            foreach (var h in sent.layout.holes) if (!holes.ContainsKey(h.number)) r.Changes.Add($"Hole {h.number} is gone"); void Moves(int n, string one, string more) { if (n > 0) r.Changes.Add(n == 1 ? "1 " + one : $"{n} {more}"); } Moves(pins, "pin moved", "pins moved"); Moves(tees, "tee moved", "tees moved"); Moves(bends, "hole bends differently", "holes bend differently"); if (o.trees.Count != sent.layout.trees.Count || !o.trees.Zip(sent.layout.trees, (a, b) => a.Zip(b, (u, v) => Mathf.Abs(u - v) < .06f).All(k => k)).All(k => k)) r.Changes.Add("Single trees changed"); return o;
        }
        /// <summary>What the designer did to the ground, on top of what was done before this file was exported.</summary>
        static float[] Form(Glb.Scene s, string dir, string keep, Sent sent, Draft d, Result r)
        {
            var before = Layout.Shaped(keep); var g = s.Course.Where(p => p.Name.StartsWith(Glb.Ours + "ground", StringComparison.OrdinalIgnoreCase)).ToList(); if (g.Count == 0) { r.Notes.Add("The ground is not in this file, so it stays as it is."); return before; } float size = sent.layout.size, hc = size / (HR - 1); var raw = Layout.Unpack(Path.Combine(keep, "height.gz"));
            int step = Mathf.Max(1, Mathf.RoundToInt(2 / hc)); while ((HR - 1) % step != 0) step--; int m = (HR - 1) / step + 1; float Raw(int x, int z) => BitConverter.ToUInt16(raw, (z * step * HR + x * step) * 2) / 65535f * sent.range - sent.zero; var now = Contour.Heights(g.Select(p => (p.V, p.T)), HR, size); var o = before ?? new float[HR * HR]; int n = 0; float up = 0, down = 0;
            // The export is a net of triangles over the ground: compared with that net, ground that was left alone comes out at nothing at all
            for (int z = 0; z < HR; z++) for (int x = 0; x < HR; x++) { int i = z * HR + x; if (float.IsNaN(now[i])) continue; int a = Mathf.Min(x / step, m - 2), b = Mathf.Min(z / step, m - 2); float u = x / (float)step - a, v = z / (float)step - b, h = u + v <= 1 ? Raw(a, b) + u * (Raw(a + 1, b) - Raw(a, b)) + v * (Raw(a, b + 1) - Raw(a, b)) : Raw(a + 1, b + 1) + (1 - u) * (Raw(a, b + 1) - Raw(a + 1, b + 1)) + (1 - v) * (Raw(a + 1, b) - Raw(a + 1, b + 1)), e = now[i] - h; if (Mathf.Abs(e) < .012f) continue; if (Mathf.Abs(e) > 150) throw new Exception("The ground was moved by more than 150 metres. Keep its place and size (1 unit is 1 metre)."); o[i] += e; n++; up = Mathf.Max(up, e); down = Mathf.Min(down, e); }
            if (n < 4) return before == null ? null : o; r.Ground = true; r.Changes.Add($"The ground changed on {n * hc * hc:#,0} square metres" + (up > .05f ? $", up by {up:0.0} m at most" : "") + (down < -.05f ? $", down by {-down:0.0} m at most" : "")); return o;
        }

        // ---- From scratch ----
        /// <summary>A plain course to start from: flat land with 1 to 18 simple holes side by side, each with a tee, a fairway, a green and two bunkers.</summary>
        public static void Begin(string dir, string name, string place, int count, float size)
        {
            if (count < 1 || count > 18) throw new Exception("A course can start with 1 to 18 holes."); if (size != 1024 && size != 2048) throw new Exception("The land can be 1024 or 2048 metres wide."); var l = new Layout { size = size }; float[] longs = { 350, 440, 150, 380, 330, 165, 440, 360, 395 }; int rows = count > 9 ? 9 : count; float gap = Mathf.Min(150, (size - 200) / Mathf.Max(1, rows - 1));
            for (int i = 0; i < count; i++)
            {
                float len = longs[i % 9], x = count > 9 ? (i < 9 ? -245 : 245) : 0, z = (i % 9 - (rows - 1) / 2f) * -gap, way = i % 2 == 0 ? 1 : -1; Vector2 At(float along, float side) => new Vector2(x + way * (along - len / 2), z + way * side); float[] F(Vector2 p) => new[] { (float)Math.Round(p.x, 2), (float)Math.Round(p.y, 2) }; int n = i + 1; var h = new Layout.Hole { number = n, pin = F(At(len, 0)) }; bool three = len < 200; float[] tee = three ? new[] { 0f, 15, 30 } : new[] { 0f, 25, 50 }; string[] sets = { "Back", "Middle", "Front" };
                void Add(string kind, string id, IEnumerable<Vector2> ring) { var r = ring.Select(F).ToList(); r.Add(r[0]); l.areas.Add(new Layout.Area { kind = kind, name = $"{kind} {id}", rings = new[] { r.ToArray() } }); } IEnumerable<Vector2> Egg(float a, float b, float ra, float rb, float wave) => Enumerable.Range(0, 28).Select(k => { float t = k * Mathf.PI / 14, w = 1 + wave * Mathf.Sin(3 * t + i); return At(a + Mathf.Cos(t) * ra * w, b + Mathf.Sin(t) * rb * w); });
                for (int k = 0; k < 3; k++) { h.tees[sets[k]] = F(At(tee[k], 0)); Add("tee", k == 0 ? n.ToString() : n + (k == 1 ? "b" : "c"), new[] { At(tee[k] - 5, -4), At(tee[k] + 5, -4), At(tee[k] + 5, 4), At(tee[k] - 5, 4) }); } Add("green", n.ToString(), Egg(len, 0, 14, 12, .07f)); Add("bunker", (n * 2 - 1).ToString(), Egg(len - 8, 21, 6.5f, 4.5f, .12f)); Add("bunker", (n * 2).ToString(), Egg(len - 6, -20, 5.5f, 4, .12f));
                if (!three) { var a = new List<Vector2>(); var b = new List<Vector2>(); for (float t = 120; t <= len - 22; t += 12) { float w = 16 + 2.5f * Mathf.Sin(t * .035f + i); a.Add(At(t, -w)); b.Insert(0, At(t, w)); } Add("fairway", n.ToString(), a.Concat(new[] { At(len - 14, 0) }).Concat(b).Concat(new[] { At(110, 0) })); } l.holes.Add(h);
            }
            float edge = size / 2; float[][] Square(float r) => new[] { new[] { -r, -r }, new[] { r, -r }, new[] { r, r }, new[] { -r, r }, new[] { -r, -r } }; l.areas.Add(new Layout.Area { kind = "woodland", name = "woodland 1", rings = new[] { Square(edge), Square(edge - 28) } });
            var d = new Draft { name = name, place = place, scratch = true, size = size, lat = 40, lon = -95 }; Directory.CreateDirectory(dir); l.Save(dir); var m = CourseMaker.Open(dir, d, null); m.Sync(d); l.sets = d.tees.ToList(); l.Save(dir); d.Save(dir); File.WriteAllText(Path.Combine(dir, "changed"), "");
        }

        /// <summary>Makes a folder for a new course and starts it there.</summary>
        public static string Fresh(string home, string name, string place, int count, float size)
        {
            name = (name ?? "").Trim(); if (name.Length < 2 || name.Length > 80) throw new Exception("Give the course a name of 2 to 80 letters."); string slug = Regex.Replace(name.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); if (slug.Length > 40) slug = slug.Substring(0, 40); if (slug == "") slug = "course"; string dir = Path.Combine(home, "own-" + slug); for (int i = 2; Directory.Exists(dir); i++) dir = Path.Combine(home, $"own-{slug}-{i}"); try { Begin(dir, name, string.IsNullOrWhiteSpace(place) ? "Your own design" : place.Trim(), count, size); } catch { if (Directory.Exists(dir)) Directory.Delete(dir, true); throw; } return dir;
        }

        const string Help = @"HOW TO CHANGE THIS COURSE IN BLENDER OR UNITY

course.glb holds the whole course at true size. 1 unit is 1 metre.

BLENDER
Open:  File, Import, glTF 2.0, course.glb.
Save:  File, Export, glTF 2.0, format glTF Binary (.glb), into this folder under another name.
       Export everything, not only the selected objects. Leave Compression off.
Then press Import next to your file in Home Range. The course is built again from it.

UNITY
In Home Range, press ""Get the Unity kit"" and copy the folder com.homerange.kit into the Packages
folder of your Unity project. Then use the Home Range menu in Unity: Open a course file, and
Save as a course file. The menu can also turn the ground into a Terrain, so that you can sculpt it.

NAMES
Everything that starts with HR is the course itself. Anything else is a model of your own.
The first words of a name say what it is. What comes after them is up to you.

  HR bunker 12      Flat shapes, seen from above. Move them, reshape them, copy them or
  HR fairway 3      delete them. Only the outline counts, not the height.
  HR green 7        Kinds: fairway, green, bunker, tee, path, water, stream, lawn, rough,
  ...               native (tall grass), woodland (fills itself with trees), rock, beach.
                    A course made from scratch can also have sea.
                    To add one, copy one, or draw a flat mesh and name it, such as ""HR bunker new"".
  HR ground         The land. Sculpt it as you like, but don't move or resize it.
  HR hole 3 pin     Where the pin stands. A hole without a pin is not a hole.
  HR hole 3 tee Blue      Where players tee off. A tee is made there if there is none.
  HR hole 3 corner 1      Where the hole bends. None are needed on a straight hole.
  HR tree conifer   One tree. Move, turn or scale it. Kinds: broadleaf_a, broadleaf_b,
                    conifer, shrub, cypress.
  HR building ...   Grey blocks for buildings from the map. Delete one to take it away.
  HR trees          All other trees, only to look at.

TREES AND OBJECTS OF YOUR OWN, AS OFTEN AS YOU LIKE
  HR own oak        A tree, rock, bench or anything else you made. Copy it (Alt+D) to place more:
                    Blender names the copies HR own oak.001 and so on. The game draws thousands of
                    them well. Its origin has to be at its foot. Join its parts into one object.
  HR flagstick      Your own flagstick, used on every hole. It can stand anywhere.
  HR marker         Your own tee marker, or HR marker Back for one set of tees.
  Balls bounce off them. Materials with leaves, needles or grass in their name, and pictures
  with cut-out holes, only slow the ball or catch it, and they move in the wind.

A new hole needs only a pin and a tee: ""HR hole 10 pin"" and ""HR hole 10 tee Back"".
A plain green and tee are made for you until you draw your own.
New bunkers are dug half a metre deep by themselves.
";
    }
}
