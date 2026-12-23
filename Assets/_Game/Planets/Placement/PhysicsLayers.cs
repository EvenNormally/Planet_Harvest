using UnityEngine;

namespace PlanetHarvest.Planets.Placement
{
    /// <summary>
    /// Named physics layers and the ray masks built from them (B-18). Every interaction, host check, projectile and body
    /// probe uses one of these masks instead of "all layers" (~0):
    /// <list type="bullet">
    /// <item>Player (9): the capsules of the local players. Never blocks an aim, a host check or a projectile.</item>
    /// <item>Machine (10): giant robots. Hit by aiming (E), looked through by build previews and placement overlap.</item>
    /// <item>Structure (11): ruins of the coast civilisation. Tools and E pass through their walls, so the soil behind them
    /// always stays in reach of the dig (excavation sites); bodies, charges and building footprints still meet them.</item>
    /// <item>Ignore Raycast (2): heavy vehicle boxes. Looked through by everything that aims; still carries bodies.</item>
    /// </list>
    /// Masks are resolved once; a project without the named layers falls back to the old behaviour for that layer.
    /// </summary>
    public static class PhysicsLayers
    {
        public const string PlayerName = "Player", MachineName = "Machine", StructureName = "Structure";
        public const int IgnoreRaycast = 2;

        private static bool resolved;
        private static int player = -1, machine = -1, structure = -1;
        private static int interaction, body, projectile, seeThrough;

        /// <summary>Layer of the local player capsules (Default if the project has no "Player" layer).</summary>
        public static int Player
        {
            get
            {
                Resolve();
                return Mathf.Max(0, player);
            }
        }

        /// <summary>Layer of the giant robots (Ignore Raycast if the project has no "Machine" layer, as before).</summary>
        public static int Machine
        {
            get
            {
                Resolve();
                return machine > 0 ? machine : IgnoreRaycast;
            }
        }

        /// <summary>Layer of the coast ruins (Default if the project has no "Structure" layer: walls block the aim, as before).</summary>
        public static int Structure
        {
            get
            {
                Resolve();
                return Mathf.Max(0, structure);
            }
        }

        /// <summary>
        /// Aiming with tools and E, and the host's check of a guest's aim: terrain, buildings, decks, intakes and
        /// machines; never a player capsule, a heavy vehicle box or the wall of a ruin.
        /// </summary>
        public static int InteractionMask
        {
            get
            {
                Resolve();
                return interaction;
            }
        }

        /// <summary>Ground and bank probes of a walking body: everything but player capsules (own one included).</summary>
        public static int BodyMask
        {
            get
            {
                Resolve();
                return body;
            }
        }

        /// <summary>Thrown charges: terrain, decks, buildings and machines; never a player capsule or a vehicle box.</summary>
        public static int ProjectileMask
        {
            get
            {
                Resolve();
                return projectile;
            }
        }

        /// <summary>Layers build previews, placement overlap and build rays look through (vehicles and machines).</summary>
        public static int SeeThrough
        {
            get
            {
                Resolve();
                return seeThrough;
            }
        }

        private static void Resolve()
        {
            if (resolved) return;
            player = LayerMask.NameToLayer(PlayerName);
            machine = LayerMask.NameToLayer(MachineName);
            structure = LayerMask.NameToLayer(StructureName);
            int playerBit = player > 0 ? 1 << player : 0;
            int machineBit = machine > 0 ? 1 << machine : 0;
            int structureBit = structure > 0 ? 1 << structure : 0;
            seeThrough = (1 << IgnoreRaycast) | machineBit;
            interaction = ~((1 << IgnoreRaycast) | playerBit | structureBit);
            body = ~playerBit;
            projectile = ~((1 << IgnoreRaycast) | playerBit);
            resolved = true;
        }
    }
}
