using NUnit.Framework;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>B-18 / B-26: named layers and the ray masks built from them.</summary>
    public class PhysicsMaskTests
    {
        private static bool Has(int mask, int layer) => (mask & (1 << layer)) != 0;

        [Test]
        public void TheProjectHasThePlayerAndMachineLayers()
        {
            Assert.AreEqual(9, LayerMask.NameToLayer(PhysicsLayers.PlayerName));
            Assert.AreEqual(10, LayerMask.NameToLayer(PhysicsLayers.MachineName));
            Assert.AreEqual(9, PhysicsLayers.Player);
            Assert.AreEqual(10, PhysicsLayers.Machine);
            Assert.AreEqual(11, LayerMask.NameToLayer(PhysicsLayers.StructureName));
            Assert.AreEqual(11, PhysicsLayers.Structure);
        }

        [Test]
        public void ToolsReachTheEarthBehindRuinsButBodiesAndChargesDoNotPass()
        {
            Assert.IsFalse(Has(PhysicsLayers.InteractionMask, PhysicsLayers.Structure), "drill and aim, own and guest");
            Assert.IsTrue(Has(PhysicsLayers.BodyMask, PhysicsLayers.Structure));
            Assert.IsTrue(Has(PhysicsLayers.ProjectileMask, PhysicsLayers.Structure));
            Assert.IsFalse(Physics.GetIgnoreLayerCollision(PhysicsLayers.Player, PhysicsLayers.Structure));
        }

        [Test]
        public void AimingAndHostChecksSkipPlayersAndVehiclesButHitTerrainBuildingsAndMachines()
        {
            int mask = PhysicsLayers.InteractionMask;
            Assert.IsFalse(Has(mask, PhysicsLayers.Player), "player capsule");
            Assert.IsFalse(Has(mask, PhysicsLayers.IgnoreRaycast), "heavy vehicle box");
            Assert.IsTrue(Has(mask, 0), "buildings, deck");
            Assert.IsTrue(Has(mask, GroundLayer.Layer), "terrain");
            Assert.IsTrue(Has(mask, PhysicsLayers.Machine), "giant robot (E)");
        }

        [Test]
        public void BodiesStandOnEverythingButPlayerCapsules()
        {
            int mask = PhysicsLayers.BodyMask;
            Assert.IsFalse(Has(mask, PhysicsLayers.Player));
            Assert.IsTrue(Has(mask, PhysicsLayers.IgnoreRaycast), "a vehicle roof carries");
            Assert.IsTrue(Has(mask, 0));
            Assert.IsTrue(Has(mask, GroundLayer.Layer));
        }

        [Test]
        public void ChargesStickToDecksAndTerrainButFlyThroughPlayers()
        {
            int mask = PhysicsLayers.ProjectileMask;
            Assert.IsTrue(Has(mask, 0), "deck, buildings and construction parts (B-20)");
            Assert.IsTrue(Has(mask, GroundLayer.Layer));
            Assert.IsFalse(Has(mask, PhysicsLayers.Player));
        }

        [Test]
        public void PlacementStillLooksThroughVehiclesAndMachinesButNotPlayers()
        {
            int blockers = GroundLayer.BlockerMask;
            Assert.IsFalse(Has(blockers, GroundLayer.Layer));
            Assert.IsFalse(Has(blockers, PhysicsLayers.IgnoreRaycast));
            Assert.IsFalse(Has(blockers, PhysicsLayers.Machine));
            Assert.IsTrue(Has(blockers, PhysicsLayers.Player));
            Assert.IsTrue(Has(blockers, 0));
            Assert.AreEqual(1 << GroundLayer.Layer, GroundLayer.GroundMask);
            Assert.AreEqual(PhysicsLayers.SeeThrough, (1 << PhysicsLayers.IgnoreRaycast) | (1 << PhysicsLayers.Machine));
        }

        [Test]
        public void AGuestRayThroughTheHostCapsuleReachesTheGroundBehindIt()
        {
            var host = new GameObject("Host capsule");
            var vehicle = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var capsule = host.AddComponent<CapsuleCollider>();
                capsule.height = 2.2f;
                capsule.radius = .3f;
                host.layer = PhysicsLayers.Player;
                host.transform.position = new Vector3(0, 0, 2);
                vehicle.layer = PhysicsLayers.IgnoreRaycast;
                vehicle.transform.position = new Vector3(0, 0, 4);
                ground.layer = GroundLayer.Layer;
                ground.transform.position = new Vector3(0, 0, 6);
                Physics.SyncTransforms();
                Assert.IsTrue(Physics.Raycast(Vector3.zero, Vector3.forward, out var hit, 10, PhysicsLayers.InteractionMask,
                    QueryTriggerInteraction.Ignore));
                Assert.AreSame(ground.GetComponent<Collider>(), hit.collider, "Neither the host capsule nor the vehicle box blocks the aim.");
                Assert.IsTrue(Physics.Raycast(Vector3.zero, Vector3.forward, out hit, 10, ~0, QueryTriggerInteraction.Ignore));
                Assert.AreSame(capsule, hit.collider, "With all layers (the old ~0) the capsule took the ray.");
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(vehicle);
                Object.DestroyImmediate(ground);
            }
        }
    }
}
