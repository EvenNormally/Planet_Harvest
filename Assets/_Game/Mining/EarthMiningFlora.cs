using PlanetHarvest.Audio;
using PlanetHarvest.Planets;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Clearing the forest: a held hand tool cuts the plant under the crosshair (and with wide tools those beside it) until
    /// it falls and its biomass is in the backpack. Host and solo cut directly, a guest streams its aim ("plant") and the
    /// host cuts with the same function. Speeds and progress are pure (<see cref="PlantCutting"/>).
    /// </summary>
    public sealed partial class EarthMining
    {
        /// <summary>How far (m) the aim may pass beside a plant and still mean it.</summary>
        private const float PlantAimRadius = .2f;
        /// <summary>Seconds between two cutting effects and between two aim packets of a guest.</summary>
        private const float PlantEffectSeconds = .22f, PlantIntentSeconds = .1f;

        /// <summary>Ground (m) kept free of plants round a tractor mast, a hopper and a robot's box.</summary>
        internal const float MastClearing = 1.6f;

        private readonly PlantCutting plantCuts = new PlantCutting();
        private readonly PlantId[] plantsCut = new PlantId[5];
        /// <summary>The hold that runs now began on a plant (or goes on from one to the next).</summary>
        private bool clearing;
        private float nextPlantFx, nextPlantIntent;

        /// <summary>Vegetation of the planet (null before the world stands).</summary>
        public FloraWorld Flora => landscape ? landscape.Flora : null;
        /// <summary>The plant under the crosshair; valid while <see cref="AimingAtPlant"/>.</summary>
        public PlantInfo AimedPlant { get; private set; }
        /// <summary>How far the cut into <see cref="AimedPlant"/> has gone (0..1).</summary>
        public float PlantProgress { get; private set; }
        /// <summary>
        /// Biomass credited from plants so far (cm³, host and solo; a guest shows the host's sum): the plants' side of the
        /// material balance (<see cref="Core.ExpeditionSnapshot.plantBiomass"/>).
        /// </summary>
        public long PlantBiomass { get; internal set; }

        /// <summary>
        /// Plant under a view ray. <paramref name="reach"/> is already limited by what the ray hits
        /// (<see cref="PlantReach"/>), so a plant only counts when it is nearer than the ground or the device behind it.
        /// </summary>
        private bool AimPlant(Vector3 eye, Vector3 forward, float reach, out PlantInfo plant)
        {
            plant = default;
            return Flora && reach > 0 && Flora.TryFindPlant(new Ray(eye, forward), reach, PlantAimRadius, out plant);
        }

        /// <summary>
        /// Reach of the plant search behind a view ray. A plant in or behind the face of an aimed building (reeds under a
        /// shore pump) never takes E from the building; on the ground the foot of a plant may lie a little behind the hit.
        /// </summary>
        private float PlantReach(bool hitSomething, in RaycastHit hit, float toolReach)
        {
            if (!hitSomething) return toolReach;
            bool building = Buildings && hit.collider.GetComponentInParent<Buildings.BuildingMarker>();
            return Mathf.Min(toolReach, building ? hit.distance - .05f : hit.distance + .3f);
        }

        /// <summary>
        /// Local player, one frame with a hand tool: aims at plants and cuts while the button is held. True when the plant
        /// takes the frame (no terrain cut, no E target behind it).
        /// </summary>
        private bool RunPlants(TriggerEvent fired, ToolInput input, MiningTool tool, int level, float toolReach, bool hitSomething, in RaycastHit hit)
        {
            if (!player.MineHeld) clearing = false;
            // Thrown charges fly past the plants. A charge, sweep or planned tunnel that began elsewhere is not broken off by
            // a leaf in front of the lens.
            bool elsewhere = !clearing && input != ToolInput.Continuous && input != ToolInput.Tap &&
                (fired == TriggerEvent.Fire || ((trigger.Holding || trigger.Armed) && fired != TriggerEvent.Begin));
            if (elsewhere || !PlantCutting.Cuts(tool) ||
                !AimPlant(view.transform.position, view.transform.forward, PlantReach(hitSomething, hit, toolReach), out var plant)) return false;
            AimingAtPlant = true;
            AimedPlant = plant;
            if (fired == TriggerEvent.Release) DropHold();
            float now = Time.time;
            if (player.MineHeld || player.MinePressed)
            {
                clearing = true;
                // A continuous tool keeps its hold and goes on into the ground behind the last plant; every other tool would
                // use up its press there.
                if (input == ToolInput.Continuous) DropHold();
                else DropToolInput();
                // A guest's own copy of the progress only feeds its display; the host decides when the plant falls.
                bool fell = CutPlants(plantCuts, Inventory, tool, level, view.transform.position, view.transform.forward, plant, toolReach,
                    Time.deltaTime, now, !Crew.IsGuest);
                if (Crew.IsGuest && Time.unscaledTime >= nextPlantIntent)
                {
                    nextPlantIntent = Time.unscaledTime + PlantIntentSeconds;
                    Crew.Request("plant", 0, new Vector3Int(plant.Id.Sector, plant.Id.Index, 0));
                }
                if (fell || now >= nextPlantFx)
                {
                    nextPlantFx = now + PlantEffectSeconds;
                    Vector3 point = PlantPoint(plant, view.transform.position, view.transform.forward, toolReach);
                    ShowUse();
                    SoundBoard.Play(FloraSector.IsTree(plant.Species) ? SoundId.ChopWood : SoundId.ChopSoft);
                    debris.Burst(point, -view.transform.forward, RadialGravity.Up(point, planet.transform.position), MaterialId.Biomass);
                }
            }
            PlantProgress = Mathf.Clamp01(plantCuts.Done(plant.Id, now) / Mathf.Max(.05f, plant.Toughness));
            return true;
        }

        /// <summary>
        /// Works for <paramref name="seconds"/> on the aimed plant and, with a wide tool, on the plants beside it at the same
        /// depth. Fallen plants are taken for good and booked into <paramref name="pack"/> (<paramref name="decide"/> false:
        /// display copy of a guest, nothing is taken). True when the aimed plant is through.
        /// </summary>
        private bool CutPlants(PlantCutting cuts, HarvestInventory pack, MiningTool tool, int level, Vector3 eye, Vector3 forward,
            in PlantInfo aimed, float reach, float seconds, float now, bool decide)
        {
            float work = seconds * PlantCutting.Speed(tool, level), width = PlantCutting.Width(tool, level);
            int count = 1;
            plantsCut[0] = aimed.Id;
            bool through = CutPlant(cuts, pack, aimed, work, now, eye, decide);
            if (width <= 0) return through;
            float depth = Mathf.Min(reach, Vector3.Dot(PlantPoint(aimed, eye, forward, reach) - eye, forward) + width);
            Vector3 up = RadialGravity.Up(eye, planet.transform.position);
            Vector3 right = Vector3.Cross(up, forward);
            if (right.sqrMagnitude < .01f) right = Vector3.Cross(view.transform.up, forward);
            right.Normalize();
            Vector3 rise = Vector3.Cross(forward, right);
            for (int i = 0; i < 4; i++)
            {
                Vector3 offset = (i < 2 ? right : rise) * ((i & 1) == 0 ? width : -width);
                if (!AimPlant(eye + offset, forward, depth, out var beside)) continue;
                bool known = false;
                for (int j = 0; j < count && !known; j++) known = plantsCut[j] == beside.Id;
                if (known) continue;
                plantsCut[count++] = beside.Id;
                CutPlant(cuts, pack, beside, work, now, eye, decide);
            }
            return through;
        }

        private bool CutPlant(PlantCutting cuts, HarvestInventory pack, in PlantInfo plant, float work, float now, Vector3 eye, bool decide)
        {
            if (!cuts.Cut(plant.Id, plant.Toughness, work, now)) return false;
            if (decide) HarvestPlant(pack, plant, eye);
            return true;
        }

        /// <summary>
        /// Takes a plant for good and books what the backpack still holds of its biomass; the rest is lost, a full backpack
        /// never stops the clearing. Host side for every crew member. False if the plant is already gone.
        /// </summary>
        public bool HarvestPlant(HarvestInventory pack, in PlantInfo plant, Vector3 eye)
        {
            if (!Flora || !Flora.State.Remove(plant.Id)) return false;
            long credit = PlantCutting.Credit(pack, PlantCutting.Volume(plant.Yield));
            if (credit > 0 && pack.TryAdd(MaterialId.Biomass, credit)) PlantBiomass += credit;
            Vector3 foot = planet.transform.TransformPoint(plant.Position);
            Flora.Fell(plant.Id, AwayFrom(foot, eye));
            return true;
        }

        /// <summary>Host: a guest holds its tool at a plant ("plant" intent): same aim, reach and speed as for the host itself.</summary>
        internal void CutPlantFor(Core.CrewMember member, Vector3 eye, Vector3 forward, Vector3Int wanted)
        {
            var tool = member.Tools.Active;
            int level = member.Tools.Level(tool);
            if (!PlantCutting.Cuts(tool)) return;
            float now = Time.unscaledTime, seconds = member.PlantSeconds(now);
            float reach = HandToolCatalog.Stage(tool, level).Reach;
            bool hitSomething = Physics.Raycast(eye, forward, out var hit, reach, PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
            if (!AimPlant(eye, forward, PlantReach(hitSomething, hit, reach), out var plant) ||
                plant.Id.Sector != wanted.x || plant.Id.Index != wanted.y) return;
            CutPlants(member.PlantCuts, member.Pack, tool, level, eye, forward, plant, reach, seconds, now, true);
        }

        /// <summary>Guest: the host's list of plants that fell since the last update.</summary>
        internal void PlantsFell(int[] felled)
        {
            if (!Flora || felled == null) return;
            // A machine swallows hundreds of plants with one bite: like on the host, only a few of them are shown falling.
            int shown = 0;
            for (int i = 0; i + 1 < felled.Length; i += 2)
            {
                if (felled[i] < 0 || felled[i + 1] < 0 || felled[i + 1] >= FloraField.SlotsPerSector) continue;
                var id = new PlantId(felled[i], felled[i + 1]);
                bool known = Flora.TryGet(id, out var plant);
                if (!Flora.State.Remove(id) || !known || shown++ >= FloraFalls.Places) continue;
                Vector3 foot = planet.transform.TransformPoint(plant.Position);
                Flora.Fell(id, AwayFrom(foot, Crew ? Crew.NearestCrew(foot) : transform.position));
            }
        }

        /// <summary>
        /// A save from before version 34 knew no plants on the sea bed: masts, robots and their boxes that stand on a
        /// drained bed would be found inside kelp. Clears their places once, sea plants only, so nothing on land changes
        /// (host and solo, right after loading; buildings and modules clear their own ground when they are placed).
        /// Returns the number of plants taken.
        /// </summary>
        internal int ClearSeabedUnderOldEquipment()
        {
            if (!Flora || (Crew && Crew.IsGuest)) return 0;
            int removed = 0;
            var lines = Beams.Lines;
            for (int l = 0; l < lines.Count; l++)
                for (int n = 0; n < lines[l].NodeCount; n++)
                    removed += Flora.ClearSeabed(planet.transform.TransformPoint(lines[l].Nodes[n]), MastClearing);
            for (var type = RobotFleet.Precision; type <= RobotFleet.Giant; type++)
            {
                var fleet = FleetOf(type);
                if (!fleet) continue;
                for (int i = 0; i < fleet.Count; i++)
                {
                    removed += Flora.ClearSeabed(fleet.StandWorld(i), type == RobotFleet.Giant ? 5 : MastClearing);
                    Vector3 box = fleet.BoxWorld(i);
                    if (box != Vector3.zero) removed += Flora.ClearSeabed(box, MastClearing);
                }
            }
            return removed;
        }

        /// <summary>Removes the plants round a new building, mast or vehicle without a yield (host and solo; guests get the list).</summary>
        internal int ClearPlants(Vector3 world, float radius, bool onlyUndergrowth = false) =>
            Flora && (Crew == null || !Crew.IsGuest) ? Flora.Clear(world, radius, onlyUndergrowth) : 0;

        /// <summary>
        /// Takes every plant whose foot lies in a ball (the bite of a digging machine) without a yield; a few near the
        /// camera are seen falling towards the point <paramref name="worldTowards"/> (host and solo; guests get the list).
        /// Returns the number.
        /// </summary>
        internal int SwallowPlants(Vector3 worldCentre, float radius, Vector3 worldTowards) =>
            Flora && (Crew == null || !Crew.IsGuest) ? Flora.Swallow(worldCentre, radius, worldTowards) : 0;

        /// <summary>Fall direction: along the ground, away from whoever cuts.</summary>
        private Vector3 AwayFrom(Vector3 foot, Vector3 eye)
        {
            Vector3 up = RadialGravity.Up(foot, planet.transform.position), away = Vector3.ProjectOnPlane(foot - eye, up);
            return away.sqrMagnitude > .01f ? away.normalized : Vector3.ProjectOnPlane(view.transform.forward, up).normalized;
        }

        /// <summary>Where a view ray touches a plant: the point of the ray nearest to its stem.</summary>
        private Vector3 PlantPoint(in PlantInfo plant, Vector3 eye, Vector3 forward, float reach)
        {
            Vector3 foot = planet.transform.TransformPoint(plant.Position), stem = planet.transform.TransformDirection(plant.Up);
            Vector3 between = foot - eye;
            float slant = Vector3.Dot(forward, stem), square = 1 - slant * slant;
            float along = square < .01f ? Vector3.Dot(between, forward)
                : (Vector3.Dot(between, forward) - Vector3.Dot(between, stem) * slant) / square;
            return eye + forward * Mathf.Clamp(along - plant.Radius, .4f, Mathf.Max(.5f, reach));
        }
    }
}
