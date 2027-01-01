using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Planets.Placement;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>What the tests of the fun (#543 ff.) share: a place to stand, furniture set through the host's own rule, looking at it.</summary>
    internal static class FunDriverKit
    {
        /// <summary>The player's root sits this far above the feet (capsule centre, RadialPlayer).</summary>
        public const float FeetBelowRoot = 1.1f;

        public static IEnumerator Rich(GameDriver game)
        {
            var developer = game.Miner.GetComponent<DeveloperMode>();
            Assert.IsTrue(developer.ApplyPreset("mid"));
            // Window wall and air hockey come after the middle of the campaign.
            Assert.IsTrue(developer.SetCampaignStage(StageGate.OpenPit));
            Assert.IsTrue(developer.SetCredits(100000));
            yield return null;
        }

        public static Vector3 Up(GameDriver game, Vector3 world) => (world - game.Miner.Planet.transform.position).normalized;

        /// <summary>World point of the terrain on the radial line through <paramref name="world"/>.</summary>
        public static Vector3 GroundBelow(GameDriver game, Vector3 world)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 n = planet.InverseTransformPoint(world).normalized;
            return planet.TransformPoint(n * game.Miner.Planet.Earth.SurfaceRadius(n));
        }

        /// <summary>Stands on the meadow about 16 m from the elevator, looking away from it, level.</summary>
        public static IEnumerator Stand(GameDriver game)
        {
            var planet = game.Miner.Planet.transform;
            Vector3 home = planet.InverseTransformPoint(game.Player.transform.position).normalized;
            Vector3 side = Vector3.Cross(home, Vector3.right).normalized;
            Vector3 n = (home * 150 + side * 16).normalized;
            Vector3 up = planet.TransformDirection(n);
            float ground = game.Miner.Planet.Earth.SurfaceRadius(n);
            Vector3 away = Vector3.ProjectOnPlane(planet.TransformDirection(n - home), up).normalized;
            game.Miner.Place(Station.CrewLocation.Planet, planet.TransformPoint(n * (ground + FeetBelowRoot + .1f)), Quaternion.LookRotation(away, up));
            game.Look(0);
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>
        /// Sets a piece of furniture on the ground <paramref name="ahead"/> metres in front of the player and
        /// <paramref name="aside"/> metres to its right, through the rule the build mode's confirm runs.
        /// </summary>
        public static Building Furnish(GameDriver game, BuildingKind kind, float ahead, float aside = 0)
        {
            var miner = game.Miner;
            var planet = miner.Planet.transform;
            var body = game.Player.transform;
            Vector3 up = Up(game, body.position);
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, up).normalized;
            Vector3 point = GroundBelow(game, body.position + forward * ahead + Vector3.Cross(up, forward) * aside);
            var query = new BuildQuery { Kind = kind, Aim = planet.InverseTransformPoint(point), View = planet.InverseTransformDirection(forward) };
            int before = miner.Buildings.Ledger.Count;
            Assert.IsTrue(miner.Buildings.TryPlace(in query, out var check), $"{kind}: {check.Reason}");
            Assert.AreEqual(before + 1, miner.Buildings.Ledger.Count);
            var built = miner.Buildings.Ledger[miner.Buildings.Ledger.Count - 1];
            Assert.AreEqual(kind, built.Kind);
            return built;
        }

        /// <summary>Puts the player's feet at a world point, facing a direction.</summary>
        public static void PutFeet(GameDriver game, Vector3 feet, Vector3 facing)
        {
            Vector3 up = Up(game, feet);
            game.Miner.Place(Station.CrewLocation.Planet, feet + up * (FeetBelowRoot + .08f), Quaternion.LookRotation(Vector3.ProjectOnPlane(facing, up).normalized, up));
        }

        /// <summary>
        /// Stands <paramref name="distance"/> metres from a building's model on the side <paramref name="from"/> points to
        /// (in the model's frame) and turns the view down until the building is the one the interact key means.
        /// </summary>
        public static IEnumerator FaceBuilding(GameDriver game, Building building, Vector3 from, float distance)
        {
            var root = game.Miner.Buildings.RootOf(building.Id);
            Assert.NotNull(root, building.Kind + " has a model in the scene");
            Vector3 side = root.TransformDirection(from.normalized);
            PutFeet(game, GroundBelow(game, root.position + side * distance), -side);
            yield return new WaitForSeconds(.5f);
            yield return LookUntilAimed(game, building);
        }

        /// <summary>Turns the view down step by step until the interact ray means this building.</summary>
        public static IEnumerator LookUntilAimed(GameDriver game, Building building)
        {
            for (int pitch = 0; pitch <= 70; pitch += 5)
            {
                game.Look(pitch);
                yield return null;
                yield return null;
                if (game.Miner.Buildings.Aimed == building.Id) yield break;
            }
            Assert.Fail($"{building.Kind} is never under the crosshair");
        }

        /// <summary>The first deck in front of the standing player, <paramref name="above"/> metres above the terrain there.</summary>
        public static Module FirstDeck(GameDriver game, ModuleKind kind, float ahead, int above)
        {
            var planet = game.Miner.Planet.transform;
            var body = game.Player.transform;
            Vector3 up = Up(game, body.position);
            Vector3 forward = Vector3.ProjectOnPlane(body.forward, up).normalized;
            Vector3 aim = planet.InverseTransformPoint(GroundBelow(game, body.position + forward * ahead));
            var probe = game.Miner.Modules.Check(new ModuleQuery { Kind = kind, Aim = aim, Level = 0 });
            Assert.IsTrue(probe.HasPose, $"no site for the first deck: {probe.Reason}");
            int level = Mathf.RoundToInt(SurfaceGrid.HeightAbovePlane(probe.SiteGrid, aim)) + above;
            return Build(game, new ModuleQuery { Kind = kind, Aim = aim, Level = level });
        }

        public static Module Build(GameDriver game, ModuleQuery query)
        {
            var registry = game.Miner.Modules;
            Assert.IsTrue(registry.TryPlace(query, out var check), $"{query.Kind} at level {query.Level}: {registry.LastReason} {registry.LastArgument}");
            var all = registry.Ledger.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Address == check.Address) return all[i];
            Assert.Fail($"no part at {check.Address}");
            return null;
        }

        public static BuildSite SiteOf(GameDriver game, Module module)
        {
            Assert.IsTrue(game.Miner.Sites.TryGet(module.Address.Site, out var site), "site of the part");
            return site;
        }

        /// <summary>World point on a deck's plane (site plane coordinates in metres) at its level.</summary>
        public static Vector3 OnDeck(GameDriver game, BuildSite site, Vector2 plane, int level) =>
            game.Miner.Planet.transform.TransformPoint(SurfaceGrid.PointOnPlane(site, plane, level * ConstructionCatalog.LevelStep));
    }
}
