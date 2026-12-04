using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Controls of the build mode: the action map "Build" of the player's input asset (InputSystem_Actions; rebindable in
    /// the settings like the rest of the asset). An older asset without the map gets the same bindings created in code.
    /// The map is enabled only while building (build tool in hand, preview running or build panel open), so its keys do
    /// nothing elsewhere. Reading the flags allocates nothing.
    /// <para>Keyboard/mouse: V panel, LMB/E confirm, RMB/Esc cancel, R/Q turn, G snapping, M move, N dismantle, T upgrade,
    /// U build tier. Gamepad (plan §3.1): R3 panel, RT/A confirm, B cancel, RB/LB turn, L3 snapping, X move, Y upgrade,
    /// d-pad right build tier.</para>
    /// </summary>
    public sealed class BuildInput
    {
        public const string MapName = "Build";
        private readonly InputActionMap map;
        private readonly InputAction panel, confirm, cancel, rotateRight, rotateLeft, snap, move, remove, upgrade, tier;
        private readonly bool owned;

        /// <summary>True when the map came from the input asset (false: created in code as fallback).</summary>
        public bool FromAsset => !owned;

        public BuildInput(InputActionAsset asset)
        {
            map = asset != null ? asset.FindActionMap(MapName, false) : null;
            if (map == null || map.FindAction("Panel", false) == null)
            {
                map = CreateFallback();
                owned = true;
            }
            panel = map.FindAction("Panel", false);
            confirm = map.FindAction("Confirm", false);
            cancel = map.FindAction("Cancel", false);
            rotateRight = map.FindAction("RotateRight", false);
            rotateLeft = map.FindAction("RotateLeft", false);
            snap = map.FindAction("Snap", false);
            move = map.FindAction("Move", false);
            remove = map.FindAction("Remove", false);
            upgrade = map.FindAction("Upgrade", false);
            tier = map.FindAction("Tier", false);
            map.Disable();
        }

        /// <summary>Same bindings as the asset map (old asset versions, tests without the asset).</summary>
        public static InputActionMap CreateFallback()
        {
            var created = new InputActionMap(MapName);
            Add(created, "Panel", "<Keyboard>/v", "<Gamepad>/rightStickPress");
            Add(created, "Confirm", "<Mouse>/leftButton", "<Keyboard>/e", "<Gamepad>/rightTrigger", "<Gamepad>/buttonSouth");
            Add(created, "Cancel", "<Mouse>/rightButton", "<Keyboard>/escape", "<Gamepad>/buttonEast");
            Add(created, "RotateRight", "<Keyboard>/r", "<Gamepad>/rightShoulder");
            Add(created, "RotateLeft", "<Keyboard>/q", "<Gamepad>/leftShoulder");
            Add(created, "Snap", "<Keyboard>/g", "<Gamepad>/leftStickPress");
            Add(created, "Move", "<Keyboard>/m", "<Gamepad>/buttonWest");
            Add(created, "Remove", "<Keyboard>/n");
            Add(created, "Upgrade", "<Keyboard>/t", "<Gamepad>/buttonNorth");
            Add(created, "Tier", "<Keyboard>/u", "<Gamepad>/dpad/right");
            return created;
        }

        private static void Add(InputActionMap target, string name, params string[] bindings)
        {
            var action = target.AddAction(name, InputActionType.Button);
            foreach (var binding in bindings) action.AddBinding(binding);
        }

        /// <summary>Enables the map while building and disables it otherwise (call once per frame before reading).</summary>
        public void Sync(bool building)
        {
            if (building == map.enabled) return;
            if (building) map.Enable();
            else map.Disable();
        }

        public bool Enabled => map.enabled;
        public bool Panel => Pressed(panel);
        public bool Confirm => Pressed(confirm);
        public bool Cancel => Pressed(cancel);
        public bool RotateRight => Pressed(rotateRight);
        public bool RotateLeft => Pressed(rotateLeft);
        public bool Snap => Pressed(snap);
        public bool Move => Pressed(move);
        public bool Remove => Pressed(remove);
        public bool Upgrade => Pressed(upgrade);
        public bool Tier => Pressed(tier);

        private static bool Pressed(InputAction action) => action != null && action.enabled && action.WasPressedThisFrame();

        /// <summary>Releases a map created in code (the asset map belongs to the player).</summary>
        public void Dispose()
        {
            if (!owned) return;
            map.Disable();
            map.Dispose();
        }
    }
}
