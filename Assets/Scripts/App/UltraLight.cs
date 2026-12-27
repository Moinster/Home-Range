using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>The extra pass of the Ultra graphics level (UltraLight.shader): small shadows, before the ground is drawn.</summary>
    public class UltraLight : ScriptableRendererFeature
    {
        public Shader shader; Material material; Small small;
        public override void Create() => small = new Small { renderPassEvent = RenderPassEvent.AfterRenderingPrePasses + 1 };
        /// <summary>Only the player's own view gets them, not the small pictures of the sky or of trees.</summary>
        public static bool For(Camera c) => c.cameraType == CameraType.Game && !c.targetTexture && c.cullingMask != 0;
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (!For(data.cameraData.camera) || !shader) return; if (!material) material = CoreUtils.CreateEngineMaterial(shader);
            small.Material = material; small.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(small);
        }
        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        class Data { public Material m; public int pass; public TextureHandle from; public Vector4 size; }
        static readonly int Contact = Shader.PropertyToID("_UContact"), Haze = Shader.PropertyToID("_UHaze"), HazeSize = Shader.PropertyToID("_UHazeSize");
        /// <summary>Draws one pass over a whole picture. from = the picture it reads; global = the name under which later passes find the result.</summary>
        public static void Draw(RenderGraph g, string name, Material m, int pass, TextureHandle to, TextureHandle from, Vector4 size, int global = 0)
        {
            using (var b = g.AddRasterRenderPass<Data>(name, out var d))
            {
                d.m = m; d.pass = pass; d.from = from; d.size = size; b.SetRenderAttachment(to, 0); b.UseAllGlobalTextures(true); if (from.IsValid()) b.UseTexture(from); b.AllowPassCulling(false); b.AllowGlobalStateModification(true); if (global != 0) b.SetGlobalTextureAfterPass(to, global);
                b.SetRenderFunc(static (Data q, RasterGraphContext c) => { if (q.from.IsValid()) { c.cmd.SetGlobalTexture(Haze, q.from); c.cmd.SetGlobalVector(HazeSize, q.size); } Blitter.BlitTexture(c.cmd, new Vector4(1, 1, 0, 0), q.m, q.pass); });
            }
        }
        class Small : ScriptableRenderPass
        {
            public Material Material;
            public override void RecordRenderGraph(RenderGraph g, ContextContainer frame)
            {
                var s = frame.Get<UniversalCameraData>().cameraTargetDescriptor; var t = g.CreateTexture(new TextureDesc(s.width, s.height) { name = "Small shadows", format = GraphicsFormat.R8_UNorm, filterMode = FilterMode.Bilinear }); Draw(g, "Small shadows", Material, 0, t, TextureHandle.nullHandle, default, Contact);
            }
        }
    }
}
