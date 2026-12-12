using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Blender custom properties (<c>ph_*</c>) of one imported model part, written by the editor import
    /// (AssetPostprocessor.OnPostprocessGameObjectWithUserProperties) and read by gameplay code. Also keeps the
    /// local mesh bounds, because collider proxies and keep-out volumes lose their renderer on import.
    /// </summary>
    public sealed class ModelPart : MonoBehaviour
    {
        [SerializeField] private string follows, anim, role, module, note;
        [SerializeField] private bool colliderProxy, keepout, nonMinable, optional;
        [SerializeField] private float travelMin, travelMax, length, drop, leg;
        [SerializeField] private int segmentIndex, slot = -1, port, legIndex, ramp;
        [SerializeField] private float slotAngle, platformRadius, ringRadius, towerFoot;
        [SerializeField] private bool telescope, tint;
        [SerializeField] private Bounds bounds;

        public string Follows => follows;
        public string Anim => anim;
        public string Role => role;
        public string Module => module;
        public bool ColliderProxy => colliderProxy;
        public bool Keepout => keepout;
        public bool NonMinable => nonMinable;
        public bool Optional => optional;
        public float TravelMin => travelMin;
        public float TravelMax => travelMax;
        public float Length => length;
        public float Drop => drop;
        public float Leg => leg;
        public int SegmentIndex => segmentIndex;
        /// <summary>Deck plot of a container (1-based, reservation order) or 0 for the intake hopper; -1 = no plot.</summary>
        public int Slot => slot;
        /// <summary>Direction of a plot or port around the tower (degrees, 0 = +z main ramp, 90 = +x); not scaled.</summary>
        public float SlotAngle => slotAngle;
        /// <summary>Beam port index (1-based, same as its container plot); 0 = no port.</summary>
        public int Port => port;

        /// <summary>
        /// Runtime port index of a part whose plot is chosen in the game (the elevator's water connection,
        /// <c>SpaceElevatorRig.UseWaterPort</c>): aiming at it then names that port.
        /// </summary>
        internal void AssignPort(int index) => port = index;
        /// <summary>Telescopic leg index (1-based); 0 = no leg.</summary>
        public int LegIndex => legIndex;
        /// <summary>Ramp number of a bridge module (1 = main ramp +z, 2 = rear ramp); 0 = none.</summary>
        public int Ramp => ramp;
        public bool Telescope => telescope;
        /// <summary>Vertex colour is white; the game tints it with a material colour.</summary>
        public bool Tint => tint;
        public float PlatformRadius => platformRadius;
        public float RingRadius => ringRadius;
        public float TowerFoot => towerFoot;
        /// <summary>Local bounds of the part's mesh (import scale applied).</summary>
        public Bounds Bounds => bounds;

        /// <summary>Applies one Blender property; numbers arrive in Blender units and are scaled to the import.</summary>
        public void Set(string key, object value, float scale)
        {
            switch (key)
            {
                case "ph_follows": follows = value as string; break;
                case "ph_anim": anim = value as string; break;
                case "ph_role": role = value as string; break;
                case "ph_module": module = value as string; break;
                case "ph_note": note = value as string; break;
                case "ph_collider": colliderProxy = Flag(value); break;
                case "ph_keepout": keepout = Flag(value); break;
                case "ph_non_minable": nonMinable = Flag(value); break;
                case "ph_optional": optional = Flag(value); break;
                case "ph_travel_min": travelMin = Number(value) * scale; break;
                case "ph_travel_max": travelMax = Number(value) * scale; break;
                case "ph_length": length = Number(value) * scale; break;
                case "ph_drop": drop = Number(value) * scale; break;
                case "ph_leg": leg = Number(value) * scale; break;
                case "ph_segment_index": segmentIndex = Mathf.RoundToInt(Number(value)); break;
                case "ph_slot": slot = Mathf.RoundToInt(Number(value)); break;
                case "ph_slot_angle": slotAngle = Number(value); break;
                case "ph_port": port = Mathf.RoundToInt(Number(value)); break;
                case "ph_ramp": ramp = Mathf.RoundToInt(Number(value)); break;
                case "ph_telescope": telescope = Flag(value); break;
                case "ph_tint": tint = Flag(value); break;
                case "ph_platform_radius": platformRadius = Number(value) * scale; break;
                case "ph_ring_radius": ringRadius = Number(value) * scale; break;
                case "ph_tower_foot": towerFoot = Number(value) * scale; break;
            }
        }

        public void SetBounds(Bounds value) => bounds = value;

        private static bool Flag(object value) => value switch
        {
            bool b => b,
            int i => i != 0,
            float f => f != 0,
            string s => s == "1" || s.Equals("true", System.StringComparison.OrdinalIgnoreCase),
            _ => false
        };

        private static float Number(object value) => value switch
        {
            float f => f,
            double d => (float)d,
            int i => i,
            string s => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0,
            _ => 0
        };
    }
}
