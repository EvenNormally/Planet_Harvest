using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>What the upper body does (animator layer "Upper").</summary>
    public enum UpperAction { None = 0, Hold = 1, Drill = 2 }

    /// <summary>One-shot gestures of the upper body (the order is the network code in <c>ExpeditionCrew</c>, never reorder).</summary>
    public enum Gesture { Switch, Interact, Deliver, Wave }

    /// <summary>Whole-body mode (animator parameter "Mode"): on foot, swimming, riding a vehicle.</summary>
    public enum BodyMode { Ground = 0, Swim = 1, Ride = 2 }

    /// <summary>
    /// Root of a miner prefab (PF_PlayerCharacter_&lt;Name&gt;, origin between the feet, local up = the player's up): drives
    /// the pixel face, the backpack contents, the held tool and the animator. Everything per player goes through
    /// MaterialPropertyBlocks on the shared materials, and only when it changed (face revision, pack revision, tool).
    /// Motion comes from the poses it observes (<see cref="Observe"/>), so it needs no extra network data and works in
    /// any frame (planet or station-local).
    /// </summary>
    public sealed class CharacterRig : MonoBehaviour
    {
        public const string VisorShader = "Planet Harvest/Character Pixel Face";
        public const string PackShader = "Planet Harvest/Character Pack";
        /// <summary>Walking speed that plays Walk at 1:1, running speed that plays Run (RadialPlayer: 4 m/s, sprint × 1.75).</summary>
        public const float WalkSpeed = 4, RunSpeed = 7;

        private static readonly int FaceTexId = Shader.PropertyToID("_FaceTex");
        private static readonly int FaceSizeId = Shader.PropertyToID("_FaceSize");
        private static readonly int FaceRectId = Shader.PropertyToID("_FaceRect");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int LumpColorsId = Shader.PropertyToID("_LumpColors");
        private static readonly int ForwardId = Animator.StringToHash("Forward");
        private static readonly int SideId = Animator.StringToHash("Side");
        private static readonly int AirId = Animator.StringToHash("Air");
        private static readonly int UpperId = Animator.StringToHash("Upper");
        private static readonly int CheerId = Animator.StringToHash("Cheer");
        private static readonly int ModeId = Animator.StringToHash("Mode");
        private static readonly int[] GestureIds =
        {
            Animator.StringToHash("Switch"), Animator.StringToHash("Interact"), Animator.StringToHash("Deliver"),
            Animator.StringToHash("Wave")
        };

        [SerializeField] private Vector4 faceRect = new Vector4(.1485f, .12f, .8515f, .92f);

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

        // observed motion (frame of the poses: planet or station-local)
        private Vector3 lastPosition, velocity;
        private bool observed;
        private float lastChange, interval = .1f, airborne, grounded;
        private Vector3 lagOffset;
        private Quaternion shownRotation = Quaternion.identity;
        private bool shownRotationSet;
        private float forward, side;
        private int air;

        public Transform ToolSocket { get; private set; }
        public Transform HelmetSocket { get; private set; }
        public Transform BackpackSocket { get; private set; }
        public Transform Head { get; private set; }
        public Animator Animator => animator;
        public PackDisplay Pack => pack;
        public Vector4 FaceRect => faceRect;
        public Texture2D FaceTexture => faceTexture;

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
            if (heldTool >= 0 && heldTool < tools.Length && tools[heldTool]) tools[heldTool].SetActive(false);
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
            }
            tools[tool].SetActive(true);
        }

        /// <summary>First-person hand tools are sized for the camera; on the body they are a little smaller.</summary>
        public const float HandToolScale = .9f;

        public void SetUpper(UpperAction action)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetInteger(UpperId, (int)action);
        }

        public void Play(Gesture gesture)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetTrigger(GestureIds[(int)gesture]);
        }

        /// <summary>Swimming and riding replace the walk cycle (swimming strokes follow the forward speed).</summary>
        public void SetMode(BodyMode mode)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetInteger(ModeId, (int)mode);
        }

        public void SetCheer(bool cheer)
        {
            Setup();
            if (animator && animator.isActiveAndEnabled) animator.SetBool(CheerId, cheer);
        }

        /// <summary>Drives locomotion directly (preview, title show): metres per second along the body's forward and right.</summary>
        public void SetMotion(float forwardSpeed, float sideSpeed, int airState = 0)
        {
            Setup();
            forward = Normalized(forwardSpeed);
            side = Normalized(sideSpeed);
            air = airState;
            PushMotion();
        }

        /// <summary>
        /// A new observed pose (network poses arrive at ~10 Hz): estimates the velocity in the body's own frame for the
        /// animator and smooths the visible jump from one pose to the next over the packet interval. Call every frame
        /// after the root was placed at the pose; <paramref name="position"/> is in the pose's own frame.
        /// </summary>
        public void Observe(Vector3 position, Quaternion rotation, float now)
        {
            Setup();
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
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
            float vertical = local.y;
            forward = Mathf.Lerp(forward, Normalized(local.z), 1 - Mathf.Exp(-dt * 10));
            side = Mathf.Lerp(side, Normalized(local.x), 1 - Mathf.Exp(-dt * 10));
            // air state from vertical speed: rising → JumpUp, falling for a moment → Fall, otherwise grounded (→ Land)
            if (vertical > 1.6f) { airborne += dt; grounded = 0; }
            else if (vertical < -2.2f) { airborne += dt; grounded = 0; }
            else { grounded += dt; if (grounded > .12f) airborne = 0; }
            air = airborne <= 0 ? 0 : vertical > 0 ? 1 : airborne > .12f ? 2 : air;
            PushMotion();

            // visual smoothing of the model below the root (the root itself stays on the network pose)
            float decay = Mathf.Clamp01(dt / Mathf.Max(interval, .05f));
            lagOffset = Vector3.MoveTowards(lagOffset, Vector3.zero, lagOffset.magnitude * decay + .02f * dt);
            if (model && model != transform)
            {
                // turning is smoothed too (poses snap the root's rotation ten times a second)
                shownRotation = shownRotationSet ? Quaternion.Slerp(shownRotation, transform.rotation, 1 - Mathf.Exp(-dt * 14)) : transform.rotation;
                shownRotationSet = true;
                model.position = transform.position + lagOffset;
                model.rotation = shownRotation;
            }
        }

        private void PushMotion()
        {
            if (!animator || !animator.isActiveAndEnabled) return;
            animator.SetFloat(ForwardId, forward, .08f, Time.deltaTime);
            animator.SetFloat(SideId, side, .08f, Time.deltaTime);
            animator.SetInteger(AirId, air);
        }

        /// <summary>Speed in m/s → blend value: 1 = walk, 2 = run.</summary>
        public static float Normalized(float speed)
        {
            float s = Mathf.Abs(speed);
            float v = s <= WalkSpeed ? s / WalkSpeed : 1 + Mathf.Min(1, (s - WalkSpeed) / (RunSpeed - WalkSpeed));
            if (s < .25f) v = 0;
            return Mathf.Sign(speed) * v;
        }

        private void OnDestroy()
        {
            if (faceTexture) Destroy(faceTexture);
        }
    }
}
