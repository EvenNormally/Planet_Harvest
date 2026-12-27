using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>
    /// Models of the construction kit: the Blender parts of <see cref="BuildingModelSet"/> ("Kit_Floor" …, built by
    /// Tools/Blender/konstruktion, #480) when the library has them, otherwise boxes of the rule volume
    /// (<see cref="ModuleRules.Bounds"/>; tests, old libraries). Origin and axes are those of
    /// <see cref="ModuleRules.Pose"/>: plates have their top at y = 0, stairs and ramps rise from −z to +z, edge parts
    /// run along x with the origin in the middle of the edge, the corner post stands on the origin. The same call
    /// builds the scene object (with colliders), the ghost of the build preview and the icon (without).
    /// </summary>
    public static class ModuleModels
    {
        /// <summary>Prefix of the scene objects (test contract: <c>Modul:&lt;id&gt;</c>, id of the catalogue entry).</summary>
        public const string Prefix = "Modul:";

        private static readonly Color Deck = new Color(.86f, .87f, .86f), Frame = new Color(.2f, .27f, .31f);

        /// <summary>Scene object name of a module of an entry (several of a type share it).</summary>
        public static string ObjectName(ModuleEntry entry) => Prefix + (entry != null ? entry.Id : "?");

        /// <summary>Model name of a kind in <see cref="BuildingModelSet"/>; null for an unknown kind.</summary>
        public static string ModelName(ModuleKind kind)
        {
            switch (kind)
            {
                case ModuleKind.Floor: return "Kit_Floor";
                case ModuleKind.Platform: return "Kit_Platform";
                case ModuleKind.Stairs: return "Kit_Stairs";
                case ModuleKind.Ramp: return "Kit_Ramp";
                case ModuleKind.Wall: return "Kit_Wall";
                case ModuleKind.DoorFrame: return "Kit_DoorFrame";
                case ModuleKind.Railing: return "Kit_Railing";
                case ModuleKind.Corner: return "Kit_Corner";
                // The doors stand in the door frame; their leaves are models of their own (LeafName).
                case ModuleKind.Door: case ModuleKind.BarDoor: return "Kit_DoorFrame";
                case ModuleKind.Gate: return "Kit_GateFrame";
                case ModuleKind.Window: return "Kit_Window";
                default: return null;
            }
        }

        /// <summary>Names of the moving leaves below the model root of a door or gate (the second only at a gate).</summary>
        public const string Leaf = "Blatt", SecondLeaf = "Blatt2";

        /// <summary>Model name of the leaf of a door or gate; null for a part without one.</summary>
        public static string LeafName(ModuleKind kind)
        {
            switch (kind)
            {
                case ModuleKind.Door: return "Kit_DoorLeaf";
                case ModuleKind.BarDoor: return "Kit_BarLeaf";
                case ModuleKind.Gate: return "Kit_GateLeaf";
                default: return null;
            }
        }

        /// <summary>
        /// Puts the leaves of a door or gate where <paramref name="open"/> (0 shut … 1 open) says; <paramref name="side"/>
        /// is the way a gate swings (<see cref="DoorRule.Angle"/>). The second leaf is null for a sliding door.
        /// </summary>
        public static void PoseLeaves(ModuleKind kind, Transform leaf, Transform second, float open, int side)
        {
            if (!leaf) return;
            if (!DoorRule.IsGate(kind))
            {
                leaf.localPosition = new Vector3(DoorRule.Slide(open), 0, 0);
                return;
            }
            float angle = DoorRule.Angle(open, side);
            leaf.SetLocalPositionAndRotation(new Vector3(-DoorRule.Hinge, 0, 0), Quaternion.Euler(0, angle, 0));
            if (second) second.SetLocalPositionAndRotation(new Vector3(DoorRule.Hinge, 0, 0), Quaternion.Euler(0, 180 - angle, 0));
        }

        /// <summary>
        /// Builds the model of <paramref name="kind"/> under <paramref name="parent"/> and returns its root. With
        /// <paramref name="colliders"/> the result blocks and carries the player (Default layer, like buildings);
        /// without, it is purely visual.
        /// </summary>
        public static Transform Build(ModuleKind kind, Transform parent, Material finish, ModelLibrary models, bool colliders)
        {
            var root = new GameObject("Modell").transform;
            root.SetParent(parent, false);
            var set = models ? models.Buildings : null;
            var authored = set ? set.Spawn(ModelName(kind), root, finish, colliders) : null;
            if (authored)
            {
                authored.localPosition = Vector3.zero;
                authored.localRotation = Quaternion.identity;
                // Doors and the gate: the leaves stand shut in the frame (scene object, ghost and icon alike).
                string leafName = LeafName(kind);
                var leaf = leafName != null ? set.Spawn(leafName, root, finish, colliders) : null;
                if (leaf)
                {
                    leaf.name = Leaf;
                    var second = DoorRule.IsGate(kind) ? set.Spawn(leafName, root, finish, colliders) : null;
                    if (second) second.name = SecondLeaf;
                    PoseLeaves(kind, leaf, second, 0, 1);
                }
                return root;
            }

            var entry = ConstructionCatalog.Get(kind);
            if (entry == null) return root;
            ModuleRules.Bounds(entry, out Vector3 min, out Vector3 max);
            if (entry.Rise > 0)
            {
                // A sloped slab from the low end (−z, y = 0) to the high end (+z, y = rise), so the fallback is walkable too.
                float run = max.z - min.z, rise = entry.Rise;
                float length = Mathf.Sqrt(run * run + rise * rise);
                var slab = Part(root, "Lauf", new Vector3(0, rise * .5f - ConstructionCatalog.PlateThickness * .5f, 0),
                    new Vector3(max.x - min.x, ConstructionCatalog.PlateThickness, length), Deck, finish, colliders);
                slab.localRotation = Quaternion.Euler(-Mathf.Atan2(rise, run) * Mathf.Rad2Deg, 0, 0);
            }
            else
                Part(root, "Körper", (min + max) * .5f, max - min, entry.Slot == ModuleSlot.Floor ? Deck : Frame, finish, colliders);
            return root;
        }

        /// <summary>
        /// Builds a post of <see cref="ModuleJoints"/> under <paramref name="parent"/> (foot on the origin, no colliders: it
        /// stands inside the ends of its edge parts) and returns its root.
        /// </summary>
        public static Transform BuildPost(bool tall, Transform parent, Material finish, ModelLibrary models)
        {
            var root = new GameObject("Modell").transform;
            root.SetParent(parent, false);
            var set = models ? models.Buildings : null;
            var authored = set ? set.Spawn(ModuleJoints.ModelName(tall), root, finish, false) : null;
            if (authored)
            {
                authored.localPosition = Vector3.zero;
                authored.localRotation = Quaternion.identity;
                return root;
            }
            float height = ModuleJoints.Height(tall);
            Part(root, "Körper", new Vector3(0, height * .5f, 0), new Vector3(ModuleJoints.Thickness, height, ModuleJoints.Thickness), Frame, finish, false);
            return root;
        }

        private static Transform Part(Transform parent, string name, Vector3 position, Vector3 size, Color color, Material finish,
            bool collider)
        {
            var part = FieldProps.Part(parent, name, PrimitiveType.Cube, position, size, color, finish);
            if (collider) part.AddComponent<BoxCollider>();
            return part.transform;
        }
    }
}
