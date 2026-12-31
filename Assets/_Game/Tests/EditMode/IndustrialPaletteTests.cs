using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Worn metal of the industrial equipment (ENTSCHEIDUNGEN #275–#277): the colour rules of the palette table, which
    /// models take the worn finish, and that previews, aliens, containers and status lamps keep the plain one.
    /// </summary>
    public class IndustrialPaletteTests
    {
        private static IndustrialPalette.Roles Roles => IndustrialPalette.Roles.Of(ShaderLookSettings.VariantB());

        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            return library;
        }

        private static Color Hex(string hex)
        {
            Assert.IsTrue(ColorUtility.TryParseHtmlString(hex, out var colour), hex);
            return colour;
        }

        private static float Luma(Color c) => c.r * .3f + c.g * .59f + c.b * .11f;

        [Test]
        public void GreysCreamsAndDarkBlueGreysBecomeBareMetalInTheirBrightnessOrder()
        {
            // Space elevator v5 and building kit: graphite, deep graphite, ivory, kit white, dark blue-grey.
            string[] metals = { "#2B2F35", "#41464E", "#8B8B8C", "#D9D6CF", "#E9DFCB", "#F5F5ED", "#2B3D45", "#EDCC9E" };
            foreach (var hex in metals)
                Assert.AreEqual(0, IndustrialPalette.Map(Hex(hex), Roles).a, 1e-3f, hex + " is bare metal (no paint left)");
            float deep = Luma(IndustrialPalette.Map(Hex("#2B2F35"), Roles));
            float graphite = Luma(IndustrialPalette.Map(Hex("#41464E"), Roles));
            float ivory = Luma(IndustrialPalette.Map(Hex("#E9DFCB"), Roles));
            Assert.Less(deep, graphite, "darker cast iron stays darker");
            Assert.Less(graphite, ivory, "light parts become steel, lighter than iron");
            Assert.Less(ivory, .8f, "no white paint any more: steel is a mid tone");
            var iron = IndustrialPalette.Map(Hex("#2B2F35"), Roles);
            Assert.AreEqual(Luma(Roles.Iron), Luma(iron), .06f, "dark graphite is cast iron");
        }

        [Test]
        public void StrongColoursBecomeFadedPaintThatStaysReadable()
        {
            var orange = IndustrialPalette.Map(Hex("#F2761B"), Roles);
            Assert.AreEqual(IndustrialPalette.WarnCover, orange.a, .05f, "safety orange: warning paint, half chipped");
            Assert.Greater(orange.r, orange.b + .2f, "warning paint stays warm");
            var hazard = IndustrialPalette.Map(Hex("#F7C531"), Roles);
            Assert.Greater(hazard.a, .3f);
            Assert.Greater(hazard.g, hazard.b + .2f, "hazard yellow stays yellow");
            var petrol = IndustrialPalette.Map(Hex("#1F8F93"), Roles);
            Assert.AreEqual(IndustrialPalette.PaintCover, petrol.a, .05f, "petrol: faded paint remnants");
            Assert.Greater(petrol.g, petrol.r, "petrol stays blue-green");
            // Functional colours (water blue, sorter violet, receiver green, red status) keep their hue, faded.
            var water = IndustrialPalette.Map(Hex("#2E86B8"), Roles);
            Assert.Greater(water.b, water.r + .1f, "water blue stays blue");
            var violet = IndustrialPalette.Map(Hex("#61478C"), Roles);
            Assert.Greater(violet.b, violet.g, "violet stays violet");
            var red = IndustrialPalette.Map(Hex("#CF4330"), Roles);
            Assert.Greater(red.r, red.g + .15f, "red stays red");
            Color.RGBToHSV(Hex("#2E86B8"), out _, out float sourceSaturation, out _);
            Color.RGBToHSV(water, out _, out float saturation, out _);
            Assert.Less(saturation, sourceSaturation, "faded");
            // Brightness steps inside a family survive (orange and dark orange).
            Assert.Less(Luma(IndustrialPalette.Map(Hex("#C95A12"), Roles)), Luma(orange));
        }

        [Test]
        public void EveryColourBakedIntoTheEquipmentMapsIntoRange()
        {
            int colours = 0;
            var seen = new HashSet<Color32>();
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_Game/Art/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!IndustrialPalette.IsIndustrial(model.name)) continue;
                foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!filter.sharedMesh) continue;
                    foreach (var c in filter.sharedMesh.colors32)
                    {
                        if (!seen.Add(new Color32(c.r, c.g, c.b, 255))) continue;
                        colours++;
                        var mapped = IndustrialPalette.Map(c, Roles);
                        foreach (float x in new[] { mapped.r, mapped.g, mapped.b, mapped.a })
                            Assert.IsTrue(x >= 0 && x <= 1 && !float.IsNaN(x), $"{model.name} #{c.r:X2}{c.g:X2}{c.b:X2}");
                        Assert.LessOrEqual(mapped.a, IndustrialPalette.OtherCover + 1e-4f, "paint is never complete");
                    }
                }
            }
            Assert.Greater(colours, 60, "the equipment models were found");
        }

        [Test]
        public void TableFollowsTheRulesAndIsRebuiltOnlyForNewRoleColours()
        {
            var roles = Roles;
            var table = IndustrialPalette.BuildTable(roles);
            int n = IndustrialPalette.LutSize;
            Assert.AreEqual(n * n * n, table.Length);
            foreach (var (r, g, b) in new[] { (0, 0, 0), (30, 14, 2), (7, 9, 11), (31, 31, 31), (19, 8, 24) })
            {
                var source = new Color((r + .5f) / n, (g + .5f) / n, (b + .5f) / n);
                var rule = IndustrialPalette.Map(source, roles);
                var cell = table[(b * n + g) * n + r];
                var linear = new Color(rule.r, rule.g, rule.b).linear;
                Assert.AreEqual(linear.r, cell.r, 1e-4f);
                Assert.AreEqual(linear.b, cell.b, 1e-4f);
                Assert.AreEqual(rule.a, cell.a, 1e-4f);
            }
            var lut = IndustrialPalette.Lut(roles);
            Assert.AreEqual(n, lut.width);
            Assert.AreEqual(n, lut.depth);
            Assert.AreSame(lut, IndustrialPalette.Lut(roles), "same colours: no rebuild");
            var look = ShaderLookSettings.VariantB();
            look.steelColor = new Color(.9f, .2f, .2f);
            Assert.AreSame(lut, IndustrialPalette.Lut(IndustrialPalette.Roles.Of(look)), "the one texture is refilled");
            IndustrialPalette.Lut(roles);
        }

        [Test]
        public void TheEquipmentFamiliesAreIndustrialAndNothingElse()
        {
            foreach (var model in new[] { "HandDrill", "PlasmaDrill", "Building_Workshop", "Building_Depot", "Machine_AreaSweeper", "Kit_Floor",
                         "OrbitalCannon_v1", "OrbitalCannon_v1_LOD2", "DrillRobot", "RobotBox", "HoverHauler", "DrillTank", "TractorMast", "BeamHopper",
                         "CrawlerExcavator", "TowDrone", "Workbench" })
                Assert.IsTrue(IndustrialPalette.IsIndustrial(model), model);
            foreach (var model in new[] { "AlienCrew", "AlienTool_ResonanceFork", "Container_OreHopper", "Container_GoldVault", "Rock", "TreePalm",
                         "Harbor_TowerA", "Lock_Gate", "SpaceElevator_v3", "OrbitalStation", null, "" })
                Assert.IsFalse(IndustrialPalette.IsIndustrial(model), model ?? "null");
            var library = Library();
            Assert.NotNull(library.Buildings);
            foreach (var building in library.Buildings.Models)
                if (building) Assert.IsTrue(IndustrialPalette.IsIndustrial(building.name), building.name);
            Assert.IsTrue(IndustrialPalette.IsIndustrial(library.Prefab(GameModel.SpaceElevator).name), "the elevator prefab");
        }

        [Test]
        public void SpawnGivesTheEquipmentTheSharedWornFinish()
        {
            var library = Library();
            var root = new GameObject("Abgenutzt").transform;
            var finish = new Material(Shader.Find(IndustrialPalette.PlainShaderName));
            try
            {
                var worn = IndustrialPalette.Worn;
                Assert.NotNull(worn, "Resources/FieldFinishWorn.shader");
                Assert.AreEqual(IndustrialPalette.WornShaderName, worn.shader.name);
                var spawned = new List<Transform>
                {
                    library.Spawn(GameModel.HandDrill, root, finish),
                    library.Spawn(GameModel.SpaceElevator, root, finish, true),
                    library.Spawn(GameModel.DrillRobot, root, finish),
                    library.Buildings.Spawn("Building_Workshop", root, finish, false)
                };
                int wornSlots = 0, glow = 0, lamps = 0;
                foreach (var model in spawned)
                {
                    Assert.NotNull(model);
                    foreach (var renderer in model.GetComponentsInChildren<Renderer>(true))
                        foreach (var slot in renderer.sharedMaterials)
                        {
                            if (slot == worn || slot == IndustrialPalette.WornSmall) wornSlots++;
                            else if (slot == ModelLibrary.Glow) glow++;
                            else if (slot == finish)
                            {
                                Assert.IsTrue(IndustrialPalette.KeepsPlainFinish(renderer, null) || renderer.name.StartsWith("SE_"),
                                    model.name + "/" + renderer.name + ": only lamps and the elevator's port tint keep the plain finish");
                                if (IndustrialPalette.KeepsPlainFinish(renderer, null)) lamps++;
                            }
                            else Assert.IsTrue(ModelLibrary.IsVeil(slot), model.name + "/" + renderer.name + ": " + slot.name);
                        }
                }
                Assert.Greater(wornSlots, 20);
                Assert.Greater(glow, 0, "lights keep their glow");
                Assert.Greater(lamps, 0, "the workshop's status lamp keeps the plain finish for its state colour");
                foreach (var renderer in spawned[0].GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        Assert.IsTrue(slot == IndustrialPalette.WornSmall || slot == ModelLibrary.Glow, "hand tools take the finer pattern: " + slot.name);
                Assert.AreEqual(IndustrialPalette.HandToolTile, IndustrialPalette.WornSmall.GetFloat("_WearTile"), 1e-4f);
                Assert.AreEqual(1, worn.GetFloat("_WearTile"), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
                Object.DestroyImmediate(finish);
            }
        }

        [Test]
        public void PreviewsAliensAndContainersKeepThePlainFinish()
        {
            var library = Library();
            var root = new GameObject("Vorschau").transform;
            var ghost = new Material(Shader.Find(IndustrialPalette.PlainShaderName));
            ghost.SetColor("_Tint", new Color(.4f, 1f, .8f));
            var finish = new Material(Shader.Find(IndustrialPalette.PlainShaderName));
            try
            {
                // A tinted finish (build ghost, hologram) is the caller's look: every colour slot keeps it.
                var tool = library.Spawn(GameModel.HandDrill, root, ghost);
                foreach (var renderer in tool.GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        Assert.IsTrue(slot == ghost || ModelLibrary.IsGlow(slot), slot.name);
                foreach (var model in new[] { library.Spawn(GameModel.AlienResonanceFork, root, finish), library.SpawnContainer(Mining.ContainerKind.OreHopper, root, finish) })
                {
                    Assert.NotNull(model);
                    foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                        foreach (var slot in renderer.sharedMaterials)
                            Assert.IsTrue(slot == finish || slot == ModelLibrary.Glow || ModelLibrary.IsVeil(slot), model.name + ": " + slot.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
                Object.DestroyImmediate(ghost);
                Object.DestroyImmediate(finish);
            }
        }
    }
}
