using UnityEngine;
using UnityEngine.Rendering;

namespace HomeRange.App
{
    /// <summary>The clouds: one map of them, drawn anew twice a second (Clouds.shader). It gives the shadows that slide over the course (Sun.hlsl) and, on the better graphics levels, thick clouds over the whole sky.
    /// Those are painted into a round picture a strip per frame, and the sky fades from one finished picture to the next, so they cost the same little bit all the time.</summary>
    public class Clouds
    {
        const float Wide = 24, High = 480, PerMetre = 1.5f / High, Thick = .65f; const int MapSize = 1024, Strips = 32;       // Wide: size of the map, in the measure the clouds are drawn in; High: how high they float, in metres
        readonly Material sky, map, dome; RenderTexture cover; readonly RenderTexture[] domes = new RenderTexture[3]; int size, strip = Strips; float next, began, took = .5f, turn; Vector3 stood; readonly CommandBuffer cmd = new CommandBuffer { name = "Clouds" };
        static readonly int To = Shader.PropertyToID("_To"), How = Shader.PropertyToID("_DomeHow"), DomeId = Shader.PropertyToID("_Dome"), A = Shader.PropertyToID("_DomeA"), B = Shader.PropertyToID("_DomeB"), See = Shader.PropertyToID("_CloudSee"), Cloud = Shader.PropertyToID("_Cloud"), At = Shader.PropertyToID("_CoverAt"), Cover = Shader.PropertyToID("_Cover"), Ground = Shader.PropertyToID("_ACover"), GroundAt = Shader.PropertyToID("_ACoverAt"), GroundGo = Shader.PropertyToID("_ACoverGo");
        static readonly string[] Painted = { "_CloudLit", "_CloudDark", "_SunDir", "_SunCol" };

        public Clouds(Material sky, Material draw) { this.sky = sky; map = new Material(draw); dome = new Material(draw); }
        public void Free() { Shader.SetGlobalVector(GroundAt, Vector4.zero); cmd.Release(); Object.Destroy(map); Object.Destroy(dome); Drop(ref cover); Pictures(0); }
        static void Drop(ref RenderTexture t) { if (t) { t.Release(); Object.Destroy(t); } t = null; }
        void Pictures(int n) { if (size == n && (n == 0 || domes[0])) return; size = n; for (int i = 0; i < 3; i++) { Drop(ref domes[i]); if (n > 0) { domes[i] = new RenderTexture(n, n, 0, RenderTextureFormat.ARGBHalf) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "Clouds" }; domes[i].Create(); } } strip = Strips; }
        /// <summary>No clouds of our own: the sky is a photo.</summary>
        public void Off() { Shader.SetGlobalVector(GroundAt, Vector4.zero); sky.SetVector(DomeId, Vector4.zero); Pictures(0); }

        /// <summary>Every frame. drift: how far the clouds have come; age: how much they have changed; shade: how dark their shadows are; all: draw everything at once, because the weather has changed.</summary>
        public void Draw(Vector3 eye, Vector2 drift, float age, float shade, Vector3 toSun, float cover01, int level, bool all)
        {
            all |= (eye - stood).sqrMagnitude > 90 * 90; stood = eye; var see = new Vector4(eye.x, eye.z, PerMetre, age); var go = new Vector4(cover01, .34f, drift.x, drift.y); sky.SetVector(See, see); sky.SetVector(Cloud, go); var mid = new Vector2(eye.x, eye.z) * PerMetre + drift;
            if (!cover) { cover = new RenderTexture(MapSize, MapSize, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear) { useMipMap = true, autoGenerateMips = false, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp, name = "Map of clouds" }; cover.Create(); all = true; }
            if (cover && !cover.IsCreated()) { cover.Create(); all = true; }
            if (all || Time.unscaledTime > next)
            {
                next = Time.unscaledTime + .5f; float dot = Wide / MapSize; var at = new Vector4(Mathf.Floor((mid.x - Wide / 2) / dot) * dot, Mathf.Floor((mid.y - Wide / 2) / dot) * dot, 1 / Wide, shade); map.SetVector(See, see); map.SetVector(Cloud, go); map.SetVector(At, at); map.SetVector(To, new Vector4(1f / MapSize, 0));
                cmd.Clear(); cmd.SetRenderTarget(cover, 0); cmd.DrawProcedural(Matrix4x4.identity, map, 0, MeshTopology.Triangles, 3); cmd.GenerateMips(cover); Graphics.ExecuteCommandBuffer(cmd); Shader.SetGlobalTexture(Ground, cover); Shader.SetGlobalVector(GroundAt, at); mapAt = at;
            }
            float up = toSun.y + .13f; Shader.SetGlobalVector(GroundGo, new Vector4(drift.x + toSun.x / up * 1.5f, drift.y + toSun.z / up * 1.5f, PerMetre));
            int want = level == 0 ? 0 : level == AutoQuality.Ultra ? 2048 : 1280; if (want != size) { Pictures(want); all = true; } if (want == 0) { sky.SetVector(DomeId, Vector4.zero); return; }
            for (int i = 0; i < 3; i++) if (!domes[i].IsCreated()) { domes[i].Create(); all = true; }
            if (all) { Start(see, go, level); Paint(domes[2], 0, Strips); Turn(); Graphics.CopyTexture(domes[1], domes[0]); strip = Strips; began = Time.unscaledTime - 9; }
            if (strip >= Strips) { Start(see, go, level); strip = 0; }
            Paint(domes[2], strip, 1); if (++strip >= Strips) Turn(); sky.SetVector(DomeId, new Vector4(1, Mathf.Clamp01((Time.unscaledTime - began) / took))); sky.SetTexture(A, domes[0]); sky.SetTexture(B, domes[1]);
        }
        Vector4 mapAt;
        /// <summary>Everything a picture needs is held still until it is finished.</summary>
        void Start(Vector4 see, Vector4 go, int level) { foreach (var n in Painted) dome.SetVector(n, sky.GetVector(n)); dome.SetVector(See, see); dome.SetVector(Cloud, go); turn = Mathf.Repeat(turn + .618f, 1); dome.SetVector(How, new Vector4(level == AutoQuality.Ultra ? 48 : level == 2 ? 28 : 18, Thick, turn)); dome.SetVector(To, new Vector4(1f / size, 0)); }
        void Paint(RenderTexture t, int from, int n) { dome.SetTexture(Cover, cover); dome.SetVector(At, mapAt); cmd.Clear(); cmd.SetRenderTarget(t); cmd.SetViewport(new Rect(0, from * size / Strips, size, n * size / Strips)); cmd.DrawProcedural(Matrix4x4.identity, dome, 1, MeshTopology.Triangles, 3); Graphics.ExecuteCommandBuffer(cmd); }
        void Turn() { (domes[0], domes[1], domes[2]) = (domes[1], domes[2], domes[0]); took = Mathf.Clamp(Time.unscaledTime - began, .1f, 2); began = Time.unscaledTime; }
    }
}
