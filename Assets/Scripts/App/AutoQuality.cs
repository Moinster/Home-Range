using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>Picks a quality level for this PC, then steps down if it can't hold a smooth frame rate.</summary>
    public class AutoQuality : MonoBehaviour
    {
        public static readonly string[] Names = { "Low", "Medium", "High", "Ultra" }; public const int Ultra = 3;
        /// <summary>How far out trees stay fully modeled, and how far out grass stands up. Each step up doubles the trees' distance.</summary>
        public static readonly string[] Reaches = { "Near", "Normal", "Far", "Farthest" };
        static readonly float[] TreeBias = { .8f, 2, 4, 8 }, Tufts = { 35, 70, 110, 220 }, Thick = { .35f, .7f, 1, 1 };
        int trees = -1, grass = -1, less;        // less: Auto took the trees a step down to stay smooth
        /// <summary>What the player picked; -1 goes with the level.</summary>
        public int Trees { get => trees; set { trees = value; less = 0; Again(); } }
        public int Grass { get => grass; set { grass = value; Again(); } }
        public int TreesNow => trees >= 0 ? trees : Mathf.Max(0, Level - less); public int GrassNow => grass >= 0 ? grass : Level;
        void Again() { if (terrain) Apply(terrain); settle = Time.realtimeSinceStartup + 4; t = frames = 0; }
        public int Level { get; private set; }
        public float Fps { get; private set; }
        /// <summary>A low sun throws shadows many times longer than the trees are tall, so then they are drawn over a shorter distance.</summary>
        public void LowSun(float low) { if (Mathf.Abs(low - lowSun) < .02f && (low == lowSun || low > 0 && low < 1)) return; lowSun = low; Shadows(); }
        float lowSun; readonly System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, (float far, int parts)> reach = new System.Collections.Generic.Dictionary<UniversalRenderPipelineAsset, (float far, int parts)>();
        void Shadows() { var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (!a) return; if (!reach.ContainsKey(a)) reach[a] = (a.shadowDistance, a.shadowCascadeCount); bool roomy = Level == Ultra && SystemInfo.graphicsMemorySize > 10000; if (roomy) a.mainLightShadowmapResolution = 8192;      /* finer and farther shadows only where the card has memory to spare: running out of it costs far more than they are worth */ a.shadowDistance = reach[a].far * (roomy ? 1.4f : 1) * Mathf.Lerp(1, .55f, lowSun); a.shadowCascadeCount = lowSun > .5f ? Mathf.Min(2, reach[a].parts) : reach[a].parts; if (terrain) terrain.treeLODBiasMultiplier = TreeBias[TreesNow] / QualitySettings.lodBias * Mathf.Lerp(1, .6f, lowSun); }
        void OnDestroy() { foreach (var p in reach) { p.Key.shadowDistance = p.Value.far; p.Key.shadowCascadeCount = p.Value.parts; } }
        Terrain terrain; float t, settle; int frames, auto; bool manual;

        public void Init(int saved)
        {
            if (RangeApp.Arg("-quality") != null) saved = int.Parse(RangeApp.Arg("-quality")); int vram = SystemInfo.graphicsMemorySize;
            bool integrated = SystemInfo.graphicsDeviceName.Contains("Intel") && !SystemInfo.graphicsDeviceName.Contains("Arc") || SystemInfo.graphicsDeviceName.Contains("Radeon(TM) Graphics");
            auto = integrated || vram < 3000 ? 0 : vram < 5500 ? 1 : 2; Level = saved >= 0 ? Mathf.Min(saved, Ultra) : auto; manual = saved >= 0;
            Use();
            Debug.Log($"[quality] {SystemInfo.graphicsDeviceName}, {vram} MB, {SystemInfo.processorType} -> {Names[Level]}");
            settle = Time.realtimeSinceStartup + 6;
        }
        /// <summary>What the player picked for the seashore; -1 goes with the level.</summary>
        public int Coast { get => coast; set { coast = value; Shore(); } }
        int coast = -1; public HomeRange.Course.GroundMap Map; public int CoastNow => coast >= 0 ? coast : Level > 0 ? 2 : 1; void Shore() { HomeRange.Course.GroundMap.CoastLevel = CoastNow; Map?.Swell(); }
        /// <summary>The mirror in the water (WaterMirror): -1 goes with the level, 0 off, 1 on.</summary>
        public int Mirror = -1; public bool MirrorNow => Mirror >= 0 ? Mirror == 1 : Level == Ultra;
        static void VSync() => QualitySettings.vSyncCount = RangeApp.Arg("-capture") != null ? 0 : 1;
        void Use() { QualitySettings.SetQualityLevel(Level, true); Shader.SetGlobalFloat("_WFull", Level > 0 ? 1 : 0); Shadows(); Shore(); VSync(); Showcase(); }
        // ---- Ultra: for a strong graphics card, never picked by Auto ----
        /// <summary>The course that is open, so its woods can fill up.</summary>
        public HomeRange.Course.CourseBuilder Land; Volume grade;
        void Showcase()
        {
            bool on = Level == Ultra; Shader.SetGlobalFloat("_Ultra", on ? 1 : 0); Land?.Fill(on); if (on && !grade)
            {
                var p = ScriptableObject.CreateInstance<VolumeProfile>(); var c = p.Add<ColorAdjustments>(); c.contrast.Override(14); c.saturation.Override(-2); c.postExposure.Override(.26f); var b = p.Add<Bloom>(); b.threshold.Override(1); b.intensity.Override(.22f); b.scatter.Override(.72f); grade = new GameObject("Ultra look").AddComponent<Volume>(); grade.isGlobal = true; grade.priority = 1; grade.profile = p;
            }
            if (grade) grade.enabled = on;
        }
        void OnEnable() => RenderPipelineManager.beginCameraRendering += Before; void OnDisable() => RenderPipelineManager.beginCameraRendering -= Before;
        void Before(ScriptableRenderContext x, Camera c) => Shader.SetGlobalFloat("_UScreen", Level == Ultra && UltraLight.For(c) ? 1 : 0);
        public void Apply(Terrain tr)
        {
            terrain = tr; HomeRange.Course.GrassField.Level = GrassNow; HomeRange.Course.GrassField.Bunches = Tufts[GrassNow]; tr.detailObjectDistance = Tufts[GrassNow]; tr.detailObjectDensity = Thick[GrassNow];
            tr.heightmapPixelError = new[] { 8, 5, 3, 2 }[Level]; tr.treeMaximumFullLODCount = 50000; Shadows();
        }
        /// <summary>-1 goes back to picking for this PC.</summary>
        public void Set(int level, bool byUser = true) { if (byUser) manual = level >= 0; Level = level < 0 ? auto : Mathf.Min(level, Ultra); less = 0; Use(); if (terrain) Apply(terrain); settle = Time.realtimeSinceStartup + 4; t = frames = 0; }
        void Update()
        {
            if (Time.unscaledDeltaTime > .5f) { t = frames = 0; settle = Mathf.Max(settle, Time.realtimeSinceStartup + 3); return; }      // a course was loading; that says nothing about the frame rate
            t += Time.unscaledDeltaTime; frames++; if (t < 1.5f) return;
            Fps = frames / t; t = frames = 0;
            if (Time.realtimeSinceStartup <= settle || !Application.isFocused || Fps >= 40) return;
            if (trees < 0 && less == 0 && TreesNow > 0) { less = 1; Debug.Log($"[quality] {Fps:0} fps, detailed trees end nearer"); Again(); }
            else if (!manual && Level > 0) { Debug.Log($"[quality] {Fps:0} fps, stepping down"); Set(Level - 1, false); }
        }
    }
}
