using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.Buildings
{
    /// <summary>
    /// One welding arm of the workshop: base (turns about up), upper arm, forearm and head (turn in the arm's plane), solved so
    /// that the tip reaches a point of the model frame. Lengths and rest pose come from the pivots of the model
    /// (<see cref="WorkshopLayout"/>, rig contract); a point out of reach is pointed at with the arm stretched.
    /// Presentation only, no allocation per step.
    /// </summary>
    public sealed class WeldingArm
    {
        /// <summary>Moved parts of an arm.</summary>
        public const int Joints = 4;
        /// <summary>Tilt of the head below the horizon when it works (degrees) and how fast the joints follow (per second).</summary>
        private const float HeadTilt = 50, Ease = 9;

        private readonly Transform foot, upper, fore, head;
        private readonly Quaternion footRest, upperRest, foreRest, headRest;
        private readonly Vector3 centre;
        private readonly float side, reachOut, height, upperLength, foreLength, headLength, upperAngle, foreAngle, headAngle;
        private float yaw, first, second, third;

        /// <summary>The arm with a number, or null when the model lacks one of its parts.</summary>
        public static WeldingArm Create(Transform model, int number)
        {
            var parts = new[]
            {
                ModelLibrary.Find(model, WorkshopLayout.ArmBaseName + number), ModelLibrary.Find(model, WorkshopLayout.ArmUpperName + number),
                ModelLibrary.Find(model, WorkshopLayout.ArmForeName + number), ModelLibrary.Find(model, WorkshopLayout.ArmHeadName + number),
                ModelLibrary.Find(model, WorkshopLayout.ArmTipName + number)
            };
            foreach (var part in parts) if (!part) return null;
            return new WeldingArm(model, parts);
        }

        private WeldingArm(Transform model, Transform[] parts)
        {
            foot = parts[0]; upper = parts[1]; fore = parts[2]; head = parts[3];
            footRest = foot.localRotation; upperRest = upper.localRotation; foreRest = fore.localRotation; headRest = head.localRotation;
            centre = model.InverseTransformPoint(foot.position);
            Vector3 shoulder = model.InverseTransformPoint(upper.position), elbow = model.InverseTransformPoint(fore.position),
                wrist = model.InverseTransformPoint(head.position), tip = model.InverseTransformPoint(parts[4].position);
            // The arm lies in its x-y plane; the side its hand rests on is its front.
            side = Mathf.Abs(wrist.x - shoulder.x) > .05f ? Mathf.Sign(wrist.x - shoulder.x) : tip.x < shoulder.x - .01f ? -1 : 1;
            reachOut = side * (shoulder.x - centre.x);
            height = shoulder.y;
            Measure(elbow - shoulder, out upperLength, out upperAngle);
            Measure(wrist - elbow, out foreLength, out foreAngle);
            Measure(tip - wrist, out headLength, out headAngle);
        }

        private void Measure(Vector3 link, out float length, out float angle)
        {
            length = new Vector2(link.x, link.y).magnitude;
            angle = Mathf.Atan2(link.y, side * link.x) * Mathf.Rad2Deg;
        }

        /// <summary>Moves the tip towards <paramref name="tip"/> (model frame) by a weight of 0 (folded) … 1.</summary>
        public void Step(float seconds, Vector3 tip, float weight)
        {
            float k = 1 - Mathf.Exp(-Ease * seconds);
            float toYaw = 0, toFirst = 0, toSecond = 0, toThird = 0;
            if (weight > 0) Solve(tip, out toYaw, out toFirst, out toSecond, out toThird);
            yaw = Mathf.Lerp(yaw, toYaw * weight, k);
            first = Mathf.Lerp(first, toFirst * weight, k);
            second = Mathf.Lerp(second, toSecond * weight, k);
            third = Mathf.Lerp(third, toThird * weight, k);
            Vector3 axis = Vector3.forward * side;
            foot.localRotation = Quaternion.AngleAxis(yaw, Vector3.up) * footRest;
            upper.localRotation = Quaternion.AngleAxis(first, axis) * upperRest;
            fore.localRotation = Quaternion.AngleAxis(second, axis) * foreRest;
            head.localRotation = Quaternion.AngleAxis(third, axis) * headRest;
        }

        /// <summary>Joint angles against the rest pose (degrees), elbow up.</summary>
        private void Solve(Vector3 tip, out float turn, out float shoulder, out float elbow, out float wrist)
        {
            var flat = new Vector3(tip.x - centre.x, 0, tip.z - centre.z);
            turn = flat.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(new Vector3(side, 0, 0), flat, Vector3.up) : 0;
            float x = flat.magnitude - reachOut + headLength * -Mathf.Cos(HeadTilt * Mathf.Deg2Rad);
            float y = tip.y - height + headLength * Mathf.Sin(HeadTilt * Mathf.Deg2Rad);
            float reach = Mathf.Clamp(Mathf.Sqrt(x * x + y * y), Mathf.Abs(upperLength - foreLength) + .02f, upperLength + foreLength - .02f);
            float aim = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            float open = Mathf.Acos(Mathf.Clamp((upperLength * upperLength + reach * reach - foreLength * foreLength) / (2 * upperLength * reach), -1, 1)) * Mathf.Rad2Deg;
            float up = aim + open;
            float kneeX = Mathf.Cos(up * Mathf.Deg2Rad) * upperLength, kneeY = Mathf.Sin(up * Mathf.Deg2Rad) * upperLength;
            float down = Mathf.Atan2(Mathf.Sin(aim * Mathf.Deg2Rad) * reach - kneeY, Mathf.Cos(aim * Mathf.Deg2Rad) * reach - kneeX) * Mathf.Rad2Deg;
            float a = Mathf.DeltaAngle(upperAngle, up), b = Mathf.DeltaAngle(foreAngle, down), c = Mathf.DeltaAngle(headAngle, -HeadTilt);
            shoulder = a;
            elbow = Mathf.DeltaAngle(a, b);
            wrist = Mathf.DeltaAngle(b, c);
        }
    }
}
