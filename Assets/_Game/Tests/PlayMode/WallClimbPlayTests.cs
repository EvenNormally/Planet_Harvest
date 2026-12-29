using System.Collections;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Characters;
using PlanetHarvest.Mining;
using PlanetHarvest.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// #570: with a full backpack and no skill the player gets out of a pit by hand (keys only), out of a straight shaft
    /// and out of a cave whose walls lean over.
    /// </summary>
    public class WallClimbPlayTests
    {
        [TearDown] public void RemoveTestDevices() => GameDriver.DisposeCurrent();

        /// <summary>A dry, fairly level place with solid ground below it, away from the base (planet-local direction).</summary>
        private static Vector3 Place(EarthMining miner)
        {
            var field = miner.Planet.Earth;
            Vector3 start = miner.Placement.ToLocal(miner.transform.position).normalized;
            Vector3 axis = Vector3.Cross(start, Mathf.Abs(start.y) < .9f ? Vector3.up : Vector3.right).normalized;
            for (float metres = 50; metres < 160; metres += 10)
            for (float turn = 0; turn < 360; turn += 20)
            {
                Vector3 side = Quaternion.AngleAxis(turn, start) * axis;
                Vector3 n = (start * field.Radius + side * metres).normalized;
                float height = field.SurfaceRadius(n);
                if (field.WaterBodyAt(n * height) >= 0) continue;
                bool good = true;
                for (int i = 0; i < 8 && good; i++)
                {
                    Vector3 off = Quaternion.AngleAxis(i * 45, n) * Vector3.Cross(n, axis).normalized * 6;
                    good = Mathf.Abs(field.SurfaceRadius((n * height + off).normalized) - height) < 1.5f;
                    for (float d = 1.5f; d < 16 && good; d += 1)
                        good = miner.Planet.Data.IsSolid(Vector3Int.FloorToInt((n * (height - d) + off) / miner.Planet.CellSize));
                }
                if (good) return n;
            }
            Assert.Fail("no place for a pit");
            return default;
        }

        /// <summary>Digs around the radial line: <paramref name="top"/> wide down to <paramref name="roof"/> metres, <paramref name="below"/> wide under it.</summary>
        private static void Dig(EarthMining miner, Vector3 n, float top, float below, float roof, float depth)
        {
            var planet = miner.Planet;
            float height = planet.Earth.SurfaceRadius(n);
            var pack = new HarvestInventory(100000 * GameDriver.Unit);
            var centre = Vector3Int.FloorToInt(n * height);
            int reach = Mathf.CeilToInt(depth + below + 2);
            using (planet.Batch())
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var cell = centre + new Vector3Int(x, y, z);
                    Vector3 p = (Vector3)cell + Vector3.one * .5f;
                    float along = Vector3.Dot(p, n), down = height - along;
                    if (down < -3 || down > depth || (p - n * along).magnitude > (down < roof ? top : below)) continue;
                    if (planet.Data.IsSolid(cell)) planet.TryMine(pack, cell, out _);
                }
        }

        private static float Depth(GameDriver game, Vector3 n) =>
            game.Miner.Planet.Earth.SurfaceRadius(n) - game.Miner.Placement.ToLocal(game.Player.transform.position).magnitude;

        /// <summary>A figure in the place of the player, as the crew sees it.</summary>
        private static CharacterAvatar Figure(GameDriver game)
        {
            var avatar = CharacterAvatar.Create("Pruef-Figur", game.Miner.Elevator.Models, CharacterProfile.Current.Look,
                new Material(Resources.Load<Shader>("FieldFinish")));
            avatar.Rig.PlantFeet(false);
            return avatar;
        }

        /// <summary>Drives the figure like <c>ExpeditionCrew.DriveFigure</c>.</summary>
        private static void Show(GameDriver game, CharacterAvatar avatar)
        {
            var player = game.Player;
            avatar.transform.SetPositionAndRotation(player.transform.position, player.transform.rotation);
            avatar.Rig.SetGrounded(player.IsGrounded || player.Climbing);
            avatar.Rig.Observe(player.transform.position, player.transform.rotation, Time.time);
            avatar.Rig.SetMode(player.Hanging ? BodyMode.Hang : player.Climbing ? BodyMode.Climb : BodyMode.Ground);
        }

        /// <summary>Evidence picture from the side, lit (a pit is dark); only while <see cref="GameDriver.EvidenceFlag"/> exists.</summary>
        private static void Picture(GameDriver game, CharacterAvatar figure, Vector3 up, string file)
        {
            if (!GameDriver.EvidenceOn) return;
            string folder = File.ReadAllText(GameDriver.EvidenceFlag).Trim();
            Directory.CreateDirectory(folder);
            var model = figure.Rig.Animator.transform;
            Vector3 middle = model.position + up * 1.2f;
            var holder = new GameObject("Pruef-Kamera");
            var target = new RenderTexture(900, 900, 24);
            try
            {
                Vector3 side = (model.right * 1.6f - model.forward * 1.3f).normalized, eye = middle + side * 2.6f;
                if (Physics.SphereCast(middle, .15f, side, out var block, 2.6f, Planets.Placement.PhysicsLayers.BodyMask)) eye = middle + side * (block.distance - .1f);
                holder.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(middle - eye, up));
                var light = holder.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 12;
                light.intensity = 6;
                var camera = holder.AddComponent<Camera>();
                camera.fieldOfView = 75;
                camera.nearClipPlane = .05f;
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                File.WriteAllBytes(Path.Combine(folder, file + ".jpg"), image.EncodeToJPG(88));
                Object.Destroy(image);
            }
            finally
            {
                RenderTexture.active = null;
                Object.DestroyImmediate(holder);
                target.Release();
            }
        }

        private static IEnumerator ClimbOut(string name, float top, float below, float roof, float depth)
        {
            using var game = new GameDriver();
            yield return game.Load();
            var miner = game.Miner;
            Assert.AreEqual(0, game.Player.ThrustLevel, "no thrusters at the start");
            Vector3 n = Place(miner);
            Vector3 up = miner.Planet.transform.TransformDirection(n);
            Quaternion facing = Quaternion.LookRotation(Vector3.ProjectOnPlane(miner.Planet.transform.forward + miner.Planet.transform.right * .3f, up).normalized, up);
            float height = miner.Planet.Earth.SurfaceRadius(n);
            miner.Place(Station.CrewLocation.Planet, miner.Planet.transform.TransformPoint(n * (height + 2)), facing);
            yield return new WaitForSeconds(2);
            Dig(miner, n, top, below, roof, depth);
            yield return new WaitForSeconds(1);
            miner.Place(Station.CrewLocation.Planet, miner.Planet.transform.TransformPoint(n * (height - depth + 2)), facing);
            yield return new WaitForSeconds(2);
            Assert.IsTrue(miner.Inventory.TryAdd(MaterialId.Soil, miner.Inventory.Free), "fills the backpack");
            float bottom = Depth(game, n);
            Assert.Greater(bottom, depth - 3, "stands in the pit");
            Assert.IsTrue(game.Player.IsGrounded);

            // Jumping alone does not help.
            yield return game.HoldFor(2, Key.Space);
            yield return new WaitForSeconds(1);
            Assert.Greater(Depth(game, n), depth - 3, "a jump does not lead out");

            game.Hold(Key.W);
            yield return new WaitForSeconds(1.5f);
            if (top == below) Assert.IsTrue(game.Player.FacesHighRock, "the key list offers climbing");
            game.Hold(Key.W, Key.Space);
            bool climbed = false;
            var figure = Figure(game);
            bool hung = false;
            float climbing = 0, hanging = 0, seen = 0, faced = 0, touched = 0;
            float highest = bottom;
            for (float end = Time.time + 25; Time.time < end && !(Depth(game, n) < 0 && game.Player.IsGrounded);)
            {
                climbed |= game.Player.Climbing;
                highest = Mathf.Min(highest, Depth(game, n));
                Show(game, figure);
                bool wall = game.Player.Climbing && !game.Player.Hanging;
                climbing = wall ? climbing + Time.deltaTime : 0;
                hanging = game.Player.Hanging ? hanging + Time.deltaTime : 0;
                if (climbing > .8f)
                {
                    // Settled on the face: the state plays, the figure looks at the rock and its hands are there.
                    var animator = figure.Rig.Animator;
                    Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("Climb") || animator.GetNextAnimatorStateInfo(0).IsName("Climb"), "climbs");
                    seen++;
                    Transform model = animator.transform;
                    // At an edge only the boots or only the hands still have rock in front of them.
                    float nearest = float.MaxValue;
                    foreach (float above in new[] { .3f, 1.1f, 1.8f })
                        if (Physics.Raycast(model.position + up * above, model.forward, out var rock, 1.2f, Planets.Placement.PhysicsLayers.BodyMask))
                            nearest = Mathf.Min(nearest, rock.distance);
                    if (nearest < 1.2f) faced++;
                    if (Mathf.Abs(nearest - RockHold.Wall) < .25f) touched++;
                    if (climbing < .8f + Time.deltaTime * 1.5f) Picture(game, figure, up, "klettern-wand-" + name);
                }
                if (hanging > .45f)
                {
                    var animator = figure.Rig.Animator;
                    Assert.IsTrue(animator.GetCurrentAnimatorStateInfo(0).IsName("ClimbHang") || animator.GetNextAnimatorStateInfo(0).IsName("ClimbHang"), "hangs");
                    hung = true;
                    if (hanging < .45f + Time.deltaTime * 1.5f) Picture(game, figure, up, "klettern-decke-" + name);
                }
                yield return null;
            }
            game.Release();
            yield return new WaitForSeconds(1);
            Assert.IsTrue(climbed, "took hold of the rock");
            Assert.Greater(seen, 10, "the figure was seen climbing");
            Assert.Greater(faced / seen, .85f, "the figure faces the rock");
            Assert.Greater(touched / seen, .7f, "its hands are at the rock");
            if (below > top) Assert.IsTrue(hung, "the figure hangs under the overhang");
            Object.Destroy(figure.gameObject);
            Assert.Less(Depth(game, n), 1.5f, $"out of the pit (highest point {highest:0.0} m deep, bottom {bottom:0.0})");
            Assert.IsTrue(game.Player.IsGrounded);
            Assert.IsFalse(game.Player.Climbing);
            Assert.Less(miner.Inventory.Free, GameDriver.Unit, "the backpack is still full");
        }

        [UnityTest] public IEnumerator Clb01_OutOfAStraightShaftWithAFullBackpack() => ClimbOut("schacht", 1.8f, 1.8f, 0, 10);

        [UnityTest] public IEnumerator Clb02_OutOfACaveUnderANarrowHole() => ClimbOut("hoehle", 1.8f, 4.5f, 4, 11);
    }
}
