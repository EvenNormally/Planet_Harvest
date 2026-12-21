using UnityEngine.InputSystem;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Controls of the build mode: the action map "Build" of the player's input asset (InputSystem_Actions; rebindable in
    /// the settings like the rest of the asset). An older asset without the map gets the same bindings created in code.
    /// The map is enabled only while building (preview running or build panel open), so its keys do nothing elsewhere.
    /// Reading the flags allocates nothing.
    /// <para>Keyboard/mouse: V panel, LMB/E confirm, RMB/Esc cancel, R/Q turn, G snapping, M move, N dismantle, T upgrade,
    /// U build tier, Enter builds the planned route, PageUp/PageDown the working level of a construction part. Gamepad (plan §3.1): R3 panel, RT/A
    /// confirm, B cancel, RB/LB turn, L3 snapping, X move (held: dismantle), Y upgrade or route done, d-pad right build tier, d-pad up/down the working
    /// level (only while building; on foot they stay Player/OpenBuildPanel and Player/CallCollector).</para>
    /// <para>Two field actions of the "Player" map belong here as well (ENTSCHEIDUNGEN.md #174): <c>OpenBuildPanel</c>
    /// (V / d-pad up: the build plan from anywhere on foot on the planet) and <c>CallCollector</c> (L / d-pad down: the
    /// drift collector flies to the player). They live with the player's map and are live whenever it is; an asset
    /// without them gets them created in code (a map named "Player" of its own, always enabled).</para>
    /// </summary>
    public sealed class BuildInput
    {
        public const string MapName = "Build";
        public const string FieldMapName = "Player";
        public const string OpenPanelAction = "OpenBuildPanel", CallCollectorAction = "CallCollector";
        /// <summary>Builds a planned route as it is shown (#294).</summary>
        public const string FinishAction = "Finish";
        public const string LevelUpAction = "LevelUp", LevelDownAction = "LevelDown";
        private readonly InputActionMap map;
        private readonly InputAction panel, confirm, cancel, rotateRight, rotateLeft, snap, move, remove, upgrade, tier, finish;
        private readonly InputAction levelUp, levelDown;
        private readonly bool owned;
        /// <summary>Level actions created in code when the asset's build map lacks them (null otherwise).</summary>
        private readonly InputActionMap levelMap;
        /// <summary>Field actions created in code when the asset lacks them (null otherwise).</summary>
        private readonly InputActionMap fieldMap;
        private readonly InputAction openPanel, callCollector;

        /// <summary>True when the map came from the input asset (false: created in code as fallback).</summary>
        public bool FromAsset => !owned;

        /// <summary>The build map when it was created in code (key hints must know it), else null.</summary>
        public InputActionMap CreatedMap => owned ? map : null;

        /// <summary>The field actions when they were created in code (key hints must know them), else null.</summary>
        public InputActionMap CreatedFieldMap => fieldMap;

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
            finish = map.FindAction(FinishAction, false);
            levelUp = map.FindAction(LevelUpAction, false);
            levelDown = map.FindAction(LevelDownAction, false);
            if (levelUp == null || levelDown == null)
            {
                // An older asset without the level actions: the same bindings in a small map of their own, enabled with
                // the build map.
                levelMap = CreateLevelFallback(levelUp == null, levelDown == null);
                if (levelUp == null) levelUp = levelMap.FindAction(LevelUpAction, false);
                if (levelDown == null) levelDown = levelMap.FindAction(LevelDownAction, false);
                levelMap.Disable();
            }
            map.Disable();
            openPanel = asset != null ? asset.FindAction(FieldMapName + "/" + OpenPanelAction, false) : null;
            callCollector = asset != null ? asset.FindAction(FieldMapName + "/" + CallCollectorAction, false) : null;
            if (openPanel == null || callCollector == null)
            {
                fieldMap = CreateFieldFallback(openPanel == null, callCollector == null);
                if (openPanel == null) openPanel = fieldMap.FindAction(OpenPanelAction, false);
                if (callCollector == null) callCollector = fieldMap.FindAction(CallCollectorAction, false);
                fieldMap.Enable();
            }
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
            // Pad X: a tap moves, held it dismantles.
            Add(created, "Move", "<Keyboard>/m", "<Gamepad>/buttonWest|tap");
            Add(created, "Remove", "<Keyboard>/n", "<Gamepad>/buttonWest|hold");
            Add(created, "Upgrade", "<Keyboard>/t", "<Gamepad>/buttonNorth");
            Add(created, "Tier", "<Keyboard>/u", "<Gamepad>/dpad/right");
            Add(created, FinishAction, "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<Gamepad>/buttonNorth");
            Add(created, LevelUpAction, "<Keyboard>/pageUp", "<Gamepad>/dpad/up");
            Add(created, LevelDownAction, "<Keyboard>/pageDown", "<Gamepad>/dpad/down");
            return created;
        }

        /// <summary>The level actions of the construction preview with the asset's bindings (asset maps without them).</summary>
        public static InputActionMap CreateLevelFallback(bool up = true, bool down = true)
        {
            var created = new InputActionMap(MapName + "Levels");
            if (up) Add(created, LevelUpAction, "<Keyboard>/pageUp", "<Gamepad>/dpad/up");
            if (down) Add(created, LevelDownAction, "<Keyboard>/pageDown", "<Gamepad>/dpad/down");
            return created;
        }

        /// <summary>
        /// The field actions of the "Player" map with the asset's bindings (old asset versions, tests without the asset):
        /// only the ones asked for, so an asset action is never shadowed.
        /// </summary>
        public static InputActionMap CreateFieldFallback(bool openPanelAction = true, bool callCollectorAction = true)
        {
            var created = new InputActionMap(FieldMapName);
            if (openPanelAction) Add(created, OpenPanelAction, "<Keyboard>/v", "<Gamepad>/dpad/up");
            if (callCollectorAction) Add(created, CallCollectorAction, "<Keyboard>/l", "<Gamepad>/dpad/down");
            return created;
        }

        private static void Add(InputActionMap target, string name, params string[] bindings)
        {
            var action = target.AddAction(name, InputActionType.Button);
            foreach (var binding in bindings)
            {
                int bar = binding.IndexOf('|');
                if (bar < 0) action.AddBinding(binding);
                else action.AddBinding(binding.Substring(0, bar), binding.Substring(bar + 1));
            }
        }

        /// <summary>Enables the map while building and disables it otherwise (call once per frame before reading).</summary>
        public void Sync(bool building)
        {
            if (levelMap != null && building != levelMap.enabled)
            {
                if (building) levelMap.Enable();
                else levelMap.Disable();
            }
            if (building == map.enabled) return;
            if (building) map.Enable();
            else map.Disable();
        }

        /// <summary>The level actions when they were created in code (key hints must know them), else null.</summary>
        public InputActionMap CreatedLevelMap => levelMap;

        public bool Enabled => map.enabled;
        public bool Panel => Pressed(panel);
        public bool Confirm => Pressed(confirm);
        public bool Cancel => Pressed(cancel);
        public bool RotateRight => Pressed(rotateRight);
        public bool RotateLeft => Pressed(rotateLeft);
        public bool Snap => Pressed(snap);
        public bool Move => Performed(move);
        public bool Remove => Performed(remove);
        public bool Upgrade => Pressed(upgrade);
        public bool Tier => Pressed(tier);
        /// <summary>Route building: build what is shown (Enter, pad Y).</summary>
        public bool Finish => Pressed(finish);
        /// <summary>The cancel control is held down.</summary>
        public bool CancelHeld => cancel != null && cancel.enabled && cancel.IsPressed();
        /// <summary>Construction preview: working level one storey up (PageUp, d-pad up while building).</summary>
        public bool LevelUp => Pressed(levelUp);
        /// <summary>Construction preview: working level one storey down (PageDown, d-pad down while building).</summary>
        public bool LevelDown => Pressed(levelDown);

        /// <summary>Player/OpenBuildPanel (V / d-pad up): open the build plan. Live with the player's map, not only while building.</summary>
        public bool OpenPanel => Pressed(openPanel);

        /// <summary>
        /// <see cref="OpenPanel"/> pressed on a keyboard or mouse. Inside the open panel this closes it again, while the
        /// d-pad there moves the focus (UI navigation) and must not close it.
        /// </summary>
        public bool OpenPanelByKey => Pressed(openPanel) && !(openPanel.activeControl?.device is Gamepad);

        /// <summary>Player/CallCollector (L / d-pad down): call the drift collector.</summary>
        public bool CallCollector => Pressed(callCollector);

        private static bool Pressed(InputAction action) => action != null && action.enabled && action.WasPressedThisFrame();

        /// <summary>For actions with a tap or hold binding: the moment the interaction is complete (a plain key: the press).</summary>
        private static bool Performed(InputAction action) => action != null && action.enabled && action.WasPerformedThisFrame();

        /// <summary>Releases the maps created in code (the asset maps belong to the player).</summary>
        public void Dispose()
        {
            if (fieldMap != null)
            {
                fieldMap.Disable();
                fieldMap.Dispose();
            }
            if (levelMap != null)
            {
                levelMap.Disable();
                levelMap.Dispose();
            }
            if (!owned) return;
            map.Disable();
            map.Dispose();
        }
    }
}
