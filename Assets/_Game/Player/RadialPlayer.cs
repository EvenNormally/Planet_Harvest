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
        private IGravityProvider gravity;
        private Vector3 lastFrameVelocity;
        /// <summary>Current source of "down": the planet by default, the station deck while aboard.</summary>
        public IGravityProvider Gravity
        {
            get => gravity ??= new PlanetGravity(moon);
            set
            {
                gravity = value ?? new PlanetGravity(moon);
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
            if (Captured)
            {
                Vector2 delta = look.ReadValue<Vector2>();
                float sensitivity = look.activeControl?.device is Gamepad ? 120f * Time.deltaTime : 0.12f;
                pendingYaw += delta.x * sensitivity;
                pitch = Mathf.Clamp(pitch - delta.y * sensitivity, -85, 85);
                eyes.localRotation = Quaternion.Euler(pitch, 0, 0);
            }
            movement = Captured ? Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1) : Vector2.zero;
            if (Captured && jump.WasPressedThisFrame()) jumpQueued = true;
            jumpHeld = Captured && jump.IsPressed();
            if (Captured && dash != null && dash.WasPressedThisFrame()) dashQueued = true;
            bool sprintHeld = Captured && sprint != null && sprint.IsPressed();
            Sprinting = sprintHeld && (flying || movement.y > .2f);
            // Flight and swimming: Space up, C / left Ctrl / gamepad B down.
            var keys = Keyboard.current;
            flyVertical = !Captured ? 0 : (jump.IsPressed() ? 1 : 0)
                - ((keys != null && (keys.cKey.isPressed || keys.leftCtrlKey.isPressed)) || (Gamepad.current?.buttonEast.isPressed ?? false) ? 1 : 0);
        }

        private void FixedUpdate()
        {
            if (seated)
            {
                // The vehicle carries the body; no forces, no ground probe.
                IsGrounded = true;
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
            rotation = Quaternion.AngleAxis(pendingYaw, up) * rotation;
            pendingYaw = 0;
            body.MoveRotation(rotation);
            if (flying)
            {
                // Noclip flight along the view (developer mode): no gravity, no ground contact.
                Transform view = eyes ? eyes : transform;
                Vector3 direction = view.forward * movement.y + view.right * movement.x + up * flyVertical;
                body.linearVelocity = frameVelocity + Vector3.ClampMagnitude(direction, 1) * FlySpeed * (Sprinting ? 3 : 1);
                IsGrounded = false;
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
            int count = Physics.SphereCastNonAlloc(footSphere + up * probeLift, capsule.radius - probeInset,
                -up, groundHits, probeLift + 0.15f, Planets.Placement.PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            IsGrounded = false;
            for (int i = 0; i < count; i++)
            {
                var hit = groundHits[i];
                if (hit.collider.attachedRigidbody == body || Vector3.Dot(hit.normal, up) < 0.5f || hit.distance >= nearest) continue;
                nearest = hit.distance;
                groundNormal = hit.normal;
                IsGrounded = Vector3.Dot(body.linearVelocity - frameVelocity, up) <= 1;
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
                Swim(up, rotation, frameVelocity, waterDepth);
                return;
            }

            Vector3 tangent = rotation * new Vector3(movement.x, 0, movement.y);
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
            // Keep the capsule on the actual mesh at contacts between chunk colliders.
            // A mined-away floor produces no hit, so gravity takes over immediately.
            if (IsGrounded && !jumpQueued && nearest < probeLift + probeInset)
            {
                float correction = Mathf.Min((probeLift + probeInset - nearest) / Time.fixedDeltaTime, 1f);
                float inwardSpeed = Vector3.Dot(body.linearVelocity - frameVelocity, groundNormal);
                body.AddForce(groundNormal * Mathf.Max(0, correction - inwardSpeed), ForceMode.VelocityChange);
            }
            if (IsGrounded) airJumpsUsed = 0;
            if (jumpQueued && (IsGrounded || airJumpsUsed < AirJumps))
            {
                if (!IsGrounded) airJumpsUsed++;
                body.AddForce(up * (settings.JumpSpeed * JumpFactor - Vector3.Dot(body.linearVelocity - frameVelocity, up)), ForceMode.VelocityChange);
                IsGrounded = false;
            }
            jumpQueued = false;
            // Thrusters: hold jump in the air; they hold the stage's climb rate along the radial up (gravity included).
            float radialSpeed = Vector3.Dot(body.linearVelocity - frameVelocity, up);
            float thrust = thrustState.Step(Time.fixedDeltaTime, jumpHeld, IsGrounded, BoostsLocked, ThrustLevel, radialSpeed, settings.Gravity);
            if (thrust > 0) body.AddForce(up * thrust, ForceMode.Acceleration);
            // Constant magnitude on every hemisphere; Unity's global gravity is disabled above.
            body.AddForce(source.Acceleration(body.position, settings.Gravity), ForceMode.Acceleration);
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
