using System.Globalization;
using PlanetHarvest.Art;
using PlanetHarvest.Audio;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>What the link mode aims at.</summary>
    public enum LinkAimKind { None, Node, Source, Endpoint, Port, Box, BoxPlace }

    /// <summary>The aimed object of the link mode and what LMB would do with it (data only).</summary>
    public struct LinkAim
    {
        public LinkAimKind Kind;
        public BeamLine Line;
        public int Node;
        public BeamLinkRef Source;
        public int Endpoint, Port;
        /// <summary>Robot type and index of an aimed (<see cref="LinkAimKind.Box"/>) or carried box.</summary>
        public RobotFleet Fleet;
        public int Robot;
        /// <summary>LMB undoes an existing link (unlink the source, clear the target).</summary>
        public bool Undo;
        /// <summary>Why LMB would be refused (localization key), or null.</summary>
        public string Problem;
        /// <summary>Two pre-formatted values for <see cref="Problem"/> ("a|b"), or null.</summary>
        public string ProblemArgument;
        /// <summary>Display name of the aimed object.</summary>
        public string Name;
        /// <summary>Preview beam (world): from the source outlet to the first mast, or from the last mast to the target.</summary>
        public Vector3 From, To;
        public bool Allowed => Kind != LinkAimKind.None && Problem == null;
    }

    /// <summary>
    /// Link mode (ENTSCHEIDUNGEN.md #233): started with O or the build panel's "Verknüpfen" button. First a chain is chosen
    /// by aiming at one of its nodes and pressing LMB: its first node means "sources", any other mast means "target". Then every aimed
    /// source (robot box, store, pump, tank, merger, sorter outlet) is linked or unlinked, or every aimed target (port,
    /// store, merger, sorter, sender) is set or cleared. A preview beam shows the connection (mint = possible, red = refused
    /// with the reason in the HUD). RMB goes back to choosing a chain, a second RMB ends the mode. The host decides with
    /// the pure rules of <see cref="BeamLinks"/>; a guest sends "link_feed", "link_unfeed", "link_target", "link_clear".
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>The link mode reaches this far (sources and targets stand metres apart from their chains).</summary>
        public const float LinkReach = 60;
        private static readonly Color LinkOk = new Color(.38f, .95f, .72f, 1f), LinkRefused = new Color(1f, .3f, .25f, 1f);

        private bool linking;
        private BeamLine linkLine;
        private bool linkFeeds;
        /// <summary>Robot box being carried (#237): type and index, -1 = none.</summary>
        private RobotFleet carriedFleet;
        private int carriedBox = -1;
        private LinkAim linkAim;
        private int linkStartFrame = -1, linkActedFrame = -1, linkSignature;
        private float linkRefreshAt;
        private Transform linkPreview;
        private Renderer linkPreviewRenderer;
        private MaterialPropertyBlock linkBlock;
        private LinkOverlay linkOverlay;
        private Collider linkHit;
        private Vector3 linkHitPoint;
        private int linkStates;

        /// <summary>The marks of the link mode (null before its first use).</summary>
        public LinkOverlay LinkMarks => linkOverlay;

        /// <summary>True while the link mode runs.</summary>
        public bool Linking => linking;
        /// <summary>The chosen chain, or null while a chain is still to be chosen.</summary>
        public BeamLine LinkLine => linkLine;
        /// <summary>The chosen chain's sources are edited (its first node was chosen); false: its target.</summary>
        public bool LinkFeeds => linkFeeds;
        /// <summary>What the crosshair rests on.</summary>
        public LinkAim LinkAimed => linkAim;
        /// <summary>Index of the robot whose box is carried in the link mode, or -1.</summary>
        public int CarriedBox => carriedBox;
        public RobotFleet CarriedFleet => carriedFleet;
        /// <summary>Changes whenever the HUD text of the mode would read differently.</summary>
        public int LinkRevision { get; private set; }

        /// <summary>Starts the link mode (O, build panel button). Only on foot on the planet. True when it runs.</summary>
        public bool StartLinking()
        {
            if (Location != Station.CrewLocation.Planet || Riding != null || !Beams) return false;
            if (Menu == FieldMenu.Build)
            {
                panelReturn = BuildChoice.None;
                SetMenu(FieldMenu.Closed);
            }
            else if (Menu != FieldMenu.Closed) return false;
            if (linking) return true;
            StopDemolish();
            Planner.Cancel();
            linking = true;
            linkLine = null;
            linkStartFrame = Time.frameCount;
            linkAim = default;
            Planner.Input.Sync(true);
            LinkRevision++;
            return true;
        }

        /// <summary>Ends the link mode.</summary>
        public void StopLinking()
        {
            if (!linking) return;
            linking = false;
            linkLine = null;
            carriedBox = -1;
            linkAim = default;
            ShowLinkPreview(false, default, default, false);
            if (linkOverlay) linkOverlay.Hide();
            LinkRevision++;
        }

        /// <summary>
        /// Chooses the chain whose sources (<paramref name="node"/> 0) or target (a mast) are edited. A single mast is both:
        /// without <paramref name="feeds"/> its sources come first, then its target.
        /// </summary>
        public bool ChooseLinkLine(BeamLine line, int node, bool? feeds = null)
        {
            if (!linking || line == null || node < 0 || node >= line.NodeCount) return false;
            linkLine = line;
            linkFeeds = !line.HasMast || (feeds ?? (line.MastCount == 0 ? line.FeederList.Count == 0 : node == 0));
            if (linkOverlay) linkOverlay.Touch();
            linkAim = default;
            linkSignature = 0;
            LinkRevision++;
            SoundBoard.Play(SoundId.LinkPick);
            Notify(UI.Localization.Format("link.lineSelected", LineIndex(line) + 1));
            return true;
        }

        /// <summary>RMB: back to choosing a chain, or (without one) the end of the mode.</summary>
        private void LinkBack()
        {
            if (carriedBox >= 0)
            {
                carriedBox = -1;
                linkAim = default;
                linkSignature = 0;
                LinkRevision++;
                return;
            }
            if (linkLine != null)
            {
                linkLine = null;
                linkAim = default;
                linkSignature = 0;
                LinkRevision++;
                return;
            }
            StopLinking();
        }

        private void StepLinking()
        {
            DropToolInput();
            if (Equipment.gameObject.activeSelf) Equipment.gameObject.SetActive(false);
            if (Planner.Input.Panel || Planner.Input.OpenPanel)
            {
                StopLinking();
                OpenBuildPanel();
                return;
            }
            // A chain that vanished (removed by someone else) is let go.
            if (linkLine != null && LineIndex(linkLine) < 0) LinkBack();
            AimLink();
            if (!linkOverlay) linkOverlay = LinkOverlay.Create(this);
            linkOverlay.Show();
            // The HUD names what every link does: it is composed again when a state changes.
            if (linkLine != null && linkFeeds)
            {
                int states = 17;
                for (int i = 0; i < linkLine.FeederList.Count; i++) states = states * 31 + (int)Beams.FeedState(linkLine, linkLine.FeederList[i]);
                if (states != linkStates) { linkStates = states; LinkRevision++; }
            }
            if (Planner.Input.Confirm && Time.frameCount > linkStartFrame + 1) ApplyLink();
        }

        /// <summary>
        /// LMB in the link mode: chooses the aimed chain, or applies the aimed link (a guest asks the host). False without
        /// an aim, when refused (the reason is shown) and for a second call in the same frame.
        /// </summary>
        public bool ApplyLink()
        {
            if (!linking || Time.frameCount == linkActedFrame) return false;
            var aim = linkAim;
            if (aim.Kind == LinkAimKind.None)
            {
                SoundBoard.Play(SoundId.UiDenied);
                Notify(UI.Localization.Text(linkLine == null ? "link.pickLine" : "link.none"));
                return false;
            }
            linkActedFrame = Time.frameCount;
            if (aim.Kind == LinkAimKind.Node) return ChooseLinkLine(aim.Line, aim.Node);
            if (aim.Kind == LinkAimKind.Box)
            {
                // The box is picked up; the next LMB on the ground sets it down.
                carriedFleet = aim.Fleet;
                carriedBox = aim.Robot;
                linkAim = default;
                linkSignature = 0;
                LinkRevision++;
                SoundBoard.Play(SoundId.LinkPick);
                return true;
            }
            if (!aim.Allowed)
            {
                SoundBoard.Play(SoundId.UiDenied);
                Notify(LinkText(aim.Problem, aim.ProblemArgument));
                return false;
            }
            return HeardAnswer(SetLink(aim), aim.Undo ? SoundId.LinkUndo : SoundId.LinkSet);
        }

        private bool SetLink(in LinkAim aim)
        {
            // The aim is described again next frame (the link changed).
            linkSignature = 0;
            if (linkOverlay) linkOverlay.Touch();
            switch (aim.Kind)
            {
                case LinkAimKind.Source: return LinkSource(aim.Line, aim.Source, aim.Undo);
                case LinkAimKind.Port: return SetLineTarget(aim.Line, aim.Undo ? 0 : aim.Port, 0);
                case LinkAimKind.Endpoint: return SetLineTarget(aim.Line, 0, aim.Undo ? 0 : aim.Endpoint);
                case LinkAimKind.BoxPlace:
                    carriedBox = -1;
                    LinkRevision++;
                    return MoveBox(aim.Fleet, aim.Robot, aim.To);
                default: return false;
            }
        }

        private static string LinkText(string key, string argument)
        {
            if (key == null) return string.Empty;
            if (argument == null) return UI.Localization.Text(key);
            var parts = argument.Split('|');
            return parts.Length == 1 ? UI.Localization.Format(key, parts[0]) : UI.Localization.Format(key, parts[0], parts[1]);
        }

        // ------------------------------------------------------------------ aiming

        private void AimLink()
        {
            var eye = view.transform;
            var aim = new LinkAim();
            int signature = 0;
            bool hitSomething = Physics.Raycast(eye.position, eye.forward, out var hit, LinkReach,
                Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            float distance = hitSomething ? hit.distance : LinkReach;
            // The crosshair rests: names, distances and reasons are described again a few times a second, not every frame.
            if (carriedBox < 0 && hitSomething && hit.collider == linkHit && (hit.point - linkHitPoint).sqrMagnitude < .0025f &&
                linkSignature != 0 && Time.unscaledTime < linkRefreshAt) { UpdateLinkPreview(); return; }
            linkHit = hitSomething ? hit.collider : null;
            linkHitPoint = hitSomething ? hit.point : default;
            if (carriedBox >= 0)
            {
                // Carrying a box: the ground point where it would stand.
                var fleet = FleetOf(carriedFleet);
                if (!fleet || carriedBox >= fleet.Count) { carriedBox = -1; LinkRevision++; return; }
                if (hitSomething)
                {
                    aim.Kind = LinkAimKind.BoxPlace;
                    aim.Fleet = carriedFleet;
                    aim.Robot = carriedBox;
                    aim.Name = UI.Localization.Text("link.robotBox");
                    aim.From = fleet.BoxWorld(carriedBox);
                    aim.To = hit.point;
                    aim.Problem = fleet.BoxProblem(carriedBox, hit.point);
                    if (aim.Problem == "box.tooFar") aim.ProblemArgument = Machines.RobotBox.MaxDistance.ToString("0", CultureInfo.CurrentCulture);
                }
                bool changed = !SameLinkAim(aim, linkAim);
                if (changed) LinkRevision++;
                linkAim = aim;
                UpdateLinkPreview();
                return;
            }
            // Nodes first: aiming at a chain always means that chain (masts carry no collider, the pole counts).
            if ((hitSomething && NodeOf(hit.collider, out var line, out int node)) ||
                NodeOnRay(eye.position, eye.forward, distance, out line, out node))
            {
                if (line != linkLine || linkLine == null)
                {
                    aim.Kind = LinkAimKind.Node;
                    aim.Line = line;
                    aim.Node = node;
                    signature = 1 + LineIndex(line) * 512 + node;
                }
            }
            // Without a chosen chain a robot box can be picked up and moved.
            if (aim.Kind == LinkAimKind.None && hitSomething && linkLine == null && BoxOf(hit.collider, out var boxFleet, out int boxRobot))
            {
                aim.Kind = LinkAimKind.Box;
                aim.Fleet = boxFleet;
                aim.Robot = boxRobot;
                aim.Name = UI.Localization.Text("link.robotBox");
                signature = 900000 + (int)boxFleet * 1000 + boxRobot;
            }
            if (aim.Kind == LinkAimKind.None && hitSomething && linkLine != null)
            {
                if (linkFeeds) signature = AimSource(hit, ref aim);
                else signature = AimTarget(hit, ref aim);
            }
            // The same aim: its description is refreshed a few times a second (ranges change while sources move).
            if (signature == linkSignature && Time.unscaledTime < linkRefreshAt) { UpdateLinkPreview(); return; }
            linkSignature = signature;
            linkRefreshAt = Time.unscaledTime + DemolishRefreshSeconds;
            if (!SameLinkAim(aim, linkAim)) LinkRevision++;
            linkAim = aim;
            UpdateLinkPreview();
        }

        private static bool SameLinkAim(in LinkAim a, in LinkAim b) =>
            a.Kind == b.Kind && a.Line == b.Line && a.Node == b.Node && a.Source == b.Source && a.Endpoint == b.Endpoint &&
            a.Port == b.Port && a.Undo == b.Undo && ReferenceEquals(a.Problem, b.Problem) && a.ProblemArgument == b.ProblemArgument &&
            a.Name == b.Name && a.Fleet == b.Fleet && a.Robot == b.Robot;

        /// <summary>Source under a hit (building or marked device); the outlet nearest to the hit point. Returns the signature.</summary>
        private int AimSource(in RaycastHit hit, ref LinkAim aim)
        {
            BeamDevice device;
            int id;
            string name;
            var marker = hit.collider.GetComponentInParent<BuildingMarker>();
            var deviceMarker = hit.collider.GetComponentInParent<BeamSourceMarker>();
            if (marker && Buildings && Buildings.Hint(marker.Id).Valid)
            {
                device = BeamDevice.Building;
                id = marker.Id;
                name = UI.Localization.Text(Buildings.Hint(id).NameKey);
            }
            else if (deviceMarker)
            {
                device = deviceMarker.Device;
                id = deviceMarker.Id;
                name = UI.Localization.Text(device == BeamDevice.RobotBox ? "link.robotBox" : "link.noSource");
            }
            else return 0;
            IBeamSource best = null;
            int outlets = 0;
            float nearest = float.MaxValue;
            var sources = Beams.Sources;
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (source.Device != device || source.SourceId != id) continue;
                outlets++;
                float d = (source.OutletPosition - hit.point).sqrMagnitude;
                if (d >= nearest) continue;
                nearest = d;
                best = source;
            }
            aim.Kind = LinkAimKind.Source;
            aim.Line = linkLine;
            aim.Name = name;
            if (best == null)
            {
                aim.Problem = "link.noSource";
                return 10000 + (int)device * 100000 + id;
            }
            aim.Source = BeamNetwork.LinkOf(best);
            if (outlets > 1) aim.Name = UI.LinkHud.SourceName(this, aim.Source);
            aim.From = best.OutletPosition;
            aim.To = Beams.Orb(linkLine, 0);
            aim.Undo = linkLine.Feeds(aim.Source);
            if (!aim.Undo) aim.Problem = Beams.FeedProblem(linkLine, aim.Source);
            if (aim.Problem == "link.tooFar")
            {
                aim.Problem = "link.tooFarBy";
                aim.ProblemArgument = Beams.FeedDistance(linkLine, best).ToString("F1", CultureInfo.CurrentCulture) + "|" +
                    best.SupplyRange.ToString("F0", CultureInfo.CurrentCulture);
            }
            return 10000 + (int)device * 100000 + id * 8 + best.Outlet;
        }

        /// <summary>Target under a hit: a port of the elevator or an endpoint building. Returns the signature.</summary>
        private int AimTarget(in RaycastHit hit, ref LinkAim aim)
        {
            if (!linkLine.HasMast) return 0;
            int port = BuildPlanner.PortOf(hit.collider);
            int endpoint = 0;
            if (port == 0)
            {
                var marker = hit.collider.GetComponentInParent<BuildingMarker>();
                if (!marker || Beams.FindEndpoint(marker.Id) == null) return 0;
                endpoint = marker.Id;
            }
            aim.Line = linkLine;
            aim.From = Beams.MastEmitter(planet.transform.TransformPoint(linkLine.NodeLocal(linkLine.MastCount)));
            if (port > 0)
            {
                var material = Beams.PortMaterial(port);
                aim.Kind = LinkAimKind.Port;
                aim.Port = port;
                aim.Name = material != MaterialId.None ? UI.Localization.Format("link.port", material.Name()) : UI.Localization.Format("link.port", port);
                aim.To = Beams.PortPoint(port);
                aim.Undo = linkLine.Port == port;
            }
            else
            {
                aim.Kind = LinkAimKind.Endpoint;
                aim.Endpoint = endpoint;
                aim.Name = UI.Localization.Text(Buildings.Hint(endpoint).NameKey);
                aim.To = Beams.FindEndpoint(endpoint).InletPosition;
                aim.Undo = linkLine.EndpointId == endpoint;
            }
            if (!aim.Undo)
            {
                aim.Problem = Beams.TargetProblem(linkLine, port, endpoint, out object argument);
                if (aim.Problem == "build.portDistance" && argument is Vector2 span)
                {
                    aim.Problem = "link.targetDistance";
                    aim.ProblemArgument = span.x.ToString("F1", CultureInfo.CurrentCulture) + "|" + span.y.ToString("F0", CultureInfo.CurrentCulture);
                }
            }
            return port > 0 ? 500000 + port : 600000 + endpoint;
        }

        private void UpdateLinkPreview()
        {
            var aim = linkAim;
            bool shown = aim.Kind == LinkAimKind.Source || aim.Kind == LinkAimKind.Port || aim.Kind == LinkAimKind.Endpoint ||
                aim.Kind == LinkAimKind.BoxPlace;
            if (shown && aim.Kind == LinkAimKind.Source && aim.Problem == "link.noSource") shown = false;
            ShowLinkPreview(shown, aim.From, aim.To, aim.Allowed);
        }

        private void ShowLinkPreview(bool shown, Vector3 from, Vector3 to, bool allowed)
        {
            if (!shown)
            {
                if (linkPreview && linkPreview.gameObject.activeSelf) linkPreview.gameObject.SetActive(false);
                return;
            }
            if (!linkPreview)
            {
                var part = FieldProps.Part(null, "Verknüpfungsvorschau", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, LinkOk,
                    FieldProps.Finish());
                linkPreview = part.transform;
                linkPreviewRenderer = part.GetComponent<Renderer>();
                linkBlock = new MaterialPropertyBlock();
            }
            if (!linkPreview.gameObject.activeSelf) linkPreview.gameObject.SetActive(true);
            linkPreview.position = (from + to) * .5f;
            linkPreview.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            float width = .09f * (1 + .25f * Mathf.Sin(Time.unscaledTime * 8));
            linkPreview.localScale = new Vector3(width, Vector3.Distance(from, to) * .5f, width);
            linkPreviewRenderer.GetPropertyBlock(linkBlock);
            linkBlock.SetColor(DemolishTintId, allowed ? LinkOk : LinkRefused);
            linkPreviewRenderer.SetPropertyBlock(linkBlock);
        }

        // ------------------------------------------------------------------ actions (host decides)

        /// <summary>Links or unlinks a source of a chain for crew member <paramref name="owner"/> (host and solo).</summary>
        public bool LinkSource(BeamLine line, BeamLinkRef source, bool unlink, int owner)
        {
            if (unlink)
            {
                if (!Beams.TryUnlinkFeeder(line, source)) { NoticeTo(owner, "link.notLinked"); return false; }
                NoticeTo(owner, "link.unlinked");
                return true;
            }
            if (!Beams.TryLinkFeeder(line, source, out string reason)) { NoticeTo(owner, reason); return false; }
            NoticeTo(owner, "link.linked");
            return true;
        }

        /// <summary>Local player: links or unlinks a source (a guest asks the host).</summary>
        public bool LinkSource(BeamLine line, BeamLinkRef source, bool unlink)
        {
            if (Crew.IsGuest) { Crew.RequestLink(unlink ? "link_unfeed" : "link_feed", line, source.device, source.id, source.outlet); return true; }
            return LinkSource(line, source, unlink, RiderId);
        }

        /// <summary>
        /// Gives a chain its target (one of <paramref name="port"/> / <paramref name="endpoint"/> &gt; 0) or clears it (both 0)
        /// for crew member <paramref name="owner"/> (host and solo).
        /// </summary>
        public bool SetLineTarget(BeamLine line, int port, int endpoint, int owner)
        {
            if (port <= 0 && endpoint <= 0)
            {
                if (!Beams.TryClearTarget(line)) { NoticeTo(owner, "link.hadNoTarget"); return false; }
                NoticeTo(owner, "link.targetCleared");
                return true;
            }
            if (!Beams.TrySetTarget(line, port, endpoint, out string reason, out object argument))
            {
                if (reason == "build.portDistance" && argument is Vector2 span)
                    NoticeTo(owner, "link.targetDistance", span.x.ToString("F1", CultureInfo.CurrentCulture) + "|" + span.y.ToString("F0", CultureInfo.CurrentCulture));
                else NoticeTo(owner, reason);
                return false;
            }
            NoticeTo(owner, "link.targetSet");
            return true;
        }

        /// <summary>Local player: sets or clears a chain's target (a guest asks the host).</summary>
        public bool SetLineTarget(BeamLine line, int port, int endpoint)
        {
            if (Crew.IsGuest)
            {
                if (port <= 0 && endpoint <= 0) Crew.RequestLink("link_clear", line, 0, 0, 0);
                else Crew.RequestLink("link_target", line, port, endpoint, 0);
                return true;
            }
            return SetLineTarget(line, port, endpoint, RiderId);
        }
    }
}
