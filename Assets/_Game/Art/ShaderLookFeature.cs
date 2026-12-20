using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Stylised contours on the diggable terrain only (Docs/Art/ShaderLook/Prompt.md). Two small passes after the opaque
    /// geometry and the sky, before water and other transparent things:
    /// <list type="number">
    /// <item>Terrain mask: the terrain meshes are drawn once more with the pass "PHTerrainMask" of
    /// <c>Planet Harvest/Earth Terrain</c> into a single-channel target. Each fragment compares itself with the camera
    /// depth, so the mask holds the eye depth of terrain where terrain is the visible surface and nothing where a tool, a
    /// figure, a building, grass or nearer rock covers it. Only the terrain shader has that pass: positive detection,
    /// no layers, no per-chunk flags, no extra materials.</item>
    /// <item>Contour: a full-screen triangle blends the line over the colour target
    /// (Resources/TerrainContour.shader), reading nothing but the mask.</item>
    /// </list>
    /// Nothing is enqueued while the contours are switched off in the look (<see cref="ShaderLook.ContoursActive"/>).
    /// Entered in the renderer assets by Editor/ShaderLookSetup.
    /// </summary>
    public sealed class ShaderLookFeature : ScriptableRendererFeature
    {
        /// <summary>Frames the passes were enqueued in (tests, measurements).</summary>
        public static int Enqueued { get; private set; }

        private Material material;
        private Pass pass;

        public override void Create()
        {
            pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!ShaderLook.ContoursActive) return;
            if (renderingData.cameraData.cameraType != CameraType.Game) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("TerrainContour");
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
            private static readonly ShaderTagId MaskTag = new ShaderTagId("PHTerrainMask");
            public Material Material;

            private sealed class MaskData { public RendererListHandle Terrain; }
            private sealed class LineData { public TextureHandle Mask; public Material Material; }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!Material || resources.isActiveTargetBackBuffer) return;
                var rendering = frameData.Get<UniversalRenderingData>();
                var camera = frameData.Get<UniversalCameraData>();
                var lights = frameData.Get<UniversalLightData>();

                var description = camera.cameraTargetDescriptor;
                description.msaaSamples = 1;
                description.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
                description.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R32_SFloat;
                TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, description, "Geländemaske", true, FilterMode.Point);

                using (var builder = renderGraph.AddRasterRenderPass<MaskData>("Geländemaske", out var data))
                {
                    var drawing = RenderingUtils.CreateDrawingSettings(MaskTag, rendering, camera, lights, SortingCriteria.None);
                    drawing.perObjectData = PerObjectData.None;
                    var list = new RendererListParams(rendering.cullResults, drawing, new FilteringSettings(RenderQueueRange.opaque));
                    data.Terrain = renderGraph.CreateRendererList(list);
                    builder.UseRendererList(data.Terrain);
                    builder.SetRenderAttachment(mask, 0);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.Terrain));
                }

                using (var builder = renderGraph.AddRasterRenderPass<LineData>("Geländekonturen", out var data))
                {
                    data.Mask = mask;
                    data.Material = Material;
                    builder.UseTexture(mask);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0);
                    builder.SetRenderFunc((LineData d, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, d.Mask, new Vector4(1, 1, 0, 0), d.Material, 0));
                }
            }
        }
    }
}
