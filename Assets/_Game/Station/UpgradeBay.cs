using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using PlanetHarvest.Vehicles;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// The upgrade room at work: after a purchase the very thing that was bought stands on the turntable, first as a
    /// blueprint; the jaws of the table close on it, one ceiling arm sets a part per stage and the other welds it while the
    /// table turns the piece under the nozzle, a scanner runs over it, one lamp per stage lights up and the table turns on to
    /// show it. A beam licence fires a test beam across the room that is
    /// wider for every stage (ENTSCHEIDUNGEN.md #499). Only a picture: what was bought is booked before it starts.
    /// The times are <see cref="UpgradeBayRules"/>, the ways of the arms <see cref="UpgradeBayPlan"/> after the hull of the piece
    /// (<see cref="StationHull"/>), the joints and places come from <see cref="StationLayout"/>;
    /// a thing is made on its first showing and kept, nothing is allocated while the room runs.
    /// </summary>
    public sealed class UpgradeBay : MonoBehaviour
    {
        /// <summary>Space over the turntable that the model keeps free, below the arm heads (radius, height in metres).</summary>
        private const float FreeRadius = 1, FreeHeight = 1.6f;
        /// <summary>Hand tools and backpack float at this height and grow at most this much: they stay recognisable as such.</summary>
        private const float FloatHeight = .85f, FloatSize = 1.4f, MostGrowth = 2.2f;
        /// <summary>Things kept ready; the oldest one goes when a new one comes.</summary>
        private const int KeptExhibits = 6;
        /// <summary>The sign hangs over the thing (metres above the table), below the ceiling and between the arms.</summary>
        private const float SignHeight = 2.42f, SignWidth = 2.3f, SignFont = 1.4f;
        /// <summary>Seconds in which the newest lamp turns from orange to mint.</summary>
        private const float LampFade = .4f;
        /// <summary>How far a jaw of the turntable slides at most (metres), as the slots of the model allow.</summary>
        private const float JawStroke = .41f;
        /// <summary>The jaws grip the piece up to this height over the table.</summary>
        private const float JawHeight = .16f;
        /// <summary>Part in the gripper: thickness and length (metres).</summary>
        private const float PartThick = .045f, PartLong = .1f;
        /// <summary>Strength of the blueprint.</summary>
        private const float Drawn = .36f;
        /// <summary>
        /// The backpack around its bone in the figure's own space (Tools/Blender/charaktere/char_specs.py, build_pack): the
        /// mesh of a character is one piece, so its bounds do not tell.
        /// </summary>
        private static readonly Bounds PackBox = new Bounds(new Vector3(0, .005f, -.12f), new Vector3(.62f, .6f, .34f));
        private static readonly Color Dark = new Color(.2f, .22f, .25f);
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        /// <summary>A thing on the turntable: its parts, each with a see-through twin, in the order they become real.</summary>
        private sealed class Exhibit
        {
            public int Key;
            public Transform Root;
            public Renderer[] Solid, Ghost;
            /// <summary>Height of a part's middle, the stage it comes with (0 = always there), and the sort keys.</summary>
            public float[] Height, Keys;
            public int[] Stage, Order;
            /// <summary>Parts shown from an upgrade stage on.</summary>
            public readonly List<(Transform part, int stage)> Extras = new List<(Transform part, int stage)>();
            /// <summary>Half size on the table and height of the middle above it (metres).</summary>
            public Vector3 Half;
            public float Middle;
            public bool Floats;
            /// <summary>Boxes of the parts in the frame of the table, or one box of the whole thing.</summary>
            public Bounds[] Boxes;
            /// <summary>Parts that exist at the shown stage; how many of them are real and drawn right now.</summary>
            public int Live, Solids, Ghosts;

            /// <summary>Hides everything and orders the parts for a stage: from the foot up, what the stage adds comes last.</summary>
            public void Prepare(int level)
            {
                foreach (var (part, stage) in Extras) if (part) part.gameObject.SetActive(level >= stage);
                Live = 0;
                for (int i = 0; i < Solid.Length; i++)
                {
                    Solid[i].enabled = Ghost[i].enabled = false;
                    Order[i] = i;
                    Keys[i] = Height[i] + (Stage[i] > level ? 2000 : Stage[i] > 0 && Stage[i] == level ? 1000 : 0);
                    if (Stage[i] <= level) Live++;
                }
                Array.Sort(Keys, Order);
                Solids = Ghosts = 0;
            }

            /// <summary>The hull of what stands on the table at a stage.</summary>
            public void Fill(StationHull hull, int level)
            {
                hull.Clear(Middle - Half.y, Middle + Half.y);
                for (int i = 0; i < Boxes.Length; i++)
                    if (Boxes.Length != Stage.Length || Stage[i] <= level) hull.Add(Boxes[i].min, Boxes[i].max);
            }

            /// <summary>Makes the first <paramref name="solids"/> parts real and draws the first <paramref name="ghosts"/> ones.</summary>
            public void Show(int solids, int ghosts)
            {
                Step(Solid, ref Solids, Mathf.Clamp(solids, 0, Live));
                Step(Ghost, ref Ghosts, Mathf.Clamp(ghosts, 0, Live));
            }

            private void Step(Renderer[] parts, ref int now, int wanted)
            {
                while (now < wanted) parts[Order[now++]].enabled = true;
                while (now > wanted) parts[Order[--now]].enabled = false;
            }
        }

        /// <summary>A clamping jaw on the turntable: its rest, its way inwards (in the frame of its parent) and where its pad stands.</summary>
        private struct Jaw
        {
            public Transform Part;
            public Vector3 Rest, Way;
            /// <summary>Direction from the axis (degrees) and distance of the pad from it at rest; how far it closes on the piece.</summary>
            public float Bearing, Pad, Stroke;
        }

        private readonly Jaw[] jaws = new Jaw[StationLayout.JawCount];
        private readonly StationHull hull = new StationHull();
        private StationArmIk ikA, ikB;
        private UpgradeBayPlan plan;
        private StationArmPose poseA, poseB;
        private float turned, pinion;
        private Transform held;
        private float heldSize = -1;

        private StationLayout layout;
        private Transform station;
        private ModelLibrary models;
        private Material finish, blueprint;
        private AssemblyEffects effects;
        private AssemblyEffects.Pool welds, flashes, bars, beams, holds;
        private Transform table, scan;
        private readonly List<Exhibit> exhibits = new List<Exhibit>(KeptExhibits + 1);
        private Exhibit shown;
        private TextMeshPro sign;
        private Vector3 door = Vector3.forward;
        private int signSide = -1;
        private Renderer[][] lamps = new Renderer[0][];
        private Color[] lampColours = new Color[0];
        private int lit;
        private float litSince;
        private MaterialPropertyBlock block;
        private StationDesk desk;
        /// <summary>Stage as bought (a licence counts from 0), and as the player reads it.</summary>
        private int level, stage;
        /// <summary>Seconds since the start, -1 at rest with dark lamps.</summary>
        private float since = -1, length = 1;

        /// <summary>True while a fitting is shown, until its thing has left the turntable.</summary>
        public bool Running => since >= 0 && since < length + UpgradeBayRules.Afterglow;
        /// <summary>Share of the running fitting (0 … 1), 0 at rest.</summary>
        public float Progress => Running ? Mathf.Clamp01(since / length) : 0;
        /// <summary>Fittings shown so far (tests).</summary>
        public int Runs { get; private set; }
        public StationDesk LastDesk => desk;
        /// <summary>Tip of the tool an arm works with right now, station-local (tests); without arms the middle of the turntable.</summary>
        public Vector3 WorkingTip(bool armA) =>
            armA ? ikA != null ? ikA.Tip(poseA, (int)plan.ToolAt(Progress)) : layout.Turntable.position : ikB != null ? ikB.Tip(poseB, 0) : layout.Turntable.position;

        // ------------------------------------------------------------------ what a desk sells

        /// <summary>
        /// Number of things a desk can show, 0 … n - 1: <see cref="MiningTool"/>, <see cref="VehicleKind"/>, index in
        /// <see cref="BuildingCatalog.UpgradeLines"/>, beam tier. The pack desk has one thing whatever the axis, the tool wall
        /// none (it shows its own mounts).
        /// </summary>
        public static int Subjects(StationDesk desk)
        {
            switch (desk)
            {
                case StationDesk.ToolStages: return MiningTools.Count;
                case StationDesk.Pack: return 1;
                case StationDesk.Vehicles: return VehicleBay.Count;
                case StationDesk.Machines: return BuildingCatalog.UpgradeLines.Count;
                case StationDesk.Beam: return BeamTiers.Count;
                default: return 0;
            }
        }

        /// <summary>Name of a thing in the current language; an unknown one has the name of its desk.</summary>
        public static string SubjectName(StationDesk desk, int subject)
        {
            if (subject >= 0 && subject < Subjects(desk))
                switch (desk)
                {
                    case StationDesk.ToolStages: return MiningTools.Spec((MiningTool)subject).Name;
                    case StationDesk.Vehicles: return VehicleBay.Spec((VehicleKind)subject).Name;
                    case StationDesk.Beam: return Localization.Format("unlock.beam", BeamTiers.Numeral(subject));
                    case StationDesk.Machines:
                        string line = BuildingCatalog.UpgradeLines[subject];
                        if (line != UpgradeLicenses.BeamLine && BuildingCatalog.TryGet(line, out var entry)) return Localization.Text(entry.NameKey);
                        return Localization.Text(StationDesks.NameKey(StationDesk.Beam));
                }
            return Localization.Text(StationDesks.NameKey(desk));
        }

        /// <summary>Index of an upgrade line in <see cref="BuildingCatalog.UpgradeLines"/>, -1 for an unknown one.</summary>
        public static int LineIndex(string line)
        {
            var lines = BuildingCatalog.UpgradeLines;
            for (int i = 0; i < lines.Count; i++) if (string.Equals(lines[i], line, StringComparison.Ordinal)) return i;
            return -1;
        }

        /// <summary>The stage a player reads: licences count the bare device (or Mk I) as stage 1, everything else as 0.</summary>
        public static int StageOf(StationDesk desk, int level) =>
            Mathf.Max(0, level) + (desk == StationDesk.Machines || desk == StationDesk.Beam ? 1 : 0);

        // ------------------------------------------------------------------ building

        public void Build(Transform stationRoot, StationLayout places, Material finish, ModelLibrary models = null)
        {
            station = stationRoot;
            layout = places;
            this.models = models;
            this.finish = finish;
            block = new MaterialPropertyBlock();
            blueprint = AssemblyEffects.Blueprint();
            effects = new AssemblyEffects(transform, finish);
            welds = effects.Beams(transform, effects.Weld, 2);
            beams = effects.Beams(transform, effects.Tow, 1);
            holds = effects.Beams(transform, effects.Hold, 1);
            flashes = effects.Flashes(transform, 3);
            // The scan frame lies in the plane of the turntable, whatever way the station looks.
            scan = new GameObject("Abtastrahmen").transform;
            scan.SetParent(station, false);
            scan.SetLocalPositionAndRotation(layout.Turntable.position, Quaternion.identity);
            bars = effects.Bars(scan);
            // Whatever stands on the turntable turns with it.
            table = new GameObject("Werkstück").transform;
            table.SetParent(layout.TurntableTop ? layout.TurntableTop : transform, false);
            table.SetPositionAndRotation(station.TransformPoint(layout.Turntable.position), station.rotation);

            // The way to the door: to the teleporter, along the nearer axis of the station.
            Vector3 way = layout.Pad.position - layout.Turntable.position;
            door = Mathf.Abs(way.x) > Mathf.Abs(way.z) ? new Vector3(Mathf.Sign(way.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(way.z));
            sign = WorldLabel.CreateFixed(station, "Montageschild", layout.Turntable.position + Vector3.up * SignHeight,
                Quaternion.LookRotation(door, Vector3.up), SignWidth, SignFont);
            WorldLabel.Write(sign, string.Empty);

            // Measured while everything rests.
            ikA = StationArmIk.Of(layout.ArmA, station, layout.Turntable.position);
            ikB = StationArmIk.Of(layout.ArmB, station, layout.Turntable.position);
            plan = new UpgradeBayPlan(ikA, ikB, layout.Turntable.position.y);
            pinion = layout.PinionRatio;
            for (int i = 0; i < jaws.Length; i++) jaws[i] = Measure(layout.Jaws[i]);
            if (layout.ArmA.Tips[(int)StationTool.Gripper] is { } grip && grip)
            {
                held = FieldProps.Part(grip, "Bauteil", PrimitiveType.Cylinder, Vector3.down * (PartLong * .3f), new Vector3(PartThick, PartLong * .5f, PartThick),
                    UiKit.Orange, finish).transform;
                held.gameObject.SetActive(false);
            }

            int count = layout.Levels != null ? layout.Levels.Length : 0;
            lamps = new Renderer[count][];
            lampColours = new Color[count];
            for (int i = 0; i < count; i++)
                lamps[i] = layout.Levels[i] ? layout.Levels[i].GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            Rest();
            Lamps(0, 0);
        }

        private Jaw Measure(Transform part)
        {
            if (!part) return default;
            Vector3 axis = layout.Turntable.position, away = station.InverseTransformPoint(part.position) - axis;
            away.y = 0;
            if (away.sqrMagnitude < 1e-4f) return default;
            away.Normalize();
            float pad = float.MaxValue;
            foreach (var renderer in part.GetComponentsInChildren<Renderer>(true))
            {
                var box = Inside(station, renderer);
                // The jaws of the model look along the axes of the station: their box is as deep as they are.
                pad = Mathf.Min(pad, Vector3.Dot(box.center - axis, away) - Mathf.Abs(away.x) * box.extents.x - Mathf.Abs(away.z) * box.extents.z);
            }
            return new Jaw
            {
                Part = part, Rest = part.localPosition, Way = part.parent.InverseTransformVector(station.TransformVector(-away)),
                Bearing = Mathf.Atan2(away.x, away.z) * Mathf.Rad2Deg, Pad = pad < float.MaxValue ? pad : 0
            };
        }

        /// <summary>How far the jaws go for the piece on the table: opposite ones alike; a floating thing needs none.</summary>
        private void Grip(bool floats)
        {
            for (int i = 0; i < jaws.Length; i++)
            {
                var jaw = jaws[i];
                float reach = hull.Envelope(jaw.Bearing - 8, jaw.Bearing + 8, 0, JawHeight), across = hull.Envelope(jaw.Bearing + 172, jaw.Bearing + 188, 0, JawHeight);
                jaws[i].Stroke = floats ? 0 : Mathf.Clamp(jaw.Pad - Mathf.Max(reach, across), 0, JawStroke);
            }
        }

        private void Jaws(float closed)
        {
            foreach (var jaw in jaws)
                if (jaw.Part) jaw.Part.localPosition = jaw.Rest + jaw.Way * (jaw.Stroke * closed);
        }

        /// <summary>The kept thing of a purchase, made on its first showing.</summary>
        private Exhibit Take(StationDesk at, int subject)
        {
            bool known = subject >= 0 && subject < Subjects(at);
            if (at == StationDesk.Machines && known && BuildingCatalog.UpgradeLines[subject] == UpgradeLicenses.BeamLine) at = StationDesk.Beam;
            if (at == StationDesk.Pack) subject = 0;
            else if (at == StationDesk.Beam) subject = known && BeamTiers.Hovers(subject) ? BeamTiers.MkIV : BeamTiers.MkI;
            else if (!known) subject = -1;
            int key = (int)at * 1000 + subject;
            for (int i = 0; i < exhibits.Count; i++) if (exhibits[i].Key == key) return exhibits[i];
            if (exhibits.Count >= KeptExhibits)
            {
                if (exhibits[0].Root) Destroy(exhibits[0].Root.gameObject);
                exhibits.RemoveAt(0);
            }
            var made = Make(at, subject);
            made.Key = key;
            exhibits.Add(made);
            return made;
        }

        private Exhibit Make(StationDesk at, int subject)
        {
            var exhibit = new Exhibit { Root = new GameObject("Ausstellung " + at + " " + subject).transform };
            exhibit.Root.SetParent(table, false);
            Bounds? box = null;
            if (!Model(at, subject, exhibit, ref box)) Core(exhibit.Root);
            Still(exhibit.Root);
            Collect(exhibit, box);
            return exhibit;
        }

        /// <summary>Puts the model of a thing under the exhibit; false without one.</summary>
        private bool Model(StationDesk at, int subject, Exhibit exhibit, ref Bounds? box)
        {
            if (!models || subject < 0) return false;
            var root = exhibit.Root;
            switch (at)
            {
                case StationDesk.ToolStages:
                {
                    exhibit.Floats = true;
                    var (hand, scale) = FieldEquipment.HandModel((MiningTool)subject);
                    var tool = models.Spawn(hand, root, finish);
                    if (!tool) return false;
                    // As in the hand at rest: parts that only a shot shows stay hidden.
                    if (ToolRigs.For(hand) is { } rig) ToolRigBinding.ApplyIdle(rig, tool);
                    tool.localScale = Vector3.one * scale;
                    return true;
                }
                case StationDesk.Pack:
                    exhibit.Floats = true;
                    return Pack(root, ref box);
                case StationDesk.Vehicles:
                {
                    var kind = (VehicleKind)subject;
                    var vehicle = models.Spawn(VehicleBay.Spec(kind).Model, root, finish);
                    if (!vehicle) return false;
                    var motions = VehicleMotions.Of(kind);
                    if (motions != null)
                        foreach (var upgrade in motions.Upgrades) exhibit.Extras.Add((ModelLibrary.Find(vehicle, upgrade.Part), upgrade.Stage));
                    return true;
                }
                case StationDesk.Machines:
                {
                    if (!BuildingCatalog.TryGet(BuildingCatalog.UpgradeLines[subject], out var entry) || entry.Kind == BuildingKind.None) return false;
                    var building = BuildingModels.Build(entry.Kind, entry.Tiers - 1, root, finish, models, string.Empty, out _);
                    if (!building) return false;
                    for (int i = 0; i < Mathf.Min(BuildingModels.LevelMarks, entry.Tiers); i++)
                        exhibit.Extras.Add((ModelLibrary.Find(building, BuildingModels.LevelMarkPrefix + (i + 1)), i));
                    return true;
                }
                case StationDesk.Beam:
                    return models.Spawn(subject == BeamTiers.MkIV ? GameModel.HoverNode : GameModel.TractorMast, root, finish);
                default:
                    return false;
            }
        }

        /// <summary>
        /// The backpack the crew wears. It is part of the one skinned mesh of a figure, so a figure is drawn with every bone
        /// but the pack's shrunk to a point inside the pack.
        /// </summary>
        private bool Pack(Transform root, ref Bounds? box)
        {
            var definition = models.Characters ? models.Characters.Get(0) : null;
            if (!definition || !definition.Prefab) return false;
            var figure = Instantiate(definition.Prefab, root, false).transform;
            figure.name = "Rucksack";
            var pack = ModelLibrary.Find(figure, "BackpackSocket");
            var skeleton = ModelLibrary.Find(figure, "Hips");
            if (!pack || !skeleton || pack == skeleton)
            {
                figure.gameObject.SetActive(false);
                Destroy(figure.gameObject);
                return false;
            }
            var rig = figure.GetComponent<CharacterRig>();
            if (rig)
            {
                // Not empty: ore behind the windows shows what it is for.
                var load = new long[HarvestInventory.MaterialSlots];
                load[(int)MaterialId.Stone] = 4;
                load[(int)MaterialId.CopperOre] = 3;
                load[(int)MaterialId.Crystal] = 2;
                rig.SetPack(load, 12);
            }
            foreach (var animator in figure.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            pack.SetParent(figure, true);
            Vector3 middle = figure.InverseTransformPoint(pack.position) + PackBox.center;
            skeleton.position = figure.TransformPoint(middle);
            skeleton.localScale = Vector3.one * 1e-4f;
            foreach (var skin in figure.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                // Bounds from the bone that kept its size.
                skin.rootBone = pack;
                skin.updateWhenOffscreen = true;
            }
            box = new Bounds(middle, PackBox.size);
            return true;
        }

        /// <summary>The plain piece for a thing without a model.</summary>
        private void Core(Transform root)
        {
            FieldProps.Part(root, "Kern", PrimitiveType.Cylinder, Vector3.up * .55f, new Vector3(.7f, .32f, .7f), new Color(.86f, .88f, .9f), finish);
            FieldProps.Part(root, "Band", PrimitiveType.Cylinder, Vector3.up * .55f, new Vector3(.74f, .06f, .74f), UiKit.Mint, effects.Light);
        }

        /// <summary>Only a picture: nothing of the copy collides, falls, moves by itself or runs game code.</summary>
        private static void Still(Transform root)
        {
            BuildingModelSet.StripColliders(root);
            foreach (var body in root.GetComponentsInChildren<Rigidbody>(true)) body.isKinematic = true;
            foreach (var behaviour in root.GetComponentsInChildren<Behaviour>(true)) if (behaviour) behaviour.enabled = false;
        }

        /// <summary>Reads the parts of the nearest detail stage, fits the thing into the free space and gives every part its twin.</summary>
        private void Collect(Exhibit exhibit, Bounds? known)
        {
            var root = exhibit.Root;
            var lower = new HashSet<Renderer>();
            foreach (var group in root.GetComponentsInChildren<LODGroup>(true))
            {
                var stages = group.GetLODs();
                for (int i = 1; i < stages.Length; i++) lower.UnionWith(stages[i].renderers);
                if (stages.Length > 0) lower.ExceptWith(stages[0].renderers);
                group.enabled = false;
            }
            var parts = new List<Renderer>();
            var boxes = new List<Bounds>();
            var all = new Bounds();
            foreach (var renderer in root.GetComponentsInChildren<Renderer>())
            {
                bool drawn = renderer.enabled && !lower.Contains(renderer) && MeshOf(renderer);
                renderer.enabled = false;
                if (!drawn) continue;
                var box = Inside(root, renderer);
                if (parts.Count == 0) all = box;
                else all.Encapsulate(box);
                parts.Add(renderer);
                boxes.Add(box);
            }
            if (known.HasValue) all = known.Value;

            Vector3 half = Vector3.Max(all.extents, Vector3.one * .01f);
            float scale = Mathf.Min(FreeRadius / new Vector2(half.x, half.z).magnitude, (exhibit.Floats ? FloatSize : FreeHeight) / (half.y * 2));
            if (exhibit.Floats) scale = Mathf.Min(scale, MostGrowth);
            exhibit.Half = half * scale;
            exhibit.Middle = exhibit.Floats ? FloatHeight : exhibit.Half.y;
            root.localScale = Vector3.one * scale;
            root.localPosition = Vector3.up * exhibit.Middle - all.center * scale;

            int count = parts.Count;
            exhibit.Solid = parts.ToArray();
            exhibit.Ghost = new Renderer[count];
            exhibit.Height = new float[count];
            exhibit.Keys = new float[count];
            exhibit.Stage = new int[count];
            exhibit.Order = new int[count];
            Bounds OnTable(Bounds box) => new Bounds(root.localPosition + box.center * scale, box.size * scale);
            // A thing that is known as a whole has parts whose boxes tell nothing (the skinned figure round the backpack).
            exhibit.Boxes = new Bounds[known.HasValue ? 1 : count];
            for (int i = 0; i < exhibit.Boxes.Length; i++) exhibit.Boxes[i] = OnTable(known ?? boxes[i]);
            for (int i = 0; i < count; i++)
            {
                exhibit.Height[i] = boxes[i].center.y * scale;
                exhibit.Ghost[i] = Twin(parts[i]);
                foreach (var (part, stage) in exhibit.Extras)
                    if (part && parts[i].transform.IsChildOf(part)) exhibit.Stage[i] = Mathf.Max(exhibit.Stage[i], stage);
            }
        }

        private static Mesh MeshOf(Renderer renderer)
        {
            if (renderer is SkinnedMeshRenderer skin) return skin.sharedMesh;
            return renderer is MeshRenderer && renderer.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
        }

        /// <summary>Box of a part in the space of the exhibit.</summary>
        private static Bounds Inside(Transform root, Renderer renderer)
        {
            var own = renderer.localBounds;
            var to = root.worldToLocalMatrix * renderer.localToWorldMatrix;
            var box = new Bounds(to.MultiplyPoint3x4(own.center), Vector3.zero);
            for (int k = 0; k < 8; k++)
                box.Encapsulate(to.MultiplyPoint3x4(own.center + Vector3.Scale(own.extents,
                    new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1))));
            return box;
        }

        /// <summary>See-through twin of a part, in the same place with the same mesh.</summary>
        private Renderer Twin(Renderer part)
        {
            var copy = new GameObject("Blaupause");
            copy.transform.SetParent(part.transform, false);
            Renderer twin;
            if (part is SkinnedMeshRenderer skin)
            {
                var other = copy.AddComponent<SkinnedMeshRenderer>();
                other.sharedMesh = skin.sharedMesh;
                other.bones = skin.bones;
                other.rootBone = skin.rootBone;
                other.updateWhenOffscreen = true;
                twin = other;
            }
            else
            {
                copy.AddComponent<MeshFilter>().sharedMesh = MeshOf(part);
                twin = copy.AddComponent<MeshRenderer>();
            }
            var slots = new Material[Mathf.Max(1, part.sharedMaterials.Length)];
            for (int i = 0; i < slots.Length; i++) slots[i] = blueprint;
            twin.sharedMaterials = slots;
            twin.shadowCastingMode = ShadowCastingMode.Off;
            twin.receiveShadows = false;
            twin.enabled = false;
            return twin;
        }

        // ------------------------------------------------------------------ the run

        /// <summary>
        /// Starts the fitting of a purchase at <paramref name="at"/>; <paramref name="bought"/> = the stage bought (0 = a new
        /// thing), <paramref name="subject"/> = which thing (<see cref="Subjects"/>), -1 = unknown: the plain piece.
        /// </summary>
        public void Play(StationDesk at, int bought, int subject = -1)
        {
            if (layout == null) return;
            if (shown != null && shown.Root) shown.Root.gameObject.SetActive(false);
            desk = at;
            level = Mathf.Max(0, bought);
            stage = StageOf(at, level);
            length = UpgradeBayRules.Duration(at, stage);
            since = 0;
            Runs++;
            shown = Take(at, subject);
            shown.Root.gameObject.SetActive(true);
            shown.Prepare(level);
            shown.Fill(hull, level);
            plan.Prepare(hull, UpgradeBayRules.ToolFor(at), stage);
            Grip(shown.Floats);
            string name = (at == StationDesk.Beam ? SubjectName(at, BeamTiers.Clamp(level)) : SubjectName(at, at == StationDesk.Pack ? 0 : subject)).ToUpperInvariant();
            WorldLabel.Write(sign, at == StationDesk.Beam || stage < 1 ? "<b>" + name + "</b>" : Localization.Format("station.fit.stage", name, stage));
            WorldLabel.Accent(sign, UiKit.Orange);
            signSide = -1;
            Lamps(0, 0);
            Sound(Audio.SoundId.BayScan, .6f);
        }

        /// <summary>A sound of the room, from the turntable.</summary>
        private void Sound(Audio.SoundId id, float volume = 1, float pitch = 1) =>
            Audio.CarriedSound.Play(id, station.TransformPoint(layout.Turntable.position + Vector3.up), volume, pitch);

        /// <summary>What starts between two moments of a fitting (shares of it): arms in, arms out, the scan frame, the final flash.</summary>
        private void Cues(float before, float now)
        {
            if (Audio.YardTone.Crossed(before, now, UpgradeBayRules.ReachStart))
                Sound(Audio.SoundId.BayArms, 1, Audio.StationTone.ArmPitch((UpgradeBayRules.ReachEnd - UpgradeBayRules.ReachStart) * length));
            if (Audio.YardTone.Crossed(before, now, UpgradeBayRules.ScanStart)) Sound(Audio.SoundId.BayScan);
            if (Audio.YardTone.Crossed(before, now, UpgradeBayRules.LeaveStart))
                Sound(Audio.SoundId.BayArms, 1, Audio.StationTone.ArmPitch((UpgradeBayRules.LeaveEnd - UpgradeBayRules.LeaveStart) * length));
            if (Audio.YardTone.Crossed(before, now, UpgradeBayRules.FlashAt - UpgradeBayRules.FlashHalf)) Sound(Audio.SoundId.BayFlash);
        }

        private void Update()
        {
            if (since < 0) return;
            float before = since;
            since += Time.deltaTime;
            Cues(before / length, since / length);
            float after = since - length;
            if (after < 0) Run(since / length);
            else if (after < UpgradeBayRules.Afterglow)
            {
                if (before < length) Pose(1);
                Linger(after / UpgradeBayRules.Afterglow);
            }
            else if (before < length + UpgradeBayRules.Afterglow) Rest();
            if (after < UpgradeBayRules.LampHold)
            {
                Lamps(after < 0 ? UpgradeBayRules.Lit(since / length, stage) : Mathf.Min(stage, UpgradeBayRules.HighestLevel), Time.deltaTime);
                return;
            }
            since = -1;
            Lamps(0, 0);
        }

        private void Rest()
        {
            Pose(0);
            Jaws(0);
            Close();
            if (shown != null && shown.Root) shown.Root.gameObject.SetActive(false);
            shown = null;
            WorldLabel.Write(sign, string.Empty);
        }

        /// <summary>Hides every light that was not taken since the last call.</summary>
        private void Close()
        {
            welds.Close();
            beams.Close();
            holds.Close();
            flashes.Close();
            bars.Close();
        }

        private static void Turn(Transform joint, Vector3 axis, float degrees)
        {
            if (joint) joint.localRotation = Quaternion.AngleAxis(degrees, axis);
        }

        private static void Arm(StationArm arm, in StationArmPose pose)
        {
            Turn(arm.Base, Vector3.up, pose.Base);
            Turn(arm.Shoulder, Vector3.right, pose.Shoulder);
            Turn(arm.Elbow, Vector3.right, pose.Elbow);
            Turn(arm.Wrist, Vector3.right, pose.Wrist);
            Turn(arm.Head, Vector3.up, pose.Head);
        }

        /// <summary>Every joint of the model at a moment of the run.</summary>
        private void Pose(float t)
        {
            poseA = plan.PoseA(t, length);
            poseB = plan.PoseB(t, length);
            Arm(layout.ArmA, poseA);
            Arm(layout.ArmB, poseB);
            bool grips = plan.Tool == StationTool.Gripper && t > 0 && t < 1;
            Fingers(grips ? UpgradeBayRules.Fingers(t, stage) : 0);
            Held(grips ? UpgradeBayRules.Part(t, stage) : 0);
            turned = UpgradeBayRules.Table(t, stage);
            Turn(layout.TurntableTop, Vector3.up, turned);
            if (!layout.TurntableTop) Turn(table, Vector3.up, turned);
            Turn(layout.TurntablePinion, Vector3.up, Mathf.Repeat(-turned * pinion, 360));
            Jaws(t < 1 ? UpgradeBayRules.Jaws(t) : 1);
            Turn(layout.BeamEmitter, Vector3.right, desk == StationDesk.Beam ? UpgradeBayRules.Emitter(t) : 0);
        }

        /// <summary>
        /// Opens the gripper. Every finger swings away from the axis of the tool, about the line across it through its own hinge.
        /// </summary>
        private void Fingers(float degrees)
        {
            var tip = layout.ArmA.Tips[(int)StationTool.Gripper];
            if (!tip) return;
            foreach (var finger in layout.ArmA.Fingers)
            {
                if (!finger) continue;
                Vector3 point = -tip.up, away = finger.position - tip.position;
                away -= point * Vector3.Dot(away, point);
                Turn(finger, finger.parent.InverseTransformDirection(Vector3.Cross(point, away.normalized)), degrees);
            }
        }

        /// <summary>The part between the fingers, 0 = none.</summary>
        private void Held(float size)
        {
            if (!held || size == heldSize) return;
            heldSize = size;
            held.gameObject.SetActive(size > 0);
            held.localScale = new Vector3(PartThick, PartLong * .5f, PartThick) * size;
        }

        private void Run(float t)
        {
            Pose(t);
            float power = UpgradeBayRules.Power(stage), solid = UpgradeBayRules.Solid(t, stage), appear = UpgradeBayRules.Appear(t), flash = UpgradeBayRules.Flash(t);
            var eye = Camera.main;
            Vector3 up = station.up, foot = station.TransformPoint(layout.Turntable.position), centre = foot + up * shown.Middle;

            int burst = UpgradeBayRules.Burst(t, stage);
            AssemblyEffects.Strength(blueprint, Drawn * (1 - solid) + (burst >= 0 ? .12f : 0));
            shown.Show(solid >= 1 ? shown.Live : Mathf.FloorToInt(solid * shown.Live + .5f), solid < 1 ? Mathf.CeilToInt(appear * shown.Live) : 0);

            if (burst >= 0) Weld(up, power, eye);
            else if (UpgradeBayRules.Welding(t) && plan.Tool != StationTool.Scanner) Tap(t, up, power);
            float at = UpgradeBayRules.Scan(t);
            if (at >= 0)
            {
                float reach = new Vector2(shown.Half.x, shown.Half.z).magnitude + .08f;
                float above = shown.Middle + shown.Half.y * (at * 2 - 1);
                AssemblyEffects.Frame(bars, Vector3.up * above, new Vector2(reach, reach), .025f + .015f * power);
                // The scanner of arm A reads along the frame (at the beam desk that light is the test beam).
                if (t > UpgradeBayRules.ScanStart && plan.ToolAt(t) == StationTool.Scanner && desk != StationDesk.Beam && ikA != null)
                {
                    Vector3 lens = ikA.Tip(poseA, (int)StationTool.Scanner);
                    AssemblyEffects.Span(beams, station.TransformPoint(lens), station.TransformPoint(Surface(lens, above)), .02f);
                }
            }
            Hold(foot, up, appear);
            if (flash > 0)
            {
                AssemblyEffects.Flare(flashes, eye, centre, flash * (.9f + .9f * power));
                effects.Sparks(centre + up * shown.Half.y, up, up, Time.deltaTime * 160 * power, 1);
            }
            if (desk == StationDesk.Beam && UpgradeBayRules.BeamOn(t))
                AssemblyEffects.Span(beams, station.TransformPoint(layout.BeamFrom.position), station.TransformPoint(layout.BeamTo.position),
                    UpgradeBayRules.BeamWidth(level));
            Face(eye);
            Close();
        }

        /// <summary>The finished thing after the run (0 … 1): it stands there, then dissolves into its blueprint.</summary>
        private void Linger(float share)
        {
            float gone = Mathf.InverseLerp(.75f, 1, share);
            AssemblyEffects.Strength(blueprint, Drawn * (1 - gone));
            shown.Show(gone > 0 ? 0 : shown.Live, gone > 0 ? shown.Live : 0);
            Hold(station.TransformPoint(layout.Turntable.position), station.up, 1 - gone);
            // The jaws let go before the thing dissolves.
            Jaws(1 - Machines.RobotIk.Ease(.35f, .85f, share));
            Face(Camera.main);
            Close();
        }

        /// <summary>The light a floating thing rests on.</summary>
        private void Hold(Vector3 foot, Vector3 up, float strength)
        {
            float gap = shown.Middle - shown.Half.y;
            if (shown.Floats && gap > .05f) AssemblyEffects.Span(holds, foot, foot + up * gap, .1f * strength);
        }

        /// <summary>
        /// Point of the piece in front of a tip at a height over the table, station-local. Where the piece draws back behind its
        /// hull the point stays within a hand's reach of the tip.
        /// </summary>
        private Vector3 Surface(Vector3 tip, float height)
        {
            Vector3 axis = layout.Turntable.position, side = tip - axis;
            side.y = 0;
            float distance = side.magnitude, bearing = Mathf.Atan2(side.x, side.z) * Mathf.Rad2Deg - turned;
            height = Mathf.Clamp(height, hull.Foot + .01f, hull.Top - .01f);
            float reach = Mathf.Max(hull.Radius(bearing, height) - .02f, distance - .35f);
            return axis + side / Mathf.Max(distance, .01f) * Mathf.Min(reach, distance) + Vector3.up * height;
        }

        /// <summary>Arm B welds: the arc bridges what is left between its nozzle and the piece that turns under it.</summary>
        private void Weld(Vector3 up, float power, Camera eye)
        {
            if (ikB == null) return;
            Vector3 nozzle = ikB.Tip(poseB, 0), tip = station.TransformPoint(nozzle);
            Vector3 seam = station.TransformPoint(Surface(nozzle, nozzle.y - layout.Turntable.position.y - .03f)), back = (tip - seam).normalized;
            AssemblyEffects.Span(welds, tip, seam, .02f + .015f * power);
            if (eye) AssemblyEffects.Flare(flashes, eye, seam, (.3f + .45f * power) * (.85f + .15f * Mathf.Sin(Time.time * 60)));
            effects.Sparks(seam, back, up, Time.deltaTime * (40 + 110 * power), .7f + .5f * power);
        }

        /// <summary>Arm A sets its part: a few sparks where it sits.</summary>
        private void Tap(float t, Vector3 up, float power)
        {
            UpgradeBayRules.Step(t, stage, out float share);
            if (ikA == null || Mathf.Abs(share - UpgradeBayRules.TapAt) > .05f) return;
            Vector3 tool = ikA.Tip(poseA, (int)plan.Tool), at = station.TransformPoint(Surface(tool, tool.y - layout.Turntable.position.y - .02f));
            effects.Sparks(at, (station.TransformPoint(tool) - at).normalized, up, Time.deltaTime * 50 * power, .5f);
        }

        /// <summary>The sign turns to the side of the room the viewer stands on, in quarter turns: never read from behind.</summary>
        private void Face(Camera eye)
        {
            if (!eye) return;
            Vector3 view = station.InverseTransformPoint(eye.transform.position) - layout.Turntable.position;
            Vector3 aside = Vector3.Cross(Vector3.up, door);
            float ahead = Vector3.Dot(view, door), right = Vector3.Dot(view, aside);
            // The side that is shown keeps a small lead, so the sign does not flicker on the diagonal.
            float lead = signSide < 0 ? 1 : (signSide & 1) == 0 ? 1.2f : 1 / 1.2f;
            int side = Mathf.Abs(ahead) * lead >= Mathf.Abs(right) ? ahead >= 0 ? 0 : 2 : right >= 0 ? 1 : 3;
            if (side == signSide) return;
            signSide = side;
            // A text is read against its own +z.
            sign.transform.localRotation = Quaternion.LookRotation(side == 0 ? -door : side == 1 ? -aside : side == 2 ? door : aside, Vector3.up);
        }

        /// <summary>Lights the first <paramref name="count"/> stage lamps; the newest one turns from orange to mint. Writes only changes.</summary>
        private void Lamps(int count, float seconds)
        {
            litSince = count == lit ? litSince + seconds : 0;
            lit = count;
            for (int i = 0; i < lamps.Length; i++)
            {
                Color colour = i >= count ? Dark : i == count - 1 ? Color.Lerp(UiKit.Orange, UiKit.Mint, litSince / LampFade) : (Color)UiKit.Mint;
                if (colour == lampColours[i]) continue;
                lampColours[i] = colour;
                foreach (var lamp in lamps[i])
                {
                    if (!lamp) continue;
                    lamp.GetPropertyBlock(block);
                    block.SetColor(TintId, colour);
                    lamp.SetPropertyBlock(block);
                }
            }
        }

        private void OnDestroy()
        {
            effects?.Dispose();
            if (blueprint) Destroy(blueprint);
            if (table) Destroy(table.gameObject);
            if (scan) Destroy(scan.gameObject);
            if (sign) Destroy(sign.gameObject);
        }
    }
}
