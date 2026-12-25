using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Vehicles
{
    /// <summary>
    /// Legs of a walking vehicle (ENTSCHEIDUNGEN.md #324). Each leg is a chain "Bein<i>" (hip) → "Knie<i>" → "Fuss<i>" with
    /// the marker "Krallenpunkt<i>" at the claw tip, all below the body part "Rumpf". The claws belong to the ground, not to
    /// the body: standing claws travel back exactly as far as the body moves on, so they do not slide while it walks,
    /// sidles, turns or does all of it at once, and they stay down while the body crouches or leans. Legs with an even and an
    /// odd number step in turn. With <see cref="GroundAt"/> each claw comes down on the real ground: it asks once per step,
    /// when it lifts off, how high the ground is where it will land (#526). Presentation only; no allocation per step.
    /// </summary>
    public sealed class WalkerLegs
    {
        private struct Leg
        {
            public Transform Hip, Knee, Foot;
            /// <summary>Rest pose in the model's frame; all rest rotations are identity.</summary>
            public Vector3 Root, Claw, Toe;
            /// <summary>Rest direction of the leg plane (level) and its normal: + turns the leg outwards and up.</summary>
            public Vector3 Out, Normal;
            public float Upper, Lower, UpperAngle, LowerAngle;
            /// <summary>Ground under the claw above the model's ground (model metres): now, where it lifted off, where it lands.</summary>
            public float Height, From, To;
            public bool Air, Known;
        }

        /// <summary>Height of the ground above the model's own ground under a place in the model's frame (model metres).</summary>
        public delegate float GroundProbe(Vector3 place);
        /// <summary>Set by the rig; without it the walker stands on the level ground of its model.</summary>
        public GroundProbe GroundAt;
        /// <summary>A claw reaches this share of its leg's length above or below the model's ground.</summary>
        public const float Reach = .3f;

        /// <summary>Rest place of a claw in the model's frame.</summary>
        public Vector3 Claw(int leg) => legs[leg].Claw;
        /// <summary>Ground a claw stands on or moves towards, above the model's ground (model metres).</summary>
        public float Ground(int leg) => legs[leg].Height;

        private readonly Leg[] legs;
        private readonly Transform body;
        private readonly Vector3 bodyPlace;
        private readonly float stroke, lift, arm;
        private float cycle;

        public int Count => legs.Length;
        /// <summary>Claws set down on the ground since the legs were read, and where the last one came down (model's frame); read by the sound.</summary>
        public int Steps { get; private set; }
        public Vector3 LastStep { get; private set; }

        private WalkerLegs(Transform body, Leg[] legs, float stroke, float lift, float arm)
        {
            this.body = body; this.legs = legs; this.stroke = stroke; this.lift = lift; this.arm = arm;
            bodyPlace = body.localPosition;
        }

        /// <summary>
        /// Legs of a model in its rest pose, or null without any. <paramref name="stroke"/> = half the way of a standing claw,
        /// <paramref name="lift"/> = height of a step (model metres), <paramref name="arm"/> = lever of the turning share.
        /// </summary>
        public static WalkerLegs Create(Transform model, float stroke, float lift, float arm)
        {
            var body = ModelLibrary.Find(model, "Rumpf");
            if (!body || !(stroke > 0)) return null;
            int count = 0;
            while (ModelLibrary.Find(model, "Bein" + count)) count++;
            if (count == 0) return null;
            var legs = new Leg[count];
            for (int i = 0; i < count; i++)
            {
                Transform hip = ModelLibrary.Find(model, "Bein" + i), knee = ModelLibrary.Find(model, "Knie" + i),
                    foot = ModelLibrary.Find(model, "Fuss" + i), claw = ModelLibrary.Find(model, "Krallenpunkt" + i);
                if (!hip || !knee || !foot || !claw) return null;
                Vector3 a = model.InverseTransformPoint(hip.position), b = model.InverseTransformPoint(knee.position),
                    c = model.InverseTransformPoint(foot.position), d = model.InverseTransformPoint(claw.position);
                Vector3 flat = new Vector3(d.x - a.x, 0, d.z - a.z).normalized;
                legs[i] = new Leg
                {
                    Hip = hip, Knee = knee, Foot = foot, Root = a, Claw = d, Toe = c - d, Out = flat, Normal = Vector3.Cross(flat, Vector3.up),
                    Upper = (b - a).magnitude, Lower = (c - b).magnitude, UpperAngle = Angle(b - a, flat), LowerAngle = Angle(c - b, flat)
                };
            }
            return new WalkerLegs(body, legs, stroke, lift, arm);
        }

        /// <summary>
        /// Walks on by <paramref name="way"/> model metres; the shares are the signals of <see cref="VehicleRig"/>. Call it after the
        /// body has been posed.
        /// </summary>
        public void Step(float way, float walk, float shuffle, float pivot, float gait)
        {
            // A standing claw covers twice the stroke in half a cycle.
            cycle = Mathf.Repeat(cycle + way / (4 * stroke), 1);
            Quaternion toBody = Quaternion.Inverse(body.localRotation);
            Vector3 shift = body.localPosition - bodyPlace;
            for (int i = 0; i < legs.Length; i++)
            {
                ref var leg = ref legs[i];
                float phase = Mathf.Repeat(cycle + (i & 1) * .5f, 1);
                Vector3 go = new Vector3(shuffle + pivot * leg.Claw.z / arm, 0, walk - pivot * leg.Claw.x / arm);
                if (GroundAt != null)
                {
                    bool air = phase >= .5f;
                    float reach = Reach * (leg.Upper + leg.Lower);
                    if (!leg.Known)
                    {
                        leg.Height = leg.From = leg.To = Mathf.Clamp(GroundAt(leg.Claw + go * (stroke * StrideAt(phase))), -reach, reach);
                        leg.Known = true;
                    }
                    // Lifting off: where the claw comes down again, half a cycle on.
                    else if (air && !leg.Air)
                    {
                        leg.From = leg.Height;
                        leg.To = Mathf.Clamp(GroundAt(leg.Claw + go * stroke), -reach, reach);
                    }
                    else if (!air && leg.Air)
                    {
                        leg.Height = leg.To;
                        Steps++;
                        LastStep = leg.Claw + go * stroke + Vector3.up * leg.Height;
                    }
                    leg.Air = air;
                    if (air)
                    {
                        float t = (phase - .5f) * 2;
                        leg.Height = Mathf.Lerp(leg.From, leg.To, t * t * (3 - 2 * t));
                    }
                }
                Vector3 claw = leg.Claw + go * (stroke * StrideAt(phase)) + Vector3.up * (leg.Height + lift * gait * LiftAt(phase));
                Place(leg, toBody * (claw - bodyPlace - shift) + bodyPlace, toBody);
            }
        }

        private static void Place(in Leg leg, Vector3 claw, Quaternion level)
        {
            // The last segment keeps its rest direction to the ground and only follows the claw round the hip.
            var foot = level * Turn(leg, claw);
            // Hip: turns the leg plane through the ankle, then two bones reach it.
            Vector3 ankle = claw + foot * leg.Toe;
            var swing = Turn(leg, ankle);
            Vector3 outward = swing * leg.Out;
            ankle -= leg.Root;
            float reach = Mathf.Clamp(ankle.magnitude, Mathf.Abs(leg.Upper - leg.Lower) + .01f, leg.Upper + leg.Lower - .01f);
            float aim = Angle(ankle, outward);
            float open = Mathf.Acos(Mathf.Clamp((leg.Upper * leg.Upper + reach * reach - leg.Lower * leg.Lower) / (2 * leg.Upper * reach), -1, 1)) * Mathf.Rad2Deg;
            float upper = aim + open;
            Vector2 knee = new Vector2(Mathf.Cos(upper * Mathf.Deg2Rad), Mathf.Sin(upper * Mathf.Deg2Rad)) * leg.Upper;
            Vector2 end = new Vector2(Mathf.Cos(aim * Mathf.Deg2Rad), Mathf.Sin(aim * Mathf.Deg2Rad)) * reach;
            float lower = Mathf.Atan2(end.y - knee.y, end.x - knee.x) * Mathf.Rad2Deg;
            float first = upper - leg.UpperAngle, second = lower - leg.LowerAngle;
            var hip = swing * Quaternion.AngleAxis(first, leg.Normal);
            leg.Hip.localRotation = hip;
            leg.Knee.localRotation = Quaternion.AngleAxis(second - first, leg.Normal);
            leg.Foot.localRotation = Quaternion.Inverse(hip * leg.Knee.localRotation) * foot;
        }

        private static Quaternion Turn(in Leg leg, Vector3 to)
        {
            Vector3 flat = new Vector3(to.x - leg.Root.x, 0, to.z - leg.Root.z);
            return flat.sqrMagnitude > 1e-6f ? Quaternion.AngleAxis(Vector3.SignedAngle(leg.Out, flat, Vector3.up), Vector3.up) : Quaternion.identity;
        }

        /// <summary>Angle of a direction above the level direction <paramref name="flat"/> in the leg plane (degrees).</summary>
        private static float Angle(Vector3 v, Vector3 flat) => Mathf.Atan2(v.y, Vector3.Dot(v, flat)) * Mathf.Rad2Deg;

        /// <summary>Place of a claw in its cycle (0 … 1): 1 → -1 evenly on the ground, then eased back through the air.</summary>
        internal static float StrideAt(float cycle) => cycle < .5f ? 1 - 4 * cycle : -Mathf.Cos((cycle - .5f) * 2 * Mathf.PI);

        /// <summary>Height of a claw in its cycle (0 … 1): 0 on the ground, an arch through the air.</summary>
        internal static float LiftAt(float cycle) => cycle < .5f ? 0 : Mathf.Sin((cycle - .5f) * 2 * Mathf.PI);
    }
}
