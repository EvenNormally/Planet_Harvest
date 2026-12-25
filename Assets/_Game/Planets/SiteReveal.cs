using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Timeline of a ruin that was dug free (pure, seconds since the start): dust runs down the hull, the three old water
    /// lines light up one after the other from the ground to the top, then the moving part comes out and swings to rest.
    /// </summary>
    public static class RevealTimeline
    {
        public const float Seconds = 6;
        public const float DustEnd = 3.4f;
        public const float LinesStart = .9f, LineSeconds = 1, LineGrow = .7f;
        public const int Lines = 3;
        public const float PartStart = 3.1f, PartEnd = 5.7f;

        /// <summary>Lit share of the height, 0 … 1: three steps with a short rest after each.</summary>
        public static float LineLevel(float time)
        {
            float at = (time - LinesStart) / LineSeconds;
            if (at <= 0) return 0;
            if (at >= Lines) return 1;
            int step = (int)at;
            float grow = Mathf.Clamp01((at - step) * LineSeconds / LineGrow);
            return (step + grow * grow * (3 - 2 * grow)) / Lines;
        }

        /// <summary>
        /// Way of the moving part, 0 … 1: fast out, a small swing beyond the end, exactly 1 at the end. Without the swing
        /// when motion is reduced.
        /// </summary>
        public static float Part(float time, bool reduced = false)
        {
            float x = Mathf.Clamp01((time - PartStart) / (PartEnd - PartStart));
            if (x <= 0 || x >= 1) return x;
            float fade = Mathf.Exp(-5 * x) * (1 - x);
            return 1 - (reduced ? fade : fade * Mathf.Cos(5 * x));
        }

        /// <summary>Strength of the light at the ruin, 0 … 1: a pulse with every line, the strongest with the moving part.</summary>
        public static float Light(float time)
        {
            float light = 0;
            for (int i = 0; i < Lines; i++) light = Mathf.Max(light, .45f * Pulse(time - LinesStart - i * LineSeconds, .5f));
            return Mathf.Max(light, Pulse(time - PartStart, 1.1f));
        }

        private static float Pulse(float since, float fall) => since < 0 ? 0 : Mathf.Clamp01(since * 8) * Mathf.Exp(-since / fall);
    }

    /// <summary>
    /// A spawned ruin that sleeps under its earth or is awake: its water lines (<c>&lt;Model&gt;_Lines</c>) are dark or lit,
    /// its moving part (<c>&lt;Model&gt;_Reveal</c>) rests in the authored pose or stands out. <see cref="SiteStage"/> adds it to
    /// every structure and plays the change once when the dig is finished; loading, joining and streaming set the end state
    /// at once. Models without these parts simply have nothing to show.
    /// </summary>
    public sealed class SiteReveal : MonoBehaviour
    {
        private static readonly int OriginId = Shader.PropertyToID("_Origin"), UpId = Shader.PropertyToID("_Up"),
            LevelId = Shader.PropertyToID("_Level"), FlareId = Shader.PropertyToID("_Flare");

        private readonly List<Renderer> lines = new List<Renderer>(2);
        private SiteStage stage;
        private StructureSpec spec;
        private Transform part;
        private Vector3 restPosition, outPosition, turnAxis;
        private Quaternion restRotation;
        private float lineLow, lineHigh, time;
        private int shownStep;
        private SiteStage.Show show;

        public bool IsAwake { get; private set; }
        /// <summary>The animation is running.</summary>
        public bool Playing => show != null;
        /// <summary>Animations started on this structure (tests: exactly one per finished dig).</summary>
        public int Plays { get; private set; }
        public Transform Part => part;

        internal void Initialize(SiteStage owner, in StructureSpec structure, bool awake)
        {
            stage = owner;
            spec = structure;
            string partName = structure.Model + "_Reveal", lineName = structure.Model + "_Lines";
            foreach (var child in GetComponentsInChildren<Transform>(true))
            {
                if (!part && child.name == partName) part = child;
                else if (child.name.StartsWith(lineName, System.StringComparison.Ordinal) && child.TryGetComponent<Renderer>(out var line)) lines.Add(line);
            }
            if (part)
            {
                restPosition = outPosition = part.localPosition;
                restRotation = part.localRotation;
                turnAxis = part.parent.InverseTransformDirection(transform.up).normalized;
                if (spec.Reveal == RevealKind.Rise)
                    outPosition = part.parent.InverseTransformPoint(part.position + transform.up * (spec.RevealAmount * transform.lossyScale.y));
            }
            MeasureLines();
            enabled = false;
            Set(awake);
        }

        /// <summary>Lowest and highest point of the lines above the foot, in metres.</summary>
        private void MeasureLines()
        {
            float scale = transform.lossyScale.y;
            lineLow = float.MaxValue;
            lineHigh = float.MinValue;
            foreach (var line in lines)
            {
                var bounds = line.localBounds;
                for (int c = 0; c < 8; c++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((c & 1) == 0 ? 1 : -1, (c & 2) == 0 ? 1 : -1, (c & 4) == 0 ? 1 : -1));
                    float height = transform.InverseTransformPoint(line.transform.TransformPoint(corner)).y * scale;
                    lineLow = Mathf.Min(lineLow, height);
                    lineHigh = Mathf.Max(lineHigh, height);
                }
            }
            if (lineLow > lineHigh) { lineLow = 0; lineHigh = spec.Height * scale; }
            lineLow -= .1f;
            lineHigh += .5f;
        }

        /// <summary>Shows the state at once, without animation (load, join, streaming); ends a running animation.</summary>
        public void Set(bool awake)
        {
            End();
            IsAwake = awake;
            Paint(stage.LineMaterial(awake));
            Move(awake ? 1 : 0);
        }

        /// <summary>Plays the change to awake once; without a free place on the stage it is awake at once.</summary>
        public void Play()
        {
            if (Playing) return;
            if (!gameObject.activeInHierarchy || !stage.TryBegin(out var free)) { Set(true); return; }
            IsAwake = true;
            Plays++;
            show = free;
            time = 0;
            shownStep = 0;
            Vector4 foot = transform.position, up = transform.up;
            show.Lines.SetVector(OriginId, foot);
            show.Lines.SetVector(UpId, up);
            show.Lines.SetFloat(FlareId, 4);
            show.Lines.SetFloat(LevelId, lineLow);
            Paint(show.Lines);
            enabled = true;
        }

        private void Update()
        {
            if (show == null) { enabled = false; return; }
            float before = time;
            time += Time.deltaTime;
            if (time >= RevealTimeline.Seconds) { Set(true); return; }
            if (part && spec.Reveal != RevealKind.None && Audio.YardTone.Crossed(before, time, RevealTimeline.PartStart))
                Audio.SoundBoard.PlayAt(Audio.SoundId.SiteMove, part.position);
            float scale = transform.lossyScale.y;
            var half = new Vector3(spec.HalfX, 0, spec.HalfZ) * scale;
            if (time < RevealTimeline.DustEnd) stage.Dust(transform, half, spec.Height * scale, time / RevealTimeline.DustEnd, time - before);
            float level = Mathf.Lerp(lineLow, lineHigh, RevealTimeline.LineLevel(time));
            show.Lines.SetFloat(LevelId, level);
            show.Lines.SetFloat(FlareId, 4 * (1 - Mathf.Clamp01((time - RevealTimeline.PartStart) / 1.5f)));
            int step = Mathf.Clamp(Mathf.FloorToInt((time - RevealTimeline.LinesStart) / RevealTimeline.LineSeconds) + 1, 0, RevealTimeline.Lines);
            if (step > shownStep)
            {
                shownStep = step;
                stage.Glints(transform, half, Mathf.Lerp(lineLow, lineHigh, (step - .5f) / RevealTimeline.Lines));
            }
            Move(RevealTimeline.Part(time, UI.UiMotion.Reduced));
            show.Light.transform.position = transform.position + transform.up * (spec.Height * scale * .6f + 2);
            show.Light.intensity = SiteStage.LightPeak * RevealTimeline.Light(time);
        }

        private void Move(float way)
        {
            if (!part) return;
            switch (spec.Reveal)
            {
                case RevealKind.Rise: part.localPosition = Vector3.LerpUnclamped(restPosition, outPosition, way); break;
                case RevealKind.Turn:
                case RevealKind.Open: part.localRotation = Quaternion.AngleAxis(spec.RevealAmount * way, turnAxis) * restRotation; break;
            }
        }

        private void Paint(Material material)
        {
            if (!material) return;
            foreach (var line in lines)
            {
                if (!line) continue;
                int slots = line.sharedMaterials.Length;
                if (slots <= 1) { line.sharedMaterial = material; continue; }
                var all = new Material[slots];
                for (int i = 0; i < slots; i++) all[i] = material;
                line.sharedMaterials = all;
            }
        }

        private void End()
        {
            // First the field: switching the component off comes back through OnDisable.
            var ended = show;
            show = null;
            enabled = false;
            if (ended != null) stage.Finish(ended);
        }

        // The city was switched off by distance: the change is over when it comes back.
        private void OnDisable()
        {
            if (show != null) Set(true);
        }
    }
}
