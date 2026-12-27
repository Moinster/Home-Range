using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>What windows mirror: one picture all around, taken once at every building (or group of buildings close together), and again when the weather or the hour changes.
    /// One side of one picture is taken per frame, the nearest building first, so nothing stutters. Glass.hlsl finds the picture that belongs to a window.</summary>
    public class WindowLight : MonoBehaviour
    {
        const int Size = 256, Most = 16; class Site { public Vector3 At; public Bounds Box; public Renderer[] Own; public bool Done; public float Rank; }
        RangeApp app; List<Site> sites = new List<Site>(); RenderTexture all, one; Camera eye; Coroutine work; readonly Vector4[] at = new Vector4[Most];
        /// <summary>For tests: how many buildings have their picture, and how many should.</summary>
        public (int done, int all) Now => (sites.Count(s => s.Done), sites.Count);

        public void Init(RangeApp app)
        {
            this.app = app; Shader.SetGlobalFloat("_GlassCount", 0); if (app.Quality.Level == 0 || !SystemInfo.supportsCubemapArrayTextures) return; var land = app.Course; var stuff = new[] { "Models", "Buildings" }.Select(n => land.Root.Find(n)).Where(t => t).SelectMany(t => t.GetComponentsInChildren<Renderer>()).ToArray(); var found = new List<(Bounds box, bool made)>();
            foreach (var r in stuff) if (r.sharedMaterial && r.sharedMaterial.HasProperty("_Rough") && r.sharedMaterial.GetFloat("_Rough") <= .2f) found.Add((r.bounds, true));
            if (land.Town != null) foreach (var b in land.Town.List()) if (!b.pier) { var q = new Bounds(new Vector3(b.outline[0].x, b.floor, b.outline[0].y), Vector3.zero); foreach (var o in b.outline) { q.Encapsulate(new Vector3(o.x, b.floor, o.y)); q.Encapsulate(new Vector3(o.x, b.top, o.y)); } found.Add((q, false)); }
            // Buildings that stand close together share a picture
            foreach (var (box, made) in found.OrderByDescending(f => f.made).ThenByDescending(f => f.box.size.x * f.box.size.z)) { var s = sites.FirstOrDefault(q => { var a = q.Box.center - box.center; a.y = 0; return a.magnitude < 45; }); if (s == null) sites.Add(s = new Site { Box = box, Rank = made ? -1e6f : 0 }); else if ((s.Box.size + box.size).magnitude < 160) s.Box.Encapsulate(box); }
            var play = app.Round != null ? app.Round.File.holes.SelectMany(h => h.way.Select(w => new Vector2(w[0], w[1])).Append(new Vector2(h.pin[0], h.pin[1]))).ToArray() : new[] { Vector2.zero }; foreach (var s in sites) { var m = new Vector2(s.Box.center.x, s.Box.center.z); s.Rank += play.Min(p => Vector2.Distance(p, m)); }
            sites = sites.OrderBy(s => s.Rank).Take(app.Quality.Level == 1 ? 6 : Most).ToList(); if (sites.Count == 0) return;
            foreach (var s in sites) { var c = s.Box.center; float g = land.HeightAt(c.x, c.z); s.At = new Vector3(c.x, Mathf.Max(g + 2, Mathf.Min(s.Box.center.y, g + 5)), c.z); var near = new Bounds(s.Box.center, s.Box.size + new Vector3(6, 30, 6)); s.Own = stuff.Where(r => r.bounds.Intersects(near)).ToArray(); }
            RenderTexture Make(TextureDimension d, int deep) { var t = new RenderTexture(Size, Size, d == TextureDimension.Cube ? 24 : 0, RenderTextureFormat.RGB111110Float) { dimension = d, useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear }; if (deep > 1) t.volumeDepth = deep; t.Create(); return t; }
            all = Make(TextureDimension.CubeArray, sites.Count * 6); one = Make(TextureDimension.Cube, 1); Shader.SetGlobalTexture("_GlassSky", all); eye = new GameObject("Window eye").AddComponent<Camera>(); eye.enabled = false; eye.allowMSAA = false; eye.nearClipPlane = .3f; eye.farClipPlane = 2500; eye.clearFlags = CameraClearFlags.Skybox; var how = eye.GetUniversalAdditionalCameraData(); how.SetRenderer(1); how.renderPostProcessing = false;
            Debug.Log($"[glass] {found.Count} buildings with glass, {sites.Count} pictures"); Again();
        }
        void OnDestroy() { Shader.SetGlobalFloat("_GlassCount", 0); foreach (var t in new[] { all, one }) if (t) { t.Release(); Destroy(t); } if (eye) Destroy(eye.gameObject); }
        /// <summary>The light has changed: take the pictures anew. The old ones stay until then.</summary>
        public void Again() { if (sites.Count == 0 || !isActiveAndEnabled) return; if (work != null) StopCoroutine(work); work = StartCoroutine(Take()); }
        IEnumerator Take()
        {
            yield return null; yield return null; var left = new List<Site>(sites); while (left.Count > 0)
            {
                var p = app.cam.transform.position; var s = left.OrderBy(q => (q.At - p).sqrMagnitude).First(); left.Remove(s); int i = sites.IndexOf(s); eye.transform.position = s.At;
                for (int f = 0; f < 6; f++)
                {
                    var hid = s.Own.Where(r => r && !r.forceRenderingOff).ToArray(); foreach (var r in hid) r.forceRenderingOff = true; float bias = QualitySettings.lodBias; QualitySettings.lodBias = bias * .5f; bool ok = eye.RenderToCubemap(one, 1 << f); QualitySettings.lodBias = bias; foreach (var r in hid) r.forceRenderingOff = false;
                    if (!ok) { Debug.LogError("[glass] FAIL no picture"); yield break; } yield return null;
                }
                one.GenerateMips(); for (int f = 0; f < 6; f++) for (int m = 0; m < one.mipmapCount; m++) Graphics.CopyTexture(one, f, m, all, i * 6 + f, m); s.Done = true; for (int k = 0; k < sites.Count; k++) at[k] = new Vector4(sites[k].At.x, sites[k].At.y, sites[k].At.z, sites[k].Done ? 1 : 0); Shader.SetGlobalVectorArray("_GlassAt", at); Shader.SetGlobalFloat("_GlassCount", sites.Count);
            }
            Debug.Log($"[glass] {sites.Count} pictures taken"); work = null;
        }
    }
}
