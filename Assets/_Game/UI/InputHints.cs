using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace PlanetHarvest.UI
{
    /// <summary>Which kind of device the player used last.</summary>
    public enum InputScheme { KeyboardMouse = 0, Gamepad = 1 }

    /// <summary>
    /// Keys the game still reads directly from the device (<c>Keyboard.current</c>, <c>Gamepad.current</c>) instead of
    /// through an input action. <see cref="InputHints.Raw(GuideKey)"/> names them for the scheme used last, so the key
    /// list never prints a keyboard letter while a gamepad is in hand. The reading code is not changed by this table;
    /// a key that moves there must move here (ActionGuideTests names every entry).
    /// </summary>
    public enum GuideKey
    {
        None, Inventory, ToolOption, Scan, Sonar, Skills, Logistics, Demolish, Link, Robot, GiantRobot, Beam, QuickThrow,
        CancelTool, Pause, Settings, Help, Slots, Map,
        /// <summary>The emote wheel (held), walking, and steering a mallet or rods at a game table (#543, #547).</summary>
        Emote, Walk, Steer
    }

    /// <summary>
    /// Key hints that show the control that is really bound (ENTSCHEIDUNGEN.md #174): "V · Bauplan öffnen" on the
    /// keyboard becomes "D-Pad Up · …" on a gamepad and follows a rebind. An action is named by its path in the input
    /// asset ("Build/Panel"); the text is the first binding of the scheme used last. Texts are cached per action and
    /// scheme, so reading a hint every frame allocates nothing; <see cref="Revision"/> tells a view when to rebuild its
    /// label (device changed, binding changed, other asset).
    /// <para>The scheme follows performed actions only (<see cref="InputSystem.onActionChange"/>: one callback per
    /// performed action, no polling and no garbage). Mouse movement, the wheel and a resting stick never switch it, so
    /// the hints do not flicker.</para>
    /// </summary>
    public static class InputHints
    {
        /// <summary>Shown for an action path that does not exist.</summary>
        public const string Unknown = "?";
        /// <summary>Shown when the action has no binding for the scheme.</summary>
        public const string Unbound = "-";
        /// <summary>A stick counts as used beyond this deflection.</summary>
        private const float StickThreshold = .5f;

        private static InputActionAsset asset;
        private static readonly List<InputActionMap> extraMaps = new List<InputActionMap>(2);
        private static readonly Dictionary<string, string>[] keys = { new Dictionary<string, string>(), new Dictionary<string, string>() };
        private static readonly Dictionary<string, string>[] chips = { new Dictionary<string, string>(), new Dictionary<string, string>() };
        private static readonly HashSet<string> warned = new HashSet<string>();
        private static readonly StringBuilder builder = new StringBuilder(32);
        private static bool hooked;

        /// <summary>Device kind used last (keyboard and mouse until a gamepad is used).</summary>
        public static InputScheme Scheme { get; private set; }

        /// <summary>Changes whenever a hint text may have changed.</summary>
        public static int Revision { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Detach();
            Scheme = InputScheme.KeyboardMouse;
            warned.Clear();
        }

        /// <summary>Uses the actions of <paramref name="actions"/> and starts following the device. Safe to call again.</summary>
        public static void Attach(InputActionAsset actions)
        {
            if (!hooked)
            {
                InputSystem.onActionChange += OnActionChange;
                hooked = true;
            }
            if (asset == actions) return;
            asset = actions;
            Invalidate();
        }

        /// <summary>Adds a map that is not part of the asset (the build map created in code for old assets).</summary>
        public static void AttachMap(InputActionMap map)
        {
            if (map == null || extraMaps.Contains(map)) return;
            extraMaps.Add(map);
            Invalidate();
        }

        public static void Detach()
        {
            if (hooked) InputSystem.onActionChange -= OnActionChange;
            hooked = false;
            asset = null;
            extraMaps.Clear();
            Invalidate();
        }

        /// <summary>Forgets the cached texts (after a rebind or a reset of the bindings).</summary>
        public static void Invalidate()
        {
            for (int i = 0; i < keys.Length; i++)
            {
                keys[i].Clear();
                chips[i].Clear();
            }
            Revision++;
        }

        /// <summary>Sets the scheme directly (tests, or a menu that knows the device).</summary>
        public static void Use(InputScheme scheme)
        {
            if (Scheme == scheme) return;
            Scheme = scheme;
            Revision++;
        }

        /// <summary>Bound control of an action for the scheme used last, for example "V" or "R3".</summary>
        public static string Key(string actionPath) => Key(actionPath, Scheme);

        public static string Key(string actionPath, InputScheme scheme)
        {
            if (string.IsNullOrEmpty(actionPath)) return Unknown;
            Dictionary<string, string> cache = keys[(int)scheme];
            if (cache.TryGetValue(actionPath, out string text)) return text;
            InputAction action = Find(actionPath);
            if (action == null)
            {
                if ((asset != null || extraMaps.Count > 0) && warned.Add(actionPath))
                    Debug.LogWarning($"InputHints: Aktion {actionPath} fehlt in den Eingabeaktionen.");
                text = Unknown;
            }
            else text = Display(action, scheme);
            cache[actionPath] = text;
            return text;
        }

        /// <summary>The key as a chip token ("[V]") that <see cref="UiText.Keys"/> turns into a key marker.</summary>
        public static string Chip(string actionPath)
        {
            if (string.IsNullOrEmpty(actionPath)) return "[" + Unknown + "]";
            Dictionary<string, string> cache = chips[(int)Scheme];
            if (cache.TryGetValue(actionPath, out string text)) return text;
            text = "[" + Key(actionPath, Scheme) + "]";
            cache[actionPath] = text;
            return text;
        }

        /// <summary>Name of a directly read key for the scheme used last; <see cref="Unbound"/> when the device has none.</summary>
        public static string Raw(GuideKey key) => Raw(key, Scheme);

        public static string Raw(GuideKey key, InputScheme scheme)
        {
            bool pad = scheme == InputScheme.Gamepad;
            switch (key)
            {
                case GuideKey.Inventory: return pad ? "Select" : "Tab";
                case GuideKey.ToolOption: return pad ? "D-Pad Right" : "R";
                case GuideKey.Scan: return pad ? Unbound : "Z";
                case GuideKey.Sonar: return pad ? Unbound : "X";
                case GuideKey.Skills: return pad ? Unbound : "K";
                case GuideKey.Logistics: return pad ? Unbound : "P";
                case GuideKey.Demolish: return pad ? Unbound : "N";
                case GuideKey.Link: return pad ? Unbound : "O";
                case GuideKey.Robot: return pad ? "D-Pad Left" : "J";
                case GuideKey.GiantRobot: return pad ? Unbound : "H";
                case GuideKey.Beam: return pad ? Unbound : "B";
                case GuideKey.QuickThrow: return pad ? Unbound : "G";
                case GuideKey.CancelTool: return pad ? "LT" : "RMB";
                case GuideKey.Pause: return pad ? "Start" : "Esc";
                case GuideKey.Settings: return pad ? Unbound : "F10";
                case GuideKey.Help: return pad ? Unbound : "F1";
                case GuideKey.Slots: return pad ? "LB/RB" : "1-0";
                case GuideKey.Map: return pad ? Unbound : "M";
                case GuideKey.Emote: return pad ? "RT" : "T";
                case GuideKey.Walk: return pad ? "L-Stick" : "WASD";
                case GuideKey.Steer: return pad ? "L-Stick" : "Mouse";
                default: return Unknown;
            }
        }

        /// <summary>Glyph of a mouse control, so "LMB" reads as a picture; null for every other key.</summary>
        public static Icon? Glyph(string key)
        {
            switch (key)
            {
                case "LMB": return Icon.MouseLeft;
                case "RMB": return Icon.MouseRight;
                case "Wheel": return Icon.MouseWheel;
                default: return null;
            }
        }

        /// <summary>First control bound to an action for a scheme; <see cref="Unbound"/> without one.</summary>
        public static string Display(InputAction action, InputScheme scheme) => Keys(action, scheme, 1);

        /// <summary>Up to <paramref name="maxCount"/> bound controls of a scheme, joined with "/" ("LMB/E"). Allocates.</summary>
        public static string Keys(InputAction action, InputScheme scheme, int maxCount)
        {
            if (action == null) return Unknown;
            builder.Length = 0;
            int found = 0;
            var bindings = action.bindings;
            for (int i = 0; i < bindings.Count && found < maxCount; i++)
            {
                InputBinding binding = bindings[i];
                if (binding.isComposite || binding.isPartOfComposite || !BelongsTo(binding, scheme)) continue;
                string name = Short(binding.effectivePath);
                if (name == null)
                    name = Tidy(action.GetBindingDisplayString(i, InputBinding.DisplayStringOptions.DontIncludeInteractions));
                if (string.IsNullOrEmpty(name)) continue;
                if (found > 0) builder.Append('/');
                builder.Append(name);
                found++;
            }
            return found == 0 ? Unbound : builder.ToString();
        }

        /// <summary>
        /// Short name of well-known controls from their binding path ("&lt;Gamepad&gt;/rightStickPress" → "R3",
        /// "&lt;Mouse&gt;/rightButton" → "RMB", "&lt;Keyboard&gt;/escape" → "Esc"); null when the display name of the input
        /// system should be used (letters and digits follow the keyboard layout there).
        /// </summary>
        public static string Short(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            int slash = path.IndexOf('/');
            string control = slash >= 0 ? path.Substring(slash + 1) : path;
            switch (control)
            {
                case "leftButton": return "LMB";
                case "rightButton": return "RMB";
                case "middleButton": return "MMB";
                case "scroll": case "scroll/y": return "Wheel";
                case "buttonSouth": return "A";
                case "buttonEast": return "B";
                case "buttonWest": return "X";
                case "buttonNorth": return "Y";
                case "rightTrigger": return "RT";
                case "leftTrigger": return "LT";
                case "rightShoulder": return "RB";
                case "leftShoulder": return "LB";
                case "rightStickPress": return "R3";
                case "leftStickPress": return "L3";
                case "leftStick": return "L-Stick";
                case "rightStick": return "R-Stick";
                case "dpad/up": return "D-Pad Up";
                case "dpad/down": return "D-Pad Down";
                case "dpad/left": return "D-Pad Left";
                case "dpad/right": return "D-Pad Right";
                case "start": return "Start";
                case "select": return "Select";
                case "escape": return "Esc";
                case "enter": case "numpadEnter": return "Enter";
                case "space": return "Space";
                case "tab": return "Tab";
                case "backspace": return "Backspace";
                case "pageUp": return "PgUp";
                case "pageDown": return "PgDn";
                case "leftShift": case "rightShift": case "shift": return "Shift";
                case "leftCtrl": case "rightCtrl": case "ctrl": return "Ctrl";
                case "leftAlt": case "rightAlt": case "alt": return "Alt";
                case "upArrow": return "Up";
                case "downArrow": return "Down";
                case "leftArrow": return "Left";
                case "rightArrow": return "Right";
                default: return null;
            }
        }

        /// <summary>True if a binding belongs to a scheme: by the device in its path, otherwise by its binding groups.</summary>
        public static bool BelongsTo(InputBinding binding, InputScheme scheme)
        {
            string path = binding.effectivePath;
            if (!string.IsNullOrEmpty(path) && path[0] == '<')
            {
                bool pad = path.StartsWith("<Gamepad>", StringComparison.Ordinal) ||
                    path.StartsWith("<XInputController>", StringComparison.Ordinal) ||
                    path.StartsWith("<DualShockGamepad>", StringComparison.Ordinal);
                bool desk = path.StartsWith("<Keyboard>", StringComparison.Ordinal) ||
                    path.StartsWith("<Mouse>", StringComparison.Ordinal) || path.StartsWith("<Pointer>", StringComparison.Ordinal);
                if (pad || desk) return scheme == InputScheme.Gamepad ? pad : desk;
            }
            return HasGroup(binding.groups, scheme == InputScheme.Gamepad ? "Gamepad" : "Keyboard&Mouse");
        }

        private static bool HasGroup(string groups, string group)
        {
            if (string.IsNullOrEmpty(groups)) return false;
            int at = 0;
            while (at < groups.Length)
            {
                int end = groups.IndexOf(';', at);
                if (end < 0) end = groups.Length;
                if (end - at == group.Length && string.CompareOrdinal(groups, at, group, 0, group.Length) == 0) return true;
                at = end + 1;
            }
            return false;
        }

        private static string Tidy(string display)
        {
            if (string.IsNullOrEmpty(display)) return display;
            display = display.Trim();
            return display.Length == 1 ? display.ToUpperInvariant() : display;
        }

        private static InputAction Find(string actionPath)
        {
            InputAction action = asset != null ? asset.FindAction(actionPath, false) : null;
            if (action != null) return action;
            int slash = actionPath.IndexOf('/');
            for (int i = 0; i < extraMaps.Count; i++)
            {
                InputActionMap map = extraMaps[i];
                if (slash < 0) action = map.FindAction(actionPath, false);
                else if (string.CompareOrdinal(map.name, 0, actionPath, 0, slash) == 0 && map.name.Length == slash)
                    action = map.FindAction(actionPath.Substring(slash + 1), false);
                if (action != null) return action;
            }
            return null;
        }

        private static void OnActionChange(object source, InputActionChange change)
        {
            if (change == InputActionChange.BoundControlsChanged)
            {
                Invalidate();
                return;
            }
            if (change != InputActionChange.ActionPerformed) return;
            InputControl control = (source as InputAction)?.activeControl;
            if (control == null) return;
            InputDevice device = control.device;
            if (device is Gamepad)
            {
                // Buttons and triggers count at once, a stick only when it is clearly moved (drift never switches).
                if (!(control is ButtonControl) && control.EvaluateMagnitude() < StickThreshold) return;
                Use(InputScheme.Gamepad);
            }
            else if (device is Keyboard) Use(InputScheme.KeyboardMouse);
            else if (device is Mouse && control is ButtonControl) Use(InputScheme.KeyboardMouse);
        }
    }
}
