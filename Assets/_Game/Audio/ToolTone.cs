using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using UnityEngine;

namespace PlanetHarvest.Audio
{
    /// <summary>
    /// Which sound belongs to which tool: drawing it, a use of it, its running and charging loops, the clicks of its shapes;
    /// and the sounds of windows and blasts. Pure rules without Unity objects.
    /// </summary>
    public static class ToolTone
    {
        /// <summary>From this distance (m) a blast is heard as a far rumble.</summary>
        public const float FarBlast = 120;

        /// <summary>The signature of a tool that comes to hand.</summary>
        public static SoundId Draw(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.Pick: return SoundId.DrawPick;
                case MiningTool.ProspectingPick: return SoundId.DrawLaserPick;
                case MiningTool.Drill: return SoundId.DrawDrillGlove;
                case MiningTool.SuctionTrunk: return SoundId.DrawSuctionTrunk;
                case MiningTool.PlasmaDrill: return SoundId.DrawPlasmaDrill;
                case MiningTool.TwinRotorDrill: return SoundId.DrawTwinRotor;
                case MiningTool.ResonanceFork: return SoundId.DrawResonanceFork;
                case MiningTool.PlasmaLash: return SoundId.DrawPlasmaLash;
                case MiningTool.GravityGrapple: return SoundId.DrawGravityGrapple;
                case MiningTool.PhaseSplitter: return SoundId.DrawPhaseSplitter;
                case MiningTool.NaniteSwarm: return SoundId.DrawNaniteSwarm;
                case MiningTool.SingularityLauncher: return SoundId.DrawSingularity;
                default: return SoundId.None;
            }
        }

        /// <summary>What a hotbar tile sounds like in the hand; an empty slot has nothing to draw.</summary>
        public static SoundId Draw(in HotbarEntry entry)
        {
            switch (entry.Kind)
            {
                case HotbarKind.Tool: return Draw(entry.Tool);
                case HotbarKind.Scanner: return SoundId.DrawScanner;
                case HotbarKind.Consumable: return SoundId.DrawDynamite;
                case HotbarKind.Building:
                case HotbarKind.BuildTool:
                case HotbarKind.Pin: return SoundId.DrawBlueprint;
                default: return SoundId.None;
            }
        }

        /// <summary>A use that took hold; the running tools have loops instead (<see cref="Loop"/>).</summary>
        public static SoundId Hit(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.Pick: return SoundId.HitPick;
                case MiningTool.ProspectingPick: return SoundId.HitLaserPick;
                case MiningTool.Drill: return SoundId.HitDrillGlove;
                case MiningTool.PlasmaDrill: return SoundId.PlasmaShot;
                case MiningTool.ResonanceFork: return SoundId.HitFork;
                case MiningTool.PlasmaLash: return SoundId.HitLash;
                case MiningTool.GravityGrapple: return SoundId.HitGrapple;
                case MiningTool.PhaseSplitter: return SoundId.HitSplitter;
                case MiningTool.NaniteSwarm: return SoundId.SwarmOut;
                case MiningTool.SingularityLauncher: return SoundId.SingularityThrow;
                default: return SoundId.None;
            }
        }

        /// <summary>The loop of a tool that is held running or charging.</summary>
        public static SoundId Loop(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk: return SoundId.SuctionLoop;
                case MiningTool.TwinRotorDrill: return SoundId.RotorLoop;
                case MiningTool.PlasmaDrill: return SoundId.PlasmaChargeLoop;
                case MiningTool.GravityGrapple: return SoundId.GrappleChargeLoop;
                case MiningTool.PlasmaLash: return SoundId.LashLoop;
                default: return SoundId.None;
            }
        }

        /// <summary>The sound before the loop; the charging tools rise out of silence.</summary>
        public static SoundId Start(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk: return SoundId.SuctionStart;
                case MiningTool.TwinRotorDrill: return SoundId.RotorStart;
                case MiningTool.PlasmaLash: return SoundId.LashStart;
                default: return SoundId.None;
            }
        }

        /// <summary>The rock in a running tool, on top of its loop.</summary>
        public static SoundId Load(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk: return SoundId.SuctionLoad;
                case MiningTool.TwinRotorDrill: return SoundId.RotorLoad;
                default: return SoundId.None;
            }
        }

        /// <summary>A running tool runs down; lash and charging tools end with their use.</summary>
        public static SoundId Stop(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk: return SoundId.SuctionStop;
                case MiningTool.TwinRotorDrill: return SoundId.RotorStop;
                default: return SoundId.None;
            }
        }

        /// <summary>Seconds from the start sound to the loop under it.</summary>
        public static float LoopAfter(MiningTool tool)
        {
            switch (tool)
            {
                case MiningTool.SuctionTrunk:
                case MiningTool.TwinRotorDrill: return .5f;
                case MiningTool.PlasmaLash: return .24f;
                default: return 0;
            }
        }

        /// <summary>A charging tool rises with its heat 0 … 1.</summary>
        public static float ChargePitch(float heat) => Mathf.Lerp(.8f, 1.6f, heat);

        /// <summary>A discharge is as loud as the heat behind it.</summary>
        public static float ShotVolume(float heat) => Mathf.Lerp(.55f, 1, heat);

        /// <summary>The clicks of a dig shape: one, two or three (<see cref="EarthMining.Profile"/> 0 … 2).</summary>
        public static SoundId DigMode(int shape)
        {
            switch (shape)
            {
                case 0: return SoundId.DigMode1;
                case 1: return SoundId.DigMode2;
                default: return SoundId.DigMode3;
            }
        }

        /// <summary>
        /// R on a tool of a stage, now at <paramref name="choice"/>: the clicks of a dig shape where it changes what is dug
        /// out (form head, tunnel profile, lance), the selector blip for any other option, nothing for a tool without one.
        /// </summary>
        public static SoundId Option(MiningTool tool, int stage, int choice)
        {
            int options = HandToolCatalog.Options(tool, stage);
            if (options <= 1) return SoundId.None;
            return options > 2 || tool == MiningTool.PlasmaDrill ? DigMode(choice % options) : SoundId.ToolOption;
        }

        public static SoundId Blast(float distance) => distance > FarBlast ? SoundId.ExplosionFar : SoundId.Explosion;

        /// <summary>
        /// The sound of going from one window to another. The build panel, the title, the cutscene and the ending have sounds
        /// of their own; going back to the pause menu closes the window above it.
        /// </summary>
        public static SoundId Window(FieldMenu from, FieldMenu to)
        {
            if (from == to || Mute(from) || Mute(to) || to == FieldMenu.Ending) return SoundId.None;
            switch (to)
            {
                case FieldMenu.Closed when from == FieldMenu.Title: return SoundId.None;
                case FieldMenu.Closed: return from == FieldMenu.Logistics ? SoundId.UiMapClose : SoundId.UiClose;
                case FieldMenu.Title: return Sheet(from) ? SoundId.UiClose : SoundId.None;
                case FieldMenu.Pause: return Sheet(from) ? SoundId.UiClose : SoundId.UiPause;
                case FieldMenu.Logistics: return SoundId.UiMapOpen;
                case FieldMenu.Building: return SoundId.DeviceOpen;
            }
            return SoundId.UiOpen;
        }

        private static bool Mute(FieldMenu menu) => menu == FieldMenu.Build || menu == FieldMenu.Cutscene;

        /// <summary>Windows that lie on top of the title or the pause menu.</summary>
        private static bool Sheet(FieldMenu menu) =>
            menu == FieldMenu.Settings || menu == FieldMenu.Character || menu == FieldMenu.Shader || menu == FieldMenu.Tutorial || menu == FieldMenu.Logbook;
    }

    /// <summary>What a held tool does in a frame that is heard once.</summary>
    public enum RunCue : byte { None, Start, Stop }

    /// <summary>
    /// A tool that is held running: start, loop after the start has spun up, the rock layer while something is really cut,
    /// stop. A tap that ends before the loop has no stop: its start sound runs out by itself.
    /// </summary>
    public struct ToolRun
    {
        /// <summary>The rock layer comes and goes at this rate (1/s), so a single empty frame does not chop it.</summary>
        public const float LoadRate = 7;
        /// <summary>Seconds between two impacts while it cuts.</summary>
        public const float BiteSeconds = .45f;

        private float age, delay, bite;

        public bool Running { get; private set; }
        /// <summary>The loop sounds.</summary>
        public bool Loops => Running && age >= delay;
        /// <summary>Rock in the tool, 0 … 1.</summary>
        public float Load { get; private set; }
        /// <summary>An impact is due in this frame.</summary>
        public bool Bites { get; private set; }

        /// <param name="held">The tool runs in this frame.</param>
        /// <param name="cutting">It takes rock away.</param>
        /// <param name="loopAfter">Seconds from the start to the loop (<see cref="ToolTone.LoopAfter"/>).</param>
        public RunCue Step(bool held, bool cutting, float loopAfter, float seconds)
        {
            Bites = false;
            if (!held)
            {
                bool stops = Loops;
                Running = false;
                Load = 0;
                return stops ? RunCue.Stop : RunCue.None;
            }
            if (!Running)
            {
                Running = true;
                age = bite = 0;
                delay = loopAfter;
                Load = 0;
                return RunCue.Start;
            }
            age += seconds;
            Load = Mathf.MoveTowards(Load, cutting ? 1 : 0, LoadRate * seconds);
            bite -= seconds;
            if (cutting && bite <= 0)
            {
                Bites = true;
                bite = BiteSeconds;
            }
            return RunCue.None;
        }
    }

    /// <summary>
    /// The sounds of the hand from what the hotbar shows: a tick at every change, the signature of the tool once the
    /// selection rests, the tool put away when the hands are needed elsewhere (driving, building, dismantling).
    /// </summary>
    public struct HandCues
    {
        /// <summary>Seconds a selection rests before its tool is drawn: scrolling past a tool only ticks.</summary>
        public const float RestSeconds = .12f;

        private HotbarEntry held;
        private bool busy, drawing;
        private float rested;

        /// <summary>Takes over a state without a sound (a loaded world).</summary>
        public void Take(in HotbarEntry entry, bool handsBusy)
        {
            held = entry;
            busy = handsBusy;
            drawing = false;
        }

        /// <summary>One frame; returns the sound to play or None.</summary>
        public SoundId Step(in HotbarEntry entry, bool handsBusy, float seconds)
        {
            if (!entry.Same(held))
            {
                held = entry;
                drawing = true;
                rested = 0;
                return SoundId.HotbarTick;
            }
            if (handsBusy != busy)
            {
                busy = handsBusy;
                drawing = !busy;
                rested = 0;
                return busy && held.Kind != HotbarKind.Empty ? SoundId.ToolHolster : SoundId.None;
            }
            if (!drawing || busy) return SoundId.None;
            rested += seconds;
            if (rested < RestSeconds) return SoundId.None;
            drawing = false;
            return ToolTone.Draw(held);
        }
    }
}
