using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>Finishes the picture of the mirror in the water (Mirror.shader): adds the haze, and keeps for every pixel how far it is from the water to what is mirrored there.</summary>
    public class MirrorPicture : ScriptableRendererFeature
    {
        public Shader shader; Material material; Keep keep;
        public override void Create() => keep = new Keep { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing, requiresIntermediateTexture = true };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (!shader || data.cameraData.camera != WaterMirror.Eye || WaterMirror.Picture == null) return; if (!material) material = CoreUtils.CreateEngineMaterial(shader); keep.Material = material; keep.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(keep);
        }
        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);

        class Data { public Material m; public TextureHandle from; }
        class Keep : ScriptableRenderPass
        {
            public Material Material;
            public override void RecordRenderGraph(RenderGraph g, ContextContainer frame)
            {
                var from = frame.Get<UniversalResourceData>().activeColorTexture; var to = g.ImportTexture(WaterMirror.Picture); using var b = g.AddRasterRenderPass<Data>("Mirror in the water", out var d); d.m = Material; d.from = from; b.UseTexture(from); b.UseAllGlobalTextures(true); b.SetRenderAttachment(to, 0); b.AllowPassCulling(false);
                b.SetRenderFunc(static (Data q, RasterGraphContext c) => Blitter.BlitTexture(c.cmd, q.from, new Vector4(1, 1, 0, 0), q.m, 0));
            }
        }
    }
}
