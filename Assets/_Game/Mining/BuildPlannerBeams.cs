using PlanetHarvest.Audio;
using PlanetHarvest.Logistics;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>What a click of the mast tool does with what the crosshair rests on (display and tests only).</summary>
    public enum BeamClick
    {
        None,
        /// <summary>Sets the mast or funnel shown.</summary>
        Place,
        /// <summary>Remembers the aimed device as the source of the next mast.</summary>
        Source,
        /// <summary>Goes on building at the end of a standing chain.</summary>
        Continue,
        /// <summary>Starts a branch at a mast in the middle of a chain.</summary>
        Branch,
        /// <summary>Lets the open chain end at a mast of another chain.</summary>
        Merge,
        /// <summary>Links the aimed or remembered source to the first mast of a standing chain.</summary>
        Feed,
        /// <summary>Gives the open chain the aimed target.</summary>
        Target,
        /// <summary>Remembers the aimed target: the first mast that reaches it is connected.</summary>
        Want
    }

    /// <summary>
    /// The mast tool: works like laying a conveyor belt. A click on a source starts a chain there, clicks on the ground set
    /// mast after mast, a click on a target ends it. Without a source or target the masts just stand; nothing links by
    /// itself. Cancel ends the open chain, a second one (or Esc) leaves the tool, and leaving it always closes the chain; a
    /// click on its last mast goes on with it. The network's own rules give every reason, for preview, click and host alike.
    /// </summary>
    public sealed partial class BuildPlanner
    {
        /// <summary>Seconds a guest waits for the host's answer before its own chain counts as closed.</summary>
        private const float ChainAnswer = 3;

        private BeamLinkRef source, clickSource;
        private int clickPort, clickEndpoint;
        /// <summary>The click means a device or port: a light marks it, no mast is shown.</summary>
        private bool aimsDevice;
        private Vector3 aimPoint;
        /// <summary>The previewed mast reaches the target it goes to; else how many metres are missing.</summary>
        private bool reachesTarget;
        private float targetGap;
        /// <summary>Id of the open chain this player is building; 0 = none, -1 = a guest's, still on its way from the host.</summary>
        private int chain;
        private float chainAnswerUntil;
        private BeamToolMarks marks;

        /// <summary>What the beam card builds: a mast, or a funnel for loading by hand.</summary>
        public BeamPart Part { get; private set; } = BeamPart.Mast;
        /// <summary>What a click does now (valid after <see cref="Refresh"/> or a frame of the mast tool).</summary>
        public BeamClick Click { get; private set; }
        /// <summary>The source the next mast draws from; not <see cref="BeamLinkRef.Valid"/> without one.</summary>
        public BeamLinkRef Source => source;
        /// <summary>Target every new mast is offered to until one reaches it (0 = none).</summary>
        public int WantedPort { get; private set; }
        public int WantedEndpoint { get; private set; }

        private bool MastTool => Active == BuildChoice.Beam && moving == BuildMove.None && Part == BeamPart.Mast;

        /// <summary>The chain the next mast extends, or null (a remembered source starts a new one).</summary>
        private BeamLine OpenLine => MastTool && !source.Valid ? miner.Beams.Active : null;

        // ------------------------------------------------------------------ what the clicks do (also called by windows and tests)

        /// <summary>Starts the beam tool for a mast or a funnel. The other part closes the open chain.</summary>
        public bool SelectBeam(BeamPart part)
        {
            if (!Select(BuildChoice.Beam)) return false;
            if (Part == part) return true;
            EndChain();
            Part = part;
            return true;
        }

        /// <summary>Remembers a source: the next mast starts a chain that draws from it. False when it does not exist.</summary>
        public bool ChooseSource(BeamLinkRef link)
        {
            if (!MastTool || miner.Beams.FindSource(link) == null) return false;
            CloseChain();
            source = link;
            SoundBoard.Play(SoundId.LinkPick);
            miner.Notify(Localization.Format("beam.toolSourceChosen", LinkHud.SourceName(miner, link)));
            return true;
        }

        /// <summary>
        /// Chooses a target (one of port and endpoint &gt; 0): the open chain ends there when its last mast reaches it, else it
        /// is remembered and the first mast that reaches it is connected.
        /// </summary>
        public bool ChooseTarget(int port, int endpoint)
        {
            if (!MastTool || (port > 0) == (endpoint > 0)) return false;
            var open = OpenLine;
            if (open != null && miner.Beams.TargetProblem(open, port, endpoint, out _) == null)
            {
                if (!miner.SetLineTarget(open, port, endpoint)) return false;
                SoundBoard.Play(SoundId.LinkSet);
                WantedPort = WantedEndpoint = 0;
                return true;
            }
            WantedPort = port;
            WantedEndpoint = endpoint;
            SoundBoard.Play(SoundId.LinkPick);
            miner.Notify(Localization.Format(open == null && !source.Valid ? "beam.toolWantFirst" : "beam.toolWanted", TargetName(port, endpoint)));
            return true;
        }

        /// <summary>Goes on building at the end of a standing chain (a free mast, a funnel, a broken-off chain).</summary>
        public bool ContinueChain(BeamLine line)
        {
            if (!MastTool || line == null || !miner.SelectBeamLine(line)) return false;
            SoundBoard.Play(SoundId.LinkPick);
            source = default;
            Track();
            return true;
        }

        /// <summary>Ends the open chain and forgets source and target; the tool stays in hand.</summary>
        public void EndChain()
        {
            source = default;
            WantedPort = WantedEndpoint = 0;
            CloseChain();
        }

        /// <summary>One click with the tool: does what <see cref="Click"/> says, or names the reason why not.</summary>
        public bool ConfirmBeam()
        {
            if (Active != BuildChoice.Beam || !HasTarget || !Preview.Valid)
            {
                Refused(Status);
                return false;
            }
            if (moving == BuildMove.Node)
            {
                if (!miner.MoveBeamNode(movingLine, movingNode, Target, Yaw, TargetNormal)) return false;
                Cancel();
                return true;
            }
            switch (Click)
            {
                case BeamClick.Source: return ChooseSource(clickSource);
                case BeamClick.Continue: return ContinueChain(jointLine);
                case BeamClick.Target:
                case BeamClick.Want: return ChooseTarget(clickPort, clickEndpoint);
                case BeamClick.Branch: return Tracked(miner.BranchBeam(jointLine, jointNode), SoundId.LinkPick);
                case BeamClick.Merge: return Tracked(miner.MergeBeam(jointLine, jointNode), SoundId.LinkSet);
                case BeamClick.Feed:
                    if (!miner.LinkSource(jointLine ?? miner.Beams.Active, jointLine != null ? source : clickSource, false)) return false;
                    SoundBoard.Play(SoundId.LinkSet);
                    if (jointLine == null) return true;
                    source = default;
                    return true;
                case BeamClick.Place:
                    if (!miner.BuildBeam(Target, Yaw, TargetNormal, airTarget, Part, source, clickPort, clickEndpoint)) return false;
                    if (Part == BeamPart.Funnel) return true;
                    // The host knows what the mast connected to, a guest what its preview promised.
                    if (miner.Crew.IsGuest ? reachesTarget : miner.Beams.LastBuilt.HasTarget) SoundBoard.Play(SoundId.LinkSet);
                    source = default;
                    if (!miner.Crew.IsGuest && miner.Beams.LastBuilt.HasTarget) WantedPort = WantedEndpoint = 0;
                    Track();
                    return true;
                default: return false;
            }
        }

        // ------------------------------------------------------------------ the open chain

        private bool Tracked(bool done, SoundId sound)
        {
            if (!done) return false;
            SoundBoard.Play(sound);
            source = default;
            Track();
            return true;
        }

        /// <summary>The chain that is open after an own click is this player's: leaving the tool closes it.</summary>
        private void Track()
        {
            chain = miner.Beams.Active?.Id ?? (miner.Crew.IsGuest ? -1 : 0);
            chainAnswerUntil = Time.unscaledTime + ChainAnswer;
        }

        /// <summary>Closes the chain this player builds; never the one of somebody else in the crew.</summary>
        private void CloseChain()
        {
            int mine = chain;
            chain = 0;
            if (mine == 0 || !miner || !miner.Beams) return;
            var open = miner.Beams.Active;
            if (mine < 0 || (open != null && open.Id == mine)) miner.EndBeamLine();
        }

        /// <summary>A chain left open by something else (a removed mast, an older save) does not go on by itself.</summary>
        private void CloseLeftover()
        {
            if (chain == 0 && miner && miner.Beams && miner.Beams.Active != null && miner.Crew != null && !miner.Crew.Paired) miner.EndBeamLine();
        }

        /// <summary>Forgets what no longer exists: a removed source or target, a chain that was finished or closed.</summary>
        private void SyncBeam()
        {
            var beams = miner.Beams;
            if (source.Valid && beams.FindSource(source) == null) source = default;
            if (WantedEndpoint > 0 && beams.FindEndpoint(WantedEndpoint) == null) WantedEndpoint = 0;
            if (chain == 0) return;
            int open = beams.Active?.Id ?? 0;
            if (open == chain) return;
            if (miner.Crew.IsGuest && Time.unscaledTime < chainAnswerUntil)
            {
                if (open != 0) chain = open;
                return;
            }
            var done = beams.FindLine(chain);
            if (done != null && done.HasTarget) WantedPort = WantedEndpoint = 0;
            chain = 0;
        }

        // ------------------------------------------------------------------ evaluation

        /// <summary>
        /// Beam tool: a port, a node, a device or the ground, in this order. A funnel and a node being moved only look for
        /// ground. No allocation.
        /// </summary>
        private void EvaluateBeam()
        {
            SyncBeam();
            var beams = miner.Beams;
            var view = miner.View.transform;
            bool masts = MastTool;
            // Ports sit high on the platform rim and buildings stand away from their chain: look further for them than for the ground.
            bool hitSomething = Cast(view, masts ? PortAimReach : EarthMining.BuildReach, out var hit);
            bool near = hitSomething && hit.distance <= EarthMining.BuildReach;
            if (masts)
            {
                int port = hitSomething ? PortOf(hit.collider) : 0;
                if (port > 0) { AimPort(port, view); return; }
                if (miner.NodeOnView(near ? hit.collider : null, near ? hit.distance + .5f : EarthMining.BuildReach, out var line, out int node) &&
                    AimNode(line, node)) return;
                RouteAim aim = default;
                if (hitSomething && miner.DeviceAt(in hit, ref aim)) { AimDevice(in aim, hit.point); return; }
            }
            bool starts = !masts || beams.StartsChain(BeamPart.Mast, source);
            airTarget = !near && !starts;
            if (!near && !airTarget) return;
            // Decks of the construction kit carry hoppers and masts (BuildGround).
            if (near && !OnModule(hit) && !OnPlanet(hit)) return;
            Vector3 target = airTarget ? view.position + view.forward * (EarthMining.BuildReach * .65f) : hit.point;
            Vector3 normal = airTarget ? Vector3.zero : hit.normal;
            if (!starts && Snap && !airTarget) SnapToRange(ref target, ref normal);
            // Hover node: the anchor floats the chosen height above the aimed ground (the network checks the hover rule).
            if (HoverPreview && !airTarget && HoverHeight > 0)
                target += Planets.RadialGravity.Up(target, miner.Planet.transform.position) * HoverHeight;
            Target = target;
            TargetNormal = normal;
            HasTarget = true;
            Preview = Plan(target, Yaw, normal, view.position, EarthMining.BuildReach);
            Click = BeamClick.Place;
            if (masts) JudgeTarget(WantedPort, WantedEndpoint);
        }

        /// <summary>Does the previewed mast reach the target the player chose? Only a chosen one counts.</summary>
        private void JudgeTarget(int port, int endpoint)
        {
            clickPort = port;
            clickEndpoint = endpoint;
            if ((port <= 0 && endpoint <= 0) || !Preview.Valid) return;
            var beams = miner.Beams;
            targetGap = Vector3.Distance(beams.MastEmitter(Preview.Pose.position), TargetPoint(port, endpoint)) - beams.PortRangeOf(beams.BuildTier);
            reachesTarget = targetGap <= 0;
            if (reachesTarget && port > 0) beams.PreviewPort = port;
        }

        /// <summary>Port: ends the open chain there when its last mast reaches it, else a mast on a free site in front of it.</summary>
        private void AimPort(int port, Transform view)
        {
            var beams = miner.Beams;
            AimedPort = port;
            beams.PreviewPort = port;
            var open = OpenLine;
            if (open != null && LastReaches(open, port, 0)) { AimTarget(port, 0); return; }
            Preview = beams.PlanPortMast(port, view.position + view.forward * EarthMining.BuildReach, view.position,
                EarthMining.BuildReach, Yaw, out var site, out var siteNormal, BeamPart.Mast, source);
            Target = site;
            TargetNormal = siteNormal;
            HasTarget = true;
            Click = BeamClick.Place;
            JudgeTarget(port, 0);
        }

        /// <summary>
        /// Building or robot box. With an open chain (or a source from elsewhere) a building that takes material is the
        /// target, else its outlet is the source. A device that only gives feeds the open chain when it still can, else a
        /// new chain starts at it.
        /// </summary>
        private void AimDevice(in RouteAim aim, Vector3 point)
        {
            var beams = miner.Beams;
            var open = OpenLine;
            bool elsewhere = source.Valid && (source.Device != aim.Device || source.id != aim.Id);
            if (aim.Endpoint > 0 && (open != null || elsewhere || !aim.HasSource)) { AimTarget(0, aim.Endpoint); return; }
            aimsDevice = true;
            aimPoint = point;
            Mark(point);
            if (!aim.HasSource) { Refuse("link.noSource"); return; }
            aimPoint = beams.FindSource(aim.Source).OutletPosition;
            clickSource = aim.Source;
            Click = open != null && beams.FeedProblem(open, aim.Source) == null ? BeamClick.Feed : BeamClick.Source;
            Allow();
        }

        /// <summary>Port or building as the target of the open chain, or to remember until a mast reaches it.</summary>
        private void AimTarget(int port, int endpoint)
        {
            var beams = miner.Beams;
            clickPort = port;
            clickEndpoint = endpoint;
            aimsDevice = true;
            aimPoint = TargetPoint(port, endpoint);
            Mark(aimPoint);
            Click = BeamClick.Want;
            var open = OpenLine;
            string problem = null;
            if (open != null)
            {
                bool reached = LastReaches(open, port, endpoint);
                problem = reached ? beams.TargetProblem(open, port, endpoint, out _)
                    : port > 0 ? beams.PortProblem(open, port) : beams.EndpointProblem(open, beams.FindEndpoint(endpoint));
                // On the very edge of the reach the rule decides: the target is remembered for the next mast.
                if (problem == "build.portDistance") problem = null;
                else if (reached) Click = BeamClick.Target;
            }
            if (problem != null) Refuse(problem);
            else Allow();
        }

        /// <summary>
        /// Standing node: the end of a chain goes on, any other mast branches; with an open chain that chain ends there. The
        /// network's own rules give the reason when it does not work.
        /// </summary>
        private bool AimNode(BeamLine line, int node)
        {
            var beams = miner.Beams;
            var open = OpenLine;
            // The chain being built is extended on the ground, never at its own masts.
            if (open != null && (line == open || (line.From != null && line.From == open.From && node == 0))) return false;
            string problem = null;
            object argument = null;
            if (source.Valid && node == 0 && !line.Branch && !line.IsFunnel(0))
            {
                Click = BeamClick.Feed;
                problem = beams.FeedProblem(line, source);
            }
            else if (open != null)
            {
                Click = BeamClick.Merge;
                problem = beams.MergeProblem(open, line, node, out jointPrice, out argument);
            }
            else if (node == line.MastCount && line.JunctionAt(node) == null && !beams.IsConnected(line)) Click = BeamClick.Continue;
            else
            {
                Click = BeamClick.Branch;
                problem = beams.BranchProblem(line, node, out jointPrice, out argument);
            }
            jointLine = line;
            jointNode = node;
            Vector3 foot = miner.Planet.transform.TransformPoint(line.NodeLocal(node));
            Mark(foot);
            var planet = miner.Planet.transform;
            Preview = new PlacementResult
            {
                Valid = problem == null, Reason = problem, Argument = argument,
                Pose = new Pose(foot, PlacementService.Frame(foot, planet.position, planet.forward, 0))
            };
            return true;
        }

        private void Mark(Vector3 point)
        {
            Target = point;
            TargetNormal = Planets.RadialGravity.Up(point, miner.Planet.transform.position);
            HasTarget = true;
        }

        private void Allow() => Preview = new PlacementResult { Valid = true };

        private void Refuse(string reason) => Preview = PlacementResult.Invalid(reason);

        private Vector3 TargetPoint(int port, int endpoint) =>
            port > 0 ? miner.Beams.PortPoint(port) : miner.Beams.FindEndpoint(endpoint) is IBeamEndpoint end ? end.InletPosition : Target;

        /// <summary>The last mast of a chain reaches the target with its own tier.</summary>
        private bool LastReaches(BeamLine line, int port, int endpoint) => line.HasMast &&
            Vector3.Distance(miner.Beams.Orb(line, line.MastCount), TargetPoint(port, endpoint)) <= miner.Beams.PortRangeOf(line.Tier(line.MastCount));

        // ------------------------------------------------------------------ texts

        private string BeamTitle()
        {
            var beams = miner.Beams;
            var open = OpenLine;
            string name = Part == BeamPart.Funnel ? Localization.Text("build.hopper")
                : Localization.Format("build.mast", open != null ? open.MastNumber(open.MastCount) + 1 : 1);
            return Localization.Format("build.price", name + " " + Localization.Format("beam.tier", BeamTiers.Numeral(beams.BuildTier)),
                beams.PriceOf(Part, source));
        }

        /// <summary>What the click does, in a few words; the reason when it is refused.</summary>
        private string BeamStatus()
        {
            if (!HasTarget)
                return !MastTool ? Localization.Text("place.noGround")
                    : (WantedPort > 0 || WantedEndpoint > 0) && miner.Beams.Active == null && !source.Valid
                        ? Localization.Format("beam.toolWantFirst", TargetName(WantedPort, WantedEndpoint)) : Localization.Text("beam.toolIdle");
            if (!Preview.Valid) return Localization.Format(Preview.Reason ?? "place.blocked", Preview.Argument);
            if (moving != BuildMove.None) return Localization.Text("place.ok");
            switch (Click)
            {
                case BeamClick.Source: return Localization.Format("beam.toolSource", LinkHud.SourceName(miner, clickSource));
                case BeamClick.Feed: return Localization.Format("beam.toolFeed", LinkHud.SourceName(miner, jointLine != null ? source : clickSource));
                case BeamClick.Continue: return Localization.Text("beam.toolContinue");
                case BeamClick.Branch: return Localization.Format("build.branchHere", jointPrice);
                case BeamClick.Merge: return Localization.Format("build.mergeHere", jointPrice);
                case BeamClick.Target: return Localization.Format("beam.toolTarget", TargetName(clickPort, clickEndpoint));
                case BeamClick.Want: return Localization.Format("beam.toolWant", TargetName(clickPort, clickEndpoint));
            }
            if (Part == BeamPart.Funnel) return Localization.Text("beam.toolFunnel");
            if (clickPort > 0 || clickEndpoint > 0)
                return reachesTarget ? Localization.Format("beam.toolPlaceTarget", TargetName(clickPort, clickEndpoint))
                    : Localization.Format("beam.toolPlaceToward", TargetName(clickPort, clickEndpoint), Mathf.CeilToInt(targetGap));
            return source.Valid ? Localization.Format("beam.toolPlaceSource", LinkHud.SourceName(miner, source)) : Localization.Text("beam.toolPlace");
        }

        private string BeamHint()
        {
            string snap = Localization.Text(Snap ? "settings.on" : "settings.off");
            string hint = MastTool
                ? Localization.Format(HasChain ? "build.hintMast" : "build.hintMastFree", InputHints.Chip("Build/Confirm"), InputHints.Chip("Build/Cancel"),
                    InputHints.Chip("Build/Snap"), snap)
                : Localization.Format("build.hint", InputHints.Chip("Build/Confirm"), InputHints.Chip("Build/Cancel"), InputHints.Chip("Build/Snap"), snap);
            // The tier key only matters once a higher tier is licensed.
            if (miner.Beams.License > 0)
                hint += "   " + Localization.Format("build.hintTier", BeamTiers.Numeral(miner.Beams.BuildTier), InputHints.Chip("Build/Tier"));
            return hint;
        }

        /// <summary>There is something the cancel key ends before it leaves the tool.</summary>
        private bool HasChain => MastTool && (source.Valid || WantedPort > 0 || WantedEndpoint > 0 || (chain != 0 && miner.Beams.Active != null));

        private string TargetName(int port, int endpoint)
        {
            if (port > 0) return PortName(port);
            var hint = miner.Buildings ? miner.Buildings.Hint(endpoint) : default;
            return hint.Valid ? Localization.Text(hint.NameKey) : string.Empty;
        }

        /// <summary>Part of <see cref="TextSignature"/>: everything the beam texts read. No allocation.</summary>
        private int BeamSignature()
        {
            unchecked
            {
                int hash = (int)Click * 3 + (int)Part;
                hash = hash * 31 + source.GetHashCode();
                hash = hash * 31 + clickSource.GetHashCode();
                hash = hash * 31 + clickPort * 65536 + clickEndpoint;
                hash = hash * 31 + WantedPort * 65536 + WantedEndpoint;
                hash = hash * 31 + (reachesTarget ? -1 : Mathf.CeilToInt(targetGap));
                hash = hash * 31 + (jointLine != null ? jointLine.Id * 64 + jointNode : 0);
                hash = hash * 31 + jointPrice;
                return hash * 31 + (HasChain ? 1 : 0);
            }
        }

        // ------------------------------------------------------------------ display

        private void ShowBeam()
        {
            HideGrid();
            var beams = miner.Beams;
            marks ??= new BeamToolMarks();
            var from = MastTool && source.Valid ? beams.FindSource(source) : null;
            marks.Source(from != null, from != null ? from.OutletPosition : default);
            bool device = HasTarget && aimsDevice;
            marks.Aim(device, aimPoint, Preview.Valid);
            var open = OpenLine;
            if (device && open != null && Click == BeamClick.Target) marks.Beam(true, beams.Orb(open, open.MastCount), aimPoint, Preview.Valid);
            else if (device && open != null && Click == BeamClick.Feed) marks.Beam(true, aimPoint, beams.Orb(open, 0), Preview.Valid);
            else marks.Beam(false, default, default, false);
            if (!HasTarget || device) { ghost.Hide(); return; }

            Vector3 centre = miner.Planet.transform.position;
            var shown = ShownResult();
            Vector3 foot = shown.Pose.position;
            bool hopper = moving == BuildMove.Node ? movingLine.IsFunnel(movingNode) : jointLine != null ? jointLine.IsFunnel(jointNode) : Part == BeamPart.Funnel;
            bool hovers = jointLine != null ? BeamTiers.Hovers(jointLine.Tier(jointNode)) : HoverPreview;
            ghost.Show(hopper ? (hovers ? Art.GameModel.HoverHopper : Art.GameModel.BeamHopper)
                : hovers ? Art.GameModel.HoverNode : Art.GameModel.TractorMast, miner.Elevator.Models);
            ghost.Pose(shown, miner.Placement.Catalog.Footprint(hopper ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast), airTarget || hovers);
            ghost.HideArea();
            if (!MastTool || Click == BeamClick.Continue || Click == BeamClick.Branch)
            {
                ghost.HideCircle();
                ghost.HideLink();
                return;
            }
            Vector3 emitter = beams.MastEmitter(foot);
            Vector3? target = Click == BeamClick.Place && Preview.Valid && reachesTarget ? TargetPoint(clickPort, clickEndpoint) : (Vector3?)null;
            if (from != null)
            {
                ghost.Circle(from.OutletPosition, from.SupplyRange, centre);
                ghost.Link(from.OutletPosition, emitter, target);
            }
            else if (open != null)
            {
                ghost.Circle(beams.LastFoot, beams.NextRange, centre);
                ghost.Link(beams.Orb(open, open.MastCount), emitter, target);
            }
            else
            {
                ghost.HideCircle();
                if (target.HasValue) ghost.Link(emitter, target.Value);
                else ghost.HideLink();
            }
        }
    }
}
