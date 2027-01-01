using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>What drone and deck show at one moment of loading or unloading.</summary>
    public struct DockPose
    {
        /// <summary>
        /// 0 … 1: the drone comes down onto the deck. At the receiver from where its flight braked
        /// (<see cref="CourierDock.Hover"/>), at the sender from its perch (the drone that lives on the deck stands there).
        /// </summary>
        public float Hop;
        /// <summary>0 … 1: the drone has lifted off the deck again (<see cref="CourierDock.Lift"/> at 1).</summary>
        public float Rise;
        /// <summary>0 … 1: the landing clamps hold the feet.</summary>
        public float Clamp;
        /// <summary>0 … 1: the loading arm has swung to the crate and is coupled at 1.</summary>
        public float Arm;
        /// <summary>0 … 1: how full the crate in the claw is.</summary>
        public float Fill;
        /// <summary>Material runs through the coupling right now.</summary>
        public bool Flow;
    }

    /// <summary>
    /// A drone on the deck of a sender or a receiver (pure, #639): it is held, the arm couples to the crate it carries, the
    /// crate fills (sender) or empties (receiver) before one's eyes, the arm leaves, the clamps let go. Everything follows
    /// from the courier's phase and progress, which host and guests have anyway (as the assembly does since #454): nothing
    /// new is saved or sent, and the booking stays where it was (out of the sender when loading begins, into the receiver
    /// when unloading ends).
    /// </summary>
    public static class CourierDock
    {
        /// <summary>
        /// Shares of the time on the deck (<see cref="CourierRules.DockSeconds"/>) at which each step is done: down on the
        /// deck, held by the clamps, arm coupled, crate filled or emptied, arm back, clamps open. The rest is the lift-off.
        /// </summary>
        public const float Landed = .20f, Held = .27f, Coupled = .38f, Moved = .76f, Parted = .84f, Freed = .90f;
        /// <summary>Metres above a deck at which a drone's flight ends in the picture: from there it sets down while docked.</summary>
        public const float Hover = 4;
        /// <summary>Metres a drone has risen off the deck when its flight takes over.</summary>
        public const float Lift = 1.5f;

        /// <summary>Pose on the deck for a phase and its progress. In flight: nothing holds, the crate is as full as its load.</summary>
        public static DockPose At(CourierPhase phase, float progress)
        {
            float p = Mathf.Clamp01(progress);
            bool loading = phase == CourierPhase.Loading;
            if (!loading && phase != CourierPhase.Unloading)
                return new DockPose { Hop = 1, Rise = 1, Fill = phase == CourierPhase.Out ? 1 : 0 };
            float moved = Mathf.Clamp01((p - Coupled) / (Moved - Coupled));
            float rise = Mathf.Clamp01((p - Freed) / (1 - Freed));
            return new DockPose
            {
                Hop = Ease(0, Landed, p),
                // Off the deck slowly at first, so the flight can take over at speed.
                Rise = rise * rise,
                Clamp = Ease(Landed, Held, p) * (1 - Ease(Parted, Freed, p)),
                Arm = Ease(Held, Coupled, p) * (1 - Ease(Moved, Parted, p)),
                Fill = loading ? moved : 1 - moved,
                Flow = p > Coupled && p < Moved
            };
        }

        /// <summary>
        /// The pose a sender or receiver shows now: that of the drone on its deck, or at rest. <paramref name="docked"/> tells
        /// whether one stands there.
        /// </summary>
        public static DockPose Of(IReadOnlyList<Courier> couriers, int building, bool sender, out bool docked)
        {
            for (int i = 0; i < couriers.Count; i++)
            {
                var c = couriers[i];
                if (sender ? c.Sender == building && c.Phase == CourierPhase.Loading : c.Receiver == building && c.Phase == CourierPhase.Unloading)
                {
                    docked = true;
                    return At(c.Phase, c.Progress);
                }
            }
            docked = false;
            return default;
        }

        /// <summary>
        /// Metres shown above the deck for a drone that really is <paramref name="metres"/> above it on its way down: it
        /// brakes over the last metres and comes to rest <see cref="Hover"/> above the deck, where the time on the deck takes
        /// over (<see cref="DockPose.Hop"/>). Only the picture; the flight itself runs at cruise speed.
        /// </summary>
        public static float Approach(float metres)
        {
            if (metres >= 2 * Hover) return metres;
            float t = Mathf.Max(metres, 0) / (2 * Hover);
            // Joins the flight at full speed where the braking begins and stands still at the end.
            return Hover + Hover * t * t;
        }

        /// <summary>
        /// Metres shown above the deck for a drone that really is <paramref name="metres"/> above it on its way up: it begins
        /// <see cref="Lift"/> above the deck (it rose there while docked, <see cref="DockPose.Rise"/>) and the flight catches
        /// up over <paramref name="span"/> metres.
        /// </summary>
        public static float Leave(float metres, float span = 8)
        {
            if (metres >= span || span <= 0) return metres;
            float t = 1 - Mathf.Max(metres, 0) / span;
            return Mathf.Max(metres, 0) + Lift * t * t;
        }

        /// <summary>Metres above its place for a drone that is <paramref name="hop"/> (0 … 1) of its way down onto it.</summary>
        public static float Touch(float hop) => Hover * (1 - Mathf.Clamp01(hop));

        private static float Ease(float from, float to, float x)
        {
            float t = Mathf.Clamp01((x - from) / (to - from));
            return t * t * (3 - 2 * t);
        }
    }
}
