using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HomeRange.Course;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HomeRange.Kit
{
    /// <summary>Brings Home Range courses into a Unity scene and writes them out again. 1 unit is 1 metre, x is east and z is north.</summary>
    public static class HomeRangeKit
    {
        const string Menu = "Home Range/", Ground = Glb.Ours + "ground"; static bool Is(string n, string what) => n.StartsWith(what, StringComparison.OrdinalIgnoreCase);
        static void Try(Action a) { try { a(); } catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Home Range", e.Message, "OK"); } finally { EditorUtility.ClearProgressBar(); } }

        [MenuItem(Menu + "Open a course file...", priority = 1)] static void OpenMenu() { string f = EditorUtility.OpenFilePanel("Open a course file", EditorPrefs.GetString("HomeRange.Folder", ""), "glb"); if (f == "") return; EditorPrefs.SetString("HomeRange.Folder", Path.GetDirectoryName(f)); Try(() => { EditorUtility.DisplayProgressBar("Home Range", "Opening the course", .5f); Open(f); }); }
        [MenuItem(Menu + "Save as a course file...", priority = 2)] static void SaveMenu() { string f = EditorUtility.SaveFilePanel("Save next to course.glb, under another name", EditorPrefs.GetString("HomeRange.Folder", ""), "my-course", "glb"); if (f == "") return; Try(() => { EditorUtility.DisplayProgressBar("Home Range", "Saving the course", .5f); Debug.Log("[Home Range] " + Save(f)); }); }
        [MenuItem(Menu + "Turn the ground into a Terrain", priority = 20)] static void LandMenu() => Try(() => Selection.activeObject = ToTerrain());

        // ---- In ----
        public static GameObject Open(string file)
        {
            var s = Glb.Read(File.ReadAllBytes(file), true); string dir = AssetDatabase.GenerateUniqueAssetPath("Assets/" + (Path.GetFileName(Path.GetDirectoryName(file)) is string p && p != "" ? p : "Course")); AssetDatabase.CreateFolder("Assets", Path.GetFileName(dir)); var root = new GameObject(Path.GetFileName(dir)); Undo.RegisterCreatedObjectUndo(root, "Open a course file");
            var looks = s.Paints.Select((q, i) => Look(q, $"{dir}/{Clean(q.Name ?? "Material")} {i}")).ToArray(); var marks = s.Marks.ToDictionary(m => m.Node); Mesh store = null; AssetDatabase.StartAssetEditing(); try
            {
                foreach (var g in s.Pieces.GroupBy(q => q.Node))
                {
                    var m = marks[g.Key]; bool tree = Is(m.Name, Glb.Ours + "tree "); var o = new GameObject(m.Name); o.transform.SetParent(root.transform, false); o.transform.position = m.At; if (tree) { o.transform.rotation = Quaternion.Euler(0, m.Turn, 0); o.transform.localScale = Vector3.one * m.Scale; } var back = o.transform.worldToLocalMatrix;
                    var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var parts = new List<int[]>(); foreach (var q in g) { int at = v.Count; v.AddRange(q.V.Select(x => back.MultiplyPoint3x4(x))); n.AddRange(q.N != null ? q.N.Select(x => back.MultiplyVector(x).normalized) : Enumerable.Repeat(Vector3.zero, q.V.Length)); u.AddRange(q.U ?? new Vector2[q.V.Length]); parts.Add(q.T.Select(t => t + at).ToArray()); }
                    var mesh = new Mesh { name = m.Name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; mesh.SetVertices(v); mesh.SetUVs(0, u); mesh.subMeshCount = parts.Count; for (int i = 0; i < parts.Count; i++) mesh.SetTriangles(parts[i], i); if (g.All(q => q.N != null)) mesh.SetNormals(n); else mesh.RecalculateNormals(); mesh.RecalculateBounds();
                    if (store == null) AssetDatabase.CreateAsset(store = mesh, dir + "/Meshes.asset"); else AssetDatabase.AddObjectToAsset(mesh, store); o.AddComponent<MeshFilter>().sharedMesh = mesh; o.AddComponent<MeshRenderer>().sharedMaterials = g.Select(q => q.Paint >= 0 && q.Paint < looks.Length ? looks[q.Paint] : null).ToArray();
                }
                foreach (var m in s.Marks.Where(q => !q.Mesh && (Is(q.Name, Glb.Ours + "hole ") || Is(q.Name, Glb.Ours + "export ") || Is(q.Name, Glb.Ours + "tree ")))) { var o = new GameObject(m.Name); o.transform.SetParent(root.transform, false); o.transform.position = m.At; }
            }
            finally { AssetDatabase.StopAssetEditing(); } AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(root.scene); return root;
        }
        static string Clean(string n) => new string(n.Select(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' ? c : '_').ToArray());
        static bool Urp => GraphicsSettings.currentRenderPipeline != null;
        static Material Look(Glb.Paint p, string file)
        {
            var m = new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard") ?? Shader.Find("Standard")) { name = p.Name ?? "Material" }; var c = p.Color.gamma; if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); if (m.HasProperty("_Color")) m.SetColor("_Color", c); m.SetFloat("_Metallic", p.Metal); m.SetFloat(m.HasProperty("_Smoothness") ? "_Smoothness" : "_Glossiness", 1 - p.Rough); if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0);
            if (p.Picture != null) { string t = file + (p.Picture[0] == 0x89 ? ".png" : ".jpg"); File.WriteAllBytes(t, p.Picture); AssetDatabase.ImportAsset(t); if (AssetImporter.GetAtPath(t) is TextureImporter i && i.maxTextureSize < 8192) { i.maxTextureSize = 8192; i.SaveAndReimport(); } m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(t); if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", m.mainTexture); if (p.Cut > 0) { m.SetFloat("_Cutoff", p.Cut); if (m.HasProperty("_AlphaClip")) m.SetFloat("_AlphaClip", 1); m.EnableKeyword("_ALPHATEST_ON"); } } AssetDatabase.CreateAsset(m, file + ".mat"); return m;
        }

        // ---- Out ----
        /// <summary>Writes everything that is active in the open scenes, and says what was written.</summary>
        public static string Save(string file)
        {
            if (string.Equals(Path.GetFileName(file), "course.glb", StringComparison.OrdinalIgnoreCase)) throw new Exception("Please save under another name: course.glb is the file Home Range writes."); var w = new Glb.Writer(); var all = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(s => s.isLoaded).SelectMany(s => s.GetRootGameObjects()).SelectMany(g => g.GetComponentsInChildren<Transform>(false)).ToList(); var paints = new Dictionary<Material, int>(); int shapes = 0, models = 0, marks = 0;
            int Paint(Material m) { if (m == null) return w.Paint("Plain", new Color(.6f, .6f, .6f)); if (!paints.TryGetValue(m, out int i)) paints[m] = i = w.Paint(From(m)); return i; }
            var far = new HashSet<Renderer>(all.SelectMany(t => t.GetComponents<LODGroup>()).SelectMany(l => l.GetLODs().Skip(1).SelectMany(x => x.renderers)).Where(r => r != null)); foreach (var near in all.SelectMany(t => t.GetComponents<LODGroup>()).Where(l => l.lodCount > 0).SelectMany(l => l.GetLODs()[0].renderers)) far.Remove(near);
            var lands = all.Select(t => t.GetComponent<Terrain>()).Where(t => t != null && t.terrainData != null).ToList(); var land = lands.FirstOrDefault(t => Is(t.name, Ground)) ?? (lands.Count == 1 ? lands[0] : null); if (lands.Count > 1 && land == null) throw new Exception("There is more than one Terrain. Name the one that is the course \"HR ground\"."); if (land != null) { Net(land, out var v, out var t); w.Mesh(Ground, v, t, w.Paint(Ground, new Color(.1f, .2f, .05f))); }
            foreach (var t in all)
            {
                string n = t.name; bool ours = Is(n, Glb.Ours); var f = t.GetComponent<MeshFilter>(); var r = t.GetComponent<MeshRenderer>(); if (ours && Is(n, Ground) && land != null) continue; if (f == null || f.sharedMesh == null || r == null || !r.enabled || far.Contains(r)) { if (ours) { w.Mark(n, t.position); marks++; } continue; }
                var mesh = f.sharedMesh; if (!mesh.isReadable) throw new Exception($"\"{n}\" can't be read. Switch Read/Write on in the import settings of its model."); var to = t.localToWorldMatrix; bool tree = Is(n, Glb.Ours + "tree "); var at = t.position; if (tree) to = Matrix4x4.identity; var v = mesh.vertices; var nn = mesh.normals; var u = mesh.uv; var it = to.inverse.transpose; for (int i = 0; i < v.Length; i++) v[i] = to.MultiplyPoint3x4(v[i]); for (int i = 0; i < nn.Length; i++) nn[i] = it.MultiplyVector(nn[i]).normalized; var mats = r.sharedMaterials;
                for (int k = 0; k < mesh.subMeshCount; k++)
                {
                    if (mesh.GetTopology(k) != MeshTopology.Triangles) continue; var tri = mesh.GetTriangles(k); if (tri.Length == 0) continue; if (to.determinant < 0) for (int i = 0; i < tri.Length; i += 3) (tri[i + 1], tri[i + 2]) = (tri[i + 2], tri[i + 1]); var use = new Dictionary<int, int>(); var few = new int[tri.Length]; for (int i = 0; i < tri.Length; i++) { if (!use.TryGetValue(tri[i], out int q)) use[tri[i]] = q = use.Count; few[i] = q; } var keys = use.Keys.ToArray();
                    int id = w.Mesh(n, keys.Select(i => v[i]).ToArray(), few, Paint(mats.Length == 0 ? null : mats[Mathf.Min(k, mats.Length - 1)]), u.Length == v.Length ? keys.Select(i => u[i]).ToArray() : null, false, nn.Length == v.Length ? keys.Select(i => nn[i]).ToArray() : null, tree ? Vector3.zero : at, false); if (tree) w.Copy(n, id, at, t.eulerAngles.y, Mathf.Pow(Mathf.Abs(t.lossyScale.x * t.lossyScale.y * t.lossyScale.z), 1 / 3f)); else w.Copy(n, id, at);
                } if (ours) shapes++; else models++;
            }
            File.WriteAllBytes(file, w.Done("Home Range course")); return $"Saved {file}: {shapes} parts of the course, {marks} marks and {models} models of your own" + (land != null ? ", with the Terrain as its ground." : ".");
        }
        static Glb.Paint From(Material m)
        {
            Color C(string k, Color or) => m.HasProperty(k) ? m.GetColor(k) : or; float F(string k, float or) => m.HasProperty(k) ? m.GetFloat(k) : or; var p = new Glb.Paint { Name = m.name, Color = C("_BaseColor", C("_Color", Color.white)).linear, Metal = F("_Metallic", 0), Rough = 1 - F("_Smoothness", F("_Glossiness", 0)), Glow = m.IsKeywordEnabled("_EMISSION") ? C("_EmissionColor", Color.black) : Color.black }; var t = (m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null) as Texture2D; if (t == null) return p;
            string f = AssetDatabase.GetAssetPath(t), x = Path.GetExtension(f).ToLowerInvariant(); if (File.Exists(f) && (x == ".png" || x == ".jpg" || x == ".jpeg")) p.Picture = File.ReadAllBytes(f); else { var rt = RenderTexture.GetTemporary(t.width, t.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var was = RenderTexture.active; Graphics.Blit(t, rt); RenderTexture.active = rt; var c = new Texture2D(t.width, t.height, TextureFormat.RGBA32, false); c.ReadPixels(new Rect(0, 0, t.width, t.height), 0, 0); c.Apply(); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); p.Picture = c.EncodeToPNG(); UnityEngine.Object.DestroyImmediate(c); } if (F("_AlphaClip", 0) > 0 || m.IsKeywordEnabled("_ALPHATEST_ON")) p.Cut = F("_Cutoff", .5f); return p;
        }

        // ---- The ground ----
        static void Net(Terrain t, out Vector3[] v, out int[] tri)
        {
            var d = t.terrainData; int r = d.heightmapResolution, step = Mathf.Max(1, Mathf.RoundToInt(2 / (d.size.x / (r - 1)))); while ((r - 1) % step != 0) step--; int m = (r - 1) / step + 1; var h = d.GetHeights(0, 0, r, r); var o = t.transform.position; v = new Vector3[m * m]; tri = new int[(m - 1) * (m - 1) * 6]; for (int z = 0; z < m; z++) for (int x = 0; x < m; x++) v[z * m + x] = o + new Vector3(x * step * d.size.x / (r - 1), h[z * step, x * step] * d.size.y, z * step * d.size.z / (r - 1));
            for (int z = 0, k = 0; z < m - 1; z++) for (int x = 0; x < m - 1; x++) { int i = z * m + x; tri[k++] = i; tri[k++] = i + m; tri[k++] = i + 1; tri[k++] = i + 1; tri[k++] = i + m; tri[k++] = i + m + 1; }
        }
        /// <summary>Makes a Terrain in the form of the ground, with the drawn map on it, and switches the old ground off.</summary>
        public static Terrain ToTerrain()
        {
            var g = UnityEngine.Object.FindObjectsOfType<MeshFilter>().FirstOrDefault(f => Is(f.name, Ground)); if (g == null) throw new Exception("There is no \"HR ground\" in this scene. Open a course file first."); var to = g.transform.localToWorldMatrix; var v = g.sharedMesh.vertices.Select(p => to.MultiplyPoint3x4(p)).ToArray(); float x0 = v.Min(p => p.x), z0 = v.Min(p => p.z), size = v.Max(p => p.x) - x0, lo = v.Min(p => p.y) - 30, hi = v.Max(p => p.y) + 60; int n = Mathf.ClosestPowerOfTwo(Mathf.RoundToInt(Mathf.Sqrt(v.Length)) - 1) + 1;
            if (n * n != v.Length) throw new Exception("The ground was changed so much that it can't become a Terrain. Sculpt it in Blender instead, or open course.glb again."); var h = new float[n, n]; float cell = size / (n - 1); foreach (var p in v) h[Mathf.RoundToInt((p.z - z0) / cell), Mathf.RoundToInt((p.x - x0) / cell)] = (p.y - lo) / (hi - lo); var d = new TerrainData { heightmapResolution = n }; d.size = new Vector3(size, hi - lo, size); d.SetHeights(0, 0, h);
            string file = AssetDatabase.GenerateUniqueAssetPath("Assets/HR ground.asset"); AssetDatabase.CreateAsset(d, file); var look = g.GetComponent<MeshRenderer>().sharedMaterial; if (look != null && look.mainTexture is Texture2D map && g.sharedMesh.uv.Length == v.Length) { var uv = g.sharedMesh.uv; int a = Array.FindIndex(v, p => p.x - x0 < cell / 2 && p.z - z0 < cell / 2), b = Array.FindIndex(v, p => x0 + size - p.x < cell / 2 && z0 + size - p.z < cell / 2); var span = uv[b] - uv[a]; var tile = new Vector2(size / span.x, size / span.y); var layer = new TerrainLayer { diffuseTexture = map, tileSize = tile, tileOffset = new Vector2(uv[a].x * tile.x, uv[a].y * tile.y) }; AssetDatabase.CreateAsset(layer, Path.ChangeExtension(file, ".terrainlayer")); d.terrainLayers = new[] { layer }; }
            var o = Terrain.CreateTerrainGameObject(d); o.name = Ground; o.transform.position = new Vector3(x0, lo, z0); if (g.transform.parent != null) o.transform.SetParent(g.transform.parent, true); var t = o.GetComponent<Terrain>(); if (Urp && Shader.Find("Universal Render Pipeline/Terrain/Lit") is Shader s) { var m = new Material(s); AssetDatabase.CreateAsset(m, Path.ChangeExtension(file, ".mat")); t.materialTemplate = m; } Undo.RegisterCreatedObjectUndo(o, "Turn the ground into a Terrain"); Undo.RecordObject(g.gameObject, "Turn the ground into a Terrain"); g.gameObject.SetActive(false); return t;
        }

        // ---- New shapes ----
        [MenuItem(Menu + "Add a shape/Bunker", priority = 40)] static void A1() => Add("bunker", 6); [MenuItem(Menu + "Add a shape/Green", priority = 41)] static void A2() => Add("green", 13); [MenuItem(Menu + "Add a shape/Fairway", priority = 42)] static void A3() => Add("fairway", 20); [MenuItem(Menu + "Add a shape/Tee", priority = 43)] static void A4() => Add("tee", 5); [MenuItem(Menu + "Add a shape/Pond", priority = 44)] static void A5() => Add("water", 15); [MenuItem(Menu + "Add a shape/Path", priority = 45)] static void A6() => Add("path", 5);
        [MenuItem(Menu + "Add a shape/Lawn", priority = 46)] static void A7() => Add("lawn", 15); [MenuItem(Menu + "Add a shape/Tall grass", priority = 47)] static void A8() => Add("native", 15); [MenuItem(Menu + "Add a shape/Woodland", priority = 48)] static void A9() => Add("woodland", 25); [MenuItem(Menu + "Add a shape/Rock", priority = 49)] static void B1() => Add("rock", 6); [MenuItem(Menu + "Add a shape/Beach", priority = 50)] static void B2() => Add("beach", 20);
        static void Add(string kind, float r) { var c = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero; c.y = Height(c) + .4f; Selection.activeGameObject = AddShape(kind, c, r); }
        static float Height(Vector3 p) { var t = Terrain.activeTerrains.FirstOrDefault(x => Is(x.name, Ground)); return t != null ? t.SampleHeight(p) + t.transform.position.y : p.y; }
        public static GameObject AddShape(string kind, Vector3 at, float r)
        {
            const int N = 32; var v = new Vector3[N + 1]; var t = new int[N * 3]; for (int i = 0; i < N; i++) { float a = i * 2 * Mathf.PI / N; v[i + 1] = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); t[i * 3] = 0; t[i * 3 + 1] = 1 + (i + 1) % N; t[i * 3 + 2] = 1 + i; } var m = new Mesh { name = kind, vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); var like = UnityEngine.Object.FindObjectsOfType<MeshRenderer>().FirstOrDefault(x => Is(x.name, Glb.Ours + kind + " "));
            var o = new GameObject($"{Glb.Ours}{kind} new"); o.transform.position = at; o.AddComponent<MeshFilter>().sharedMesh = m; o.AddComponent<MeshRenderer>().sharedMaterial = like != null ? like.sharedMaterial : new Material(Shader.Find(Urp ? "Universal Render Pipeline/Lit" : "Standard")); Undo.RegisterCreatedObjectUndo(o, "Add a shape"); return o;
        }

        /// <summary>The points on the outside of a flat mesh.</summary>
        public static int[] Rim(Mesh m) { var e = new Dictionary<(int, int), int>(); var t = m.triangles; for (int i = 0; i < t.Length; i += 3) for (int k = 0; k < 3; k++) { int a = t[i + k], b = t[i + (k + 1) % 3]; var q = a < b ? (a, b) : (b, a); e.TryGetValue(q, out int c); e[q] = c + 1; } return e.Where(x => x.Value == 1).SelectMany(x => new[] { x.Key.Item1, x.Key.Item2 }).Distinct().ToArray(); }
        /// <summary>Moves one point and draws its neighbours along, less the further away they are.</summary>
        public static Vector3[] Pull(Vector3[] v, int at, Vector3 by, float reach) { var c = v[at]; var o = (Vector3[])v.Clone(); for (int i = 0; i < v.Length; i++) { float d = new Vector2(v[i].x - c.x, v[i].z - c.z).magnitude; if (i == at) o[i] += by; else if (d < reach) o[i] += by * (.5f + .5f * Mathf.Cos(Mathf.PI * d / reach)); } return o; }
    }

    /// <summary>Drag the points of a bunker, green or fairway in the Scene view.</summary>
    [EditorTool("Reshape outline", typeof(MeshFilter))]
    public class ReshapeTool : EditorTool
    {
        static float reach = 5; Mesh own; int[] rim; public override GUIContent toolbarIcon => new GUIContent("HR", "Reshape outline: drag the points of a Home Range shape"); public override bool IsAvailable() => target is MeshFilter f && f != null && f.name.StartsWith(Glb.Ours) && !f.name.StartsWith(Glb.Ours + "ground") && !f.name.StartsWith(Glb.Ours + "tree") && !f.name.StartsWith(Glb.Ours + "building");
        public override void OnToolGUI(EditorWindow w)
        {
            if (!(target is MeshFilter f) || f == null || f.sharedMesh == null) return; if (own != f.sharedMesh || rim == null) { if (own == null || own != f.sharedMesh) { var c = UnityEngine.Object.Instantiate(f.sharedMesh); c.name = f.sharedMesh.name; Undo.RecordObject(f, "Reshape outline"); f.sharedMesh = c; own = c; } rim = HomeRangeKit.Rim(own); }
            Handles.BeginGUI(); GUILayout.BeginArea(new Rect(60, 10, 260, 44), EditorStyles.helpBox); GUILayout.Label($"Neighbours within {reach:0.0} m move along"); reach = GUILayout.HorizontalSlider(reach, .5f, 40); GUILayout.EndArea(); Handles.EndGUI(); var v = own.vertices; var to = f.transform; foreach (int i in rim) { var p = to.TransformPoint(v[i]); float s = HandleUtility.GetHandleSize(p) * .06f; EditorGUI.BeginChangeCheck(); var q = Handles.Slider2D(p, Vector3.up, Vector3.right, Vector3.forward, s, Handles.DotHandleCap, 0); if (!EditorGUI.EndChangeCheck()) continue; Undo.RecordObject(own, "Reshape outline"); own.vertices = HomeRangeKit.Pull(v, i, to.InverseTransformVector(q - p), reach / Mathf.Max(.01f, to.lossyScale.x)); own.RecalculateBounds(); own.RecalculateNormals(); EditorUtility.SetDirty(own); EditorSceneManager.MarkSceneDirty(f.gameObject.scene); break; }
        }
    }
}
