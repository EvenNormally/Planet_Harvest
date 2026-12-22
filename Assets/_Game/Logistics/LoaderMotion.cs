using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>What the loader arm of the cannon is doing right now.</summary>
    public enum LoaderStage
    {
        /// <summary>Folded at the rail foot.</summary>
        Rest,
        /// <summary>The claw reaches for the full container in the bay.</summary>
        Reach,
        /// <summary>The claw closes round the container's neck.</summary>
        Grip,
        /// <summary>The container is lifted clear of the deck.</summary>
        Raise,
        /// <summary>The carriage rides up the rail.</summary>
        Ride,
        /// <summary>At the top: the container is hoisted above the muzzle's rim.</summary>
        Hoist,
        /// <summary>The arm swings over the muzzle.</summary>
        Swing,
        /// <summary>The claw opens, the container falls into the barrel.</summary>
        Release,
        /// <summary>The empty arm swings back off the muzzle.</summary>
        Withdraw,
        /// <summary>The carriage rides back down.</summary>
        Descend,
        /// <summary>The arm folds away.</summary>
        Park
    }

    /// <summary>One moment of the loader's way: its stage, how far that stage is (eased) and where the carriage stands.</summary>
    public readonly struct LoaderStep
    {
        public readonly LoaderStage Stage;
        /// <summary>Progress within the stage, 0 … 1, eased at both ends.</summary>
        public readonly float Blend;
        /// <summary>Carriage height as a share of the rail (0 foot … 1 top).</summary>
        public readonly float Ride;
        /// <summary>The claw holds the container.</summary>
        public readonly bool Holding;
        /// <summary>Seconds since the claw let go at the muzzle, -1 while nothing falls.</summary>
        public readonly float Falling;

        public LoaderStep(LoaderStage stage, float blend, float ride, bool holding, float falling)
        {
            Stage = stage;
            Blend = blend;
            Ride = ride;
            Holding = holding;
            Falling = falling;
        }
    }

    /// <summary>
    /// Timetable of the loader arm, derived only from the replicated loader state of <see cref="EarthFreight"/> (busy,
    /// returning, progress of the way), so host and guests show the same motion without any extra message. The way up
    /// takes <see cref="EarthFreight.LiftSeconds"/>, the way back <see cref="EarthFreight.ReturnSeconds"/>; the arm is
    /// off the muzzle after <see cref="EarthFreight.MuzzleClear"/> of the way back, which is when the cannon may fire.
    /// Pure rule without Unity objects.
    /// </summary>
    public static class LoaderMotion
    {
        /// <summary>Ends of the stages of the way up (shares of it): reach, grip, raise, ride, hoist, swing; then release.</summary>
        public const float ReachEnd = .13f, GripEnd = .18f, RaiseEnd = .30f, RideEnd = .74f, HoistEnd = .82f, SwingEnd = .94f;
        /// <summary>Ends of the stages of the way back: withdraw (the muzzle is free), descend; then park.</summary>
        public const float WithdrawEnd = EarthFreight.MuzzleClear, DescendEnd = .86f;
        /// <summary>Seconds a dropped container stays visible while it falls into the barrel.</summary>
        public const float FallSeconds = 1.1f;

        public static LoaderStep At(EarthFreight freight) =>
            freight == null ? default : At(freight.Flying != Mining.MaterialId.None, freight.Returning, freight.LegProgress);

        /// <param name="busy">The loader handles a container (also on its way back).</param>
        /// <param name="returning">The container is in the barrel, the arm rides back.</param>
        /// <param name="progress">Progress of the current way, 0 … 1.</param>
        public static LoaderStep At(bool busy, bool returning, float progress)
        {
            if (!busy) return new LoaderStep(LoaderStage.Rest, 1, 0, false, -1);
            float p = Mathf.Clamp01(progress);
            if (!returning)
            {
                if (p < ReachEnd) return new LoaderStep(LoaderStage.Reach, Ease(p, 0, ReachEnd), 0, false, -1);
                if (p < GripEnd) return new LoaderStep(LoaderStage.Grip, Ease(p, ReachEnd, GripEnd), 0, false, -1);
                if (p < RaiseEnd) return new LoaderStep(LoaderStage.Raise, Ease(p, GripEnd, RaiseEnd), 0, true, -1);
                if (p < RideEnd) return new LoaderStep(LoaderStage.Ride, Ease(p, RaiseEnd, RideEnd), Ease(p, RaiseEnd, RideEnd), true, -1);
                if (p < HoistEnd) return new LoaderStep(LoaderStage.Hoist, Ease(p, RideEnd, HoistEnd), 1, true, -1);
                if (p < SwingEnd) return new LoaderStep(LoaderStage.Swing, Ease(p, HoistEnd, SwingEnd), 1, true, -1);
                return new LoaderStep(LoaderStage.Release, Ease(p, SwingEnd, 1), 1, false, (p - SwingEnd) * EarthFreight.LiftSeconds);
            }
            // The fall that began on the way up goes on for a moment on the way back.
            float fallen = (1 - SwingEnd) * EarthFreight.LiftSeconds + p * EarthFreight.ReturnSeconds;
            float falling = fallen < FallSeconds ? fallen : -1;
            if (p < WithdrawEnd) return new LoaderStep(LoaderStage.Withdraw, Ease(p, 0, WithdrawEnd), 1, false, falling);
            if (p < DescendEnd) return new LoaderStep(LoaderStage.Descend, Ease(p, WithdrawEnd, DescendEnd), 1 - Ease(p, WithdrawEnd, DescendEnd), false, falling);
            return new LoaderStep(LoaderStage.Park, Ease(p, DescendEnd, 1), 0, false, -1);
        }

        private static float Ease(float value, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));
    }
}
