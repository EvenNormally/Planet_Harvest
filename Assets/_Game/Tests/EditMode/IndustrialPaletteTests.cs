using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Art;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Colour scheme „Stahlflut“ (ENTSCHEIDUNGEN #269): the hand tools are repainted per colour slot, everything else
    /// (alien tech, containers, figures, previews with their own finish) keeps its colours.
    /// </summary>
    public class IndustrialPaletteTests
    {
        private static readonly string[] Tools =
            { "HandDrill", "LaserPick", "DrillGlove", "SuctionTrunk", "PlasmaDrill", "TwinRotorDrill", "ResidueScanner" };

        private static ModelLibrary Library()
        {
            var library = AssetDatabase.LoadAssetAtPath<ModelLibrary>("Assets/_Game/ScriptableObjects/ModelLibrary.asset");
            Assert.NotNull(library);
            return library;
        }

        private static GameObject Model(string name)
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:Model", new[] { "Assets/_Game/Art/Models" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name) return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            Assert.Fail(name + ".fbx fehlt");
            return null;
        }

        [Test]
        public void TintTurnsTheBakedColourIntoThePaletteColour()
        {
            Assert.IsTrue(IndustrialPalette.TryPaint("HandDrill", "PH_orange", out var paint));
            Assert.AreEqual(IndustrialPalette.Petrol, paint.Target);
            Color source = ((Color)paint.Source).linear, target = ((Color)paint.Target).linear;
            var factor = paint.Factor;
            Assert.AreEqual(target.r, source.r * factor.x, 1e-4f);
            Assert.AreEqual(target.g, source.g * factor.y, 1e-4f);
            Assert.AreEqual(target.b, source.b * factor.z, 1e-4f);
            // The colour property is converted from sRGB on upload: the stored value must decode to the factor.
            var tint = paint.Tint;
            Assert.AreEqual(factor.x, Mathf.GammaToLinearSpace(tint.r), factor.x * 1e-3f);
            Assert.AreEqual(factor.z, Mathf.GammaToLinearSpace(tint.b), factor.z * 1e-3f);
        }

        [Test]
        public void HousingAccentsMetalAndGripsFollowTheScheme()
        {
            Assert.IsTrue(IndustrialPalette.TryPaint("HandDrill", "PH_orange_dark", out var accent));
            Assert.AreEqual(IndustrialPalette.OxideRed, accent.Target);
            Assert.IsTrue(IndustrialPalette.TryPaint("HandDrill", "PH_steel", out var metal));
            Assert.AreEqual(IndustrialPalette.Steel, metal.Target);
            Assert.IsTrue(IndustrialPalette.TryPaint("HandDrill", "PH_rubber", out var grip));
            Assert.AreEqual(IndustrialPalette.Graphite, grip.Target);
            Assert.IsTrue(IndustrialPalette.TryPaint("LaserPick", "PH_glow_linse", out var light));
            Assert.AreEqual(IndustrialPalette.IceBlue, light.Target);
        }

        [Test]
        public void OtherModelsAndFunctionalSlotsKeepTheirColours()
        {
            Assert.IsFalse(IndustrialPalette.TryPaint("AlienTool_ResonanceFork", "PH_glow_cyan", out _), "Alien-Technik");
            Assert.IsFalse(IndustrialPalette.TryPaint("AlienCrew", "PH_orange", out _), "Figuren");
            Assert.IsFalse(IndustrialPalette.TryPaint("Container_OreHopper", "PH_orange", out _), "Materialcontainer");
            Assert.IsFalse(IndustrialPalette.TryPaint("Workbench", "PH_orange", out _), "nicht im Schema");
            Assert.IsFalse(IndustrialPalette.TryPaint("HandDrill", "PH_screen", out _), "Anzeige");
            Assert.IsFalse(IndustrialPalette.TryPaint("ResidueScanner", "PH_glow_amber", out _), "Warnleuchte");
            Assert.IsFalse(IndustrialPalette.TryPaint("SuctionTrunk", "PH_glass_amber", out _), "Schauglas");
            Assert.IsFalse(IndustrialPalette.TryPaint("DrillTank", "PH_finish", out _), "gemischter Slot");
            Assert.IsFalse(IndustrialPalette.TryPaint(null, null, out _));
        }

        /// <summary>
        /// The tint only gives the palette colour when the slot really carries the source colour of the table. A new
        /// export with other colours fails here instead of silently shifting hues.
        /// </summary>
        [Test]
        public void TableSourcesMatchTheColoursBakedIntoTheToolMeshes()
        {
            foreach (var tool in Tools)
            {
                int painted = 0;
                foreach (var renderer in Model(tool).GetComponentsInChildren<Renderer>(true))
                {
                    var mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                        : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                    if (!mesh) continue;
                    var colours = mesh.colors32;
                    var slots = renderer.sharedMaterials;
                    for (int s = 0; s < mesh.subMeshCount && s < slots.Length; s++)
                    {
                        if (!slots[s] || !IndustrialPalette.TryPaint(tool, slots[s].name, out var paint)) continue;
                        painted++;
                        foreach (int index in mesh.GetTriangles(s))
                        {
                            var c = colours[index];
                            if (Mathf.Abs(c.r - paint.Source.r) > 1 || Mathf.Abs(c.g - paint.Source.g) > 1 || Mathf.Abs(c.b - paint.Source.b) > 1)
                                Assert.Fail($"{tool} {slots[s].name}: Vertexfarbe #{c.r:X2}{c.g:X2}{c.b:X2}, Tabelle #{paint.Source.r:X2}{paint.Source.g:X2}{paint.Source.b:X2}");
                        }
                    }
                }
                Assert.Greater(painted, 5, tool);
            }
        }

        [Test]
        public void SpawnRepaintsToolSlotsAndSharesTheVariants()
        {
            var library = Library();
            var root = new GameObject("Stahlflut").transform;
            var finish = new Material(Shader.Find("Planet Harvest/Field Finish"));
            try
            {
                var first = library.Spawn(GameModel.HandDrill, root, finish);
                var second = library.Spawn(GameModel.HandDrill, root, finish);
                Assert.NotNull(first);
                var source = library.Prefab(GameModel.HandDrill).GetComponentsInChildren<Renderer>();
                var a = first.GetComponentsInChildren<Renderer>();
                var b = second.GetComponentsInChildren<Renderer>();
                var variants = new HashSet<Material>();
                int repainted = 0, glow = 0;
                for (int r = 0; r < a.Length; r++)
                {
                    var names = source[r].sharedMaterials;
                    var slots = a[r].sharedMaterials;
                    CollectionAssert.AreEqual(slots, b[r].sharedMaterials, "Varianten werden geteilt");
                    for (int s = 0; s < slots.Length; s++)
                    {
                        bool known = IndustrialPalette.TryPaint("HandDrill", names[s].name, out _);
                        Assert.AreEqual(!known, slots[s] == finish || slots[s] == ModelLibrary.Glow, names[s].name);
                        if (!known) continue;
                        repainted++;
                        variants.Add(slots[s]);
                        if (ModelLibrary.IsGlow(names[s])) { glow++; Assert.IsTrue(ModelLibrary.IsGlow(slots[s]), "Leuchtslot bleibt Leuchtslot"); }
                    }
                }
                Assert.Greater(repainted, 10);
                Assert.Greater(glow, 0);
                Assert.LessOrEqual(variants.Count, 20, "eine Variante je Farbe, nicht je Bauteil");
            }
            finally
            {
                Object.DestroyImmediate(root.gameObject);
                Object.DestroyImmediate(finish);
            }
        }

        [Test]
        public void PreviewFinishAndOtherModelsStayUntouched()
        {
            var library = Library();
            var root = new GameObject("Stahlflut Vorschau").transform;
            var ghost = new Material(Shader.Find("Planet Harvest/Field Finish"));
            ghost.SetColor("_Tint", new Color(.4f, 1f, .8f));
            var finish = new Material(Shader.Find("Planet Harvest/Field Finish"));
            try
            {
                // A tinted finish (build ghost, hologram) is the caller's look: every colour slot keeps it.
                var tool = library.Spawn(GameModel.HandDrill, root, ghost);
                foreach (var renderer in tool.GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        Assert.IsTrue(slot == ghost || ModelLibrary.IsGlow(slot), slot.name);
                // Alien tools are not part of the scheme.
                var alien = library.Spawn(GameModel.AlienResonanceFork, root, finish);
                Assert.NotNull(alien);
                foreach (var renderer in alien.GetComponentsInChildren<Renderer>())
                    foreach (var slot in renderer.sharedMaterials)
                        Assert.IsTrue(slot == finish || slot == ModelLibrary.Glow, slot.name);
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
