using System;
using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Machines
{
    /// <summary>
    /// Body of one mining robot in the scene: spawns its model (joint contract: Tools/Blender/roboter/robot_kit.py), copies the
    /// joint angles of <see cref="RobotMotion"/> to it, and shows status lamp, dust and chips. Host and guest run it alike from
    /// the replicated robot state. Cost follows the distance to the camera: all joints every frame up to
    /// <see cref="FullDistance"/>, joints at a low rate and no foot probing up to <see cref="ReducedDistance"/>, beyond that
    /// only the position. Without a fitting model a simple body moves around.
    /// </summary>
    public sealed class RobotRig : MonoBehaviour
    {
        /// <summary>Camera distances (m) of full and reduced animation.</summary>
        /// <remarks>Not constants: film pictures widen them (#541); the game never changes them.</remarks>
        public static float FullDistance = 80, ReducedDistance = 250;
        private const float ReducedStep = 1 / 14f, FarStep = .25f;

        /// <summary>
        /// World points a robot must not enter (elevator platform, pads …); true = blocked, null = everything is free. Robots
        /// keep their last free place. Set by the scene, reset when play mode starts.
        /// </summary>
        public static Func<Vector3, bool> Occupied;

        /// <summary>A moving part: takes a turn in the axes of the rest pose, also if the import left a rotation on the node.</summary>
        private readonly struct Joint
        {
            public readonly Transform Part;
            /// <summary>Pivot in the rest pose, body space.</summary>
            public readonly Vector3 Rest;
            private readonly Quaternion before, after;

            public Joint(Transform part, Transform root)
            {
                Part = part;
                Rest = root.InverseTransformPoint(part.position);
                Quaternion toRoot = Quaternion.Inverse(root.rotation);
                after = toRoot * part.rotation;
                before = Quaternion.Inverse(toRoot * part.parent.rotation);
            }

            public void Turn(Quaternion turn) => Part.localRotation = before * turn * after;
            public void Turn(float degrees, Vector3 axis) => Turn(RobotIk.Turn(degrees, axis));
        }

        /// <summary>Hydraulic ram: cylinder and rod on two parts that always point at each other.</summary>
        private readonly struct Ram
        {
            public readonly Joint Cylinder, Rod;
            private readonly Vector3 line, axis;

            public Ram(in Joint cylinder, in Joint rod, Vector3 axis)
            {
                Cylinder = cylinder;
                Rod = rod;
                this.axis = axis;
                line = rod.Rest - cylinder.Rest;
            }

            public void Follow(Transform root, in Quaternion cylinderParent, in Quaternion rodParent)
            {
                Vector3 now = root.InverseTransformPoint(Rod.Part.position) - root.InverseTransformPoint(Cylinder.Part.position);
                Cylinder.Turn(RobotIk.Aim(line, RobotIk.Back(cylinderParent) * now, axis), axis);
                Rod.Turn(RobotIk.Aim(line, RobotIk.Back(rodParent) * now, axis), axis);
            }
        }

        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Orange = new Color(.98f, .6f, .16f), Graphite = new Color(.17f, .24f, .27f), Mint = new Color(.38f, .84f, .68f),
            Violet = new Color(.62f, .38f, .95f), Amber = new Color(1f, .72f, .2f), Blue = new Color(.35f, .55f, 1f), Grey = new Color(.55f, .55f, .55f);
        private static Camera view;
        private static float nextView;
        private static int probeFrame = -1, robots;

        private readonly List<Renderer> lamps = new List<Renderer>(3);
        private MiningRobot robot;
        private VoxelPlanet planet;
        private RobotStyle style;
        private RobotMotion motion;
        private Transform model;
        /// <summary>Place of a body without joints in this object (a fitted model is shifted onto its foot), middle of the collider.</summary>
        private Vector3 modelRest;
        private Quaternion modelTurn = Quaternion.identity;
        private float middle;
        private BoxCollider box;
        private MaterialPropertyBlock tint;
        private MiningDebris dust;
        private Color shownLamp = Color.clear;
        private bool jointed, shown = true;
        private int dustPieces, seed, turn;
        private float nextDust, waited;

        // joints of the model
        private Joint body, ring, armUpper, armFore, armHead, tool, hatch, look, drum, blade;
        private bool hasHatch, hasLook;
        private Joint[] hips = new Joint[0], thighs = new Joint[0], shins = new Joint[0], feet = new Joint[0], fans = new Joint[0], whips = new Joint[0];
        private Joint[] wheels = new Joint[0], rounds = new Joint[0];
        private Transform[] runs = new Transform[0];
        private Vector3[] runRest = new Vector3[0];
        private float[] wheelRadius = new float[0];
        private Ram[] armRams = new Ram[0], kneeRams = new Ram[0];
        private int[] armRamKind = new int[0], kneeRamLeg = new int[0];

        /// <summary>Box the player aims at.</summary>
        public Collider Hit => box;
        /// <summary>Everything the body does (tests, diagnostics); null before <see cref="Initialize"/>.</summary>
        public RobotMotion Motion => motion;
        /// <summary>The model follows the joint contract; false = simple body without moving parts.</summary>
        public bool Jointed => jointed;
        /// <summary>Time this robot's animation took in its last frame, and managed allocations while the benchmark counts them.</summary>
        public double LastFrameMs { get; private set; }
        public int LastFrameAllocations { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Occupied = null;
            view = null;
            nextView = 0;
            probeFrame = -1;
            robots = 0;
        }

        // ------------------------------------------------------------------ set-up

        /// <summary>Call once. The robot stays invisible until it is placed (<see cref="Deploy"/> or <see cref="Settle"/>).</summary>
        public void Initialize(MiningRobot robot, VoxelPlanet planet, ModelLibrary models, Material finish)
        {
            this.robot = robot ?? throw new ArgumentNullException(nameof(robot));
            this.planet = planet ? planet : throw new ArgumentNullException(nameof(planet));
            seed = ++robots * 101 + (int)robot.Spec.Class;
            turn = robots;
            style = RobotStyle.Of(robot.Spec.Class);
            tint = new MaterialPropertyBlock();
            var measure = Build(models, finish);
            var size = robot.Spec.BodySize;
            box = gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, size.y * .5f, middle);
            box.size = size;
            motion = new RobotMotion(robot, style, measure, new RobotGround(planet.Data, planet.CellSize, style.Headroom), seed) { Blocked = Blocked };
            dust = new GameObject("Staub").AddComponent<MiningDebris>();
            dust.transform.SetParent(transform, false);
            dust.transform.localScale = Vector3.one * style.Chips;
            dust.Prepare(null);
            Show(false);
        }

        private bool Blocked(Vector3 local)
        {
            var occupied = Occupied;
            return occupied != null && occupied(planet.transform.TransformPoint(local));
        }

        /// <summary>Spawns the model and measures it; a missing or foreign model becomes a body without moving joints.</summary>
        private RobotMeasure Build(ModelLibrary models, Material finish)
        {
            var spec = robot.Spec;
            model = models ? models.Spawn(spec.Model, transform, finish) : null;
            if (model)
            {
                var parts = new Dictionary<string, Transform>();
                foreach (var part in model.GetComponentsInChildren<Transform>(true))
                    if (!parts.ContainsKey(part.name)) parts.Add(part.name, part);
                foreach (var animator in model.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
                var measure = new RobotMeasure();
                if (Bind(parts, measure))
                {
                    jointed = true;
                    middle = Middle();
                    return measure;
                }
                Debug.LogWarning($"{spec.Model}: Das Modell hat nicht alle Gelenke (Tools/Blender/roboter/robot_kit.py). Der Roboter bewegt sich ohne sie.");
                model.gameObject.SetActive(false);
                Destroy(model.gameObject);
                model = MachineModels.SpawnFitted(models, spec.Model, transform, finish, spec.BodySize, out _);
            }
            if (!model) model = Simple(finish);
            float height = spec.BodySize.y;
            lamps.Clear();
            lamps.Add(FieldProps.Part(model.parent, "Statusleuchte", PrimitiveType.Sphere, Vector3.up * (height * 1.04f),
                Vector3.one * Mathf.Max(.16f, height * .1f), Mint, finish).GetComponent<Renderer>());
            lamps[0].transform.SetParent(model, true);
            modelRest = model.localPosition;
            modelTurn = model.localRotation;
            return new RobotMeasure();
        }

        /// <summary>Middle of the model along its length: the sweeper's drum reaches farther than its rear.</summary>
        private float Middle()
        {
            float low = float.MaxValue, high = float.MinValue;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                var bounds = filter.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3((k & 1) * 2 - 1, (k & 2) - 1, (k & 4) * .5f - 1));
                    float z = transform.InverseTransformPoint(filter.transform.TransformPoint(corner)).z;
                    low = Mathf.Min(low, z);
                    high = Mathf.Max(high, z);
                }
            }
            return high > low ? (low + high) * .5f : 0;
        }

        private Transform Simple(Material finish)
        {
            Vector3 size = robot.Spec.BodySize;
            var frame = new GameObject("Ersatzkörper").transform;
            frame.SetParent(transform, false);
            FieldProps.Part(frame, "Rumpf", PrimitiveType.Cube, Vector3.up * size.y * .6f, Vector3.Scale(size, new Vector3(.62f, .4f, .62f)), Orange, finish);
            for (int i = 0; i < 4; i++)
                FieldProps.Part(frame, "Bein", PrimitiveType.Cube, Vector3.Scale(size, new Vector3(i % 2 == 0 ? -.3f : .3f, .22f, i < 2 ? -.3f : .3f)),
                    Vector3.Scale(size, new Vector3(.11f, .44f, .11f)), Graphite, finish);
            FieldProps.Part(frame, "Grabarm", PrimitiveType.Cylinder, Vector3.Scale(size, new Vector3(0, .5f, .45f)),
                new Vector3(size.x * .17f, size.y * .24f, size.x * .17f), Violet, finish).transform.localRotation = Quaternion.Euler(70, 0, 0);
            return frame;
        }

        /// <summary>Finds and measures every joint of the contract. False if a needed part is missing.</summary>
        private bool Bind(Dictionary<string, Transform> parts, RobotMeasure measure)
        {
            if (!Take(parts, "Rumpf", out body) || !parts.TryGetValue("Statusleuchte", out var lamp)) return false;
            foreach (string suffix in new[] { "", "__L1", "__L2" })
                if (parts.TryGetValue("Statusleuchte" + suffix, out var level) && level.TryGetComponent(out Renderer renderer)) lamps.Add(renderer);
            hasHatch = Take(parts, "Klappe", out hatch);
            hasLook = Take(parts, "Sensorkopf", out look);
            if (hasLook)
            {
                measure.Head = look.Rest;
                measure.HeadOnRing = parts.TryGetValue("Drehkranz", out var turret) && look.Part.IsChildOf(turret);
            }
            fans = Row(parts, "Luefter");
            whips = Row(parts, "Antenne");
            if (!parts.TryGetValue("Spitze", out var tip)) return false;
            return (style.Tracked ? BindTracks(parts, measure) : BindWalker(parts, measure, transform.InverseTransformPoint(tip.position))) && lamp;
        }

        private bool Take(Dictionary<string, Transform> parts, string part, out Joint joint)
        {
            bool found = parts.TryGetValue(part, out var node) && node.parent;
            joint = found ? new Joint(node, transform) : default;
            return found;
        }

        /// <summary>Parts name0, name1 … up to the first missing number.</summary>
        private Joint[] Row(Dictionary<string, Transform> parts, string part)
        {
            var row = new List<Joint>();
            while (Take(parts, part + row.Count, out var joint)) row.Add(joint);
            return row.ToArray();
        }

        private bool BindWalker(Dictionary<string, Transform> parts, RobotMeasure measure, Vector3 tip)
        {
            hips = Row(parts, "Huefte");
            thighs = Row(parts, "Oberschenkel");
            shins = Row(parts, "Unterschenkel");
            feet = Row(parts, "Fuss");
            int legs = robot.Spec.Class == RobotClass.Giant ? 4 : 6;
            if (hips.Length != legs || thighs.Length != legs || shins.Length != legs || feet.Length != legs) return false;
            measure.Legs = new LegBones[legs];
            for (int i = 0; i < legs; i++) measure.Legs[i] = new LegBones(hips[i].Rest, thighs[i].Rest, shins[i].Rest, feet[i].Rest);
            if (!Take(parts, "Drehkranz", out ring) || !Take(parts, "Arm0", out armUpper) || !Take(parts, "Arm1", out armFore) ||
                !Take(parts, "Kopf", out armHead) || !Take(parts, "Bohrkopf", out tool)) return false;
            measure.HasArm = true;
            measure.Arm = new ArmBones(ring.Rest, armUpper.Rest, armFore.Rest, armHead.Rest, tip, style.HeadLow, style.HeadHigh, style.MaxSlew);

            // Rams on a thigh belong to its knee, all others to the arm: their parents tell which turns they ride on.
            Joint[] cylinders = Row(parts, "Zylinder"), rods = Row(parts, "Stange");
            var arm = new List<Ram>();
            var knees = new List<Ram>();
            var kinds = new List<int>();
            var owners = new List<int>();
            for (int k = 0; k < Mathf.Min(cylinders.Length, rods.Length); k++)
            {
                int leg = Array.FindIndex(thighs, t => t.Part == cylinders[k].Part.parent);
                if (leg >= 0)
                {
                    knees.Add(new Ram(in cylinders[k], in rods[k], measure.Legs[leg].Pitch));
                    owners.Add(leg);
                    continue;
                }
                arm.Add(new Ram(in cylinders[k], in rods[k], Vector3.right));
                kinds.Add(ArmLink(cylinders[k].Part.parent) * 4 + ArmLink(rods[k].Part.parent));
            }
            armRams = arm.ToArray();
            kneeRams = knees.ToArray();
            armRamKind = kinds.ToArray();
            kneeRamLeg = owners.ToArray();
            return true;
        }

        /// <summary>0 = slewing ring, 1 = upper arm, 2 = fore arm, 3 = head.</summary>
        private int ArmLink(Transform part) => part == armHead.Part ? 3 : part == armFore.Part ? 2 : part == armUpper.Part ? 1 : 0;

        private bool BindTracks(Dictionary<string, Transform> parts, RobotMeasure measure)
        {
            if (!Take(parts, "Schild", out blade) || !Take(parts, "Walzenarm", out drum) || !Take(parts, "Walze", out tool)) return false;
            runs = new Transform[4];
            runRest = new Vector3[4];
            rounds = new Joint[4];
            var all = new List<Joint>();
            var radii = new List<float>();
            for (int s = 0; s < 2; s++)
            {
                string side = s == 0 ? "L" : "R";
                if (!parts.TryGetValue("KetteUnten_" + side, out runs[s * 2]) || !parts.TryGetValue("KetteOben_" + side, out runs[s * 2 + 1]) ||
                    !Take(parts, "KetteVorn_" + side, out rounds[s * 2]) || !Take(parts, "KetteHinten_" + side, out rounds[s * 2 + 1])) return false;
                var row = Row(parts, "Rad_" + side);
                if (row.Length != 5) return false;
                for (int i = 0; i < 5; i++)
                {
                    all.Add(row[i]);
                    radii.Add(i == 0 || i == 4 ? RobotIk.TrackRadius : .15f);
                }
            }
            for (int i = 0; i < 4; i++) runRest[i] = runs[i].localPosition;
            wheels = all.ToArray();
            wheelRadius = radii.ToArray();
            measure.Gauge = Mathf.Max(.2f, Mathf.Abs(rounds[2].Rest.x));
            measure.TrackEnd = Mathf.Max(.3f, rounds[0].Rest.z + .12f);
            // Rams 0/1 move the blade, 2/3 the drum arm; every cylinder sits on the hull.
            Joint[] cylinders = Row(parts, "Zylinder"), rods = Row(parts, "Stange");
            armRams = new Ram[Mathf.Min(cylinders.Length, rods.Length)];
            armRamKind = new int[armRams.Length];
            for (int k = 0; k < armRams.Length; k++)
            {
                armRams[k] = new Ram(in cylinders[k], in rods[k], Vector3.right);
                armRamKind[k] = rods[k].Part.parent == blade.Part ? 0 : 1;
            }
            return true;
        }

        // ------------------------------------------------------------------ places

        /// <summary>The player just placed or moved the robot: it sets itself up where it was put.</summary>
        public void Deploy()
        {
            if (motion == null) return;
            motion.Deploy();
            Reset();
        }

        /// <summary>The robot stands at its current working place at once (load, join).</summary>
        public void Settle()
        {
            if (motion == null) return;
            motion.Settle();
            Reset();
        }

        private void Reset()
        {
            dustPieces = motion.Pieces;
            waited = 0;
            Show(robot.Placed);
            if (!robot.Placed) return;
            Stand();
            Apply();
            Light();
        }

        private void Show(bool visible)
        {
            if (shown == visible) return;
            shown = visible;
            if (model) model.gameObject.SetActive(visible);
            box.enabled = visible;
        }

        // ------------------------------------------------------------------ frame

        private void Update()
        {
            if (motion == null) return;
            long started = FrameMeter.Begin();
            Tick(Time.deltaTime);
            LastFrameMs = FrameMeter.End(started, out int allocated);
            LastFrameAllocations = allocated;
        }

        private void Tick(float dt)
        {
            Show(robot.Placed);
            if (!robot.Placed) return;
            if (probeFrame != Time.frameCount)
            {
                probeFrame = Time.frameCount;
                RobotGround.Refill();
                if (!view || !view.isActiveAndEnabled || Time.unscaledTime >= nextView)
                {
                    nextView = Time.unscaledTime + 1;
                    view = Camera.main;
                }
            }
            // Without a camera (tests, dedicated runs) everything runs in full.
            float distance = view ? Vector3.Distance(view.transform.position, transform.position) - robot.Spec.BodySize.z : 0;
            waited += dt;
            if (distance <= FullDistance)
            {
                motion.Drive(dt, true);
                motion.Pose(dt, true);
                waited = 0;
                Stand();
                Apply();
                Dust();
            }
            else if (distance <= ReducedDistance)
            {
                motion.Drive(dt, false);
                Stand();
                if (waited >= ReducedStep)
                {
                    motion.Pose(Mathf.Min(waited, .3f), false);
                    waited = 0;
                    Apply();
                }
            }
            else
            {
                if (waited < FarStep + (turn & 7) * .01f) return;
                motion.Drive(waited, false);
                waited = 0;
                Stand();
            }
            Light();
        }

        private void Stand()
        {
            var frame = planet.transform;
            transform.SetPositionAndRotation(frame.TransformPoint(motion.Position), frame.rotation * motion.Heading);
        }

        /// <summary>Copies the joint angles to the model.</summary>
        private void Apply()
        {
            if (!jointed)
            {
                model.localPosition = motion.BodyTurn * modelRest + motion.BodyOffset;
                model.localRotation = motion.BodyTurn * modelTurn;
                return;
            }
            Quaternion turned = motion.BodyTurn;
            body.Part.position = transform.TransformPoint(turned * body.Rest + motion.BodyOffset);
            body.Turn(turned);
            if (hasHatch) hatch.Turn(motion.Hatch, Vector3.right);
            if (hasLook) look.Turn(RobotIk.Turn(motion.LookYaw, Vector3.up) * RobotIk.Turn(motion.LookPitch, Vector3.right));
            for (int i = 0; i < fans.Length; i++) fans[i].Turn((i & 1) == 0 ? motion.FanTurn : -motion.FanTurn, Vector3.up);
            for (int i = 0; i < whips.Length; i++)
                whips[i].Turn(RobotIk.Turn(motion.AntennaX * (1 - .15f * i), Vector3.right) * RobotIk.Turn(motion.AntennaZ * (1 + .2f * i), Vector3.forward));
            if (style.Tracked) ApplyTracks(turned);
            else ApplyWalker(turned);
        }

        private void ApplyWalker(Quaternion turned)
        {
            var bones = motion.Measure.Legs;
            for (int i = 0; i < hips.Length; i++)
            {
                var pose = motion.Legs[i];
                Vector3 pitch = bones[i].Pitch;
                hips[i].Turn(pose.Swing, Vector3.up);
                thighs[i].Turn(pose.Thigh, pitch);
                shins[i].Turn(pose.Shin, pitch);
                feet[i].Turn(motion.Feet[i]);
            }
            for (int k = 0; k < kneeRams.Length; k++)
            {
                int leg = kneeRamLeg[k];
                var pose = motion.Legs[leg];
                Vector3 pitch = bones[leg].Pitch;
                Quaternion hip = turned * RobotIk.Turn(pose.Swing, Vector3.up);
                kneeRams[k].Follow(transform, hip * RobotIk.Turn(pose.Thigh, pitch), hip * RobotIk.Turn(pose.Thigh + pose.Shin, pitch));
            }
            var arm = motion.Arm;
            motion.Measure.Arm.Turns(in arm, out float upper, out float fore, out float head);
            ring.Turn(arm.Slew, Vector3.up);
            armUpper.Turn(upper, Vector3.right);
            armFore.Turn(fore, Vector3.right);
            armHead.Turn(head, Vector3.right);
            tool.Turn(motion.ToolTurn, robot.Spec.Class == RobotClass.Giant ? Vector3.right : Vector3.forward);
            Quaternion slewed = turned * RobotIk.Turn(arm.Slew, Vector3.up);
            for (int k = 0; k < armRams.Length; k++)
                armRams[k].Follow(transform, slewed * Link(armRamKind[k] / 4, upper, fore, head), slewed * Link(armRamKind[k] % 4, upper, fore, head));
        }

        /// <summary>Turn of an arm part against the slewing ring.</summary>
        private static Quaternion Link(int part, float upper, float fore, float head) =>
            RobotIk.Turn((part > 0 ? upper : 0) + (part > 1 ? fore : 0) + (part > 2 ? head : 0), Vector3.right);

        private void ApplyTracks(Quaternion turned)
        {
            blade.Turn(motion.Blade, Vector3.right);
            drum.Turn(motion.Drum, Vector3.right);
            tool.Turn(motion.ToolTurn, Vector3.right);
            for (int s = 0; s < 2; s++)
            {
                float shift = s == 0 ? motion.ShiftLeft : motion.ShiftRight, way = s == 0 ? motion.WayLeft : motion.WayRight;
                runs[s * 2].localPosition = runRest[s * 2] + Vector3.back * shift;
                runs[s * 2 + 1].localPosition = runRest[s * 2 + 1] + Vector3.forward * shift;
                float round = shift / RobotIk.TrackRadius * Mathf.Rad2Deg;
                rounds[s * 2].Turn(round, Vector3.right);
                rounds[s * 2 + 1].Turn(round, Vector3.right);
                for (int i = 0; i < 5; i++)
                    wheels[s * 5 + i].Turn(way / wheelRadius[s * 5 + i] * Mathf.Rad2Deg % 360, Vector3.right);
            }
            Quaternion lifted = turned * RobotIk.Turn(motion.Blade, Vector3.right), milled = turned * RobotIk.Turn(motion.Drum, Vector3.right);
            for (int k = 0; k < armRams.Length; k++) armRams[k].Follow(transform, turned, armRamKind[k] == 0 ? lifted : milled);
        }

        // ------------------------------------------------------------------ lamp and dust

        /// <summary>Colour of the status lamp for a status (HUD colours of the robots).</summary>
        public static Color LampColor(RobotStatus status) => status switch
        {
            RobotStatus.Working => Mint,
            RobotStatus.Backlog => Amber,
            RobotStatus.NoTaker => Violet,
            RobotStatus.Finished => Blue,
            RobotStatus.AtCore => Blue,
            RobotStatus.Shared => Blue,
            RobotStatus.FinishedWithRest => Orange,
            _ => Grey
        };

        private void Light()
        {
            var status = robot.Status;
            float time = Time.time + seed * .37f, bright = 1;
            // At work a gentle pulse, waiting for a taker a clear blinking, otherwise steady.
            if (status == RobotStatus.Working) bright = .84f + .16f * Mathf.Sin(time * 3.4f);
            else if (status == RobotStatus.Backlog) bright = time % 1.1f < .6f ? 1 : .22f;
            else if (status == RobotStatus.NoTaker) bright = time % .7f < .38f ? 1 : .18f;
            else if (status == RobotStatus.Stopped) bright = .7f;
            Color color = LampColor(status) * (bright * (.08f + .92f * motion.Lamp));
            color.a = 1;
            if (Mathf.Abs(color.r - shownLamp.r) + Mathf.Abs(color.g - shownLamp.g) + Mathf.Abs(color.b - shownLamp.b) < .02f && shownLamp.a > 0) return;
            shownLamp = color;
            tint.SetColor(TintId, color);
            for (int i = 0; i < lamps.Count; i++) if (lamps[i]) lamps[i].SetPropertyBlock(tint);
        }

        /// <summary>Chips in the colour of the rock while the tool cuts, a bigger burst when a piece is done.</summary>
        private void Dust()
        {
            bool done = motion.Pieces != dustPieces;
            dustPieces = motion.Pieces;
            if (!done && (motion.Contact < .5f || Time.time < nextDust || Time.deltaTime <= 0)) return;
            nextDust = Time.time + style.ChipSeconds * UnityEngine.Random.Range(.7f, 1.4f);
            Vector3 local = motion.WorkPoint;
            if (local.sqrMagnitude < 1) return;
            var material = planet.Data.MaterialAt(Vector3Int.FloorToInt((local - local.normalized * .6f) / planet.CellSize));
            if (material == MaterialId.None && !done) return;
            if (material == MaterialId.None) material = MaterialId.Stone;
            Vector3 up = transform.up, point = planet.transform.TransformPoint(local);
            for (int i = 0; i < (done ? 4 : 1); i++)
            {
                // Over the width of drum and wheel; a finished piece throws up dust all around.
                float spread = done ? style.Side * 1.6f : style.Tracked ? style.Side : style.Side * .25f;
                Vector3 side = transform.right * UnityEngine.Random.Range(-spread, spread) +
                    transform.forward * (style.Tracked && !done ? 0 : UnityEngine.Random.Range(-spread, spread) * .5f);
                dust.Burst(point + side, (up - transform.forward * .3f).normalized, up, material);
            }
        }
    }
}
