using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Marks of the logistics mode (#301, plan 7.5): the nearest chains carry their state symbol (readable without the
    /// colour), name, measured and possible rate and the state in words. The beams themselves take the state colour
    /// (<see cref="BeamNetwork.ShowStates"/>). Marks are a fixed pool of small world-space canvases, placed a few times a
    /// second; a text is only rebuilt when it would read differently.
    /// </summary>
    public sealed class LogisticsOverlay : MonoBehaviour
    {
        private sealed class Mark
        {
            public RectTransform Root;
            public Image Symbol, Strip;
            public TextMeshProUGUI Label;
            public int Signature;
        }

        public const int MaxMarks = 24;
        /// <summary>Chains farther away than this carry no mark.</summary>
        public const float ShowRange = 160;
        private const float RefreshSeconds = .25f, Lift = 2.2f, CanvasScale = .01f;

        private readonly List<Mark> marks = new List<Mark>(MaxMarks);
        private readonly float[] nearest = new float[MaxMarks];
        private readonly int[] chosen = new int[MaxMarks];
        private EarthMining mining;
        private int used;
        private float refreshAt;

        /// <summary>Marks shown now (tests).</summary>
        public int Shown => used;

        internal static LogisticsOverlay Create(EarthMining mining)
        {
            var overlay = new GameObject("Logistikmarken").AddComponent<LogisticsOverlay>();
            overlay.mining = mining;
            return overlay;
        }

        /// <summary>Places the marks again with the next frame (the statistic was refreshed).</summary>
        public void Touch() => refreshAt = 0;

        public void Hide()
        {
            for (int i = 0; i < used; i++) marks[i].Root.gameObject.SetActive(false);
            used = 0;
            refreshAt = 0;
        }

        /// <summary>Text of a mark: name, then rate and state (also the overview's chain rows).</summary>
        public static string Describe(EarthMining mining, BeamLine line, LogisticsStats stats, int index)
        {
            var state = stats.State(index);
            ref readonly var facts = ref stats.Facts(index);
            return DeviceLinks.LineName(mining, line) + "\n<size=75%>" + Localization.Format("logistics.rate", facts.Rate, facts.Capacity) +
                "  ·  " + Localization.Text("logistics.state." + (int)state) + "</size>";
        }

        /// <summary>Called every frame while the logistics mode runs.</summary>
        public void Show()
        {
            var beams = mining.Beams;
            if (!beams || !mining.View) return;
            Vector3 eye = mining.View.transform.position;
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + RefreshSeconds;
                int before = used;
                used = Choose(beams, eye);
                var stats = mining.LogisticsStatus;
                for (int i = 0; i < used; i++) Place(beams, beams.Lines[chosen[i]], stats, i);
                for (int i = used; i < before; i++) marks[i].Root.gameObject.SetActive(false);
            }
            for (int i = 0; i < used; i++)
                marks[i].Root.localScale = Vector3.one * CanvasScale * Mathf.Clamp(Vector3.Distance(eye, marks[i].Root.position) / 16, .8f, 5f);
        }

        /// <summary>The nearest chains within <see cref="ShowRange"/>, nearest first. No allocation.</summary>
        private int Choose(BeamNetwork beams, Vector3 eye)
        {
            int count = 0;
            var stats = mining.LogisticsStatus;
            int marked = mining.MarkedNetwork;
            var lines = beams.Lines;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].NodeCount == 0) continue;
                float distance = (Anchor(beams, lines[i]) - eye).sqrMagnitude;
                if (marked >= 0)
                {
                    // A marked network (#304): its chains only, however far.
                    int index = stats.IndexOf(lines[i].Id);
                    if (index < 0 || stats.Networks[stats.NetworkOf(index)].Id != marked) continue;
                }
                else if (distance > ShowRange * ShowRange) continue;
                if (count == MaxMarks && distance >= nearest[count - 1]) continue;
                int at = count < MaxMarks ? count++ : count - 1;
                while (at > 0 && nearest[at - 1] > distance)
                {
                    nearest[at] = nearest[at - 1];
                    chosen[at] = chosen[at - 1];
                    at--;
                }
                nearest[at] = distance;
                chosen[at] = i;
            }
            return count;
        }

        /// <summary>Middle node of a chain, lifted above its beam.</summary>
        private Vector3 Anchor(BeamNetwork beams, BeamLine line)
        {
            Vector3 at = beams.Orb(line, line.NodeCount / 2);
            Vector3 up = mining.Planet ? (at - mining.Planet.transform.position).normalized : Vector3.up;
            return at + up * Lift;
        }

        private void Place(BeamNetwork beams, BeamLine line, LogisticsStats stats, int slot)
        {
            if (slot == marks.Count) marks.Add(Build());
            var mark = marks[slot];
            if (!mark.Root.gameObject.activeSelf) mark.Root.gameObject.SetActive(true);
            mark.Root.position = Anchor(beams, line);
            int index = stats.IndexOf(line.Id);
            if (index < 0)
            {
                mark.Label.text = DeviceLinks.LineName(mining, line);
                mark.Signature = 0;
                return;
            }
            var state = stats.State(index);
            ref readonly var facts = ref stats.Facts(index);
            int signature = unchecked(((((line.Id * 31 + (int)state) * 31 + Mathf.RoundToInt(facts.Rate * 10)) * 31 +
                Mathf.RoundToInt(facts.Capacity)) * 31 + (line.Name?.GetHashCode() ?? 0)) * 31 + Localization.Revision) | 1;
            if (signature == mark.Signature) return;
            mark.Signature = signature;
            mark.Symbol.sprite = IconKit.State(state);
            mark.Strip.color = LogisticsStats.Colour(state);
            mark.Label.text = Describe(mining, line, stats, index);
        }

        private Mark Build()
        {
            var root = (RectTransform)new GameObject("Marke", typeof(RectTransform)).transform;
            root.SetParent(transform, false);
            var canvas = root.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            root.sizeDelta = new Vector2(460, 110);
            root.localScale = Vector3.one * CanvasScale;
            root.gameObject.AddComponent<Billboard>();
            // Same look as the other signs in the world (WorldLabel): dark plate, light text, strip in the state colour.
            var plate = UiKit.Box(root, 0, 0, 460, 110, UiKit.Navy);
            plate.name = "Tafel";
            UiKit.Round(plate, 26);
            var strip = UiKit.Box(root, 14, 98, 424, 6, UiKit.Steel);
            strip.name = "Zustandskante";
            var symbol = UiKit.Box(root, 12, 16, 72, 72, Color.white);
            symbol.name = "Zustandssymbol";
            symbol.preserveAspect = true;
            symbol.raycastTarget = false;
            var label = UiKit.Label(root, UiKit.Font, 96, 6, 352, 90, 30, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.MidlineLeft);
            label.name = "Beschriftung";
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            return new Mark { Root = root, Symbol = symbol, Strip = strip, Label = label };
        }
    }
}
