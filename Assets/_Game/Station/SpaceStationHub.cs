using System.Text;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using PlanetHarvest.Voxel;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The orbital station (ENTSCHEIDUNGEN.md #497): a white station of pressurised rooms on a long truss, circling the
    /// planet 900 m above the ground in ten minutes. That is far beyond the reach of any tree (<c>FloraRange</c>, at most
    /// 300 m), so the windows of the cupola show the whole planet and never a single plant (what they show is the
    /// stand-in of <see cref="WindowPlanet"/>, whole and nearer than the live planet). Arrival node with the teleporter, tool
    /// room (<see cref="ToolRoom"/>), upgrade room (<see cref="UpgradeBay"/>), cupola with the hologram of the live planet,
    /// quarters with the status wall and the two arcade machines. Every place comes from the model
    /// (<see cref="StationLayout"/>). The station's own up axis is the orbit normal; its -Z side always faces the planet.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SpaceStationHub : MonoBehaviour
    {
        /// <summary>One orbit. Together with <see cref="OrbitAltitude"/> the station moves as fast as the old deck did.</summary>
        public const float OrbitSeconds = 600;
        /// <summary>Orbit height above the landing ground.</summary>
        public const float OrbitAltitude = 900;
        /// <summary>Far plane of the camera aboard: the far side of the planet lies up to 1.6 km away.</summary>
        public const float FarClip = 2600;
        /// <summary>
        /// Far plane of the camera on the ground: the station on the horizon is about 1.2 km away (√((r + h)² − r²) for the
        /// coast planet, r = 340 m), plus half its truss.
        /// </summary>
        public const float GroundFarClip = 1300;
        /// <summary>Orbit radius from the planet centre, measured from the landing ground (its plateau lies above the radius).</summary>
        public float OrbitRadius => (planet && planet.Earth != null ? planet.Earth.SurfaceRadius(planet.Earth.SpawnDirection) : 48) + OrbitAltitude;

        private VoxelPlanet planet;
        private EarthFreight freight;
        private FieldEquipment equipment;
        private Vehicles.VehicleBay vehicles;
        private UpgradeLicenses licenses;
        private Rigidbody body;
        private Vector3 axisA, axisB, normal;
        private Material finish;
        private StationLayout layout;
        private TextMeshPro board;
        private readonly TextMeshPro[] deskSigns = new TextMeshPro[StationDesks.Count], roomSigns = new TextMeshPro[StationLayout.SignNames.Length];
        private readonly TextMeshPro[] arcadeSigns = new TextMeshPro[StationLayout.ArcadePlaces];
        private TextMeshPro wardrobeSign;
        private int signLanguage = -1, signKeys = -1;
        /// <summary>Numbers on the desk signs: stages or licences the crew has, and all there are.</summary>
        private readonly int[] deskHave = new int[StationDesks.Count], deskAll = new int[StationDesks.Count];
        /// <summary>A guest's last look at the stages of every thing, per desk (<see cref="FollowPurchases"/>).</summary>
        private int[][] followed;
        private float followedAt = float.NegativeInfinity;
        private Animator[] crew = new Animator[0];
        private Characters.CharacterRig[] crewRigs = new Characters.CharacterRig[0];
        private float cheerUntil;
        private int cheeredContracts = -1;
        private int seenArrivals = -1;
        private string news = string.Empty;
        private float newsUntil, nextBoard;
        private string shownBoard;
        private readonly StringBuilder text = new StringBuilder(256);

        public StationGravity Gravity { get; private set; }
        public TeleportPad Pad { get; private set; }
        public StationHologram Hologram { get; private set; }
        /// <summary>The planet as the windows show it; enabled while the camera is aboard.</summary>
        public WindowPlanet Window { get; private set; }
        /// <summary>The first look at the planet from the cupola.</summary>
        public PlanetReveal Reveal { get; private set; }
        public ToolRoom Tools { get; private set; }
        public UpgradeBay Bay { get; private set; }
        /// <summary>The places of the station; before the model is there (or without one) the stand-in.</summary>
        public StationLayout Layout => layout ??= StationLayout.Fallback();
        /// <summary>Orbit position 0..1. The host advances it; a guest follows the host's value.</summary>
        public float Phase { get; private set; } = .08f;
        public bool Replica { get; set; }
        /// <summary>Lamps of the cupola while the planet is unveiled (Station/PlanetReveal): 0 = as always, 1 = nearly dark.</summary>
        public float RevealDim { get; set; }
        /// <summary>Raised when the shot of a stage reaches the orbit dock (station shows and plays it).</summary>
        public event System.Action<MaterialId> CargoArrived;

        public void Initialize(VoxelPlanet moon, Vector3 baseUp, ModelLibrary models, EarthFreight wallet)
        {
            planet = moon;
            freight = wallet;
            finish = FieldProps.Finish();
            // Orbit plane through the landing base: the station passes above it once per orbit.
            axisA = baseUp.normalized;
            normal = Vector3.Cross(axisA, planet.transform.right);
            if (normal.sqrMagnitude < .01f) normal = Vector3.Cross(axisA, planet.transform.forward);
            normal.Normalize();
            axisB = Vector3.Cross(normal, axisA).normalized;
            body = gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            var pose = PoseAt(Phase);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            Gravity = new StationGravity(transform);
            Gravity.Record(pose.position, pose.rotation, Time.fixedDeltaTime);
            Build(models);
        }

        /// <summary>Everybody this machine shows: the doors open for them too.</summary>
        public void BindMates(Core.ExpeditionCrew everybody) => mates = everybody;

        /// <summary>How far the door to a room is in its run (0 shut and locked … 1 open), -1 without such a door (tests).</summary>
        public float DoorRun(string room)
        {
            for (int i = 0; i < doorRun.Length; i++) if (layout.Doors[i].Room == room) return doorRun[i];
            return -1;
        }

        /// <summary>The crew member of this machine: the tool wall shows what they own.</summary>
        public void BindCrew(FieldEquipment own)
        {
            equipment = own;
            // The equipment hangs on the player's camera.
            var owner = own ? own.GetComponentInParent<EarthMining>() : null;
            if (Window) Window.Bind(owner);
            if (Reveal) Reveal.Bind(owner);
            nextBoard = 0;
        }

        /// <summary>What the crew shares: the desks of vehicles, machines and beam show its stages and licences.</summary>
        public void BindStock(Vehicles.VehicleBay crewVehicles, UpgradeLicenses crewLicenses)
        {
            vehicles = crewVehicles;
            licenses = crewLicenses;
            nextBoard = 0;
        }

        /// <summary>World pose of the station at an orbit phase.</summary>
        public Pose PoseAt(float phase)
        {
            float angle = phase * Mathf.PI * 2;
            Vector3 outward = Mathf.Cos(angle) * axisA + Mathf.Sin(angle) * axisB;
            return new Pose(planet.transform.position + outward * OrbitRadius, Quaternion.LookRotation(outward, normal));
        }

        /// <summary>Guest side: adopt the host's orbit phase (small differences are blended, big ones snap).</summary>
        public void FollowPhase(float hostPhase)
        {
            float delta = Mathf.Repeat(hostPhase - Phase + .5f, 1) - .5f;
            Phase = Mathf.Abs(delta) > .01f ? Mathf.Repeat(hostPhase, 1) : Mathf.Repeat(Phase + delta * .2f, 1);
        }

        /// <summary>Restores a saved phase (host).</summary>
        public void SetPhase(float phase)
        {
            Phase = Mathf.Repeat(float.IsNaN(phase) ? 0 : phase, 1);
            Snap();
        }

        /// <summary>Moves the station to its current phase at once (load, join) without a carry velocity.</summary>
        public void Snap()
        {
            var pose = PoseAt(Phase);
            transform.SetPositionAndRotation(pose.position, pose.rotation);
            if (body) { body.position = pose.position; body.rotation = pose.rotation; }
            Gravity?.Record(pose.position, pose.rotation, Time.fixedDeltaTime);
            Gravity?.Record(pose.position, pose.rotation, Time.fixedDeltaTime);
            Physics.SyncTransforms();
        }

        public Vector3 ToWorld(Vector3 local) => transform.TransformPoint(local);
        public Vector3 ToLocal(Vector3 world) => transform.InverseTransformPoint(world);
        public Quaternion ToWorld(Quaternion local) => transform.rotation * local;
        public Quaternion ToLocal(Quaternion world) => Quaternion.Inverse(transform.rotation) * world;

        /// <summary>
        /// True if a station-local position is close enough to buy at <paramref name="desk"/> (solo, host and the host check
        /// for guests): the tool wall for <see cref="StationDesk.Tools"/>, else the desk of the upgrade room.
        /// </summary>
        public bool NearDesk(StationDesk desk, Vector3 stationLocal) => Layout.NearDesk(desk, stationLocal);

        /// <summary>
        /// World pose of a crew member who stands in front of <paramref name="desk"/> and looks at it (the tool wall: at the
        /// mount <paramref name="place"/>). Centre of the body; for tests, screenshots and the developer mode.
        /// </summary>
        public Pose StandPose(StationDesk desk, int place = 0)
        {
            Vector3 local = Layout.StandAt(desk, place);
            Vector3 target = desk == StationDesk.Tools ? Layout.Tools[Mathf.Clamp(place, 0, StationLayout.ToolPlaces - 1)].position
                : Layout.Desks[Mathf.Clamp((int)desk, 1, StationDesks.Count - 1)].position;
            Vector3 look = target - local;
            look.y = 0;
            return new Pose(ToWorld(local), ToWorld(Quaternion.LookRotation(look.sqrMagnitude > 1e-6f ? look.normalized : Vector3.forward, Vector3.up)));
        }

        /// <summary>True if a station-local position stands on the station's teleporter pad.</summary>
        public bool OnPad(Vector3 stationLocal) => Layout.OnPad(stationLocal);

        /// <summary>The arcade machine within reach of a station-local position: 1 scrapball, 2 cargo sorter, 0 none.</summary>
        public int ArcadeAt(Vector3 stationLocal) => Layout.ArcadeAt(stationLocal);

        private StationShutters shutters;

        /// <summary>True when the cupola can be shut: with the shutters of the model, or with plain plates before its panes.</summary>
        public bool HasShutters => shutters != null;

        /// <summary>
        /// Moves the shutters of the cupola: 0 = shut, 1 = open (the rest of the model). They open one after another as
        /// <paramref name="open"/> grows (<see cref="StationShutterRules"/>). Only a picture and silent: whoever opens them plays
        /// the motor. Cheap to call every frame.
        /// </summary>
        public void SetShutters(float open)
        {
            shutterOpen = open;
            shutters?.Set(open);
        }

        /// <summary>
        /// What the crew set at the switch of the cupola (#636). The host decides and tells its guests with every state; it
        /// is never saved: a loaded world begins with an open cupola.
        /// </summary>
        public bool ShuttersShut { get; private set; }
        /// <summary>The switch does nothing right now: the shutters are on their way, or the first look at the planet holds them.</summary>
        public bool ShuttersBusy => (Reveal && Reveal.HoldsShutters) || shutterOpen != ShutterGoal;
        /// <summary>How far the cupola is open as seen here (0 shut … 1 open).</summary>
        public float ShutterOpen => shutterOpen;
        private float ShutterGoal => ShuttersShut ? 0 : 1;
        private float shutterOpen = 1, shutterHeard = 1, leverDown;

        /// <summary>True if a look from a world position meets the switch of the shutters.</summary>
        public bool LooksAtSwitch(Vector3 eye, Vector3 along) =>
            HasShutters && Layout.LooksAtSwitch(ToLocal(eye), transform.InverseTransformDirection(along));

        /// <summary>Shuts or opens the cupola for the crew; <paramref name="now"/> = without the way and its sound (loaded, joined).</summary>
        public void ShutCupola(bool shut, bool now = false)
        {
            ShuttersShut = shut && HasShutters;
            if (now && !(Reveal && Reveal.HoldsShutters)) RestShutters();
        }

        /// <summary>The shutters stand where the crew wants them, at once and silent.</summary>
        internal void RestShutters()
        {
            SetShutters(ShutterGoal);
            shutterHeard = ShutterGoal;
        }

        /// <summary>One frame of the shutters towards what the crew set, and of the lever of their switch.</summary>
        private void StepShutters(bool watched)
        {
            if (shutters == null) return;
            bool held = Reveal && Reveal.HoldsShutters;
            float down = ShuttersShut || (held && Reveal.Waiting) ? 1 : 0;
            if (leverDown != down && layout.SwitchLever)
            {
                leverDown = watched ? Mathf.MoveTowards(leverDown, down, Time.deltaTime / StationShutterRules.LeverSeconds) : down;
                layout.SwitchLever.localRotation = Quaternion.AngleAxis(StationShutterRules.LeverThrow * Mathf.SmoothStep(0, 1, leverDown), Vector3.right);
            }
            if (held || shutterOpen == ShutterGoal) return;
            if (!watched) { RestShutters(); return; }
            if (shutterHeard != ShutterGoal)
            {
                shutterHeard = ShutterGoal;
                Audio.CarriedSound.Play(Audio.SoundId.StationShutter, ToWorld(layout.Windows[0].position));
            }
            SetShutters(UiMotion.Reduced ? ShutterGoal : Mathf.MoveTowards(shutterOpen, ShutterGoal, Time.deltaTime / StationShutterRules.Seconds));
        }

        /// <summary>
        /// Shows the purchase at <paramref name="desk"/>; <paramref name="level"/> = the stage that was bought (0 = a new
        /// thing), <paramref name="subject"/> = which thing (<see cref="UpgradeBay.Subjects"/>: tool, vehicle, upgrade line,
        /// beam tier; -1 = unknown). The upgrade room fits it with its arms; at the tool wall the bar of the mount swings open.
        /// </summary>
        public void PlayUpgrade(StationDesk desk, int level, int subject = -1)
        {
            if (desk == StationDesk.Tools) RefreshTools();
            else if (Bay) Bay.Play(desk, level, subject);
            nextBoard = 0;
        }

        private void FixedUpdate()
        {
            if (!Replica) Phase = Mathf.Repeat(Phase + Time.fixedDeltaTime / OrbitSeconds, 1);
            var pose = PoseAt(Phase);
            body.MovePosition(pose.position);
            body.MoveRotation(pose.rotation);
            Gravity.Record(pose.position, pose.rotation, Time.fixedDeltaTime);
        }

        private void Build(ModelLibrary models)
        {
            var model = models ? models.Spawn(GameModel.OrbitalStation, transform, finish, true) : null;
            layout = StationLayout.Read(model);
            bool standIn = layout == null;
            if (!standIn) LightRooms(model);
            else
            {
                // No model, or a file without the places of the contract: the stand-in, on a plain floor.
                if (model) Destroy(model.gameObject);
                layout = StationLayout.Fallback();
                StandIn();
            }
            var padRoot = new GameObject("Teleporter (Station)").transform;
            padRoot.SetParent(transform, false);
            padRoot.SetLocalPositionAndRotation(layout.Pad.position, Quaternion.identity);
            Pad = padRoot.gameObject.AddComponent<TeleportPad>();
            Pad.Assemble(CrewLocation.Station, layout, models, finish);
            shutters = StationShutters.Create(layout, transform, finish);
            doorRun = new float[layout.Doors.Length];
            doorWanted = new float[layout.Doors.Length];
            doorComing = new float[layout.Doors.Length];
            doorLast = new float[layout.Doors.Length];
            doorPace = new float[layout.Doors.Length];
            doorSounds = new bool[layout.Doors.Length];
            doorSign = new int[layout.Doors.Length];
            for (int i = 0; i < doorWanted.Length; i++) doorWanted[i] = doorSign[i] = -1;
            CargoArrived += _ => cargoAt = Time.time;

            var rooms = new GameObject("Werkzeugraum").transform;
            rooms.SetParent(transform, false);
            Tools = rooms.gameObject.AddComponent<ToolRoom>();
            Tools.Build(transform, layout, models, finish);
            var bay = new GameObject("Ausbauraum").transform;
            bay.SetParent(transform, false);
            Bay = bay.gameObject.AddComponent<UpgradeBay>();
            Bay.Build(transform, layout, finish, models);
            for (int i = 1; i < StationDesks.Count; i++)
            {
                var desk = (StationDesk)i;
                var pose = layout.Desks[i];
                // Encloses the desk (its solid box ends 16 cm before the anchor) up to the wall behind it: the interaction
                // ray meets the spot first, whether the look goes over the desk or down on it.
                StationSpot.Create(transform, "Pult " + desk, desk, -1, pose, new Vector3(0, .1f, -.22f), new Vector3(1.8f, 2.2f, .92f));
                // On the wall above the desk's own screen, facing the room like the desk.
                var sign = WorldLabel.CreateFixed(transform, "Pultschild " + desk, pose.position + pose.rotation * new Vector3(0, 1.38f, -.2f), pose.rotation, 1.5f, 1.15f);
                WorldLabel.Accent(sign, i >= (int)StationDesk.Machines ? UiKit.Orange : UiKit.Mint);
                deskSigns[i] = sign;
            }

            var globe = new GameObject("Planet-Hologramm").transform;
            globe.SetParent(transform, false);
            globe.localPosition = layout.Holo.position + Vector3.up * (StationHologram.GlobeRadius + StationHologram.Hover);
            Hologram = globe.gameObject.AddComponent<StationHologram>();
            Hologram.Initialize(planet.Data);
            var window = new GameObject("Fensterplanet").transform;
            window.SetParent(transform, false);
            Window = window.gameObject.AddComponent<WindowPlanet>();
            Window.Initialize(planet);
            Reveal = window.gameObject.AddComponent<PlanetReveal>();
            Reveal.Initialize(this);
            // Screen of the status wall (2.5 × 1.18 m) and the dark plates over the doors (1.7 × .22 m) of the model.
            board = Wall("Statusanzeige", layout.Status, .8f, new Vector2(2.3f, 1.02f));
            for (int i = 0; i < roomSigns.Length; i++) roomSigns[i] = Wall("Raumschild " + i, layout.Signs[i], 1.5f, new Vector2(1.58f, .19f));
            SpawnCrew(models);
            arcadeSigns[0] = Arcade("Minispiel:Schrottball", layout.Arcades[0], new Color(.98f, .6f, .16f), standIn);
            arcadeSigns[1] = Arcade("Minispiel:Frachtsortierer", layout.Arcades[1], new Color(.38f, .84f, .68f), standIn);
            wardrobeSign = Wardrobe(layout.Wardrobe);
            RefreshSigns();
            RefreshTools();
        }

        /// <summary>
        /// The station has a finish of its own (<c>Resources/FieldFinishStation.shader</c>): the surface textures of
        /// <see cref="StationTextures"/>, light wear and ink lines. The inside (rooms, arms, mounts; all detail stages) is lit
        /// by the lamps of the rooms, which go by place (<see cref="RoomLight"/>): what else stands in a room keeps its own
        /// finish and is lit the same. The hull keeps the sun. Lamps and screens inside get a glow of the station's own, so
        /// its screens can run, without ink lines; the shared finish and glow stay untouched.
        /// </summary>
        private void LightRooms(Transform model)
        {
            roomFinish = Surface(finish, finish.name + " (Raumlicht)", RoomKeyword);
            hullFinish = Surface(finish, finish.name + " (Hülle)", HullKeyword);
            var glow = ModelLibrary.Glow;
            // Keeps the first word of its name: ModelLibrary.IsGlow knows glow materials by it.
            stationGlow = Surface(glow, "FieldGlow (Station)", RoomKeyword);
            stationGlow.SetShaderPassEnabled("PHInkMask", false);
            roomLight = new RoomLight(layout, roomFinish, hullFinish);
            var slots = new System.Collections.Generic.List<Material>(4);
            foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                bool inside = Inside(renderer.transform, model);
                renderer.GetSharedMaterials(slots);
                bool changed = false;
                for (int i = 0; i < slots.Count; i++)
                {
                    if (slots[i] == finish) slots[i] = inside ? roomFinish : hullFinish;
                    else if (inside && slots[i] == glow) slots[i] = stationGlow;
                    else continue;
                    changed = true;
                }
                if (changed) renderer.SetSharedMaterials(slots);
            }
        }

        /// <summary>Name of the shader of the station in Resources.</summary>
        public const string ShaderName = "FieldFinishStation";
        /// <summary>Keyword of <c>Resources/FieldFinishStation.shader</c> for the inside of the station.</summary>
        public const string RoomKeyword = "_PH_ROOM";
        /// <summary>Keyword of the same shader for the outside of the station: surface textures in the light of the sun.</summary>
        public const string HullKeyword = "_PH_STATION";
        private Material roomFinish, hullFinish, stationGlow;
        private RoomLight roomLight;

        /// <summary>A copy of a finish for the station: its shader, keyword and the texture array on top (destroyed with the station).</summary>
        private static Material Surface(Material source, string name, string keyword)
        {
            var copy = new Material(source) { name = name, enableInstancing = source.enableInstancing, shader = Resources.Load<Shader>(ShaderName) };
            copy.EnableKeyword(keyword);
            StationTextures.Apply(copy);
            return copy;
        }

        /// <summary>Inside is every part of the model but the ones the contract names as the outside (hull, truss, wings).</summary>
        private static bool Inside(Transform part, Transform model)
        {
            while (part.parent && part.parent != model) part = part.parent;
            return !StationLayout.IsOutside(part.name);
        }

        /// <summary>Floor and deck of the stand-in (no station model): enough to stand, walk and test every rule.</summary>
        private void StandIn()
        {
            var floor = new GameObject("Deck-Kollision").AddComponent<BoxCollider>();
            floor.transform.SetParent(transform, false);
            floor.center = new Vector3(0, -.25f, 16);
            floor.size = new Vector3(24, .5f, 64);
            FieldProps.Part(transform, "Deck", PrimitiveType.Cube, new Vector3(0, -.25f, 16), new Vector3(24, .5f, 64), new Color(.92f, .93f, .95f), finish);
        }

        /// <summary>Signs of the desks, rooms and arcade machines: written again when the language or the key changed.</summary>
        private void RefreshSigns()
        {
            bool retell = signLanguage != Localization.Revision || signKeys != InputHints.Revision;
            signLanguage = Localization.Revision;
            signKeys = InputHints.Revision;
            string key = null;
            for (int i = 1; i < deskSigns.Length; i++)
            {
                CountDesk((StationDesk)i, out int have, out int all);
                if (!deskSigns[i] || (!retell && have == deskHave[i] && all == deskAll[i])) continue;
                deskHave[i] = have;
                deskAll[i] = all;
                key ??= InputHints.Key("Player/Interact");
                WorldLabel.Write(deskSigns[i], Localization.Format("station.deskSign",
                    Localization.Text(StationDesks.NameKey((StationDesk)i)).ToUpperInvariant(), key,
                    all > 0 ? Localization.Format(DeskStockKeys[i], have, all) : Localization.Text("station.desk.none")));
            }
            if (!retell) return;
            key ??= InputHints.Key("Player/Interact");
            for (int i = 0; i < roomSigns.Length; i++)
                if (roomSigns[i]) roomSigns[i].text = Localization.Text(StationLayout.SignNames[i].key);
            if (arcadeSigns[0]) WorldLabel.Write(arcadeSigns[0], Localization.Format("station.scrapballSign", key));
            if (arcadeSigns[1]) WorldLabel.Write(arcadeSigns[1], Localization.Format("station.sorterSign", key));
            if (wardrobeSign) WorldLabel.Write(wardrobeSign, Localization.Format("station.wardrobeSign", key));
        }

        /// <summary>Second line of the desk signs, by <see cref="StationDesk"/>.</summary>
        private static readonly string[] DeskStockKeys =
        {
            null, "station.desk.toolStages", "station.desk.pack", "station.desk.vehicles", "station.desk.machines", "station.desk.beam"
        };

        /// <summary>
        /// What is bought at a desk and how much there is to buy: stages of the owned tools and vehicles, sizes of the
        /// backpack, licences of all lines. Tools and backpack are those of the crew member of this machine.
        /// </summary>
        private void CountDesk(StationDesk desk, out int have, out int all)
        {
            have = all = 0;
            for (int i = 0; i < ThingsAt(desk); i++)
            {
                int level = LevelAt(desk, i, out int highest);
                if (level < 0) continue;
                have += level;
                all += highest;
            }
        }

        /// <summary>Things whose stages a desk counts (<see cref="UpgradeBay.Subjects"/>; the beam tiers are one thing).</summary>
        private static int ThingsAt(StationDesk desk) => desk == StationDesk.Beam ? 1 : UpgradeBay.Subjects(desk);

        /// <summary>Stage of a thing of a desk and its highest one; -1 for a thing the crew does not have or that is no part of the desk.</summary>
        private int LevelAt(StationDesk desk, int index, out int highest)
        {
            highest = 0;
            switch (desk)
            {
                case StationDesk.ToolStages:
                    if (!equipment || !equipment.Tools.Owns((MiningTool)index)) return -1;
                    highest = MiningTools.MaxLevel((MiningTool)index);
                    return equipment.Tools.Level((MiningTool)index);
                case StationDesk.Pack:
                    if (!equipment || equipment.Upgrades == null) return -1;
                    highest = equipment.Upgrades.Catalog.MaxLevel(UpgradeAxis.Capacity);
                    return equipment.Upgrades.Level(UpgradeAxis.Capacity);
                case StationDesk.Vehicles:
                    var kind = (Vehicles.VehicleKind)index;
                    if (!vehicles || !vehicles.Owned(kind)) return -1;
                    highest = Vehicles.VehicleBay.MaxLevelOf(kind);
                    return vehicles.Level(kind);
                case StationDesk.Machines:
                case StationDesk.Beam:
                    string line = desk == StationDesk.Beam ? UpgradeLicenses.BeamLine : Buildings.BuildingCatalog.UpgradeLines[index];
                    if (licenses == null || StationDesks.ForLicence(line) != desk) return -1;
                    highest = UpgradeLicenses.Highest(line);
                    return licenses.Level(line);
                default:
                    return -1;
            }
        }

        /// <summary>
        /// A guest aboard sees a purchase of the crew by its result: exactly one thing went up exactly one stage since the
        /// last look half a second ago. More at once is a state that was loaded, not a purchase; after a pause (away from
        /// the station) the first look only takes note. The host shows its purchases itself, nothing extra is sent (#499).
        /// </summary>
        private void FollowPurchases()
        {
            if (!Replica) { followed = null; return; }
            bool known = followed != null && Time.unscaledTime - followedAt < 2;
            followedAt = Time.unscaledTime;
            if (followed == null)
            {
                followed = new int[StationDesks.Count][];
                for (int i = 1; i < followed.Length; i++) followed[i] = new int[ThingsAt((StationDesk)i)];
            }
            int changes = 0, bought = 0, thing = -1;
            var at = StationDesk.Tools;
            for (int i = 1; i < followed.Length; i++)
                for (int k = 0; k < followed[i].Length; k++)
                {
                    int level = LevelAt((StationDesk)i, k, out _), before = followed[i][k];
                    if (level == before) continue;
                    followed[i][k] = level;
                    // A thing that is new to the crew comes from the tool wall or the workshop.
                    if (before < 0) continue;
                    changes += level == before + 1 ? 1 : 2;
                    at = (StationDesk)i;
                    bought = level;
                    thing = at == StationDesk.Beam ? level : k;
                }
            if (known && changes == 1) PlayUpgrade(at, bought, thing);
        }

        /// <summary>The tool wall follows what the crew member of this machine owns and what the stages have opened.</summary>
        private void RefreshTools()
        {
            if (Tools) Tools.Refresh(equipment ? equipment.Tools : null, freight);
        }

        /// <summary>A cabinet with a sign at a place on the floor; its screen looks into the room.</summary>
        /// <summary>
        /// The place of a minigame: the cabinet and its collider are part of the model (ST_In_Quarters at ST_Arcade_NN);
        /// only the <paramref name="standIn"/> without a model gets a plain box.
        /// </summary>
        private TextMeshPro Arcade(string name, Pose place, Color colour, bool standIn)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            root.SetLocalPositionAndRotation(place.position, place.rotation);
            if (standIn)
            {
                var box = root.gameObject.AddComponent<BoxCollider>();
                box.center = Vector3.up * .8f;
                box.size = new Vector3(1.1f, 1.6f, .7f);
                FieldProps.Part(root, "Gehäuse", PrimitiveType.Cube, Vector3.up * .7f, new Vector3(1, 1.4f, .6f), colour, finish);
                FieldProps.Part(root, "Bildschirm", PrimitiveType.Cube, new Vector3(0, 1.25f, .31f), new Vector3(.8f, .45f, .04f),
                    new Color(.1f, .14f, .26f), finish);
            }
            // Above the cabinet, flat to the room; narrower than the 1.6 m between the two machines.
            var sign = WorldLabel.CreateFixed(root, "Schild", new Vector3(0, 2.02f, .1f), Quaternion.identity, 1.15f, .75f);
            WorldLabel.Accent(sign, colour);
            return sign;
        }

        /// <summary>Sign over the mirror of the wardrobe; the wardrobe itself is part of the model (ST_In_Quarters at ST_Wardrobe).</summary>
        private TextMeshPro Wardrobe(Pose place)
        {
            var root = new GameObject("Kleiderspind").transform;
            root.SetParent(transform, false);
            root.SetLocalPositionAndRotation(place.position, place.rotation);
            var sign = WorldLabel.CreateFixed(root, "Schild", new Vector3(0, 2.2f, .1f), Quaternion.identity, 1.15f, .75f);
            WorldLabel.Accent(sign, new Color(.98f, .6f, .16f));
            return sign;
        }

        /// <summary>Lettering on a wall: read from the side its place looks to.</summary>
        private TextMeshPro Wall(string label, Pose place, float size, Vector2 box)
        {
            var sign = new GameObject(label).AddComponent<TextMeshPro>();
            sign.transform.SetParent(transform, false);
            // A text is read against its own +z: turn it round, a finger's width in front of the wall.
            sign.transform.SetLocalPositionAndRotation(place.position + place.rotation * Vector3.forward * .02f, place.rotation * Quaternion.Euler(0, 180, 0));
            sign.rectTransform.sizeDelta = box;
            sign.font = UiKit.Font;
            // Never larger than its plate: long names of a room shrink instead of running over the edge.
            sign.enableAutoSizing = true;
            sign.fontSizeMax = size;
            sign.fontSizeMin = size * .4f;
            sign.alignment = TextAlignmentOptions.Center;
            // The plates and screens of the station are dark: light type, like every screen of the game.
            sign.color = UiKit.Paper;
            sign.textWrappingMode = TextWrappingModes.Normal;
            return sign;
        }

        /// <summary>
        /// Two crew members of the station: people in the suits of the playable characters, standing at their places. Without
        /// the character kit the old crew figure stands in.
        /// </summary>
        private void SpawnCrew(ModelLibrary models)
        {
            var animators = new System.Collections.Generic.List<Animator>();
            var rigs = new System.Collections.Generic.List<Characters.CharacterRig>();
            for (int i = 0; i < StationLayout.CrewPlaces; i++)
            {
                var place = layout.Crew[i];
                if (models && models.Characters)
                {
                    // Characters 2 and 3: the two the title show does not put in front.
                    int character = Mathf.Min(2 + i, Characters.CharacterLook.CharacterCount - 1);
                    var avatar = Characters.CharacterAvatar.Create("Stationscrew", models, Characters.CharacterLook.Default(character), finish, transform, false);
                    avatar.transform.SetLocalPositionAndRotation(place.position, place.rotation);
                    if (avatar.Rig && avatar.Rig.Animator)
                    {
                        avatar.Rig.Animator.Update(i * .7f);
                        avatar.Rig.PlantFeet(true, true);
                        rigs.Add(avatar.Rig);
                        continue;
                    }
                    Destroy(avatar.gameObject);
                }
                var figure = models ? models.Spawn(GameModel.AlienCrew, transform, finish) : null;
                if (!figure) continue;
                figure.name = "Stationscrew";
                figure.SetLocalPositionAndRotation(place.position + Vector3.up * Characters.CharacterAvatar.CentreHeight, place.rotation);
                var animator = figure.GetComponent<Animator>();
                if (!animator) animator = figure.gameObject.AddComponent<Animator>();
                if (models.CrewController) animator.runtimeAnimatorController = models.CrewController;
                animators.Add(animator);
            }
            crew = animators.ToArray();
            crewRigs = rigs.ToArray();
        }

        private void Update()
        {
            bool watched = Watched;
            // The hologram samples the whole planet again every few seconds while somebody mines: only where it can be seen.
            if (Hologram && Hologram.enabled != watched) Hologram.enabled = watched;
            if (watched) Idle();
            if (cheerUntil > 0 && Time.unscaledTime >= cheerUntil)
            {
                cheerUntil = 0;
                foreach (var rig in crewRigs) if (rig) rig.SetCheer(false);
            }
            if (freight == null) return;
            if (cheeredContracts < 0) cheeredContracts = freight.CompletedContracts;
            if (freight.CompletedContracts > cheeredContracts)
            {
                cheeredContracts = freight.CompletedContracts;
                Cheer();
                Announce(Localization.Text("station.news.stage"));
            }
            // The shot of a stage reached orbit (#362): the crew is told once per arrival.
            if (seenArrivals >= 0 && freight.Arrivals > seenArrivals && freight.LastArrival.material != MaterialId.None)
            {
                Announce(Localization.Format("station.news.cargo", freight.LastArrival.volume / HarvestInventory.CubicMetre));
                CargoArrived?.Invoke(freight.LastArrival.material);
            }
            seenArrivals = freight.Arrivals;
            if (Time.unscaledTime >= nextBoard && watched) RefreshBoard();
        }

        /// <summary>
        /// The planet of the windows is switched after everything that moves the player this frame: back on the ground it
        /// would hang in the sky for one picture otherwise.
        /// </summary>
        private void LateUpdate()
        {
            bool watched = Watched;
            roomLight?.Follow(transform, watched, RevealDim);
            StepShutters(watched);
            if (!Window) return;
            bool seen = watched && !Window.Withheld;
            if (Window.enabled != seen) Window.enabled = seen;
            // Day and night on the planet below; a cutscene and the ground keep their own sun.
            if (seen) Planets.PlanetAtmosphere.SetSpaceSun(transform.rotation * WindowSunRules.Local(Reveal.SunAngle));
            else if (sunSet) Planets.PlanetAtmosphere.ClearSpaceSun();
            sunSet = seen;
        }

        /// <summary>
        /// The slow life of the station: the dish searches, the solar wings follow the sun, the ceiling fans turn, the doors
        /// open and the desks wake for whoever comes near, a shipment that arrived rises beside the hologram.
        /// </summary>
        private void Idle()
        {
            float time = Time.time;
            if (layout.Dish) layout.Dish.localRotation = Quaternion.AngleAxis(Mathf.Sin(time * .11f) * 120, Vector3.up);
            // Not while the game stands still: SmoothDamp divides by the time step.
            if (Time.deltaTime > 0) wingTurn = Mathf.SmoothDamp(wingTurn, WingTarget(time), ref wingSpeed, WingEase, WingSpeed);
            var wing = Quaternion.AngleAxis(wingTurn, Vector3.right);
            for (int i = 0; i < layout.Wings.Length; i++)
                if (layout.Wings[i]) layout.Wings[i].localRotation = wing;
            for (int i = 0; i < layout.Fans.Length; i++)
                if (layout.Fans[i])
                    layout.Fans[i].localRotation = Quaternion.AngleAxis(Mathf.Repeat(time * (150 + 35 * i), 360) * ((i & 1) == 0 ? 1 : -1), Vector3.up);
            SlideDoors();
            WakeDesks();
            ShowCargo(time - cargoAt);
        }

        /// <summary>Seconds the wings take to come round, and their highest speed (degrees per second).</summary>
        private const float WingEase = 3, WingSpeed = 8;
        private float wingTurn, wingSpeed;
        private bool sunSet;
        /// <summary>Where every door is in its run (0 shut and locked … 1 open).</summary>
        private float[] doorRun = System.Array.Empty<float>();
        /// <summary>Where every door runs to (1 open, 0 shut), -1 before the first look: a door seen for the first time stands and is silent.</summary>
        private float[] doorWanted = System.Array.Empty<float>();

        /// <summary>One angle for all wings, as the model asks for: towards the sun, without one a slow sway.</summary>
        private float WingTarget(float time)
        {
            var sun = RenderSettings.sun;
            return sun ? StationLayout.WingAngle(transform.InverseTransformDirection(-sun.transform.forward)) : Mathf.Sin(time * .05f) * 25;
        }

        /// <summary>
        /// The doors open for whoever comes near, the viewer or a crew mate aboard, and lock behind them
        /// (<see cref="StationDoorRules"/>). Only a picture: nothing of a door is solid, every machine derives it from the bodies it shows.
        /// </summary>
        private void SlideDoors()
        {
            var view = Camera.main;
            if (!view || layout.Doors.Length == 0) return;
            Vector3 eye = ToLocal(view.transform.position);
            float seconds = Time.deltaTime;
            for (int i = 0; i < layout.Doors.Length; i++)
            {
                var door = layout.Doors[i];
                float distance = Flat(eye, door.Centre);
                for (int seat = 0; mates && seat < Core.CrewRoster.MaxPlayers; seat++)
                {
                    var mate = mates.MemberAt(seat);
                    if (mate != null && mate.Avatar && mate.Location == CrewLocation.Station)
                        distance = Mathf.Min(distance, Flat(ToLocal(mate.Avatar.position), door.Centre));
                }
                bool first = doorWanted[i] < 0;
                doorComing[i] = first ? 0 : StationDoorRules.Approach(doorComing[i], doorLast[i], distance, seconds);
                doorLast[i] = distance;
                bool wanted = StationDoorRules.Wanted(distance, doorComing[i], doorWanted[i] > 0);
                float target = wanted ? 1 : 0;
                // Once it opens in a hurry it keeps the pace until it stands open.
                if (wanted) doorPace[i] = doorWanted[i] > 0 ? Mathf.Min(doorPace[i], StationDoorRules.SecondsFor(distance, doorComing[i])) : StationDoorRules.SecondsFor(distance, doorComing[i]);
                if (doorWanted[i] != target)
                {
                    doorWanted[i] = target;
                    doorSounds[i] = !first;
                    if (first)
                    {
                        doorRun[i] = target;
                        door.Pose(target);
                    }
                }
                int sign = (int)StationLifeRules.Sign(1 - doorRun[i], 1 - target);
                if (doorSign[i] != sign)
                {
                    doorSign[i] = sign;
                    Tint(door.Lamp, sign == (int)DoorSign.Moving ? (Color)UiKit.Orange : sign == (int)DoorSign.Open ? (Color)UiKit.Mint : (Color)UiKit.Paper * .35f);
                }
                if (doorRun[i] == target) continue;
                doorRun[i] = StationDoorRules.Step(doorRun[i], wanted, seconds, doorPace[i]);
                door.Pose(doorRun[i]);
                // One sound to a run, with the leaves: they start to part once the bolts are out.
                if (doorSounds[i] && (!wanted || doorRun[i] >= StationDoorRules.Unlocked))
                {
                    doorSounds[i] = false;
                    Audio.CarriedSound.Play(wanted ? Audio.SoundId.StationDoorOpen : Audio.SoundId.StationDoorClose, ToWorld(door.Centre));
                }
            }
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

        /// <summary>Speed somebody comes at each door, how far away they were the frame before, seconds of the run that opens it.</summary>
        private float[] doorComing = System.Array.Empty<float>(), doorLast = System.Array.Empty<float>(), doorPace = System.Array.Empty<float>();
        /// <summary>A run whose sound is still to come.</summary>
        private bool[] doorSounds = System.Array.Empty<bool>();
        private Core.ExpeditionCrew mates;
        private int[] doorSign = System.Array.Empty<int>();
        private readonly float[] deskGlow = new float[StationDesks.Count];
        private int deskAwake = -1;
        private bool desksLit;
        private float cargoAt = float.NegativeInfinity;
        private Transform cargoLight;
        private bool boardAccent;
        private MaterialPropertyBlock tint;
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private void Tint(Renderer[] lamps, Color colour)
        {
            tint ??= new MaterialPropertyBlock();
            foreach (var lamp in lamps)
            {
                if (!lamp) continue;
                lamp.GetPropertyBlock(tint);
                tint.SetColor(TintId, colour);
                lamp.SetPropertyBlock(tint);
            }
        }

        /// <summary>The screens of the desk the viewer steps up to come on, at the distances of its sound (<see cref="Audio.StationTone.Desk"/>).</summary>
        private void WakeDesks()
        {
            var view = Camera.main;
            if (!view) return;
            Vector3 eye = ToLocal(view.transform.position);
            int nearest = -1;
            float least = float.PositiveInfinity, awake = float.PositiveInfinity;
            for (int i = 1; i < layout.Desks.Length; i++)
            {
                float x = eye.x - layout.Desks[i].position.x, z = eye.z - layout.Desks[i].position.z, metres = Mathf.Sqrt(x * x + z * z);
                if (i == deskAwake) awake = metres;
                if (metres >= least) continue;
                least = metres;
                nearest = i;
            }
            deskAwake = Audio.StationTone.Desk(deskAwake, awake, nearest, least);
            for (int i = 1; i < deskGlow.Length; i++)
            {
                float target = i == deskAwake ? 1 : 0;
                if (desksLit && deskGlow[i] == target) continue;
                deskGlow[i] = Mathf.MoveTowards(deskGlow[i], target, Time.deltaTime / StationLifeRules.DeskWake);
                Color glow = Color.white * StationLifeRules.DeskGlow(deskGlow[i]);
                glow.a = 1;
                Tint(layout.DeskScreens[i], glow);
            }
            desksLit = true;
        }

        /// <summary>A shipment that reached the dock: a light rises round the hologram and the status board blinks.</summary>
        private void ShowCargo(float seconds)
        {
            bool blink = StationLifeRules.CargoBlink(seconds);
            if (blink != boardAccent && board)
            {
                boardAccent = blink;
                board.color = blink ? UiKit.Mint : UiKit.Paper;
            }
            bool there = seconds >= 0 && seconds < StationLifeRules.CargoSeconds;
            if (!cargoLight)
            {
                if (!there) return;
                cargoLight = FieldProps.Part(transform, "Frachtlicht", PrimitiveType.Sphere, layout.Holo.position, Vector3.zero, UiKit.Orange, ModelLibrary.Glow).transform;
            }
            if (cargoLight.gameObject.activeSelf != there) cargoLight.gameObject.SetActive(there);
            if (!there) return;
            float rise = StationLifeRules.CargoRise(seconds), angle = rise * Mathf.PI * 3;
            const float round = StationHologram.GlobeRadius * 1.3f, high = StationHologram.GlobeRadius * 2 + StationHologram.Hover;
            cargoLight.localPosition = layout.Holo.position + new Vector3(Mathf.Cos(angle) * round, rise * high, Mathf.Sin(angle) * round);
            cargoLight.localScale = Vector3.one * (.05f * StationLifeRules.CargoSize(seconds));
        }

        /// <summary>Metres from the camera within which hologram, board, signs and the outside are kept alive.</summary>
        private const float ReadingDistance = 140;

        /// <summary>
        /// The camera is aboard or close. The orbit itself never rests: the station is seen from the ground and its rooms
        /// must be there the moment somebody arrives.
        /// </summary>
        private bool Watched
        {
            get
            {
                var view = Camera.main;
                return view && (view.transform.position - transform.position).sqrMagnitude < ReadingDistance * ReadingDistance;
            }
        }

        public void Announce(string message)
        {
            news = message;
            newsUntil = Time.unscaledTime + 5;
            nextBoard = 0;
        }

        /// <summary>How often the crew cheered so far (sound).</summary>
        public int Cheers { get; private set; }

        /// <summary>The station crew throws their arms up when a stage is done (and for the great shots).</summary>
        public void Cheer()
        {
            Cheers++;
            foreach (var animator in crew)
                if (animator && animator.runtimeAnimatorController) animator.Play("Cheer", 0, 0);
            foreach (var rig in crewRigs) if (rig) rig.SetCheer(true);
            cheerUntil = Time.unscaledTime + 3;
        }

        private void RefreshBoard()
        {
            nextBoard = Time.unscaledTime + .5f;
            RefreshSigns();
            RefreshTools();
            FollowPurchases();
            if (!board || planet == null) return;
            var progress = PlanetProgress.Measure(planet.Data.InitialCount, freight, 0);
            var contract = freight.Contracts.Current;
            const long unit = HarvestInventory.CubicMetre;
            text.Clear();
            text.Append("<b>").Append(Localization.Format("station.board.title", (progress.OrbitFraction * 100).ToString("F2"))).Append("</b>\n");
            if (contract == null) text.Append(Localization.Text("station.board.done")).Append('\n');
            else text.Append(contract.Title).Append(" · ").Append(freight.StageProgressTotal / unit).Append('/').Append(contract.RequiredVolume / unit).Append(" m³\n");
            text.Append(Localization.Format("station.board.credits", freight.Credits));
            int shown = 0;
            if (contract != null)
                foreach (var requirement in contract.Requirements)
                {
                    if (shown >= 3) break;
                    text.Append(shown == 0 ? "\n" : "  ·  ").Append(requirement.Material.Name()).Append(' ')
                        .Append(freight.StageProgress(requirement.Material) / unit).Append('/').Append(requirement.CubicMetres);
                    shown++;
                }
            if (Time.unscaledTime < newsUntil) text.Append("\n<b>").Append(news).Append("</b>");
            string written = text.ToString();
            if (written != shownBoard) board.text = shownBoard = written;
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
            roomLight?.Off();
            if (roomFinish) Destroy(roomFinish);
            if (hullFinish) Destroy(hullFinish);
            if (stationGlow) Destroy(stationGlow);
        }
    }
}
