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
        private InputAction move, look, jump, attack, interact, sprint;
        private Rigidbody body;
        private CapsuleCollider capsule;
        private PhysicsMaterial contactMaterial;
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private Vector2 movement;
        private float pitch, pendingYaw;
        private bool jumpQueued, menuOpen;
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
        public bool Captured { get; private set; }
        public bool MinePressed => Captured && attack.WasPressedThisFrame();
        public bool MineHeld => Captured && attack.IsPressed();
        public bool InteractPressed => Captured && interact.WasPressedThisFrame();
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
        }

        private void OnEnable() { actions.Enable(); SetCapture(true); }
        private void OnDisable()
        {
            actions.Disable(); SetCapture(false);
            movement = Vector2.zero; jumpQueued = false; pendingYaw = 0;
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
            pitch = 0;
            if (eyes) eyes.localRotation = Quaternion.identity;
            Physics.SyncTransforms();
        }

        public void SetMenuOpen(bool open)
        {
            menuOpen = open;
            menuChangedFrame = Time.frameCount;
            movement = Vector2.zero;
            pendingYaw = 0;
            jumpQueued = false;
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
            bool sprintHeld = Captured && sprint != null && sprint.IsPressed();
            Sprinting = sprintHeld && (flying || movement.y > .2f);
            // Flight: Space up, C / left Ctrl / gamepad B down.
            var keys = Keyboard.current;
            flyVertical = !Captured ? 0 : (jump.IsPressed() ? 1 : 0)
                - ((keys != null && (keys.cKey.isPressed || keys.leftCtrlKey.isPressed)) || (Gamepad.current?.buttonEast.isPressed ?? false) ? 1 : 0);
        }

        private void FixedUpdate()
        {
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
                return;
            }

            Vector3 groundNormal = up;
            Vector3 footSphere = body.position - up * (capsule.height * 0.5f - capsule.radius);
            const float probeLift = 0.35f;
            const float probeInset = 0.03f;
            int count = Physics.SphereCastNonAlloc(footSphere + up * probeLift, capsule.radius - probeInset,
                -up, groundHits, probeLift + 0.15f, ~0, QueryTriggerInteraction.Ignore);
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

            Vector3 tangent = rotation * new Vector3(movement.x, 0, movement.y);
            if (IsGrounded && tangent.sqrMagnitude > 0)
                tangent = Vector3.ProjectOnPlane(tangent, groundNormal).normalized * movement.magnitude;
            Vector3 target = tangent * settings.MoveSpeed * SpeedFactor * (Sprinting ? SprintFactor : 1);
            Vector3 current = Vector3.ProjectOnPlane(body.linearVelocity - frameVelocity, IsGrounded ? groundNormal : up);
            body.AddForce(Vector3.ClampMagnitude(target - current, 50 * Time.fixedDeltaTime), ForceMode.VelocityChange);
            // Keep the capsule on the actual mesh at contacts between chunk colliders.
            // A mined-away floor produces no hit, so gravity takes over immediately.
            if (IsGrounded && !jumpQueued && nearest < probeLift + probeInset)
            {
                float correction = Mathf.Min((probeLift + probeInset - nearest) / Time.fixedDeltaTime, 1f);
                float inwardSpeed = Vector3.Dot(body.linearVelocity - frameVelocity, groundNormal);
                body.AddForce(groundNormal * Mathf.Max(0, correction - inwardSpeed), ForceMode.VelocityChange);
            }
            if (jumpQueued && IsGrounded)
            {
                body.AddForce(up * (settings.JumpSpeed - Vector3.Dot(body.linearVelocity - frameVelocity, up)), ForceMode.VelocityChange);
                IsGrounded = false;
            }
            jumpQueued = false;
            // Constant magnitude on every hemisphere; Unity's global gravity is disabled above.
            body.AddForce(source.Acceleration(body.position, settings.Gravity), ForceMode.Acceleration);
        }
    }
}
