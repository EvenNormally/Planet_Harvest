using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RendererUtils;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Stylised lines (Docs/Art/ShaderLook/Prompt.md, ENTSCHEIDUNGEN #262, #274): contours on the diggable terrain and ink
    /// lines on the industrial equipment. Each kind is two small passes after the opaque geometry and the sky, before water
    /// and other transparent things:
    /// <list type="number">
    /// <item>Terrain mask: the terrain meshes are drawn once more with the pass "PHTerrainMask" of
    /// <c>Planet Harvest/Earth Terrain</c> into a single-channel target. Each fragment compares itself with the camera
    /// depth, so the mask holds the eye depth of terrain where terrain is the visible surface and nothing where a tool, a
    /// figure, a building, grass or nearer rock covers it. Only the terrain shader has that pass: positive detection,
    /// no layers, no per-chunk flags, no extra materials.</item>
    /// <item>Contour: a full-screen triangle blends the line over the colour target
    /// (Resources/TerrainContour.shader, pass 0), reading the mask and the camera depth.</item>
    /// <item>Ink mask and ink: the same for the pass "PHInkMask", which only <c>Planet Harvest/Field Finish Worn</c> has
    /// (buildings, elevator, machines, vehicles, robots, tools); the line pass (1) also reads the camera normals for creases.</item>
    /// </list>
    /// Preview cameras of the interface are left out (<see cref="IsPreview"/>).
    /// Nothing is enqueued while both kinds are switched off in the look (<see cref="ShaderLook.ContoursActive"/>,
    /// <see cref="ShaderLook.InkActive"/>).
    /// Entered in the renderer assets by Editor/ShaderLookSetup.
    /// </summary>
    public sealed class ShaderLookFeature : ScriptableRendererFeature
    {
        /// <summary>Frames the passes were enqueued in (tests, measurements).</summary>
        public static int Enqueued { get; private set; }

        /// <summary>Frames the ink passes were enqueued in.</summary>
        public static int InkEnqueued { get; private set; }

        private Material material;
        private Pass pass;

        public override void Create()
        {
            pass = new Pass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            bool contours = ShaderLook.ContoursActive, ink = ShaderLook.InkActive;
            if (!contours && !ink) return;
            if (renderingData.cameraData.cameraType != CameraType.Game || IsPreview(renderingData.cameraData.camera)) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("TerrainContour");
                if (!shader) return;
                material = CoreUtils.CreateEngineMaterial(shader);
            }
            pass.Material = material;
            pass.Contours = contours;
            pass.Ink = ink;
            pass.ConfigureInput(ink ? ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal : ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(pass);
            if (contours) Enqueued++;
            if (ink) InkEnqueued++;
        }

        /// <summary>
        /// True for the small stages filmed into a texture of the interface (backpack figure, character screen, world map):
        /// they show neither diggable terrain nor equipment, so the lines would only cost two extra scene passes. They are
        /// recognised by a target texture together with switched-off shadows; pictures of the game itself taken into a
        /// texture (tests, screenshot and icon tools) keep their shadows and therefore their lines.
        /// </summary>
        public static bool IsPreview(Camera camera) =>
            camera && camera.targetTexture && camera.TryGetComponent(out UniversalAdditionalCameraData data) && !data.renderShadows;

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(material);
            material = null;
        }

        private sealed class Pass : ScriptableRenderPass
        {
            private static readonly ShaderTagId TerrainTag = new ShaderTagId("PHTerrainMask"), InkTag = new ShaderTagId("PHInkMask");
            public Material Material;
            public bool Contours, Ink;

            private sealed class MaskData { public RendererListHandle List; }
            private sealed class LineData { public TextureHandle Mask; public Material Material; public int Pass; }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                var resources = frameData.Get<UniversalResourceData>();
                if (!Material || resources.isActiveTargetBackBuffer) return;
                if (Contours) Lines(renderGraph, frameData, resources, TerrainTag, 0, "Geländemaske", "Geländekonturen");
                if (Ink) Lines(renderGraph, frameData, resources, InkTag, 1, "Technikmaske", "Technikkonturen");
            }

            private void Lines(RenderGraph renderGraph, ContextContainer frameData, UniversalResourceData resources, ShaderTagId tag,
                int linePass, string maskName, string lineName)
            {
                var rendering = frameData.Get<UniversalRenderingData>();
                var camera = frameData.Get<UniversalCameraData>();
                var lights = frameData.Get<UniversalLightData>();

                var description = camera.cameraTargetDescriptor;
                description.msaaSamples = 1;
                description.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
                description.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R32_SFloat;
                TextureHandle mask = UniversalRenderer.CreateRenderGraphTexture(renderGraph, description, maskName, true, FilterMode.Point);

                using (var builder = renderGraph.AddRasterRenderPass<MaskData>(maskName, out var data))
                {
                    var drawing = RenderingUtils.CreateDrawingSettings(tag, rendering, camera, lights, SortingCriteria.None);
                    drawing.perObjectData = PerObjectData.None;
                    var list = new RendererListParams(rendering.cullResults, drawing, new FilteringSettings(RenderQueueRange.opaque));
                    data.List = renderGraph.CreateRendererList(list);
                    builder.UseRendererList(data.List);
                    builder.SetRenderAttachment(mask, 0);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    builder.SetRenderFunc((MaskData d, RasterGraphContext context) => context.cmd.DrawRendererList(d.List));
                }

                using (var builder = renderGraph.AddRasterRenderPass<LineData>(lineName, out var data))
                {
                    data.Mask = mask;
                    data.Material = Material;
                    data.Pass = linePass;
                    builder.UseTexture(mask);
                    if (resources.cameraDepthTexture.IsValid()) builder.UseTexture(resources.cameraDepthTexture);
                    if (linePass == 1 && resources.cameraNormalsTexture.IsValid()) builder.UseTexture(resources.cameraNormalsTexture);
                    builder.SetRenderAttachment(resources.activeColorTexture, 0);
                    builder.SetRenderFunc((LineData d, RasterGraphContext context) =>
                        Blitter.BlitTexture(context.cmd, d.Mask, new Vector4(1, 1, 0, 0), d.Material, d.Pass));
                }
            }
        }
    }
}
