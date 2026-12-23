using System;
using PlanetHarvest.Planets.Flora;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Clearing plants with a held tool (pure rules): how fast each hand tool cuts wood, how wide it cuts, and how far the
    /// cut into the plants just worked on has gone. The host runs one instance per crew member, a guest one for its own
    /// display. The progress is volatile: nothing is saved, and a plant left alone for <see cref="ForgetSeconds"/> is whole
    /// again. No allocation.
    /// </summary>
    public sealed class PlantCutting
    {
        /// <summary>Plants one crew member can have half cut at the same time (the oldest is forgotten first).</summary>
        public const int Slots = 12;
        /// <summary>Seconds without a cut after which the progress at a plant is lost.</summary>
        public const float ForgetSeconds = 5;
        /// <summary>Material flow (m³/s) of the bare hand drill, the tool with speed 1.</summary>
        public const float ReferenceFlow = 4;
        /// <summary>Cells a fully heated plasma drill breaks at once (its table row only names the cold cut).</summary>
        private const float PlasmaCells = 19;
        public const float MaxSpeed = 4;

        private struct Entry
        {
            public PlantId Id;
            public float Done, Seen;
            public bool Used;
        }

        private readonly Entry[] entries = new Entry[Slots];

        // ------------------------------------------------------------------ tools

        /// <summary>Thrown charges do not cut plants; they fly past them (the crater takes the plants with their ground).</summary>
        public static bool Cuts(MiningTool tool) => HandToolCatalog.Input(tool) != ToolInput.Throw;

        /// <summary>
        /// Cutting speed of a tool stage, 1 for the bare hand drill: the root of how much rock per second it moves, so a
        /// better tool clears clearly faster without making the forest vanish. Never falls from one stage to the next.
        /// </summary>
        public static float Speed(MiningTool tool, int level)
        {
            if (!Cuts(tool)) return 0;
            var stage = HandToolCatalog.Stage(tool, level);
            float flow;
            if (stage.Rate > 0) flow = stage.Rate;
            else
            {
                float volume = tool == MiningTool.PlasmaDrill ? PlasmaCells
                    : stage.Length > 0 ? Mathf.PI * stage.Length * (stage.RadiusNear * stage.RadiusNear + stage.RadiusNear * stage.RadiusFar +
                        stage.RadiusFar * stage.RadiusFar) / 3
                    : stage.Pattern == StrokePattern.WideLine ? stage.Cells * 2 : stage.Cells;
                flow = volume / Mathf.Max(.05f, stage.RepeatSeconds + stage.ChargeSeconds);
            }
            return Mathf.Clamp(Mathf.Sqrt(flow / ReferenceFlow), 1, MaxSpeed);
        }

        /// <summary>Half width (m) of the cut round the aim; 0 = only the plant under the crosshair.</summary>
        public static float Width(MiningTool tool, int level)
        {
            if (!Cuts(tool)) return 0;
            var stage = HandToolCatalog.Stage(tool, level);
            if (tool == MiningTool.PlasmaDrill) return 1.2f;
            float radius = Mathf.Max(stage.RadiusNear, stage.RadiusFar);
            if (radius > 0) return Mathf.Min(radius, 2.25f);
            switch (stage.Pattern)
            {
                case StrokePattern.WideLine: return .6f;
                case StrokePattern.Cross: return 1;
                case StrokePattern.Disc:
                case StrokePattern.Ball: return 1.4f;
                case StrokePattern.Cube: return 1.8f;
                default: return 0;
            }
        }

        /// <summary>Yield of a plant (m³) as the ledger books it (cm³).</summary>
        public static long Volume(float yield) => yield > 0 ? (long)Math.Round(yield * (double)HarvestInventory.CubicMetre) : 0;

        /// <summary>What of a yield the backpack still takes; the rest is lost (a full backpack never stops the clearing).</summary>
        public static long Credit(HarvestInventory pack, long volume) =>
            pack == null ? 0 : Math.Max(0, Math.Min(volume, pack.FreeFor(MaterialId.Biomass)));

        // ------------------------------------------------------------------ progress

        /// <summary>
        /// Works <paramref name="work"/> seconds (time × tool speed) on a plant of the given toughness. True once it is
        /// through; its progress is forgotten then.
        /// </summary>
        public bool Cut(PlantId id, float toughness, float work, float now)
        {
            if (!(work > 0)) return false;
            int at = Find(id, now), oldest = 0;
            if (at < 0)
            {
                for (int i = 0; i < Slots; i++)
                {
                    if (!Alive(i, now)) { oldest = i; break; }
                    if (entries[i].Seen < entries[oldest].Seen) oldest = i;
                }
                at = oldest;
                entries[at] = new Entry { Id = id, Used = true };
            }
            entries[at].Done += work;
            entries[at].Seen = now;
            if (entries[at].Done < Mathf.Max(.05f, toughness)) return false;
            entries[at] = default;
            return true;
        }

        /// <summary>Seconds of work already done on a plant (0 if none or forgotten).</summary>
        public float Done(PlantId id, float now)
        {
            int at = Find(id, now);
            return at < 0 ? 0 : entries[at].Done;
        }

        public void Clear() => Array.Clear(entries, 0, Slots);

        private bool Alive(int i, float now) => entries[i].Used && now - entries[i].Seen <= ForgetSeconds && now >= entries[i].Seen;

        private int Find(PlantId id, float now)
        {
            for (int i = 0; i < Slots; i++) if (Alive(i, now) && entries[i].Id.Equals(id)) return i;
            return -1;
        }
    }
}
