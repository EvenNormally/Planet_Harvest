using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using PlanetHarvest.Voxel;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The orbital hub: a walkable station circling the planet (one orbit in four minutes, 150 m from the centre, so
    /// the whole 48 m planet fills the panorama). It carries the second teleporter pad, the upgrade bank, a
    /// hologram of the live planet with a status board, and two crew members who cheer when a contract is done.
    /// The station's own up axis is the orbit normal; its -Z side always faces the planet.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class SpaceStationHub : MonoBehaviour
    {
        public const float OrbitSeconds = 240, DeckRadius = 7.9f;
        /// <summary>Orbit height above the mean surface (prototype: 150 m from the centre of the 48-m planet = 102 m).</summary>
        public const float OrbitAltitude = 150;
        /// <summary>Orbit radius from the planet centre: planet radius plus <see cref="OrbitAltitude"/> (270 m on the large planet).</summary>
        /// <remarks>Measured from the landing ground (the coast planet's plateau is 10 m above its radius), so the tether
        /// on the platform keeps the same clearance to the orbit as before.</remarks>
        public float OrbitRadius => (planet && planet.Earth != null ? planet.Earth.SurfaceRadius(planet.Earth.SpawnDirection) : 48) + OrbitAltitude;
        public static readonly Vector3 PadLocal = new Vector3(0, 0, -5), BankLocal = new Vector3(0, 0, 5);
        /// <summary>The two arcade machines aboard (station-local), each facing the open deck.</summary>
        public static readonly Vector3 ScrapballLocal = new Vector3(-5.2f, 0, -2.4f), CargoSorterLocal = new Vector3(5.2f, 0, -3.2f);
        public const float MinigameReach = 2.6f;
        private VoxelPlanet planet;
        private EarthFreight freight;
        private Rigidbody body;
        private Vector3 axisA, axisB, normal;
        private Material finish;
        private Transform ring, harvester, saucerRing;
        private TextMeshPro board, bankScreen, scrapballSign, sorterSign;
        private int signLanguage = -1, signKeys = -1;
        private Animator[] crew = new Animator[0];
        private int cheeredContracts = -1;
        private int seenArrivals = -1;
        private string news = string.Empty;
        private float newsUntil, nextBoard;
        private string shownBoard;
        public StationGravity Gravity { get; private set; }
        public TeleportPad Pad { get; private set; }
        public UpgradeBank Bank { get; private set; }
        public StationHologram Hologram { get; private set; }
        /// <summary>Orbit position 0..1. The host advances it; a guest follows the host's value.</summary>
        public float Phase { get; private set; } = .08f;
        public bool Replica { get; set; }
        /// <summary>Raised when the shot of a stage reaches the orbit dock (station shows and plays it).</summary>
        public event System.Action<MaterialId> CargoArrived;

        public void Initialize(VoxelPlanet moon, Vector3 baseUp, ModelLibrary models, EarthFreight wallet)
        {
            planet = moon;
            freight = wallet;
            finish = FieldProps.Finish();
            // Orbit plane through the landing base: the station passes 100 m above it once per orbit.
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

        /// <summary>True if a station-local position is close enough to buy at the bank (host check for guests).</summary>
        public static bool NearBank(Vector3 local) => (local - BankLocal - Vector3.up).sqrMagnitude < UpgradeBank.ReachSquared;

        /// <summary>True if a station-local position stands on the station's teleporter pad.</summary>
        public static bool OnPad(Vector3 local)
        {
            Vector3 d = local - PadLocal;
            return d.y > -.6f && d.y < 2.6f && new Vector2(d.x, d.z).sqrMagnitude < TeleportPad.Radius * TeleportPad.Radius;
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
            var model = models ? models.Spawn(GameModel.SpaceStation, transform, finish) : null;
            if (model) ModelLibrary.ApplyFollows(model, ("TeleporterRing", "Teleporter"), ("Hologramm", "Upgradebank"),
                ("Statusleuchte", "Upgradebank"));
            else FieldProps.Part(transform, "Deck", PrimitiveType.Cylinder, Vector3.down * .2f, new Vector3(16, .2f, 16),
                new Color(.93f, .8f, .62f), finish);
            ring = ModelLibrary.Find(model, "Ring");
            Colliders();
            var padRoot = new GameObject("Teleporter (Station)").transform;
            padRoot.SetParent(transform, false);
            padRoot.localPosition = PadLocal;
            Pad = padRoot.gameObject.AddComponent<TeleportPad>();
            var builtIn = ModelLibrary.Find(model, "Teleporter");
            Pad.Assemble(CrewLocation.Station, models, finish, builtIn ? model : null);
            var bankRoot = new GameObject("Upgrade-Bank").transform;
            bankRoot.SetParent(transform, false);
            bankRoot.localPosition = BankLocal;
            bankRoot.gameObject.AddComponent<BoxCollider>();
            Bank = bankRoot.gameObject.AddComponent<UpgradeBank>();
            Bank.Bind(model);
            if (!model) FieldProps.Part(bankRoot, "Bank", PrimitiveType.Cube, new Vector3(0, .6f, .2f), new Vector3(3.2f, 1.2f, 1),
                new Color(.13f, .6f, .62f), finish);
            var globe = new GameObject("Planet-Hologramm").transform;
            globe.SetParent(transform, false);
            globe.localPosition = new Vector3(0, 2.05f, 0);
            Hologram = globe.gameObject.AddComponent<StationHologram>();
            Hologram.Initialize(planet.Data);
            board = Text("Statusanzeige", new Vector3(0, 3.25f, 0), .85f, new Vector2(3.4f, 1.2f));
            bankScreen = Text("Bankanzeige", new Vector3(0, 2.1f, 5.5f), 1.25f, new Vector2(2.6f, 1.2f));
            SpawnCrew(models);
            SpawnHarvester(models);
            scrapballSign = Arcade("Minispiel:Schrottball", ScrapballLocal, new Color(.98f, .6f, .16f));
            sorterSign = Arcade("Minispiel:Frachtsortierer", CargoSorterLocal, new Color(.38f, .84f, .68f));
            RefreshSigns();
        }

        /// <summary>Signs of the bank and the arcade machines: written again when the language or the key changed.</summary>
        private void RefreshSigns()
        {
            if (signLanguage == UI.Localization.Revision && signKeys == UI.InputHints.Revision) return;
            signLanguage = UI.Localization.Revision;
            signKeys = UI.InputHints.Revision;
            string key = UI.InputHints.Key("Player/Interact");
            if (bankScreen) bankScreen.text = UI.Localization.Format("station.bankSign", key);
            if (scrapballSign) scrapballSign.text = UI.Localization.Format("station.scrapballSign", key);
            if (sorterSign) sorterSign.text = UI.Localization.Format("station.sorterSign", key);
        }

        /// <summary>A simple cabinet with a sign; its forward points to the deck centre.</summary>
        private TextMeshPro Arcade(string name, Vector3 local, Color colour)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            root.localPosition = local;
            root.localRotation = Quaternion.LookRotation(new Vector3(-local.x, 0, -local.z).normalized, Vector3.up);
            var box = root.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * .8f;
            box.size = new Vector3(1.1f, 1.6f, .7f);
            FieldProps.Part(root, "Gehäuse", PrimitiveType.Cube, Vector3.up * .7f, new Vector3(1, 1.4f, .6f), colour, finish);
            FieldProps.Part(root, "Bildschirm", PrimitiveType.Cube, new Vector3(0, 1.25f, .31f), new Vector3(.8f, .45f, .04f),
                new Color(.1f, .14f, .26f), finish);
            var sign = new GameObject("Schild").AddComponent<TextMeshPro>();
            sign.transform.SetParent(root, false);
            sign.transform.localPosition = new Vector3(0, 1.95f, .1f);
            sign.transform.localRotation = Quaternion.Euler(0, 180, 0);
            sign.rectTransform.sizeDelta = new Vector2(2.2f, .7f);
            sign.fontSize = 1.4f;
            sign.alignment = TextAlignmentOptions.Center;
            sign.color = new Color(.85f, 1f, .95f);
            return sign;
        }

        /// <summary>The arcade machine within reach of a station-local position: 1 scrapball, 2 cargo sorter, 0 none.</summary>
        public static int ArcadeAt(Vector3 local)
        {
            local.y = 0;
            if ((local - ScrapballLocal).sqrMagnitude < MinigameReach * MinigameReach) return 1;
            return (local - CargoSorterLocal).sqrMagnitude < MinigameReach * MinigameReach ? 2 : 0;
        }

        private TextMeshPro Text(string label, Vector3 local, float size, Vector2 box)
        {
            var text = new GameObject(label).AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.transform.localPosition = local;
            text.rectTransform.sizeDelta = box;
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(.85f, 1f, .95f);
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        private void Colliders()
        {
            var floor = new GameObject("Deck-Kollision").AddComponent<BoxCollider>();
            floor.transform.SetParent(transform, false);
            floor.center = new Vector3(0, -.25f, 0);
            floor.size = new Vector3(DeckRadius * 2 + .6f, .5f, DeckRadius * 2 + .6f);
            // The parapet is 1 m high; invisible walls up to 3.2 m keep a jumping player aboard.
            for (int i = 0; i < 24; i++)
            {
                var wall = new GameObject("Brüstung").AddComponent<BoxCollider>();
                wall.transform.SetParent(transform, false);
                wall.transform.localRotation = Quaternion.Euler(0, i * 15, 0);
                wall.transform.localPosition = wall.transform.localRotation * new Vector3(0, 1.6f, DeckRadius - .1f);
                wall.size = new Vector3(2.2f, 3.2f, .4f);
            }
            var pedestal = new GameObject("Globussockel").AddComponent<BoxCollider>();
            pedestal.transform.SetParent(transform, false);
            pedestal.center = new Vector3(0, .5f, 0);
            pedestal.size = new Vector3(1.5f, 1f, 1.5f);
            foreach (int side in new[] { -1, 1 })
            {
                var bench = new GameObject("Bank-Sitz").AddComponent<BoxCollider>();
                bench.transform.SetParent(transform, false);
                bench.transform.localPosition = new Vector3(side * 5.2f, .27f, 1.5f);
                bench.transform.localRotation = Quaternion.Euler(0, side * 20, 0);
                bench.size = new Vector3(.7f, .55f, 2.2f);
            }
        }

        private void SpawnCrew(ModelLibrary models)
        {
            var controller = models ? models.CrewController : null;
            var spots = new[] { new Vector3(-4.4f, 1.1f, 3.2f), new Vector3(4.6f, 1.1f, -1.2f) };
            var list = new System.Collections.Generic.List<Animator>();
            for (int i = 0; i < spots.Length; i++)
            {
                var alien = models ? models.Spawn(GameModel.AlienCrew, transform, finish) : null;
                if (!alien) continue;
                alien.name = "Stationscrew";
                alien.localPosition = spots[i];
                alien.localRotation = Quaternion.LookRotation(new Vector3(-spots[i].x, 0, -spots[i].z), Vector3.up);
                var animator = alien.GetComponent<Animator>();
                if (!animator) animator = alien.gameObject.AddComponent<Animator>();
                if (controller) animator.runtimeAnimatorController = controller;
                list.Add(animator);
            }
            crew = list.ToArray();
        }

        /// <summary>The orbital harvester saucer hovers beside the station as a glimpse of late-game machines.</summary>
        private void SpawnHarvester(ModelLibrary models)
        {
            harvester = models ? models.Spawn(GameModel.OrbitalHarvester, transform, finish) : null;
            if (!harvester) return;
            harvester.name = "Orbital-Ernter (Ausblick)";
            harvester.localPosition = new Vector3(-26, -6, -6);
            harvester.localScale = Vector3.one * 1.4f;
            saucerRing = harvester.Find("Ring");
        }

        private void Update()
        {
            if (ring) ring.localRotation = Quaternion.Euler(0, Time.time * 1.5f, 0);
            if (harvester)
            {
                harvester.localPosition = new Vector3(-26, -6 + Mathf.Sin(Time.time * .5f) * .8f, -6);
                if (saucerRing) saucerRing.localRotation = Quaternion.Euler(0, Time.time * 30, 0);
            }
            // The hologram samples the whole planet again every few seconds while somebody mines: only where it can be seen.
            bool watched = Watched;
            if (Hologram && Hologram.enabled != watched) Hologram.enabled = watched;
            if (freight == null) return;
            if (cheeredContracts < 0) cheeredContracts = freight.CompletedContracts;
            if (freight.CompletedContracts > cheeredContracts)
            {
                cheeredContracts = freight.CompletedContracts;
                Cheer();
                Announce("AUFTRAG ERFÜLLT!");
            }
            // The shot of a stage reached orbit (#362): the crew is told once per arrival.
            if (seenArrivals >= 0 && freight.Arrivals > seenArrivals && freight.LastArrival.material != MaterialId.None)
            {
                Announce($"Fracht angekommen: {freight.LastArrival.volume / HarvestInventory.CubicMetre} m³");
                CargoArrived?.Invoke(freight.LastArrival.material);
            }
            seenArrivals = freight.Arrivals;
            if (Time.unscaledTime >= nextBoard && watched) RefreshBoard();
        }

        /// <summary>Metres from the camera within which hologram, board and signs are kept up to date.</summary>
        private const float ReadingDistance = 80;

        /// <summary>
        /// The camera is close enough to read the board. The orbit itself never rests: the station is seen from the ground
        /// and its deck must be there the moment somebody arrives.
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

        /// <summary>The station crew throws their arms up (Cheer clip) when a contract is fulfilled.</summary>
        public void Cheer()
        {
            foreach (var animator in crew)
                if (animator && animator.runtimeAnimatorController) animator.Play("Cheer", 0, 0);
        }

        private void RefreshBoard()
        {
            nextBoard = Time.unscaledTime + .5f;
            RefreshSigns();
            if (!board) return;
            var progress = PlanetProgress.Measure(planet.Data.InitialCount, freight, 0);
            var contract = freight.Contracts.Current;
            var text = new System.Text.StringBuilder();
            text.Append($"<b>PLANET IM ORBIT  {progress.OrbitFraction * 100:F2} %</b>\n");
            text.Append(contract == null ? "Alle Aufträge erfüllt\n"
                : $"{contract.Title} · {freight.StageProgressTotal / HarvestInventory.CubicMetre}/{contract.RequiredVolume / HarvestInventory.CubicMetre} m³\n");
            text.Append($"<color=#FFD23F>{freight.Credits} Credits</color>");
            int shown = 0;
            if (contract != null)
                foreach (var requirement in contract.Requirements)
                {
                    if (shown >= 3) break;
                    text.Append(shown == 0 ? "\n" : "  ·  ").Append(
                        $"{requirement.Material.Name()} {freight.StageProgress(requirement.Material) / HarvestInventory.CubicMetre}/{requirement.CubicMetres}");
                    shown++;
                }
            if (Time.unscaledTime < newsUntil) text.Append($"\n<color=#80E5BE>{news}</color>");
            string written = text.ToString();
            if (written != shownBoard) board.text = shownBoard = written;
            var view = Camera.main;
            if (view) board.transform.rotation = Quaternion.LookRotation(board.transform.position - view.transform.position, transform.up);
        }

        private void LateUpdate()
        {
            if (!board || !Watched) return;
            var view = Camera.main;
            board.transform.rotation = Quaternion.LookRotation(board.transform.position - view.transform.position, transform.up);
        }

        private void OnDestroy()
        {
            if (finish) Destroy(finish);
        }
    }
}
