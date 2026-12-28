using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Relicfall.Rendering
{
    /// <summary>
    /// URP ScriptableRendererFeature injecting Relicfall/VolumetricFogScatter
    /// raymarched golden-hour volumetric fog & sunbeams before post-processing.
    /// </summary>
    public sealed class VolumetricFogFeature : ScriptableRendererFeature
    {
        [System.Serializable]
        public class Settings
        {
            public Material volumetricFogMaterial;
            public RenderPassEvent passEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        }

        public Settings settings = new();
        private VolumetricFogPass _pass;

        public override void Create()
        {
            _pass = new VolumetricFogPass(settings)
            {
                renderPassEvent = settings.passEvent
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (settings.volumetricFogMaterial == null) return;
            renderer.EnqueuePass(_pass);
        }

        private sealed class VolumetricFogPass : ScriptableRenderPass
        {
            private readonly Settings _settings;
            private RTHandle _tempTarget;

            public VolumetricFogPass(Settings settings)
            {
                _settings = settings;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            }

            [System.Obsolete("Compatibility path for URP 14-17")]
            public override void OnCameraSetup(CommandBuffer cmd, ref RenderingData renderingData)
            {
                var desc = renderingData.cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                RenderingUtils.ReAllocateIfNeeded(ref _tempTarget, desc, name: "_RelicfallVolumetricTemp");
            }

            [System.Obsolete("Compatibility path for URP 14-17")]
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (_settings.volumetricFogMaterial == null) return;
                var cmd = CommandBufferPool.Get("Relicfall Volumetric Fog");
                var source = renderingData.cameraData.renderer.cameraColorTargetHandle;
                Blitter.BlitCameraTexture(cmd, source, _tempTarget, _settings.volumetricFogMaterial, 0);
                Blitter.BlitCameraTexture(cmd, _tempTarget, source);
                context.ExecuteCommandBuffer(cmd);
                CommandBufferPool.Release(cmd);
            }

            public override void OnCameraCleanup(CommandBuffer cmd)
            {
                _tempTarget?.Release();
            }
        }
    }
}
