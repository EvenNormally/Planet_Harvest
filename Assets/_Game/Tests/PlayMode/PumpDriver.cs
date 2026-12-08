using System.Collections;
using PlanetHarvest.Buildings;
using PlanetHarvest.Station;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Builds pump buildings at a water body with the host's own rules (<see cref="BuildingRegistry.Preview"/> and
    /// <see cref="BuildingRegistry.TryPlace"/>): walks from the body's centre outwards to its shore, puts the player there
    /// and tries places until one is accepted. The panel and the ghost have their own tests.
    /// </summary>
    internal static class PumpDriver
    {
        /// <summary>Id of the building of the last <see cref="Place"/> (0 = none was accepted).</summary>
        public static int Built;
        /// <summary>Reason of the last refused place.</summary>
        public static string Refused;

        public static IEnumerator Place(GameDriver game, BuildingKind kind, int body, int firstBearing = 0)
        {
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            var field = miner.Planet.Earth;
            var levels = miner.Landscape.Water;
            var registry = miner.Buildings;
            bool floats = PumpRules.Floats(kind);
            Built = 0;
            Refused = null;
            Vector3 centre = field.Lakes[body].Direction;
            Vector3 side = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized;
            float level = levels.Level(body);
            for (int bearing = firstBearing; bearing < firstBearing + 24; bearing++)
            {
                Vector3 tangent = Quaternion.AngleAxis(bearing * 15f, centre) * side;
                Vector3 shore = default, outward = default, deep = default;
                bool seenWet = false, hasShore = false, hasDeep = false;
                for (float metres = 0; metres < 600 && !hasShore; metres += 1)
                {
                    float angle = metres / field.Radius;
                    Vector3 d = centre * Mathf.Cos(angle) + tangent * Mathf.Sin(angle);
                    float ground = field.SurfaceRadius(d);
                    if (field.WaterBodyAt(d) == body && ground < level - .05f)
                    {
                        seenWet = true;
                        if (level - ground >= 3) { deep = d; hasDeep = true; }
                        continue;
                    }
                    if (!seenWet) continue;
                    shore = d;
                    outward = (tangent * Mathf.Cos(angle) - centre * Mathf.Sin(angle)).normalized;
                    hasShore = true;
                }
                if (floats ? !hasDeep : !hasShore) continue;
                for (int step = 0; step < (floats ? 1 : 3) && !Final(Refused); step++)
                {
                    float inland = 4 + step * 3;
                    Vector3 aim = floats ? deep : (shore * field.Radius + outward * inland).normalized;
                    Vector3 stand = floats ? deep : (shore * field.Radius + outward * (inland + 3)).normalized;
                    yield return TryAt(game, kind, aim, stand, floats ? level : 0, tangent);
                    if (Built != 0) yield break;
                }
                if (Final(Refused)) yield break;
            }
        }

        /// <summary>Builds a grid building on the ground some metres from a world point (rings from near to far).</summary>
        public static IEnumerator PlaceNear(GameDriver game, BuildingKind kind, Vector3 world, float from, float to)
        {
            var planet = game.Miner.Planet.transform;
            var field = game.Miner.Planet.Earth;
            Built = 0;
            Refused = null;
            Vector3 centre = planet.InverseTransformPoint(world).normalized;
            Vector3 side = Vector3.Cross(centre, Mathf.Abs(centre.y) < .9f ? Vector3.up : Vector3.right).normalized;
            for (float distance = from; distance <= to + .01f; distance += 3)
                for (int bearing = 0; bearing < 8; bearing++)
                {
                    Vector3 tangent = Quaternion.AngleAxis(bearing * 45f, centre) * side;
                    Vector3 aim = (centre * field.Radius + tangent * distance).normalized;
                    Vector3 stand = (centre * field.Radius + tangent * (distance + 3)).normalized;
                    yield return TryAt(game, kind, aim, stand, 0, tangent);
                    if (Built != 0 || Final(Refused)) yield break;
                }
        }

        private static bool Final(string reason) => reason == "place.limit" || reason == "place.credits" || reason == "place.lockedAfter";

        /// <summary>Puts the player at a direction, aims at another and builds there if the host's check accepts it.</summary>
        private static IEnumerator TryAt(GameDriver game, BuildingKind kind, Vector3 aim, Vector3 stand, float minStandRadius, Vector3 fallbackView)
        {
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            var field = miner.Planet.Earth;
            var registry = miner.Buildings;
            Vector3 aimLocal = aim * field.SurfaceRadius(aim);
            Vector3 standLocal = stand * (Mathf.Max(field.SurfaceRadius(stand), minStandRadius) + 1.3f);
            Vector3 world = planet.TransformPoint(aimLocal), eye = planet.TransformPoint(standLocal);
            Vector3 up = planet.TransformDirection(stand);
            Vector3 view = Vector3.ProjectOnPlane(world - eye, up);
            if (view.sqrMagnitude < .01f) view = Vector3.ProjectOnPlane(planet.TransformDirection(fallbackView), up);
            view.Normalize();
            miner.Planet.EnsureLoadedAround(world, 24);
            miner.Place(CrewLocation.Planet, eye, Quaternion.LookRotation(view, up));
            yield return new WaitForSeconds(.5f);
            var query = new BuildQuery { Kind = kind, Aim = aimLocal, View = planet.InverseTransformDirection(view) };
            var check = registry.Preview(query);
            if (!check.Valid)
            {
                Refused = check.Reason;
                yield break;
            }
            if (!registry.TryPlace(query, out _))
            {
                Refused = registry.LastReason;
                yield break;
            }
            Built = registry.Ledger[registry.Ledger.Count - 1].Id;
            yield return null;
        }

        /// <summary>Stands in front of a building's operating side, looks at it and presses E.</summary>
        public static IEnumerator Use(GameDriver game, int id)
        {
            var root = game.Miner.Buildings.RootOf(id);
            Vector3 up = root.up;
            game.Miner.Planet.EnsureLoadedAround(root.position, 24);
            // The operating side first; a tree in the way there sends the player round the building.
            foreach (var side in new[] { root.forward, root.right, -root.right, -root.forward })
            {
                Vector3 eye = root.position + side * 2.6f + up * 1.2f;
                game.Miner.Place(CrewLocation.Planet, eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(root.position - eye, up).normalized, up));
                // The player settles on the ground; the look is lowered until the crosshair rests on the building.
                foreach (float pitch in new[] { 8f, 20f, 0f, 32f })
                {
                    game.Look(pitch);
                    yield return new WaitForSeconds(.4f);
                    if (game.Miner.Buildings.Aimed == id) break;
                }
                if (game.Miner.Buildings.Aimed == id) break;
            }
            if (game.Miner.Buildings.Aimed != id)
            {
                var view = Camera.main.transform;
                bool any = Physics.Raycast(view.position, view.forward, out var hit, 12,
                    Planets.Placement.PhysicsLayers.InteractionMask, QueryTriggerInteraction.Ignore);
                NUnit.Framework.Assert.Fail("the building is not under the crosshair: ray hits " +
                    (any ? $"{hit.collider.name} of {hit.collider.transform.root.name} at {hit.distance:F2} m" : "nothing") +
                    $", plant {game.Miner.AimingAtPlant}, eye {Vector3.Distance(view.position, root.position):F2} m from the root, " +
                    $"menu {game.Miner.Menu}, colliders {root.GetComponentsInChildren<Collider>().Length}");
            }
            yield return game.Press(Key.E);
        }
    }
}
