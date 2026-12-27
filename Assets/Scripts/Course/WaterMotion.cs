using UnityEngine;
using UnityEngine.Rendering;

namespace HomeRange.Course
{
    /// <summary>Keeps the water of a course moving: the wind's waves, and rings where a ball falls in.</summary>
    public class WaterMotion : MonoBehaviour
    {
        const int N = 256, Tiles = 4; const float Patch = 18, Tick = 1 / 90f, Speed = 1.35f;
        static readonly Vector4 Sizes = new Vector4(13, 3.1f, 163, 37);
        ComputeShader waves; Material look; RenderTexture seeds, work, done, ringA, ringB; Texture shore; Vector4 land, ringAt; Vector2 blow; float ringUntil, owed, again; Vector4 second; bool ready; Renderer sheet; int seed, move, turn, finish, rings;
        /// <summary>A second sheet that shows the same waves: the open sea.</summary>
        public Renderer Also { get; set; }
        public bool Ringing => Time.time < ringUntil;
        /// <summary>For tests: the highest ring now, and how far from the middle of the patch the water moves, in metres.</summary>
        public (float high, float wide) Rings()
        {
            var old = RenderTexture.active; RenderTexture.active = ringA; var t = new Texture2D(N, N, TextureFormat.RGFloat, false, true); t.ReadPixels(new Rect(0, 0, N, N), 0, 0); t.Apply(); RenderTexture.active = old; var v = t.GetRawTextureData<Vector2>(); float high = 0, wide = 0;
            for (int i = 0; i < v.Length; i++) { float h = Mathf.Abs(v[i].x); high = Mathf.Max(high, h); if (h > .002f) wide = Mathf.Max(wide, new Vector2(i % N - N / 2, i / N - N / 2).magnitude * Patch / N); } Destroy(t); return (high, wide);
        }

        public void Init(CourseArt art, Texture shore, Vector4 land)
        {
            waves = Instantiate(art.waves); look = art.water; this.shore = shore; this.land = land; sheet = GetComponent<Renderer>(); if (!SystemInfo.supportsComputeShaders) { Debug.LogWarning("[water] this graphics card can't move the water"); enabled = false; return; }
            seed = waves.FindKernel("Seed"); move = waves.FindKernel("Move"); turn = waves.FindKernel("Turn"); finish = waves.FindKernel("Finish"); rings = waves.FindKernel("Rings");
            RenderTexture Make(RenderTextureFormat f, int deep, bool mips, TextureWrapMode wrap) { var t = new RenderTexture(N, N, 0, f, RenderTextureReadWrite.Linear) { enableRandomWrite = true, useMipMap = mips, autoGenerateMips = false, wrapMode = wrap, filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear, anisoLevel = mips ? 8 : 0 }; if (deep > 1) { t.dimension = TextureDimension.Tex2DArray; t.volumeDepth = deep; } t.Create(); return t; }
            seeds = Make(RenderTextureFormat.ARGBFloat, Tiles, false, TextureWrapMode.Clamp); work = Make(RenderTextureFormat.ARGBFloat, Tiles, false, TextureWrapMode.Clamp); done = Make(RenderTextureFormat.ARGBHalf, Tiles, true, TextureWrapMode.Repeat); ringA = Make(RenderTextureFormat.RGFloat, 1, false, TextureWrapMode.Clamp); ringB = Make(RenderTextureFormat.RGFloat, 1, false, TextureWrapMode.Clamp);
            // Each tile takes over where the larger one gets too coarse
            float K(int t, float n) => 2 * Mathf.PI / Sizes[t] * n; waves.SetVectorArray("_Tile", new[] { new Vector4(Sizes.x, K(0, 1.5f), K(1, 4), 160), new Vector4(Sizes.y, K(1, 4), K(1, 120), 160), new Vector4(Sizes.z, K(2, 1.5f), K(3, 4), 60000), new Vector4(Sizes.w, K(3, 4), K(0, 5), 60000) });
            waves.SetTexture(seed, "_Seeds", seeds); waves.SetTexture(move, "_Seeds", seeds); waves.SetTexture(move, "_Work", work); waves.SetTexture(turn, "_Work", work); waves.SetTexture(finish, "_Work", work); waves.SetTexture(finish, "_Out", done); waves.SetTexture(rings, "_Bank", shore); waves.SetVector("_BankAt", land);
            Shader.SetGlobalTexture("_WWaves", done); Shader.SetGlobalVector("_WSize", Sizes); Shader.SetGlobalVector("_WRingAt", Vector4.zero); Shader.SetGlobalTexture("_WRings", ringA); ready = true;
        }
        void OnDestroy() { foreach (var t in new[] { seeds, work, done, ringA, ringB }) if (t) { t.Release(); Destroy(t); } if (waves) Destroy(waves); Shader.SetGlobalVector("_WRingAt", Vector4.zero); }

        void Update()
        {
            if (!ready || !sheet.isVisible && !(Also && Also.isVisible)) return; var way = Air.Way; float mps = Mathf.Max(1.6f, Air.Mph * .447f); var now = way * mps; bool fresh = (now - blow).sqrMagnitude > .01f || !seeds.IsCreated();
            waves.SetVector("_Blow", new Vector4(way.x, way.y, mps, Time.time % 3600)); if (fresh) { blow = now; waves.Dispatch(seed, N / 8, N / 8, Tiles); }
            waves.Dispatch(move, N / 8, N / 8, Tiles); for (int a = 0; a < 2; a++) { waves.SetInt("_Axis", a); waves.Dispatch(turn, N, Tiles, 1); } waves.Dispatch(finish, N / 8, N / 8, Tiles); done.GenerateMips();
            if (!Ringing) { if (ringAt.w > 0) { ringAt = default; Shader.SetGlobalVector("_WRingAt", ringAt); } return; }
            owed = Mathf.Min(owed + Time.deltaTime, Tick * 8); while (owed >= Tick) { owed -= Tick; bool now2 = again > 0 && Time.time > again; Step(now2 ? second : Vector4.zero); if (now2) again = 0; }
        }
        void Step(Vector4 drop)
        {
            float stiff = Speed * Tick / (Patch / N); waves.SetVector("_Drop", drop); waves.SetVector("_RingAt", new Vector4(ringAt.x, ringAt.y, Patch, stiff * stiff * 4)); waves.SetTexture(rings, "_RingFrom", ringA); waves.SetTexture(rings, "_RingTo", ringB); waves.Dispatch(rings, N / 8, N / 8, 1); (ringA, ringB) = (ringB, ringA); Shader.SetGlobalTexture("_WRings", ringA);
        }
        /// <summary>Something hits the water here. hard: 0 to 1.</summary>
        public void Drop(Vector3 at, float hard)
        {
            if (!ready) return; var p = new Vector2(at.x, at.z); var mid = new Vector2(ringAt.x, ringAt.y) + Vector2.one * Patch / 2;
            if (!Ringing || Vector2.Distance(p, mid) > Patch * .3f) { var c = p - Vector2.one * Patch / 2; ringAt = new Vector4(c.x, c.y, Patch, 1); foreach (var t in new[] { ringA, ringB }) { var old = RenderTexture.active; RenderTexture.active = t; GL.Clear(false, true, Color.clear); RenderTexture.active = old; } owed = 0; }
            ringUntil = Time.time + 9; Shader.SetGlobalVector("_WRingAt", ringAt); var d = new Vector4((p.x - ringAt.x) / Patch, (p.y - ringAt.y) / Patch, Mathf.Lerp(.2f, .34f, hard), Mathf.Lerp(.08f, .26f, hard)); Step(d); d.z *= .7f; d.w *= .6f; second = d; again = Time.time + .38f;      // the hole closes, a column jumps up and falls back
        }
    }
}
