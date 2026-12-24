using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>The joints of one robot arm of the upgrade room, from the ceiling rail to the tool head.</summary>
    public sealed class StationArm
    {
        public Transform Base, Shoulder, Elbow, Wrist, Head;
        public bool Complete => Base && Shoulder && Elbow && Wrist && Head;
    }

    /// <summary>
    /// Every place of the orbital station, read from the model (Tools/Blender/station, anchors <c>ST_*</c>): teleporter,
    /// tool mounts, desks, turntable, arcade machines, windows, signs. Nothing of it is written down in code
    /// (ENTSCHEIDUNGEN.md #497, as <c>SpaceElevatorRig</c> does for the cannon); poses are station-local, +z of a pose
    /// looks into the room. Without the model a small stand-in keeps every rule working (<see cref="Fallback"/>).
    /// The contract of the names is <c>Tools/Blender/station/st_contract.json</c>.
    /// </summary>
    public sealed class StationLayout
    {
        public const int ToolPlaces = 14, ArcadePlaces = 2, CrewPlaces = 2, WindowCount = 7, WingCount = 8;
        /// <summary>Metres from a desk within which its purchases count (solo, host, and the host's check for guests).</summary>
        public const float DeskReach = 5;
        /// <summary>Metres (in the floor plane) from a tool mount within which the tool wall counts as reached.</summary>
        public const float ToolReach = 4;
        public const float ArcadeReach = 2.2f;
        /// <summary>Height of a standing crew member's centre above the floor.</summary>
        public const float StandHeight = 1.2f;

        public const string PadName = "ST_Pad", TurntableName = "ST_Turntable", BeamFromName = "ST_BeamFrom", BeamToName = "ST_BeamTo",
            HoloName = "ST_Holo", StatusName = "ST_Status", TurntableTopName = "ST_Turntable_Top", BeamEmitterName = "ST_BeamEmitter",
            DishName = "ST_Dish";
        /// <summary>Anchor of every desk, by <see cref="StationDesk"/>; the tool wall has none (its places are the mounts).</summary>
        private static readonly string[] DeskNames = { null, "ST_Desk_Tools", "ST_Desk_Pack", "ST_Desk_Vehicles", "ST_Desk_Machines", "ST_Desk_Beam" };
        /// <summary>Signs over the doors: anchor and text key.</summary>
        public static readonly (string anchor, string key)[] SignNames =
        {
            ("ST_Sign_Arrival", "station.room.arrival"), ("ST_Sign_Tools", "station.room.tools"), ("ST_Sign_Upgrades", "station.room.upgrades"),
            ("ST_Sign_Cupola", "station.room.cupola"), ("ST_Sign_Quarters", "station.room.quarters")
        };

        /// <summary>
        /// Parts of the model that lie outside in the sun (hull, truss, radiators, solar wings, dish). Everything else is
        /// inside and lit by the rooms' own lamps.
        /// </summary>
        public static bool IsOutside(string part) =>
            part == "ST_Hull" || part == "ST_Truss" || part == "ST_Radiators" || part == "ST_Dish" ||
            part.StartsWith("ST_SolarWing_", System.StringComparison.Ordinal);

        public static int DeskCount => DeskNames.Length;
        private static string Numbered(string stem, int index) => stem + (index + 1).ToString("00");
        public static string ToolName(int index) => Numbered("ST_Tool_", index);
        public static string ClampName(int index) => Numbered("ST_Clamp_", index);
        public static string LampName(int index) => Numbered("ST_Lamp_", index);
        public static string WingName(int index) => Numbered("ST_SolarWing_", index);

        /// <summary>Every anchor the layout reads (the import refuses a model without one of them).</summary>
        public static IEnumerable<string> AnchorNames()
        {
            yield return PadName;
            yield return TurntableName;
            yield return BeamFromName;
            yield return BeamToName;
            yield return HoloName;
            yield return StatusName;
            for (int i = 0; i < ToolPlaces; i++) yield return ToolName(i);
            for (int i = 1; i < DeskNames.Length; i++) yield return DeskNames[i];
            for (int i = 0; i < ArcadePlaces; i++) yield return Numbered("ST_Arcade_", i);
            for (int i = 0; i < CrewPlaces; i++) yield return Numbered("ST_Crew_", i);
            for (int i = 0; i < WindowCount; i++) yield return Numbered("ST_Window_", i);
            foreach (var (anchor, _) in SignNames) yield return anchor;
        }

        /// <summary>Every moving part the station drives by code.</summary>
        public static IEnumerable<string> PartNames()
        {
            yield return TurntableTopName;
            yield return BeamEmitterName;
            yield return DishName;
            for (int i = 0; i < ToolPlaces; i++) { yield return ClampName(i); yield return LampName(i); }
            for (int i = 0; i < WingCount; i++) yield return WingName(i);
            foreach (string arm in new[] { "ST_ArmA_", "ST_ArmB_" })
            foreach (string joint in new[] { "Base", "Shoulder", "Elbow", "Wrist", "Head" })
                yield return arm + joint;
        }

        /// <summary>True when the places come from the station model.</summary>
        public bool FromModel { get; private set; }
        public Pose Pad, Turntable, BeamFrom, BeamTo, Holo, Status;
        public readonly Pose[] Tools = new Pose[ToolPlaces];
        public readonly Pose[] Desks = new Pose[DeskNames.Length];
        public readonly Pose[] Arcades = new Pose[ArcadePlaces];
        public readonly Pose[] Crew = new Pose[CrewPlaces];
        public readonly Pose[] Windows = new Pose[WindowCount];
        public readonly Pose[] Signs = new Pose[SignNames.Length];
        // Parts of the model (null in the stand-in).
        public readonly Transform[] Clamps = new Transform[ToolPlaces], Lamps = new Transform[ToolPlaces], Wings = new Transform[WingCount];
        public Transform TurntableTop, BeamEmitter, Dish;
        public readonly StationArm ArmA = new StationArm(), ArmB = new StationArm();

        /// <summary>
        /// Reads the places from a station model whose root has the station's own frame. Returns null when an anchor is
        /// missing (an old or foreign file): the caller then uses <see cref="Fallback"/>.
        /// </summary>
        public static StationLayout Read(Transform model)
        {
            if (!model) return null;
            var found = new Dictionary<string, Transform>();
            foreach (var child in model.GetComponentsInChildren<Transform>(true))
                if (child.name.StartsWith("ST_", System.StringComparison.Ordinal) && !found.ContainsKey(child.name)) found[child.name] = child;
            foreach (string name in AnchorNames())
                if (!found.ContainsKey(name)) return null;
            Pose At(string name)
            {
                var anchor = found[name];
                return new Pose(model.InverseTransformPoint(anchor.position), Quaternion.Inverse(model.rotation) * anchor.rotation);
            }
            Transform Part(string name) => found.TryGetValue(name, out var part) ? part : null;
            var layout = new StationLayout
            {
                FromModel = true, Pad = At(PadName), Turntable = At(TurntableName), BeamFrom = At(BeamFromName), BeamTo = At(BeamToName),
                Holo = At(HoloName), Status = At(StatusName),
                TurntableTop = Part(TurntableTopName), BeamEmitter = Part(BeamEmitterName), Dish = Part(DishName)
            };
            for (int i = 0; i < ToolPlaces; i++)
            {
                layout.Tools[i] = At(ToolName(i));
                layout.Clamps[i] = Part(ClampName(i));
                layout.Lamps[i] = Part(LampName(i));
            }
            for (int i = 1; i < DeskNames.Length; i++) layout.Desks[i] = At(DeskNames[i]);
            layout.Desks[(int)StationDesk.Tools] = layout.ToolWall();
            for (int i = 0; i < ArcadePlaces; i++) layout.Arcades[i] = At(Numbered("ST_Arcade_", i));
            for (int i = 0; i < CrewPlaces; i++) layout.Crew[i] = At(Numbered("ST_Crew_", i));
            for (int i = 0; i < WindowCount; i++) layout.Windows[i] = At(Numbered("ST_Window_", i));
            for (int i = 0; i < SignNames.Length; i++) layout.Signs[i] = At(SignNames[i].anchor);
            for (int i = 0; i < WingCount; i++) layout.Wings[i] = Part(WingName(i));
            ReadArm(layout.ArmA, "ST_ArmA_", Part);
            ReadArm(layout.ArmB, "ST_ArmB_", Part);
            return layout;
        }

        private static void ReadArm(StationArm arm, string stem, System.Func<string, Transform> part)
        {
            arm.Base = part(stem + "Base");
            arm.Shoulder = part(stem + "Shoulder");
            arm.Elbow = part(stem + "Elbow");
            arm.Wrist = part(stem + "Wrist");
            arm.Head = part(stem + "Head");
        }

        /// <summary>
        /// The stand-in without a model (tests on a bare project, a missing import): one long room along +z with the pad at
        /// its start, the tool mounts on both walls, the desks behind them. Only so that every rule has a place to check.
        /// </summary>
        public static StationLayout Fallback()
        {
            var layout = new StationLayout { Pad = new Pose(Vector3.zero, Quaternion.LookRotation(Vector3.back)) };
            Quaternion fromLeft = Quaternion.LookRotation(Vector3.right), fromRight = Quaternion.LookRotation(Vector3.left);
            for (int i = 0; i < ToolPlaces; i++)
                layout.Tools[i] = new Pose(new Vector3(i % 2 == 0 ? -1.7f : 1.7f, 1.3f, 5 + i / 2 * 1.6f), i % 2 == 0 ? fromLeft : fromRight);
            for (int i = 1; i < DeskNames.Length; i++)
                layout.Desks[i] = new Pose(new Vector3(i % 2 == 0 ? -1.9f : 1.9f, 1.06f, 20 + i * 3), i % 2 == 0 ? fromLeft : fromRight);
            layout.Desks[(int)StationDesk.Tools] = layout.ToolWall();
            layout.Turntable = new Pose(new Vector3(0, .2f, 40), Quaternion.identity);
            layout.BeamFrom = new Pose(new Vector3(-1.5f, 1.4f, 44), fromLeft);
            layout.BeamTo = new Pose(new Vector3(1.5f, 1.4f, 44), fromRight);
            layout.Holo = new Pose(new Vector3(0, .95f, -5), Quaternion.identity);
            layout.Status = new Pose(new Vector3(0, 1.6f, -8), Quaternion.identity);
            for (int i = 0; i < ArcadePlaces; i++) layout.Arcades[i] = new Pose(new Vector3(i == 0 ? -6 : 6, 0, -4), Quaternion.LookRotation(Vector3.forward));
            for (int i = 0; i < CrewPlaces; i++) layout.Crew[i] = new Pose(new Vector3(i == 0 ? -1.8f : 1.8f, 0, -2), Quaternion.identity);
            for (int i = 0; i < WindowCount; i++) layout.Windows[i] = new Pose(new Vector3(0, 1.6f, -10), Quaternion.LookRotation(Vector3.back));
            for (int i = 0; i < SignNames.Length; i++) layout.Signs[i] = new Pose(new Vector3(0, 2.7f, 2 + i), Quaternion.LookRotation(Vector3.back));
            return layout;
        }

        /// <summary>Middle of the tool mounts at their height: the "desk" of the tool wall.</summary>
        private Pose ToolWall()
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < ToolPlaces; i++) sum += Tools[i].position;
            return new Pose(sum / ToolPlaces, Quaternion.identity);
        }

        /// <summary>Station-local centre of a crew member who has just arrived on the pad.</summary>
        public Vector3 Arrival => Pad.position + Vector3.up * StandHeight;

        /// <summary>True if a station-local position stands on the teleporter pad.</summary>
        public bool OnPad(Vector3 local)
        {
            Vector3 d = local - Pad.position;
            return d.y > -.6f && d.y < 2.6f && new Vector2(d.x, d.z).sqrMagnitude < TeleportPad.Radius * TeleportPad.Radius;
        }

        /// <summary>The tool mount nearest to a station-local position within <see cref="ToolReach"/> (floor plane), or -1.</summary>
        public int ToolNear(Vector3 local)
        {
            int best = -1;
            float least = ToolReach * ToolReach;
            for (int i = 0; i < ToolPlaces; i++)
            {
                Vector3 d = local - Tools[i].position;
                float distance = d.x * d.x + d.z * d.z;
                if (distance >= least || Mathf.Abs(d.y) > 3) continue;
                least = distance;
                best = i;
            }
            return best;
        }

        /// <summary>True if a station-local position is close enough to buy at <paramref name="desk"/>.</summary>
        public bool NearDesk(StationDesk desk, Vector3 local)
        {
            if (desk == StationDesk.Tools) return ToolNear(local) >= 0;
            int index = (int)desk;
            return index > 0 && index < Desks.Length && (local - Desks[index].position).sqrMagnitude < DeskReach * DeskReach;
        }

        /// <summary>Station-local point a crew member stands at to use <paramref name="desk"/> (centre of the body).</summary>
        public Vector3 StandAt(StationDesk desk, int place = 0)
        {
            if (desk == StationDesk.Tools)
            {
                // Between the two walls, level with the mount and the one opposite.
                place = Mathf.Clamp(place, 0, ToolPlaces - 1);
                Vector3 middle = (Tools[place & ~1].position + Tools[place | 1].position) * .5f;
                return new Vector3(middle.x, Pad.position.y + StandHeight, middle.z);
            }
            var pose = Desks[Mathf.Clamp((int)desk, 1, Desks.Length - 1)];
            Vector3 spot = pose.position + pose.rotation * Vector3.forward * 1.1f;
            return new Vector3(spot.x, Pad.position.y + StandHeight, spot.z);
        }

        /// <summary>The arcade machine within reach of a station-local position: 1 scrapball, 2 cargo sorter, 0 none.</summary>
        public int ArcadeAt(Vector3 local)
        {
            int best = 0;
            float least = ArcadeReach * ArcadeReach;
            for (int i = 0; i < ArcadePlaces; i++)
            {
                Vector3 d = local - Arcades[i].position;
                float distance = d.x * d.x + d.z * d.z;
                if (distance >= least || Mathf.Abs(d.y) > 3) continue;
                least = distance;
                best = i + 1;
            }
            return best;
        }
    }
}
