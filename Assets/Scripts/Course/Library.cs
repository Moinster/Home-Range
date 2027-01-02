using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>The shared shelf of trees, plants, rocks, buildings, cars and ground that every course can take from. It lies beside the courses: library/group/piece/piece.json with its models.
    /// A course gets a copy in its own look folder, so it can still be sent to other players and never changes by itself. library.json in that folder remembers which piece and version each copy is.</summary>
    public class Library
    {
        public class Piece
        {
            public string title, group, note, from, license, use, picture; public string[] regions, soft; public int version = 1, triangles, light_triangles; public float wide, deep, tall; public JToken sway; public bool? shareable; public float? hold;
            public Dictionary<string, string> files = new Dictionary<string, string>(); public Dictionary<string, JObject> ground;
            [JsonIgnore] public string Id, Dir; [JsonIgnore] public string Name => Path.GetFileName(Dir);
            [JsonIgnore] public bool Light => files.ContainsKey("light"); [JsonIgnore] public string Picture => picture == null ? null : Path.Combine(Dir, picture);
            /// <summary>Full models that are heavy for something that stands in many places come as the light copy unless somebody asks for the full one.</summary>
            [JsonIgnore] public bool Heavy => Light && triangles > 20000;
        }
        /// <summary>A copy in one course. file = its name there (null for ground), sha = what it was when it was copied.</summary>
        public class Copy { public string piece, name, file, title, from, license, sha, use; public int version; public bool light; public string[] files; }
        public const string Record = "library.json", Notes = "Library pieces.txt", Card = "piece.json";
        public static readonly string[] Groups = { "trees", "shrubs", "flowers", "grasses", "rocks", "deadwood", "buildings", "vehicles", "course-items", "ground" };
        public readonly string Home; public Library(string home) { Home = home; }
        public readonly List<string> Problems = new List<string>();

        /// <summary>Everything on the shelf. A piece that can't be read is told and left out.</summary>
        public List<Piece> All()
        {
            Problems.Clear(); var o = new List<Piece>(); if (!Directory.Exists(Home)) return o;
            foreach (var g in Directory.GetDirectories(Home)) foreach (var d in Directory.GetDirectories(g))
            {
                string f = Path.Combine(d, Card), id = Path.GetFileName(g) + "/" + Path.GetFileName(d); if (!File.Exists(f)) continue;
                try
                {
                    var p = JsonConvert.DeserializeObject<Piece>(File.ReadAllText(f)) ?? throw new Exception("it is empty"); p.Dir = d; p.Id = id; p.group = Path.GetFileName(g); p.title ??= p.Name; p.regions ??= new string[0]; p.files ??= new Dictionary<string, string>();
                    foreach (var x in p.files.Values.Concat(p.ground == null ? new string[0] : p.ground.Values.SelectMany(s => new[] { (string)s["picture"], (string)s["bumps"] }).Where(s => s != null)).Append(p.picture).Where(s => s != null)) if (Path.GetFileName(x) != x) throw new Exception($"\"{x}\" has to be a file in its own folder"); else if (x != p.picture && !File.Exists(Path.Combine(d, x))) throw new Exception($"\"{x}\" is missing");
                    if (p.ground == null && !p.files.ContainsKey("full")) throw new Exception("it names no full model"); if (p.picture != null && !File.Exists(p.Picture)) p.picture = null; o.Add(p);
                }
                catch (Exception e) when (!(e is OutOfMemoryException)) { Problems.Add($"{id} can't be used: {e.Message}"); }
            }
            int Order(Piece p) { int i = Array.IndexOf(Groups, p.group); return i < 0 ? 99 : i; } return o.OrderBy(Order).ThenBy(p => p.group, StringComparer.Ordinal).ThenBy(p => p.title, StringComparer.OrdinalIgnoreCase).ToList();
        }
        public Piece Find(string id) => All().FirstOrDefault(p => p.Id == id) ?? throw new Exception($"There is no piece \"{id}\" in the library.");

        // ---- What a course has from it ----
        public static List<Copy> Of(string course)
        {
            string f = Path.Combine(Own.Dir(course), Record); if (!File.Exists(f)) return new List<Copy>(); try { return JsonConvert.DeserializeObject<List<Copy>>(File.ReadAllText(f))?.Where(c => c?.piece != null && (c.file == null || Path.GetFileName(c.file) == c.file) && (c.files ?? new string[0]).All(x => x != null && Path.GetFileName(x) == x)).ToList() ?? new List<Copy>(); } catch (JsonException e) { throw new Exception($"{Record} in the {Own.Folder} folder of this course can't be read: {e.Message}"); }
        }
        static void Remember(string course, List<Copy> l)
        {
            string d = Own.Dir(course); Write(Path.Combine(d, Record), JsonConvert.SerializeObject(l, Formatting.Indented, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore }));
            Write(Path.Combine(d, Notes), "These came from the shared library.\r\n\r\n" + string.Concat(l.Select(c => $"{c.title} ({c.name}), version {c.version}{(c.light ? ", light" : "")}\r\n  From: {c.from ?? "not noted"}\r\n  Use: {c.license ?? "not noted, so check before you share it"}\r\n\r\n")));
        }
        static void Write(string f, string s) { string t = f + ".new"; File.WriteAllText(t, s); if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f); }
        static JObject Look(string course) { string f = Path.Combine(Own.Dir(course), Own.Main); try { return File.Exists(f) ? JObject.Parse(File.ReadAllText(f)) : new JObject(); } catch (JsonException e) { throw new Exception($"{Own.Main} in the {Own.Folder} folder of this course can't be read. Put it right first: {e.Message}"); } }
        static void Keep(string course, JObject j) => Write(Path.Combine(Own.Dir(course), Own.Main), Own.Text(j));
        static JObject Part(JObject of, string key) { if (!(of[key] is JObject p)) of[key] = p = new JObject(); return p; }
        static string Sha(string f) { using var h = SHA256.Create(); using var s = File.OpenRead(f); return string.Concat(h.ComputeHash(s).Select(b => b.ToString("x2"))); }
        static string Slug(string s) => Regex.Replace((s ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        static int Places(JObject look, string name) => (look["objects"]?[name]?["at"] as JArray)?.Count ?? 0;

        /// <summary>Copies a piece into a course. at = places as x, z, size, turn; trees = the kind of the course's own trees it stands in for. A piece the course already has only gets the new places. light = null leaves the choice to the piece.</summary>
        public Copy Use(string course, string id, bool? light = null, IList<float[]> at = null, string trees = null)
        {
            var p = Find(id); float half = CourseFile.Load(course).size / 2; bool thing = p.ground == null && p.use == null; if (!thing && (at?.Count > 0 || trees != null)) throw new Exception($"{p.title} is for the {(p.ground != null ? "ground" : p.use == "marker" ? "tees" : "pins")} of the whole course, so it takes no places.");
            foreach (var a in at ?? new float[0][]) { if (a == null || a.Length < 2 || a.Length > 5 || a.Any(v => float.IsNaN(v) || float.IsInfinity(v))) throw new Exception("Each place is [x, z, size, turn], and the last two can be left out."); if (Mathf.Abs(a[0]) > half || Mathf.Abs(a[1]) > half) throw new Exception($"{a[0]:0.#}, {a[1]:0.#} is past the edge of the land, which reaches {half:0} metres from the middle."); }
            if (trees != null && !Own.Woods.Contains(trees)) throw new Exception($"Trees can be {string.Join(", ", Own.Woods)}."); if (light == true && !p.Light) light = false;
            var look = Look(course); var all = Of(course); Directory.CreateDirectory(Own.Dir(course)); var had = all.FirstOrDefault(c => c.piece == id); Copy now;
            if (p.ground != null) { if (had != null) Off(look, course, had); now = Lay(p, look, course); }
            else
            {
                now = had ?? new Copy { piece = id, name = Free(p.Name, look, course), use = p.use }; bool want = light ?? had?.light ?? p.Heavy; if (had == null || want != had.light || !File.Exists(Path.Combine(Own.Dir(course), had.file))) { if (had != null && Changed(course, had)) throw new Exception($"\"{had.name}\" was changed in this course, so the library leaves it alone. Take it out first to get the library's own again."); Fetch(p, now, course, want); }
                if (p.use == "marker") { all.RemoveAll(c => c.use == "marker" && c != now && Off(look, course, c)); Part(Part(look, "tees"), "all")["model"] = now.file; }
                else if (p.use == "flagstick") { all.RemoveAll(c => c.use == "flagstick" && c != now && Off(look, course, c)); Part(look, "flag")["stick"] = now.file; }
                else
                {
                    var t = Part(Part(look, "objects"), now.name); if (had == null || t["model"] == null) { t["model"] = now.file; if (p.sway != null && p.sway.Type != JTokenType.Null) t["sway"] = p.sway.DeepClone(); if (p.hold != null) t["hold"] = p.hold; if (p.soft != null) t["soft"] = new JArray(p.soft); } if (!(t["at"] is JArray l)) t["at"] = l = new JArray();
                    foreach (var a in at ?? new float[0][]) l.Add(new JArray(a.Select((v, i) => Math.Round(v, i == 2 ? 3 : i == 3 ? 1 : 2)))); if (trees != null) { var w = Part(look, "trees"); var n = w[trees] is JArray q ? q : w[trees] != null ? new JArray(w[trees]) : new JArray(); if (n.All(x => (string)x != now.name)) n.Add(now.name); w[trees] = n; }
                }
            }
            if (had == null || p.ground != null) { all.Remove(had); all.Add(now); } Keep(course, look); Remember(course, all); return now;
        }
        /// <summary>A name that is not taken by anything else in the look folder.</summary>
        static string Free(string n, JObject look, string course) { string d = Own.Dir(course); bool Taken(string x) => look["objects"]?[x] != null || File.Exists(Path.Combine(d, x + ".glb")); if (!Taken(n)) return n; int i = 2; while (Taken(n + "-" + i)) i++; return n + "-" + i; }
        static void Fetch(Piece p, Copy c, string course, bool light)
        {
            string file = c.name + ".glb", to = Path.Combine(Own.Dir(course), file); File.Copy(Path.Combine(p.Dir, p.files[light ? "light" : "full"]), to, true); Tell(c, p); c.file = file; c.light = light; c.sha = Sha(to);
        }
        static void Tell(Copy c, Piece p) { c.title = p.title; c.from = p.from; c.license = p.license; c.version = p.version; }
        static Copy Lay(Piece p, JObject look, string course)
        {
            var c = new Copy { piece = p.Id, name = p.Name, use = "ground" }; Tell(c, p); var files = new List<string>(); var g = Part(look, "ground");
            foreach (var (kind, soil) in p.ground.Select(k => (k.Key, (JObject)k.Value.DeepClone()))) { foreach (var x in new[] { "picture", "bumps" }) if ((string)soil[x] is string f) { string n = $"{p.Name}-{kind}{(x == "bumps" ? "_bumps" : "")}{Path.GetExtension(f)}"; File.Copy(Path.Combine(p.Dir, f), Path.Combine(Own.Dir(course), n), true); soil[x] = n; files.Add(n); } g[kind] = soil; }
            c.files = files.ToArray(); return c;
        }
        /// <summary>Was the copy worked on in this course since it came from the library?</summary>
        public static bool Changed(string course, Copy c) { if (c.file == null) return false; string f = Path.Combine(Own.Dir(course), c.file); return File.Exists(f) && Sha(f) != c.sha; }
        static bool Off(JObject look, string course, Copy c)
        {
            string d = Own.Dir(course); if (c.use == "ground") { if (look["ground"] is JObject g) foreach (var s in g.Properties().Where(s => c.files.Contains((string)s.Value["picture"]) || c.files.Contains((string)s.Value["bumps"])).ToList()) s.Remove(); foreach (var f in c.files) File.Delete(Path.Combine(d, f)); return true; }
            if (c.use == "marker") { if (look["tees"] is JObject t) foreach (var s in t.Properties().Where(s => (string)s.Value["model"] == c.file).ToList()) { ((JObject)s.Value).Remove("model"); if (!s.Value.HasValues) s.Remove(); } } else if (c.use == "flagstick") { if (look["flag"] is JObject f && (string)f["stick"] == c.file) { f.Remove("stick"); if (!f.HasValues) look.Remove("flag"); } }
            else { (look["objects"] as JObject)?.Remove(c.name); if (look["trees"] is JObject w) foreach (var s in w.Properties().ToList()) { var left = (s.Value is JArray a ? a.Select(x => (string)x) : new[] { (string)s.Value }).Where(x => x != c.name).ToArray(); if (left.Length == 0) s.Remove(); else s.Value = new JArray(left); } }
            File.Delete(Path.Combine(d, c.file)); return true;
        }
        /// <summary>Takes a piece out of a course again, with all its places. Says how many it stood in.</summary>
        public static int TakeOut(string course, string id)
        {
            var all = Of(course); var c = all.FirstOrDefault(x => x.piece == id) ?? throw new Exception("This course does not have that piece."); var look = Look(course); int n = c.file != null && c.use == null ? Places(look, c.name) : 0; Off(look, course, c); all.Remove(c); Keep(course, look); Remember(course, all); return n;
        }
        /// <summary>In how many places each piece stands on a course.</summary>
        public static int Stands(string course, Copy c) => c.use != null ? 1 : Places(Look(course), c.name);

        /// <summary>The kinds of the course's own trees that a piece stands in for.</summary>
        public static List<string> For(string course, Copy c) => Look(course)["trees"] is JObject w ? w.Properties().Where(s => (s.Value is JArray a ? a.Select(x => (string)x) : new[] { (string)s.Value }).Contains(c.name)).Select(s => s.Name).ToList() : new List<string>();
        /// <summary>The copies of a course that the library has a newer version of. own = changed in the course, so they stay as they are.</summary>
        public List<(Copy copy, Piece piece, bool own)> Newer(string course) { var all = All(); return Of(course).Select(c => (c, all.FirstOrDefault(p => p.Id == c.piece))).Where(x => x.Item2 != null && x.Item2.version > x.c.version).Select(x => (x.c, x.Item2, Changed(course, x.c))).ToList(); }
        /// <summary>Brings the newer versions in. The places stay.</summary>
        public List<string> Renew(string course)
        {
            var l = new List<string>(); var all = Of(course); var look = Look(course); foreach (var (c0, p, own) in Newer(course)) { if (own) continue; var c = all.First(x => x.piece == c0.piece); if (p.ground != null) { Off(look, course, c); all[all.IndexOf(c)] = Lay(p, look, course); } else Fetch(p, c, course, c.light && p.Light); l.Add($"{p.title} is version {p.version} now"); }
            if (l.Count > 0) { Keep(course, look); Remember(course, all); } return l;
        }

        // ---- From a course to the shelf ----
        /// <summary>Puts an object from a course's look folder on the shelf, or a new version of one that is there. The course keeps its own.</summary>
        public Piece Add(string course, string name, string group, string title, string[] regions, string from, string license)
        {
            var own = Own.Read(course); if (own == null || !own.Things.TryGetValue(name, out var t)) throw new Exception($"This course has no object of its own called \"{name}\"." + (own?.Things.Count > 0 ? " It has " + string.Join(", ", own.Things.Keys) + "." : "")); if (!Groups.Contains(group) || group == "ground") throw new Exception($"The group can be {string.Join(", ", Groups.Where(g => g != "ground"))}.");
            string src = Path.Combine(Own.Dir(course), t.model), slug = Slug(title ?? name); if (slug == "") throw new Exception("The piece needs a name."); var s = Glb.Read(File.ReadAllBytes(src), true); if (s.Pieces.All(p => p.T.Length == 0)) throw new Exception($"{t.model} has no faces in it.");
            string dir = Path.Combine(Home, group, slug), card = Path.Combine(dir, Card); var old = File.Exists(card) ? JsonConvert.DeserializeObject<Piece>(File.ReadAllText(card)) : null; var j = old == null ? new JObject() : JObject.Parse(File.ReadAllText(card)); string sha = t.size == 1 ? Sha(src) : null; if (old != null && sha != null && (string)j["sha"]?["full"] == sha) throw new Exception($"\"{old.title}\" in the library is already the same.");
            int v = (old?.version ?? 0) + 1; Directory.CreateDirectory(dir); string full = $"v{v}-full.glb"; if (t.size == 1) File.Copy(src, Path.Combine(dir, full), true); else { foreach (var p in s.Pieces) p.V = p.V.Select(q => q * t.size).ToArray(); File.WriteAllBytes(Path.Combine(dir, full), Glb.Writer.Keep(s)); }
            var by = s.Pieces.Where(p => p.T.Length > 0).GroupBy(p => Own.Level(p.Name)).OrderBy(g => g.Key).ToList(); int Tris(IEnumerable<Glb.Piece> g) => g.Sum(p => p.T.Length / 3); var pts = by[0].SelectMany(p => p.V).ToList(); var files = new JObject { ["full"] = full }; var shas = new JObject { ["full"] = Sha(Path.Combine(dir, full)) }; j.Remove("light_triangles");
            // The next step of detail, if the model has one, is its light copy
            if (by.Count > 1) { var o = new Glb.Scene(); o.Paints.AddRange(s.Paints); o.Pieces.AddRange(by.Skip(1).SelectMany(g => g)); string n = $"v{v}-light.glb"; File.WriteAllBytes(Path.Combine(dir, n), Glb.Writer.Keep(o)); files["light"] = n; shas["light"] = Sha(Path.Combine(dir, n)); j["light_triangles"] = Tris(by[1]); }
            j["title"] = title ?? old?.title ?? name; j["group"] = group; if (regions != null || old == null) j["regions"] = new JArray(regions ?? new string[0]); j["version"] = v; j["wide"] = Math.Round(pts.Max(p => p.x) - pts.Min(p => p.x), 2); j["deep"] = Math.Round(pts.Max(p => p.z) - pts.Min(p => p.z), 2); j["tall"] = Math.Round(pts.Max(p => p.y), 2); j["triangles"] = Tris(by[0]);
            if (t.sway != null && t.sway.Type != JTokenType.Null) j["sway"] = t.sway.DeepClone(); if (t.hold != null) j["hold"] = t.hold; if (t.soft != null) j["soft"] = new JArray(t.soft); j["from"] = from ?? CourseFile.Load(course).name; j["license"] = license ?? "Not noted. Check where it came from before you share it."; j["shareable"] = license != null; j["files"] = files; j["sha"] = shas; j.Remove("picture");
            Write(card, j.ToString()); return Find(group + "/" + slug);
        }
        /// <summary>Made on first use, with a text that says how it works.</summary>
        public string Start() { Directory.CreateDirectory(Home); foreach (var g in Groups) Directory.CreateDirectory(Path.Combine(Home, g)); File.WriteAllText(Path.Combine(Home, "How this library works.txt"), Help); return Home; }
        public const string Help = @"THE SHARED COURSE LIBRARY

Trees, plants, rocks, buildings, cars and ground that every course can use.

Each piece has a folder of its own, inside the folder of its group:

  trees/fir-tall-a/piece.json      Its name, size, source and license
  trees/fir-tall-a/v1-full.glb     The full model
  trees/fir-tall-a/v1-light.glb    A lighter one, for things that stand in many places
  trees/fir-tall-a/picture.jpg     What the library page shows

A course gets a copy in its own look folder. Changing the library never changes a course
by itself: the library page of the course offers newer versions.

A model is in metres, stands on 0, 0, 0 and has Y up, as Blender writes it.
For a new version, add v2-full.glb, name it in piece.json and raise ""version"".
";
    }
}
