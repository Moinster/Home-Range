using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace HomeRange.Course
{
    /// <summary>Models a designer made for a course in Blender or another program. They lie in the course's folder as models.glb, next to
    /// models.json, which also says which buildings from the map they took away. Building the course again leaves both alone.</summary>
    public class Models
    {
        /// <summary>level = how high the middle of the course lay when these models were made for it. When the ground there is raised later, the models stay where they are.</summary>
        public class Note { public float? level; public string file; public int pieces, triangles; public List<float[]> hidden = new List<float[]>(); }
        const int Layer = 8; readonly List<Collider> solid = new List<Collider>(); public int Count => solid.Count; readonly CourseBuilder land;
        static string NoteFile(string folder) => Path.Combine(folder, "models.json"); static string File3D(string folder) => Path.Combine(folder, "models.glb"); static string SentFile(string folder) => Path.Combine(folder, "exported.json");
        public static Note Of(string folder) { try { return folder != null && File.Exists(NoteFile(folder)) ? JsonConvert.DeserializeObject<Note>(File.ReadAllText(NoteFile(folder))) : null; } catch (JsonException) { return null; } }

        // ---- On the course ----
        public static Glb.Scene Load(CourseFile c) => Glb.Read(File.ReadAllBytes(File3D(c.Folder)));
        /// <summary>How far these models are moved because the middle of the course was raised since they were made.</summary>
        public static float Shift(CourseFile c) => Of(c.Folder)?.level is float was && Level(c) is float now ? was - now : 0;
        /// <summary>hang = how much higher the ground of the file lies in the game than its own middle would put it.</summary>
        public Models(CourseFile c, CourseBuilder land, Material look, Transform root, Glb.Scene s, float hang, Plants plants = null)
        {
            this.land = land; Physics.queriesHitBackfaces = true; var home = new GameObject("Models").transform; home.SetParent(root); var mats = s.Paints.Select(p => Dress(p, look, home.gameObject)).ToArray(); Material plain = null;
            foreach (var p in s.Pieces)
            {
                if (p.T.Length == 0 || plants != null && plants.Replaces(p.Name)) continue; var m = new Mesh { name = p.Name, indexFormat = p.V.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 }; m.vertices = p.V; if (p.U != null) m.uv = p.U; m.triangles = p.T; if (p.N != null) m.normals = p.N; else m.RecalculateNormals(); m.RecalculateBounds();
                var o = new GameObject(p.Name, typeof(MeshFilter), typeof(MeshRenderer), typeof(OwnMesh)) { layer = Layer }; o.transform.SetParent(home, false); o.GetComponent<MeshFilter>().sharedMesh = m; o.GetComponent<MeshRenderer>().sharedMaterial = p.Paint >= 0 && p.Paint < mats.Length ? mats[p.Paint] : plain ??= Dress(new Glb.Paint { Color = new Color(.7f, .7f, .7f) }, look, home.gameObject); var k = o.AddComponent<MeshCollider>(); k.sharedMesh = m; solid.Add(k);
            } home.localPosition = new Vector3(0, Shift(c) + hang, 0); Physics.SyncTransforms();
        }
        static Material Dress(Glb.Paint p, Material look, GameObject home)
        {
            var m = new Material(look) { name = p.Name ?? "Model" }; m.SetColor("_BaseColor", p.Color.gamma); m.SetColor("_Glow", p.Glow); m.SetFloat("_Metal", p.Metal); m.SetFloat("_Rough", p.Rough); m.SetFloat("_Cutoff", p.Cut); var own = home.AddComponent<OwnLook>(); own.Material = m;
            if (p.Picture != null) { var t = new Texture2D(2, 2, TextureFormat.RGBA32, true); if (t.LoadImage(p.Picture, true)) { t.anisoLevel = 8; m.SetTexture("_BaseMap", t); own.Picture = t; } else UnityEngine.Object.Destroy(t); } return m;
        }
        /// <summary>Lets go of a model's material and picture with the course.</summary>
        public class OwnLook : MonoBehaviour { public Material Material; public Texture2D Picture; void OnDestroy() { Destroy(Material); if (Picture) Destroy(Picture); } }

        public static float? Level(CourseFile c) { if (c.low == null) return null; int n = c.heightResolution; using var f = File.OpenRead(Path.Combine(c.Folder, "height.r16")); f.Position = (n / 2 * (long)n + n / 2) * 2; int a = f.ReadByte(), b = f.ReadByte(); return c.low + (a | b << 8) / 65535f * c.heightRange; }
        /// <summary>Gives models from before there were levels the one they were made for. shift = how much the middle was raised since.</summary>
        public static void Settle(string folder, float shift) { var n = Of(folder); if (n == null || n.pieces == 0 || n.level != null) return; n.level = Level(CourseFile.Load(folder)) - shift; File.WriteAllText(NoteFile(folder), JsonConvert.SerializeObject(n)); }
        /// <summary>Does something stand between these two spots? n = the way its surface faces.</summary>
        public bool Hit(Vector3 a, Vector3 b, out Vector3 n) { var d = b - a; float l = d.magnitude; n = Vector3.up; if (l < 1e-5f || !Physics.Raycast(a, d / l, out var h, l + .0213f, 1 << Layer)) return false; n = Vector3.Dot(h.normal, d) > 0 ? -h.normal : h.normal; met = h.collider; return true; }
        Collider met;
        /// <summary>What Hit met last: its material, then its name.</summary>
        public string Met => met ? Kind(met) + ": " + met.name : null;
        public static string Said(Collider c) => Kind(c) + ": " + c.name; static string Kind(Collider c) => c.GetComponent<MeshRenderer>().sharedMaterial.name;
        /// <summary>Every piece with its material, and the box around it.</summary>
        public IEnumerable<(string met, Collider at)> Pieces() => solid.Select(s => (Kind(s) + ": " + s.name, s));
        /// <summary>For tests: does the line between two spots pass right through a surface?</summary>
        public bool Crosses(Vector3 a, Vector3 b) { var d = b - a; float l = d.magnitude; return l > 1e-4f && Physics.Raycast(a, d / l, l, 1 << Layer); }
        public IEnumerable<(string name, Bounds box)> List() => solid.Select(s => (s.name, s.bounds));
        /// <summary>Is any part of a model over this spot?</summary>
        public bool Covers(float x, float z) { float g = land.HeightAt(x, z); return Physics.Raycast(new Vector3(x, g + 300, z), Vector3.down, 299.9f, 1 << Layer); }
        /// <summary>Is there too little room above a ball on the ground to swing at it? Under a high bridge it can be played.</summary>
        public bool Low(Vector3 p) => Physics.Raycast(p, Vector3.up, 2.2f, 1 << Layer);
        /// <summary>The nearest open ground, for a ball that came to lie on or in a model.</summary>
        public Vector3 Out(Vector3 p) { bool Under(float x, float z) => Covers(x, z) || Low(new Vector3(x, land.HeightAt(x, z) + .0213f, z)); if (!Under(p.x, p.z)) return p; for (float r = .4f; r < 80; r *= 1.12f) for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12; var q = new Vector3(p.x + Mathf.Cos(a) * r, p.y, p.z + Mathf.Sin(a) * r); if (!Under(q.x, q.z) && land.Town?.Blocks(new Vector3(q.x, land.HeightAt(q.x, q.z) + .1f, q.z)) != true) return q; } return p; }

        // ---- In and out ----
        static string Tag(float[] m) => string.Format(CultureInfo.InvariantCulture, "{0}building {1:0.0} {2:0.0}", Glb.Ours, m[0], m[1]);
        static float[] Middle(CourseFile.Building b) => new[] { (float)Math.Round(b.outline.Average(p => p[0]), 1), (float)Math.Round(b.outline.Average(p => p[1]), 1) };
        static bool Same(float[] a, float[] b) => Mathf.Abs(a[0] - b[0]) < .35f && Mathf.Abs(a[1] - b[1]) < .35f;
        /// <summary>The buildings that are left when the models took some away.</summary>
        public static CourseFile.Building[] Left(CourseFile c) { var n = Of(c.Folder); return c.buildings == null || n == null || n.hidden.Count == 0 ? c.buildings : c.buildings.Where(b => { var m = Middle(b); return !n.hidden.Any(h => Same(h, m)); }).ToArray(); }

        /// <summary>Writes a course for Blender: the ground with the drawn map on it, buildings as plain blocks, trees, tees and pins.</summary>
        public static void Export(string folder, string to, Action<Glb.Writer, Func<float, float, float>> more = null, Func<float[], bool> apart = null)
        {
            var c = CourseFile.Load(folder); var w = new Glb.Writer(); int n = c.heightResolution; var raw = File.ReadAllBytes(Path.Combine(folder, "height.r16")); float hc = c.size / (n - 1); float Raw(int x, int z) => BitConverter.ToUInt16(raw, (z * n + x) * 2) / 65535f * c.heightRange;
            float High(float x, float z) { float u = Mathf.Clamp((x + c.tee[0]) / hc, 0, n - 1.001f), v = Mathf.Clamp((z + c.tee[1]) / hc, 0, n - 1.001f); int i = (int)u, k = (int)v; u -= i; v -= k; return Mathf.Lerp(Mathf.Lerp(Raw(i, k), Raw(i + 1, k), u), Mathf.Lerp(Raw(i, k + 1), Raw(i + 1, k + 1), u), v); } float zero = High(0, 0); float H(float x, float z) => High(x, z) - zero;
            int step = Mathf.Max(1, Mathf.RoundToInt(2 / hc)); while ((n - 1) % step != 0) step--; int m = (n - 1) / step + 1; var pv = new Vector3[m * m]; var pu = new Vector2[m * m]; var pt = new int[(m - 1) * (m - 1) * 6]; var r = c.picture; bool map = r != null && File.Exists(Path.Combine(folder, "map.jpg"));
            for (int z = 0; z < m; z++) for (int x = 0; x < m; x++) { float wx = x * step * hc - c.tee[0], wz = z * step * hc - c.tee[1]; pv[z * m + x] = new Vector3(wx, Raw(x * step, z * step) - zero, wz); if (map) pu[z * m + x] = new Vector2((wx - r[0]) / (r[2] - r[0]), (wz - r[1]) / (r[3] - r[1])); }
            for (int z = 0, k = 0; z < m - 1; z++) for (int x = 0; x < m - 1; x++) { int i = z * m + x; pt[k++] = i; pt[k++] = i + m; pt[k++] = i + 1; pt[k++] = i + 1; pt[k++] = i + m; pt[k++] = i + m + 1; }
            w.Mesh(Glb.Ours + "ground", pv, pt, w.Paint(Glb.Ours + "map", map ? Color.white : new Color(.1f, .2f, .05f), map ? File.ReadAllBytes(Path.Combine(folder, "map.jpg")) : null), map ? pu : null);
            int grey = w.Paint(Glb.Ours + "building", new Color(.55f, .52f, .48f)), leaf = w.Paint(Glb.Ours + "tree", new Color(.06f, .14f, .04f)); var sent = new List<float[]>();
            foreach (var b in Left(c) ?? new CourseFile.Building[0])
            {
                var o = b.outline.Select(p => new Vector2(p[0], p[1])).ToArray(); float turn = 0; for (int i = 0, k = o.Length - 1; i < o.Length; k = i++) turn += o[k].x * o[i].y - o[i].x * o[k].y; if (turn < 0) Array.Reverse(o); float lo = o.Min(p => H(p.x, p.y)), hi = o.Max(p => H(p.x, p.y)), top = b.kind == "pier" ? lo + 1.7f : Mathf.Min(hi, lo + 4) + Mathf.Max(2.2f, b.height), foot = b.kind == "pier" ? top - .35f : lo - .3f; var v = new List<Vector3>(); var t = new List<int>();
                for (int i = 0, k = o.Length - 1; i < o.Length; k = i++) { int a = v.Count; v.Add(new Vector3(o[k].x, foot, o[k].y)); v.Add(new Vector3(o[k].x, top, o[k].y)); v.Add(new Vector3(o[i].x, top, o[i].y)); v.Add(new Vector3(o[i].x, foot, o[i].y)); t.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }); } foreach (var (p, q, s) in Town.Cut(o)) { int a = v.Count; foreach (var e in new[] { p, s, q }) v.Add(new Vector3(e.x, top, e.y)); t.AddRange(new[] { a, a + 1, a + 2 }); } var mid = Middle(b); sent.Add(mid); w.Mesh(Tag(mid), v.ToArray(), t.ToArray(), grey);
            }
            float[] tall = { 15, 12.5f, 18, 4.2f, 10.2f }; var tv = new List<Vector3>(); var tt = new List<int>(); foreach (var q in c.trees) { if (apart != null && apart(q)) continue; int k = (int)q[0], a = tv.Count; float g = H(q[1], q[2]), y = tall[k] * q[3], f = c.crown[k] * q[3]; tv.Add(new Vector3(q[1], g, q[2])); for (int i = 0; i < 4; i++) tv.Add(new Vector3(q[1] + (i == 0 ? f : i == 2 ? -f : 0), g + y * .45f, q[2] + (i == 1 ? f : i == 3 ? -f : 0))); tv.Add(new Vector3(q[1], g + y, q[2])); for (int i = 0; i < 4; i++) { int u = a + 1 + i, v = a + 1 + (i + 1) % 4; tt.AddRange(new[] { a, u, v, a + 5, v, u }); } } if (tv.Count > 0) w.Mesh(Glb.Ours + "trees", tv.ToArray(), tt.ToArray(), leaf);
            foreach (var h in c.holes) { for (int i = 0; i < h.way.Length; i++) w.Mark($"{Glb.Ours}hole {h.number} corner {i + 1}", new Vector3(h.way[i][0], H(h.way[i][0], h.way[i][1]), h.way[i][1])); w.Mark($"{Glb.Ours}hole {h.number} pin", new Vector3(h.pin[0], H(h.pin[0], h.pin[1]), h.pin[1])); foreach (var q in h.tees) w.Mark($"{Glb.Ours}hole {h.number} tee {q.Key}", new Vector3(q.Value[0], H(q.Value[0], q.Value[1]), q.Value[1])); }
            if (Of(folder) is Note own && own.pieces > 0) { var s = Glb.Read(File.ReadAllBytes(File3D(folder))); float up = (own.level - Level(c)) ?? 0; if (up != 0) foreach (var p in s.Pieces) for (int i = 0; i < p.V.Length; i++) p.V[i].y += up; w.Add(s); } more?.Invoke(w, H);
            Directory.CreateDirectory(Path.GetDirectoryName(to)); File.WriteAllBytes(to, w.Done(Glb.Ours + "course (leave this)")); File.WriteAllText(SentFile(folder), JsonConvert.SerializeObject(sent));
        }

        /// <summary>Takes the models in a file over, in place of the ones before. Everything that came from the app is passed over, except that buildings missing from the file disappear.</summary>
        public static Note Import(string folder, string from)
        {
            return Import(folder, Open(from), Path.GetFileName(from), Level(CourseFile.Load(folder)));
        }
        public static Glb.Scene Open(string from) { if (new FileInfo(from).Length > 800L * 1024 * 1024) throw new Exception("This file is larger than 800 MB. Smaller pictures or simpler models will help."); return Glb.Read(File.ReadAllBytes(from)); }
        public static Note Import(string folder, Glb.Scene s, string from, float? level)
        {
            var c = CourseFile.Load(folder); var was = Of(folder); var gone = was?.hidden ?? new List<float[]>(); bool Here(float[] m) => s.Names.Any(x => x.StartsWith(Tag(m)));
            if (s.Names.Any(x => x.StartsWith(Glb.Ours + "building ")) && File.Exists(SentFile(folder))) gone = gone.Concat(JsonConvert.DeserializeObject<List<float[]>>(File.ReadAllText(SentFile(folder)))).ToList(); gone = gone.Where(m => !Here(m)).GroupBy(m => Tag(m)).Select(g => g.First()).ToList();
            if (s.Pieces.Count == 0 && gone.Count == (was?.hidden.Count ?? 0)) throw new Exception("There are no models of your own in this file. Objects whose name starts with \"HR \" belong to the app and are passed over."); float half = c.size / 2;
            if (s.Pieces.Count > 0) { var all = s.Pieces.SelectMany(p => p.V); if (all.Any(v => Mathf.Abs(v.x) > half + 50 || Mathf.Abs(v.z) > half + 50)) { var far = s.Pieces.First(p => p.V.Any(v => Mathf.Abs(v.x) > half + 50 || Mathf.Abs(v.z) > half + 50)); throw new Exception($"\"{far.Name}\" reaches past the edge of the course. Work inside the exported file and keep its place and size (1 unit is 1 metre)."); } }
            var n = new Note { level = level, file = from, pieces = s.Pieces.Select(p => p.Name).Distinct().Count(), triangles = s.Triangles, hidden = gone }; File.WriteAllBytes(File3D(folder), Glb.Writer.Keep(s, false)); File.WriteAllText(NoteFile(folder), JsonConvert.SerializeObject(n)); return n;
        }
        /// <summary>Takes all models off and brings the buildings back.</summary>
        public static void Remove(string folder) { File.Delete(NoteFile(folder)); File.Delete(File3D(folder)); }
        /// <summary>Holes whose pin or a tee lies under a model.</summary>
        public List<string> InTheWay(CourseFile c) => c.holes.SelectMany(h => (Covers(h.pin[0], h.pin[1]) ? new[] { $"the pin of hole {h.number}" } : new string[0]).Concat(h.tees.Any(t => Covers(t.Value[0], t.Value[1])) ? new[] { $"a tee of hole {h.number}" } : new string[0])).ToList();
        /// <summary>Where files for and from Blender lie: Documents, Home Range, then a folder for each course.</summary>
        public static string Desk(string folder, string root = null) => Path.Combine(root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Home Range"), Path.GetFileName(folder.TrimEnd('/', '\\')));
        public const string FileName = "course.glb";
    }
}
