using System.IO;
using System.Linq;
using HomeRange.App;
using HomeRange.Course;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

/// <summary>
/// Rebuilds everything that is normally clicked together in the editor (graphics settings, materials, tree prefabs,
/// the scene, the .exe) from the files in Assets/Art. Menu: Home Range, or from a command line with -executeMethod.
/// </summary>
public static class ProjectBuilder
{
    const string Gen = "Assets/Generated", Ground = "Assets/Art/Ground/", Trees = "Assets/Art/Trees/", Herbs = "Assets/Art/Plants/";

    [MenuItem("Home Range/1. Rebuild project from art")]
    public static void Setup()
    {
        Directory.CreateDirectory(Gen); AssetDatabase.Refresh(); if (!System.Environment.GetCommandLineArgs().Contains("-sameart")) ImportSettings(); Pipelines(); var art = Art(); Scene(art); AssetDatabase.SaveAssets(); Debug.Log("[setup] done");
    }

    [MenuItem("Home Range/2. Build the app")]
    public static void Build()
    {
        // The kit for designers reads and writes files with the very same code
        File.Copy("Assets/Scripts/Course/Glb.cs", "Assets/StreamingAssets/UnityKit/com.homerange.kit/Editor/Glb.cs", true);
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow; PlayerSettings.defaultIsNativeResolution = true; PlayerSettings.resizableWindow = true; PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Gen + "/Range.unity" }, locationPathName = "Build/Home Range.exe", target = BuildTarget.StandaloneWindows64 });
        Debug.Log($"[build] {r.summary.result} {r.summary.totalErrors} errors, {r.summary.totalSize / 1e6:0} MB"); if (Application.isBatchMode && r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(2);
    }
    public static void SetupAndBuild() { Setup(); Build(); }

    const string Noises = "Assets/Art/Sounds/";
    /// <summary>Short sounds lie ready in memory so a hit is heard at once; the long ones stay packed until they play.</summary>
    static void SoundSettings()
    {
        if (!Directory.Exists(Noises)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Art/Sounds" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid); var t = (AudioImporter)AssetImporter.GetAtPath(p); string n = Path.GetFileName(p); bool lng = n.StartsWith("loop_") || n.StartsWith("crowd_"); var s = t.defaultSampleSettings;
            var load = lng ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad; var pack = lng ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM; if (s.loadType == load && s.compressionFormat == pack && s.preloadAudioData) continue;
            s.loadType = load; s.compressionFormat = pack; s.quality = .6f; s.preloadAudioData = true; t.defaultSampleSettings = s; t.SaveAndReimport();
        }
    }
    /// <summary>The takes in the sound folder. Without that folder the game builds and plays, only silent.</summary>
    static CourseArt.Sound[] Sounds()
    {
        if (!Directory.Exists(Noises)) { Debug.Log("[setup] no sound files, the game will be silent"); return new CourseArt.Sound[0]; }
        var l = Directory.GetFiles(Noises, "*.wav").Select(f => Path.GetFileNameWithoutExtension(f)).GroupBy(n => n.Substring(0, n.LastIndexOf('_'))).OrderBy(g => g.Key).Select(g => new CourseArt.Sound { name = g.Key, takes = g.OrderBy(n => n).Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(Noises + n + ".wav")).ToArray() }).ToArray();
        if (l.Any(s => s.takes.Any(c => !c))) Debug.LogError("[setup] a sound is missing"); Debug.Log($"[setup] {l.Length} sounds, {l.Sum(s => s.takes.Length)} takes"); return l;
    }

    static void ImportSettings()
    {
        SoundSettings();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Art" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid); if (!(AssetImporter.GetAtPath(p) is TextureImporter t)) continue; string n = Path.GetFileNameWithoutExtension(p);
            bool cut = n.StartsWith("leaves") || n.EndsWith("_leaves") || n == "needles" || n == "tuft" || n.EndsWith("_billboard");
            t.textureType = n.EndsWith("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default; t.anisoLevel = 8; t.mipmapEnabled = !n.StartsWith("sky"); t.maxTextureSize = 4096; t.streamingMipmaps = false;
            t.wrapMode = cut || n.StartsWith("sky") ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; if (n.StartsWith("sky")) t.wrapModeU = TextureWrapMode.Repeat;
            t.alphaIsTransparency = cut; t.mipMapsPreserveCoverage = cut && n != "tuft" && n != "shrub_billboard"; t.alphaTestReferenceValue = .4f; t.textureCompression = TextureImporterCompression.CompressedHQ; t.SaveAndReimport();
        }
        foreach (var f in Directory.GetFiles(Trees, "*.fbx").Concat(Directory.GetFiles(Herbs, "*.fbx"))) { var m = (ModelImporter)AssetImporter.GetAtPath(f.Replace('\\', '/')); m.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; m.importNormals = ModelImporterNormals.Import; m.importTangents = ModelImporterTangents.CalculateMikk; m.importAnimation = false; m.animationType = ModelImporterAnimationType.None; m.SaveAndReimport(); }
    }

    static T Save<T>(T o, string name) where T : Object
    {
        string p = $"{Gen}/{name}"; var old = AssetDatabase.LoadAssetAtPath<T>(p); if (old) { EditorUtility.CopySerialized(o, old); old.name = Path.GetFileNameWithoutExtension(name); EditorUtility.SetDirty(old); return old; }
        AssetDatabase.CreateAsset(o, p); return o;
    }
    static void Set(SerializedObject so, string prop, object v)
    {
        var p = so.FindProperty(prop); if (p == null) { Debug.LogWarning("[setup] no property " + prop); return; }
        if (v is bool b) p.boolValue = b; else if (v is int i) p.intValue = i; else if (v is float f) p.floatValue = f; else if (v is Vector3 v3) p.vector3Value = v3; else if (v is Object o) p.objectReferenceValue = o;
    }

    static void Pipelines()
    {
        string[] names = { "Low", "Medium", "High", "Ultra" }; var assets = new UniversalRenderPipelineAsset[4];
        var plain = PlainRenderer(); for (int q = 0; q < 4; q++)
        {
            string rp = $"{Gen}/Renderer {names[q]}.asset", ap = $"{Gen}/URP {names[q]}.asset"; assets[q] = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(ap);
            if (!assets[q])
            {
                var rd = ScriptableObject.CreateInstance<UniversalRendererData>(); rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(rd, rp);
                if (q > 0)
                {
                    var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion"); var ao = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type); ao.name = "Ambient occlusion"; AssetDatabase.AddObjectToAsset(ao, rd);
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id); var rs = new SerializedObject(rd); var fs = rs.FindProperty("m_RendererFeatures"); fs.arraySize = 1; fs.GetArrayElementAtIndex(0).objectReferenceValue = ao; var fm = rs.FindProperty("m_RendererFeatureMap"); fm.arraySize = 1; fm.GetArrayElementAtIndex(0).longValue = id; rs.ApplyModifiedPropertiesWithoutUndo();
                    var a = new SerializedObject(ao); Set(a, "m_Settings.Intensity", .8f); Set(a, "m_Settings.Radius", .35f); Set(a, "m_Settings.Falloff", 60f); a.ApplyModifiedPropertiesWithoutUndo();
                }
                assets[q] = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(assets[q], ap);
            }
            foreach (var f in AssetDatabase.LoadAllAssetsAtPath(rp).OfType<ScriptableRendererFeature>()) { var fo = new SerializedObject(f); if (!(f is UltraLight || f is AirLight)) { Set(fo, "m_Settings.Intensity", q == 3 ? .45f : .25f); if (q == 3) { Set(fo, "m_Settings.Radius", .6f); Set(fo, "m_Settings.Samples", 0); Set(fo, "m_Settings.Falloff", 120f); } } fo.ApplyModifiedPropertiesWithoutUndo(); }   // strong occlusion turns flat grass dark near the camera
            Passes<AirLight>(rp, "Sunlit air", f => f.shader = Shader.Find("HomeRange/Air"));
            if (q == 3) Passes<UltraLight>(rp, "Ultra light", f => f.shader = Shader.Find("HomeRange/UltraLight"));
            var so = new SerializedObject(assets[q]); var kinds = so.FindProperty("m_RendererDataList"); kinds.arraySize = 2; kinds.GetArrayElementAtIndex(1).objectReferenceValue = plain;      // 1 = for the mirror in the water and the pictures in windows
            Set(so, "m_MSAA", new[] { 1, 2, 4, 4 }[q]); Set(so, "m_RenderScale", new[] { .8f, 1f, 1f, 1f }[q]); Set(so, "m_SupportsHDR", true); Set(so, "m_MainLightShadowmapResolution", new[] { 1024, 2048, 4096, 4096 }[q]); Set(so, "m_ShadowDistance", new[] { 60f, 130f, 220f, 300f }[q]); Set(so, "m_ShadowCascadeCount", new[] { 2, 3, 4, 4 }[q]);
            Set(so, "m_Cascade2Split", .25f); Set(so, "m_Cascade4Split", q == 3 ? new Vector3(.03f, .10f, .33f) : new Vector3(.05f, .16f, .42f)); if (q == 3) Set(so, "m_SoftShadowQuality", 3); Set(so, "m_SoftShadowsSupported", q > 0); Set(so, "m_ShadowDepthBias", .6f); Set(so, "m_ShadowNormalBias", .4f); Set(so, "m_UseSRPBatcher", true); Set(so, "m_RequireDepthTexture", q > 0); Set(so, "m_RequireOpaqueTexture", q > 0); Set(so, "m_OpaqueDownsampling", q >= 2 ? 0 : 1); Set(so, "m_AdditionalLightsRenderingMode", 0); so.ApplyModifiedPropertiesWithoutUndo();
        }
        GraphicsSettings.defaultRenderPipeline = assets[2];
        var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var list = qs.FindProperty("m_QualitySettings"); list.arraySize = 4;
        for (int q = 0; q < 4; q++)
        {
            var e = list.GetArrayElementAtIndex(q); e.FindPropertyRelative("name").stringValue = names[q]; e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = assets[q]; e.FindPropertyRelative("lodBias").floatValue = new[] { .8f, 1.3f, 2f, 2f }[q]; e.FindPropertyRelative("anisotropicTextures").intValue = q == 0 ? 1 : 2; e.FindPropertyRelative("globalTextureMipmapLimit").intValue = q == 0 ? 1 : 0; e.FindPropertyRelative("maximumLODLevel").intValue = 0; e.FindPropertyRelative("vSyncCount").intValue = 1;
            var ex = e.FindPropertyRelative("excludedTargetPlatforms"); if (ex != null) ex.arraySize = 0;
        }
        qs.FindProperty("m_CurrentQuality").intValue = 2; qs.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Draws the course without extras, for pictures that are only seen in water and windows.</summary>
    static UniversalRendererData PlainRenderer()
    {
        const string p = Gen + "/Renderer Plain.asset"; var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(p); if (!rd) { rd = ScriptableObject.CreateInstance<UniversalRendererData>(); rd.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset"); AssetDatabase.CreateAsset(rd, p); }
        Passes<MirrorPicture>(p, "Mirror picture", f => f.shader = Shader.Find("HomeRange/Mirror")); return rd;
    }
    /// <summary>Gives a renderer passes of its own.</summary>
    static void Passes<T>(string path, string name, System.Action<T> fill) where T : ScriptableRendererFeature
    {
        var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path); var f = AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>().FirstOrDefault(); if (f) { fill(f); EditorUtility.SetDirty(f); return; }
        f = ScriptableObject.CreateInstance<T>(); f.name = name; fill(f); AssetDatabase.AddObjectToAsset(f, rd); AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id); var rs = new SerializedObject(rd); void Push(string list, System.Action<SerializedProperty> set) { var l = rs.FindProperty(list); l.arraySize++; set(l.GetArrayElementAtIndex(l.arraySize - 1)); }
        Push("m_RendererFeatures", p => p.objectReferenceValue = f); Push("m_RendererFeatureMap", p => p.longValue = id); rs.ApplyModifiedPropertiesWithoutUndo();
    }
    /// <summary>The closest shape of a tree with more leaves: every spray of leaves again, turned about the trunk and drawn in a little, so the crown is fuller and no wider.</summary>
    static CourseArt.Full Fuller(GameObject prefab, int level)
    {
        var part = prefab.transform.Find("LOD" + level).gameObject; var m = part.GetComponent<MeshFilter>().sharedMesh; var mats = part.GetComponent<MeshRenderer>().sharedMaterials; int leaf = System.Array.FindIndex(mats, q => q.name.EndsWith("leaves")); if (leaf < 0) return null;
        var v = m.vertices; var n = m.normals; var uv = m.uv; var c = m.colors; var g = m.tangents; var give = m.uv2; var tri = m.GetTriangles(leaf); var used = tri.Distinct().ToArray(); var to = new System.Collections.Generic.Dictionary<int, int>(); int k0 = v.Length; float x = used.Average(i => v[i].x), z = used.Average(i => v[i].z), y = used.Average(i => v[i].y); var turn = Quaternion.Euler(0, 77, 0); for (int i = 0; i < used.Length; i++) to[used[i]] = k0 + i;
        T[] More<T>(T[] a, System.Func<T, T> f) => a == null || a.Length != k0 ? a : a.Concat(used.Select(i => f(a[i]))).ToArray(); var mid = new Vector3(x, y, z); var o = new Mesh { name = prefab.name + (level == 0 ? " full" : " full " + level), indexFormat = IndexFormat.UInt32 };
        o.vertices = More(v, p => mid + Vector3.Scale(turn * (p - mid), new Vector3(.90f, .93f, .90f))); o.normals = More(n, p => turn * p); o.uv = More(uv, p => p); if (give.Length == k0) o.uv2 = More(give, p => p); if (c.Length == k0) o.colors = More(c, p => new Color(p.r * .90f, p.g, p.b, p.a)); if (g.Length == k0) o.tangents = More(g, p => p); o.subMeshCount = m.subMeshCount; for (int i = 0; i < m.subMeshCount; i++) { var t = m.GetTriangles(i); o.SetTriangles(i == leaf ? t.Concat(t.Select(q => to[q])).ToArray() : t, i); }
        o.RecalculateBounds(); o = Save(o, o.name + ".asset"); Debug.Log($"[setup] {prefab.name} level {level}: {m.triangles.Length / 3} triangles, full {o.triangles.Length / 3}"); return new CourseArt.Full { part = part, plain = m, dense = o };
    }

    static Texture2D Tex(string p) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p + ".png"); if (!t) Debug.LogError("[setup] missing " + p); return t; }
    static Material Lit(string name, Color c, float smooth, string tex = null, string normal = null, float tile = 1, bool cut = false, float bump = 1)
    {
        var m = new Material(Shader.Find(cut ? "HomeRange/Foliage" : "Universal Render Pipeline/Lit")) { name = name, enableInstancing = true }; m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth);
        if (tex != null) { m.SetTexture("_BaseMap", Tex(tex)); m.SetTextureScale("_BaseMap", Vector2.one * tile); } if (normal != null) { m.SetTexture("_BumpMap", Tex(normal)); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
        if (cut) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cutoff", .4f); m.SetFloat("_Cull", 0); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = (int)RenderQueue.AlphaTest; m.SetOverrideTag("RenderType", "TransparentCutout"); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
        return Save(m, name + ".mat");
    }
    /// <summary>The wood of a tree: lit like anything else, but it gives in the wind together with the leaves.</summary>
    static Material Wood(string name, string art)
    {
        var m = new Material(Shader.Find("HomeRange/Bark")) { name = name, enableInstancing = true }; m.SetFloat("_Smoothness", .08f); m.SetTexture("_BaseMap", Tex(art + "_albedo")); m.SetTexture("_BumpMap", Tex(art + "_normal")); m.EnableKeyword("_NORMALMAP"); return Save(m, name + ".mat");
    }
    /// <summary>Average colour of a picture (linear), so shaders can use its texture and leave the colour to the course.</summary>
    static Vector4 Average(string p) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(p + ".png")); var px = t.GetPixels32(); double r = 0, g = 0, b = 0; int n = 0; for (int i = 0; i < px.Length; i += 7, n++) { var c = ((Color)px[i]).linear; r += c.r; g += c.g; b += c.b; } Object.DestroyImmediate(t); return new Vector4((float)(r / n), (float)(g / n), (float)(b / n), 1); }

    static CourseArt Art()
    {
        var a = ScriptableObject.CreateInstance<CourseArt>();
        var land = new Material(Shader.Find("HomeRange/Ground")) { name = "Terrain", enableInstancing = true }; var looks = new[] { "turf_rough", "turf_fairway", "turf_green", "sand", "forest" };
        for (int i = 0; i < looks.Length; i++) { land.SetTexture("_T" + i, Tex(Ground + looks[i] + "_albedo")); land.SetTexture("_N" + i, Tex(Ground + looks[i] + "_normal")); land.SetVector("_A" + i, Average(Ground + looks[i] + "_albedo")); }
        a.turf = new[] { "fairway", "rough", "green", "green_poa", "fairway_warm", "rough_warm", "fairway_fescue", "rough_fescue" }.Select(n => new CourseArt.Turf { name = n, albedo = Tex(Ground + "turf_" + n + "_albedo"), normal = Tex(Ground + "turf_" + n + "_normal"), average = Average(Ground + "turf_" + n + "_albedo") }).ToArray();
        a.terrain = Save(land, "Terrain.mat"); a.grass = Save(new Material(Shader.Find("HomeRange/Grass")) { name = "Grass", enableInstancing = true }, "Grass.mat"); a.sky = Save(new Material(Shader.Find("HomeRange/Sky")) { name = "Drawn sky" }, "Drawn sky.mat"); a.clouds = Save(new Material(Shader.Find("HomeRange/Clouds")) { name = "Clouds" }, "Clouds.mat"); a.rain = Save(new Material(Shader.Find("HomeRange/Rain")) { name = "Rain" }, "Rain.mat");
        a.flagPole = Lit("Flag pole", new Color(.93f, .93f, .9f), .5f); a.flag = Lit("Flag", new Color(.80f, .07f, .06f), .15f); a.flag.SetFloat("_Cull", 0);
        a.sign = Lit("Sign", new Color(.05f, .16f, .10f), .3f); a.matFrame = Lit("Mat frame", new Color(.055f, .055f, .06f), .25f); a.mat = Lit("Mat turf", Color.white, .05f, Ground + "mat_albedo", Ground + "mat_normal", 4); a.rubber = Lit("Rubber", new Color(.03f, .03f, .03f), .3f);
        a.ball = Lit("Ball", new Color(.96f, .96f, .95f), .65f); a.ball.EnableKeyword("_EMISSION"); a.ball.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; a.ball.SetColor("_EmissionColor", Color.white * .18f);
        a.ballClose = Lit("Ball close", new Color(.96f, .96f, .95f), .5f, "Assets/Art/Ball/ball_print"); a.ballClose.EnableKeyword("_EMISSION"); a.ballClose.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; a.ballClose.SetColor("_EmissionColor", Color.white * .05f); a.ballMeshes = new[] { Save(BallMaker.Make("Ball close", 96), "Ball close.asset"), Save(BallMaker.Make("Ball near", 40), "Ball near.asset") };
        var tr = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Tracer" }; tr.SetFloat("_Surface", 1); tr.SetFloat("_Blend", 0); tr.SetFloat("_SrcBlend", (int)BlendMode.SrcAlpha); tr.SetFloat("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); tr.SetFloat("_ZWrite", 0); tr.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); tr.renderQueue = 3000; tr.SetOverrideTag("RenderType", "Transparent"); a.tracer = Save(tr, "Tracer.mat");
        a.water = Save(new Material(Shader.Find("HomeRange/Water")) { name = "Water" }, "Water.mat"); a.seaSpray = Save(new Material(Shader.Find("HomeRange/SeaSpray")) { name = "Sea spray" }, "Sea spray.mat"); a.waves = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/Shaders/Waves.compute"); if (!a.waves) Debug.LogError("[setup] missing Waves.compute"); a.cupMask = Save(new Material(Shader.Find("HomeRange/CupMask")) { name = "Cup mask" }, "Cup mask.mat"); a.spray = Save(new Material(Shader.Find("HomeRange/Spray")) { name = "Spray" }, "Spray.mat"); a.model = Save(new Material(Shader.Find("HomeRange/Model")) { name = "Model" }, "Model.mat"); a.road = Save(new Material(Shader.Find("HomeRange/Road")) { name = "Road" }, "Road.mat"); a.building = Save(new Material(Shader.Find("HomeRange/Building")) { name = "Building" }, "Building.mat"); a.cup = Save(new Material(Shader.Find("HomeRange/Cup")) { name = "Cup" }, "Cup.mat");
        a.digits = Lit("Digits", Color.white, .3f, Ground + "digits");
        var bark = Wood("Bark", Trees + "bark");
        Material fir = bark; a.trees = new[] { Tree("broadleaf_a", "leaves_a", bark), Tree("broadleaf_b", "leaves_b", bark), Tree("conifer", "needles", File.Exists(Trees + "firbark_albedo.png") ? fir = Wood("Fir bark", Trees + "firbark") : bark), Tree("shrub", "leaves_a", bark), Tree("cypress", "cypress_leaves", bark) };
        a.plants = Directory.GetFiles(Herbs, "*.fbx").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n).Select(n => new CourseArt.Plant { name = n, prefab = Plant(n, bark) }).ToArray(); foreach (var p in a.plants) if (!HomeRange.Course.Plants.Bodies.ContainsKey(HomeRange.Course.Forest.Family(p.name)) && !Wild.Contains(HomeRange.Course.Forest.Family(p.name))) Debug.LogError("[setup] no body for " + p.name);
        var more = new[] { "conifer_2", "conifer_3", "cypress_2", "cypress_3", "cypress_4" }.Where(n => File.Exists(Trees + n + ".fbx")).Select(n => Tree(n, n.StartsWith("cypress") ? "cypress_leaves" : "needles", n.StartsWith("cypress") ? bark : fir));
        var varied = a.plants.Select(p => HomeRange.Course.Forest.Family(p.name)).GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToArray(); a.looks = new[] { a.trees[2], a.trees[4] }.Concat(more).Concat(a.plants.Where(p => varied.Contains(HomeRange.Course.Forest.Family(p.name))).Select(p => p.prefab)).Select(Measure).ToArray(); Measure(a.trees[0]); Measure(a.trees[1]); Measure(a.trees[3]);
        a.tuft = Tuft("Tuft", .13f, .22f, new Color(1.0f, 1.15f, .8f)); a.tall = Stalks(); a.sounds = Sounds(); a.full = a.trees.Concat(a.looks.Select(l => l.prefab)).Where(p => !p.name.Contains("wildbush") && !p.name.Contains("shrub")).Distinct().SelectMany(p => Enumerable.Range(0, Mathf.Max(1, p.GetComponent<LODGroup>().lodCount - 2)).Select(i => Fuller(p, i))).Where(f => f != null).ToArray(); return Save(a, "Course art.asset");
    }

    static readonly string[] Wild = { "maple", "oak", "birch", "pine", "spruce", "wildbush", "fanpalm" };
    /// <summary>The measures of the first trees (x, z, reach, top, low) from before their leaves were bent and their levels redone. The size of every planted tree and where balls meet it follow from these, so they stay as they were.</summary>
    static readonly System.Collections.Generic.Dictionary<string, float[]> Kept = new()
    {
        ["conifer"] = new[] { 0f, 0f, 3.882534f, 16.172216f, 2.2436988f }, ["conifer_2"] = new[] { 0f, 0f, 3.674435f, 15.798371f, 2.1590896f }, ["conifer_3"] = new[] { 0f, 0f, 3.473005f, 12.063174f, 1.3990868f },
        ["cypress"] = new[] { -4.018805f, -.6334332f, 5.176327f, 9.748447f, 4.413549f }, ["cypress_2"] = new[] { -3.7887049f, -1.3325028f, 5.127083f, 9.525508f, 4.010879f }, ["cypress_3"] = new[] { -2.219148f, -.058458988f, 5.9790115f, 11.088604f, 3.859965f }, ["cypress_4"] = new[] { -2.9215012f, .041557893f, 4.5761623f, 8.814017f, 2.8511577f }
    };
    /// <summary>Where the leaves of a model are, leaving out the few that stick out farthest.</summary>
    static CourseArt.Look Measure(GameObject prefab)
    {
        var part = prefab.transform.Find("LOD0"); var mesh = part.GetComponent<MeshFilter>().sharedMesh; var mats = part.GetComponent<MeshRenderer>().sharedMaterials; int leaf = System.Array.FindIndex(mats, m => m.name.EndsWith("leaves")); var v = mesh.vertices; var p = (leaf < 0 ? mesh.triangles : mesh.GetTriangles(leaf)).Distinct().Select(i => v[i]).ToArray(); float Share(System.Collections.Generic.IEnumerable<float> q, float f) { var s = q.OrderBy(e => e).ToArray(); return s[(int)(f * (s.Length - 1))]; }
        float x = prefab.name.StartsWith("cypress") ? p.Average(q => q.x) : 0, z = prefab.name.StartsWith("cypress") ? p.Average(q => q.z) : 0; var l = new CourseArt.Look { name = prefab.name.StartsWith("Plant ") ? prefab.name.Substring(6) : prefab.name, prefab = prefab, x = x, z = z, r = Share(p.Select(q => Mathf.Sqrt((q.x - x) * (q.x - x) + (q.z - z) * (q.z - z))), .92f), top = Share(p.Select(q => q.y), .995f), low = Share(p.Select(q => q.y), .03f) }; if (Kept.TryGetValue(l.name, out var k)) { l.x = k[0]; l.z = k[1]; l.r = k[2]; l.top = k[3]; l.low = k[4]; } Debug.Log($"[setup] look {l.name}: middle {l.x:0.0} {l.z:0.0}, reach {l.r:0.0}, from {l.low:0.0} to {l.top:0.0}"); return l;
    }
    /// <summary>From how high on the screen each level of detail is drawn (1 = as tall as the screen), by how many levels a model has. The last number is where it is gone. The picture of a far tree always takes over at the same size.</summary>
    static float[] Steps(int levels, float near, float far, float gone) => levels == 4 ? new[] { .55f, .28f, far, gone } : new[] { near, far, gone };
    /// <summary>Puts the levels together. Each fades into the next over a short way, dot by dot, instead of changing at once.</summary>
    static void Group(GameObject go, LOD[] lods)
    {
        for (int i = 0; i < lods.Length; i++) lods[i].fadeTransitionWidth = Fade; var g = go.AddComponent<LODGroup>(); g.fadeMode = LODFadeMode.CrossFade; g.animateCrossFading = false; g.SetLODs(lods); g.RecalculateBounds();
    }
    const float Fade = .15f;
    /// <summary>How far a small plant gives in the wind: soft stems a lot, woody bushes little, an agave hardly. The same for its stems and its leaves (Wind.hlsl).</summary>
    static float Soft(string kind) => kind switch { "cordgrass" or "prairie" => .8f, "poppy" => .55f, "lupine" => .40f, "fern" => .40f, "sunflower" => .26f, "heather" => .25f, "brittlebush" => .18f, "iceplant" => .12f, "azalea" or "hydrangea" or "hibiscus" or "bougainvillea" => .085f, "wildbush" => .075f, "agave" => .02f, _ => 0 };
    /// <summary>A garden or wild plant from tools/make_plants.py. Trees end in a picture, small plants in a simple shape.</summary>
    static GameObject Plant(string name, Material bark)
    {
        string kind = HomeRange.Course.Forest.Family(name); bool wild = Wild.Contains(kind); string own = kind == "palm" || kind == "fanpalm" ? "palmbark" : kind == "eucalyptus" ? "gumbark" : kind == "saguaro" || kind == "barrel" ? "cactus" : kind == "birch" ? "birchbark" : kind == "maple" || kind == "oak" ? "greybark" : kind == "pine" || kind == "spruce" ? "pinebark" : null; if (own != null) bark = own == "cactus" ? Lit(own, Color.white, .08f, Herbs + own + "_albedo") : Wood(own, Herbs + own); bool tree = File.Exists(Herbs + name + "_billboard.png"), big = tree || kind == "saguaro", low = !big && !wild && HomeRange.Course.Plants.Bodies[kind].r < 1; var tint = kind switch { "willow" => new Color(.86f, .87f, .84f), "maple" => new Color(.84f, .80f, .76f), "oak" => new Color(.84f, .80f, .74f), "birch" => new Color(.88f, .85f, .80f), "pine" => new Color(.72f, .75f, .74f), "wildbush" => new Color(.84f, .82f, .76f), _ => Color.white };
        var leaves = File.Exists(Herbs + kind + "_leaves.png") ? Lit(kind + " leaves", tint, 0, Herbs + kind + "_leaves", null, 1, true) : null; var far = tree ? Lit(name + " far", tint, 0, Herbs + name + "_billboard", null, 1, true) : null; if (far) { far.SetFloat("_Far", 1); EditorUtility.SetDirty(far); } foreach (var m in new[] { leaves, far }) if (m && (tree || wild)) { m.SetFloat("_Vary", 1); EditorUtility.SetDirty(m); } if (leaves) { leaves.SetFloat("_Through", .3f); if (kind == "pine" || kind == "spruce") leaves.SetFloat("_Gloss", .45f); if (Soft(kind) > 0) { leaves.SetFloat("_Soft", Soft(kind)); leaves.SetFloat("_Gloss", kind == "agave" ? .6f : .3f); if (!wild) leaves.SetFloat("_Vary", kind == "cordgrass" || kind == "prairie" || kind == "fern" ? .8f : .5f); } EditorUtility.SetDirty(leaves); }
        if (Soft(kind) > 0 && !tree) { bark = Wood(kind + " stems", Trees + "bark"); bark.SetFloat("_ClearCoatMask", Soft(kind)); EditorUtility.SetDirty(bark); }
        var src = AssetDatabase.LoadAllAssetsAtPath(Herbs + name + ".fbx").OfType<Mesh>().ToDictionary(m => m.name); var mats = AssetDatabase.LoadAssetAtPath<GameObject>(Herbs + name + ".fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.sharedMesh.name, f => f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m ? m.name : "").ToArray()); var go = new GameObject(name); int count = src.Keys.Count(k => k.StartsWith(name + "_LOD")); var lods = new LOD[count]; var steps = big ? Steps(count, .34f, .12f, .004f) : low ? new[] { .16f, .055f, .012f } : new[] { .16f, .06f, .008f };
        for (int i = 0; i < count; i++)
        {
            var mesh = src[$"{name}_LOD{i}"]; var c = new GameObject($"LOD{i}", typeof(MeshFilter), typeof(MeshRenderer)); c.transform.SetParent(go.transform, false); c.GetComponent<MeshFilter>().sharedMesh = mesh; var r = c.GetComponent<MeshRenderer>();
            r.sharedMaterials = mats[mesh.name].Select(n => n.Contains("_leaves") ? leaves : n.Contains("_far") ? far : bark).ToArray(); r.shadowCastingMode = i == 2 && !big || i == 1 && low ? ShadowCastingMode.Off : ShadowCastingMode.On; lods[i] = new LOD(steps[i], new Renderer[] { r });
        }
        Group(go, lods); Debug.Log($"[setup] {name} {src[name + "_LOD0"].bounds.size}, triangles {string.Join(" ", lods.Select(l => ((MeshRenderer)l.renderers[0]).GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3))}"); var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Gen}/Plant {name}.prefab"); Object.DestroyImmediate(go); return prefab;
    }

    static GameObject Tree(string name, string leaf, Material bark)
    {
        string kind = HomeRange.Course.Forest.Family(name); var leaves = Lit(kind + " leaves", new Color(.95f, .92f, .82f), .1f, Trees + leaf, null, 1, true); if (leaf == "needles" || leaf == "cypress_leaves") leaves.SetFloat("_Gloss", .45f); var far = Lit(name + " far", new Color(1f, .97f, .86f), 0, Trees + name + "_billboard", null, 1, true);
        leaves.SetFloat("_Vary", 1); far.SetFloat("_Vary", 1); far.SetFloat("_Far", 1); EditorUtility.SetDirty(leaves); EditorUtility.SetDirty(far); var src = AssetDatabase.LoadAllAssetsAtPath(Trees + name + ".fbx").OfType<Mesh>().ToDictionary(m => m.name); var mats = AssetDatabase.LoadAssetAtPath<GameObject>(Trees + name + ".fbx").GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.sharedMesh.name, f => f.GetComponent<MeshRenderer>().sharedMaterials.Select(m => m ? m.name : "").ToArray()); var go = new GameObject(name); int count = src.Keys.Count(k => k.StartsWith(name + "_LOD")); var lods = new LOD[count]; var steps = Steps(count, .30f, .11f, .004f);
        for (int i = 0; i < count; i++)
        {
            var mesh = src[$"{name}_LOD{i}"]; var c = new GameObject($"LOD{i}", typeof(MeshFilter), typeof(MeshRenderer)); c.transform.SetParent(go.transform, false); c.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = c.GetComponent<MeshRenderer>(); r.sharedMaterials = i == count - 1 ? new[] { far } : mats[mesh.name].Select(n => n.Contains("twigs") || n.Contains("leaves") ? leaves : bark).ToArray(); r.shadowCastingMode = ShadowCastingMode.On; lods[i] = new LOD(steps[i], new Renderer[] { r });
            if (i == 0) Debug.Log($"[setup] {name} {mesh.bounds.size} middle {mesh.bounds.center} materials {string.Join(", ", mats[mesh.name])}");
        }
        Group(go, lods); var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Gen}/{name}.prefab"); Object.DestroyImmediate(go); return prefab;
    }

    /// <summary>A loose bunch of tall blades, for the tall grass that is too far away for the single ones.</summary>
    static GameObject Stalks()
    {
        const int N = 16; var r = new System.Random(8); float R(float a, float b) => a + (float)r.NextDouble() * (b - a); var v = new Vector3[N * 3]; var n = new Vector3[N * 3]; var c = new Color[N * 3]; var root = new Vector2[N * 3]; var t = new int[N * 3];
        for (int i = 0; i < N; i++)
        {
            var o = new Vector3(R(-.45f, .45f), 0, R(-.45f, .45f)); float a = R(0, 6.28f), h = R(.32f, .58f), s = R(0, 1), e = R(0, 1); var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * .009f; v[i * 3] = o - side; v[i * 3 + 1] = o + side; v[i * 3 + 2] = o + new Vector3(R(-.16f, .16f), h, R(-.16f, .16f));
            for (int k = 0; k < 3; k++) { n[i * 3 + k] = Vector3.up; root[i * 3 + k] = new Vector2(o.x, o.z); c[i * 3 + k] = new Color(s, k == 2 ? 1 : 0, e, h); t[i * 3 + k] = i * 3 + k; }       // read by Straw.shader
        }
        var m = new Mesh { name = "Tall grass", vertices = v, normals = n, colors = c, uv = root, triangles = t }; m.RecalculateBounds(); m = Save(m, "Tall grass.asset"); var go = new GameObject("Tall grass", typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = m;
        var q = go.GetComponent<MeshRenderer>(); q.sharedMaterial = Save(new Material(Shader.Find("HomeRange/Straw")) { name = "Tall grass", enableInstancing = true }, "Tall grass.mat"); q.shadowCastingMode = ShadowCastingMode.Off; var p = PrefabUtility.SaveAsPrefabAsset(go, Gen + "/Tall grass.prefab"); Object.DestroyImmediate(go); return p;
    }

    static GameObject Tuft(string name, float wide, float high, Color tint)
    {
        var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>(); var n = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
        for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3; var s = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * wide; int b = v.Count; v.AddRange(new[] { -s, s, s + Vector3.up * high, -s + Vector3.up * high }); uv.AddRange(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }); for (int k = 0; k < 4; k++) n.Add(Vector3.up); t.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 }); }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); m = Save(m, name + ".asset");
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); go.GetComponent<MeshFilter>().sharedMesh = m; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Lit(name, tint, 0, Trees + "tuft", null, 1, true); r.sharedMaterial.SetFloat("_Ends", 1); r.shadowCastingMode = ShadowCastingMode.Off;
        var p = PrefabUtility.SaveAsPrefabAsset(go, $"{Gen}/{name}.prefab"); Object.DestroyImmediate(go); return p;
    }

    static void Scene(CourseArt art)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sky = new Material(Shader.Find("Skybox/Panoramic")) { name = "Sky" }; sky.SetTexture("_MainTex", Tex("Assets/Art/Sky/sky")); sky.SetFloat("_Exposure", 1.22f); float az = -2.3f, el = .72f; var fog = new Color(.66f, .77f, .87f);
        if (File.Exists("Assets/Art/Sky/sky.json"))   // a real HDR sky: turn it so its sun is behind the player's left shoulder, and light the scene from there
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText("Assets/Art/Sky/sky.json")); float exp = .74f / (float)j["skyLevel"]; el = (float)j["sunElevation"]; var h = j["horizon"];
            sky.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Art/Sky/sky_hdr.hdr")); sky.SetFloat("_Exposure", exp); sky.SetFloat("_Rotation", Mathf.Repeat((Mathf.PI / 2 - az - (float)j["sunLongitude"]) * Mathf.Rad2Deg, 360));
            fog = new Color((float)h[0] * exp, (float)h[1] * exp, (float)h[2] * exp).gamma;
        }
        sky = Save(sky, "Sky.mat");
        RenderSettings.skybox = sky; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(.60f, .70f, .84f); RenderSettings.ambientEquatorColor = new Color(.52f, .57f, .55f); RenderSettings.ambientGroundColor = new Color(.20f, .23f, .14f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = .0009f; RenderSettings.fogColor = fog; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.reflectionIntensity = .35f;
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.color = new Color(1f, .955f, .87f); sun.intensity = 2.3f; sun.shadows = LightShadows.Soft; sun.shadowStrength = .92f; sun.transform.rotation = Quaternion.LookRotation(-new Vector3(Mathf.Cos(el) * Mathf.Sin(az), Mathf.Sin(el), Mathf.Cos(el) * Mathf.Cos(az))); RenderSettings.sun = sun;
        var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>(); cam.tag = "MainCamera"; cam.fieldOfView = 45; cam.nearClipPlane = .1f; cam.farClipPlane = 2500; var cd = cam.gameObject.AddComponent<UniversalAdditionalCameraData>(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var prof = Save(ScriptableObject.CreateInstance<VolumeProfile>(), "Look.asset"); foreach (var c in prof.components.ToArray()) if (c) Object.DestroyImmediate(c, true); prof.components.Clear();
        T Add<T>() where T : VolumeComponent { var c = prof.Add<T>(true); AssetDatabase.AddObjectToAsset(c, prof); return c; }
        Add<Tonemapping>().mode.value = TonemappingMode.Neutral; var ca = Add<ColorAdjustments>(); ca.postExposure.value = .22f; ca.contrast.value = 10; ca.saturation.value = 4; var bl = Add<Bloom>(); bl.threshold.value = 1.1f; bl.intensity.value = .15f; var vg = Add<Vignette>(); vg.intensity.value = .16f; vg.smoothness.value = .6f; EditorUtility.SetDirty(prof);
        var vol = new GameObject("Look").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = prof;
        File.WriteAllText(Gen + "/Theme.tss", "@import url(\"unity-theme://default\");\n@import url(\"Hud.uss\");\n"); File.WriteAllText(Gen + "/Hud.uss", Uss); AssetDatabase.Refresh();
        var ps = ScriptableObject.CreateInstance<PanelSettings>(); ps.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Gen + "/Theme.tss"); ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1600, 900); ps.match = .5f; ps = Save(ps, "Panel.asset");
        File.WriteAllText(Gen + "/Hud.uxml", "<ui:UXML xmlns:ui=\"UnityEngine.UIElements\"><Style src=\"Hud.uss\"/></ui:UXML>"); AssetDatabase.Refresh();
        var doc = new GameObject("HUD").AddComponent<UIDocument>(); doc.panelSettings = ps; doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Gen + "/Hud.uxml"); var hud = doc.gameObject.AddComponent<Hud>();
        var app = new GameObject("Range").AddComponent<RangeApp>(); app.art = art; app.cam = cam; app.sun = sun; app.hud = hud;
        EditorSceneManager.SaveScene(scene, Gen + "/Range.unity"); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Gen + "/Range.unity", true) };
    }

    const string Uss = @"
Label { color: rgb(240,243,238); -unity-font-style: normal; padding: 0; margin: 0; }
.pill { background-color: rgba(14,22,18,0.72); border-radius: 18px; padding: 8px 16px; }
.dot { font-size: 13px; margin-right: 8px; } .status { font-size: 15px; }
.corner { font-size: 13px; color: rgba(255,255,255,0.85); background-color: rgba(14,22,18,0.55); border-radius: 12px; padding: 4px 10px; }
.panel { background-color: rgba(14,22,18,0.76); border-radius: 14px; padding: 18px 20px; }
.title { white-space: normal; font-size: 17px; color: rgba(240,243,238,0.8); margin-bottom: 4px; }
.big { font-size: 50px; -unity-font-style: bold; } .biglabel { font-size: 13px; color: rgba(240,243,238,0.65); margin-top: -6px; }
.sub { font-size: 16px; margin-top: 10px; margin-bottom: 8px; color: rgb(170,220,150); }
.row { border-top-width: 1px; border-top-color: rgba(255,255,255,0.09); padding: 3px 0; } .k { font-size: 14px; color: rgba(240,243,238,0.65); } .v { font-size: 14px; }
.bar { background-color: rgba(14,22,18,0.72); border-radius: 14px; padding: 8px 10px; }
.btn, .seg, .optrow, .row, .menutitle, .note, .para, .field { flex-shrink: 0; } .btn { background-color: rgba(0,0,0,0); border-width: 0; border-radius: 9px; padding: 8px 12px; margin: 0 1px; font-size: 15px; color: rgba(240,243,238,0.85); }
.btn:hover { background-color: rgba(255,255,255,0.12); } .on { background-color: rgb(236,240,232); color: rgb(20,30,24); } .on:hover { background-color: rgb(255,255,255); } .accent { background-color: rgb(74,132,66); color: rgb(255,255,255); margin-left: 10px; }
.accent:hover { background-color: rgb(90,152,80); }
.menubtn { background-color: rgba(14,22,18,0.72); border-radius: 18px; padding: 8px 18px; margin: 0 8px 0 0; } .menubtn:hover { background-color: rgba(44,58,50,0.85); }
.scrim { background-color: rgba(6,10,8,0.5); }
.card { background-color: rgba(14,22,18,0.94); border-radius: 18px; padding: 26px 30px; width: 560px; }
.menutitle { font-size: 26px; -unity-font-style: bold; white-space: normal; margin-bottom: 14px; }
.item { font-size: 18px; padding: 12px 16px; margin: 3px 0; -unity-text-align: middle-left; background-color: rgba(255,255,255,0.06); }
.item:hover { background-color: rgba(255,255,255,0.16); } .item:disabled { opacity: 0.45; }
.resume { margin-top: 26px; background-color: rgb(74,132,66); color: rgb(255,255,255); } .resume:hover { background-color: rgb(90,152,80); }
.exit { margin-top: 8px; background-color: rgba(190,70,60,0.35); } .exit:hover { background-color: rgba(205,80,70,0.7); }
.optrow { padding: 8px 0; border-bottom-width: 1px; border-bottom-color: rgba(255,255,255,0.08); } .optlabel { font-size: 16px; }
.note { font-size: 13px; color: rgba(240,243,238,0.65); margin: 6px 0 8px 0; white-space: normal; }
.nav { background-color: rgba(14,22,18,0.72); border-radius: 18px; padding: 2px 5px; } .tab { font-size: 14px; padding: 6px 11px; border-radius: 15px; }
.pill { margin-left: 8px; } .club { padding: 8px 10px; }
.toast { background-color: rgb(236,240,232); color: rgb(20,30,24); font-size: 15px; padding: 10px 18px; border-radius: 10px; }
.page { background-color: rgba(14,22,18,0.95); border-radius: 16px; padding: 18px 10px 14px 24px; }
.h1 { white-space: normal; font-size: 26px; -unity-font-style: bold; margin-bottom: 6px; } .h2 { font-size: 18px; -unity-font-style: bold; margin: 16px 0 8px 0; }
.para { font-size: 14px; white-space: normal; margin: 3px 0; color: rgba(240,243,238,0.88); } .dim { font-size: 14px; color: rgba(240,243,238,0.65); white-space: normal; margin: 0 8px; } .dimsmall { font-size: 11px; color: rgba(240,243,238,0.6); margin-left: 5px; }
.filters { margin: 4px 0; } .chartcard { background-color: rgba(255,255,255,0.045); border-radius: 12px; padding: 12px 16px; margin: 0 12px 12px 0; }
.seg { background-color: rgba(255,255,255,0.07); border-radius: 10px; padding: 2px; align-self: flex-start; } .small { font-size: 13px; padding: 5px 10px; border-radius: 8px; }
.pick { background-color: rgba(255,255,255,0.09); font-size: 14px; padding: 6px 12px; margin: 2px 6px 2px 0; } .plain { background-color: rgba(255,255,255,0.09); font-size: 14px; padding: 7px 14px; margin: 2px 6px 2px 0; } .plain:hover { background-color: rgba(255,255,255,0.18); }
.tiny { font-size: 12px; padding: 3px 8px; margin: 1px 4px 1px 0; background-color: rgba(255,255,255,0.09); } .danger { background-color: rgba(190,70,60,0.55); font-size: 14px; padding: 7px 14px; margin: 2px 0 2px 6px; } .danger:hover { background-color: rgba(205,80,70,0.85); }
.list { background-color: rgb(30,42,36); border-radius: 10px; padding: 5px; border-width: 1px; border-color: rgba(255,255,255,0.18); } .listitem { -unity-text-align: middle-left; font-size: 14px; padding: 8px 12px; height: 34px; }
.table { margin: 4px 0; } .thead { border-bottom-width: 1px; border-bottom-color: rgba(255,255,255,0.22); padding: 4px 0; } .tr { border-bottom-width: 1px; border-bottom-color: rgba(255,255,255,0.07); padding: 4px 0; } .clickable:hover { background-color: rgba(255,255,255,0.09); } .sel { background-color: rgba(255,255,255,0.15); } .faded { opacity: 0.45; }
.th { font-size: 12px; color: rgba(240,243,238,0.6); } .td { font-size: 13px; } .swatch { width: 10px; height: 10px; border-radius: 3px; margin-right: 7px; flex-shrink: 0; }
.axis { font-size: 11px; color: rgba(240,243,238,0.65); } .axisv { font-size: 12px; }
.three .big { font-size: 36px; }
.tight .small { padding: 5px 8px; } .starttitle { font-size: 46px; -unity-font-style: bold; } .startsub { font-size: 18px; margin: 2px 0 26px 0; color: rgba(240,243,238,0.75); }
.tile { width: 300px; min-height: 170px; margin: 0 12px; padding: 24px; border-radius: 16px; background-color: rgba(24,40,32,0.95); align-items: flex-start; justify-content: flex-end; border-width: 1px; border-color: rgba(255,255,255,0.14); } .tile:hover { background-color: rgb(52,100,56); }
.tiletitle { font-size: 26px; -unity-font-style: bold; white-space: normal; -unity-text-align: upper-left; max-width: 100%; } .coursename { font-size: 19px; -unity-font-style: bold; white-space: normal; } .courseplace { font-size: 14px; white-space: normal; color: rgba(240,243,238,0.8); margin-top: 2px; } .coursetag { font-size: 13px; white-space: normal; color: rgb(150,205,140); margin-top: 2px; } .tiletext { font-size: 15px; white-space: normal; -unity-text-align: upper-left; color: rgba(240,243,238,0.8); margin-top: 6px; }
.fact { width: 118px; margin: 6px 0; } .factv { font-size: 30px; -unity-font-style: bold; } .fact .biglabel { margin-top: -2px; } .bigunit { font-size: 16px; margin: 0 0 9px 8px; }
.mxclub { width: 36px; font-size: 15px; -unity-font-style: bold; } .mxhead { font-size: 13px; -unity-text-align: middle-center; color: rgba(240,243,238,0.7); margin-bottom: 3px; }
.cell { background-color: rgba(255,255,255,0.07); margin: 2px; padding: 6px 0; align-items: center; } .cellv { font-size: 22px; -unity-font-style: bold; } .cellk { font-size: 11px; color: rgba(240,243,238,0.65); } .cell.on { background-color: rgb(74,132,66); } .cell.on:hover { background-color: rgb(90,152,80); }
.bagcard { width: 480px; height: 118px; margin: 0 12px 12px 0; padding: 12px 16px 0 16px; border-radius: 12px; background-color: rgba(255,255,255,0.06); align-items: stretch; justify-content: flex-start; } .bagcard:hover { background-color: rgba(255,255,255,0.12); } .bagcard:hover:active { background-color: rgba(255,255,255,0.18); } .bagcard:active { background-color: rgba(255,255,255,0.18); } .bagcard.on, .bagcard.on:hover, .bagcard.on:hover:active { background-color: rgba(74,132,66,0.42); } .bagcard.on Label { color: rgb(240,243,238); }
.bagname { width: 92px; font-size: 32px; -unity-font-style: bold; -unity-text-align: middle-left; } .bagmake { font-size: 17px; -unity-font-style: bold; -unity-text-align: middle-left; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; } .bagsub { font-size: 13px; -unity-text-align: middle-left; color: rgba(240,243,238,0.65); }
.bagfar { font-size: 32px; -unity-font-style: bold; } .bagyd { font-size: 12px; margin: 0 0 6px 4px; color: rgba(240,243,238,0.65); } .bagchev { font-size: 22px; margin-left: 12px; color: rgba(240,243,238,0.55); } .bagrail { height: 7px; border-radius: 4px; background-color: rgba(255,255,255,0.1); margin-top: 11px; } .bagbar { height: 7px; border-radius: 4px; background-color: rgb(95,190,90); }
.tip { border-left-width: 3px; padding: 4px 0 6px 10px; margin: 6px 0; border-left-color: rgb(120,180,240); } .tip-warn { border-left-color: rgb(255,189,92); } .tip-good { border-left-color: rgb(115,217,128); } .tiptitle { font-size: 15px; -unity-font-style: bold; }
.sess { padding: 8px 10px; margin: 3px 0; align-items: flex-start; } .sessname { font-size: 14px; white-space: normal; -unity-text-align: upper-left; } .sess.on Label { color: rgb(20,30,24); } .sess .dimsmall { margin-left: 0; }
.field { margin: 2px 6px 2px 0; } .field .unity-base-text-field__input { background-color: rgba(255,255,255,0.09); border-color: rgba(255,255,255,0.2); border-radius: 8px; color: rgb(240,243,238); font-size: 14px; padding: 6px 10px; white-space: normal; -unity-text-align: upper-left; --unity-cursor-color: rgb(240,243,238); --unity-selection-color: rgba(108,184,255,0.4); }
.unity-scroller--vertical { width: 10px; border-width: 0; background-color: rgba(0,0,0,0); } .unity-scroller--vertical .unity-scroller__low-button, .unity-scroller--vertical .unity-scroller__high-button { display: none; } .unity-scroller--vertical .unity-scroller__slider { margin: 0; } .unity-scroller--vertical .unity-base-slider__tracker { background-color: rgba(0,0,0,0); border-width: 0; } .unity-scroller--vertical .unity-base-slider__dragger { background-color: rgba(255,255,255,0.28); border-width: 0; border-radius: 4px; width: 7px; left: 1px; }
";
}
