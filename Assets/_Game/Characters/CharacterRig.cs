using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>What the upper body does (animator layer "Upper").</summary>
    public enum UpperAction { None = 0, Hold = 1, Drill = 2 }

    /// <summary>One-shot gestures of the upper body (the order is the network code in <c>ExpeditionCrew</c>, never reorder).</summary>
    public enum Gesture { Switch, Interact, Deliver, Wave, Clap, Point, Shrug, HighFive }

    /// <summary>
    /// An emote that is held (animator parameter "Emote" for the whole-body loops; the numbers are the network code in
    /// <c>Fun.EmoteCode</c>, never reorder): dancing, sitting on the ground, sitting on a seat, cheering, playing at a table.
    /// </summary>
    public enum Emote { None = 0, Dance = 1, SitGround = 2, SitSeat = 3, Cheer = 4, Play = 5 }

    /// <summary>Whole-body mode (animator parameter "Mode"): on foot, swimming, riding a vehicle, climbing up a rock face, climbing
    /// under a rock ceiling (#571).</summary>
    public enum BodyMode { Ground = 0, Swim = 1, Ride = 2, Climb = 3, Hang = 4 }

    /// <summary>
    /// Root of a miner prefab (PF_PlayerCharacter_&lt;Name&gt;, origin between the feet, local up = the player's up): drives
    /// the pixel face, the backpack contents, the held tool and the animator. Everything per player goes through
    /// MaterialPropertyBlocks on the shared materials, and only when it changed (face revision, pack revision, tool).
    /// Motion comes from the poses it observes (<see cref="Observe"/>), so it needs no extra network data and works in
    /// any frame (planet or station-local). Locomotion plays at the real speed (<see cref="GaitBlend"/>), the feet follow
    /// the ground (<see cref="FootPlanting"/>) and the held tool moves like the first-person one. Runs after everything
    /// that places a miner in LateUpdate (ExpeditionCrew 0, TitleShow 210).
    /// </summary>
    [DefaultExecutionOrder(300)]
    public sealed class CharacterRig : MonoBehaviour
    {
        public const string VisorShader = "Planet Harvest/Character Pixel Face";
        public const string PackShader = "Planet Harvest/Character Pack";

        private static readonly int FaceTexId = Shader.PropertyToID("_FaceTex");
        private static readonly int FaceSizeId = Shader.PropertyToID("_FaceSize");
        private static readonly int FaceRectId = Shader.PropertyToID("_FaceRect");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int LumpColorsId = Shader.PropertyToID("_LumpColors");
        private static readonly int ForwardId = Animator.StringToHash("Forward");
        private static readonly int SideId = Animator.StringToHash("Side");
        private static readonly int PaceId = Animator.StringToHash("Pace");
        private static readonly int AirId = Animator.StringToHash("Air");
        private static readonly int UpperId = Animator.StringToHash("Upper");
        private static readonly int CheerId = Animator.StringToHash("Cheer");
        private static readonly int ModeId = Animator.StringToHash("Mode");
        private static readonly int EmoteId = Animator.StringToHash("Emote");
        private static readonly int[] GestureIds =
        {
            Animator.StringToHash("Switch"), Animator.StringToHash("Interact"), Animator.StringToHash("Deliver"),
            Animator.StringToHash("Wave"), Animator.StringToHash("Clap"), Animator.StringToHash("Point"),
            Animator.StringToHash("Shrug"), Animator.StringToHash("HighFive")
        };

        [SerializeField] private Vector4 faceRect = new Vector4(.1485f, .12f, .8515f, .92f);
        [Tooltip("Tempo und Dauer der Laufclips (Blender-Manifest, Editor/CharacterAssetBuilder).")]
        [SerializeField] private GaitSet gait = GaitSet.Contract;
        [Tooltip("Höhe von Knöchel und Fußballen über der Sohle in der Ruhepose (Meter).")]
        [SerializeField] private Vector2 soleRest = new Vector2(.17f, .05f);

        private Animator animator;
        private Renderer[] bodies;
        private int[] visorSlot, packSlot;
        private MaterialPropertyBlock faceBlock, packBlock;
        private Texture2D faceTexture;
        private readonly Color32[] faceBuffer = new Color32[PixelFace.PixelCount];
        private readonly Vector4[] lumpColors = new Vector4[PackDisplay.Lumps];
        private readonly PackDisplay pack = new PackDisplay();
        private PixelFace shownFace;
        private int shownRevision = -1, packRevision = -1;
        private long packCapacity = -1;
        private bool ready;

        private Transform model;
        private GameObject[] tools;
        private int heldTool = -1;
        private ModelLibrary toolLibrary;
        private Material toolFinish;
        // inner motion of the held tools (null: model without a rig)
        private ToolRig[] toolRigs;
        private ToolRigBinding[] toolBindings;
        private float[] toolHidden;
        private float toolClock, nextStrike;
        private UpperAction upper;
        // state of the held tool as its owner reports it
        private int toolLevel;
        private bool toolAims, toolOut;

        // observed motion (frame of the poses: planet or station-local)
        private Vector3 lastPosition, velocity;
        private bool observed;
        private float lastChange, interval = .1f, airborne, grounded;
        private Vector3 lagOffset;
        private Quaternion shownRotation = Quaternion.identity;
        private bool shownRotationSet;
        /// <summary>Wanted and shown speed along the body's forward and right (m/s).</summary>
        private float forward, side, shownForward, shownSide;
        private float usualSpeed;
        private int air;
        private BodyMode mode;
        private Emote emote;
        private bool driven, contactKnown, contact;
        private RockHold rock;
        private float rise;

        private FootPlanting feet;
        private Renderer nearest;
        private bool plantFeet = true, plantAlways;

        public Transform ToolSocket { get; private set; }
        public Transform HelmetSocket { get; private set; }
        public Transform BackpackSocket { get; private set; }
        public Transform Head { get; private set; }
        public Animator Animator => animator;
        public PackDisplay Pack => pack;
        public Vector4 FaceRect => faceRect;
        public Texture2D FaceTexture => faceTexture;
        public GaitSet Gait => gait;
        /// <summary>Height of ankle and ball above the sole in the rest pose.</summary>
        public Vector2 SoleRest => soleRest;
        /// <summary>How far the feet follow the ground right now (0 = clip only, 1 = fully).</summary>
        public float FootWeight => feet != null ? feet.Weight : 0;
        /// <summary>Inner motion of the tool in the hand; null for an empty hand or a model without a rig.</summary>
        public ToolRig HeldRig => toolRigs != null && heldTool >= 0 && heldTool < toolRigs.Length ? toolRigs[heldTool] : null;
        /// <summary>Time step of the animator (the title and the character screen run while the game time stands still).</summary>
        private float FrameTime => animator && animator.updateMode == AnimatorUpdateMode.UnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        private void Awake() => Setup();

        public void Configure(Vector4 rect)
        {
            faceRect = rect;
            if (ready) PushFace();
        }

        private void Setup()
        {
            if (ready) return;
            ready = true;
            animator = GetComponentInChildren<Animator>(true);
            model = animator ? animator.transform : transform.childCount > 0 ? transform.GetChild(0) : transform;
            ToolSocket = ModelLibrary.Find(transform, "ToolSocket");
            HelmetSocket = ModelLibrary.Find(transform, "HelmetSocket");
            BackpackSocket = ModelLibrary.Find(transform, "BackpackSocket");
            Head = ModelLibrary.Find(transform, "Head");
            bodies = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            visorSlot = new int[bodies.Length];
            packSlot = new int[bodies.Length];
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i].name.EndsWith("LOD0", System.StringComparison.Ordinal)) nearest = bodies[i];
                visorSlot[i] = packSlot[i] = -1;
                var materials = bodies[i].sharedMaterials;
                for (int m = 0; m < materials.Length; m++)
                {
                    var shader = materials[m] ? materials[m].shader : null;
                    if (!shader) continue;
                    if (shader.name == VisorShader) visorSlot[i] = m;
                    else if (shader.name == PackShader) packSlot[i] = m;
                }
            }
            faceBlock = new MaterialPropertyBlock();
            packBlock = new MaterialPropertyBlock();
            faceTexture = new Texture2D(PixelFace.Width, PixelFace.Height, TextureFormat.RGBA32, false, false)
            {
                name = "Pixelgesicht", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0
            };
            faceTexture.SetPixels32(faceBuffer);
            faceTexture.Apply(false, false);
            PushFace();
            SetPack(null, 1);
            if (!gait.Valid) gait = GaitSet.Contract;
            if (animator && Application.isPlaying) feet = new FootPlanting(model, soleRest.x, soleRest.y);
            if (animator)
            {
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            }
        }

        /// <summary>Shows a face; the texture is rewritten only when the face or its revision changed.</summary>
        public void SetFace(PixelFace face)
        {
            Setup();
            if (face == null) return;
            if (face == shownFace && face.Revision == shownRevision) return;
            shownFace = face;
            shownRevision = face.Revision;
            face.WriteTexture(faceBuffer);
            faceTexture.SetPixels32(faceBuffer);
            faceTexture.Apply(false, false);
            PushFace();
        }

        private void PushFace()
        {
            faceBlock.SetTexture(FaceTexId, faceTexture);
            faceBlock.SetVector(FaceSizeId, new Vector4(PixelFace.Width, PixelFace.Height, 0, 0));
            faceBlock.SetVector(FaceRectId, faceRect);
            for (int i = 0; i < bodies.Length; i++)
                if (visorSlot[i] >= 0) bodies[i].SetPropertyBlock(faceBlock, visorSlot[i]);
        }

        /// <summary>Backpack contents from a real pack; nothing happens while its revision and capacity stay.</summary>
        public void SetPack(HarvestInventory inventory)
        {
            Setup();
            if (inventory == null) return;
            if (inventory.Revision == packRevision && inventory.Capacity == packCapacity) return;
            packRevision = inventory.Revision;
            packCapacity = inventory.Capacity;
            if (pack.Update(inventory)) PushPack();
        }

        /// <summary>Backpack contents from amounts per material (previews, tests).</summary>
        public void SetPack(long[] amounts, long capacity)
        {
            Setup();
            packRevision = -1;
            if (pack.Update(amounts, capacity) || packCapacity < 0) PushPack();
            packCapacity = capacity;
        }

        private void PushPack()
        {
            for (int i = 0; i < lumpColors.Length; i++)
            {
                var c = pack.Colors[i];
                lumpColors[i] = new Vector4(c.r / 255f, c.g / 255f, c.b / 255f, 1);
            }
            packBlock.SetFloat(FillId, pack.Fill);
            packBlock.SetVectorArray(LumpColorsId, lumpColors);
            for (int i = 0; i < bodies.Length; i++)
                if (packSlot[i] >= 0) bodies[i].SetPropertyBlock(packBlock, packSlot[i]);
        }

        /// <summary>
        /// Shows <paramref name="tool"/> in the right hand (-1 = empty hand). Hand models come from the same library as the
        /// first-person tools and are created once per tool.
        /// </summary>
        public void HoldTool(int tool, ModelLibrary models, Material finish)
        {
            Setup();
            if (tool == heldTool || !ToolSocket) return;
            if (tools == null) tools = new GameObject[MiningTools.Count];
            if (toolRigs == null)
            {
                toolRigs = new ToolRig[tools.Length];
                toolBindings = new ToolRigBinding[tools.Length];
                toolHidden = new float[tools.Length];
            }
            if (heldTool >= 0 && heldTool < tools.Length && tools[heldTool])
            {
                tools[heldTool].SetActive(false);
                toolHidden[heldTool] = toolClock;
            }
            heldTool = tool;
            if (tool < 0 || tool >= tools.Length) return;
            if (!tools[tool])
            {
                toolLibrary = models ? models : toolLibrary;
                toolFinish = finish ? finish : toolFinish;
                var holder = new GameObject(MiningTools.Spec((MiningTool)tool).Name);
                holder.transform.SetParent(ToolSocket, false);
                var (handModel, scale) = FieldEquipment.HandModel((MiningTool)tool);
                var rig = ToolRigs.For(handModel);
                var instance = toolLibrary ? toolLibrary.Spawn(handModel, holder.transform, toolFinish) : null;
                if (!instance)
                    FieldProps.Part(holder.transform, "Werkzeug", PrimitiveType.Cube, new Vector3(0, 0, .12f), new Vector3(.08f, .1f, .3f),
                        new Color(.3f, .32f, .35f), toolFinish ? toolFinish : FieldProps.Finish());
                // The socket follows the fist in the character's hold pose: the tool points along the body's forward.
                holder.transform.localScale = Vector3.one * (rig != null ? rig.HandScale : scale) * HandToolScale;
                holder.transform.localRotation = Quaternion.Euler(rig != null ? rig.HandEuler : Vector3.zero);
                foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                tools[tool] = holder;
                if (instance && rig != null)
                {
                    // as in the first person (FieldEquipment): the idle pose hides the effect parts of the model
                    toolRigs[tool] = FieldEquipment.CreateRig((MiningTool)tool, rig, toolLevel);
                    toolBindings[tool] = new ToolRigBinding(rig, instance);
                }
            }
            tools[tool].SetActive(true);
            nextStrike = toolClock;
            if (toolRigs[tool] == null) return;
            toolRigs[tool].Reset(toolClock - toolHidden[tool]);
            toolBindings[tool].Apply(toolRigs[tool]);
        }

        /// <summary>First-person hand tools are sized for the camera; on the body they are a little smaller.</summary>
        public const float HandToolScale = .9f;

        /// <summary>
        /// Moves the parts of the held tool. Poses only say "working", so uses are struck at the tool's own pace for as
        /// long as the miner works. Preparation and a swarm or charge that is out come with the poses
        /// (<see cref="SetToolState"/>).
        /// </summary>
        private void MoveTool(float dt)
        {
            toolClock += dt;
            var rig = HeldRig;
            if (rig == null || dt <= 0) return;
            rig.Aim(toolAims);
            rig.Busy = toolOut;
            if (upper == UpperAction.Drill && toolClock >= nextStrike)
            {
                rig.Recharge = HandToolCatalog.Stage((MiningTool)heldTool, toolLevel).RepeatSeconds;
                rig.Strike();
                nextStrike = toolClock + Mathf.Max(.05f, rig.Recharge);
            }
            rig.Step(dt);
            if (Seen()) toolBindings[heldTool].Apply(rig);
        }

        /// <summary>
        /// What the held tool does beyond cutting: its bought stage (recharge time), held ready (charging, planned tunnel),
        /// its swarm or thrown charge still out. Figures nobody tells anything (title, lobby) keep a resting tool.
        /// </summary>
        public void SetToolState(int level, bool aims, bool isOut)
        {
            toolLevel = level;
            toolAims = aims;
            toolOut = isOut;
        }

        private bool Seen()
        {
            for (int i = 0; i < bodies.Length; i++) if (bodies[i].isVisible) return true;
            return false;
        }

        public void SetUpper(UpperAction action)
        {
            Setup();
            upper = action;
            if (animator && animator.isActiveAndEnabled) animator.SetInteger(UpperId, (int)action);
        }

        public void Play(Gesture gesture)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetTrigger(GestureIds[(int)gesture]);
        }

        /// <summary>Swimming and riding replace the walk cycle (swimming strokes follow the forward speed).</summary>
        public void SetMode(BodyMode newMode)
        {
            Setup();
            mode = newMode;
            if (animator && animator.isActiveAndEnabled) animator.SetInteger(ModeId, (int)newMode);
        }

        public void SetCheer(bool cheer)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetBool(CheerId, cheer);
        }

        /// <summary>The held emote right now.</summary>
        public Emote Emote => emote;

        /// <summary>
        /// Holds an emote until it is set back to none. The whole-body loops (dance, sitting) replace the walk cycle and
        /// let the feet go; cheering uses the cheer state; playing at a table only raises the hands (the caller sets the
        /// upper body). Only on the ground: swimming and riding win.
        /// </summary>
        public void SetEmote(Emote value)
        {
            Setup();
            if (value == emote) return;
            bool cheered = emote == Emote.Cheer;
            emote = value;
            if (!animator || !animator.isActiveAndEnabled) return;
            animator.SetInteger(EmoteId, BodyLoop(value) ? (int)value : 0);
            if (cheered != (value == Emote.Cheer)) animator.SetBool(CheerId, value == Emote.Cheer);
        }

        /// <summary>True for emotes whose clip moves the whole body, legs included.</summary>
        public static bool BodyLoop(Emote value) => value == Emote.Dance || value == Emote.SitGround || value == Emote.SitSeat;

        /// <summary>
        /// Drives locomotion directly: metres per second along the body's forward and right. One call is enough, the
        /// figure eases into it over the next frames.
        /// </summary>
        public void SetMotion(float forwardSpeed, float sideSpeed, int airState = 0)
        {
            Setup();
            driven = true;
            forward = forwardSpeed;
            side = sideSpeed;
            air = airState;
        }

        /// <summary>Same without easing: the figure walks at this speed from now on (title show).</summary>
        public void SetMotionNow(float forwardSpeed, float sideSpeed, int airState = 0)
        {
            SetMotion(forwardSpeed, sideSpeed, airState);
            shownForward = forwardSpeed;
            shownSide = sideSpeed;
            PushMotion(0);
        }

        /// <summary>
        /// Ground contact of the next <see cref="Observe"/> as the player's own body reports it. Without it
        /// (poses that do not tell) the rig guesses from the speed (<see cref="GaitBlend.LooksAirborne"/>).
        /// </summary>
        public void SetGrounded(bool onGround)
        {
            contactKnown = true;
            contact = onGround;
        }

        /// <summary>
        /// Feet on the real ground (default: only close to the camera, LOD0). <paramref name="always"/> plants them at any
        /// distance; off for figures on a preview stage.
        /// </summary>
        public void PlantFeet(bool on, bool always = false)
        {
            plantFeet = on;
            plantAlways = always;
        }

        /// <summary>
        /// A new observed pose (network poses arrive at ~10 Hz): estimates the velocity in the body's own frame for the
        /// animator and smooths the visible jump from one pose to the next over the packet interval. Call every frame
        /// after the root was placed at the pose; <paramref name="position"/> is in the pose's own frame.
        /// </summary>
        public void Observe(Vector3 position, Quaternion rotation, float now)
        {
            Setup();
            driven = false;
            float dt = Mathf.Max(FrameTime, 1e-4f);
            if (!observed)
            {
                observed = true;
                lastPosition = position;
                lastChange = now;
            }
            else if ((position - lastPosition).sqrMagnitude > 1e-8f)
            {
                var step = position - lastPosition;
                float gap = Mathf.Clamp(now - lastChange, .02f, .35f);
                interval = Mathf.Lerp(interval, gap, .5f);
                var measured = step / gap;
                // teleports and respawns snap instead of sprinting across the map
                if (step.magnitude > 3) { measured = Vector3.zero; lagOffset = Vector3.zero; shownRotationSet = false; }
                else
                {
                    // keep the body where it was and let it catch up over the next interval
                    lagOffset += transform.rotation * Quaternion.Inverse(rotation) * -step;
                    if (lagOffset.sqrMagnitude > 4) lagOffset = Vector3.zero;
                }
                velocity = measured;
                lastPosition = position;
                lastChange = now;
            }
            else if (now - lastChange > interval * 2.5f) velocity = Vector3.MoveTowards(velocity, Vector3.zero, 30 * dt);

            var local = Quaternion.Inverse(rotation) * velocity;
            forward = Mathf.Lerp(forward, local.z, 1 - Mathf.Exp(-dt * 10));
            side = Mathf.Lerp(side, local.x, 1 - Mathf.Exp(-dt * 10));
            ObserveAir(local.y, Mathf.Sqrt(local.x * local.x + local.z * local.z), dt);
            rise = Mathf.Lerp(rise, local.y, 1 - Mathf.Exp(-dt * 10));
            PushMotion(dt);
            // on rock the figure faces the rock, whatever its player looks at
            Quaternion turned = rock.Step(mode, transform, velocity, dt);

            // visual smoothing of the model below the root (the root itself stays on the network pose)
            float decay = Mathf.Clamp01(dt / Mathf.Max(interval, .05f));
            lagOffset = Vector3.MoveTowards(lagOffset, Vector3.zero, lagOffset.magnitude * decay + .02f * dt);
            if (model && model != transform)
            {
                // turning is smoothed too (poses snap the root's rotation ten times a second)
                shownRotation = shownRotationSet ? Quaternion.Slerp(shownRotation, turned, 1 - Mathf.Exp(-dt * 14)) : turned;
                shownRotationSet = true;
                model.position = transform.position + lagOffset + rock.Shift;
                model.rotation = shownRotation;
            }
        }

        /// <summary>Air state: rising → JumpUp (1), falling for a moment → Fall (2), otherwise on the ground (0, → Land).</summary>
        private void ObserveAir(float vertical, float level, float dt)
        {
            float usual = usualSpeed;
            usualSpeed = Mathf.Lerp(usualSpeed, Mathf.Sqrt(vertical * vertical + level * level), 1 - Mathf.Exp(-dt * 4));
            if (contactKnown)
            {
                airborne = contact ? 0 : airborne + dt;
                // a stride over a bump leaves the ground for a pose without being a jump or a fall
                bool sure = airborne > .12f;
                air = contact ? 0 : vertical > 1 && (sure || GaitBlend.LooksAirborne(vertical, level, usual)) ? 1 : sure ? 2 : air;
                return;
            }
            // once in the air the plain threshold decides, but not for ever: a long climb is a slope after all
            bool off = airborne > 0 && airborne < 1.2f ? GaitBlend.PastWalking(vertical) : GaitBlend.LooksAirborne(vertical, level, usual);
            if (off) { airborne += dt; grounded = 0; }
            else { grounded += dt; if (grounded > .12f) airborne = 0; }
            air = airborne <= 0 ? 0 : vertical > 0 ? 1 : airborne > .12f ? 2 : air;
        }

        /// <summary>Eases the shown speed to the wanted one (0 = keep it) and hands it to the animator.</summary>
        private void PushMotion(float dt)
        {
            float ease = 1 - Mathf.Exp(-dt / .08f);
            shownForward = Mathf.Lerp(shownForward, forward, ease);
            shownSide = Mathf.Lerp(shownSide, side, ease);
            if (!animator || !animator.isActiveAndEnabled) return;
            // the swim tree takes the plain speed, its strokes have no footing to match; hands on rock keep to the way
            float pace = mode == BodyMode.Climb ? RockHold.Pace(rise, WallClimb.Rate)
                : mode == BodyMode.Hang ? RockHold.Pace(Mathf.Sqrt(shownForward * shownForward + shownSide * shownSide), WallClimb.SideSpeed) : 1;
            var state = mode == BodyMode.Ground ? GaitBlend.Evaluate(shownForward, shownSide, gait) : new GaitState(shownForward, shownSide, pace);
            animator.SetFloat(ForwardId, state.Forward);
            animator.SetFloat(SideId, state.Side);
            animator.SetFloat(PaceId, state.Pace);
            animator.SetInteger(AirId, air);
        }

        private void Update()
        {
            // before the animator writes this frame's pose
            feet?.Restore();
            if (driven) PushMotion(FrameTime);
        }

        private void LateUpdate()
        {
            float dt = FrameTime;
            feet?.Apply(plantFeet && air == 0 && mode == BodyMode.Ground && !BodyLoop(emote) && (plantAlways || nearest && nearest.isVisible), dt);
            MoveTool(dt);
        }

        private void OnDestroy()
        {
            if (faceTexture) Destroy(faceTexture);
        }
    }
}
