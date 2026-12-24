using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetHarvest.Planets
{
    /// <summary>
    /// Where the landmarks of the sea floor stand: a pure function of the baked world, computed anew on every machine and
    /// never stored or sent. Each model stands at most once, under the original water line with its whole height, on the
    /// flattest ground its body offers at the depth it is meant for, and away from ruins, named places, the old trail and
    /// the landing site. One model lies in a lake, the others share the sea at different depths, so every stage of pumping
    /// uncovers something. The height comes from <see cref="StructureSiting"/>.
    /// </summary>
    public static class SeabedFinds
    {
        /// <summary>Water (m) that stays over the highest point of a landmark in the untouched world.</summary>
        public const float Cover = .3f;
        /// <summary>A landmark whose top lies just below the original line is not found before the line has fallen this far (m).</summary>
        public const float FirstFall = 1;
        /// <summary>Metres to the footprints of ruins, to named places, to the walking route, and on the ground to the landing site.</summary>
        public const float RuinGap = 12, PlaceGap = 15, TrailGap = 8, LandingGap = 130;
        /// <summary>Wished and smallest distance (m) between the middles of two landmarks.</summary>
        public const float WideSpacing = 100, NarrowSpacing = 45;
        /// <summary>Part of the foundation (m) that must stay in the ground in any case.</summary>
        private const float TightReserve = .15f;
        private const int Candidates = 24000, Tries = 30;

        /// <summary>One landmark on the bed of a water body (planet-local metres).</summary>
        public readonly struct Place
        {
            public readonly StructureSpec Spec;
            public readonly Vector3 Position;
            public readonly Quaternion Rotation;
            /// <summary>Index of the water body in <see cref="EarthPlanetField.Lakes"/>.</summary>
            public readonly int Body;
            /// <summary>Radius of the water line at which the landmark counts as found.</summary>
            public readonly float DryLevel;
            public string Model => Spec.Model;

            public Place(in StructureSpec spec, Vector3 position, Quaternion rotation, int body, float fullLevel)
            {
                Spec = spec; Position = position; Rotation = rotation; Body = body;
                DryLevel = Mathf.Min(position.magnitude + spec.Height, fullLevel - FirstFall);
            }
        }

        /// <summary>The depth band (m below the original line) a model is meant for, and whether it prefers a lake.</summary>
        private readonly struct Wish
        {
            public readonly string Model;
            public readonly bool Lake;
            public readonly float From, To;
            public Wish(string model, bool lake, float from, float to) { Model = model; Lake = lake; From = from; To = to; }
        }

        // In the order they choose: what needs the most room or has the least choice goes first.
        private static readonly Wish[] Wishes =
        {
            new Wish("Sea_PearlShell", true, 9, 19), new Wish("Sea_LeviathanRibs", false, 12, 17), new Wish("Sea_SunkenGate", false, 17, 22),
            new Wish("Sea_VentField", false, 20, 26), new Wish("Sea_ProbeWreck", false, 8, 12), new Wish("Sea_TideOrgan", false, 13.5f, 18)
        };

        private struct Candidate
        {
            public Vector3 Up, Downhill;
            public int Body;
            public float Depth, Slope;
        }

        /// <summary>
        /// The landmarks of a world; empty without a bake and on the test world. A model for which no ground is good enough
        /// is left out.
        /// </summary>
        /// <param name="worldKey">World identity of saves and network (<c>VoxelPlanet.WorldKey</c>).</param>
        public static Place[] Choose(EarthPlanetField field, string worldKey)
        {
            if (field?.Baked == null || TestWorldGenerator.Is(field)) return Array.Empty<Place>();
            var ground = Survey(field);
            var ruins = CoastSettlements.Footprints(field.Baked);
            var places = new List<Place>(Wishes.Length);
            Func<Vector3, float> surface = field.SurfaceRadius;
            var ranked = new List<(float score, int at)>();
            foreach (var wish in Wishes)
            {
                if (!SeabedSpecs.TryGet(wish.Model, out var spec)) continue;
                uint seed = Hash(worldKey, wish.Model);
                // First as wished, then in any body at any depth that hides the landmark; both times first on the surveyed
                // points, then with a finer search round the best of them (large models have little choice).
                for (int pass = 0; pass < 4; pass++)
                    if (TryChoose(field, spec, wish, pass < 2, (pass & 1) == 1, seed, ground, ruins, places, surface, ranked, out var place))
                    {
                        places.Add(place);
                        break;
                    }
            }
            return places.ToArray();
        }

        private static bool TryChoose(EarthPlanetField field, in StructureSpec spec, in Wish wish, bool strict, bool fine, uint seed, List<Candidate> ground,
            CoastSettlements.Footprint[] ruins, List<Place> places, Func<Vector3, float> surface, List<(float score, int at)> ranked, out Place place)
        {
            float need = spec.Height + Cover, spacing = strict ? WideSpacing : NarrowSpacing;
            float reach = Mathf.Sqrt(spec.HalfX * spec.HalfX + spec.HalfZ * spec.HalfZ), limit = StructureSiting.MaxRelief(spec) * (fine ? 1.6f : 1);
            ranked.Clear();
            for (int i = 0; i < ground.Count; i++)
            {
                var spot = ground[i];
                // The short side runs down the slope: too steep in the middle is too steep as a whole.
                if (spot.Depth < need || spot.Slope * 2 * Mathf.Min(spec.HalfX, spec.HalfZ) > limit) continue;
                if (strict && (spot.Depth < wish.From || spot.Depth > wish.To || field.Lakes[spot.Body].Kind == WaterKind.Lake != wish.Lake)) continue;
                Vector3 foot = spot.Up * (field.LevelOf(spot.Body) - spot.Depth);
                bool crowded = false;
                for (int k = 0; k < places.Count && !crowded; k++) crowded = (places[k].Position - foot).sqrMagnitude < spacing * spacing;
                if (crowded) continue;
                // The flattest ground wins; a little chance decides between equals.
                float uneven = Unevenness(spec, spot.Up, Facing(spec, spot), foot, surface);
                if (uneven <= limit) ranked.Add((uneven + Chance(seed, i) * .3f, i));
            }
            ranked.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : a.at.CompareTo(b.at));
            for (int n = 0; n < ranked.Count && n < Tries; n++)
            {
                var spot = ground[ranked[n].at];
                Vector3 up = spot.Up, facing = Facing(spec, spot);
                if (fine) Settle(spec, surface, ref up, ref facing);
                var pose = StructureSiting.Place(spec, up, facing * (Chance(seed ^ 0x51u, ranked[n].at) < .5f ? 1 : -1), surface);
                float line = field.LevelOf(spot.Body);
                // The very last search may use up most of the reserve of the foundation rather than lose the landmark.
                bool fits = pose.Fits || (fine && !strict && pose.Relief <= spec.Foundation - TightReserve);
                if (!fits || line - pose.Position.magnitude < need) continue;
                if (!Free(field, spec, pose, spot.Body, reach, ruins)) continue;
                place = new Place(spec, pose.Position, pose.Rotation, spot.Body, line);
                return true;
            }
            place = default;
            return false;
        }

        /// <summary>Moves and turns a footprint a little to where the ground below it is flattest.</summary>
        private static void Settle(in StructureSpec spec, Func<Vector3, float> surface, ref Vector3 up, ref Vector3 facing)
        {
            Vector3 middle = up * surface(up), front = facing, side = Vector3.Cross(up, front), centre = up;
            float best = float.MaxValue;
            for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
            for (int turn = -2; turn <= 2; turn++)
            {
                Vector3 there = (middle + side * (x * 2.5f) + front * (z * 2.5f)).normalized;
                Vector3 heading = Vector3.ProjectOnPlane(Quaternion.AngleAxis(turn * 12, centre) * front, there).normalized;
                float uneven = Unevenness(spec, there, heading, there * surface(there), surface);
                if (uneven >= best) continue;
                best = uneven;
                up = there;
                facing = heading;
            }
        }

        /// <summary>Evenly spread points under water, away from the landing site.</summary>
        private static List<Candidate> Survey(EarthPlanetField field)
        {
            var list = new List<Candidate>(9000);
            float landing = LandingGap / field.Radius;
            for (int i = 0; i < Candidates; i++)
            {
                float y = 1 - (i + .5f) * 2 / Candidates, ring = Mathf.Sqrt(1 - y * y), angle = i * 2.39996323f;
                var up = new Vector3(Mathf.Cos(angle) * ring, y, Mathf.Sin(angle) * ring);
                int body = field.WaterBodyAt(up);
                if (body < 0) continue;
                float radius = field.SurfaceRadius(up), depth = field.LevelOf(body) - radius;
                if (depth < 5 || (up - field.SpawnDirection).sqrMagnitude < landing * landing) continue;
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized, front = Vector3.Cross(up, side);
                const float step = 4;
                float a = (field.SurfaceRadius((up * radius + side * step).normalized) - field.SurfaceRadius((up * radius - side * step).normalized)) / (2 * step);
                float b = (field.SurfaceRadius((up * radius + front * step).normalized) - field.SurfaceRadius((up * radius - front * step).normalized)) / (2 * step);
                float slope = Mathf.Sqrt(a * a + b * b);
                if (slope > .35f) continue;
                Vector3 downhill = -(side * a + front * b);
                list.Add(new Candidate { Up = up, Body = body, Depth = depth, Slope = slope, Downhill = slope > 1e-3f ? downhill.normalized : front });
            }
            return list;
        }

        private static bool NearTrail(List<Vector3> route, Vector3 up, float limit)
        {
            for (int i = 0; route.Count > 1 && i < route.Count; i++)
            {
                Vector3 from = route[i].normalized, along = route[(i + 1) % route.Count].normalized - from;
                float t = Mathf.Clamp01(Vector3.Dot(up - from, along) / Mathf.Max(1e-9f, along.sqrMagnitude));
                if ((from + along * t - up).sqrMagnitude < limit * limit) return true;
            }
            return false;
        }

        /// <summary>The long side of a landmark follows the contour of the bed.</summary>
        private static Vector3 Facing(in StructureSpec spec, in Candidate spot) =>
            spec.HalfX >= spec.HalfZ ? spot.Downhill : Vector3.Cross(spot.Up, spot.Downhill);

        /// <summary>Height difference (m) between nine points of the footprint.</summary>
        private static float Unevenness(in StructureSpec spec, Vector3 middle, Vector3 front, Vector3 foot, Func<Vector3, float> surface)
        {
            Vector3 side = Vector3.Cross(middle, front);
            float low = float.MaxValue, high = float.MinValue;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector3 up = (foot + side * (x * spec.HalfX) + front * (z * spec.HalfZ)).normalized;
                float height = Vector3.Dot(up * surface(up), middle);
                low = Mathf.Min(low, height);
                high = Mathf.Max(high, height);
            }
            return high - low;
        }

        /// <summary>Nothing of the baked world stands here, the whole footprint is in the same water and no cave lies under it.</summary>
        private static bool Free(EarthPlanetField field, in StructureSpec spec, in StructureSiting.Pose pose, int body, float reach,
            CoastSettlements.Footprint[] ruins)
        {
            for (int i = 0; i < ruins.Length; i++) if (ruins[i].Contains(pose.Position, reach + RuinGap)) return false;
            if (NearTrail(field.Baked.Route, pose.Position.normalized, (reach + TrailGap) / field.Radius)) return false;
            foreach (var site in field.Baked.Sites)
                if ((site.Position - pose.Position).sqrMagnitude < (reach + PlaceGap) * (reach + PlaceGap)) return false;
            for (int x = -1; x <= 1; x++)
            for (int z = -1; z <= 1; z++)
            {
                Vector3 up = (pose.Position + pose.Rotation * new Vector3(x * spec.HalfX, 0, z * spec.HalfZ)).normalized;
                if (field.WaterBodyAt(up) != body) return false;
                Vector3 floor = up * field.SurfaceRadius(up);
                for (float down = 1; down <= 5; down += 2) if (field.Density(floor - up * down) <= 0) return false;
            }
            return true;
        }

        private static uint Hash(string worldKey, string model)
        {
            unchecked
            {
                uint h = 2166136261;
                foreach (char c in worldKey ?? "") h = (h ^ c) * 16777619;
                foreach (char c in model) h = (h ^ c) * 16777619;
                return h;
            }
        }

        private static float Chance(uint seed, int at)
        {
            unchecked
            {
                uint h = (seed ^ (uint)at * 0x9E3779B1u) * 0x85EBCA6Bu;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }
    }
}
