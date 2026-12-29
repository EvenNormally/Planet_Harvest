using PlanetHarvest.Core;
using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Player
{
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public sealed class RadialPlayer : MonoBehaviour
    {
        [SerializeField] private HarvestSettings settings;
        [SerializeField] private Transform moon;
        [SerializeField] private Transform eyes;
        [SerializeField] private InputActionAsset input;
        private InputActionAsset actions;
        /// <summary>The player's own copy of the input actions (for rebinding).</summary>
        public InputActionAsset Actions => actions;
        private InputAction move, look, jump, attack, interact, sprint, dash;
        private Rigidbody body;
        private CapsuleCollider capsule;
        private PhysicsMaterial contactMaterial;
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private Vector2 movement;
        private float pitch, pendingYaw;
        private bool jumpQueued, menuOpen;
        private bool dashQueued, jumpHeld, wasDashing;
        private DashState dashState;
        private ThrustState thrustState;
        private int menuChangedFrame = -1;
        private IGravityProvider gravity, homeGravity;
        private Vector3 lastFrameVelocity;
        /// <summary>
        /// Gravity on the planet, the default of <see cref="Gravity"/>: radial, until the game sets one that knows the decks
        /// of the constructions (<see cref="Construction.DeckGravity"/>).
        /// </summary>
        public IGravityProvider HomeGravity
        {
            get => homeGravity ??= new PlanetGravity(moon);
            set
            {
                bool home = gravity == null || gravity == homeGravity;
                homeGravity = value;
                if (home) gravity = null;
            }
        }
        /// <summary>Current source of "down": the planet by default, the station deck while aboard.</summary>
        public IGravityProvider Gravity
        {
            get => gravity ??= HomeGravity;
            set
            {
                gravity = value ?? HomeGravity;
                lastFrameVelocity = gravity.FrameVelocity(body ? body.position : transform.position);
            }
        }
        public bool IsGrounded { get; private set; }

        /// <summary>Metres of water above a world point; false outside water. Set by the game (lakes).</summary>
        public delegate bool WaterQuery(Vector3 world, out float depth);
        public WaterQuery Water { get; set; }
        /// <summary>In deep water: floating, diving with C / Ctrl / gamepad B, rising with Space.</summary>
        public bool IsSwimming { get; private set; }
        /// <summary>Swimming speed in m/s before bonuses.</summary>
        public const float SwimSpeed = 3.2f, DiveSpeed = 2.8f;
        /// <summary>Depth of the capsule centre while floating: the head stays above water.</summary>
        public const float FloatDepth = .4f;
        /// <summary>Skill tree factors on swimming, diving, walking, sprinting and jumping; extra jumps in the air.</summary>
        public float SwimFactor { get; set; } = 1;
        public float DiveFactor { get; set; } = 1;
        public float WalkFactor { get; set; } = 1;
        public float SprintBonus { get; set; } = 1;
        public float JumpFactor { get; set; } = 1;
        public int AirJumps { get; set; }
        private int airJumpsUsed;
        /// <summary>Side dash stage 0 … 3 (skill "move.dash", key Q / right stick press); 0 = no dash.</summary>
        public int DashLevel { get; set; }
        /// <summary>Thruster stage 0 … 3 (skill "move.thrust", hold jump in the air); 0 = no thrust.</summary>
        public int ThrustLevel { get; set; }
        /// <summary>
        /// Blocks new dashes and the thrusters (build mode, menus). A running dash ends normally; the tank still refills
        /// on the ground.
        /// </summary>
        public bool BoostsLocked { get; set; }
        /// <summary>Dash charges ready now and the maximum of the stage (HUD dots at the crosshair).</summary>
        public int DashCharges => dashState.Charges(DashLevel);
        public int DashMaxCharges => MovementBoost.DashCharges(DashLevel);
        /// <summary>Refill progress of the next dash charge, 1 when all are ready.</summary>
        public float DashRecharge => dashState.RechargeShare(DashLevel);
        /// <summary>True while a dash runs (screen edge streaks).</summary>
        public bool Dashing => wasDashing;
        /// <summary>Thruster fuel share 0 … 1 (HUD arc).</summary>
        public float ThrustFuel => thrustState.FuelShare(ThrustLevel);
        /// <summary>True while the thrusters fire (nozzle flames).</summary>
        public bool Thrusting => thrustState.Firing;
        // What the body did, as running counters that are only compared (sound); a new world does not reset them.
        /// <summary>Jumps off the ground, jumps in the air, dashes and touchdowns so far.</summary>
        internal int JumpCount { get; private set; }
        internal int AirJumpCount { get; private set; }
        internal int DashCount => dashState.Begun;
        internal int LandingCount { get; private set; }
        /// <summary>Speed (m/s, towards the ground) the last touchdown ended.</summary>
        internal float LandingSpeed { get; private set; }
        /// <summary>Metres walked so far and the walking speed (m/s): on foot on the ground, relative to the deck of a station; no dash.</summary>
        internal float Walked { get; private set; }
        internal float WalkingSpeed { get; private set; }
        /// <summary>Holding on to a rock face, a ceiling or the edge above it (<see cref="WallClimb"/>).</summary>
        public bool Climbing { get; private set; }
        /// <summary>Climbing under a ceiling or an overhang (true only while <see cref="Climbing"/>).</summary>
        public bool Hanging { get; private set; }
        /// <summary>Metres climbed so far (sound), and the rock last held.</summary>
        internal float Climbed { get; private set; }
        internal RaycastHit ClimbHold => climbHold;
        private RaycastHit climbHold;
        private Vector3 climbToward;
        private RaycastHit footing;
        private bool inAir;
        private float falling;
        /// <summary>The ground contact under the feet from the last physics step; false in the air, in water, riding.</summary>
        internal bool TryFooting(out RaycastHit hit)
        {
            hit = footing;
            return IsGrounded && !seated && HoverRide <= 0 && footing.collider;
        }
        /// <summary>Sprint factor on the walking speed while Sprint is held and the player moves forward.</summary>
        public const float SprintFactor = 1.75f;
        /// <summary>Sprint held (Shift / left stick press) while moving forward.</summary>
        public bool Sprinting { get; private set; }
        /// <summary>Developer mode: free flight without collision or gravity (noclip).</summary>
        public bool Flying
        {
            get => flying;
            set
            {
                if (flying == value) return;
                flying = value;
                if (capsule) capsule.enabled = !value;
                if (body) body.linearVelocity = Vector3.zero;
            }
        }
        private bool flying;
        /// <summary>Flight speed in m/s (Sprint triples it).</summary>
        public float FlySpeed { get; set; } = 16;
        private float flyVertical;
        /// <summary>Factor on the walking speed (vehicles).</summary>
        public float SpeedFactor { get; set; } = 1;
        /// <summary>Change of the tangential velocity on foot (m/s²): walking reaches its speed at once.</summary>
        public const float WalkAcceleration = 50;
        /// <summary>
        /// How fast the tangential velocity follows the input (m/s²): <see cref="WalkAcceleration"/> on foot, lower on
        /// heavy hover vehicles, which drift on (<see cref="Vehicles.VehicleBay.Handling"/>).
        /// </summary>
        public float Acceleration { get; set; } = WalkAcceleration;
        /// <summary>
        /// Heavy vehicles: the body rides a seat that the vehicle driver moves (kinematic, no collision, no gravity);
        /// look input stays with the camera, yaw is taken by the driver (<see cref="TakeYaw"/>).
        /// </summary>
        public bool Seated
        {
            get => seated;
            set
            {
                if (seated == value) return;
                seated = value;
                if (body)
                {
                    if (value) body.linearVelocity = Vector3.zero;
                    body.isKinematic = value;
                    body.interpolation = value ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
                }
                if (capsule) capsule.enabled = !value && !flying;
                jumpQueued = false;
                dashQueued = false;
                dashState.Cancel();
                wasDashing = false;
            }
        }
        private bool seated;

        /// <summary>
        /// The body stands still by the player's own will (emote, #543): move, jump and dash are not taken and the look
        /// input no longer turns the body; the caller collects it with <see cref="TakeYaw"/> and reads <see cref="Pitch"/>
        /// for its own camera. Gravity, collisions and a moving deck keep working, unlike <see cref="Seated"/>.
        /// </summary>
        public bool Posed
        {
            get => posed;
            set
            {
                if (posed == value) return;
                posed = value;
                pendingYaw = 0;
                jumpQueued = false;
                dashQueued = false;
            }
        }
        private bool posed;
        /// <summary>The look input is not read at all (the emote wheel takes the pointer).</summary>
        public bool LookLocked { get; set; }
        /// <summary>Pitch of the view in degrees (negative looks up).</summary>
        public float Pitch { get => pitch; set => pitch = Mathf.Clamp(value, -85, 85); }
        /// <summary>What the move control gives right now, also while <see cref="Posed"/> (the wish to walk ends an emote).</summary>
        public Vector2 RawMove => Captured ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1) : Vector2.zero;
        /// <summary>Jump pressed in this frame, also while <see cref="Posed"/>.</summary>
        public bool JumpPressed => Captured && jump.WasPressedThisFrame();
        /// <summary>
        /// Hover vehicles (#472): metres the capsule floats over the ground while riding one, 0 on foot. A spring holds
        /// that clearance over the ground under and just ahead of the rider, so the capsule no longer runs over every
        /// edge of the terrain mesh at three times walking speed.
        /// </summary>
        public float HoverRide { get; set; }
        /// <summary>Hover spring: probe radius (m), reach below the clearance (m), band in which it steers (m).</summary>
        public const float HoverProbe = .45f, HoverReach = 1.2f, HoverGrip = .6f;
        /// <summary>
        /// Hover spring: the ground is averaged over the stretch the machine covers in this many seconds, half behind and
        /// half ahead, at least and at most so many metres. A kink in the ground becomes a curve of that length.
        /// </summary>
        public const float HoverLead = .35f, HoverWindowMin = 1.2f, HoverWindowMax = 5;
        /// <summary>Hover spring: metres the probes beside the middle start higher, and the least clearance under the middle.</summary>
        public const float HoverRaise = .6f, HoverFloor = .1f;
        /// <summary>
        /// Hover spring: stiffness (1/s), damping (1/s; four times the stiffness, so it settles without swinging), fastest
        /// sink and lift (m/s), largest push (m/s²).
        /// </summary>
        public const float HoverSpring = 6, HoverDamp = 24, HoverSink = 3, HoverLift = 8, HoverForce = 45;
        /// <summary>Seconds the spring lets go after a jump.</summary>
        public const float HoverJumpRelease = .4f;
        /// <summary>
        /// Hover spring: ground that falls away counts only at this speed (m/s), and the climb of the ground ahead eases off
        /// at this rate (m/s²). One of the five probes passing an edge used to move both within one physics step, and the
        /// spring answered with its full push (QA-033). Ground that comes up counts at once.
        /// </summary>
        public const float HoverFall = 4, HoverClimbEase = 14;
        private Vector3 hoverNormal;
        private float hoverFreeUntil, hoverClimb, hoverShown = float.MaxValue;

        /// <summary>
        /// A reading of the hover spring one step on (pure): a smaller one (ground comes up, the climb ahead grows the other
        /// way round) is taken at once, a larger one only at <paramref name="rate"/> per second.
        /// </summary>
        public static float HoverEased(float shown, float now, float rate, float seconds) =>
            shown == float.MaxValue || now <= shown ? now : Mathf.MoveTowards(shown, now, rate * Mathf.Max(0, seconds));

        /// <summary>
        /// The rider's rotation as shown this frame. The body turns in physics steps (50 a second), the look input comes
        /// every frame: the yaw the body has not taken yet lies on the eyes, so the view turns evenly (#472).
        /// </summary>
        public Quaternion ViewRotation
        {
            get
            {
                if (seated) return transform.rotation;
                // The shown position lies between two physics steps, the body's upright is that of the last one: the view
                // stands upright where the rider is shown, or it would nod with every step while moving round the planet.
                Vector3 up = Gravity.Up(transform.position);
                Vector3 forward = Vector3.ProjectOnPlane(transform.rotation * Quaternion.AngleAxis(pendingYaw, Vector3.up) * Vector3.forward, up);
                return forward.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(forward, up) : transform.rotation;
            }
        }

        /// <summary>Largest way (m) the eyes ride above or below their place on a sprung vehicle.</summary>
        public const float EyeLiftLimit = .25f;
        private Vector3 eyesPlace;
        private bool eyesLifted;

        /// <summary>
        /// The eyes ride on the sprung body of a hover vehicle (#526): <paramref name="metres"/> above their place in the
        /// capsule, which the hover spring carries over every edge of the ground. 0 puts them back.
        /// </summary>
        public void LiftEyes(float metres)
        {
            if (!eyes) return;
            // A seated rider's eyes belong to the machine's camera.
            if (seated) { eyesLifted = false; return; }
            if (!eyesLifted)
            {
                if (metres == 0) return;
                eyesPlace = eyes.localPosition;
                eyesLifted = true;
            }
            eyes.localPosition = eyesPlace + Vector3.up * Mathf.Clamp(metres, -EyeLiftLimit, EyeLiftLimit);
            if (metres == 0) eyesLifted = false;
        }

        /// <summary>
        /// Hover spring (pure): acceleration along the ground normal for a capsule <paramref name="gap"/> metres over the
        /// ground that should float at <paramref name="ride"/>, moving at <paramref name="rise"/> m/s along the normal.
        /// </summary>
        public static float HoverPush(float gap, float ride, float rise, float gravity)
        {
            float wanted = Mathf.Clamp((ride - gap) * HoverSpring, -HoverSink, HoverLift);
            return Mathf.Clamp((wanted - rise) * HoverDamp, -2 * Mathf.Abs(gravity), HoverForce);
        }

        /// <summary>Movement input of this frame (WASD / stick), zero while the cursor is free.</summary>
        public Vector2 MoveInput => movement;
        /// <summary>Returns and clears the yaw (degrees) the look input collected since the last call (seated riders).</summary>
        public float TakeYaw()
        {
            float yaw = pendingYaw;
            pendingYaw = 0;
            return yaw;
        }
        public bool Captured { get; private set; }
        public bool MinePressed => Captured && attack.WasPressedThisFrame();
        public bool MineHeld => Captured && attack.IsPressed();
        public bool InteractPressed => Captured && interact.WasPressedThisFrame();
        /// <summary>The interact control inside an open menu (main action of the building window).</summary>
        public bool MenuInteractPressed => !Captured && interact.WasPressedThisFrame();
        public bool InteractHeld => Captured && interact.IsPressed();

        private void Awake()
        {
            // Old scenes still contain a world-Y CharacterController. Never run both colliders.
            var legacyController = GetComponent<CharacterController>();
            if (legacyController != null) legacyController.enabled = false;
            body = GetComponent<Rigidbody>();
            if (body == null) body = gameObject.AddComponent<Rigidbody>();
            capsule = GetComponent<CapsuleCollider>();
            if (capsule == null) capsule = gameObject.AddComponent<CapsuleCollider>();
            capsule.height = 2.2f;
            capsule.radius = 0.3f;
            capsule.direction = 1;
            capsule.center = Vector3.zero;
            // Own layer: aiming, host checks and thrown charges look through player capsules (B-18, B-26).
            gameObject.layer = Planets.Placement.PhysicsLayers.Player;
            contactMaterial = new PhysicsMaterial("Radial Player Contact")
            {
                dynamicFriction = 0, staticFriction = 0, bounciness = 0,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Minimum
            };
            capsule.sharedMaterial = contactMaterial;
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            body.mass = 80;
            body.linearDamping = 0;
            actions = Instantiate(input);
            move = actions.FindAction("Player/Move", true);
            look = actions.FindAction("Player/Look", true);
            jump = actions.FindAction("Player/Jump", true);
            attack = actions.FindAction("Player/Attack", true);
            interact = actions.FindAction("Player/Interact", true);
            sprint = actions.FindAction("Player/Sprint", false);
            dash = actions.FindAction("Player/Dash", false);
        }

        /// <summary>Enabled players (terrain streaming focus points).</summary>
        public static readonly System.Collections.Generic.List<RadialPlayer> Active = new System.Collections.Generic.List<RadialPlayer>();

        private void OnEnable() { actions.Enable(); SetCapture(true); if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable()
        {
            Active.Remove(this);
            actions.Disable(); SetCapture(false);
            movement = Vector2.zero; jumpQueued = false; pendingYaw = 0;
            dashQueued = false; jumpHeld = false;
            if (body != null) body.linearVelocity = Vector3.zero;
        }
        private void OnDestroy()
        {
            if (actions != null) Destroy(actions);
            if (contactMaterial != null) Destroy(contactMaterial);
        }
        private void SetCapture(bool capture)
        {
            Captured = capture;
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        /// <summary>Places the body at a pose and adopts a gravity source without any carried velocity (teleport).</summary>
        public void Teleport(Vector3 position, Quaternion rotation, IGravityProvider source)
        {
            Gravity = source;
            body.position = position;
            body.rotation = rotation;
            transform.SetPositionAndRotation(position, rotation);
            body.linearVelocity = Gravity.FrameVelocity(position);
            lastFrameVelocity = body.linearVelocity;
            dashState.Cancel();
            wasDashing = false;
            dashQueued = false;
            inAir = false;
            pitch = 0;
            if (eyes) eyes.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        /// <summary>
        /// Adds a velocity change (explosion knockback). Movement damps it within a moment; an outward part lifts the
        /// player off the ground. Ignored while flying in developer mode.
        /// </summary>
        public void Push(Vector3 velocityChange)
        {
            if (body == null || flying || !(velocityChange.sqrMagnitude < 2500)) return;
            body.AddForce(velocityChange, ForceMode.VelocityChange);
        }

        public void SetMenuOpen(bool open)
        {
            menuOpen = open;
            menuChangedFrame = Time.frameCount;
            movement = Vector2.zero;
            pendingYaw = 0;
            jumpQueued = false;
            dashQueued = false;
            jumpHeld = false;
            SetCapture(!open);
        }

        private void Update()
        {
            if (!menuOpen && menuChangedFrame != Time.frameCount && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCapture(!Captured);
            if (Captured && !LookLocked)
            {
                Vector2 delta = look.ReadValue<Vector2>();
                float sensitivity = look.activeControl?.device is Gamepad ? 120f * Time.deltaTime : 0.12f;
                pendingYaw += delta.x * sensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -85, 85);
            }
            // Pitch and the yaw the body takes with its next physics step (see ViewRotation); seated riders are turned by
            // their vehicle.
            if (seated)
            {
                if (Captured) eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            else eyes.rotation = ViewRotation * Quaternion.Euler(pitch, 0, 0);
            movement = Captured && !posed ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1) : Vector2.zero;
            if (Captured && !posed && jump.WasPressedThisFrame()) jumpQueued = true;
            jumpHeld = Captured && !posed && jump.IsPressed();
            if (Captured && !posed && dash != null && dash.WasPressedThisFrame()) dashQueued = true;
            bool sprintHeld = Captured && sprint != null && sprint.IsPressed();
            Sprinting = sprintHeld && (flying || movement.y > .2f);
            // Flight and swimming: Space up, C / left Ctrl / gamepad B down.
            var keys = Keyboard.current;
            flyVertical = !Captured ? 0 : (jump.IsPressed() ? 1 : 0)
                - ((keys != null && (keys.cKey.isPressed || keys.leftCtrlKey.isPressed)) || (Gamepad.current?.buttonEast.isPressed ?? false) ? 1 : 0);
        }

        private void FixedUpdate()
        {
            WalkingSpeed = 0;
            bool wasClimbing = Climbing;
            Climbing = Hanging = false;
            if (seated)
            {
                // The vehicle carries the body; no forces, no ground probe.
                IsGrounded = true;
                inAir = false;
                IsSwimming = false;
                jumpQueued = false;
                dashQueued = false;
                return;
            }
            var source = Gravity;
            // Moving frame (station): the body keeps riding the deck; walking happens relative to it.
            Vector3 frameVelocity = source.FrameVelocity(body.position);
            body.linearVelocity += frameVelocity - lastFrameVelocity;
            lastFrameVelocity = frameVelocity;
            Vector3 up = source.Up(body.position);
            Quaternion rotation = source.FrameTurn * body.rotation;
            rotation = Quaternion.FromToRotation(rotation * Vector3.up, up) * rotation;
            // A posed body keeps its heading; its yaw waits for the camera that shows it from outside.
            if (!posed)
            {
                rotation = Quaternion.AngleAxis(pendingYaw, up) * rotation;
                pendingYaw = 0;
            }
            body.MoveRotation(rotation);
            if (flying)
            {
                // Noclip flight along the view (developer mode): no gravity, no ground contact.
                Transform view = eyes ? eyes : transform;
                Vector3 direction = view.forward * movement.y + view.right * movement.x + up * flyVertical;
                body.linearVelocity = frameVelocity + Vector3.ClampMagnitude(direction, 1) * FlySpeed * (Sprinting ? 3 : 1);
                IsGrounded = false;
                inAir = false;
                jumpQueued = false;
                dashQueued = false;
                dashState.Cancel();
                wasDashing = false;
                return;
            }

            float waterDepth = 0;
            bool wet = Water != null && Water(body.position, out waterDepth);
            Vector3 groundNormal = up;
            Vector3 footSphere = body.position - up * (capsule.height * 0.5f - capsule.radius);
            const float probeLift = 0.35f;
            const float probeInset = 0.03f;
            float nearest = float.MaxValue;
            IsGrounded = false;
            bool hovering = HoverRide > 0;
            float hoverGap = float.MaxValue;
            if (hovering)
            {
                // Floating: the mean of the ground along the way, half a window behind to half a window ahead, and never
                // less than a hand's width under the middle. The spring holds while the ground is in reach and the rider
                // has not just jumped; then the ground counts as held, whatever the vertical speed (a rise of more than
                // 1 m/s used to count as airborne: every climb at speed did).
                Vector3 way = Vector3.ProjectOnPlane(body.linearVelocity - frameVelocity, up);
                float pace = way.magnitude;
                Vector3 along = pace > .5f ? way / pace : Vector3.ProjectOnPlane(rotation * Vector3.forward, up).normalized;
                float window = Mathf.Clamp(pace * HoverLead, HoverWindowMin, HoverWindowMax);
                float under = HoverGap(body.position, up, 0);
                bool free = Time.time < hoverFreeUntil || thrustState.Firing;
                if (!free && under <= HoverRide + HoverReach)
                {
                    float sum = under, front = under, back = under;
                    for (int i = -2; i <= 2; i++)
                    {
                        if (i == 0) continue;
                        float gap = HoverAhead(body.position, along * (window * .25f * i), up, under);
                        sum += gap;
                        if (i == -2) back = gap;
                        else if (i == 2) front = gap;
                    }
                    hoverGap = hoverShown = HoverEased(hoverShown, Mathf.Min(sum / 5, under + HoverRide - HoverFloor), HoverFall, Time.fixedDeltaTime);
                    // The averaged ground rises by this much per metre of way: the machine climbs with it instead of
                    // waiting for the spring to notice (which left it up to 0.8 m behind on a steep bank, in the ground).
                    float slope = (back - front) / window;
                    // A climb ahead counts at once, its end eases off (negated: HoverEased takes the smaller reading at once).
                    hoverClimb = -HoverEased(-hoverClimb, -pace * slope, HoverClimbEase, Time.fixedDeltaTime);
                    groundNormal = (up - along * slope).normalized;
                }
                else
                {
                    hoverClimb = 0;
                    hoverShown = float.MaxValue;
                }
                IsGrounded = hoverGap < HoverRide + HoverGrip;
                if (hoverGap == float.MaxValue || hoverNormal == Vector3.zero) hoverNormal = groundNormal;
                else hoverNormal = Vector3.Slerp(hoverNormal, groundNormal, 1 - Mathf.Exp(-10 * Time.fixedDeltaTime)).normalized;
                groundNormal = hoverNormal;
            }
            else
            {
                hoverNormal = Vector3.zero;
                int count = Physics.SphereCastNonAlloc(footSphere + up * probeLift, capsule.radius - probeInset,
                    -up, groundHits, probeLift + 0.15f, Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore);
                for (int i = 0; i < count; i++)
                {
                    var hit = groundHits[i];
                    if (hit.collider.attachedRigidbody == body || Vector3.Dot(hit.normal, up) < 0.5f || hit.distance >= nearest) continue;
                    nearest = hit.distance;
                    footing = hit;
                    groundNormal = hit.normal;
                    IsGrounded = Vector3.Dot(body.linearVelocity - frameVelocity, up) <= 1;
                }
            }

            // Walking wades until the water reaches the chest; a swimmer stands up again once the feet find ground.
            IsSwimming = wet && (IsSwimming ? !(IsGrounded && waterDepth < .55f) && waterDepth > -.35f
                : waterDepth > (IsGrounded ? .75f : .1f));
            if (IsSwimming)
            {
                // No dash or thrust in water; the dash cooldown keeps running.
                dashState.Cancel();
                dashState.Step(Time.fixedDeltaTime, false, false, DashLevel, Vector3.zero);
                thrustState.Step(Time.fixedDeltaTime, false, false, true, ThrustLevel, 0, settings.Gravity);
                dashQueued = false;
                wasDashing = false;
                inAir = false;
                Swim(up, rotation, frameVelocity, waterDepth);
                return;
            }

            // The contact may already have stopped the fall: the speed of the step before counts too.
            float fall = -Vector3.Dot(body.linearVelocity - frameVelocity, up);
            if (IsGrounded && inAir && !hovering)
            {
                LandingCount++;
                LandingSpeed = Mathf.Max(fall, falling);
            }
            inAir = !IsGrounded;
            falling = fall;

            Vector3 tangent = rotation * new Vector3(movement.x, 0, movement.y);
            if (Climb(up, tangent, frameVelocity, -fall, wasClimbing)) return;
            if (IsGrounded && tangent.sqrMagnitude > 0)
                tangent = Vector3.ProjectOnPlane(tangent, groundNormal).normalized * movement.magnitude;
            Vector3 target = tangent * settings.MoveSpeed * SpeedFactor * WalkFactor * (Sprinting ? SprintFactor * SprintBonus : 1);
            Vector3 current = Vector3.ProjectOnPlane(body.linearVelocity - frameVelocity, IsGrounded ? groundNormal : up);
            // Side dash: its own time window replaces the tangential velocity (no walking clamp); direction in the tangent
            // plane of the radial up (movement input, else view).
            Vector3 dashDirection = dashQueued
                ? MovementBoost.DashDirection(up, tangent, eyes ? eyes.forward : transform.forward, rotation * Vector3.forward)
                : Vector3.zero;
            Vector3 dashVelocity = dashState.Step(Time.fixedDeltaTime, dashQueued && !BoostsLocked, IsGrounded, DashLevel, dashDirection);
            dashQueued = false;
            bool dashing = dashVelocity.sqrMagnitude > 0;
            if (dashing)
            {
                Vector3 relative = body.linearVelocity - frameVelocity;
                body.linearVelocity = frameVelocity + Vector3.Project(relative, up) + dashVelocity;
            }
            else
            {
                if (wasDashing)
                {
                    // Dash over: keep at most walking speed along it, the walking clamp takes over from there.
                    Vector3 relative = body.linearVelocity - frameVelocity;
                    Vector3 radial = Vector3.Project(relative, up);
                    float limit = Mathf.Max(target.magnitude, settings.MoveSpeed * SpeedFactor * WalkFactor);
                    body.linearVelocity = frameVelocity + radial + Vector3.ClampMagnitude(relative - radial, limit);
                    current = Vector3.ProjectOnPlane(body.linearVelocity - frameVelocity, IsGrounded ? groundNormal : up);
                }
                body.AddForce(Vector3.ClampMagnitude(target - current, Acceleration * Time.fixedDeltaTime), ForceMode.VelocityChange);
            }
            wasDashing = dashing;
            if (IsGrounded && !dashing && !hovering)
            {
                WalkingSpeed = current.magnitude;
                Walked += WalkingSpeed * Time.fixedDeltaTime;
            }
            // Keep the capsule on the actual mesh at contacts between chunk colliders.
            // A mined-away floor produces no hit, so gravity takes over immediately.
            if (!hovering && IsGrounded && !jumpQueued && nearest < probeLift + probeInset)
            {
                float correction = Mathf.Min((probeLift + probeInset - nearest) / Time.fixedDeltaTime, 1f);
                float inwardSpeed = Vector3.Dot(body.linearVelocity - frameVelocity, groundNormal);
                body.AddForce(groundNormal * Mathf.Max(0, correction - inwardSpeed), ForceMode.VelocityChange);
            }
            if (IsGrounded) airJumpsUsed = 0;
            if (jumpQueued && (IsGrounded || airJumpsUsed < AirJumps))
            {
                if (IsGrounded) JumpCount++;
                else
                {
                    airJumpsUsed++;
                    AirJumpCount++;
                }
                body.AddForce(up * (settings.JumpSpeed * JumpFactor - Vector3.Dot(body.linearVelocity - frameVelocity, up)), ForceMode.VelocityChange);
                IsGrounded = false;
                hoverFreeUntil = Time.time + HoverJumpRelease;
                hoverGap = hoverShown = float.MaxValue;
            }
            jumpQueued = false;
            // Thrusters: hold jump in the air; they hold the stage's climb rate along the radial up (gravity included).
            float radialSpeed = Vector3.Dot(body.linearVelocity - frameVelocity, up);
            float thrust = thrustState.Step(Time.fixedDeltaTime, jumpHeld, IsGrounded, BoostsLocked, ThrustLevel, radialSpeed, settings.Gravity);
            if (thrust > 0) body.AddForce(up * thrust, ForceMode.Acceleration);
            if (hovering && hoverGap < float.MaxValue && !(thrust > 0))
            {
                // In reach of the ground the spring carries the machine instead of gravity. Its rise is counted against the
                // climb of the ground ahead: following a slope is not a rise the spring would have to fight.
                float rise = Vector3.Dot(body.linearVelocity - frameVelocity, up) - hoverClimb;
                body.AddForce(up * HoverPush(hoverGap, HoverRide, rise, settings.Gravity), ForceMode.Acceleration);
                return;
            }
            // Constant magnitude on every hemisphere; Unity's global gravity is disabled above.
            body.AddForce(source.Acceleration(body.position, settings.Gravity), ForceMode.Acceleration);
        }

        /// <summary>
        /// Climbing by hand (#570): holds on while jump is held and there is rock in reach. Taking hold needs a face the
        /// player walks against. Thrusters with fuel go first, a dash lets go. Replaces walking and gravity for this step.
        /// </summary>
        private bool Climb(Vector3 up, Vector3 wish, Vector3 frameVelocity, float rising, bool holding)
        {
            if (!jumpHeld || jumpQueued || dashQueued || wasDashing || HoverRide > 0 || !WallClimb.MayGrip(rising) ||
                (!BoostsLocked && ThrustFuel > 0)) return false;
            bool ceiling = false;
            if (holding)
            {
                ceiling = Physics.SphereCast(body.position + up * (capsule.height * .5f - capsule.radius), capsule.radius - .03f, up,
                    out var above, .15f, Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore) &&
                    Vector3.Dot(above.normal, up) < -WallClimb.CeilingDown && IsRock(above.collider);
                if (ceiling) climbHold = above;
                // Past an overhang the next face lies where the old one was; at a hole in a cave roof behind the way taken.
                else if (!FindFace(up, climbToward, true) && !FindFace(up, -wish, true) && !FindFace(up, wish, true)) return false;
            }
            else if (!FindFace(up, wish, false) || !WallClimb.Wants(wish, climbToward)) return false;
            Climbing = true;
            Hanging = ceiling;
            IsGrounded = false;
            inAir = false;
            dashState.Step(Time.fixedDeltaTime, false, false, DashLevel, Vector3.zero);
            thrustState.Step(Time.fixedDeltaTime, false, false, true, ThrustLevel, rising, settings.Gravity);
            Vector3 moving = body.linearVelocity - frameVelocity;
            Climbed += moving.magnitude * Time.fixedDeltaTime;
            body.AddForce(Vector3.ClampMagnitude(WallClimb.Velocity(up, climbToward, wish, ceiling) - moving,
                WallClimb.Acceleration * Time.fixedDeltaTime), ForceMode.VelocityChange);
            return true;
        }

        /// <summary>Climbable rock beside the body in a tangential direction; sets the hold and the way to it.</summary>
        private bool FindFace(Vector3 up, Vector3 direction, bool holding)
        {
            if (direction.sqrMagnitude < .01f) return false;
            direction = direction.normalized;
            float radius = capsule.radius - .03f, end = capsule.height * .5f - capsule.radius;
            // Knees to head first; the feet alone while the body is already over the edge.
            Vector3 centre = body.position;
            int mask = Planets.Placement.PhysicsLayers.BodyMask;
            bool found = Physics.CapsuleCast(centre - up * (end - .5f), centre + up * end, radius, direction, out var hit, WallClimb.Reach,
                mask, QueryTriggerInteraction.Ignore) && WallClimb.IsFace(hit.normal, up, holding) && IsRock(hit.collider);
            if (!found) found = Physics.SphereCast(centre - up * end, radius, direction, out hit, WallClimb.Reach,
                mask, QueryTriggerInteraction.Ignore) && WallClimb.IsFace(hit.normal, up, holding) && IsRock(hit.collider);
            if (!found) return false;
            Vector3 toward = -Vector3.ProjectOnPlane(hit.normal, up);
            climbToward = toward.sqrMagnitude > .01f ? toward.normalized : direction;
            climbHold = hit;
            return true;
        }

        private static bool IsRock(Collider collider) => collider.GetComponentInParent<Voxel.VoxelPlanet>();

        /// <summary>A rock face in front of the player that is too high to jump on (key list; a few calls a second).</summary>
        public bool FacesHighRock
        {
            get
            {
                if (!body || seated || flying || IsSwimming || HoverRide > 0) return false;
                Vector3 up = Gravity.Up(body.position), ahead = body.rotation * Vector3.forward;
                return RockAt(.4f) && RockAt(1.4f);

                bool RockAt(float height) => Physics.Raycast(body.position + up * height, ahead, out var hit, 1.6f,
                    Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore) && WallClimb.IsFace(hit.normal, up, false) && IsRock(hit.collider);
            }
        }

        /// <summary>
        /// Metres between the height of the capsule's lower end and the ground below <paramref name="origin"/> (a point at
        /// the height of the capsule's middle), found with a wide probe that starts <paramref name="raise"/> metres higher;
        /// negative for ground above that height, <see cref="float.MaxValue"/> without walkable ground in reach. A wall
        /// the probe starts in does not count.
        /// </summary>
        private float HoverGap(Vector3 origin, Vector3 up, float raise)
        {
            float half = capsule.height * .5f;
            Vector3 start = origin + up * raise;
            float reach = half - HoverProbe + raise + HoverRide + HoverReach;
            int count = Physics.SphereCastNonAlloc(start, HoverProbe, -up, groundHits, reach,
                Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore);
            float gap = float.MaxValue;
            bool touching = false;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.collider.attachedRigidbody == body) continue;
                if (hit.distance <= 0) { touching = true; continue; }
                if (Vector3.Dot(hit.normal, up) < .5f) continue;
                float found = hit.distance - raise + HoverProbe - half;
                if (found < gap) gap = found;
            }
            // The wide probe started against a wall: the cast then reports only that touch for the whole collider, and the
            // floor of the same terrain chunk is lost with it. A thin ray from the same point still finds the floor.
            if (touching && Physics.Raycast(start, -up, out var floor, reach + HoverProbe, Planets.Placement.PhysicsLayers.BodyMask,
                    QueryTriggerInteraction.Ignore) && floor.collider.attachedRigidbody != body && Vector3.Dot(floor.normal, up) >= .5f)
                gap = Mathf.Min(gap, floor.distance - raise - half);
            return gap;
        }

        /// <summary>
        /// The gap <paramref name="offset"/> metres along the way. Without ground below that point it is either past an
        /// edge (ground at the lower end of the reach, so the machine comes down towards it) or it lies inside ground that
        /// rises on the way there: a bank counts as ground above, continued at its own slope, so the machine climbs it; a
        /// wall counts as level ground, the body stops at it (<paramref name="under"/>: the gap below the machine).
        /// </summary>
        private float HoverAhead(Vector3 origin, Vector3 offset, Vector3 up, float under)
        {
            float gap = HoverGap(origin + offset, up, HoverRaise);
            if (gap != float.MaxValue) return gap;
            float far = offset.magnitude;
            if (far > .01f && Physics.Raycast(origin + up * HoverRaise, offset / far, out var bank, far + HoverProbe,
                    Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore) && bank.collider.attachedRigidbody != body)
            {
                float flat = Vector3.Dot(bank.normal, up);
                if (flat < .5f) return under;
                float steep = Mathf.Sqrt(Mathf.Max(0, 1 - flat * flat)) / flat;
                return -(capsule.height * .5f + HoverRaise + Mathf.Max(0, far - bank.distance) * steep);
            }
            return HoverRide + HoverReach;
        }

        /// <summary>Buoyant movement relative to the local up: along the surface, under water along the view.</summary>
        private void Swim(Vector3 up, Quaternion rotation, Vector3 frameVelocity, float depth)
        {
            IsGrounded = false;
            jumpQueued = false;
            bool under = depth > 1.1f;
            Quaternion look = under && eyes ? rotation * Quaternion.Euler(pitch, 0, 0) : rotation;
            float speed = SwimSpeed * SwimFactor * (Sprinting ? 1.35f : 1);
            Vector3 wanted = look * new Vector3(movement.x, 0, movement.y) * speed;
            float vertical;
            if (flyVertical != 0) vertical = flyVertical * DiveSpeed * DiveFactor;
            // Buoyancy: near the surface the body settles at the floating depth, deeper it drifts up slowly.
            else vertical = depth < 1.4f ? Mathf.Clamp((depth - FloatDepth) * 2.5f, -2, 1.6f) : .25f;
            // Rising stops at the surface.
            if (vertical > 0 && depth < FloatDepth) vertical = Mathf.Max(0, (depth - FloatDepth * .5f) * 2);
            wanted += up * vertical;
            // Climb out: a bank right ahead at the surface lifts the swimmer over its edge.
            Vector3 ahead = Vector3.ProjectOnPlane(wanted, up);
            if (!under && movement.y > .3f && ahead.sqrMagnitude > .01f)
            {
                Vector3 low = body.position - up * .75f;
                if (Physics.SphereCast(low, capsule.radius * .8f, ahead.normalized, out var bank, .65f, Planets.Placement.PhysicsLayers.BodyMask,
                        QueryTriggerInteraction.Ignore) && bank.collider.attachedRigidbody != body)
                    wanted = ahead * .8f + up * 3;
            }
            Vector3 change = frameVelocity + wanted - body.linearVelocity;
            body.AddForce(Vector3.ClampMagnitude(change, 18 * Time.fixedDeltaTime), ForceMode.VelocityChange);
            // Rings on the surface: every stroke while moving, a slow pulse while treading water.
            if (!under && Time.time >= nextRipple)
            {
                bool moving = ahead.sqrMagnitude > .5f;
                nextRipple = Time.time + (moving ? .42f : 1.5f);
                Art.WaterRipples.Add(body.position + up * depth, moving ? 1 : .55f);
            }
        }

        private float nextRipple;
    }
}
