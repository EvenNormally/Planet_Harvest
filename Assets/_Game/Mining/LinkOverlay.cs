using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Marks of the link mode (#243): every partner near the player carries a light and a label, so nobody has to guess what
    /// can be connected. Without a chosen chain the chains themselves are marked (hopper = sources, last mast = target);
    /// with one every source or target: green = LMB links it, blue = linked and fine, amber = linked but needs the player,
    /// grey = not possible, with the one reason and the distance. The marks are pooled, judged a few times a second and
    /// their texts rebuilt only when they would read differently.
    /// </summary>
    public sealed class LinkOverlay : MonoBehaviour
    {
        public enum Tone { Possible, Linked, Attention, Refused, Chain }

        private sealed class Mark
        {
            public Transform Root;
            public Renderer Light;
            public TextMeshPro Label;
            public int Signature;
        }

        public const int MaxMarks = 32;
        private const float RefreshSeconds = .25f, LabelLift = 1.1f;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color[] Colors =
        {
            new Color(.38f, .95f, .52f), new Color(.35f, .75f, 1f), new Color(1f, .72f, .3f), new Color(.55f, .6f, .64f),
            new Color(.8f, .6f, 1f)
        };

        private readonly List<Mark> marks = new List<Mark>(MaxMarks);
        private MaterialPropertyBlock block;
        private Material finish;
        private EarthMining mining;
        private int used;
        private float refreshAt;

        /// <summary>Marks shown now and how many of them LMB could link (tests).</summary>
        public int Shown => used;
        public int Possible { get; private set; }

        internal static LinkOverlay Create(EarthMining mining)
        {
            var overlay = new GameObject("Verknüpfungsmarken").AddComponent<LinkOverlay>();
            overlay.mining = mining;
            overlay.finish = FieldProps.Finish();
            overlay.block = new MaterialPropertyBlock();
            return overlay;
        }

        /// <summary>Judges the partners again with the next frame (a link changed, another chain was chosen).</summary>
        public void Touch() => refreshAt = 0;

        public void Hide()
        {
            for (int i = 0; i < used; i++) marks[i].Root.gameObject.SetActive(false);
            used = Possible = 0;
            refreshAt = 0;
        }

        /// <summary>Called every frame while the link mode runs.</summary>
        public void Show()
        {
            if (Time.unscaledTime >= refreshAt)
            {
                refreshAt = Time.unscaledTime + RefreshSeconds;
                int before = used;
                used = Possible = 0;
                var line = mining.LinkLine;
                if (mining.CarriedBox < 0)
                {
                    if (line == null) MarkChains();
                    else if (mining.LinkFeeds) MarkSources(line);
                    else MarkTargets(line);
                }
                for (int i = used; i < before; i++) marks[i].Root.gameObject.SetActive(false);
            }
            // Far labels grow, so they stay readable over the whole reach of the mode.
            Vector3 eye = mining.View.transform.position;
            for (int i = 0; i < used; i++)
                marks[i].Root.localScale = Vector3.one * Mathf.Clamp(Vector3.Distance(eye, marks[i].Root.position) / 14, .8f, 4.5f);
        }

        private void MarkChains()
        {
            var beams = mining.Beams;
            for (int i = 0; i < beams.Lines.Count; i++)
            {
                var line = beams.Lines[i];
                if (line.NodeCount == 0) continue;
                Vector3 hopper = beams.Orb(line, 0);
                if (Near(hopper) && !line.Branch)
                {
                    var mark = Next(hopper, line.FeederList.Count > 0 ? Tone.Chain : Tone.Attention);
                    if (mark != null && Changed(mark, 1, i, line.FeederList.Count, 0))
                        mark.Label.text = Localization.Format("link.markSources", i + 1, line.FeederList.Count);
                }
                if (line.MastCount == 0) continue;
                Vector3 mast = beams.Orb(line, line.MastCount);
                if (!Near(mast)) continue;
                var last = Next(mast, line.HasTarget ? Tone.Chain : Tone.Attention);
                if (last != null && Changed(last, 2, i, line.Port, line.EndpointId))
                    last.Label.text = Localization.Format("link.markTarget", i + 1, LinkHud.TargetName(mining, line));
            }
        }

        private void MarkSources(BeamLine line)
        {
            var beams = mining.Beams;
            for (int i = 0; i < beams.Sources.Count; i++)
            {
                var source = beams.Sources[i];
                if (!Near(source.OutletPosition)) continue;
                var link = BeamNetwork.LinkOf(source);
                int id = source.SourceId * 16 + source.Outlet * 2 + (int)source.Device;
                if (line.Feeds(link))
                {
                    var state = beams.FeedState(line, link);
                    var mark = Next(source.OutletPosition, BeamLinks.Healthy(state) ? Tone.Linked : Tone.Attention);
                    if (mark != null && Changed(mark, 3, id, (int)state, 0))
                        mark.Label.text = Two(LinkHud.SourceName(mining, link), LinkHud.StateText(beams, line, link));
                    continue;
                }
                string problem = beams.FeedProblem(line, link);
                float distance = beams.FeedDistance(line, source);
                var free = Next(source.OutletPosition, problem == null ? Tone.Possible : Tone.Refused);
                if (problem == null) Possible++;
                if (free == null || !Changed(free, 4, id, problem?.GetHashCode() ?? 0, Mathf.RoundToInt(distance))) continue;
                free.Label.text = Two(LinkHud.SourceName(mining, link), problem == null ? Localization.Format("link.markFree", distance)
                    : problem == "link.tooFar" ? Localization.Format("link.tooFarBy", distance, source.SupplyRange) : Localization.Text(problem));
            }
        }

        private void MarkTargets(BeamLine line)
        {
            var beams = mining.Beams;
            for (int i = 0; i < beams.Endpoints.Count; i++)
            {
                var endpoint = beams.Endpoints[i];
                if (!Near(endpoint.InletPosition)) continue;
                var hint = mining.Buildings ? mining.Buildings.Hint(endpoint.EndpointId) : default;
                if (hint.Valid) MarkTarget(line, 0, endpoint.EndpointId, endpoint.InletPosition, Localization.Text(hint.NameKey));
            }
            for (int port = 1; port <= beams.PortCount; port++)
            {
                Vector3 at = beams.PortPoint(port);
                var material = beams.PortMaterial(port);
                if (material != MaterialId.None && Near(at)) MarkTarget(line, port, 0, at, material.Name());
            }
        }

        private void MarkTarget(BeamLine line, int port, int endpoint, Vector3 at, string name)
        {
            var beams = mining.Beams;
            if (port > 0 ? line.Port == port : line.EndpointId == endpoint)
            {
                bool reached = beams.IsConnected(line);
                var mark = Next(at, reached ? Tone.Linked : Tone.Attention);
                if (mark != null && Changed(mark, 5, port, endpoint, reached ? 1 : 0))
                    mark.Label.text = Two(name, Localization.Text(reached ? "link.markIsTarget" : "link.state.6"));
                return;
            }
            string problem = beams.TargetProblem(line, port, endpoint, out object argument);
            // The ports stand side by side: refused ones are only lights, the reason shows when one is aimed at.
            var free = Next(at, problem == null ? Tone.Possible : Tone.Refused);
            if (problem == null) Possible++;
            var span = argument is Vector2 v ? v : default;
            if (free == null || !Changed(free, 6, port * 4096 + endpoint, problem?.GetHashCode() ?? 0, Mathf.RoundToInt(span.x))) return;
            if (port > 0 && problem != null) { free.Label.text = string.Empty; return; }
            free.Label.text = Two(name, problem == null ? Localization.Text("link.markFreeTarget")
                : problem == "build.portDistance" ? Localization.Format("link.tooFarBy", span.x, span.y) : Localization.Text(problem));
        }

        private static string Two(string name, string state) => name + "\n<size=75%>" + state + "</size>";

        private bool Near(Vector3 point) =>
            (point - mining.View.transform.position).sqrMagnitude < EarthMining.LinkReach * EarthMining.LinkReach;

        private static bool Changed(Mark mark, int kind, int a, int b, int c)
        {
            int signature = unchecked((((kind * 31 + a) * 31 + b) * 31 + c) * 31 + Localization.Revision) | 1;
            if (mark.Signature == signature) return false;
            mark.Signature = signature;
            return true;
        }

        private Mark Next(Vector3 at, Tone tone)
        {
            if (used >= MaxMarks) return null;
            if (used == marks.Count) marks.Add(Build());
            var mark = marks[used++];
            if (!mark.Root.gameObject.activeSelf) mark.Root.gameObject.SetActive(true);
            Vector3 up = (at - mining.Planet.transform.position).normalized;
            mark.Root.position = at;
            mark.Root.up = up;
            block.SetColor(TintId, Colors[(int)tone]);
            mark.Light.SetPropertyBlock(block);
            mark.Label.color = Colors[(int)tone];
            return mark;
        }

        private Mark Build()
        {
            var root = new GameObject("Marke").transform;
            root.SetParent(transform, false);
            var light = FieldProps.Part(root, "Licht", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .3f, Color.white, finish);
            var label = new GameObject("Beschriftung").AddComponent<TextMeshPro>();
            label.transform.SetParent(root, false);
            label.transform.localPosition = Vector3.up * LabelLift;
            label.font = UiKit.Font;
            label.fontSize = 4.2f;
            label.alignment = TextAlignmentOptions.Bottom;
            label.rectTransform.sizeDelta = new Vector2(9, 1.2f);
            label.outlineWidth = .25f;
            label.gameObject.AddComponent<Billboard>();
            return new Mark { Root = root, Light = light.GetComponent<Renderer>(), Label = label };
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
