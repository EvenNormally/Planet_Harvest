using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetHarvest.Editor;
using PlanetHarvest.UI;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>All device pictures are individual layers, available through the existing scene reference.</summary>
    public sealed class DeviceArtTests
    {
        private const string Icons = "Assets/_Game/ScriptableObjects/IconLibrary.asset";

        [Test]
        public void EveryDeclaredLayerHasItsSourceAndItsUncompressedDoubleResolutionSprite()
        {
            var icons = AssetDatabase.LoadAssetAtPath<IconLibrary>(Icons);
            var art = AssetDatabase.LoadAssetAtPath<DeviceArtLibrary>(DeviceGraphics.LibraryPath);
            Assert.IsNotNull(art);
            Assert.AreSame(art, icons.Devices);
            Assert.IsNull(art.Find(null));
            Assert.IsNull(art.Find("Unknown/Part"));
            var paths = new HashSet<string>();
            foreach (string line in File.ReadAllLines(DeviceGraphics.Manifest))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var cells = line.Split('\t');
                string key = cells[0];
                Assert.IsTrue(paths.Add(key), key);
                Assert.IsTrue(File.Exists("Docs/Art/Quellen/UI/" + key + ".png"), key);
                var sprite = art.Find(key);
                Assert.IsNotNull(sprite, key);
                string path = DeviceGraphics.Folder + "/" + key + ".png";
                Assert.AreEqual(path, AssetDatabase.GetAssetPath(sprite));
                Assert.AreEqual(int.Parse(cells[1]) * CasingArt.Scale, sprite.texture.width, key);
                Assert.AreEqual(int.Parse(cells[2]) * CasingArt.Scale, sprite.texture.height, key);
                var settings = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.AreEqual(TextureImporterType.Sprite, settings.textureType, key);
                Assert.AreEqual(SpriteImportMode.Single, settings.spriteImportMode, key);
                Assert.AreEqual(TextureImporterCompression.Uncompressed, settings.textureCompression, key);
                Assert.IsFalse(settings.mipmapEnabled || settings.isReadable, key);
                Assert.IsTrue(settings.alphaIsTransparency && settings.sRGBTexture, key);
            }
            CollectionAssert.IsSubsetOf(new[] { "Sortierer/Hopper", "Sortierer/Manifold", "Sortierer/Outlet" }, paths);
        }

        [TestCase(typeof(MergerPart), MergerPart.PartName + "/Glas/" + MergerPart.RowPrefix + "0", "Sortierer/Outlet", MergerPart.PartName + "/Einstellungen/" + MergerPart.RowPrefix + "0")]
        [TestCase(typeof(JunctionPart), JunctionPart.PartName + "/Glas/Mastkopf", "Knoten/LoopHead", JunctionPart.PartName + "/Glas/Warteschleife")]
        [TestCase(typeof(DockPart), DockPart.PartName + "/Glas/" + DockPart.MaterialButton + "/Filter", "Frachtdock/FilterValve", DockPart.PartName + "/" + DockPart.MaterialButton)]
        [TestCase(typeof(StoragePart), StoragePart.PartName + "/Glas/Bestand/" + StoragePart.ChooseButton + "/Behälter", "Lager/BufferCabinet", StoragePart.PartName + "/Glas/Bestand/" + StoragePart.VesselName)]
        [TestCase(typeof(FunnelFace), FunnelFace.PartName + "/Glas/" + BuildingScreen.MainButton + "/Trichter", "Trichter/Intake", FunnelFace.PartName + "/Glas/" + FunnelFace.VesselName)]
        [TestCase(typeof(TankFace), TankFace.PartName + "/Glas/Tankgehäuse", "Kugeltank/WaterSphere", TankFace.PartName + "/Glas/Stutzen")]
        [TestCase(typeof(PumpFace), PumpFace.PartName + "/Glas/" + BuildingScreen.SwitchButton + "/Motor", "Pumpen/PumpDrive", PumpFace.PartName + "/Glas/Steg/Deck")]
        [TestCase(typeof(HubFace), HubFace.PartName + "/Glas/Druckverteiler", "Pumpwerk/BoostCore", HubFace.PartName + "/Glas/Nabe")]
        [TestCase(typeof(ReceiverFace), ReceiverFace.PartName + "/Glas/" + BuildingScreen.SecondButton + "/Landespeicher", "Empfaenger/LandingStore", ReceiverFace.PartName + "/Glas/" + ReceiverFace.VesselName)]
        [TestCase(typeof(CourierScreen), CourierScreen.PartName + "/Strecke/CourierMaterial/Ladekassette", "Sender/LoadTray", CourierScreen.PartName + "/CourierReceiver")]
        [TestCase(typeof(DepotScreen), DepotScreen.PartName + "/Auftrag/Auftragsbild/Messwerk", "Depot/MeterHood", DepotScreen.PartName + "/Auftrag/" + DepotScreen.AreaRow)]
        [TestCase(typeof(RoutePart), RoutePart.PartName + "/Streckenbild/Schiene", "Strecke/RelayRail", RoutePart.PartName + "/" + RoutePart.LinkTargetButton)]
        [TestCase(typeof(CollectorPart), CollectorPart.PartName + "/Umgebung/Radar", "Sammler/ScannerDish", CollectorPart.PartName + "/" + CollectorPart.MaterialButton)]
        [TestCase(typeof(SurveyFace), SurveyFace.PartName + "/Umgebung/Radarfassung", "Vermessung/SurveyScope", SurveyFace.PartName + "/Umgebung/Radar/Strahl")]
        [TestCase(typeof(HangarFace), HangarFace.PartName + "/Auftrag/Gestein", "Hangar/RockIsland", HangarFace.PartName + "/Auftrag/Insel")]
        [TestCase(typeof(WorkshopScreen), WorkshopScreen.PartName + "/Fahrzeuge/Liste/Ausschnitt/Zeilen/Fahrzeugkarte:HoverBike/Vehicle:HoverBike/Hebebühne", "Werkstatt/ServiceLift", WorkshopScreen.PartName + "/Fahrzeuge/Liste/Ausschnitt/Zeilen/Fahrzeugkarte:HoverBike/Vehicle:HoverBike")]
        [TestCase(typeof(TeleportPanel), TeleportPanel.PartName + "/Glas/Tor", "Teleporter/TransitArch", TeleportPanel.PartName + "/Glas/Liste/Ausschnitt/Zeilen/" + TeleportPanel.RowPrefix + "0")]
        public void DeviceBuildsWithItsPaintedPartAndWithoutTheLibrary(System.Type face, string paintedPath, string image, string originalPath)
        {
            var before = GameIcons.Library;
            var root = new GameObject("Test", typeof(RectTransform));
            try
            {
                GameIcons.Library = AssetDatabase.LoadAssetAtPath<IconLibrary>(Icons);
                var part = (DevicePart)System.Activator.CreateInstance(face);
                part.Initialize(null, null, (RectTransform)root.transform, 0, 0, part.Size.x, part.Size.y);
                var painted = root.transform.Find(paintedPath);
                Assert.IsNotNull(painted, paintedPath);
                var sprite = DeviceArtLibrary.Get(image);
                Assert.IsNotNull(sprite, image);
                Assert.AreSame(sprite, painted.GetComponent<UnityEngine.UI.Image>().sprite);
                Object.DestroyImmediate(root.transform.GetChild(0).gameObject);
                GameIcons.Library = null;
                var fallback = (DevicePart)System.Activator.CreateInstance(face);
                fallback.Initialize(null, null, (RectTransform)root.transform, 0, 0, fallback.Size.x, fallback.Size.y);
                Assert.IsNotNull(root.transform.Find(originalPath), originalPath);
            }
            finally
            {
                GameIcons.Library = before;
                Object.DestroyImmediate(root);
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BuildPlanKeepsBothActionsWithAndWithoutThePaintedDesk(bool painted)
        {
            var before = GameIcons.Library;
            var root = new GameObject("Test", typeof(RectTransform));
            try
            {
                GameIcons.Library = painted ? AssetDatabase.LoadAssetAtPath<IconLibrary>(Icons) : null;
                var panel = root.AddComponent<BuildPanel>();
                panel.Initialize(null, (RectTransform)root.transform);
                var buttons = root.GetComponentsInChildren<UnityEngine.UI.Button>(true);
                var place = System.Array.Find(buttons, b => b.name == BuildPanel.PlaceName);
                var pin = System.Array.Find(buttons, b => b.name == BuildPanel.PinName);
                Assert.IsNotNull(place);
                Assert.IsNotNull(pin);
                var bed = place.transform.Find("Bautisch");
                var socket = pin.transform.Find("Fassung");
                Assert.AreEqual(painted, bed != null);
                Assert.AreEqual(painted, socket != null);
                if (painted)
                {
                    Assert.AreSame(DeviceArtLibrary.Get("Bauplan/PlanBed"), bed.GetComponent<UnityEngine.UI.Image>().sprite);
                    Assert.AreSame(DeviceArtLibrary.Get("Bauplan/QuickSocket"), socket.GetComponent<UnityEngine.UI.Image>().sprite);
                    Assert.AreSame(bed.GetComponent<UnityEngine.UI.Image>(), place.targetGraphic);
                    Assert.AreSame(socket.GetComponent<UnityEngine.UI.Image>(), pin.targetGraphic);
                }
            }
            finally
            {
                GameIcons.Library = before;
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void AnIncompleteSorterUsesTheOriginalRowsAndPipesTogether()
        {
            var before = GameIcons.Library;
            var icons = ScriptableObject.CreateInstance<IconLibrary>();
            var art = ScriptableObject.CreateInstance<DeviceArtLibrary>();
            var root = new GameObject("Test", typeof(RectTransform));
            try
            {
                var complete = AssetDatabase.LoadAssetAtPath<IconLibrary>(Icons).Devices;
                art.Assign(new[]
                {
                    new DeviceArtLibrary.Part { Path = "Sortierer/Outlet", Image = complete.Find("Sortierer/Outlet") },
                    new DeviceArtLibrary.Part { Path = "Sortierer/Hopper", Image = complete.Find("Sortierer/Hopper") }
                });
                icons.AssignDevices(art);
                GameIcons.Library = icons;
                var sorter = new SorterScreen();
                sorter.Initialize(null, null, (RectTransform)root.transform, 0, 0, sorter.Size.x, sorter.Size.y);
                Assert.IsNotNull(root.transform.Find(SorterScreen.PartName + "/Glas/Rohr"));
                for (int i = 0; i < 3; i++)
                {
                    var trigger = root.transform.Find(SorterScreen.PartName + "/Seite:Sortieren/" + SorterScreen.MaterialPrefix + i);
                    Assert.IsNotNull(trigger.GetComponent<CasingDropdown>());
                    Assert.AreSame(CasingArt.Key, trigger.GetComponent<UnityEngine.UI.Image>().sprite);
                }
            }
            finally
            {
                GameIcons.Library = before;
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(icons);
                Object.DestroyImmediate(art);
            }
        }
    }
}
