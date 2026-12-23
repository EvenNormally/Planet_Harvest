using System;
using System.Text;
using Unity.Profiling;

namespace PlanetHarvest.TestWorld
{
    /// <summary>
    /// Says where the long frames of the test world come from (QA-022). Reads profiler markers of the last complete frame
    /// (the phases of the player loop, the editor's own loop, and the game's own markers "PH.…") and sums them up
    /// separately for all frames and for the frames above <see cref="SpikeMs"/>. Recorders exist in the editor and in
    /// development builds; a marker that does not exist simply reads 0. No allocation while collecting.
    /// </summary>
    public sealed class FrameSpikes : IDisposable
    {
        /// <summary>Frames at least this long count as a spike, milliseconds.</summary>
        public const float SpikeMs = 20;

        private static readonly (string label, string marker)[] Markers =
        {
            ("Spiel", "PlayerLoop"),
            ("Editor", "EditorLoop"),
            ("Update", "Update.ScriptRunBehaviourUpdate"),
            ("LateUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate"),
            ("Fixed", "FixedUpdate.ScriptRunBehaviourFixedUpdate"),
            ("Physik", "FixedUpdate.PhysicsFixedUpdate"),
            ("Rendern", "PostLateUpdate.FinishFrameRendering"),
            ("UI", "PostLateUpdate.PlayerUpdateCanvases"),
            ("Grafik-Warten", "Gfx.WaitForPresentOnGfxThread"),
            ("GC", "GC.Collect"),
            ("Streaming", "PH.Streaming"),
            ("Nachladen", "PH.BuildPending"),
            ("Neu-Meshen", "PH.Flush"),
            ("Sofort-Laden", "PH.EnsureLoaded"),
            ("Collider", "PH.ColliderWait"),
            ("Fernansicht", "PH.FarShell"),
            ("Gras", "PH.Grass"),
            ("Pflanzen laden", "PH.Flora.Stream"),
            ("Pflanzen zeichnen", "PH.Flora.Draw"),
            ("Deko", "PH.Decoration"),
            ("Schutzzählung", "PH.CountProtected"),
            ("Stationen", "PH.TestStations"),
            ("Messung", "PH.TestMeasure")
        };

        private readonly ProfilerRecorder[] recorders = new ProfilerRecorder[Markers.Length];
        private readonly double[] all = new double[Markers.Length], spikes = new double[Markers.Length],
            peak = new double[Markers.Length];
        private int frames, spikeFrames;
        private double spikeSum;

        public int SpikeFrames => spikeFrames;

        public FrameSpikes()
        {
            for (int i = 0; i < Markers.Length; i++) recorders[i] = new ProfilerRecorder(Markers[i].marker, 1);
            foreach (var recorder in recorders) recorder.Start();
        }

        public void Restart()
        {
            frames = spikeFrames = 0;
            spikeSum = 0;
            Array.Clear(all, 0, all.Length);
            Array.Clear(spikes, 0, spikes.Length);
            Array.Clear(peak, 0, peak.Length);
        }

        /// <summary>Called once per frame with the length of the frame before, milliseconds.</summary>
        public void Tick(float frameMs)
        {
            frames++;
            bool spike = frameMs >= SpikeMs;
            if (spike) { spikeFrames++; spikeSum += frameMs; }
            for (int i = 0; i < recorders.Length; i++)
            {
                if (!recorders[i].Valid) continue;
                double ms = recorders[i].LastValue * 1e-6;
                all[i] += ms;
                if (ms > peak[i]) peak[i] = ms;
                if (spike) spikes[i] += ms;
            }
        }

        /// <summary>Per marker: mean over all frames / mean in the spike frames / highest single value, milliseconds.</summary>
        public string Describe()
        {
            var text = new StringBuilder();
            text.Append(FormattableString.Invariant(
                $"{spikeFrames} von {frames} Bildern ab {SpikeMs:F0} ms (Mittel {(spikeFrames > 0 ? spikeSum / spikeFrames : 0):F1} ms); alle / Spitzenbilder / Höchstwert:"));
            for (int i = 0; i < Markers.Length; i++)
            {
                if (!recorders[i].Valid) { text.Append(" · ").Append(Markers[i].label).Append(" –"); continue; }
                if (peak[i] < .05) continue;
                text.Append(FormattableString.Invariant(
                    $" · {Markers[i].label} {all[i] / Math.Max(1, frames):F2}/{(spikeFrames > 0 ? spikes[i] / spikeFrames : 0):F2}/{peak[i]:F1}"));
            }
            return text.ToString();
        }

        public void Dispose()
        {
            for (int i = 0; i < recorders.Length; i++) recorders[i].Dispose();
        }
    }
}
