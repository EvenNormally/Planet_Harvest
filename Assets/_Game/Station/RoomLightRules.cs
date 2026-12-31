using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>The rooms of the station with lamps of their own. The order is the order of the arrays in RoomLight.hlsl.</summary>
    public enum StationRoom
    {
        Arrival = 0,
        Tools = 1,
        Upgrades = 2,
        Cupola = 3,
        Quarters = 4
    }

    /// <summary>How the lamps of a room hang: two bands along x or z under the ceiling, or a ring in its middle.</summary>
    public enum RoomLamps
    {
        AlongX,
        AlongZ,
        Ring
    }

    /// <summary>Mood of one room (colours sRGB, strengths linear).</summary>
    public readonly struct RoomMood
    {
        public readonly Color LampColour, FillColour;
        public readonly float Lamp, Fill, Niche, Glow;
        public readonly RoomLamps Lamps;

        public RoomMood(RoomLamps lamps, Color lampColour, float lamp, Color fillColour, float fill, float niche = 0, float glow = 1)
        {
            Lamps = lamps; LampColour = lampColour; Lamp = lamp; FillColour = fillColour; Fill = fill; Niche = niche; Glow = glow;
        }
    }

    /// <summary>
    /// Light of the rooms (pure): which mood a room has, how much of each room lights a place and what the shader gets
    /// (<c>Art/Shaders/RoomLight.hlsl</c>). Light goes by place, not by material: tools, figures and vehicles in a room
    /// are lit like its walls. The boxes of the rooms come from the model (<see cref="StationLayout.Rooms"/>).
    /// </summary>
    public static class RoomLightRules
    {
        public const int RoomCount = 5;

        /// <summary>Metres beyond a room over which its light fades: the length of a tunnel, so two rooms meet half and half.</summary>
        public const float Blend = 1.65f;

        /// <summary>Metres from the side walls to the bands of light under the ceiling, and radius of the ring lamp over the pad.</summary>
        public const float BandInset = .55f, RingRadius = 1.25f;

        /// <summary>Radius of the light cone at the foot of the stage and height of its lamp over it, metres.</summary>
        public const float StageRadius = 1.9f, StageLamp = 3.3f;
        public const float StageLight = .62f;
        private static readonly Color StageColour = new Color(1, .96f, .88f);

        /// <summary>Share of lamps and glowing parts of the cupola that goes out while the planet is unveiled.</summary>
        public const float RevealLamps = .88f, RevealGlow = .92f;

        private static readonly RoomMood[] Moods =
        {
            // Arrival: neutral and even, the ring over the pad is the brightest thing.
            new RoomMood(RoomLamps.Ring, new Color(1, .99f, .97f), .66f, new Color(.92f, .96f, 1), .82f),
            // Tool room: a dim aisle between bright niches.
            new RoomMood(RoomLamps.AlongZ, new Color(1, .98f, .94f), .38f, new Color(.88f, .93f, 1), .60f, 1.5f),
            // Upgrade room: a workshop, its light stands over the stage.
            new RoomMood(RoomLamps.AlongX, new Color(1, .98f, .93f), .60f, new Color(.89f, .94f, 1), .66f),
            // Cupola: dark, so the planet in the windows is the light.
            new RoomMood(RoomLamps.AlongZ, new Color(.86f, .93f, 1), .20f, new Color(.80f, .88f, 1), .40f, 0, .55f),
            // Quarters: warm like a lamp at home.
            new RoomMood(RoomLamps.AlongX, new Color(1, .92f, .80f), .60f, new Color(1, .95f, .89f), .70f, 0, .9f)
        };

        public static RoomMood Mood(StationRoom room) => Moods[(int)room];

        /// <summary>1 inside a room, falling to 0 within <see cref="Blend"/> beyond it (the same rule as in the shader).</summary>
        public static float Weight(Bounds room, Vector3 local)
        {
            Vector3 beyond = Vector3.Max(Vector3.Max(room.min - local, local - room.max), Vector3.zero);
            return Mathf.Clamp01(1 - beyond.magnitude / Blend);
        }

        /// <summary>Part of the light at a station-local place that comes from <paramref name="room"/> (0..1); 0 outside all rooms.</summary>
        public static float Share(Bounds[] rooms, StationRoom room, Vector3 local)
        {
            float sum = 0;
            for (int i = 0; i < rooms.Length; i++) sum += Weight(rooms[i], local);
            return sum > 1e-3f ? Weight(rooms[(int)room], local) / sum : 0;
        }

        /// <summary>Lower corner of a room; w tells the shader how the lamps hang (0 along x, 1 along z, 0.5 a ring).</summary>
        public static Vector4 Low(StationRoom room, Bounds box)
        {
            Vector4 low = box.min;
            low.w = Mood(room).Lamps switch { RoomLamps.AlongX => 0, RoomLamps.AlongZ => 1, _ => .5f };
            return low;
        }

        /// <summary>Upper corner of a room; w = distance of the lamps from its middle line.</summary>
        public static Vector4 High(StationRoom room, Bounds box)
        {
            Vector4 high = box.max;
            high.w = Mood(room).Lamps switch
            {
                RoomLamps.AlongX => Mathf.Max(box.extents.z - BandInset, .2f),
                RoomLamps.AlongZ => Mathf.Max(box.extents.x - BandInset, .2f),
                _ => RingRadius
            };
            return high;
        }

        /// <summary>
        /// Light of the lamps (linear) and brightness of the glowing parts (w). <paramref name="reveal"/> dims only the
        /// cupola: 0 as always, 1 nearly dark.
        /// </summary>
        public static Vector4 Lamp(StationRoom room, float strength, float reveal)
        {
            var mood = Mood(room);
            Vector4 lamp = (Vector4)mood.LampColour.linear * (mood.Lamp * Mathf.Max(0, strength) * Lit(room, reveal, RevealLamps));
            lamp.w = mood.Glow * Lit(room, reveal, RevealGlow);
            return lamp;
        }

        /// <summary>Soft light from everywhere (linear) and the light of the niches as a multiple of the lamps (w).</summary>
        public static Vector4 Fill(StationRoom room, float strength, float reveal)
        {
            var mood = Mood(room);
            Vector4 fill = (Vector4)mood.FillColour.linear * (mood.Fill * Mathf.Max(0, strength) * Lit(room, reveal, RevealLamps));
            fill.w = mood.Niche;
            return fill;
        }

        /// <summary>Light of the cone over the stage (linear), w = height of its lamp.</summary>
        public static Vector4 Stage(float strength)
        {
            Vector4 light = (Vector4)StageColour.linear * (StageLight * Mathf.Max(0, strength));
            light.w = StageLamp;
            return light;
        }

        private static float Lit(StationRoom room, float reveal, float share) =>
            room == StationRoom.Cupola ? 1 - share * Mathf.Clamp01(reveal) : 1;
    }
}
