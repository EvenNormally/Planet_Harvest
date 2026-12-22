using System.Collections;
using NUnit.Framework;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The parts only the cannon model has (ENTSCHEIDUNGEN.md #373): loading bay, loader arm on its rail, muzzle and
    /// firing console, on the real planet. The rules behind them are covered by EarthFreightTests and ElevatorPlayTests.
    /// </summary>
    public class CannonModelPlayTests
    {
        private const long Unit = HarvestInventory.CubicMetre;
        private Gamepad pad;

        [TearDown]
        public void RemovePad()
        {
            if (pad != null && pad.added) InputSystem.RemoveDevice(pad);
            pad = null;
        }

        private static IEnumerator Load()
        {
            yield return SceneManager.LoadSceneAsync(EarthTraversalTests.ScenePath);
            yield return new WaitForSeconds(.4f);
        }

        /// <summary>Evidence image from a free eye point in the frame of the cannon (only while GameDriver.EvidenceFlag exists).</summary>
        private static void Shot(EarthMining miner, string name, Vector3 eyeLocal, Vector3 targetLocal)
        {
            if (!GameDriver.EvidenceOn) return;
            var view = miner.GetComponentInChildren<Camera>();
            var root = miner.Elevator.transform;
            Vector3 position = view.transform.position;
            Quaternion rotation = view.transform.rotation;
            view.transform.SetPositionAndRotation(root.TransformPoint(eyeLocal),
                Quaternion.LookRotation(root.TransformPoint(targetLocal) - root.TransformPoint(eyeLocal), root.up));
            const int width = 1280, height = 720;
            var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            var previous = view.targetTexture;
            var active = RenderTexture.active;
            view.targetTexture = target;
            view.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = active;
            view.targetTexture = previous;
            RenderTexture.ReleaseTemporary(target);
            view.transform.SetPositionAndRotation(position, rotation);
            string folder = System.IO.File.ReadAllText(GameDriver.EvidenceFlag).Trim();
            if (folder.Length == 0) folder = "Temp/Evidence";
            System.IO.Directory.CreateDirectory(folder);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, "kanone_" + name + ".jpg"), image.EncodeToJPG(88));
            Object.Destroy(image);
        }

        /// <summary>Tilts the view down with the right stick until the crosshair rests on the console (it is waist high).</summary>
        private IEnumerator TiltDownToTheConsole(EarthMining miner)
        {
            float until = Time.time + 1.5f;
            InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = new Vector2(0, -.5f) });
            while (Time.time < until && !miner.AtConsole) yield return null;
            // A little further than its upper edge, so a step on the spot does not lose it.
            yield return new WaitForSeconds(.15f);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator TheBayHoldsTheCapsulesOfTheStageInReachOfTheArm()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var rig = elevator.Rig;
            var root = elevator.transform;
            Assert.NotNull(rig.Arm, "The cannon model has the loading arm");
            Assert.AreEqual(ContractSpec.MaxRequirements, rig.Bays.Count, "One bay per requirement a stage may have");
            Assert.AreEqual(ContractSpec.MaxRequirements, elevator.BayCount);
            Assert.NotNull(rig.Capsule, "Capsule template");
            Assert.IsFalse(rig.Capsule.gameObject.activeInHierarchy, "The template itself is never shown");
            Assert.IsTrue(rig.Buyer.HasValue, "Buyer hatch");
            Assert.Greater(rig.Buyer.Value.y, rig.DeckHeight, "The hatch is above the deck");
            Assert.NotNull(rig.FireConsole, "Firing console");
            for (int i = 0; i < elevator.BayCount; i++)
            {
                Vector3 bay = root.InverseTransformPoint(elevator.Bay(i).position);
                float out2d = new Vector2(bay.x, bay.z).magnitude;
                Assert.Less(out2d, rig.PlatformRadius - 1.5f, $"Bay {i + 1} lies on the deck");
                Assert.That(bay.y, Is.InRange(rig.DeckHeight - .05f, rig.DeckHeight + .6f), $"Bay {i + 1} stands on the deck");
                Vector3 arm = rig.Arm.Axis;
                Assert.Less(new Vector2(bay.x - arm.x, bay.z - arm.z).magnitude, rig.Arm.Reach * .7f, $"Bay {i + 1} is in easy reach of the arm");
                if (i == 0) continue;
                Vector3 before = root.InverseTransformPoint(elevator.Bay(i - 1).position);
                Assert.Greater(Vector3.Distance(bay, before), StageCapsule.TemplateDiameter * StageCapsule.LargestScale,
                    "Two of the largest capsules fit side by side");
            }
            // The landing contract: soil and stone stand in the first two bays, upright, with their own colliders only.
            var contract = elevator.Freight.Contracts.Current;
            for (int i = 0; i < contract.Requirements.Count; i++)
            {
                var capsule = elevator.Capsule(contract.Requirements[i].Material);
                Assert.NotNull(capsule, contract.Requirements[i].Material.ToString());
                Assert.IsTrue(capsule.gameObject.activeInHierarchy);
                Assert.Less(Vector3.Distance(capsule.transform.position, elevator.Bay(i).position), .05f, "The capsule stands in its bay");
                Assert.Greater(Vector3.Dot(capsule.transform.up, root.up), .999f, "upright");
                Assert.AreEqual(1, capsule.GetComponentsInChildren<Collider>().Length, "One hit box, no colliders copied from the model");
                foreach (var part in capsule.GetComponentsInChildren<Transform>(true))
                    Assert.IsFalse(part.name.EndsWith("_LOD1") || part.name.EndsWith("_LOD2"), $"{part.name}: no detail level of the model in the copy");
            }
            // Half a load of soil: the filling stands half high in the colour of the material.
            var freight = elevator.Freight;
            CannonDriver.Sell(miner, MaterialId.Soil, freight.StageCapacity(MaterialId.Soil) / Unit / 2);
            yield return null;
            yield return null;
            var soil = elevator.Capsule(MaterialId.Soil);
            var fill = PlanetHarvest.Art.ModelLibrary.Find(soil.transform, SpaceElevatorRig.CapsuleFillName);
            Assert.NotNull(fill, "Filling of the capsule");
            Assert.IsTrue(fill.gameObject.activeInHierarchy, "A loaded capsule shows its filling");
            var shown = fill.GetComponentInChildren<Renderer>();
            Assert.Greater(shown.bounds.size.magnitude, .5f);
            Color wanted = Color.clear;
            foreach (var spec in freight.Program.Materials)
                if (spec.Id == MaterialId.Soil) wanted = spec.ContainerColor;
            var block = new MaterialPropertyBlock();
            shown.GetPropertyBlock(block);
            Color tint = block.GetColor("_Tint");
            Assert.Less(Mathf.Abs(tint.r - wanted.r) + Mathf.Abs(tint.g - wanted.g) + Mathf.Abs(tint.b - wanted.b), .01f,
                $"Filling in the colour of the material: {tint}, wanted {wanted}");
            // The model bakes no shade into the contents (they sit behind glass and would come out black).
            foreach (var colour in shown.GetComponent<MeshFilter>().sharedMesh.colors32)
                Assert.Greater(colour.a, 240, "Filling without baked shade");
            Shot(miner, "kapsel_halb", new Vector3(-16.5f, rig.DeckHeight + 2.6f, -5.5f), root.InverseTransformPoint(soil.transform.position) + Vector3.up * 1.6f);
            Shot(miner, "bucht", new Vector3(-21, rig.DeckHeight + 5, -9), new Vector3(-10, rig.DeckHeight + 2.5f, 0));
            Shot(miner, "gesamt", new Vector3(-48, 30, -62), new Vector3(0, 30, 0));
            Shot(miner, "verschluss", new Vector3(4, rig.DeckHeight + 2.2f, 16.5f), new Vector3(-1, rig.DeckHeight + 4.5f, 0));
        }

        [UnityTest]
        public IEnumerator TheArmTakesTheCapsuleFromItsBayAndDropsItIntoTheBore()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            var root = elevator.transform;
            Assert.NotNull(rig.Arm, "The cannon model has the loading arm");
            Collider shaft = null;
            foreach (var collider in elevator.GetComponentsInChildren<Collider>(true))
                if (collider.name == "COL_Tower_Shaft") shaft = collider;
            Assert.NotNull(shaft, "Barrel collider");
            Vector3 restTip = root.InverseTransformPoint(rig.Arm.TipWorld);
            float restCarriage = rig.Cabin.localPosition.y;
            long soil = freight.StageCapacity(MaterialId.Soil);
            var capsule = elevator.Capsule(MaterialId.Soil);
            Vector3 bay = root.InverseTransformPoint(capsule.transform.position);
            CannonDriver.Sell(miner, MaterialId.Soil, soil / Unit);
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "The loader fetches the full container");

            Vector3 muzzle = rig.Muzzle;
            Vector3 last = bay, lastHeld = bay;
            bool wasHolding = false, held = false, fell = false;
            float pickJump = -1, dropJump = -1, dropOffAxis = -1, dropFoot = -1, highestCarriage = 0;
            var stage = LoaderStage.Rest;
            float end = Time.time + EarthFreight.LiftSeconds + EarthFreight.ReturnSeconds + 3;
            while (Time.time < end && freight.Flying != MaterialId.None)
            {
                yield return null;
                var step = elevator.Loader;
                Vector3 foot = root.InverseTransformPoint(capsule.transform.position);
                Vector3 tip = root.InverseTransformPoint(rig.Arm.TipWorld);
                highestCarriage = Mathf.Max(highestCarriage, rig.Cabin.localPosition.y - restCarriage);
                // The gripper never dips into the barrel wall: below the mouth it stays outside the shaft.
                if (tip.y < muzzle.y - .2f)
                    Assert.Greater(Vector3.Distance(shaft.ClosestPoint(rig.Arm.TipWorld), rig.Arm.TipWorld), .05f, $"Gripper outside the barrel in {step.Stage}");
                if (step.Stage != stage)
                {
                    if (step.Stage == LoaderStage.Raise) Shot(miner, "arm_greift", new Vector3(-20, rig.DeckHeight + 4, -8), bay + Vector3.up * 3);
                    if (step.Stage == LoaderStage.Hoist) Shot(miner, "arm_oben", new Vector3(-34, tip.y - 6, -30), new Vector3(-4, tip.y - 2, 0));
                    if (step.Stage == LoaderStage.Release) Shot(miner, "arm_muendung", new Vector3(-24, muzzle.y + 9, -20), muzzle + Vector3.up * 2);
                    stage = step.Stage;
                }
                if (step.Holding && capsule.gameObject.activeSelf)
                {
                    if (!wasHolding) pickJump = Vector3.Distance(foot, last);
                    held = true;
                    Assert.GreaterOrEqual(foot.y, bay.y - .05f, $"The capsule never sinks into the deck ({step.Stage})");
                    // Hanging beside the barrel it keeps clear of the wall; over the mouth it is above it.
                    Vector3 centre = capsule.transform.position + root.up * (capsule.NeckHeight * .5f);
                    if (foot.y < muzzle.y)
                        Assert.Greater(Vector3.Distance(shaft.ClosestPoint(centre), centre), capsule.Radius, $"The capsule clears the barrel in {step.Stage}");
                    Assert.Less(Vector3.Distance(tip, foot + Vector3.up * capsule.NeckHeight), .05f, "It hangs by its neck under the claw");
                    lastHeld = foot;
                }
                else if (wasHolding)
                {
                    // Let go: where it was held last is where it starts to fall.
                    dropOffAxis = new Vector2(lastHeld.x, lastHeld.z).magnitude;
                    dropFoot = lastHeld.y;
                    if (step.Falling >= 0 && capsule.gameObject.activeSelf) dropJump = Vector3.Distance(foot, lastHeld);
                    fell = true;
                }
                wasHolding = step.Holding;
                last = foot;
            }
            Assert.AreEqual(MaterialId.None, freight.Flying, "The loader is free again");
            Assert.IsTrue(held && fell, "The arm carried the capsule and let it go");
            Assert.That(pickJump, Is.InRange(0, .35f), "The claw closes where the capsule stands: it does not jump when lifted");
            Assert.Less(dropOffAxis, rig.MuzzleRadius - capsule.Radius, "Let go inside the bore");
            Assert.Greater(dropFoot, muzzle.y, "Let go above the mouth");
            if (dropJump >= 0) Assert.Less(dropJump, 1.2f, "The fall starts where the claw opened");
            Assert.Greater(highestCarriage, rig.Travel * .8f, "The carriage rode up the rail of the barrel as built");
            Assert.AreEqual(soil, freight.Chambered(MaterialId.Soil), "The container lies in the barrel");
            Assert.IsFalse(capsule.gameObject.activeSelf, "and is gone from the deck");
            yield return null;
            Assert.Less(Vector3.Distance(root.InverseTransformPoint(rig.Arm.TipWorld), restTip), .1f, "The arm is folded at the rail foot again");
            Assert.AreEqual(restCarriage, rig.Cabin.localPosition.y, .02f, "The carriage is back down");
        }

        /// <summary>
        /// Measures what the cannon costs (Docs/Reports/QA-024): main thread time and managed allocation per frame with
        /// the model hidden, at rest, while the loader works and during a shot, seen from the deck. The numbers go to the
        /// log; the test only fails when the working loader or the shot allocate every frame, which the project rules forbid.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator TheCannonCostIsMeasured()
        {
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            yield return ShippingPlayTests.StandAndLook(miner, new Vector3(-13, rig.DeckHeight, -8), elevator.transform.TransformPoint(0, rig.DeckHeight + 6, 0));
            yield return new WaitForSeconds(2);
            var results = new System.Text.StringBuilder("Cannon cost (ms main thread / bytes allocated per frame, median of 240 frames):");

            var renderers = rig.Model.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers) renderer.forceRenderingOff = true;
            yield return new WaitForSeconds(.5f);
            yield return Measure("Model hidden", results);
            foreach (var renderer in renderers) renderer.forceRenderingOff = false;
            yield return new WaitForSeconds(.5f);
            yield return Measure("At rest", results);
            long restBytes = lastBytes;

            CannonDriver.Sell(miner, MaterialId.Soil, freight.StageCapacity(MaterialId.Soil) / Unit);
            Assert.AreEqual(MaterialId.Soil, freight.Flying);
            yield return new WaitForSeconds(.5f);
            yield return Measure("Loader working", results);
            long workBytes = lastBytes;
            Assert.AreEqual(MaterialId.Soil, freight.Flying, "The measurement lies inside one trip of the loader");

            CannonDriver.Fill(freight);
            freight.Advance(60);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire());
            miner.RequestFire();
            Assert.IsTrue(freight.ShotFlying);
            yield return Measure("Shot", results);
            long shotBytes = lastBytes;
            Debug.Log(results.ToString());
            Assert.LessOrEqual(workBytes - restBytes, 64, "The working loader allocates nothing per frame");
            Assert.LessOrEqual(shotBytes - restBytes, 64, "The shot allocates nothing per frame");
        }

        private static long lastBytes;

        private static IEnumerator Measure(string name, System.Text.StringBuilder into)
        {
            const int frames = 240;
            var times = new float[frames];
            var bytes = new long[frames];
            using var time = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Internal, "Main Thread");
            using var allocated = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
            yield return null;
            yield return null;
            for (int i = 0; i < frames; i++)
            {
                yield return null;
                times[i] = time.LastValue / 1e6f;
                bytes[i] = allocated.LastValue;
            }
            System.Array.Sort(times);
            System.Array.Sort(bytes);
            lastBytes = bytes[frames / 2];
            into.Append($"\n  {name}: {times[frames / 2]:F2} ms (p95 {times[frames * 95 / 100]:F2}) / {bytes[frames / 2]} B (p95 {bytes[frames * 95 / 100]})");
        }

        [UnityTest]
        public IEnumerator HoldingTheKeyAtTheConsoleFiresTheLoadedStage()
        {
            pad = InputSystem.AddDevice<Gamepad>();
            yield return Load();
            var miner = Object.FindFirstObjectByType<EarthMining>();
            var elevator = miner.Elevator;
            var freight = elevator.Freight;
            var rig = elevator.Rig;
            var root = elevator.transform;
            Assert.NotNull(rig.FireConsole, "The cannon model has the firing console");
            Vector3 console = root.InverseTransformPoint(rig.FireConsole.position);
            Vector3 outward = new Vector3(console.x, 0, console.z).normalized;
            Vector3 stand = new Vector3(console.x, rig.DeckHeight, console.z) + outward * 1.7f;
            Vector3 look = root.TransformPoint(console + Vector3.up * 1.1f);

            // Not loaded yet: the console is there, but holding the key fires nothing.
            yield return ShippingPlayTests.StandAndLook(miner, stand, look);
            yield return TiltDownToTheConsole(miner);
            Assert.IsTrue(miner.AtConsole, "Standing at the console and looking down at it aims at it");
            Assert.AreNotEqual(FireCheck.Ready, freight.CheckFire());
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
            float until = Time.time + EarthMining.FireHoldSeconds + .4f;
            while (Time.time < until) yield return null;
            Assert.IsFalse(freight.ShotFlying, "An unfinished stage is not fired");
            Assert.AreEqual(0, miner.FireProgress, "and no bar fills");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;

            CannonDriver.Fill(freight);
            freight.Advance(60);
            Assert.AreEqual(FireCheck.Ready, freight.CheckFire(), "Both containers lie in the barrel");
            int shots = elevator.Blast.Shots;
            yield return ShippingPlayTests.StandAndLook(miner, stand, look);
            Assert.IsTrue(miner.AtConsole, "The view still rests on the console");
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.North));
            float seenProgress = 0;
            until = Time.time + EarthMining.FireHoldSeconds + 1.5f;
            while (Time.time < until && !freight.ShotFlying)
            {
                yield return null;
                seenProgress = Mathf.Max(seenProgress, miner.FireProgress);
            }
            Assert.IsTrue(freight.ShotFlying, "Holding the key at the console fires");
            Assert.Greater(seenProgress, .3f, "The hold ring filled first");
            yield return null;
            yield return null;
            Shot(miner, "schuss", new Vector3(-40, rig.Muzzle.y - 14, -46), rig.Muzzle + Vector3.up * 8);
            Assert.AreEqual(shots + 1, elevator.Blast.Shots, "Flash and smoke at the mouth");
            // Still held: one pull is one shot.
            until = Time.time + EarthFreight.FlightSeconds + 1;
            while (Time.time < until && freight.ShotFlying) yield return null;
            Assert.AreEqual(1, freight.CompletedContracts, "The stage arrived");
            Assert.AreEqual(shots + 1, elevator.Blast.Shots);
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
        }
    }
}
