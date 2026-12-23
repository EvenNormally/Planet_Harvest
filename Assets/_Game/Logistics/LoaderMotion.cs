using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>What the loader arm of the cannon is doing right now.</summary>
    public enum LoaderStage
    {
        /// <summary>Folded at the foot of the upright rail.</summary>
        Rest,
        /// <summary>The carriage runs round the ring rail to the container.</summary>
        Circle,
        /// <summary>The claw reaches for the full container on its pedestal.</summary>
        Reach,
        /// <summary>The claw closes round the container's neck.</summary>
        Grip,
        /// <summary>The container is lifted straight up, clear of everything that stands in the ring.</summary>
        Raise,
        /// <summary>The carriage runs back round the ring rail to the upright rail, with the container.</summary>
        CircleBack,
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

    /// <summary>One moment of the loader's way: its stage, how far that stage is (eased) and where the carriage stands (height and azimuth).</summary>
    public readonly struct LoaderStep
    {
        public readonly LoaderStage Stage;
        /// <summary>Progress within the stage, 0 … 1, eased at both ends.</summary>
        public readonly float Blend;
        /// <summary>Carriage height as a share of the rail (0 foot … 1 top).</summary>
        public readonly float Ride;
        /// <summary>
        /// Direction of the carriage round the barrel (degrees, 0 = main ramp, 90 = hopper, <see cref="LoaderMotion.HomeAzimuth"/>
        /// = upright rail). Not wrapped: it runs without a jump from the rail to the container, 90 … 450.
        /// </summary>
        public readonly float Azimuth;
        /// <summary>The claw holds the container.</summary>
        public readonly bool Holding;
        /// <summary>Seconds since the claw let go at the muzzle, -1 while nothing falls.</summary>
        public readonly float Falling;

        public LoaderStep(LoaderStage stage, float blend, float ride, float azimuth, bool holding, float falling)
        {
            Stage = stage;
            Blend = blend;
            Ride = ride;
            Azimuth = azimuth;
            Holding = holding;
            Falling = falling;
        }
    }

    /// <summary>
    /// Timetable of the loader arm, derived only from the replicated loader state of <see cref="EarthFreight"/> (busy,
    /// returning, progress of the way) and the place of the container it handles, so host and guests show the same motion
    /// without any extra message. The way up takes <see cref="EarthFreight.LiftSeconds"/>: round the ring rail to the
    /// container, take it, back round to the upright rail, up and into the barrel. Every stage has a fixed share of the
    /// way; how fast the carriage circles follows from the distance, so every container takes equally long. The way back
    /// takes <see cref="EarthFreight.ReturnSeconds"/>; the arm is off the muzzle after
    /// <see cref="EarthFreight.MuzzleClear"/> of it, which is when the cannon may fire. The carriage leaves the deck only at
    /// <see cref="HomeAzimuth"/>. Pure rule without Unity objects.
    /// </summary>
    public static class LoaderMotion
    {
        /// <summary>Direction of the upright rail and its switch on the ring rail (degrees): the carriage rests here.</summary>
        public const float HomeAzimuth = 270;
        /// <summary>
        /// Ends of the stages of the way up (shares of it): circle, reach, grip, raise, circle back, ride, hoist, swing;
        /// then release.
        /// </summary>
        public const float CircleEnd = .21f, ReachEnd = .28f, GripEnd = .32f, RaiseEnd = .40f, CircleBackEnd = .61f, RideEnd = .85f,
            HoistEnd = .89f, SwingEnd = .965f;
        /// <summary>Ends of the stages of the way back: withdraw (the muzzle is free), descend; then park.</summary>
        public const float WithdrawEnd = EarthFreight.MuzzleClear, DescendEnd = .86f;
        /// <summary>Seconds a dropped container stays visible while it falls into the barrel.</summary>
        public const float FallSeconds = 1.1f;

        /// <summary>Signed way from the upright rail to a direction, the shorter way round (-180 … 180 degrees).</summary>
        public static float Way(float bayAzimuth) => Mathf.DeltaAngle(HomeAzimuth, bayAzimuth);

        /// <param name="bayAzimuth">Direction of the pedestal of the container the loader handles.</param>
        public static LoaderStep At(EarthFreight freight, float bayAzimuth = HomeAzimuth) =>
            freight == null ? At(false, false, 0) : At(freight.Flying != Mining.MaterialId.None, freight.Returning, freight.LegProgress, bayAzimuth);

        /// <param name="busy">The loader handles a container (also on its way back).</param>
        /// <param name="returning">The container is in the barrel, the arm rides back.</param>
        /// <param name="progress">Progress of the current way, 0 … 1.</param>
        /// <param name="bayAzimuth">Direction of the pedestal of the container the loader handles.</param>
        public static LoaderStep At(bool busy, bool returning, float progress, float bayAzimuth = HomeAzimuth)
        {
            const float home = HomeAzimuth;
            if (!busy) return new LoaderStep(LoaderStage.Rest, 1, 0, home, false, -1);
            float p = Mathf.Clamp01(progress);
            if (!returning)
            {
                float way = Way(bayAzimuth), blend;
                if (p < CircleEnd)
                {
                    blend = Ease(p, 0, CircleEnd);
                    return new LoaderStep(LoaderStage.Circle, blend, 0, home + way * blend, false, -1);
                }
                if (p < ReachEnd) return new LoaderStep(LoaderStage.Reach, Ease(p, CircleEnd, ReachEnd), 0, home + way, false, -1);
                if (p < GripEnd) return new LoaderStep(LoaderStage.Grip, Ease(p, ReachEnd, GripEnd), 0, home + way, false, -1);
                if (p < RaiseEnd) return new LoaderStep(LoaderStage.Raise, Ease(p, GripEnd, RaiseEnd), 0, home + way, true, -1);
                if (p < CircleBackEnd)
                {
                    blend = Ease(p, RaiseEnd, CircleBackEnd);
                    return new LoaderStep(LoaderStage.CircleBack, blend, 0, home + way * (1 - blend), true, -1);
                }
                if (p < RideEnd) return new LoaderStep(LoaderStage.Ride, Ease(p, CircleBackEnd, RideEnd), Ease(p, CircleBackEnd, RideEnd), home, true, -1);
                if (p < HoistEnd) return new LoaderStep(LoaderStage.Hoist, Ease(p, RideEnd, HoistEnd), 1, home, true, -1);
                if (p < SwingEnd) return new LoaderStep(LoaderStage.Swing, Ease(p, HoistEnd, SwingEnd), 1, home, true, -1);
                return new LoaderStep(LoaderStage.Release, Ease(p, SwingEnd, 1), 1, home, false, (p - SwingEnd) * EarthFreight.LiftSeconds);
            }
            // The fall that began on the way up goes on for a moment on the way back.
            float fallen = (1 - SwingEnd) * EarthFreight.LiftSeconds + p * EarthFreight.ReturnSeconds;
            float falling = fallen < FallSeconds ? fallen : -1;
            if (p < WithdrawEnd) return new LoaderStep(LoaderStage.Withdraw, Ease(p, 0, WithdrawEnd), 1, home, false, falling);
            if (p < DescendEnd) return new LoaderStep(LoaderStage.Descend, Ease(p, WithdrawEnd, DescendEnd), 1 - Ease(p, WithdrawEnd, DescendEnd), home, false, falling);
            return new LoaderStep(LoaderStage.Park, Ease(p, DescendEnd, 1), 0, home, false, -1);
        }

        private static float Ease(float value, float from, float to) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, value));
    }
}
