using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Unity 6 URP Render Graph Renderer Feature applying the global, material-independent
    /// "Light-Silk Scroll" (轻绢本) visual style to BOTH Scene View and Game View:
    /// - Depth + Normal dual-edge ultra-fine sepia ink outline
    /// - Edge-preserving painterly pigment softening
    /// - Song-dynasty warm paper / celadon shadow color harmonization
    /// - Seamless aged silk grain multiply overlay
    /// </summary>
    public class LightSilkStyleRendererFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Material lightSilkMaterial;
            public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;
            public bool applyInSceneView = true;
        }

        public Settings settings = new Settings();
        private LightSilkStylePass renderPass;

        public override void Create()
        {
            renderPass = new LightSilkStylePass(settings);
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (settings == null || settings.lightSilkMaterial == null)
            {
                return;
            }

            CameraType camType = renderingData.cameraData.cameraType;
            if (camType == CameraType.Preview || camType == CameraType.Reflection)
            {
                return;
            }
            if (camType == CameraType.SceneView && !settings.applyInSceneView)
            {
                return;
            }

            // Skip 2D-only backdrop camera (cullingMask == 0) so 2D scroll canvas isn't affected.
            if (renderingData.cameraData.camera != null && renderingData.cameraData.camera.cullingMask == 0)
            {
                return;
            }

            renderPass.renderPassEvent = settings.injectionPoint;
            renderer.EnqueuePass(renderPass);
        }

        private sealed class LightSilkStylePass : ScriptableRenderPass
        {
            private const string PassName = "LightSilkScrollStyle";
            private readonly Settings settings;

            public LightSilkStylePass(Settings settings)
            {
                this.settings = settings;
                requiresIntermediateTexture = true;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (settings == null || settings.lightSilkMaterial == null)
                {
                    return;
                }

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                if (resourceData.isActiveTargetBackBuffer)
                {
                    return;
                }

                TextureHandle source = resourceData.activeColorTexture;
                if (!source.IsValid())
                {
                    return;
                }

                TextureDesc desc = renderGraph.GetTextureDesc(source);
                desc.name = "_LightSilkScrollTemp";
                desc.clearBuffer = false;
                desc.depthBufferBits = DepthBits.None;
                desc.msaaSamples = MSAASamples.None;

                TextureHandle destination = renderGraph.CreateTexture(desc);
                var blitParams = new RenderGraphUtils.BlitMaterialParameters(source, destination, settings.lightSilkMaterial, 0);
                renderGraph.AddBlitPass(blitParams, passName: PassName);

                resourceData.cameraColor = destination;
            }
        }
    }
}
