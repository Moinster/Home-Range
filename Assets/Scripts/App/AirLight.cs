using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HomeRange.App
{
    /// <summary>Morning mist and rays of sun (Air.shader), laid over the player's view after everything else is drawn. Weather decides how much there is; with nothing to show it costs nothing.</summary>
    public class AirLight : ScriptableRendererFeature
    {
        /// <summary>There is mist or sunlit air to draw now.</summary>
        public static bool On; public Shader shader; Material material; Air air;
        public override void Create() => air = new Air { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
        {
            if (!On || !shader || !UltraLight.For(data.cameraData.camera)) return; if (!material) material = CoreUtils.CreateEngineMaterial(shader); air.Material = material; air.ConfigureInput(ScriptableRenderPassInput.Depth); renderer.EnqueuePass(air);
        }
        protected override void Dispose(bool disposing) => CoreUtils.Destroy(material);
        class Air : ScriptableRenderPass
        {
            public Material Material;
            public override void RecordRenderGraph(RenderGraph g, ContextContainer frame)
            {
                var s = frame.Get<UniversalCameraData>().cameraTargetDescriptor; int w = (s.width + 1) / 2, h = (s.height + 1) / 2; var how = new TextureDesc(w, h) { name = "Sunlit air", format = GraphicsFormat.R16G16B16A16_SFloat, filterMode = FilterMode.Point }; var size = new Vector4(1f / w, 1f / h, w, h);
                var a = g.CreateTexture(how); how.name = "Sunlit air, soft"; var b = g.CreateTexture(how); UltraLight.Draw(g, "Sunlit air", Material, 0, a, TextureHandle.nullHandle, default); UltraLight.Draw(g, "Sunlit air, soften", Material, 1, b, a, size); UltraLight.Draw(g, "Sunlit air, add", Material, 2, frame.Get<UniversalResourceData>().activeColorTexture, b, size);
            }
        }
    }
}
