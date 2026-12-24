using System;
using System.Collections.Generic;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Construction
{
    /// <summary>A post at a raster node where edge parts end: site, grid vertex, level of its foot and its size.</summary>
    public readonly struct ModuleJoint : IEquatable<ModuleJoint>, IComparable<ModuleJoint>
    {
        public readonly int Site;
        public readonly Vector2Int Node;
        public readonly int Level;
        /// <summary>A wall or door frame ends here: the post is a storey high. Otherwise it is as high as a railing.</summary>
        public readonly bool Tall;

        public ModuleJoint(int site, Vector2Int node, int level, bool tall)
        {
            Site = site;
            Node = node;
            Level = level;
            Tall = tall;
        }

        /// <summary>The same place, whatever the size.</summary>
        public bool SamePlace(in ModuleJoint other) => Site == other.Site && Node == other.Node && Level == other.Level;

        public bool Equals(ModuleJoint other) => SamePlace(other) && Tall == other.Tall;
        public override bool Equals(object obj) => obj is ModuleJoint other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Site * 397 ^ Node.x * 73856093 ^ Node.y * 19349663;
                return (hash * 31 + Level) * 2 + (Tall ? 1 : 0);
            }
        }

        public int CompareTo(ModuleJoint other)
        {
            if (Site != other.Site) return Site.CompareTo(other.Site);
            if (Level != other.Level) return Level.CompareTo(other.Level);
            if (Node.y != other.Node.y) return Node.y.CompareTo(other.Node.y);
            if (Node.x != other.Node.x) return Node.x.CompareTo(other.Node.x);
            return Tall.CompareTo(other.Tall);
        }

        public override string ToString() => $"site {Site} node ({Node.x}, {Node.y}) level {Level} {(Tall ? "wall" : "rail")} post";
    }

    /// <summary>
    /// The posts the kit sets by itself (#479, pure): at every raster node where a wall, door frame or railing ends stands
    /// one post, as high as the highest part that ends there. They close corners and butt joints, so edge parts can be
    /// exactly one module long and never reach past their plate. Derived from the ledger alone: only shown, never saved or
    /// sent, they cost nothing and block nothing. A corner post the player set himself (<see cref="ModuleKind.Corner"/>)
    /// takes the place of a low post.
    /// </summary>
    public static class ModuleJoints
    {
        /// <summary>Edge parts above this height (metres) take the high post.</summary>
        public const float TallFrom = 2f;
        /// <summary>Models of the two posts in <see cref="PlanetHarvest.Art.BuildingModelSet"/> (Tools/Blender/konstruktion).</summary>
        public const string WallPost = "Kit_Post_Wall", RailPost = "Kit_Post_Rail";
        /// <summary>Edge length of both posts (metres); a little more than <see cref="ConstructionCatalog.WallThickness"/>.</summary>
        public const float Thickness = .34f;

        public static string ModelName(bool tall) => tall ? WallPost : RailPost;

        /// <summary>Height of a post above its level (metres).</summary>
        public static float Height(bool tall) => tall ? ConstructionCatalog.Storey * ConstructionCatalog.LevelStep : 1.1f;

        /// <summary>
        /// Fills <paramref name="into"/> (cleared first) with every post of the ledger, sorted (site, level, node): one per
        /// node and level at which an edge part ends.
        /// </summary>
        public static void Collect(ModuleLedger modules, List<ModuleJoint> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            if (modules == null) return;
            var all = modules.All;
            for (int i = 0; i < all.Count; i++)
            {
                var module = all[i];
                var entry = module.Entry;
                if (entry.Slot != ModuleSlot.Edge) continue;
                var a = module.Address;
                int length = Math.Max(1, entry.Cells.x);
                bool tall = entry.Height > TallFrom;
                var end = a.Edge == 2 ? new Vector2Int(a.Cell.x + length, a.Cell.y) : new Vector2Int(a.Cell.x, a.Cell.y + length);
                into.Add(new ModuleJoint(a.Site, a.Cell, a.Level, tall));
                into.Add(new ModuleJoint(a.Site, end, a.Level, tall));
            }
            if (into.Count == 0) return;
            into.Sort();
            // One per place: the sort puts the high post of a place last, so the last of a run wins.
            int kept = 0;
            for (int i = 0; i < into.Count; i++)
            {
                var joint = into[i];
                if (i + 1 < into.Count && joint.SamePlace(into[i + 1])) continue;
                if (!joint.Tall && modules.VertexAt(joint.Site, joint.Node, joint.Level) != 0) continue;
                into[kept++] = joint;
            }
            into.RemoveRange(kept, into.Count - kept);
        }

        /// <summary>Planet-local pose of a post: on its node at its level, upright and unturned in the site frame.</summary>
        public static void Pose(in BuildSite site, in ModuleJoint joint, out Vector3 position, out Quaternion rotation)
        {
            float cell = SurfaceGrid.CellSize;
            position = SurfaceGrid.PointOnPlane(site, new Vector2(joint.Node.x * cell, joint.Node.y * cell), joint.Level * ConstructionCatalog.LevelStep);
            rotation = Quaternion.LookRotation(SurfaceGrid.Forward(site, 0), site.Up);
        }
    }
}
