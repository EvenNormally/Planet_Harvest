using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// The underwater picture: one full-screen pass before post-processing (Resources/Underwater.shader) that fogs,
    /// tints and lights everything seen through water. It is only enqueued while the camera's lens touches the water
    /// (<see cref="Blend"/> &gt; 0, set by <see cref="UnderwaterView"/>): above water it costs nothing.
    /// Entered in the renderer assets by Editor/UnderwaterFeatureSetup.
    /// </summary>
    public sealed class UnderwaterFeature : ScriptableRendererFeature
    {
        /// <summary>0 = above water, 1 = under water (the view writes it every frame).</summary>
        public static float Blend;
        /// <summary>Frames the pass was enqueued in (tests, measurements).</summary>
        public static int Enqueued { get; private set; }

        private Material material;
        private Pass pass;

        public override void Create()
        {
            pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (Blend <= 0) return;
            var type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("Underwater");
                if (!shader) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }
            pass.Material = material;
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(pass);
            Enqueued++;
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            public Material Material;

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!Material || resources.isActiveTargetBackBuffer) return;
                var source = resources.activeColorTexture;
                var description = renderGraph.GetTextureDesc(source);
                description.name = "Unterwasser";
                description.clearBuffer = false;
                description.depthBufferBits = 0;
                var target = renderGraph.CreateTexture(description);
                renderGraph.AddBlitPass(new RenderGraphUtils.BlitMaterialParameters(source, target, Material, 0), "Unterwasser");
                resources.cameraColor = target;
            }
        }
    }
}
