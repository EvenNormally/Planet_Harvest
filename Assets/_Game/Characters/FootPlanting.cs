using PlanetHarvest.Art;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// Puts the feet of an animated miner on the real ground: one ray per foot along the figure's own down (never world
    /// Y), the hips follow the lower foot, both legs are solved (<see cref="LegSolver"/>) and a standing sole turns to
    /// the slope. <see cref="CharacterRig"/> calls <see cref="Restore"/> before the animator writes its pose and
    /// <see cref="Apply"/> after everything placed the figure, so a bone the clip does not key never drifts. No
    /// allocations per frame.
    /// </summary>
    public sealed class FootPlanting
    {
        /// <summary>The rays start this far above the figure's level and end as far below it (metres).</summary>
        private const float Reach = .5f;
        private const float LargestOffset = .35f, DeepestHips = -.3f, HighestHips = .15f;
        private const float FadeRate = 7, StepRate = 10, TiltRate = 18, HipRate = 14, SteepestSole = 40;

        private struct Leg
        {
            public Transform Upper, Lower, Foot, Toe;
            /// <summary>Knee cap, turns half as far as the knee (char_kit.KNEE_SHARE); may be missing.</summary>
            public Transform Cap;
            public Quaternion SavedUpper, SavedLower, SavedFoot, SavedCap;
            // ground under the foot: height against the figure's level and normal, both eased
            public float Height;
            public Vector3 Normal;
            // this frame
            public Vector3 Ankle;
            public float Stance, Offset;
        }

        private readonly Transform model, hips;
        private readonly Leg[] legs = new Leg[2];
        private readonly bool complete;
        private readonly float restAnkle, restBall;
        private Vector3 savedHips;
        private bool applied;
        private float weight, hipShift;

        /// <summary>0 = the clip alone, 1 = fully on the ground.</summary>
        public float Weight => weight;

        /// <param name="figure">The animated model, soles at its origin.</param>
        /// <param name="ankle">Height of the ankle above the sole in the rest pose.</param>
        /// <param name="ball">Height of the ball of the foot (joint of the toe) above the sole in the rest pose.</param>
        public FootPlanting(Transform figure, float ankle, float ball)
        {
            model = figure;
            restAnkle = ankle;
            restBall = ball;
            hips = ModelLibrary.Find(figure, "Hips");
            complete = hips;
            for (int i = 0; i < 2; i++)
            {
                string side = i == 0 ? "_L" : "_R";
                ref var leg = ref legs[i];
                leg.Upper = ModelLibrary.Find(figure, "UpperLeg" + side);
                leg.Lower = ModelLibrary.Find(figure, "LowerLeg" + side);
                leg.Foot = ModelLibrary.Find(figure, "Foot" + side);
                leg.Toe = ModelLibrary.Find(figure, "Toe" + side);
                leg.Cap = ModelLibrary.Find(figure, "Knee" + side);
                complete &= leg.Upper && leg.Lower && leg.Foot && leg.Toe;
                if (!complete) return;
                leg.Normal = figure.up;
            }
        }

        private float Height(Vector3 point) => Vector3.Dot(point - model.position, model.up);

        /// <summary>Gives the bones back as the animator left them (before the animator runs again).</summary>
        public void Restore()
        {
            if (!applied) return;
            applied = false;
            hips.localPosition = savedHips;
            for (int i = 0; i < 2; i++)
            {
                ref var leg = ref legs[i];
                leg.Upper.localRotation = leg.SavedUpper;
                leg.Lower.localRotation = leg.SavedLower;
                leg.Foot.localRotation = leg.SavedFoot;
                if (leg.Cap) leg.Cap.localRotation = leg.SavedCap;
            }
        }

        /// <summary>After the animator and after the figure was placed. <paramref name="wanted"/>: on foot, on the ground, near.</summary>
        public void Apply(bool wanted, float dt)
        {
            if (!complete || !wanted && weight <= 0) return;
            Vector3 up = model.up, origin = model.position;
            bool found = false;
            if (wanted)
                for (int i = 0; i < 2; i++) found |= Probe(ref legs[i], origin, up, weight <= 0, dt);
            weight = Mathf.MoveTowards(weight, found ? 1 : 0, FadeRate * dt);
            if (weight <= 0) { hipShift = 0; return; }

            float lowest = float.PositiveInfinity;
            for (int i = 0; i < 2; i++)
            {
                ref var leg = ref legs[i];
                leg.Ankle = leg.Foot.position;
                float lift = Mathf.Min(Height(leg.Ankle) - restAnkle, Height(leg.Toe.position) - restBall);
                leg.Stance = LegSolver.Stance(lift);
                leg.Offset = LegSolver.AnkleOffset(leg.Height, Vector3.Dot(up, leg.Normal), restAnkle, leg.Stance);
                lowest = Mathf.Min(lowest, leg.Offset);
                leg.SavedUpper = leg.Upper.localRotation;
                leg.SavedLower = leg.Lower.localRotation;
                leg.SavedFoot = leg.Foot.localRotation;
                if (leg.Cap) leg.SavedCap = leg.Cap.localRotation;
            }
            savedHips = hips.localPosition;
            applied = true;
            hipShift = Mathf.Lerp(hipShift, Mathf.Clamp(lowest, DeepestHips, HighestHips), 1 - Mathf.Exp(-dt * HipRate));
            hips.position += up * (hipShift * weight);
            for (int i = 0; i < 2; i++) Plant(legs[i], up);
        }

        private void Plant(in Leg leg, Vector3 up)
        {
            Quaternion sole = leg.Foot.rotation;
            Vector3 hip = leg.Upper.position, knee = leg.Lower.position;
            LegSolver.Solve(hip, knee, leg.Foot.position, leg.Ankle + up * (leg.Offset * weight), model.forward,
                out var newKnee, out var newAnkle);
            leg.Upper.rotation = Quaternion.FromToRotation(knee - hip, newKnee - hip) * leg.Upper.rotation;
            knee = leg.Lower.position;
            leg.Lower.rotation = Quaternion.FromToRotation(leg.Foot.position - knee, newAnkle - knee) * leg.Lower.rotation;
            // the shin turned by this much under the thigh: the cap takes half of it
            if (leg.Cap)
                leg.Cap.localRotation = Quaternion.Slerp(Quaternion.identity, leg.Lower.localRotation * Quaternion.Inverse(leg.SavedLower), .5f) * leg.SavedCap;
            leg.Foot.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(up, leg.Normal), leg.Stance * weight) * sole;
        }

        /// <summary>Ground under one foot: everything a walking body stands on (<see cref="PhysicsLayers.BodyMask"/>).</summary>
        private static bool Probe(ref Leg leg, Vector3 origin, Vector3 up, bool snap, float dt)
        {
            Vector3 foot = leg.Foot.position;
            foot -= up * Vector3.Dot(foot - origin, up);
            bool found = Physics.Raycast(foot + up * Reach, -up, out var hit, Reach * 2, PhysicsLayers.BodyMask, QueryTriggerInteraction.Ignore);
            float height = found ? Mathf.Clamp(Reach - hit.distance, -LargestOffset, LargestOffset) : 0;
            Vector3 normal = found && Vector3.Angle(up, hit.normal) <= SteepestSole ? hit.normal : up;
            // slopes are followed at once, a ledge takes a few frames
            leg.Height = snap ? height : Mathf.MoveTowards(leg.Height, height, StepRate * dt);
            leg.Normal = snap ? normal : Vector3.Slerp(leg.Normal, normal, 1 - Mathf.Exp(-dt * TiltRate)).normalized;
            return found;
        }
    }
}
