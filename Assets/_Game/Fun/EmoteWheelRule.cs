using System;
using PlanetHarvest.Characters;

namespace PlanetHarvest.Fun
{
    /// <summary>One field of the emote wheel: a one-shot gesture or an emote that is held until the player moves.</summary>
    public readonly struct EmoteEntry
    {
        /// <summary>Localization key of the name and the id of the icon.</summary>
        public readonly string Id;
        public readonly Gesture Gesture;
        public readonly Emote Held;
        /// <summary>Seconds a held emote ends by itself (0 = until the player moves).</summary>
        public readonly float Seconds;

        public EmoteEntry(string id, Gesture gesture, Emote held = Emote.None, float seconds = 0)
        {
            Id = id;
            Gesture = gesture;
            Held = held;
            Seconds = seconds;
        }

        public bool IsHeld => Held != Emote.None;
        public string Key => "emote." + Id;
    }

    /// <summary>
    /// The emote wheel (pure): eight fields, the first at the top, clockwise. The pointer picks a field by its direction
    /// once it left the dead zone in the middle; a tap that never left it repeats the last emote.
    /// </summary>
    public static class EmoteWheelRule
    {
        public const int Slots = 8;
        /// <summary>Share of the wheel radius the pointer must leave before a field counts.</summary>
        public const float DeadZone = .3f;
        /// <summary>A key press shorter than this (seconds) that picked no field repeats the last emote.</summary>
        public const float TapSeconds = .22f;
        /// <summary>Seconds a one-shot gesture shows the own figure from outside.</summary>
        public const float GestureSeconds = 2.2f;

        public static readonly EmoteEntry[] Entries =
        {
            new EmoteEntry("wave", Gesture.Wave),
            new EmoteEntry("cheer", Gesture.Switch, Emote.Cheer, 3f),
            new EmoteEntry("dance", Gesture.Switch, Emote.Dance),
            new EmoteEntry("clap", Gesture.Clap),
            new EmoteEntry("highfive", Gesture.HighFive),
            new EmoteEntry("point", Gesture.Point),
            new EmoteEntry("sit", Gesture.Switch, Emote.SitGround),
            new EmoteEntry("shrug", Gesture.Shrug)
        };

        /// <summary>
        /// The field under a pointer at (<paramref name="x"/>, <paramref name="y"/>) from the middle (y up), in units of
        /// the wheel radius; -1 inside the dead zone.
        /// </summary>
        public static int Slot(float x, float y)
        {
            if (x * x + y * y < DeadZone * DeadZone) return -1;
            // 0° = up, clockwise
            double angle = Math.Atan2(x, y) * (180 / Math.PI);
            if (angle < 0) angle += 360;
            return (int)Math.Floor((angle + 180.0 / Slots) / (360.0 / Slots)) % Slots;
        }

        /// <summary>Direction of the middle of a field (unit vector, y up).</summary>
        public static void Direction(int slot, out float x, out float y)
        {
            double angle = slot * (360.0 / Slots) * (Math.PI / 180);
            x = (float)Math.Sin(angle);
            y = (float)Math.Cos(angle);
        }

        /// <summary>The pointer after a move, kept inside the wheel (units of the radius).</summary>
        public static void Move(ref float x, ref float y, float dx, float dy)
        {
            x += dx;
            y += dy;
            double length = Math.Sqrt(x * x + y * y);
            if (length <= 1) return;
            x = (float)(x / length);
            y = (float)(y / length);
        }
    }
}
