using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace HomeRange.Course
{
    /// <summary>What a designer brought along for one course: trees and other objects, flags, tee markers, and pictures for the ground. It lies in the course's folder
    /// under "look": a few files with fixed names, and look.json for everything else. A course without that folder looks as it always did.
    /// Anything wrong in it is told in words and left out; the rest still works.</summary>
    public class Own
    {
        // ---- What look.json can say ----
        /// <summary>One kind of ground. size = metres that the picture covers. blade = height and width in millimetres, cover = share of the ground they grow on (0-1), lean 0-1.</summary>
        public class Soil { public string picture, bumps, color; public float? size, bump, bladeHeight, bladeWidth, cover, lean, stripes; }
        public class Flag { public string picture, color, stick, pole; public float width = .62f, height = .42f, top = 2.35f; public bool cloth = true, mirror = false; }
        public class Tee { public string model, color; }
        /// <summary>at = x, z, size, turn (degrees), metres above the ground; the last three can be left out. soft = the materials a ball falls through, such as leaves. hold = how well those stop it. sway = true, false, or how freely it moves for what it is, 0-1.</summary>
        public class Thing { public string model; public float size = 1; public JToken sway; public float? hold; public string[] soft; public float[][] at; [JsonIgnore] public float? Sway => sway == null ? null : sway.Type == JTokenType.Boolean ? ((bool)sway ? 1 : 0) : sway.Type == JTokenType.Integer || sway.Type == JTokenType.Float ? Mathf.Clamp01((float)sway) : (float?)null; }
        public Flag Pin { get; private set; }
        public readonly Dictionary<string, Tee> Tees = new Dictionary<string, Tee>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, Soil> Ground = new Dictionary<string, Soil>();
        public readonly Dictionary<string, Thing> Things = new Dictionary<string, Thing>();
        public readonly Dictionary<string, string[]> Trees = new Dictionary<string, string[]>();
        public readonly List<string> Problems = new List<string>();
        public const string Folder = "look", Main = "look.json";
        /// <summary>Kinds of ground that can have a picture of their own.</summary>
        public static readonly string[] Kinds = { "rough", "fairway", "green", "sand", "woodland", "fringe", "tee", "semi", "native", "path", "beach", "lawn" };
        public static bool Turf(string kind) => kind != "sand" && kind != "woodland" && kind != "path" && kind != "beach";
        static readonly Dictionary<string, int[]> Wood = new Dictionary<string, int[]> { ["broadleaf"] = new[] { 0, 1 }, ["broadleaf_a"] = new[] { 0 }, ["broadleaf_b"] = new[] { 1 }, ["conifer"] = new[] { 2 }, ["shrub"] = new[] { 3 }, ["cypress"] = new[] { 4 } };
        /// <summary>The kinds of a course's own trees that an object can stand in for.</summary>
        public static IEnumerable<string> Woods => Wood.Keys;
        /// <summary>The step of detail that the name of a part speaks of: 0 up close.</summary>
        public static int Level(string part) => Step.Match(part ?? "") is var m && m.Success ? int.Parse(m.Groups[1].Value) : 0;
        public static string Dir(string course) => Path.Combine(course, Folder);
        readonly string dir; Own(string dir) { this.dir = dir; }

        /// <summary>The look of a course, or null when it has none. Touches no scene, so it can also be used just to check one.</summary>
        public static Own Read(string course)
        {
            string dir = Dir(course); if (!Directory.Exists(dir)) return null; var o = new Own(dir); JObject j = new JObject(); string f = Path.Combine(dir, Main);
            if (File.Exists(f)) try { j = JObject.Parse(File.ReadAllText(f)); } catch (Exception e) when (e is JsonException || e is IOException) { o.Problems.Add($"{Main} can't be read: {e.Message}"); }
            void Each<T>(string part, Action<string, T> use) { if (j[part] == null) return; if (!(j[part] is JObject all)) { o.Problems.Add($"\"{part}\" in {Main} has to be a list of names in curly brackets."); return; } foreach (var p in all.Properties()) try { use(p.Name, p.Value.ToObject<T>()); } catch (Exception e) when (e is JsonException || e is ArgumentException || e is FormatException || e is OverflowException) { o.Problems.Add($"\"{p.Name}\" under \"{part}\" can't be read: {e.Message}"); } }
            foreach (var p in j.Properties()) if (!new[] { "flag", "tees", "ground", "objects", "trees", "note" }.Contains(p.Name)) o.Problems.Add($"\"{p.Name}\" in {Main} means nothing. It can have flag, tees, ground, objects and trees.");
            try { o.Pin = j["flag"]?.ToObject<Flag>(); } catch (Exception e) when (e is JsonException || e is ArgumentException || e is FormatException) { o.Problems.Add("\"flag\" can't be read: " + e.Message); }
            string stick = o.Find("flagstick", ".glb"), cloth = o.Find("flag", ".png", ".jpg", ".jpeg"); if (o.Pin == null && (stick != null || cloth != null)) o.Pin = new Flag(); if (o.Pin != null) { o.Pin.stick = o.Good(o.Pin.stick, "flag", ".glb") ?? stick; o.Pin.picture = o.Good(o.Pin.picture, "flag", ".png", ".jpg", ".jpeg") ?? cloth; o.Pin.width = Mathf.Clamp(o.Pin.width, .1f, 2); o.Pin.height = Mathf.Clamp(o.Pin.height, .1f, 1.5f); o.Pin.top = Mathf.Clamp(o.Pin.top, .5f, 5); o.Color(o.Pin.color, "flag"); o.Color(o.Pin.pole, "flag"); }
            Each<Tee>("tees", (n, t) => { if (t == null) return; t.model = o.Good(t.model, n, ".glb"); o.Color(t.color, n); o.Tees[n] = t; }); foreach (var m in Directory.GetFiles(dir, "marker*.glb").Select(Path.GetFileName)) { string n = Path.GetFileNameWithoutExtension(m).Substring(6).Trim('-', '_', ' '); if (n == "") n = "all"; if (!o.Tees.TryGetValue(n, out var t)) o.Tees[n] = t = new Tee(); t.model ??= m; }
            Each<Soil>("ground", (n, s) => { n = Kind(n); if (!Kinds.Contains(n)) { o.Problems.Add($"\"{n}\" is not a kind of ground. It can be {string.Join(", ", Kinds)}."); return; } if (s != null) o.Ground[n] = s; });
            foreach (var n in Kinds) { string p = o.Find(n, ".png", ".jpg", ".jpeg") ?? (n == "sand" ? o.Find("bunker", ".png", ".jpg", ".jpeg") : null), b = o.Find(n + "_bumps", ".png", ".jpg", ".jpeg"); if (!o.Ground.TryGetValue(n, out var s)) { if (p == null && b == null) continue; o.Ground[n] = s = new Soil(); } s.picture = o.Good(s.picture, n, ".png", ".jpg", ".jpeg") ?? p; s.bumps = o.Good(s.bumps, n, ".png", ".jpg", ".jpeg") ?? b; o.Color(s.color, n); }
            Each<Thing>("objects", (n, t) => { if (t == null) return; if (t.model == null) t.model = n + ".glb"; t.model = o.Good(t.model, n, ".glb"); if (t.model == null) return; int bad = 0; t.at = (t.at ?? new float[0][]).Where(a => { bool ok = a != null && a.Length >= 2 && a.Length <= 5 && a.All(v => !float.IsNaN(v) && !float.IsInfinity(v)); if (!ok) bad++; return ok; }).ToArray(); if (bad > 0) o.Problems.Add($"{bad} of the places of \"{n}\" can't be read. Each is [x, z, size, turn, up], and the last three can be left out."); t.size = Mathf.Clamp(t.size, .01f, 100); o.Things[n] = t; });
            Each<JToken>("trees", (n, t) => { if (!Wood.ContainsKey(n)) { o.Problems.Add($"\"{n}\" under \"trees\" can be {string.Join(", ", Wood.Keys)}."); return; } var names = t is JArray a ? a.Select(x => (string)x).ToArray() : new[] { (string)t }; foreach (var x in names.Where(x => x == null || !o.Things.ContainsKey(x))) o.Problems.Add($"\"trees\" names \"{x}\", but there is no such object."); names = names.Where(x => x != null && o.Things.ContainsKey(x)).ToArray(); if (names.Length > 0) o.Trees[n] = names; });
            return o;
        }
        /// <summary>What it holds, in words.</summary>
        public string Summary { get { var l = new List<string>(); if (Pin != null) l.Add("a flag"); if (Tees.Count > 0) l.Add("tee markers"); if (Ground.Count > 0) l.Add("ground for " + string.Join(", ", Ground.Keys)); if (Things.Count > 0) l.Add($"{Things.Count} kinds of objects in {Things.Values.Sum(t => t.at.Length)} places"); if (Trees.Count > 0) l.Add("own trees"); return l.Count == 0 ? "nothing in it yet" : string.Join(", ", l); } }
        static string Kind(string n) => n.ToLowerInvariant() switch { "bunker" => "sand", "first cut" or "firstcut" or "first_cut" => "semi", "tall grass" or "tall_grass" => "native", var k => k };
        string Find(string name, params string[] ends) => ends.Select(e => name + e).FirstOrDefault(f => File.Exists(Path.Combine(dir, f)));
        /// <summary>The file, if it lies in the look folder itself and is of the right type.</summary>
        string Good(string f, string of, params string[] ends)
        {
            if (string.IsNullOrWhiteSpace(f)) return null; if (Path.GetFileName(f) != f || f.IndexOfAny(new[] { '/', '\\', ':' }) >= 0) { Problems.Add($"\"{f}\" ({of}) has to be the name of a file in the {Folder} folder, without a path."); return null; }
            if (!ends.Contains(Path.GetExtension(f).ToLowerInvariant())) { Problems.Add($"\"{f}\" ({of}) has to be a {string.Join(" or ", ends)} file."); return null; } if (!File.Exists(Path.Combine(dir, f))) { Problems.Add($"\"{f}\" ({of}) is not in the {Folder} folder."); return null; } return f;
        }
        /// <summary>A colour such as #1f4fa8, or null.</summary>
        public Color? Color(string s, string of = null) { if (string.IsNullOrWhiteSpace(s)) return null; if (ColorUtility.TryParseHtmlString(s.StartsWith("#") || !Regex.IsMatch(s, "^[0-9a-fA-F]{6}$") ? s : "#" + s, out var c)) return c; if (of != null) Problems.Add($"\"{s}\" ({of}) is not a color. Write it like #1f4fa8."); return null; }

        // ---- Pictures ----
        readonly List<UnityEngine.Object> mine = new List<UnityEngine.Object>(); T Keep<T>(T o) where T : UnityEngine.Object { mine.Add(o); return o; }
        public Texture2D Picture(string f, bool plain = false)
        {
            if (f == null) return null; var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, plain) { name = f, wrapMode = TextureWrapMode.Repeat, anisoLevel = 8 }; bool ok = false; try { ok = t.LoadImage(File.ReadAllBytes(Path.Combine(dir, f)), false); } catch (IOException) { }
            if (ok && Mathf.Max(t.width, t.height) > 4096) { Problems.Add($"\"{f}\" is {t.width} by {t.height} pixels. Pictures can be 4096 at most."); ok = false; } else if (!ok) Problems.Add($"\"{f}\" is not a picture the game can read."); if (!ok) { UnityEngine.Object.Destroy(t); return null; }
            return Keep(t);
        }
        /// <summary>The middle colour of a picture, linear.</summary>
        public static Vector4 Average(Texture2D t) { int m = Mathf.Max(0, t.mipmapCount - 6); var p = t.GetPixels(m); Vector4 s = Vector4.zero; foreach (var c in p) s += (Vector4)c.linear; s /= p.Length; for (int i = 0; i < 3; i++) s[i] = Mathf.Max(s[i], .004f); s.w = 1; return s; }

        // ---- Models ----
        const int Things0 = 9, Marks0 = 10; public const int Mask = 1 << Things0 | 1 << Marks0;
        /// <summary>On everything of a designer that a ball can hit. met = its material and name, for the sound; said = what to call it.</summary>
        public class Stuff : MonoBehaviour { public string Met, Said; public bool Tree, Cloth; }
        static readonly Regex Leafy = new Regex(@"leaf|leaves|needle|frond|foliage|petal|blossom|flower|twig|hedge|grass|moss|ivy", RegexOptions.IgnoreCase), Hard = new Regex(@"fence|wire|net|mesh|metal|iron|steel|wood|glass|sign|rail|grate|chain|bark|trunk|stone|rock", RegexOptions.IgnoreCase), Step = new Regex(@"_?LOD(\d)", RegexOptions.IgnoreCase),
            Timber = new Regex(@"bark|trunk|branch|bough|twig|stem|stalk|wood|log|cane|root", RegexOptions.IgnoreCase), Grassy = new Regex(@"grass|fescue|reed|(?<!b)rush|sedge|wheat|marram|prairie", RegexOptions.IgnoreCase), Woody = new Regex(@"bush|shrub|hedge|gorse|heather|azalea|juniper|boxwood|laurel|rhodo|hydrangea|brush|bark|trunk|branch|bough|wood", RegexOptions.IgnoreCase), Needles = new Regex(@"needle|fir\b|pine|spruce|conifer|cypress", RegexOptions.IgnoreCase);
        /// <summary>One model, ready to be stood anywhere. body = its leaves at size 1; x, z = the middle of them.</summary>
        public class Shape
        {
            public string Name; public GameObject Model; public readonly List<(Mesh mesh, string met)> Solid = new List<(Mesh, string)>(); public bool Leaves, Sways; /// how far a small plant gives in the wind (0 = a tree, or no plant)
            public float Bend, Free = 1; public Plants.Body Body; public float X, Z, Top, Reach; public int Triangles;
        }
        readonly Dictionary<string, Shape> shapes = new Dictionary<string, Shape>(); GameObject shelf;
        /// <summary>Everything that stands on the course, by the name of its shape.</summary>
        public class Stand { public Shape shape; public float x, z, size, turn, up; }
        public readonly List<Stand> Stands = new List<Stand>(); Transform home; CourseArt art;

        Shape Get(string key, string file, Thing t)
        {
            if (shapes.TryGetValue(key, out var had)) return had; shapes[key] = null; Glb.Scene s; try { s = Glb.Read(File.ReadAllBytes(Path.Combine(dir, file)), true); } catch (Exception e) { Problems.Add($"{file}: {e.Message}"); return null; }
            if (s.Pieces.All(p => p.T.Length == 0)) { Problems.Add($"{file} has no faces in it."); return null; } var o = new Shape { Name = key }; int Level(Glb.Piece p) => Step.Match(p.Name) is var m && m.Success ? int.Parse(m.Groups[1].Value) : 0; bool Soft(int paint) { string n = paint >= 0 && paint < s.Paints.Count ? s.Paints[paint].Name ?? "" : ""; if (t?.soft != null) return t.soft.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase)); return Leafy.IsMatch(n) || paint >= 0 && paint < s.Paints.Count && s.Paints[paint].Cut > 0 && !Hard.IsMatch(n); }
            var pieces = s.Pieces.Where(p => p.T.Length > 0).ToList(); int first = pieces.Min(Level); var soft = pieces.Where(p => Level(p) == first && Soft(p.Paint)).SelectMany(p => p.V).ToArray(); var all = pieces.Where(p => Level(p) == first).SelectMany(p => p.V).ToArray(); o.Leaves = soft.Length > 0; o.Sways = t?.Sway is float free ? free > 0 : o.Leaves; o.Free = t?.Sway ?? 1; o.Top = all.Max(v => v.y); o.Reach = all.Max(v => new Vector2(v.x, v.z).magnitude); if (o.Leaves && o.Sways && o.Top <= Small) o.Bend = Mathf.Clamp(o.Free * Giving(key + " " + string.Join(" ", pieces.Select(p => p.Paint).Distinct().Where(i => i >= 0 && i < s.Paints.Count).Select(i => s.Paints[i].Name)), o.Top), .002f, 1); o.Triangles = pieces.Where(p => Level(p) == first).Sum(p => p.T.Length / 3);
            if (o.Leaves) { float Share(IEnumerable<float> q, float f) { var l = q.OrderBy(e => e).ToArray(); return l[(int)(f * (l.Length - 1))]; } o.X = soft.Average(v => v.x); o.Z = soft.Average(v => v.z); float top = Share(soft.Select(v => v.y), .995f), low = Share(soft.Select(v => v.y), .03f); if (top - low < .05f) low = top - .05f; o.Body = new Plants.Body(Mathf.Max(.02f, Share(soft.Select(v => Mathf.Sqrt((v.x - o.X) * (v.x - o.X) + (v.z - o.Z) * (v.z - o.Z))), .92f)), top, low, 0, Mathf.Clamp(t?.hold ?? (top < 3 ? 4 : 1), 0, 20)); }
            var paints = new Dictionary<int, Material>(); Material Look(int i) { if (paints.TryGetValue(i, out var m)) return m; var p = i >= 0 && i < s.Paints.Count ? s.Paints[i] : new Glb.Paint { Name = "plain", Color = new Color(.7f, .7f, .7f) }; return paints[i] = Paint(p, o, Soft(i)); } bool Still(int i) => i >= 0 && i < s.Paints.Count && Stays(s.Paints[i], Soft(i));
            var root = new GameObject(key); root.transform.SetParent(shelf.transform, false); var steps = new List<(Mesh mesh, Material[] mats)>(); var levels = pieces.GroupBy(Level).OrderBy(g => g.Key).ToList(); if (levels.Count > Most) levels.RemoveRange(Most - 1, levels.Count - Most); /* of more levels than that the last one still counts: it is the one for far away */ foreach (var g in levels) steps.Add(Join(key + " " + g.Key, g, Look, o, Soft, Still)); if (steps.Count == 1 && o.Leaves && o.Top > 2.5f) steps.Add(Far(o, steps[0].mesh, steps[0].mats));
            // Small things vanish when they are only a few pixels high; trees never before the game's own do
            float gone = o.Top > 2.5f ? .004f : .008f; var lods = new LOD[steps.Count]; for (int i = 0; i < steps.Count; i++) { var c = new GameObject("LOD" + i, typeof(MeshFilter), typeof(MeshRenderer)); c.transform.SetParent(root.transform, false); c.GetComponent<MeshFilter>().sharedMesh = steps[i].mesh; var r = c.GetComponent<MeshRenderer>(); r.sharedMaterials = steps[i].mats; lods[i] = new LOD(i == steps.Count - 1 ? gone : steps.Count == 2 ? .13f : steps.Count == 3 ? new[] { .34f, .12f }[i] : new[] { .55f, .28f, .12f }[i], new Renderer[] { r }) { fadeTransitionWidth = .15f }; }
            // Plants fade from one level to the next, as the game's own do. Other things are drawn by a shader that changes at once.
            var lg = root.AddComponent<LODGroup>(); if (o.Leaves && o.Sways) { lg.fadeMode = LODFadeMode.CrossFade; lg.animateCrossFading = false; } lg.SetLODs(lods); lg.RecalculateBounds(); o.Model = root;
            foreach (var g in pieces.Where(p => Level(p) == first && !Soft(p.Paint)).GroupBy(p => p.Paint)) { var v = new List<Vector3>(); var f = new List<int>(); foreach (var p in g) { int b = v.Count; v.AddRange(p.V); f.AddRange(p.T.Select(k => k + b)); } var m = Keep(new Mesh { name = key, indexFormat = IndexFormat.UInt32 }); m.SetVertices(v); m.SetTriangles(f, 0); m.RecalculateBounds(); string met = g.Key >= 0 && g.Key < s.Paints.Count ? s.Paints[g.Key].Name ?? "" : ""; if (o.Leaves && o.Top > 2.5f && Hits(met) == "hit_wall") met = "bark"; o.Solid.Add((m, met + ": " + key)); }
            bool told = o.Leaves && o.Sways && o.Top > Small && pieces.Any(p => p.W != null); if (told) foreach (var g in levels) { var foot = g.Where(p => p.W != null).SelectMany(p => p.V.Zip(p.W, (v, w) => (v, w))).Where(q => q.v.y < o.Top * .02f && new Vector2(q.v.x, q.v.z).magnitude < o.Reach * .2f).ToList(); if (foot.Count > 0 && foot.Average(q => q.w.x) > .15f) { Problems.Add($"{file}: the foot of the trunk moves in the wind. {Glb.Wind} has to be 0 there and 1 at the tips."); break; } }
            Debug.Log($"[own] {key}: {o.Triangles} triangles up close, {string.Join("/", steps.Select(q => q.mesh.triangles.Length / 3))} by level" + (o.Leaves && o.Sways ? ", fades" : ", no fades") + (!o.Sways ? ", stands still" : !o.Leaves ? ", sways by height" : o.Bend > 0 ? $", small plant, bends {o.Bend:0.00}" : told ? ", wind from the file" : ", wind worked out") + (steps.SelectMany(q => q.mats).Any(m => m.HasProperty("_Relief") && m.GetFloat("_Relief") > 0) ? ", bark relief" : ""));
            return shapes[key] = o;
        }
        static string Hits(string met) => HomeRange.App.Sounds.Hits(met);
        /// <summary>Plants lower than this bend like the grass around them; higher ones sway like trees. Most = how many levels of detail are drawn.</summary>
        const float Small = 2.5f; const int Most = 4;
        /// <summary>How far a small plant gives: grass a lot, woody bushes little, others by their height.</summary>
        static float Giving(string names, float top) => Grassy.IsMatch(names) ? .8f : Woody.IsMatch(names) ? .1f : Mathf.Lerp(.55f, .15f, Mathf.InverseLerp(.4f, 1.8f, top));
        /// <summary>Stone, metal and the like stand still, also as part of a plant, such as a pot.</summary>
        static bool Stays(Glb.Paint p, bool soft) => !soft && !Timber.IsMatch(p.Name ?? "") && (Hard.IsMatch(p.Name ?? "") || Regex.IsMatch(p.Name ?? "", "pot|brick|concrete|clay|ceramic|plastic", RegexOptions.IgnoreCase));
        /// <summary>All of a plant is drawn by one shader, so wood and leaves move and fade alike. Wood can have relief.</summary>
        Material Paint(Glb.Paint p, Shape o, bool soft)
        {
            Material m; bool plant = o.Leaves && o.Sways, wood = plant && !soft && p.Cut == 0 && !Stays(p, soft); float bend = plant && !Stays(p, soft) ? o.Bend : 0;
            if (o.Sways) { m = Keep(new Material(Foliage) { name = p.Name ?? "Own", enableInstancing = true }); m.SetFloat("_Through", soft ? .3f : 0); m.SetFloat("_Vary", !soft ? 0 : o.Bend > 0 ? .5f : .6f); m.SetFloat("_Far", 0); m.SetFloat("_Soft", bend); m.SetFloat("_Gloss", o.Bend > 0 ? .3f : Needles.IsMatch(o.Name + " " + p.Name) ? .45f : 1); m.SetTexture("_BaseMap", null); var b = wood ? Load(p.Bumps, true) : null; m.SetFloat("_Relief", b ? p.Relief : 0); if (b) { m.SetTexture("_BumpMap", b); m.SetFloat("_Gloss", .25f); } }
            else { m = Keep(new Material(art.model) { name = p.Name ?? "Own" }); m.SetColor("_Glow", p.Glow); m.SetFloat("_Metal", p.Metal); m.SetFloat("_Rough", p.Rough); }
            m.SetColor("_BaseColor", p.Color.gamma); m.SetFloat("_Cutoff", p.Cut); var t = Load(p.Picture, false); if (t) m.SetTexture("_BaseMap", t); return m;
        }
        readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>();
        /// <summary>A picture out of a model. The same picture in several models, such as the bark of a family of trees, is kept once.</summary>
        Texture2D Load(byte[] d, bool plain)
        {
            if (d == null) return null; string key; using (var h = System.Security.Cryptography.MD5.Create()) key = (plain ? "plain " : "") + Convert.ToBase64String(h.ComputeHash(d)); if (loaded.TryGetValue(key, out var t)) return t;
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true, plain); if (t.LoadImage(d, true)) { t.anisoLevel = 8; Keep(t); } else { UnityEngine.Object.Destroy(t); t = null; } return loaded[key] = t;
        }
        Material foliage; Material Foliage => foliage ? foliage : foliage = art.trees.Concat(art.plants.Select(p => p.prefab)).SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).First(m => m && m.shader.name == "HomeRange/Foliage");
        /// <summary>How far a spot of a tree goes with the wind when its file doesn't say: the trunk is stiff and gives more toward the top, and boughs give more the farther they reach out.
        /// It follows from the place alone, so wood, leaves and all levels of detail stay together.</summary>
        static float Gives(Vector3 p, float top) { float y = Mathf.Max(0, p.y), d = Mathf.Max(0, new Vector2(p.x, p.z).magnitude - .3f); return Mathf.Clamp01((float)(.5 * Math.Tanh(.094f * y * y / top) + .5 * Math.Tanh(.27f * d)) * Mathf.SmoothStep(0, 1, y / (.25f * top))); }
        (Mesh, Material[]) Join(string name, IEnumerable<Glb.Piece> from, Func<int, Material> look, Shape o, Func<int, bool> soft, Func<int, bool> still)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var give = new List<Vector2>(); var light = new List<float>(); bool plant = o.Leaves && o.Sways; var parts = new Dictionary<int, List<int>>(); foreach (var p in from)
            {
                int b = v.Count; v.AddRange(p.V); u.AddRange(p.U ?? new Vector2[p.V.Length]); if (p.N != null) n.AddRange(p.N); else { var q = new Vector3[p.V.Length]; for (int i = 0; i < p.T.Length; i += 3) { var c = Vector3.Cross(p.V[p.T[i + 1]] - p.V[p.T[i]], p.V[p.T[i + 2]] - p.V[p.T[i]]); for (int k = 0; k < 3; k++) q[p.T[i + k]] += c; } n.AddRange(q.Select(c => c.sqrMagnitude > 0 ? c.normalized : Vector3.up)); }
                bool fixed0 = still(p.Paint), leafy = soft(p.Paint); for (int i = 0; i < p.V.Length; i++) { bool told = p.W != null && o.Bend == 0; give.Add(fixed0 || o.Bend > 0 ? new Vector2(1, 0) : told ? new Vector2(1 + p.W[i].x, leafy ? p.W[i].y : 0) : new Vector2(1 + o.Free * Gives(p.V[i], o.Top), leafy ? .35f * o.Free : 0)); light.Add(told ? p.W[i].z : -1); }
                if (!parts.TryGetValue(p.Paint, out var t)) parts[p.Paint] = t = new List<int>(); t.AddRange(p.T.Select(k => k + b));
            }
            var m = Keep(new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }); m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); if (plant) m.SetUVs(1, give);
            // Leaves deep inside a crown lie in the shade of the others
            var d = o.Body; float half = Mathf.Max(.01f, (d.top - d.low) / 2); m.SetColors(v.Select((p, i) => { if (light[i] >= 0) return new Color(light[i], light[i], light[i], 1); if (!o.Leaves || o.Top < 2.5f) return UnityEngine.Color.white; float x = (p.x - o.X) / d.r, y = (p.y - d.low - half) / half, z = (p.z - o.Z) / d.r, k = Mathf.Lerp(.5f, 1, Mathf.Clamp01(Mathf.Sqrt(x * x + y * y + z * z))) * Mathf.Lerp(.82f, 1, Mathf.Clamp01(y * .5f + .5f)); return new Color(k, k, k, 1); }).ToList());
            m.subMeshCount = parts.Count; int at = 0; foreach (var t in parts.Values) m.SetTriangles(t, at++); m.RecalculateBounds(); return (m, parts.Keys.Select(look).ToArray());
        }
        /// <summary>From far away a tree is one picture of itself that turns toward whoever looks.</summary>
        (Mesh, Material[]) Far(Shape o, Mesh from, Material[] mats)
        {
            float wide = Mathf.Max(o.Reach, .1f) * 1.02f, tall = o.Top * 1.01f; int H = 512, W = Mathf.Clamp(Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(H * 2 * wide / tall)), 64, 1024); var rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var cb = new CommandBuffer(); cb.SetRenderTarget(rt); cb.ClearRenderTarget(true, true, UnityEngine.Color.clear);
            cb.SetViewProjectionMatrices(Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(new Vector3(0, 0, -500), Quaternion.identity, Vector3.one).inverse, Matrix4x4.Ortho(-wide, wide, 0, tall, .1f, 1000)); var flat = new List<Material>(); for (int i = 0; i < mats.Length; i++) { var m = new Material(art.model); m.SetTexture("_BaseMap", mats[i].GetTexture("_BaseMap")); m.SetColor("_BaseColor", mats[i].GetColor("_BaseColor")); m.SetFloat("_Cutoff", mats[i].GetFloat("_Cutoff")); flat.Add(m); cb.DrawMesh(from, Matrix4x4.identity, m, i, m.FindPass("Flat")); }
            Graphics.ExecuteCommandBuffer(cb); cb.Release(); var was = RenderTexture.active; RenderTexture.active = rt; var t = Keep(new Texture2D(W, H, TextureFormat.RGBA32, true) { name = o.Name + " far", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 }); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); foreach (var m in flat) UnityEngine.Object.Destroy(m);
            var px = t.GetPixels32(); long r = 0, g = 0, b = 0, n = 0; foreach (var c in px) if (c.a > 127) { r += c.r; g += c.g; b += c.b; n++; } if (n == 0) n = 1; var mean = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), 0); for (int i = 0; i < px.Length; i++) if (px[i].a < 128) px[i] = mean; t.SetPixels32(px); t.Apply(true);
            var q = Keep(new Mesh { name = o.Name + " far", vertices = new[] { new Vector3(-wide, 0, 0), new Vector3(wide, 0, 0), new Vector3(wide, tall, 0), new Vector3(-wide, tall, 0) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, normals = Enumerable.Repeat(Vector3.back, 4).ToArray(), colors = Enumerable.Repeat(UnityEngine.Color.white, 4).ToArray(), triangles = new[] { 0, 2, 1, 0, 3, 2 } }); q.bounds = new Bounds(new Vector3(0, tall / 2, 0), new Vector3(wide * 2, tall, wide * 2));
            var far = Keep(new Material(Foliage) { name = o.Name + " far", enableInstancing = true }); far.SetTexture("_BaseMap", t); far.SetColor("_BaseColor", UnityEngine.Color.white); far.SetFloat("_Cutoff", .4f); far.SetFloat("_Far", 1); far.SetFloat("_Vary", .6f); far.SetFloat("_Through", .3f); far.SetFloat("_Soft", 0); return (q, new[] { far });
        }

        // ---- On the course ----
        static uint Dice(float x, float z) { unchecked { uint h = (uint)Mathf.RoundToInt(x * 100) * 73856093u ^ (uint)Mathf.RoundToInt(z * 100) * 19349663u; h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h; } }
        /// <summary>Loads the models and takes over the trees of the course that they stand in for. What is left of those trees comes back.</summary>
        public float[][] Begin(CourseFile c, CourseArt art, Transform root)
        {
            this.art = art; home = new GameObject("Own things").transform; home.SetParent(root); shelf = new GameObject("Shapes"); shelf.transform.SetParent(home); shelf.SetActive(false); var free = home.gameObject.AddComponent<Free>(); free.Own = this; float half = c.size / 2; int off = 0;
            foreach (var (name, t) in Things.Select(p => (p.Key, p.Value))) { bool used = t.at.Length > 0 || Trees.Values.Any(v => v.Contains(name)); if (!used) continue; var s = Get(name, t.model, t); if (s == null) continue; foreach (var a in t.at) { if (Mathf.Abs(a[0]) > half || Mathf.Abs(a[1]) > half) { off++; continue; } Stands.Add(new Stand { shape = s, x = a[0], z = a[1], size = Mathf.Clamp(a.Length > 2 && a[2] > 0 ? a[2] : 1, .02f, 50) * t.size, turn = a.Length > 3 ? a[3] : 0, up = a.Length > 4 ? a[4] : 0 }); } }
            if (off > 0) Problems.Add($"{off} objects stand past the edge of the land and were left out."); var by = new Shape[5][]; foreach (var w in Trees) foreach (int k in Wood[w.Key]) by[k] = w.Value.Select(n => shapes.TryGetValue(n, out var s) ? s : null).Where(s => s != null).ToArray();
            var left = new List<float[]>(); foreach (var t in c.trees)
            {
                var of = by[(int)t[0]]; if (of == null || of.Length == 0) { left.Add(t); continue; } var s = of[Dice(t[1], t[2]) % (uint)of.Length]; float size = t[3] * Things[s.Name].size;
                // Beside a tee shot a tree may not take more room than the one the tee was cleared for
                if (Forest.Beside(c, t[1], t[2])) size = Mathf.Min(size, t[3] * Forest.Fit(new CourseArt.Look { r = Mathf.Max(.1f, s.Leaves ? s.Body.r : s.Reach), top = Mathf.Max(.1f, s.Top) }, (int)t[0], c, true)); Stands.Add(new Stand { shape = s, x = t[1], z = t[2], size = size, turn = t[4] });
            }
            foreach (var g in Stands.GroupBy(s => s.shape)) if ((long)g.Key.Triangles * g.Count() > 30000000 && g.Count() > 20) Problems.Add($"\"{g.Key.Name}\" has {g.Key.Triangles:#,0} triangles and stands {g.Count()} times. The game may run slowly; under 20,000 is better for a tree."); if (Stands.Count > 0) Debug.Log($"[own] {Stands.Count} things of {Stands.Select(s => s.shape).Distinct().Count()} shapes"); return left.ToArray();
        }
        /// <summary>Trees go through the terrain, which draws thousands of them well; the rest stands by itself.</summary>
        public IEnumerable<Stand> Growing => Stands.Where(s => s.shape.Sways && s.up == 0);
        /// <summary>Nothing of the wood grows through a building. Says whether anything went.</summary>
        public bool Clear(Func<float, float, bool> covered) => Stands.RemoveAll(s => s.shape.Leaves && s.up == 0 && covered(s.x, s.z)) > 0;
        public void Place(CourseBuilder land)
        {
            foreach (var s in Stands) { var at = new Vector3(s.x, land.Terrain.SampleHeight(new Vector3(s.x, 0, s.z)) + land.Terrain.transform.position.y + s.up, s.z); Solid(s.shape, at, Quaternion.Euler(0, s.turn, 0), s.size, home, Things0, s.shape.Leaves && s.shape.Top > 2.5f ? "a tree" : "the " + Words(s.shape.Name), s.shape.Leaves); if (s.shape.Sways && s.up == 0) continue; var o = UnityEngine.Object.Instantiate(s.shape.Model, at, Quaternion.Euler(0, s.turn, 0), home); o.name = s.shape.Name; o.transform.localScale = Vector3.one * s.size; }
            Physics.queriesHitBackfaces = true; Physics.SyncTransforms(); foreach (var p in Problems) Debug.LogWarning("[own] " + p);
        }
        static string Words(string s) => Regex.Replace(s, "[-_]+", " ").Trim();
        static void Solid(Shape s, Vector3 at, Quaternion turn, float size, Transform home, int layer, string said, bool tree)
        {
            foreach (var (mesh, met) in s.Solid) { var o = new GameObject(s.Name + " (solid)") { layer = layer }; o.transform.SetParent(home, false); o.transform.SetPositionAndRotation(at, turn); o.transform.localScale = Vector3.one * size; o.AddComponent<MeshCollider>().sharedMesh = mesh; var k = o.AddComponent<Stuff>(); k.Met = met; k.Said = said; k.Tree = tree; }
        }
        /// <summary>The nearest open ground for a ball that lies on or in something solid. Branches higher than a player don't count.</summary>
        public Vector3 Out(Vector3 p, CourseBuilder land)
        {
            const int M = 1 << Things0; bool In(float x, float z) { var g = new Vector3(x, land.HeightAt(x, z) + .0213f, z); return Physics.CheckSphere(g, .022f, M) || Physics.Raycast(g + Vector3.up * 2.2f, Vector3.down, 2.2f, M) || Physics.Raycast(g, Vector3.up, out var h, 120, M) && h.normal.y > .001f; }
            if (Stands.Count == 0 || !In(p.x, p.z)) return p; for (float r = .1f; r < 60; r *= 1.18f) for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8; var q = new Vector3(p.x + Mathf.Cos(a) * r, p.y, p.z + Mathf.Sin(a) * r); if (!In(q.x, q.z) && land.Made?.Covers(q.x, q.z) != true && land.Town?.Blocks(new Vector3(q.x, land.HeightAt(q.x, q.z) + .1f, q.z)) != true) return q; } return p;
        }

        // ---- Flags and tee markers ----
        /// <summary>The flag of this course on a pin, in place of the usual one.</summary>
        public void Raise(Transform g, CourseArt art)
        {
            this.art ??= art; Shape s = Pin.stick != null ? Get("flagstick", Pin.stick, null) : null; var pole = new GameObject("Flagstick"); pole.transform.SetParent(g, false); if (s != null) { Show(s, pole.transform, 1); foreach (var (mesh, met) in s.Solid) Mark(pole.transform, mesh, met, "the flagstick"); }
            else { var m = art.flagPole; if (Color(Pin.pole) is Color c) m = Tint(art.flagPole, c); void Rod(float y, float up, float r) { var o = GameObject.CreatePrimitive(PrimitiveType.Cylinder); UnityEngine.Object.Destroy(o.GetComponent<Collider>()); o.transform.SetParent(pole.transform, false); o.transform.localPosition = new Vector3(0, y, 0); o.transform.localScale = new Vector3(r * 2, up / 2, r * 2); o.GetComponent<Renderer>().sharedMaterial = m; } Rod((.4f + Pin.top + .05f) / 2, Pin.top - .35f, .0175f); Rod(.15f, .5f, .009f); var k = new GameObject("Rod") { layer = Marks0 }; k.transform.SetParent(pole.transform, false); var cap = k.AddComponent<CapsuleCollider>(); cap.radius = .012f; cap.height = Pin.top + .05f; cap.center = new Vector3(0, cap.height / 2, 0); var st = k.AddComponent<Stuff>(); st.Met = "metal: flagstick"; st.Said = "the flagstick"; }
            if (!Pin.cloth) return; var f = new GameObject("Flag", typeof(MeshFilter), typeof(MeshRenderer), typeof(FlagWave)) { layer = Marks0 }; f.transform.SetParent(g, false); f.transform.localPosition = new Vector3(0, Pin.top, 0); var w = f.GetComponent<FlagWave>(); w.Wide = Pin.width; w.Tall = Pin.height; w.Sides = !Pin.mirror; f.GetComponent<Renderer>().sharedMaterial = Cloth(); var b = f.AddComponent<BoxCollider>(); b.size = new Vector3(Pin.width, Pin.height, .03f); b.center = new Vector3(Pin.width / 2, -Pin.height / 2, 0); var c2 = f.AddComponent<Stuff>(); c2.Met = "flag: cloth"; c2.Said = "the flag"; c2.Cloth = true;
        }
        Material cloth; Material Cloth() { if (cloth) return cloth; cloth = Keep(new Material(art.model) { name = "Own flag" }); var t = Picture(Pin.picture); if (t) { t.wrapMode = TextureWrapMode.Clamp; cloth.SetTexture("_BaseMap", t); cloth.SetFloat("_Cutoff", .5f); } cloth.SetFloat("_Rough", 1); cloth.SetFloat("_Cull", 2); cloth.SetColor("_BaseColor", Color(Pin.color) ?? (t ? UnityEngine.Color.white : new Color(.80f, .07f, .06f))); return cloth; }
        readonly Dictionary<(Material, Color), Material> tints = new Dictionary<(Material, Color), Material>(); Material Tint(Material m, Color c) { if (!tints.TryGetValue((m, c), out var o)) tints[(m, c)] = o = Keep(new Material(m) { color = c }); return o; }
        void Show(Shape s, Transform at, float size) { var o = UnityEngine.Object.Instantiate(s.Model, at, false); o.name = s.Name; o.transform.localScale = Vector3.one * size; }
        static void Mark(Transform at, Mesh mesh, string met, string said) { var o = new GameObject("Solid") { layer = Marks0 }; o.transform.SetParent(at, false); o.AddComponent<MeshCollider>().sharedMesh = mesh; var k = o.AddComponent<Stuff>(); k.Met = met; k.Said = said; }
        public Tee Markers(string set) => set != null && Tees.TryGetValue(set, out var t) || Tees.TryGetValue("all", out t) ? t : null;
        /// <summary>One tee marker, standing at at. Without a model it is the usual ball in the course's color.</summary>
        public void Marker(Tee t, Transform at, Color usual)
        {
            var s = t.model != null ? Get("marker " + t.model, t.model, null) : null; if (s != null) { Show(s, at, 1); foreach (var (mesh, met) in s.Solid) Mark(at, mesh, met, "a tee marker"); return; }
            var o = GameObject.CreatePrimitive(PrimitiveType.Sphere); o.name = "Marker"; o.layer = Marks0; o.transform.SetParent(at, false); o.transform.localPosition = new Vector3(0, .06f, 0); o.transform.localScale = Vector3.one * .16f; o.GetComponent<Renderer>().sharedMaterial = Tint(art.sign, Color(t.color) ?? usual); var k = o.AddComponent<Stuff>(); k.Met = "wood: marker"; k.Said = "a tee marker";
        }
        class Free : MonoBehaviour { public Own Own; void OnDestroy() { foreach (var o in Own.mine) if (o) Destroy(o); Own.mine.Clear(); } }

        // ---- To and from Blender ----
        public const string Name = Glb.Ours + "own ", Stick = Glb.Ours + "flagstick", Marks = Glb.Ours + "marker";
        /// <summary>Is this an object of a designer's own that the game places, and not a part of the land?</summary>
        public static bool Is(string n) => n.StartsWith(Name, StringComparison.OrdinalIgnoreCase) || n.StartsWith(Stick, StringComparison.OrdinalIgnoreCase) || n.StartsWith(Marks, StringComparison.OrdinalIgnoreCase);
        static string Slug(string s) => Regex.Replace(s.ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-'); static string Bare(string n) => Regex.Replace(n.Trim(), @"\.\d{3,}$", "");
        /// <summary>Puts the shapes and all their places in a file for Blender. h = the ground there. Says how many.</summary>
        public static int Export(string course, Glb.Writer w, Func<float, float, float> h, CourseFile c)
        {
            var o = Read(course); if (o == null) return 0; int n = 0; Glb.Scene Open(string f) { try { return Glb.Read(File.ReadAllBytes(Path.Combine(o.dir, f)), true); } catch (Exception) { return null; } }
            // Pieces from the library that stand nowhere yet wait in a row south of the land, to be copied from there
            var shelf = Shelved(course); float row = -c.size / 2 + 5;
            foreach (var (name, t) in o.Things.Select(p => (p.Key, p.Value))) { var s = Open(t.model); if (s == null) continue; if (t.at.Length == 0) { if (shelf.Contains(t.model)) { float r = Mathf.Max(1, s.Pieces.Where(p => p.V.Length > 0).Max(p => p.V.Max(v => new Vector2(v.x, v.z).magnitude))) * t.size; row += r; var q = new Vector2(row, -c.size / 2 - 20 - r); w.Group(Name + name, w.Shape(s, t.size), new Vector3(q.x, h(q.x, -c.size / 2 + 1), q.y), 0, 1); row += r + 2; } continue; } var parts = w.Shape(s, t.size); foreach (var a in t.at) { w.Group(Name + name, parts, new Vector3(a[0], h(a[0], a[1]) + (a.Length > 4 ? a[4] : 0), a[1]), a.Length > 3 ? a[3] : 0, a.Length > 2 && a[2] > 0 ? a[2] : 1); n++; } }
            var one = c.holes[0]; void Beside(string f, string name, float[] by, float off) { var s = f == null ? null : Open(f); if (s == null) return; w.Group(name, w.Shape(s, 1), new Vector3(by[0] + off, h(by[0] + off, by[1]), by[1]), 0, 1); n++; } Beside(o.Pin?.stick, Stick, one.pin, 3); float at = 4; foreach (var t in o.Tees) Beside(t.Value.model, Marks + (t.Key == "all" ? "" : " " + t.Key), one.tees.Values.First(), at++); return n;
        }
        static HashSet<string> Shelved(string course) { try { return new HashSet<string>(Library.Of(course).Where(c => c.file != null).Select(c => c.file)); } catch (Exception) { return new HashSet<string>(); } }
        /// <summary>Is this still the model that the file holds? Then the file is better than what a trip through Blender made of it, and the library can still renew it.</summary>
        static bool Still(string file, float size, byte[] now)
        {
            if (!File.Exists(file)) return false; try { var a = Glb.Read(File.ReadAllBytes(file), true); var b = Glb.Read(now, true); (Vector3 lo, Vector3 hi) Box(Glb.Scene s, float k) { var v = s.Pieces.SelectMany(p => p.V).ToList(); return (new Vector3(v.Min(p => p.x), v.Min(p => p.y), v.Min(p => p.z)) * k, new Vector3(v.Max(p => p.x), v.Max(p => p.y), v.Max(p => p.z)) * k); } string Paints(Glb.Scene s) => string.Join("|", s.Pieces.Where(p => p.Paint >= 0).Select(p => { var q = s.Paints[p.Paint]; return $"{Bare(q.Name ?? "")} {q.Color.r:0.00} {q.Color.g:0.00} {q.Color.b:0.00} {q.Picture != null}"; }).Distinct().OrderBy(x => x, StringComparer.Ordinal)); if (a.Triangles != b.Triangles || Paints(a) != Paints(b)) return false; var x1 = Box(a, size); var x2 = Box(b, 1); float slack = .01f + (x1.hi - x1.lo).magnitude * .002f; return (x1.lo - x2.lo).magnitude < slack && (x1.hi - x2.hi).magnitude < slack; } catch (Exception) { return false; }
        }
        /// <summary>What a file from Blender changes about these things. Null for nothing. had = how many of them the export held, so that ones that are missing now were deleted.</summary>
        public class Change { public List<string> Changes = new List<string>(), Notes = new List<string>(); public Action Do; }
        public static Change Import(string course, Glb.Scene s, int had, Func<float, float, float> h, float size)
        {
            var marks = s.Marks.Where(m => Is(m.Name)).ToList(); if (marks.Count == 0 && had == 0) return null; var r = new Change(); string dir = Dir(course), main = Path.Combine(dir, Main); JObject j; try { j = File.Exists(main) ? JObject.Parse(File.ReadAllText(main)) : new JObject(); } catch (JsonException e) { throw new Exception($"{Main} in the {Folder} folder of this course can't be read. Put it right first: {e.Message}"); }
            string before = j.ToString(); var files = new List<(string name, byte[] data)>(); byte[] Model(IEnumerable<Glb.Mark> of, string name)
            {
                var first = of.OrderBy(m => m.Name.Length).First(m => s.Owned.Any(p => p.Node == m.Node)); var mine = s.Owned.Where(p => p.Node == first.Node).ToList(); int tri = mine.Sum(p => p.T.Length); var other = of.FirstOrDefault(m => s.Owned.Where(p => p.Node == m.Node).Sum(p => p.T.Length) is int k && k != 0 && k != tri); if (other != null) r.Notes.Add($"\"{other.Name}\" has another shape than \"{first.Name}\". All copies get the same one. Give it a name of its own, such as \"{Name}{name} b\", to keep both.");
                var o = new Glb.Scene(); o.Paints.AddRange(s.Paints); var back = Quaternion.Inverse(Quaternion.Euler(0, first.Turn, 0)); float k2 = 1 / Mathf.Max(1e-4f, first.Scale); foreach (var p in mine) o.Pieces.Add(new Glb.Piece { Name = Bare(p.Name).StartsWith(Glb.Ours) ? name : p.Name, V = p.V.Select(v => back * (v - first.At) * k2).ToArray(), N = p.N?.Select(v => back * v).ToArray(), W = p.W, U = p.U, T = p.T, Paint = p.Paint }); return Glb.Writer.Keep(o);
            }
            bool Any(IEnumerable<Glb.Mark> of, string name) { if (of.Any(m => s.Owned.Any(p => p.Node == m.Node))) return true; r.Notes.Add($"\"{name}\" has no faces, so it was left out."); return false; } JObject Part(JObject of, string key) { if (!(of[key] is JObject p)) of[key] = p = new JObject(); return p; }
            var things = marks.Where(m => m.Name.StartsWith(Name, StringComparison.OrdinalIgnoreCase)).GroupBy(m => Slug(Bare(m.Name).Substring(Name.Length))).ToList(); int placed = 0; var stood = new List<string>(); float half = size / 2; var shelf = Shelved(course); foreach (var g0 in things)
            {
                // The samples of library pieces that still wait beside the land are not on the course
                var g = g0.ToList(); string key = g0.Key; bool lent = key != "" && shelf.Contains((string)j["objects"]?[key]?["model"] ?? ""); if (lent) { g.RemoveAll(m => Mathf.Abs(m.At.x) > half || Mathf.Abs(m.At.z) > half); if (g.Count == 0) continue; }
                if (key == "") { r.Notes.Add($"\"{g.First().Name}\" needs a name, such as \"{Name}oak\"."); continue; } if (!Any(g, g.First().Name)) continue; var far = g.FirstOrDefault(m => Mathf.Abs(m.At.x) > half || Mathf.Abs(m.At.z) > half); if (far != null) throw new Exception($"\"{far.Name}\" stands past the edge of the land."); var t = Part(Part(j, "objects"), key); string f = key + ".glb"; var made = Model(g, key); float was = (float?)t["size"] ?? 1; if (!lent || (string)t["model"] != f || !Still(Path.Combine(dir, f), was, made)) { files.Add((f, made)); t["model"] = f; t.Remove("size"); }
                t["at"] = new JArray(g.Select(m => { float up = m.At.y - h(m.At.x, m.At.z); if (Mathf.Abs(up) < .25f) up = 0; var a = new JArray(Math.Round(m.At.x, 2), Math.Round(m.At.z, 2), Math.Round(m.Scale, 3), Math.Round((m.Turn + 720) % 360, 1)); if (up != 0) a.Add(Math.Round(up, 2)); return a; })); placed += g.Count; stood.Add(key);
            }
            int gone = 0; if (had > 0 && j["objects"] is JObject all) foreach (var p in all.Properties()) if (p.Value is JObject t && t["at"] is JArray at && at.Count > 0 && things.All(g => g.Key != p.Name)) { gone += at.Count; t["at"] = new JArray(); }
            // A flagstick or marker from the library that nobody changed stays the library's own file
            bool Lent(string file, IEnumerable<Glb.Mark> of, string name) => file != null && shelf.Contains(file) && Still(Path.Combine(dir, file), 1, Model(of, name));
            var stick = marks.Where(m => m.Name.StartsWith(Stick, StringComparison.OrdinalIgnoreCase)).ToList(); if (stick.Count > 0 && Any(stick, Stick) && !Lent((string)j["flag"]?["stick"], stick, "flagstick")) { files.Add(("flagstick.glb", Model(stick, "flagstick"))); Part(j, "flag")["stick"] = "flagstick.glb"; }
            foreach (var g in marks.Where(m => m.Name.StartsWith(Marks, StringComparison.OrdinalIgnoreCase)).GroupBy(m => Bare(m.Name).Substring(Marks.Length).Trim())) { if (!Any(g, g.First().Name)) continue; string set = g.Key == "" ? "all" : g.Key, f = "marker" + (g.Key == "" ? "" : "-" + Slug(g.Key)) + ".glb"; if (Lent((string)j["tees"]?[set]?["model"], g, "marker")) continue; files.Add((f, Model(g, "marker"))); var tees = Part(j, "tees"); string key = tees.Properties().FirstOrDefault(p => string.Equals(p.Name, set, StringComparison.OrdinalIgnoreCase))?.Name ?? set; Part(tees, key)["model"] = f; }
            bool Same((string name, byte[] data) f) { string p = Path.Combine(dir, f.name); return File.Exists(p) && File.ReadAllBytes(p).SequenceEqual(f.data); } files.RemoveAll(Same); if (files.Count == 0 && j.ToString() == before) { if (r.Notes.Count == 0) return null; }
            if (things.Count > 0 && placed > 0) r.Changes.Add($"{placed} object{(placed == 1 ? "" : "s")} of your own {(placed == 1 ? "stands" : "stand")} on the course ({string.Join(", ", stood)})"); if (gone > 0) r.Changes.Add($"{gone} object{(gone == 1 ? "" : "s")} of your own taken away"); if (stick.Count > 0) r.Changes.Add("The flagstick is your own"); if (marks.Any(m => m.Name.StartsWith(Marks, StringComparison.OrdinalIgnoreCase))) r.Changes.Add("The tee markers are your own");
            r.Do = () => { Directory.CreateDirectory(dir); foreach (var f in files) File.WriteAllBytes(Path.Combine(dir, f.name), f.data); File.WriteAllText(main, Text(j)); }; return r;
        }
        /// <summary>Written so that a person can read it: each place on the same line as its neighbors.</summary>
        public static string Text(JObject j) => Regex.Replace(j.ToString(Formatting.Indented), @"\[\s+(-?[\d.eE+-]+(?:,\s+-?[\d.eE+-]+)*)\s+\]", m => "[" + Regex.Replace(m.Groups[1].Value, @"\s+", " ") + "]");

        /// <summary>Makes the folder, with a text that says what can go in it.</summary>
        public static string Start(string course)
        {
            string d = Dir(course); Directory.CreateDirectory(d); string f = Path.Combine(d, Main); if (!File.Exists(f)) File.WriteAllText(f, "{\n}\n"); File.WriteAllText(Path.Combine(d, "How this folder works.txt"), Help); return d;
        }
        public const string Help = @"THE LOOK OF THIS COURSE

Put files with these names in this folder, then open the course again.
Pictures can be .png or .jpg, up to 4096 pixels wide.

  flag.png            Your picture on every flag. See-through parts are cut out.
  flagstick.glb       Your own flagstick. Its foot is at 0, 0, 0.
  marker.glb          Your tee markers, or marker-back.glb for the Back tees only.
  fairway.jpg         Your own turf. It has to repeat without a seam.
  fairway_bumps.jpg   Its normal map, if you have one (OpenGL style).

Ground can be: rough, fairway, green, sand, woodland, fringe, tee, semi (first cut),
native (tall grass), path, beach, lawn.

look.json is for the rest: colors, sizes, blades of grass, and your own trees and objects.
A line of each, to copy from:

{
  ""flag"":    { ""color"": ""#1f4fa8"", ""pole"": ""#ffffff"", ""width"": 0.62, ""height"": 0.42, ""top"": 2.35 },
  ""tees"":    { ""Back"": { ""color"": ""#111111"" }, ""Front"": { ""model"": ""log.glb"" } },
  ""ground"":  { ""fairway"": { ""color"": ""#4a6b2a"", ""size"": 1.6, ""bladeHeight"": 13, ""bladeWidth"": 4, ""cover"": 1, ""lean"": 0.5 } },
  ""objects"": { ""oak"": { ""model"": ""oak.glb"", ""at"": [[12.5, -80, 1, 90], [20, -75, 1.1, 10]] } },
  ""trees"":   { ""conifer"": [""oak""] }
}

""objects"": each place is [x, z, size, turn], in metres from the middle of the land and in degrees.
""trees"": your objects take the place of the game's trees of that kind.
Balls bounce off everything, except materials with leaves, needles or grass in their name,
and cut-out pictures: those slow the ball or catch it.
";
    }
}
