using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>
    /// Hands the light of the rooms to the shaders (<c>Art/Shaders/RoomLight.hlsl</c>) while somebody is aboard or close,
    /// and switches it off everywhere else: on the planet it costs one comparison. The numbers come from
    /// <see cref="RoomLightRules"/>, strengths from the shader look. Picture only, nothing here is saved or sent.
    /// </summary>
    internal sealed class RoomLight
    {
        private static readonly int OnId = Shader.PropertyToID("_PH_RoomOn"), SpaceId = Shader.PropertyToID("_PH_RoomSpace"),
            LowId = Shader.PropertyToID("_PH_RoomLo"), HighId = Shader.PropertyToID("_PH_RoomHi"), LampId = Shader.PropertyToID("_PH_RoomLamp"),
            FillId = Shader.PropertyToID("_PH_RoomFill"), SpotId = Shader.PropertyToID("_PH_RoomSpot"),
            SpotLightId = Shader.PropertyToID("_PH_RoomSpotLight"), MoreId = Shader.PropertyToID("_PH_RoomMore");

        /// <summary>LightMode of the ink mask pass (Art/ShaderLookFeature).</summary>
        private const string InkPass = "PHInkMask";

        private readonly Vector4[] low = new Vector4[RoomLightRules.RoomCount], high = new Vector4[RoomLightRules.RoomCount],
            lamp = new Vector4[RoomLightRules.RoomCount], fill = new Vector4[RoomLightRules.RoomCount];
        private readonly StationLayout layout;
        private readonly Material[] inked;
        private bool on;
        private int revision = -1;
        private float dimmed = -1;

        /// <summary><paramref name="inked"/>: the paint of the station that takes the ink lines of the look.</summary>
        public RoomLight(StationLayout layout, params Material[] inked)
        {
            this.layout = layout;
            this.inked = inked;
        }

        /// <summary>Call every frame after the station has moved. Writes the numbers of the rooms only when they change.</summary>
        public void Follow(Transform station, bool watched, float reveal)
        {
            // Lines also show on the station in the sky, so they follow the look whether it is watched or not.
            bool changed = revision != ShaderLook.Revision;
            if (changed)
            {
                revision = ShaderLook.Revision;
                bool lines = ShaderLook.Active.stationInk;
                foreach (var material in inked)
                    if (material) material.SetShaderPassEnabled(InkPass, lines);
            }
            if (!watched || !layout.HasRooms)
            {
                Off();
                return;
            }
            if (!on || changed || dimmed != reveal) Push(reveal);
            Shader.SetGlobalMatrix(SpaceId, station.worldToLocalMatrix);
        }

        /// <summary>Back to the light of the sun everywhere.</summary>
        public void Off()
        {
            if (!on) return;
            on = false;
            Shader.SetGlobalFloat(OnId, 0);
        }

        private void Push(float reveal)
        {
            var look = ShaderLook.Active;
            for (int i = 0; i < RoomLightRules.RoomCount; i++)
            {
                var room = (StationRoom)i;
                low[i] = RoomLightRules.Low(room, layout.Rooms[i]);
                high[i] = RoomLightRules.High(room, layout.Rooms[i]);
                lamp[i] = RoomLightRules.Lamp(room, look.stationLamp, reveal);
                fill[i] = RoomLightRules.Fill(room, look.stationFill, reveal);
            }
            Shader.SetGlobalVectorArray(LowId, low);
            Shader.SetGlobalVectorArray(HighId, high);
            Shader.SetGlobalVectorArray(LampId, lamp);
            Shader.SetGlobalVectorArray(FillId, fill);
            Vector4 stage = layout.Turntable.position;
            stage.w = RoomLightRules.StageRadius;
            Shader.SetGlobalVector(SpotId, stage);
            Shader.SetGlobalVector(SpotLightId, RoomLightRules.Stage(look.stationLamp));
            Shader.SetGlobalVector(MoreId, new Vector4(look.stationDots, RoomLightRules.Blend, 0, 0));
            Shader.SetGlobalFloat(OnId, 1);
            dimmed = reveal;
            on = true;
        }
    }
}
