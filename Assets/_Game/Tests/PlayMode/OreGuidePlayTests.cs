using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Planets;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>Prospecting in the running game (#257): ore signs on the planet, the toast at a sign, the sign goes with its ground.</summary>
    public class OreGuidePlayTests
    {
        [UnityTest]
        public IEnumerator OreSignsGlowAboveOreAndExplainThemselves()
        {
            var game = new GameDriver();
            try
            {
                yield return game.Load();
                var miner = game.Miner;
                var decoration = miner.Landscape.Decoration;
                Assert.Greater(decoration.OreSignCount, 30, "glowing ore signs are scattered over the planet");
                var field = miner.Planet.Earth;
                // The sign nearest to the spawn, on dry land.
                Vector3 spawn = miner.Planet.transform.InverseTransformPoint(miner.transform.position);
                int nearest = -1;
                float best = float.MaxValue;
                for (int i = 0; i < decoration.OreSignCount; i++)
                {
                    var sign = decoration.OreSign(i);
                    float d = (sign.point - spawn).sqrMagnitude;
                    if (d < best) { best = d; nearest = i; }
                }
                var target = decoration.OreSign(nearest);
                Assert.IsTrue(OreBearing.IsOre(target.ore));
                Assert.AreEqual(target.ore, PlanetDecoration.OreBelow(field, target.point.normalized, out float depth), "the ore really lies below");
                Assert.AreEqual(target.depth, depth, .01f);

                // Let the HUD take its silent first sample, then walk to the sign.
                yield return new WaitForSecondsRealtime(1.2f);
                Vector3 up = target.point.normalized;
                Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) < .9f ? Vector3.up : Vector3.right).normalized;
                Vector3 stand = target.point + side * 2 + up * 1.2f;
                miner.Place(Station.CrewLocation.Planet, miner.Planet.transform.TransformPoint(stand),
                    Quaternion.LookRotation(miner.Planet.transform.TransformDirection(-side), miner.Planet.transform.TransformDirection(up)));
                var hud = miner.GetComponent<EarthHud>();
                string expected = OreGuide.SignLine(target.ore, target.depth);
                bool shown = false;
                for (float t = 0; t < 6 && !shown; t += Time.unscaledDeltaTime)
                {
                    shown = hud.Toasts.Holds(expected);
                    yield return null;
                }
                Assert.IsTrue(shown, "the sign explains which ore lies below: " + expected);
                Assert.IsTrue(decoration.NearestOreSign(target.point, 1, out var ore, out _));
                Assert.AreEqual(target.ore, ore);

                // Digging the sign's ground away removes it (it no longer counts as a sign).
                var cell = Vector3Int.FloorToInt(target.point - up * .5f);
                if (miner.Planet.Data.IsSolid(cell))
                {
                    var pack = new HarvestInventory(10 * HarvestInventory.CubicMetre);
                    Assert.IsTrue(miner.Planet.TryMine(pack, cell, out _));
                    Assert.IsFalse(decoration.NearestOreSign(target.point, .5f, out _, out _), "the sign went with its ground");
                }
            }
            finally { game.Dispose(); }
        }
    }
}
