using System;
using System.Collections.Generic;
using PlanetHarvest.Planets;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Cut shapes. Bowl, Bore and Disc are the player's choice for the stroke tools (save and net data, only 0–2 there);
    /// the rest are the fixed shapes of the alien tools. Append only.
    /// </summary>
    public enum DrillProfile { Bowl, Bore, Disc, Slot, Mill, Core, Cone, Vein, Sphere }

    /// <summary>
    /// Cell patterns of the hand stroke tools (Plan 3.3). Every pattern starts at the aimed cell; directions come from the
    /// view axis quantised to the 26 neighbour directions, so the cut never depends on world Y.
    /// </summary>
    public enum StrokePattern : byte
    {
        /// <summary>The aimed cell only (one cubic metre).</summary>
        Single,
        /// <summary>A line of n cells into the view direction, the aimed cell first.</summary>
        Line,
        /// <summary>Two parallel lines of n cells (laser double pulse).</summary>
        WideLine,
        /// <summary>The aimed cell and its six face neighbours (7).</summary>
        Cross,
        /// <summary>3 × 3 cells across the dominant view axis (9).</summary>
        Disc,
        /// <summary>The aimed cell, its face and edge neighbours (19).</summary>
        Ball,
        /// <summary>3 × 3 × 3 cells around the aimed cell (27).</summary>
        Cube
    }

    /// <summary>
    /// Outcome of a gated stroke: the verdict for the aimed cell (anything but Allowed from a restricting gate means no
    /// cut at all) and the cells of the shape left standing because they were too hard.
    /// </summary>
    public readonly struct StrokeResult
    {
        public readonly Access Contact;
        /// <summary>Solid cells refused for hardness (the aimed cell included when it was the reason).</summary>
        public readonly int Refused;
        /// <summary>Highest hardness class among the refused cells (0 if none).</summary>
        public readonly int HardestRefused;

        public StrokeResult(Access contact, int refused, int hardestRefused)
        {
            Contact = contact;
            Refused = refused;
            HardestRefused = hardestRefused;
        }
    }

    public static class DrillStroke
    {
        /// <summary>Profiles the player can choose for the stroke tools (Bowl, Bore, Disc).</summary>
        public const int ChoosableProfiles = 3;

        public static string Name(DrillProfile profile) => profile switch
        {
            DrillProfile.Bore => "Tunnel",
            DrillProfile.Disc => "Scheibe",
            DrillProfile.Slot => "Graben",
            DrillProfile.Mill => "Röhre",
            DrillProfile.Core => "Pfropfen",
            DrillProfile.Cone => "Kegel",
            DrillProfile.Vein => "Ader",
            DrillProfile.Sphere => "Krater",
            _ => "Mulde"
        };

        // Each solid sample represents one cubic metre in the prototype ledger.
        public static void Cut(VoxelPlanet moon, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            DrillProfile profile, float scale, Predicate<Vector3Int> protectedCell, List<Vector3Int> changed)
        {
            var gate = CellGate.Unrestricted(protectedCell);
            Run(moon, moon.Data, pack, contact, axis, profile, scale, gate, changed);
        }

        /// <summary>
        /// Stroke whose cells pass <paramref name="gate"/>. With a restricting gate the aimed cell must be allowed,
        /// otherwise nothing is cut and <see cref="StrokeResult.Contact"/> names the reason; cells of the shape the gate
        /// refuses stay standing. The planet's chunks are marked like the ungated stroke does.
        /// </summary>
        public static StrokeResult Cut(VoxelPlanet moon, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            DrillProfile profile, float scale, in CellGate gate, List<Vector3Int> changed) =>
            Run(moon, moon.Data, pack, contact, axis, profile, scale, gate, changed);

        /// <summary>
        /// Same stroke on bare voxel data (pure logic, tests and callers that mark the removed cells themselves): no
        /// chunk is marked dirty, <paramref name="changed"/> lists the removed cells.
        /// </summary>
        public static StrokeResult Cut(VoxelData terrain, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            DrillProfile profile, float scale, in CellGate gate, List<Vector3Int> changed) =>
            Run(null, terrain, pack, contact, axis, profile, scale, gate, changed);

        /// <param name="moon">Planet whose chunks follow each removal at once (same order as before), or null.</param>
        private static StrokeResult Run(VoxelPlanet moon, VoxelData terrain, HarvestInventory pack, Vector3Int contact,
            Vector3 axis, DrillProfile profile, float scale, in CellGate gate, List<Vector3Int> changed)
        {
            changed.Clear();
            int extent = Mathf.CeilToInt(3 * scale);
            bool testStrata = gate.Restricts;
            if (testStrata)
            {
                // Small box: one range estimate usually spares the per-cell layer lookup.
                gate.Survey(contact - Vector3Int.one * extent, contact + Vector3Int.one * extent, out bool allPass, out _);
                testStrata = !allPass;
            }
            var reason = gate.Check(terrain, contact, testStrata, out var contactStratum);
            // As before, a stroke into air does nothing; a restricting gate also needs the aimed cell itself.
            if (reason == Access.Air || (gate.Restricts && reason != Access.Allowed))
                return reason == Access.TooHard ? new StrokeResult(reason, 1, StrataMap.Hardness(contactStratum))
                    : new StrokeResult(reason, 0, 0);
            // Room for ore counts here (ore compartment); a bulk cell that does not fit is skipped by TryMine and stays.
            if (axis.sqrMagnitude < .1f || pack.FreeForOre < HarvestInventory.CubicMetre) return new StrokeResult(reason, 0, 0);
            axis.Normalize();
            int refused = 0, hardest = 0;
            for (int x = -extent; x <= extent; x++)
            for (int y = -extent; y <= extent; y++)
            for (int z = -extent; z <= extent; z++)
            {
                var offset = new Vector3Int(x, y, z);
                Vector3 p = (Vector3)offset / scale;
                float along = Vector3.Dot(p, axis);
                float radial = Mathf.Max(0, p.sqrMagnitude - along * along);
                bool inside = profile switch
                {
                    DrillProfile.Bore => along >= -.4f && along <= 2.8f && radial <= 1.1f,
                    DrillProfile.Disc => Mathf.Abs(along) <= .65f && radial <= 3.1f,
                    _ => p.sqrMagnitude <= 2.1f
                };
                if (!inside) continue;
                var cell = contact + offset;
                var access = gate.Check(terrain, cell, testStrata, out var stratum);
                if (access == Access.TooHard)
                {
                    refused++;
                    hardest = Math.Max(hardest, StrataMap.Hardness(stratum));
                    continue;
                }
                if (access != Access.Allowed || !pack.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) continue;
                // Reference test (not Unity's null): the old stroke always marked its planet.
                if ((object)moon != null) moon.Changed(cell, true);
                changed.Add(cell);
                if (pack.FreeForOre < HarvestInventory.CubicMetre) return new StrokeResult(reason, refused, hardest);
            }
            return new StrokeResult(reason, refused, hardest);
        }

        // ------------------------------------------------------------------ cell patterns of the hand tools (Plan 3.3)

        /// <summary>Longest line a pattern may cut (guards the survey box against nonsense lengths).</summary>
        public const int MaxLineCells = 16;
        /// <summary>Component share of the view axis that still counts as a direction step (tan 22.5°).</summary>
        private const float StepShare = .4142f;

        /// <summary>The 26 neighbour offsets, faces first, then edges, then corners (cut order of the patterns).</summary>
        private static readonly Vector3Int[] Neighbours = BuildNeighbours();

        private static Vector3Int[] BuildNeighbours()
        {
            var list = new Vector3Int[26];
            int count = 0;
            for (int ring = 1; ring <= 3; ring++)
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
            for (int z = -1; z <= 1; z++)
                if (x * x + y * y + z * z == ring) list[count++] = new Vector3Int(x, y, z);
            return list;
        }

        /// <summary>
        /// The view axis quantised to one of the 26 neighbour directions (zero for a zero axis). A component counts when
        /// it is at least tan 22.5° of the largest one, so the step follows the aim in eight sectors around every face.
        /// </summary>
        public static Vector3Int Step(Vector3 axis)
        {
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            float max = Mathf.Max(ax, Mathf.Max(ay, az));
            if (!(max > 1e-5f)) return Vector3Int.zero;
            float limit = max * StepShare;
            return new Vector3Int(ax >= limit ? (axis.x > 0 ? 1 : -1) : 0, ay >= limit ? (axis.y > 0 ? 1 : -1) : 0,
                az >= limit ? (axis.z > 0 ? 1 : -1) : 0);
        }

        /// <summary>Index (0 x, 1 y, 2 z) of the largest component of the axis.</summary>
        private static int Dominant(Vector3 axis)
        {
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            return ax >= ay && ax >= az ? 0 : ay >= az ? 1 : 2;
        }

        /// <summary>Index of the smallest component (side offset of the wide line, never parallel to the step).</summary>
        private static int Weakest(Vector3 axis)
        {
            float ax = Mathf.Abs(axis.x), ay = Mathf.Abs(axis.y), az = Mathf.Abs(axis.z);
            return ax < ay && ax < az ? 0 : ay <= az ? 1 : 2;
        }

        private static Vector3Int Unit(int index) => index == 0 ? Vector3Int.right : index == 1 ? Vector3Int.up : new Vector3Int(0, 0, 1);

        /// <summary>
        /// Hand tool stroke with a fixed cell pattern (Plan 3.3): the aimed cell first, then the pattern outward; cells the
        /// gate refuses stay standing, a restricting gate needs the aimed cell itself (same contact rule as
        /// <see cref="Cut(VoxelPlanet, HarvestInventory, Vector3Int, Vector3, DrillProfile, float, in CellGate, List{Vector3Int})"/>).
        /// <paramref name="length"/> is the line length of line patterns. <paramref name="throughShot"/> &gt; 0: aimed at a
        /// non-ore cell with ore at most that many cells behind it along the line, the line starts at the ore and only ore is
        /// cut (laser pick "Durchschuss"). Allocation-free; the planet's chunks follow each removal.
        /// </summary>
        public static StrokeResult CutPattern(VoxelPlanet moon, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            StrokePattern pattern, int length, in CellGate gate, List<Vector3Int> changed, int throughShot = 0) =>
            RunPattern(moon, moon.Data, pack, contact, axis, pattern, length, throughShot, gate, changed);

        /// <summary>Same pattern stroke on bare voxel data (tests and callers that mark chunks themselves).</summary>
        public static StrokeResult CutPattern(VoxelData terrain, HarvestInventory pack, Vector3Int contact, Vector3 axis,
            StrokePattern pattern, int length, in CellGate gate, List<Vector3Int> changed, int throughShot = 0) =>
            RunPattern(null, terrain, pack, contact, axis, pattern, length, throughShot, gate, changed);

        private static StrokeResult RunPattern(VoxelPlanet moon, VoxelData terrain, HarvestInventory pack, Vector3Int contact,
            Vector3 axis, StrokePattern pattern, int length, int throughShot, in CellGate gate, List<Vector3Int> changed)
        {
            changed.Clear();
            length = Mathf.Clamp(length, 1, MaxLineCells);
            throughShot = Mathf.Clamp(throughShot, 0, MaxLineCells);
            var step = Step(axis);
            bool line = pattern == StrokePattern.Line || pattern == StrokePattern.WideLine;
            if (line && step == Vector3Int.zero) pattern = StrokePattern.Single;
            int extent = line ? length + throughShot + 1 : 1;
            bool testStrata = gate.Restricts;
            if (testStrata)
            {
                gate.Survey(contact - Vector3Int.one * extent, contact + Vector3Int.one * extent, out bool allPass, out _);
                testStrata = !allPass;
            }
            var reason = gate.Check(terrain, contact, testStrata, out var contactStratum);
            if (reason == Access.Air || (gate.Restricts && reason != Access.Allowed))
                return reason == Access.TooHard ? new StrokeResult(reason, 1, StrataMap.Hardness(contactStratum))
                    : new StrokeResult(reason, 0, 0);
            if (pack.FreeForOre < HarvestInventory.CubicMetre) return new StrokeResult(reason, 0, 0);
            int refused = 0, hardest = 0;

            if (line)
            {
                var start = contact;
                bool oreOnly = false;
                if (throughShot > 0 && !Progression.OreBearing.IsOre(terrain.MaterialAt(contact)))
                {
                    for (int k = 1; k <= throughShot; k++)
                    {
                        var behind = contact + step * k;
                        if (!Progression.OreBearing.IsOre(terrain.MaterialAt(behind))) continue;
                        start = behind;
                        oreOnly = true;
                        break;
                    }
                }
                var side = pattern == StrokePattern.WideLine ? Unit(Weakest(axis)) : Vector3Int.zero;
                for (int k = 0; k < length; k++)
                {
                    var cell = start + step * k;
                    if (!Take(moon, terrain, pack, cell, gate, testStrata, oreOnly, changed, ref refused, ref hardest)) break;
                    if (pattern == StrokePattern.WideLine &&
                        !Take(moon, terrain, pack, cell + side, gate, testStrata, oreOnly, changed, ref refused, ref hardest)) break;
                }
                return new StrokeResult(reason, refused, hardest);
            }

            if (!Take(moon, terrain, pack, contact, gate, testStrata, false, changed, ref refused, ref hardest) ||
                pattern == StrokePattern.Single)
                return new StrokeResult(reason, refused, hardest);
            int dominant = Dominant(axis);
            for (int i = 0; i < Neighbours.Length; i++)
            {
                var offset = Neighbours[i];
                int ring = offset.x * offset.x + offset.y * offset.y + offset.z * offset.z;
                bool inside = pattern switch
                {
                    StrokePattern.Cross => ring == 1,
                    StrokePattern.Ball => ring <= 2,
                    StrokePattern.Cube => true,
                    // Disc: the 3 × 3 square across the dominant view axis.
                    StrokePattern.Disc => offset[dominant] == 0,
                    _ => false
                };
                if (!inside) continue;
                if (!Take(moon, terrain, pack, contact + offset, gate, testStrata, false, changed, ref refused, ref hardest)) break;
            }
            return new StrokeResult(reason, refused, hardest);
        }

        /// <summary>
        /// Removes one cell if the gate allows it and the pack has room for its material (a bulk cell with a full bulk
        /// part stays). False once nothing fits any more (the stroke ends there).
        /// </summary>
        private static bool Take(VoxelPlanet moon, VoxelData terrain, HarvestInventory pack, Vector3Int cell, in CellGate gate,
            bool testStrata, bool oreOnly, List<Vector3Int> changed, ref int refused, ref int hardest)
        {
            if (oreOnly && !Progression.OreBearing.IsOre(terrain.MaterialAt(cell))) return true;
            var access = gate.Check(terrain, cell, testStrata, out var stratum);
            if (access == Access.TooHard)
            {
                refused++;
                hardest = Math.Max(hardest, StrataMap.Hardness(stratum));
                return true;
            }
            if (access != Access.Allowed || !pack.TryMine(terrain, cell, HarvestInventory.CubicMetre, out _)) return true;
            if ((object)moon != null) moon.Changed(cell, true);
            changed.Add(cell);
            return pack.FreeForOre >= HarvestInventory.CubicMetre;
        }
    }
}
