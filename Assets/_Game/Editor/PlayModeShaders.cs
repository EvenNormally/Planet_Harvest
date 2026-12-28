using UnityEditor;
using UnityEngine.Rendering;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// In play mode the editor compiles shader variants before it draws with them (#553). With the project's background
    /// compilation a variant met for the first time (another shadow or fog state, a new instancing variant) is drawn as
    /// flat cyan until it is compiled, about half a second for the terrain: the ground flashes blue while one plays.
    /// Measured with the leviathan: the trench it had just dug was cyan for 32 frames. Now the editor waits for the
    /// variant instead, as a build does. Outside play mode the project setting applies as before, so the scene view
    /// stays responsive.
    /// Two switches, because one did not hold: the editor's own (<see cref="ShaderUtil.allowAsyncCompilation"/>, set
    /// again every editor frame while the game runs) and the one of the render pipeline's command stream, sent at the
    /// start of every frame the pipeline draws (<see cref="ShaderUtil.SetAsyncCompilation"/>).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeShaders
    {
        private static CommandBuffer commands, restore;
        private static bool sent;

        static PlayModeShaders()
        {
            EditorApplication.playModeStateChanged -= Changed;
            EditorApplication.playModeStateChanged += Changed;
            EditorApplication.update -= Hold;
            EditorApplication.update += Hold;
            RenderPipelineManager.beginContextRendering -= Begin;
            RenderPipelineManager.beginContextRendering += Begin;
            Hold();
        }

        private static void Hold()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode && ShaderUtil.allowAsyncCompilation)
                ShaderUtil.allowAsyncCompilation = false;
        }

        private static void Begin(ScriptableRenderContext context, System.Collections.Generic.List<UnityEngine.Camera> cameras)
        {
            if (!EditorApplication.isPlaying)
            {
                // Back in edit mode: the stream gets the project's setting back, once.
                if (!sent) return;
                sent = false;
                if (restore == null)
                {
                    restore = new CommandBuffer { name = "Shaders compile in the background again" };
                    ShaderUtil.RestoreAsyncCompilation(restore);
                }
                context.ExecuteCommandBuffer(restore);
                return;
            }
            if (commands == null)
            {
                commands = new CommandBuffer { name = "Shaders compile before they draw" };
                ShaderUtil.SetAsyncCompilation(commands, false);
            }
            context.ExecuteCommandBuffer(commands);
            sent = true;
        }

        private static void Changed(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                ShaderUtil.allowAsyncCompilation = EditorSettings.asyncShaderCompilation;
            else Hold();
        }
    }
}
