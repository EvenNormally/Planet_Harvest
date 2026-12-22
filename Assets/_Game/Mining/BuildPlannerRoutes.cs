using System.Collections.Generic;
using PlanetHarvest.Logistics;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Route building (plan chapter 6.1, ENTSCHEIDUNGEN.md #294): the start (ground, standing mast, device), any number of
    /// points on the ground, then a target (port, device, standing mast) or an open end. Every frame shows what the network
    /// itself would build (<see cref="BeamNetwork.PlanRoute"/>): the masts, the beam with its direction, length, price and
    /// the one reason when it does not work. Nothing is charged before the route is confirmed as a whole. Confirm sets a
    /// point or builds at a target, Finish (Enter, pad Y) builds what is shown, Cancel takes the last point back, held it
    /// ends the planning like Esc.
    /// </summary>
    public sealed partial class BuildPlanner
    {
        /// <summary>The plan is worked out again when the aim moved this far (metres) or after this time (the world changes).</summary>
        private const float RouteAimStep = .3f, RouteRefresh = .5f;
        /// <summary>Seconds the cancel button is held to give up the whole route.</summary>
        private const float RouteCancelHold = .6f;
        /// <summary>Most masts shown as models; the beam is always drawn to the end.</summary>
        private const int RouteModels = 48;
        private const string NeedPoint = "route.needPoint";

        private readonly List<Vector3> routePoints = new List<Vector3>();
        private readonly RouteOrder routeStart = new RouteOrder(), routeOrder = new RouteOrder();
        private readonly RoutePlan routePlan = new RoutePlan();
        private readonly List<PlacementGhost> routeGhosts = new List<PlacementGhost>();
        private RouteAim routeAim, routePlanned;
        private bool routeStarted, routeDirty, routeTakesPoint;
        private string routeRefused, routeStartName;
        private float routePlanAt, routeCancelSince = -1;
        private int routeTier = -1, routeSignature;

        /// <summary>What the preview would build now (valid while <see cref="BuildChoice.Route"/> is active).</summary>
        public RoutePlan Route => routePlan;
        /// <summary>The start of the route is set.</summary>
        public bool RouteStarted => Active == BuildChoice.Route && routeStarted;
        /// <summary>Points set so far (the hopper of a route from the ground counts).</summary>
        public int RoutePoints => routePoints.Count;

        /// <summary>Tier of the planned route: the one picked with the tier key, else the beam build tier below the hover node.</summary>
        public int RouteTier
        {
            get
            {
                var beams = miner ? miner.Beams : null;
                if (beams == null) return 0;
                return Mathf.Clamp(routeTier >= 0 ? routeTier : Mathf.Min(beams.BuildTier, BeamTiers.MkIII), 0, beams.License);
            }
        }

        private bool RouteHovers => Active == BuildChoice.Route && BeamTiers.Hovers(RouteTier);

        /// <summary>The preview could be built as it is shown.</summary>
        public bool RouteReady => routeRefused == null && routePlan.Valid && Preview.Valid && (routePlan.Nodes.Count > 0 || routeOrder.HasEnd);

        // ------------------------------------------------------------------ frame

        private bool TickRoute(bool cancelAll, float scroll)
        {
            bool giveUp = cancelAll;
            if (!giveUp && Input.Cancel)
            {
                routeCancelSince = Time.unscaledTime;
                giveUp = !RouteBack();
            }
            else if (!Input.CancelHeld) routeCancelSince = -1;
            else if (routeCancelSince >= 0 && Time.unscaledTime - routeCancelSince > RouteCancelHold) giveUp = true;
            if (giveUp)
            {
                Cancel();
                miner.Notify(Localization.Text("build.cancelled"));
                return true;
            }
            float height = HoverHeight;
            if (RouteHovers) ReadHoverInput(scroll);
            if (!Mathf.Approximately(height, HoverHeight)) routeDirty = true;
            if (Input.Tier) CycleRouteTier();
            Evaluate();
            Show();
            if (Time.frameCount <= armedFrame) return true;
            if (Input.Finish) FinishRoute();
            else if (Input.Confirm) ConfirmRoute();
            return true;
        }

        /// <summary>Takes the last point back, then the start. False when there was nothing to take back.</summary>
        public bool RouteBack()
        {
            if (!routeStarted) return false;
            if (routePoints.Count > 0) routePoints.RemoveAt(routePoints.Count - 1);
            else ClearStart();
            // A route from the ground starts with its first point.
            if (routePoints.Count == 0 && routeStart.startLine == 0 && !routeStart.HasSource) ClearStart();
            routeDirty = true;
            return true;
        }

        /// <summary>Next tier within the licence, hover nodes (Mk IV) included: a route picks its masts by the tier alone.</summary>
        public void CycleRouteTier()
        {
            var beams = miner ? miner.Beams : null;
            if (beams == null) return;
            if (beams.License <= BeamTiers.MkI)
            {
                miner.Notify(Localization.Format("beam.licenseNeeded", BeamTiers.Numeral(BeamTiers.MkII)));
                return;
            }
            routeTier = RouteTier >= beams.License ? BeamTiers.MkI : RouteTier + 1;
            routeDirty = true;
            miner.Notify(Localization.Format("build.tierChosen", BeamTiers.Numeral(routeTier), beams.RangeOf(routeTier), beams.MastPriceOf(routeTier)));
        }

        /// <summary>Confirm: sets the start or the next point; at a target the whole route is built.</summary>
        public bool ConfirmRoute()
        {
            if (!HasTarget || !Preview.Valid) { miner.Notify(Status); return false; }
            if (!routeStarted)
            {
                routeStart.startLine = routeOrder.startLine;
                routeStart.startNode = routeOrder.startNode;
                routeStart.startNodes = routeOrder.startNodes;
                routeStart.source = routeOrder.source;
                if (routeTakesPoint) routePoints.Add(routeOrder.points[0]);
                routeStarted = true;
            }
            else if (routeOrder.HasEnd) return FinishRoute();
            else if (routeTakesPoint && routePlan.Valid) routePoints.Add(routeOrder.points[routeOrder.points.Length - 1]);
            else { miner.Notify(Status); return false; }
            routeDirty = true;
            return true;
        }

        /// <summary>Builds the route exactly as it is shown; without a target its end stays open.</summary>
        public bool FinishRoute()
        {
            if (!routeStarted || !RouteReady)
            {
                miner.Notify(Preview.Valid ? Localization.Text(NeedPoint) : Status);
                return false;
            }
            if (!miner.BuildRoute(routeOrder)) { routeDirty = true; return false; }
            if (miner.Crew.IsGuest) miner.Notify(Localization.Text("place.sentToHost"));
            // The card stays for the next route, like the masts do.
            ClearStart();
            return true;
        }

        private void ClearStart()
        {
            routePoints.Clear();
            routeStart.startLine = routeStart.startNode = routeStart.startNodes = 0;
            routeStart.source = default;
            routeStarted = false;
            routeDirty = true;
        }

        private void ClearRoute()
        {
            ClearStart();
            routeAim = routePlanned = default;
            routeCancelSince = -1;
            HideRoute(0);
        }

        // ------------------------------------------------------------------ evaluation

        private void EvaluateRoute()
        {
            var beams = miner.Beams;
            miner.AimRoute(out routeAim);
            Target = routeAim.Point;
            TargetNormal = routeAim.Normal;
            HasTarget = routeStarted || routeAim.Kind != RouteAimKind.None;
            if (routeDirty || !routeAim.Same(routePlanned) || (routeAim.Point - routePlanned.Point).sqrMagnitude > RouteAimStep * RouteAimStep ||
                Time.unscaledTime >= routePlanAt)
            {
                routeDirty = false;
                routePlanAt = Time.unscaledTime + RouteRefresh;
                routePlanned = routeAim;
                Compose();
                beams.PlanRoute(routeOrder, routePlan);
                Judge();
            }
            beams.PreviewPort = routePlan.Valid ? routePlan.Port : 0;
        }

        /// <summary>The order as it stands: the start, the points set so far and what the crosshair rests on.</summary>
        private void Compose()
        {
            var order = routeOrder;
            var aim = routePlanned;
            order.startLine = routeStart.startLine;
            order.startNode = routeStart.startNode;
            order.startNodes = routeStart.startNodes;
            order.source = routeStart.source;
            order.endLine = order.endNode = order.endNodes = order.port = order.endpoint = 0;
            order.tier = RouteTier;
            order.hover = HoverHeight;
            routeRefused = null;
            routeTakesPoint = false;
            Vector3 local = miner.Planet.transform.InverseTransformPoint(aim.Point);
            switch (aim.Kind)
            {
                case RouteAimKind.Ground:
                    // The crosshair still rests on the last point: nothing new.
                    routeTakesPoint = routePoints.Count == 0 ||
                        Vector3.Distance(routePoints[routePoints.Count - 1], local) >= miner.Beams.Settings.MinimumSpacing;
                    break;
                case RouteAimKind.Node:
                    if (!routeStarted)
                    {
                        order.startLine = aim.Line.Id;
                        order.startNode = aim.Node;
                        order.startNodes = aim.Line.NodeCount;
                        routeStartName = DeviceLinks.LineName(miner, aim.Line);
                    }
                    else if (aim.Line.Id != order.startLine || aim.Node != order.startNode)
                    {
                        order.endLine = aim.Line.Id;
                        order.endNode = aim.Node;
                        order.endNodes = aim.Line.NodeCount;
                    }
                    break;
                case RouteAimKind.Port:
                    if (routeStarted) order.port = aim.Port;
                    else routeRefused = "route.startPort";
                    break;
                case RouteAimKind.Device:
                    if (!routeStarted)
                    {
                        if (aim.HasSource)
                        {
                            order.source = aim.Source;
                            routeStartName = LinkHud.SourceName(miner, aim.Source);
                        }
                        else routeRefused = "link.noSource";
                    }
                    else if (order.HasSource && order.source.Device == aim.Device && order.source.id == aim.Id) { }
                    else if (aim.Endpoint > 0) order.endpoint = aim.Endpoint;
                    else routeRefused = "link.noTarget";
                    break;
            }
            int count = routePoints.Count + (routeTakesPoint ? 1 : 0);
            if (order.points.Length != count) order.points = new Vector3[count];
            for (int i = 0; i < routePoints.Count; i++) order.points[i] = routePoints[i];
            if (routeTakesPoint) order.points[count - 1] = local;
        }

        private void Judge()
        {
            string reason = routeRefused ?? routePlan.Reason;
            object argument = routeRefused == null ? routePlan.Argument : null;
            // A start without a point is fine so far.
            if (reason == NeedPoint && !routeOrder.HasEnd) reason = null;
            if (reason == null && miner.Elevator.Freight.Credits < routePlan.Price) { reason = "place.credits"; argument = routePlan.Price; }
            Preview = new PlacementResult { Valid = reason == null, Reason = reason, Argument = argument };
            unchecked
            {
                int hash = routeStarted ? 17 : 19;
                hash = hash * 31 + (int)routePlanned.Kind;
                hash = hash * 31 + routeOrder.startLine * 64 + routeOrder.startNode;
                hash = hash * 31 + routeOrder.source.GetHashCode();
                hash = hash * 31 + routeOrder.endLine * 64 + routeOrder.endNode;
                hash = hash * 31 + routePlan.Port * 4096 + routePlan.Endpoint;
                hash = hash * 31 + routePlan.Price;
                hash = hash * 31 + routePlan.Masts;
                hash = hash * 31 + Mathf.RoundToInt(routePlan.Length);
                hash = hash * 31 + routePlan.Tier;
                hash = hash * 31 + (routePlan.Water ? 1 : 0) + (routePlan.Valid ? 2 : 0);
                routeSignature = hash;
            }
        }

        // ------------------------------------------------------------------ texts

        private string RouteTitle => Localization.Format("build.price", Localization.Text("building.route") + " " +
            Localization.Format("beam.tier", BeamTiers.Numeral(RouteTier)), routePlan.Price);

        private string RouteStatus()
        {
            if (!HasTarget) return Localization.Text("route.start");
            if (!Preview.Valid) return Localization.Format(Preview.Reason ?? "place.blocked", Preview.Argument);
            if (!routeStarted)
                return routePlanned.Kind == RouteAimKind.Ground ? Localization.Text("route.startHere") : Localization.Format("route.startAt", routeStartName);
            if (!routePlan.Valid) return Localization.Text(NeedPoint);
            var beams = miner.Beams;
            string target = routeOrder.endLine > 0 ? Localization.Text("route.toJunction")
                : routePlan.Port > 0 ? Localization.Format("route.toTarget", PortName(routePlan.Port))
                : routePlan.Endpoint > 0 && miner.Buildings && miner.Buildings.Hint(routePlan.Endpoint).Valid
                    ? Localization.Format("route.toTarget", Localization.Text(miner.Buildings.Hint(routePlan.Endpoint).NameKey))
                    : Localization.Text("route.toOpen");
            string text = Localization.Format("route.summary", Mathf.RoundToInt(routePlan.Length), routePlan.Masts,
                Mathf.RoundToInt(BeamTiers.CubicMetresPerMinute(routePlan.Tier, beams.Settings.StepSeconds, routePlan.Water)), target);
            float rate = routeOrder.HasSource ? beams.FindSource(routeOrder.source)?.Rate ?? 0 : 0;
            if (rate < 1) return text;
            text += "\n" + Localization.Format("route.source", Mathf.RoundToInt(rate));
            int better = BeamTiers.TierFor(rate, beams.Settings.StepSeconds, routePlan.Water);
            return better > routePlan.Tier ? text + " · " + Localization.Format("route.better", BeamTiers.Numeral(better)) : text;
        }

        private string PortName(int port)
        {
            var material = miner.Beams.PortMaterial(port);
            return Localization.Format("link.port", material != MaterialId.None ? material.Name() : port.ToString());
        }

        private string RouteHint()
        {
            string tier = BeamTiers.Numeral(RouteTier);
            return routeStarted
                ? Localization.Format("route.hint", InputHints.Chip("Build/Confirm"), InputHints.Chip("Build/Cancel"), InputHints.Chip("Build/Finish"),
                    InputHints.Chip("Build/Tier"), tier)
                : Localization.Format("route.hintStart", InputHints.Chip("Build/Confirm"), InputHints.Chip("Build/Cancel"), InputHints.Chip("Build/Tier"), tier);
        }

        // ------------------------------------------------------------------ display

        private void ShowRoute()
        {
            HideGrid();
            var beams = miner.Beams;
            var nodes = routePlan.Nodes;
            if (nodes.Count == 0 && !routePlan.HasStart)
            {
                ghost.Hide();
                HideRoute(0);
                return;
            }
            // The first ghost also carries the lines; without a new node it marks the mast the route starts at.
            if (nodes.Count == 0) PoseRoute(ghost, new RouteNode { Foot = routePlan.Start }, false, Preview.Valid);
            else PoseRoute(ghost, nodes[0], routePlan.Hopper, Stands(0));
            int models = 0;
            for (int i = 1; i < nodes.Count && models < RouteModels; i++, models++)
            {
                if (models == routeGhosts.Count) routeGhosts.Add(PlacementGhost.Create(null));
                PoseRoute(routeGhosts[models], nodes[i], false, Stands(i));
            }
            HideRoute(models);

            ghost.HideCircle();
            ghost.HideArea();
            ghost.HideLink();
            ghost.BeginFeeds();
            var planet = miner.Planet.transform;
            Vector3 from = default;
            bool connected = false;
            if (routePlan.HasStart)
            {
                var line = beams.FindLine(routeOrder.startLine);
                if (line != null && routeOrder.startNode < line.NodeCount) { from = beams.Orb(line, routeOrder.startNode); connected = true; }
            }
            else if (routeOrder.HasSource && beams.FindSource(routeOrder.source) is IBeamSource source) { from = source.OutletPosition; connected = true; }
            for (int i = 0; i < nodes.Count; i++)
            {
                Vector3 foot = planet.TransformPoint(nodes[i].Foot);
                Vector3 to = i == 0 && routePlan.Hopper ? foot + (foot - planet.position).normalized * BeamNetwork.HopperHeight : beams.MastEmitter(foot);
                if (connected) ghost.Feed(from, to, true);
                from = to;
                connected = true;
            }
            if (connected && routePlan.HasEnd && routePlan.Valid) ghost.Feed(from, routePlan.End, true);
            ghost.EndFeeds();
        }

        private bool Stands(int node) => routePlan.BadNode >= 0 ? node != routePlan.BadNode : Preview.Valid;

        private void PoseRoute(PlacementGhost shown, in RouteNode node, bool hopper, bool valid)
        {
            bool hovers = BeamTiers.Hovers(routePlan.Tier);
            var planet = miner.Planet.transform;
            Vector3 foot = planet.TransformPoint(node.Foot);
            shown.Show(hopper ? (hovers ? Art.GameModel.HoverHopper : Art.GameModel.BeamHopper)
                : hovers ? Art.GameModel.HoverNode : Art.GameModel.TractorMast, miner.Elevator.Models);
            var result = new PlacementResult
            {
                Valid = valid, FoundationDepth = node.Foundation, Contacts = node.Foundation > 0 ? 1 : 0,
                Pose = new Pose(foot, PlacementService.Frame(foot, planet.position, planet.forward, 0))
            };
            shown.Pose(result, miner.Placement.Catalog.Footprint(hopper ? PlaceableKind.BeamHopper : PlaceableKind.TractorMast), hovers);
        }

        private void HideRoute(int from)
        {
            for (int i = from; i < routeGhosts.Count; i++) if (routeGhosts[i]) routeGhosts[i].Hide();
        }

        private void DestroyRoute()
        {
            foreach (var shown in routeGhosts) if (shown) Destroy(shown.gameObject);
            routeGhosts.Clear();
        }
    }
}
