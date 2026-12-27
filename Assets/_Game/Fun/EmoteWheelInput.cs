using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Fun
{
    /// <summary>
    /// The hand on the emote wheel (#543): the key that holds it open, the pointer that mouse or right stick move and
    /// the field it lies on when the key lets go. Shared by the planet (<see cref="FunDriver"/>) and the lobby room
    /// (<see cref="LobbyEmotes"/>); which field lies where says <see cref="EmoteWheelRule"/>.
    /// </summary>
    public sealed class EmoteWheelInput
    {
        /// <summary>Pixels of mouse travel from the middle of the wheel to its rim.</summary>
        public const float WheelPixels = 120;

        private float since, x, y;
        private int last;

        public bool Open { get; private set; }
        /// <summary>Pointer in units of the wheel radius (y up).</summary>
        public Vector2 Pointer => new Vector2(x, y);
        /// <summary>The field under the pointer (-1 = none or wheel closed).</summary>
        public int Slot => Open ? EmoteWheelRule.Slot(x, y) : -1;

        /// <summary>True while the emote key (T, right trigger) is down.</summary>
        public static bool KeyDown()
        {
            var keys = Keyboard.current;
            var pad = Gamepad.current;
            return keys?.tKey.isPressed == true || (pad != null && pad.rightTrigger.ReadValue() > .5f);
        }

        public void Begin()
        {
            Open = true;
            since = Time.unscaledTime;
            x = y = 0;
        }

        /// <summary>One frame of pointer travel: the right stick points, the mouse pushes.</summary>
        public void Move()
        {
            var stick = Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;
            if (stick.sqrMagnitude > .16f)
            {
                x = stick.x;
                y = stick.y;
                return;
            }
            var mouse = Mouse.current;
            if (mouse == null) return;
            var delta = mouse.delta.ReadValue() / WheelPixels;
            EmoteWheelRule.Move(ref x, ref y, delta.x, delta.y);
        }

        /// <summary>
        /// Closes the wheel. The entry to play (index into <see cref="EmoteWheelRule.Entries"/>): the field under the
        /// pointer, the last one after a tap that picked none, or -1 (nothing chosen, or <paramref name="choose"/> false).
        /// </summary>
        public int End(bool choose)
        {
            if (!Open) return -1;
            int slot = EmoteWheelRule.Slot(x, y);
            bool tap = Time.unscaledTime - since < EmoteWheelRule.TapSeconds;
            Open = false;
            if (!choose) return -1;
            if (slot >= 0) last = slot;
            else if (!tap) return -1;
            return last;
        }
    }
}
