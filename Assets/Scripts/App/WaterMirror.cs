using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>A true mirror in the water. The course is drawn a second time by an eye that stands as far below the water as the player's view stands above it, and the water shows that picture.
    /// A mirror is flat, so it belongs to one height: the water that fills most of the view. Any other water in sight keeps the lighter reflections it finds on the screen.</summary>
    public class WaterMirror : MonoBehaviour
    {
        /// <summary>The eye below the water, for MirrorPicture.</summary>
        public static Camera Eye { get; private set; }
        public static RTHandle Picture { get; private set; }
        /// <summary>For tests: how much of the mirror shows now, and the height it lies at.</summary>
        public float Strength { get; private set; } public float Level { get; private set; } = float.NaN;
        const int Wide = 16, High = 14; RangeApp app; Camera cam; RenderTexture raw, picture; UniversalAdditionalCameraData how; float next, target = float.NaN, floor, lodWas, farWas, fogWas; Vector3 stood; readonly List<float> levels = new List<float>(); bool drawing; float bend = .12f;       // how far waves bend the picture: 0 = glass, 1 = every wave to the full
        static readonly int At = Shader.PropertyToID("_WMirrorAt"), Vp = Shader.PropertyToID("_WMirrorVP"), Inv = Shader.PropertyToID("_WMirrorInv"), From = Shader.PropertyToID("_WMirrorEye"), Pic = Shader.PropertyToID("_WMirror");

        public void Init(RangeApp app, Camera cam)
        {
            this.app = app; this.cam = cam; if (RangeApp.Arg("-mirrorbend") != null) bend = float.Parse(RangeApp.Arg("-mirrorbend"), System.Globalization.CultureInfo.InvariantCulture); Shader.SetGlobalVector(At, Vector4.zero); var water = app.Course.Map?.Water; if (water == null) { enabled = false; return; } floor = app.Course.Terrain.transform.position.y; foreach (float y in water.Levels()) levels.Add(y + floor); if (app.Course.Map.SeaLevel > -9000) levels.Add(app.Course.Map.SeaLevel);
            Debug.Log($"[mirror] {levels.Count} heights of still water"); if (levels.Count == 0) enabled = false;
        }
        void OnEnable() { RenderPipelineManager.beginContextRendering += Place; RenderPipelineManager.beginCameraRendering += Before; RenderPipelineManager.endCameraRendering += After; }
        void OnDisable() { RenderPipelineManager.beginContextRendering -= Place; RenderPipelineManager.beginCameraRendering -= Before; RenderPipelineManager.endCameraRendering -= After; Shader.SetGlobalVector(At, Vector4.zero); if (Eye) Eye.enabled = false; }
        void OnDestroy() { Free(); if (Eye) Destroy(Eye.gameObject); Eye = null; }
        void Free() { if (Eye) Eye.targetTexture = null; Picture?.Release(); Picture = null; foreach (var t in new[] { raw, picture }) if (t) { t.Release(); Destroy(t); } raw = picture = null; }

        void LateUpdate()
        {
            bool want = app.Quality.MirrorNow; var p = cam.transform.position; bool jumped = (p - stood).sqrMagnitude > 36; stood = p;
            if (!want) target = float.NaN; else if (jumped || Time.unscaledTime > next) { next = Time.unscaledTime + .2f; Pick(); }
            if (jumped) { Strength = 0; Level = target; if (!float.IsNaN(target)) Strength = 1; }
            bool same = !float.IsNaN(target) && !float.IsNaN(Level) && Mathf.Abs(target - Level) < .01f; Strength = Mathf.MoveTowards(Strength, same ? 1 : 0, Time.unscaledDeltaTime / .35f); if (Strength <= 0) Level = target;       // fades out before it moves to other water
            bool on = !float.IsNaN(Level) && p.y > Level + .05f && (same || Strength > 0); if (!on) Strength = 0; if (on) Ready(); if (Eye) Eye.enabled = on; if (!want && picture && Strength <= 0) Free();
        }
        /// <summary>Which water fills most of the view? Lines of sight over the picture, each to the first water it meets that no land hides.</summary>
        void Pick()
        {
            float best = 0, now = 0; target = float.NaN; var c = app.Course.Info; var water = app.Course.Map.Water; var count = new float[levels.Count]; float sea = app.Course.Map.SeaLevel;
            for (int y = 0; y < High; y++) for (int x = 0; x < Wide; x++)
            {
                float v = (y + .5f) / High; var r = cam.ViewportPointToRay(new Vector3((x + .5f) / Wide, v * v * .25f + v * .75f, 0)); if (r.direction.y > -.0015f) continue; int hit = -1; float near = float.MaxValue;
                for (int i = 0; i < levels.Count; i++)
                {
                    float t = (levels[i] - r.origin.y) / r.direction.y; if (t <= 0 || t >= near || t > 5000) continue; var q = r.origin + r.direction * t; float a = q.x + c.tee[0], b = q.z + c.tee[1]; if (a < 0 || b < 0 || a > c.size || b > c.size) { if (Mathf.Abs(levels[i] - sea) > .01f) continue; } else { float top = water.Top(a, b); if (float.IsNaN(top) || Mathf.Abs(top + floor - levels[i]) > .04f) continue; } near = t; hit = i;
                }
                if (hit >= 0 && !Physics.Linecast(r.origin, r.origin + r.direction * (near - .1f))) count[hit]++;
            }
            for (int i = 0; i < count.Length; i++) { if (!float.IsNaN(Level) && Mathf.Abs(levels[i] - Level) < .01f) { count[i] = count[i] * 1.5f; now = count[i]; } if (count[i] >= 3 /* a glimpse far away is not worth drawing the course twice */ && count[i] > best) { best = count[i]; target = levels[i]; } }
        }
        void Ready()
        {
            float k = app.Quality.Level >= 2 ? .7f : .5f; int w = Mathf.Max(64, (int)(cam.pixelWidth * k)), h = Mathf.Max(64, (int)(cam.pixelHeight * k)); if (!Eye)
            {
                Eye = new GameObject("Mirror eye").AddComponent<Camera>(); Eye.enabled = false; how = Eye.GetUniversalAdditionalCameraData(); how.SetRenderer(1); how.renderPostProcessing = false; how.requiresColorOption = CameraOverrideOption.Off; how.requiresDepthOption = CameraOverrideOption.Off; how.antialiasing = AntialiasingMode.None; Eye.allowMSAA = false; Eye.allowHDR = true; Eye.useOcclusionCulling = false;
            }
            how.renderShadows = app.Quality.Level >= 2; if (picture && picture.width == w && picture.height == h && picture.IsCreated()) return; Free();
            raw = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "Mirror, drawn" }; picture = new RenderTexture(w, h, 0, RenderTextureFormat.ARGBHalf) { name = "Mirror", useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; raw.Create(); picture.Create(); Picture = RTHandles.Alloc(picture); Eye.targetTexture = raw; Shader.SetGlobalTexture(Pic, picture);
        }
        /// <summary>Right before anything is drawn, when the view stands where it will be drawn from.</summary>
        void Place(ScriptableRenderContext x, List<Camera> all)
        {
            if (!Eye || !Eye.enabled || !picture || float.IsNaN(Level)) return; var t = cam.transform; Vector3 Flip(Vector3 v) => new Vector3(v.x, -v.y, v.z); var p = t.position; p.y = 2 * Level - p.y;
            // The picture is upside down as well as mirrored, so that it is an ordinary view and nothing turns inside out
            Eye.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Flip(t.forward), -Flip(t.up))); Eye.depth = cam.depth - 10; Eye.clearFlags = cam.clearFlags; Eye.backgroundColor = cam.backgroundColor; Eye.cullingMask = cam.cullingMask & ~(1 << 4); Eye.nearClipPlane = cam.nearClipPlane; Eye.farClipPlane = cam.farClipPlane; Eye.fieldOfView = cam.fieldOfView; Eye.aspect = cam.aspect;
            var m = cam.projectionMatrix; m.m00 *= .92f; m.m11 *= .92f; Eye.projectionMatrix = m; var view = Eye.worldToCameraMatrix;      // a little wider than the view, for waves that lean outwards
            var cut = view.inverse.transpose * new Vector4(0, 1, 0, -(Level - .06f)); Eye.projectionMatrix = m = Eye.CalculateObliqueMatrix(cut); var vp = GL.GetGPUProjectionMatrix(m, true) * view;      // nothing below the water is drawn
            Shader.SetGlobalMatrix(Vp, vp); Shader.SetGlobalMatrix(Inv, vp.inverse); Shader.SetGlobalVector(From, new Vector4(p.x, p.y, p.z, Level)); Shader.SetGlobalTexture(Pic, picture);
        }
        void Before(ScriptableRenderContext x, Camera c)
        {
            Shader.SetGlobalVector(At, UltraLight.For(c) && Strength > 0 && Eye && Eye.enabled && picture ? new Vector4(Level, Strength, picture.height * .5f * cam.projectionMatrix.m11, bend) : Vector4.zero); if (c != Eye || drawing) return;
            // The fog is added afterwards from true distances (MirrorPicture); a slanted front edge would upset it. Trees and shadows end a little nearer
            drawing = true; fogWas = RenderSettings.fogDensity; Shader.SetGlobalFloat("_WMirrorFog", RenderSettings.fog ? fogWas : 0); Shader.SetGlobalColor("_WMirrorHaze", RenderSettings.fogColor.linear); RenderSettings.fogDensity = 0; lodWas = QualitySettings.lodBias; QualitySettings.lodBias = lodWas * .5f; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) { farWas = a.shadowDistance; a.shadowDistance = Mathf.Min(farWas, 120); }
        }
        void After(ScriptableRenderContext x, Camera c)
        {
            if (c != Eye || !drawing) return; drawing = false; RenderSettings.fogDensity = fogWas; QualitySettings.lodBias = lodWas; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) a.shadowDistance = farWas; if (picture) picture.GenerateMips();
        }
    }
}
