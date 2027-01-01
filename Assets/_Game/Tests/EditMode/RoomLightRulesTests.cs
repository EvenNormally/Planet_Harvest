using NUnit.Framework;
using PlanetHarvest.Art;
using PlanetHarvest.Station;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// Light of the rooms of the station (Station/RoomLightRules): it goes by place, meets half way in the tunnels, every room
    /// has its mood, and the model names the box of every room. Also the surfaces of the station (Art/StationTextures).
    /// </summary>
    public class RoomLightRulesTests
    {
        /// <summary>Rooms like those of the model: arrival in the middle, tools ahead, tunnels of 1.65 m between them.</summary>
        private static Bounds[] Rooms()
        {
            var rooms = new Bounds[RoomLightRules.RoomCount];
            rooms[(int)StationRoom.Arrival].SetMinMax(new Vector3(-2.5f, 0, -2.5f), new Vector3(2.5f, 3, 2.5f));
            rooms[(int)StationRoom.Tools].SetMinMax(new Vector3(-2.2f, 0, 4.15f), new Vector3(2.2f, 3, 18.35f));
            rooms[(int)StationRoom.Upgrades].SetMinMax(new Vector3(-15.15f, 0, -3.6f), new Vector3(-4.15f, 3.6f, 3.6f));
            rooms[(int)StationRoom.Cupola].SetMinMax(new Vector3(-2.2f, 0, -10.15f), new Vector3(2.2f, 3, -4.15f));
            rooms[(int)StationRoom.Quarters].SetMinMax(new Vector3(4.15f, 0, -2.2f), new Vector3(14.15f, 3, 2.2f));
            return rooms;
        }

        [Test]
        public void InsideARoomOnlyItsOwnLampsShine()
        {
            var rooms = Rooms();
            for (int i = 0; i < rooms.Length; i++)
            for (int other = 0; other < rooms.Length; other++)
                Assert.AreEqual(i == other ? 1 : 0, RoomLightRules.Share(rooms, (StationRoom)other, rooms[i].center), 1e-5f, (StationRoom)i + " / " + (StationRoom)other);
        }

        [Test]
        public void TwoRoomsMeetHalfWayInTheirTunnelWithoutAStep()
        {
            var rooms = Rooms();
            Assert.AreEqual(.5f, RoomLightRules.Share(rooms, StationRoom.Tools, new Vector3(0, 1.4f, 3.325f)), .01f, "middle of the tunnel");
            float last = RoomLightRules.Share(rooms, StationRoom.Tools, new Vector3(0, 1.4f, 2));
            Assert.AreEqual(0, last, 1e-5f);
            for (float z = 2; z <= 4.6f; z += .05f)
            {
                float share = RoomLightRules.Share(rooms, StationRoom.Tools, new Vector3(0, 1.4f, z));
                Assert.GreaterOrEqual(share, last - 1e-4f, "only ever more of the room ahead");
                Assert.Less(share - last, .08f, "no visible step at z " + z);
                last = share;
            }
            Assert.AreEqual(1, last, 1e-5f);
        }

        [Test]
        public void OutsideTheStationTheSunShines()
        {
            var rooms = Rooms();
            foreach (var place in new[] { new Vector3(0, 6, 0), new Vector3(0, -3, 0), new Vector3(9, 1, 9), new Vector3(0, 1, 40) })
                for (int i = 0; i < rooms.Length; i++)
                    Assert.AreEqual(0, RoomLightRules.Share(rooms, (StationRoom)i, place), place.ToString());
        }

        [Test]
        public void EveryRoomHasItsMood()
        {
            Color Light(StationRoom room) => RoomLightRules.Lamp(room, 1, 0);
            Assert.Greater(Light(StationRoom.Arrival).grayscale, Light(StationRoom.Tools).grayscale, "the aisle of the tool room is dimmer");
            Assert.Greater(RoomLightRules.Mood(StationRoom.Tools).Niche, 1, "its niches are brighter than its lamps");
            for (int i = 0; i < RoomLightRules.RoomCount; i++)
            {
                if ((StationRoom)i != StationRoom.Tools) Assert.AreEqual(0, RoomLightRules.Mood((StationRoom)i).Niche, "only the tool room has niches");
                if ((StationRoom)i != StationRoom.Cupola) Assert.Less(Light(StationRoom.Cupola).grayscale, Light((StationRoom)i).grayscale, "the cupola is the darkest room");
            }
            Color home = Light(StationRoom.Quarters), arrival = Light(StationRoom.Arrival);
            Assert.Greater(home.r / home.b, arrival.r / arrival.b * 1.2f, "the quarters are warm");
            Assert.Greater(((Color)RoomLightRules.Stage(1)).grayscale, .2f, "a cone of light over the stage");
        }

        [Test]
        public void UnveilingThePlanetDimsOnlyTheCupola()
        {
            for (int i = 0; i < RoomLightRules.RoomCount; i++)
            {
                var room = (StationRoom)i;
                Vector4 bright = RoomLightRules.Lamp(room, 1, 0), dim = RoomLightRules.Lamp(room, 1, 1);
                Vector4 soft = RoomLightRules.Fill(room, .45f, 0), softDim = RoomLightRules.Fill(room, .45f, 1);
                if (room == StationRoom.Cupola)
                {
                    Assert.Less(dim.x, bright.x * .2f, "lamps");
                    Assert.Less(softDim.x, soft.x * .2f, "fill");
                    Assert.Less(dim.w, bright.w * .2f, "lights and screens");
                    Assert.Greater(dim.x, 0, "never quite black");
                }
                else
                {
                    Assert.AreEqual(bright, dim, room.ToString());
                    Assert.AreEqual(soft, softDim, room.ToString());
                }
            }
        }

        [Test]
        public void LampsHangInsideTheirRoom()
        {
            var rooms = Rooms();
            for (int i = 0; i < rooms.Length; i++)
            {
                var room = (StationRoom)i;
                float along = RoomLightRules.Low(room, rooms[i]).w, offset = RoomLightRules.High(room, rooms[i]).w;
                float half = along > .75f ? rooms[i].extents.x : along < .25f ? rooms[i].extents.z : Mathf.Min(rooms[i].extents.x, rooms[i].extents.z);
                Assert.Greater(offset, 0, room.ToString());
                Assert.Less(offset, half, room.ToString());
                bool longZ = rooms[i].size.z > rooms[i].size.x;
                if (room != StationRoom.Arrival) Assert.AreEqual(longZ ? 1 : 0, along, room + ": the bands run down the long side");
            }
        }

        [Test]
        public void TheStationModelNamesTheBoxOfEveryRoom()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Game/Art/Models/Station/OrbitalStation.fbx");
            Assert.NotNull(asset);
            var model = Object.Instantiate(asset);
            try
            {
                var layout = StationLayout.Read(model.transform);
                Assert.NotNull(layout);
                Assert.IsTrue(layout.HasRooms, "COL_Box_<Room>_Floor and _Ceiling of all five rooms");
                foreach (var room in layout.Rooms)
                {
                    Assert.Greater(room.size.y, 2.5f, "height");
                    Assert.AreEqual(0, room.min.y, .05f, "stands on the deck");
                    Assert.Greater(Mathf.Min(room.size.x, room.size.z), 3.5f);
                }
                Assert.IsTrue(layout.Rooms[(int)StationRoom.Arrival].Contains(layout.Pad.position + Vector3.up));
                Assert.IsTrue(layout.Rooms[(int)StationRoom.Upgrades].Contains(layout.Turntable.position + Vector3.up));
                Assert.IsTrue(layout.Rooms[(int)StationRoom.Cupola].Contains(layout.Holo.position));
                Assert.IsTrue(layout.Rooms[(int)StationRoom.Quarters].Contains(layout.Status.position));
                foreach (var tool in layout.Tools) Assert.IsTrue(layout.Rooms[(int)StationRoom.Tools].Contains(tool.position));
                Assert.IsFalse(StationLayout.Fallback().HasRooms, "the stand-in keeps the light of the sun");
            }
            finally { Object.DestroyImmediate(model); }
        }

        /// <summary>The surfaces repeat without a seam, the hazard stripes are half dark, every screen shows something else.</summary>
        [Test]
        public void TheSurfacesOfTheStationTileAndStayMostlyWhite()
        {
            const int size = 128;
            var layers = new Color32[StationTextures.LayerCount][];
            for (int layer = 0; layer < layers.Length; layer++)
            {
                var texels = layers[layer] = StationTextures.Compute(layer, size);
                double lines = 0, inside = 0, seam = 0;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    Color32 c = texels[y * size + x], next = texels[y * size + (x + 1) % size];
                    lines += c.g / 255.0;
                    double step = System.Math.Abs(next.r - c.r) / 255.0;
                    if (x == size - 1) seam += step / size; else inside += step / (size * (size - 1));
                }
                lines /= size * size;
                // The others end in a joint, where the next panel may have another shade.
                if (layer == StationTextures.Fabric || layer == StationTextures.Foil || layer == StationTextures.Hazard)
                    Assert.Less(seam, inside * 3 + .06, "layer " + layer + ": no seam where it repeats");
                if (layer == StationTextures.Hazard) Assert.AreEqual(.5, lines, .08, "stripes: as much black as yellow");
                else if (layer <= StationTextures.HullPlate) Assert.Less(lines, .16, "layer " + layer + ": joints and bolts, the rest stays white");
            }
            var screens = new[] { StationTextures.Screen, StationTextures.ScreenPlan, StationTextures.ScreenCurves, StationTextures.ScreenDials };
            foreach (int screen in screens)
            {
                double light = 0;
                foreach (var c in layers[screen]) light += c.b / 255.0;
                light /= size * size;
                Assert.Greater(light, .04, "screen " + screen + " shows something");
                Assert.Less(light, .5, "screen " + screen + " is no lamp");
            }
        }
    }
}
