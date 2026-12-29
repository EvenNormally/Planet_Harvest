using System;
using System.IO;
using System.Linq;
using System.Reflection;
using PlanetHarvest.Characters;
using PlanetHarvest.Core;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Vehicles;
using UnityEditor;
using UnityEngine;

namespace PlanetHarvest.Editor
{
    /// <summary>
    /// The shots of the trailer, one method each (play mode, on a session that is thrown away). Order of a session:
    /// <see cref="Protect"/> before play mode, <see cref="Start"/> in play mode, then <see cref="Run"/> with shot names; the
    /// pictures go to Builds/Trailer2/shots. Shots change the world (digging, building), so a session shoots them in the
    /// order of the film or starts again.
    /// </summary>
    public static class TrailerShots
    {
        private const string Saves = "Builds/Trailer2/saves";
        private static EarthMining M => TrailerKit.Miner;
        private static Transform El => M.Elevator.transform;
        private static Vector3 Up(Vector3 world) => TrailerKit.Up(world);
        private static Vector3 Ground(Vector3 world, float from = 30) => TrailerKit.Ground(world, from);
        private static readonly string[] Names = { "MIKA", "JONA", "LUCA", "KIM" };
        private static readonly int[] Tools = { (int)MiningTool.PlasmaDrill, (int)MiningTool.PlasmaLash, (int)MiningTool.Drill, (int)MiningTool.SingularityLauncher };

        /// <summary>A place on the ground by its bearing from the cannon (degrees from its forward) and distance (m).</summary>
        private static Vector3 Spot(float angle, float distance) =>
            TrailerKit.Ground(El.position.normalized * M.Planet.Earth.Radius + Quaternion.AngleAxis(angle, El.up) * El.forward * distance, 120);

        private static HarvestInventory Pack() => new HarvestInventory(1000000000000L);

        [MenuItem("Planet Harvest/Trailer/Sitzung schützen (vor dem Play-Modus)")]
        public static void Protect() => TrailerKit.Protect(Path.GetFullPath(Saves));

        /// <summary>In play mode: saves away from the real ones, highest detail, everything unlocked.</summary>
        public static string Start()
        {
            if (!Application.isPlaying) return "nur im Play-Modus";
            Protect();
            TrailerFilm.Begin();
            var dev = M.GetComponent<DeveloperMode>();
            dev.ApplyPreset("end");
            dev.SetEndlessPack(true);
            M.Equipment.Tools.RestoreLevels(Enumerable.Repeat(4, MiningTools.Count).ToArray());
            UnityEngine.InputSystem.InputSystem.settings.backgroundBehavior = UnityEngine.InputSystem.InputSettings.BackgroundBehavior.IgnoreFocus;
            pit = false;
            return $"bereit: {SaveSlots.Folder}, {TrailerKit.View.pixelWidth}x{TrailerKit.View.pixelHeight}";
        }

        /// <summary>Queues shots by the names of their methods; they run one after the other.</summary>
        public static string Run(params string[] names)
        {
            foreach (string name in names)
            {
                var method = typeof(TrailerShots).GetMethod(name, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (method == null || method.ReturnType != typeof(Shot)) return "unbekannt: " + name;
                TrailerFilm.Run((Shot)method.Invoke(null, null));
            }
            return "läuft: " + string.Join(", ", names);
        }

        /// <summary>
        /// A camera way through samples of a rough one: places probed on the ground kink at every triangle, the spline
        /// through a few of them does not.
        /// </summary>
        private static Func<float, Cam> Smooth(float seconds, int keys, Func<float, Cam> rough)
        {
            TrailerPath path = null;
            return t =>
            {
                if (path == null)
                {
                    path = new TrailerPath();
                    for (int i = 0; i < keys; i++)
                    {
                        float time = seconds * i / (keys - 1);
                        var cam = rough(time);
                        path.Key(time, cam.Eye, cam.Target, cam.Fov, cam.Roll);
                    }
                }
                return path.At(t);
            };
        }

        /// <summary>One picture from a place (looking for the camera of a shot); lands in shots/still_NAME.</summary>
        public static string Still(string name, Vector3 eye, Vector3 target, float fov = 58)
        {
            TrailerFilm.Run(new Shot { Name = "still_" + name, Seconds = 2f / 60, PreRoll = .3f, Camera = t => Cam.Look(eye, target, fov) });
            return name;
        }

        public static string Status() => (TrailerFilm.Busy ? "läuft " + TrailerFilm.Last : "frei") + "\n" + TrailerFilm.Log;

        // ------------------------------------------------------------------ crew

        private static CharacterAvatar[] Crew(Vector3 near, Vector3 facing, bool tags = false, bool tools = true)
        {
            var crew = new CharacterAvatar[4];
            for (int i = 0; i < 4; i++)
            {
                crew[i] = TrailerKit.Crew(i, near, facing, tools ? Tools[i] : -1);
                if (!tags) continue;
                var tag = Art.CrewNameTag.Create(crew[i].transform, 2.3f);
                tag.text = Names[i];
                tag.fontSize = 3.3f;
                tag.fontStyle = TMPro.FontStyles.Bold;
                tag.color = Color.white;
                tag.outlineWidth = .28f;
            }
            return crew;
        }

        private static void Tags(CharacterAvatar[] crew)
        {
            foreach (var member in crew)
            {
                if (!member) continue;
                var tag = member.transform.Find("Name");
                if (tag) Art.CrewNameTag.Face(tag, TrailerKit.View.transform);
            }
        }

        private static void Dismiss(CharacterAvatar[] crew)
        {
            foreach (var member in crew) if (member) UnityEngine.Object.Destroy(member.gameObject);
        }

        // ------------------------------------------------------------------ 11–15 s: four friends

        public static Shot Freunde()
        {
            CharacterAvatar[] crew = null;
            Vector3 f = El.forward, r = El.right, o = El.position + f * 62;
            const float walk = 2.4f;
            return new Shot
            {
                Name = "03_Freunde", Seconds = 4.2f, PreRoll = 1.5f,
                Setup = () =>
                {
                    TrailerKit.ClearPlants(Ground(o), 18);
                    crew = Crew(o, f, true);
                },
                Camera = Smooth(4.2f, 4, t =>
                {
                    Vector3 g = Ground(o + f * (7.5f + .9f * t) + r * (1.2f - .12f * t)), u = Up(g);
                    return Cam.Look(g + u * (.5f + .07f * t), Ground(o + f * (-3 + .9f * t)) + u * (4.9f - .12f * t), 56);
                }),
                Act = t =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        TrailerKit.Stand(crew[i], o + r * ((i - 1.5f) * 1.9f) + f * ((i == 1 || i == 2 ? 1.3f : 0) + t * walk - 6), f);
                        crew[i].Rig.SetMotionNow(walk, 0);
                        crew[i].Rig.SetUpper(UpperAction.Hold);
                    }
                    Tags(crew);
                },
                Done = () => Dismiss(crew)
            };
        }

        // ------------------------------------------------------------------ 15–24 s: hand tools, first person, friends in the picture

        /// <summary>
        /// A hand tool in first person with the HUD: the player digs into the ground ahead, two friends dig beside it and
        /// the cannon stands behind. Every take has fresh ground; the English takes show the English HUD.
        /// </summary>
        private static Shot Werkzeug(int index, MiningTool tool, BreakStyle friendStyle, float period, float hold, float sweep, bool english = false)
        {
            var crew = new CharacterAvatar[2];
            var faces = new Vector3[2];
            Vector3 target = default, along = default, side = default, u = default;
            float next = .2f;
            return new Shot
            {
                Name = "04_Werkzeug" + index + (english ? "_en" : string.Empty), Seconds = 2.6f, PreRoll = .7f, GameCamera = true, Hud = true,
                Setup = () =>
                {
                    UI.Localization.Language = english ? GameLanguage.English : GameLanguage.German;
                    Vector3 place = Spot(150, 88);
                    u = Up(place);
                    along = Quaternion.AngleAxis(-18 + index * 12, u) * TrailerKit.Flat(El.position - place, place);
                    side = Vector3.Cross(u, along);
                    // The English row stands ahead of the German one: the holes of the first lie behind its cameras.
                    Vector3 stand = Ground(place + side * (index * 13 - 20) + along * (english ? 17 : -6), 30);
                    TrailerKit.ClearPlants(stand + along * 7, 12);
                    // As far ahead as the tool reaches: the flatter the view, the more of the friends and the forest is in it.
                    float ahead = tool == MiningTool.Pick ? 4.1f : tool == MiningTool.PlasmaDrill ? 4.8f : tool == MiningTool.PlasmaLash ? 5f : 8f;
                    // The pack of the game, not the endless one of the developer: its numbers are in the picture.
                    var dev = M.GetComponent<DeveloperMode>();
                    foreach (MaterialId material in Enum.GetValues(typeof(MaterialId))) M.Inventory.TransferTo(Pack(), material);
                    dev.SetEndlessPack(false);
                    target = Ground(stand + along * ahead, 8);
                    for (int i = 0; i < 2; i++)
                    {
                        float way = i == 0 ? -1 : 1;
                        faces[i] = (along + side * way * .7f).normalized;
                        // The lash cuts a wide arc: the friends stand clear of it, or the ground goes from under their feet.
                        float aside = tool == MiningTool.PlasmaLash ? 5.2f : 2.6f;
                        crew[i] = TrailerKit.Crew((index + i + 1) % 4, stand + along * (ahead + 1.6f + .9f * i) + side * way * (aside + .5f * i), faces[i], Tools[(index + i + 1) % 4]);
                        crew[i].Rig.SetUpper(UpperAction.Drill);
                    }
                    TrailerKit.FirstPerson(stand, target, tool);
                    M.Equipment.Tools.Restore(MiningTools.AllOwned, tool);
                    M.Equipment.Tools.RestoreLevels(Enumerable.Repeat(4, MiningTools.Count).ToArray());
                    M.Equipment.Compose(false);
                    M.Equipment.Select(Mathf.Max(0, M.Equipment.IndexOf(HotbarEntry.ForTool(tool))), M.Inventory);
                },
                Act = t =>
                {
                    // The aim travels over a fixed plane: probing the ground it digs would make the view follow every lump.
                    TrailerKit.Aim(target + side * (Mathf.Sin(t * 2.4f - .6f) * sweep) + along * (Mathf.Cos(t * 1.9f) * .45f));
                    TrailerKit.Input(t > -.4f && Mathf.Repeat(t + .4f, period) < hold);
                    if (t < next) return;
                    next = t + .5f;
                    for (int i = 0; i < 2; i++)
                    {
                        Vector3 feet = crew[i].transform.position;
                        TrailerKit.Ball(feet + faces[i] * (2.1f + .3f * Mathf.Sin(t * 7 + i)) + side * (Mathf.Sin(t * 5 + i * 2) * .4f) - u * .1f, 1.15f, friendStyle, feet + u * 1.4f);
                    }
                },
                Done = () =>
                {
                    TrailerKit.Input(false);
                    Dismiss(crew);
                    UI.Localization.Language = GameLanguage.German;
                    M.GetComponent<DeveloperMode>().SetEndlessPack(true);
                }
            };
        }

        public static Shot Werkzeug0() => Werkzeug(0, MiningTool.Pick, BreakStyle.Plasma, .34f, .17f, .6f);
        public static Shot Werkzeug1() => Werkzeug(1, MiningTool.PlasmaDrill, BreakStyle.Shards, .9f, .6f, 1.4f);
        public static Shot Werkzeug2() => Werkzeug(2, MiningTool.PlasmaLash, BreakStyle.Resonance, .8f, .55f, 2.7f);
        public static Shot Werkzeug3() => Werkzeug(3, MiningTool.PhaseSplitter, BreakStyle.Slabs, .5f, .2f, 1.3f);
        public static Shot Werkzeug0En() => Werkzeug(0, MiningTool.Pick, BreakStyle.Plasma, .34f, .17f, .6f, true);
        public static Shot Werkzeug1En() => Werkzeug(1, MiningTool.PlasmaDrill, BreakStyle.Shards, .9f, .6f, 1.4f, true);
        public static Shot Werkzeug2En() => Werkzeug(2, MiningTool.PlasmaLash, BreakStyle.Resonance, .8f, .55f, 2.7f, true);
        public static Shot Werkzeug3En() => Werkzeug(3, MiningTool.PhaseSplitter, BreakStyle.Slabs, .5f, .2f, 1.3f, true);

        // ------------------------------------------------------------------ dynamite: the crew runs, the ground goes up behind them

        public static Shot Dynamit()
        {
            CharacterAvatar[] crew = null;
            Vector3 s = default, d = default, r = default, u = default;
            int thrown = 0;
            const float run = 4.6f;
            float[] across = { -8, 7, -1, 12, -13, 3 }, behind = { 9, 11, 13, 10, 12, 15 };
            return new Shot
            {
                Name = "05_Dynamit", Seconds = 4.4f, PreRoll = 1.8f,
                Setup = () =>
                {
                    s = Spot(20, 105);
                    u = Up(s);
                    d = TrailerKit.Flat(s - El.position, s);
                    r = Vector3.Cross(u, d);
                    TrailerKit.ClearPlants(s + d * 12, 46);
                    crew = Crew(s, d);
                },
                Camera = Smooth(4.4f, 5, t =>
                {
                    Vector3 g = Ground(s + d * (9.5f + run * .86f * t) + r * .6f, 15);
                    return Cam.Look(g + u * (3.1f + .1f * t), s + d * (run * .84f * t) + u * 1.5f, 58);
                }),
                Act = t =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        TrailerKit.Stand(crew[i], s + r * ((i - 1.5f) * 2.1f) + d * ((i == 1 || i == 2 ? 1.2f : 0) + t * run), d);
                        crew[i].Rig.SetMotionNow(run, 0);
                        crew[i].Rig.SetUpper(UpperAction.Hold);
                    }
                    // The fuse burns three seconds: thrown in the pre-roll, they go off one after the other from 1.5 s on.
                    while (thrown < 6 && t > -1.5f + thrown * .32f)
                    {
                        // Each one goes off a few steps behind the runners, wherever they are by then.
                        float goesOff = 1.5f + thrown * .32f;
                        DynamiteCharge.Launch(M, s + r * across[thrown] + u * 5 + d * (run * goesOff - behind[thrown]), u * -3f, 7.5f, Pack());
                        thrown++;
                    }
                },
                Done = () => Dismiss(crew)
            };
        }

        // ------------------------------------------------------------------ 24–29 s: a singularity takes a piece of forest

        public static Shot Singular()
        {
            CharacterAvatar[] crew = null;
            Vector3 s = default, d = default, r = default, u = default;
            bool thrown = false, cheered = false;
            SingularityCharge charge = null;
            Renderer disc = null;
            float gone = -1;
            bool cleared = false;
            Vector3 centre = default;
            return new Shot
            {
                Name = "06_Singular", Seconds = 5f, PreRoll = .6f,
                Setup = () =>
                {
                    s = Spot(210, 150);
                    u = Up(s);
                    d = TrailerKit.Flat(El.position - s, s);
                    r = Vector3.Cross(u, d);
                    // The rim of what the charge takes ends seven metres before their feet.
                    crew = Crew(s - d * 27, d);
                    for (int i = 0; i < 4; i++) TrailerKit.Stand(crew[i], s - d * (27f + (i % 2) * 1.3f) + r * (i * 1.6f - 3.2f), d);
                    TrailerKit.ClearPlants(Ground(s - d * 31), 12);
                },
                // Over the shoulders of the crew: they stand small before what the charge takes.
                Camera = Smooth(5f, 3, t => Cam.Look(Ground(s - d * (34.5f - .3f * t) + r * (3.2f + .2f * t)) + u * (4.6f + .15f * t), s - d * 6 + r * 1.5f + u * 1.5f, 62)),
                Act = t =>
                {
                    if (t > .15f && !thrown)
                    {
                        thrown = true;
                        charge = SingularityCharge.Launch(M, s + u * 14 + d * 2, u * -6f, 22, Pack());
                        disc = ((Transform)TrailerKit.Get(charge, "ring")).GetComponent<Renderer>();
                    }
                    if (gone < 0 && charge && charge.Imploded)
                    {
                        gone = t;
                        centre = charge.transform.position;
                    }
                    // The game shows the hole a third of a second after the implosion and takes the forest in the same picture.
                    // Whatever it leaves standing over the hole (a mushroom rooted on the rim) goes then as well.
                    if (gone >= 0 && !cleared && t >= gone + 20f / 60 - 1e-3f)
                    {
                        cleared = true;
                        TrailerKit.ClearPlants(centre, 25);
                        Props(centre, 25);
                    }
                    // The disc of the flash is white to its last picture and then gone at once: here it flashes over the new hole
                    // for a tenth of a second.
                    if (gone >= 0 && t > gone + 26f / 60 && disc) disc.enabled = false;
                    if (!cheered && charge == null && thrown || !cheered && charge && charge.Imploded)
                    {
                        cheered = true;
                        foreach (var member in crew) member.Rig.SetCheer(true);
                    }
                },
                Done = () =>
                {
                    // The charge comes out of a pool: the next one shows its disc again.
                    if (disc) disc.enabled = true;
                    Dismiss(crew);
                }
            };
        }

        // ------------------------------------------------------------------ 29–42 s: machines

        /// <summary>A point that follows a moving thing softly (two low-passes in a row: no kink in place or speed).</summary>
        private sealed class Follow
        {
            private Vector3 first, second;
            private bool set;
            public Vector3 Point => second;

            public void Step(Vector3 target, float seconds = .45f)
            {
                if (!set) { first = second = target; set = true; return; }
                float k = 1 - Mathf.Exp(-Time.deltaTime / Mathf.Max(.01f, seconds * .5f));
                first = Vector3.Lerp(first, target, k);
                second = Vector3.Lerp(second, first, k);
            }
        }

        private static Shot Maschine(string name, VehicleKind kind, float seconds, float angle, float distance, float clear,
            Func<float, float> lift, Func<float, Vector3> from, float lookUp, float fov, bool watchers = false, float chase = 1, float lookAhead = 0, float pan = -1,
            int route = 0)
        {
            Transform body = null;
            Vector3 s = default, d = default, r = default, u = default;
            var follow = new Follow();
            CharacterAvatar[] crew = null;
            return new Shot
            {
                Name = name, Seconds = seconds, PreRoll = 1f, Reach = 240,
                Setup = () =>
                {
                    s = Spot(angle, distance);
                    u = Up(s);
                    d = TrailerKit.Flat(Vector3.Cross(u, s - El.position), s);
                    r = Vector3.Cross(u, d);
                    TrailerKit.ClearPlants(s + d * 12, clear);
                    for (int i = 1; i <= route; i++) TrailerKit.ClearPlants(Ground(s + d * (12 + i * 22), 60), clear);
                    Vector3 first = from(0);
                    if (chase < 1) TrailerKit.ClearPlants(Ground(s + d * first.x + r * first.y), 13);
                    body = TrailerKit.Ride(kind, s, d);
                    follow.Step(body.position);
                    if (!watchers) return;
                    Vector3 stand = s + d * 24 + r * 23;
                    TrailerKit.ClearPlants(Ground(stand), 9);
                    crew = Crew(stand, -r);
                    for (int i = 0; i < 4; i++) TrailerKit.Stand(crew[i], stand + d * (i * 1.7f - 2.5f) - r * (i % 2) * 1.2f, s + d * 20 - stand);
                },
                // (along, sideways, up) from the machine: with chase 1 the camera travels with it, with 0 it stands where
                // the machine started and only what it looks at follows by that share.
                Camera = t =>
                {
                    Vector3 offset = from(t), at = Vector3.Lerp(s, follow.Point, chase);
                    Vector3 look = chase >= 1 ? at : Vector3.Lerp(s + d * lookAhead, follow.Point, pan >= 0 ? pan : chase);
                    return Cam.Look(at + d * offset.x + r * offset.y + u * offset.z, look + u * lookUp, fov);
                },
                Act = t =>
                {
                    TrailerKit.Drive(kind, 0, 1, lift(t), true);
                    follow.Step(body.position);
                    if (crew != null && t > seconds * .55f) foreach (var member in crew) member.Rig.SetCheer(true);
                },
                Done = () =>
                {
                    M.Vehicles.Dismount(1, body.position, body.rotation);
                    if (crew != null) Dismiss(crew);
                }
            };
        }

        // The drill comes past a standing camera that pans with it, then dives; following it would take the camera under the ground.
        public static Shot Bohrer() => Maschine("08_Bohrer", VehicleKind.GiantDrill, 4.5f, 265, 120, 45, t => t < 2.3f ? 0 : -1,
            t => new Vector3(17 - .3f * t, 9.5f - .3f * t, 2.6f + .25f * t), 2.4f, 58, false, 0, 3, .85f);

        public static Shot Krabbe() => Maschine("09_Krabbe", VehicleKind.CrystalCrawler, 4.5f, 180, 165, 16, t => 0,
            t => new Vector3(11, 14 - 1.1f * t, 4 + .3f * t), 1.5f, 58);

        // A crane above the canopy: the camera of the first take flew through the mushrooms.
        public static Shot Leviathan() => Maschine("10_Leviathan", VehicleKind.Leviathan, 5.5f, 120, 185, 34,
            t => t < 1.6f ? -1 : t < 3 ? 0 : 1, t => new Vector3(26 + .8f * t, 47 - 1.2f * t, 21 + .5f * t), 4, 56, false, .001f, 24, -1, 3);

        // ------------------------------------------------------------------ the great pit: bucket wheel, giants, beam chains

        private static bool pit;
        public static Vector3 PitAt;
        public static Quaternion PitFrame;
        public static string PitNotes = string.Empty;

        /// <summary>The pit of the showcase with the whole industry at work (once per session).</summary>
        public static void Pit()
        {
            if (pit) return;
            pit = true;
            const BindingFlags any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            ShowcaseScenario.TryPitFrame(M, out PitAt, out PitFrame);
            TrailerKit.ClearPlants(PitAt, 95);
            PitNotes = ShowcaseScenario.Prepare(M);
            var type = typeof(ShowcaseScenario).Assembly.GetType("PlanetHarvest.Core.IndustryScenario");
            object industry = Activator.CreateInstance(type, any, null, new object[] { M }, null);
            type.GetField("origin", any).SetValue(industry, PitAt);
            type.GetField("frame", any).SetValue(industry, PitFrame);
            type.GetField("reference", any).SetValue(industry, PitAt.magnitude);
            foreach (string step in new[] { "Campaign", "Licences", "PlaceBuildings", "PlaceGiants", "PitChains", "BaseChains", "PlaceSorter", "BaseRobots", "StartRobots" })
            {
                try { type.GetMethod(step, any).Invoke(industry, null); }
                catch (Exception e) { PitNotes += " " + step + ": " + (e.InnerException ?? e).Message; }
            }
            PitNotes += $" Riesen {M.Fleet.Count}, Feinroboter {M.Precision.Count}, Masten {M.Beams.TotalMasts}";
            M.Vehicles.GetType().GetMethod("SetLevel", any).Invoke(M.Vehicles, new object[] { VehicleKind.BucketWheel, VehicleBay.MaxLevelOf(VehicleKind.BucketWheel) });
        }

        /// <summary>A point in the frame of the pit: x and z across, y up from the old surface.</summary>
        public static Vector3 InPit(float x, float y, float z) => PitAt + PitFrame * new Vector3(x, y, z);

        public static Shot Bagger()
        {
            Transform body = null;
            Vector3 at = default, f = default, r = default, u = default;
            return new Shot
            {
                Name = "07_Bagger", Seconds = 4.5f, PreRoll = 3f, Reach = 260,
                Setup = () =>
                {
                    Pit();
                    body = M.Vehicles.Body(VehicleKind.BucketWheel);
                    at = body.position;
                    f = body.forward;
                    r = body.right;
                    u = Up(at);
                    M.Vehicles.TryMount(VehicleKind.BucketWheel, 1, at);
                },
                // From the floor of the pit (sand, no grass before the lens): the wheel stands against the sky while it eats the bench.
                Camera = t => Cam.Look(at - f * (15 - 2.2f * t) + r * (25 - 1.2f * t) + u * (2.2f + .45f * t), at + f * (9 + .3f * t) + u * 6.5f, 60),
                Act = t => TrailerKit.Drive(VehicleKind.BucketWheel, 0, Mathf.Repeat(t + 3, 2f) < .7f ? 1 : 0, 0, true),
                Done = () => M.Vehicles.Dismount(1, body.position, body.rotation)
            };
        }

        // ------------------------------------------------------------------ 47–58 s: everything runs by itself

        public static Shot Grube()
        {
            Transform wheel = null;
            CharacterAvatar[] crew = null;
            bool waved = false;
            var path = new TrailerPath();
            return new Shot
            {
                Name = "12_Grube", Seconds = 9f, PreRoll = 2f, WarmUp = 25, Reach = 330,
                Setup = () =>
                {
                    Pit();
                    wheel = M.Vehicles.Body(VehicleKind.BucketWheel);
                    M.Vehicles.TryMount(VehicleKind.BucketWheel, 1, wheel.position);
                    // A crane: from the feet of a giant up and back until the whole pit and the cannon behind it are in the picture.
                    // The second key stays inside the basin until it is above the bench: the first take went through its wall.
                    path.Key(0, InPit(58, -19.3f, 6), InPit(45, -16, 26), 60)
                        .Key(2.8f, InPit(52, -9, -19), InPit(36, -17, 20), 60)
                        .Key(6f, InPit(33, -2, -58), InPit(12, -17, 28), 59)
                        .Key(9f, InPit(-10, 6, -84), InPit(0, -15, 44), 58);
                    Vector3 stand = InPit(51, -15, 15), facing = InPit(58, -19, 6) - stand;
                    crew = Crew(stand, facing);
                    for (int i = 0; i < 4; i++) TrailerKit.Stand(crew[i], InPit(51 + i * 1.6f, -15, 15 - i * 1.1f), facing);
                },
                Camera = t => path.At(t),
                Act = t =>
                {
                    TrailerKit.Drive(VehicleKind.BucketWheel, 0, Mathf.Repeat(t + 40, 2f) < .7f ? 1 : 0, 0, true);
                    if (t > .4f && !waved)
                    {
                        waved = true;
                        foreach (var member in crew) member.Rig.Play(Gesture.Wave);
                    }
                },
                Done = () =>
                {
                    M.Vehicles.Dismount(1, wheel.position, wheel.rotation);
                    Dismiss(crew);
                }
            };
        }

        /// <summary>Along the chain of tractor beams that carries the parcels from the pit to the cannon.</summary>
        private static Shot Chain(string name, float x0, float z0, float h0, float x1, float z1, float h1, float tx, float tz, float th)
        {
            Func<float, float, float, Vector3> over = (x, z, high) =>
            {
                Vector3 g = Ground(InPit(x, 30, z), 120);
                return g + Up(g) * high;
            };
            return new Shot
            {
                Name = name, Seconds = 4.5f, PreRoll = 1f, WarmUp = 25, Reach = 300,
                Setup = Pit,
                Camera = Smooth(4.5f, 3, t =>
                {
                    float k = t / 4.5f;
                    return Cam.Look(over(Mathf.Lerp(x0, x1, k), Mathf.Lerp(z0, z1, k), Mathf.Lerp(h0, h1, k)), over(tx, tz, th + 5 * k), 60);
                })
            };
        }

        // A crane over the chain: a low flight along it went through a wall and a tree.
        public static Shot Kette2() => Chain("11_Kette2", 16, 78, 16, 15, 106, 11, 4, 152, 12);

        // ------------------------------------------------------------------ 74–84 s: load, fire

        private static Logistics.ShotProfile Grade5 => Logistics.ShotProfile.OfGrade(Logistics.ShotKind.Solid, 5);
        private const float CannonBearing = 300;

        /// <summary>The cannon charges: up along the barrel while the lights run to the muzzle.</summary>
        public static Shot Laden()
        {
            Vector3 b = default, d = default, r = default, u = default;
            const float first = 3.2f;
            return new Shot
            {
                Name = "13_Laden", Seconds = 5.2f, PreRoll = 1f, Reach = 240,
                Setup = () =>
                {
                    b = El.position;
                    u = El.up;
                    d = Quaternion.AngleAxis(CannonBearing, u) * El.forward;
                    r = Vector3.Cross(u, d);
                },
                Camera = t => Cam.Look(b + d * (40 - 2.2f * t) + r * (15 - 1.3f * t) + u * (3 + .5f * t), b + u * (22 + 7.5f * t), 62),
                Act = t => M.Elevator.DriveShot(Grade5, Mathf.Max(0, first + t)),
                Done = () => M.Elevator.DriveShot(Grade5, -1)
            };
        }

        /// <summary>The shot, seen from behind the crew; they cheer when it is away.</summary>
        public static Shot Schuss()
        {
            CharacterAvatar[] crew = null;
            Vector3 b = default, d = default, r = default, u = default;
            bool cheered = false;
            const float first = 8.1f;
            return new Shot
            {
                Name = "14_Schuss", Seconds = 5.5f, PreRoll = 1.2f, Reach = 260,
                Setup = () =>
                {
                    b = El.position;
                    u = El.up;
                    d = Quaternion.AngleAxis(CannonBearing, u) * El.forward;
                    r = Vector3.Cross(u, d);
                    TrailerKit.ClearPlants(Ground(b + d * 80), 16);
                    crew = Crew(b + d * 74, -d);
                    for (int i = 0; i < 4; i++) TrailerKit.Stand(crew[i], b + d * (74 + (i % 2) * 1.5f) + r * (i * 1.9f - 3.6f), -d);
                },
                Camera = Smooth(5.5f, 3, t => Cam.Look(Ground(b + d * (81.5f + .5f * t) - r * 1.2f, 20) + u * (1.9f + .12f * t), b + u * (30 + 2.2f * t), 72 + .5f * t)),
                Act = t =>
                {
                    M.Elevator.DriveShot(Grade5, Mathf.Max(0, first + t));
                    if (cheered || first + t < 9.9f) return;
                    cheered = true;
                    foreach (var member in crew) member.Rig.SetCheer(true);
                },
                Done = () =>
                {
                    M.Elevator.DriveShot(Grade5, -1);
                    Dismiss(crew);
                }
            };
        }

        // ------------------------------------------------------------------ 65–74 s: from the first hole to the core

        public static TrailerKit.Hole Crater;

        /// <summary>The crater grows round the cannon, which follows down its shaft. Changes the whole landing ground: last shot on the ground.</summary>
        public static Shot Krater()
        {
            Vector3 b = default, u = default;
            const float seconds = 6.5f;
            return new Shot
            {
                Name = "15_Krater", Seconds = seconds, PreRoll = .5f, Reach = 330,
                Setup = () =>
                {
                    b = El.position;
                    u = El.up;
                    TrailerKit.ClearPlants(b, 130);
                    // Parked vehicles would slide into the hole.
                    foreach (VehicleKind kind in Enum.GetValues(typeof(VehicleKind))) TrailerKit.Call(M.Vehicles, "SetOwned", kind, false);
                    Crater = new TrailerKit.Hole(b, 112, 64, 8, 1.05f, 5);
                },
                Camera = t =>
                {
                    float a = (200 + 8 * t) * Mathf.Deg2Rad;
                    Vector3 dir = El.forward * Mathf.Cos(a) + El.right * Mathf.Sin(a);
                    return Cam.Look(b + dir * (132 + 3.5f * t) + u * (60 + 8 * t), b - u * (4 + 4.5f * t) + dir * 8, 60);
                },
                // Every picture a little: digging in steps of several pictures would show as a stutter of the rim.
                Act = t => Crater.Advance(Mathf.Pow(Mathf.Clamp01((t - .2f) / (seconds - .5f)), 1.7f), false)
            };
        }

        // ------------------------------------------------------------------ 42–47 s: a race

        /// <summary>A line over the ground as a spline through probed places (probing every picture would kink).</summary>
        /// <summary>Hides the props of the decoration (rocks, crystals) round a point; returns how many.</summary>
        private static int Props(Vector3 world, float radius)
        {
            var land = TrailerDetail.Landscape;
            if (!land || !land.Decoration) return 0;
            int hidden = 0;
            foreach (Transform sector in (System.Collections.IEnumerable)TrailerKit.Get(land.Decoration, "sectorList"))
                for (int c = 0; c < sector.childCount; c++)
                {
                    var prop = sector.GetChild(c).gameObject;
                    if (!prop.activeSelf || (prop.transform.position - world).sqrMagnitude > radius * radius) continue;
                    prop.SetActive(false);
                    hidden++;
                }
            return hidden;
        }

        /// <summary>Everything that stands in a crater leaves with its ground: decoration, towns and ruins, finds of the sea floor.</summary>
        private static int Things(Vector3 world, float radius)
        {
            int hidden = Props(world, radius);
            var land = TrailerDetail.Landscape;
            if (!land) return hidden;
            if (land.Settlements)
                foreach (Transform building in (Transform[])TrailerKit.Get(land.Settlements, "instances"))
                    if (building && building.gameObject.activeSelf && (building.position - world).sqrMagnitude < radius * radius)
                    {
                        building.gameObject.SetActive(false);
                        hidden++;
                    }
            if (land.Finds)
                foreach (var find in (Array)TrailerKit.Get(land.Finds, "instances"))
                {
                    var thing = find as Component;
                    if (!thing || !thing.gameObject.activeSelf || (thing.transform.position - world).sqrMagnitude > radius * radius) continue;
                    thing.gameObject.SetActive(false);
                    hidden++;
                }
            return hidden;
        }

        private static Func<float, Vector3> Lane(Vector3 from, Vector3 along, Vector3 side, float sideways, float length, float high)
        {
            var path = new TrailerPath();
            const int keys = 9;
            for (int i = 0; i < keys; i++)
            {
                float way = length * i / (keys - 1);
                Vector3 g = Ground(from + along * way + side * sideways, 60);
                path.Key(way, g + Up(g) * high, g + along, 60);
            }
            return way => path.At(Mathf.Clamp(way, 0, length)).Eye;
        }

        /// <summary>Three hover vehicles race over the crystal steppe, the fourth friend rides along on the hauler. Before the crab: it digs there.</summary>
        public static Shot Rennen()
        {
            const float seconds = 4.3f, speed = 15.5f, length = 92;
            VehicleKind[] kinds = { VehicleKind.HoverBike, VehicleKind.HoverHauler, VehicleKind.DriftCollector };
            float[] side = { -5.5f, 0, 6 }, lead = { -7, 0, 4.5f }, gain = { 3.2f, 0, -1.4f }, seat = { 1.15f, .85f, 1.05f };
            var lanes = new Func<float, Vector3>[3];
            Func<float, Vector3> middle = null;
            CharacterAvatar[] crew = null;
            Vector3 a = default, d = default, r = default;
            bool swept = false;
            Action<float> place = t =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float way = 12 + lead[i] + (speed + gain[i]) * t;
                    Vector3 at = lanes[i](way), ahead = lanes[i](way + 1.5f), u = Up(at);
                    float sway = Mathf.Sin(t * 1.7f + i * 2.1f);
                    var turn = Quaternion.LookRotation(TrailerKit.Flat(ahead - at, at), u) * Quaternion.Euler(-2.5f, 0, sway * 5);
                    at += Vector3.Cross(u, ahead - at).normalized * (sway * .7f) + u * (.08f * Mathf.Sin(t * 3.1f + i));
                    TrailerKit.Call(M.Vehicles, "SetPose", kinds[i], at, turn);
                    M.Vehicles.Body(kinds[i]).SetPositionAndRotation(at, turn);
                    crew[i].transform.SetPositionAndRotation(at + turn * Vector3.up * seat[i], turn);
                    // The fourth stands on the bed of the hauler.
                    if (i == 1) crew[3].transform.SetPositionAndRotation(at + turn * new Vector3(.7f, 1.4f, -1.9f), turn);
                }
            };
            return new Shot
            {
                Name = "11a_Rennen", Seconds = seconds, PreRoll = 1f, Reach = 260,
                Setup = () =>
                {
                    a = Spot(172, 116);
                    d = TrailerKit.Flat(Spot(188, 200) - a, a);
                    r = Vector3.Cross(Up(a), d);
                    for (float way = 0; way <= length; way += 9) TrailerKit.ClearPlants(Ground(a + d * way, 60), 13);
                    for (int i = 0; i < 3; i++)
                    {
                        lanes[i] = Lane(a, d, r, side[i], length, .55f);
                        TrailerKit.Call(M.Vehicles, "SetOwned", kinds[i], true);
                    }
                    middle = Lane(a, d, r, 0, length, 0);
                    // Empty hands: a tool in the fist of a driver sticks through the windscreen.
                    crew = Crew(a, d, false, false);
                    foreach (var member in crew) member.Rig.SetMode(BodyMode.Ride);
                    place(0);
                },
                // Ahead of the field and to the side, travelling with it and falling back a little: they come past.
                Camera = t =>
                {
                    float way = 12 + speed * t;
                    Vector3 at = middle(way + 12.5f - 1.7f * t), u = Up(at);
                    return Cam.Look(at + r * (7f - .5f * t) + u * (1.3f + .2f * t), middle(way + 1) + u * 1.8f, 62);
                },
                Act = t =>
                {
                    // Once the ground of the take is loaded: rocks and crystals of the decoration leave the lanes.
                    if (!swept)
                    {
                        swept = true;
                        for (float way = -10; way <= length + 30; way += 6) Props(Ground(a + d * way + r * 1.5f, 60), 11.5f);
                    }
                    place(Mathf.Max(0, t));
                    if (t > 1.4f) crew[3].Rig.SetCheer(true);
                },
                Done = () =>
                {
                    Dismiss(crew);
                    foreach (var kind in kinds) TrailerKit.Call(M.Vehicles, "SetOwned", kind, false);
                }
            };
        }

        // ------------------------------------------------------------------ 58–65 s: what lies beneath

        private static bool Ribs(out Vector3 at, out Vector3 along, out Vector3 side, out int body)
        {
            at = along = side = default;
            body = -1;
            foreach (var place in Planets.SeabedFinds.Choose(M.Planet.Earth, Planets.OreDistribution.ScatterKey(M.Planet.WorldKey)))
            {
                if (place.Model != "Sea_LeviathanRibs") continue;
                at = place.Position;
                along = place.Rotation * Vector3.forward;
                side = place.Rotation * Vector3.right;
                body = place.Body;
                return true;
            }
            return false;
        }

        /// <summary>The sea is pumped dry and the ribs of a leviathan come out of the water.</summary>
        public static Shot Meer()
        {
            Vector3 p = default, f = default, r = default, u = default;
            int body = -1;
            const float seconds = 5f;
            return new Shot
            {
                Name = "16_Meer", Seconds = seconds, PreRoll = 1f, Reach = 300,
                Setup = () =>
                {
                    Ribs(out p, out f, out r, out body);
                    u = p.normalized;
                    M.Water.DeveloperSetFill(body, 1);
                },
                Camera = t => Cam.Look(u * (349.5f - .5f * t) + f * (-47 + 1.6f * t) + r * (-12 - .4f * t), p + u * (11 - .5f * t), 60),
                Act = t => M.Water.DeveloperSetFill(body, 1 - TrailerKit.Ease(Mathf.Clamp01((t + .3f) / (seconds - .9f))))
            };
        }

        /// <summary>The crew walks over the dry sea floor along the skeleton.</summary>
        public static Shot Grund()
        {
            CharacterAvatar[] crew = null;
            Vector3 p = default, f = default, r = default;
            int body = -1;
            const float walk = 2.3f;
            Func<float, float, float, Vector3> on = (along, sideways, high) =>
            {
                Vector3 g = Ground(p + f * along + r * sideways, 40);
                return g + Up(g) * high;
            };
            return new Shot
            {
                Name = "17_Grund", Seconds = 4f, PreRoll = 1.2f, Reach = 300,
                Setup = () =>
                {
                    Ribs(out p, out f, out r, out body);
                    M.Water.DeveloperSetFill(body, 0);
                    crew = Crew(on(4, 8, 0), f);
                },
                Camera = Smooth(4f, 3, t => Cam.Look(on(13 - .5f * t, 16 - .3f * t, 1.1f + .08f * t), on(-5, 4, 3.9f), 60)),
                Act = t =>
                {
                    // By the picture, not by the skeleton: they come in from the right, ten metres before the camera, towards the skull.
                    Vector3 eye = on(13, 16, 0), ahead = TrailerKit.Flat(on(-5, 4, 0) - eye, eye), right = Vector3.Cross(Up(eye), ahead);
                    for (int i = 0; i < 4; i++)
                    {
                        TrailerKit.Stand(crew[i], eye + ahead * (9.5f + (i % 2) * 1.4f) + right * (7.5f - walk * t - i * 1.5f), -right);
                        crew[i].Rig.SetMotionNow(walk, 0);
                        crew[i].Rig.SetUpper(UpperAction.Hold);
                    }
                },
                Done = () => Dismiss(crew)
            };
        }

        // ------------------------------------------------------------------ from outside: the stand-in planet

        private static Vector3 SpaceSun => (El.up * .5f + El.right * .8f + El.forward * .3f).normalized;

        /// <summary>Shows the stand-in planet with every plant on it; the ground of the game is gone until the next ground shot loads it.</summary>
        private const float AirDensity = .35f;
        private static readonly Color AirColour = new Color(.52f, .6f, 1f);

        private static void Outside()
        {
            TrailerPlanet.Show(true);
            TrailerPlanet.Air(AirDensity, AirColour);
            // No cloud on the barrel of the cannon.
            TrailerPlanet.CutClouds(El.position, 9);
            TrailerDetail.BloomLimit(1.5f);
            TrailerDetail.Flora(6000, 6000, 6000);
            TrailerDetail.FloraLevel(0);
            foreach (VehicleKind kind in Enum.GetValues(typeof(VehicleKind))) TrailerKit.Call(M.Vehicles, "SetOwned", kind, false);
        }

        /// <summary>Back to the ground of the game after a shot from outside.</summary>
        private static void Inside()
        {
            if (!TrailerPlanet.Built || !TrailerPlanet.Shown) return;
            TrailerPlanet.Show(false);
            TrailerDetail.BloomLimit(10);
            TrailerDetail.Flora(700, 320, 520);
            TrailerDetail.FloraLevel(0);
        }

        /// <summary>The station passes in front of the whole planet.</summary>
        public static Shot All()
        {
            Transform hub = null;
            const float seconds = 7.5f;
            return new Shot
            {
                Name = "01_All", Seconds = seconds, PreRoll = .5f, NoGround = true, Space = 1, Haze = 0,
                Setup = () =>
                {
                    Outside();
                    hub = M.Hub.transform;
                },
                Sun = SpaceSun,
                // In the frame of the station (forward = away from the planet): it hangs big in the upper half, the planet
                // turns below it while the camera drifts past.
                Camera = t =>
                {
                    float k = TrailerKit.Ease(t / seconds);
                    Vector3 eye = new Vector3(Mathf.Lerp(175, 95, k), Mathf.Lerp(-62, -30, k), Mathf.Lerp(150, 118, k));
                    // Turned towards the station: all of it stays in the picture, the planet beside it.
                    Vector3 look = new Vector3(Mathf.Lerp(-20, -50, k), Mathf.Lerp(-15, 30, k), -300);
                    return Cam.Look(hub.TransformPoint(eye), hub.TransformPoint(look), 50).WithUp(hub.up);
                },
                Act = t => M.Hub.SetPhase(.01f + Mathf.Max(0, t) / 240f)
            };
        }

        /// <summary>Down from orbit to the landing ground; ends above the clouds with the cannon ahead.</summary>
        public static Shot Sturz()
        {
            TrailerPath path = null;
            const float seconds = 4f;
            return new Shot
            {
                Name = "02_Sturz", Seconds = seconds, PreRoll = .5f, NoGround = true, Space = 1, Haze = 0,
                Setup = () =>
                {
                    Outside();
                    Vector3 b = El.position, u = El.up, f = El.forward, r = El.right;
                    path = new TrailerPath();
                    // First the whole planet in the middle of the picture, then the cannon.
                    path.Key(0, (u * .75f + f * .6f + r * .25f).normalized * 1150, b * .3f, 50)
                        .Key(1.7f, (u * .82f + f * .55f + r * .12f).normalized * 770, b * .85f, 52)
                        .Key(3.2f, b + u * 170 + f * 300 + r * 30, b + u * 95, 55)
                        .Key(4f, b + u * 128 + f * 228 + r * 16, b + u * 100, 56);
                },
                Sun = SpaceSun,
                Camera = t => path.At(t),
                // The sky of space gives way to the sky of the planet on the way down.
                // Only on the last stretch: a bright sky round a planet that is still a ball looks wrong.
                // The rim of air is a picture for the distance: near the ground it would lie as a blue pane before the cannon.
                Act = t =>
                {
                    TrailerKit.Space = 1 - TrailerKit.Ease((t - 2.6f) / 1.3f);
                    TrailerPlanet.Air(AirDensity * (1 - TrailerKit.Ease((t - 1.5f) / 1.3f)), AirColour);
                }
            };
        }

        /// <summary>From orbit: craters eat the planet, starting at the cannon.</summary>
        public static Shot Zeitraffer()
        {
            const float seconds = 6.5f;
            var places = new System.Collections.Generic.List<Vector4>();
            var starts = new System.Collections.Generic.List<float>();
            Vector3 b = default, u = default, f = default, r = default;
            return new Shot
            {
                Name = "18_Zeitraffer", Seconds = seconds, PreRoll = .3f, NoGround = true, Space = 1, Haze = 0,
                Setup = () =>
                {
                    Outside();
                    b = El.position; u = El.up; f = El.forward; r = El.right;
                    // The hole of the shot before, already as deep as it ended there.
                    TrailerPlanet.Carve(b, 112, 64, 1, 8, 5);
                    TrailerKit.ClearPlants(u * 340, 124);
                    Things(M.Planet.transform.TransformPoint(u * 340), 124);
                    var found = new System.Collections.Generic.List<Vector3>();
                    const int count = 64;
                    for (int i = 0; i < count; i++)
                    {
                        float y = 1 - 2 * (i + .5f) / count, ring = Mathf.Sqrt(1 - y * y), turn = i * 2.39996f;
                        var d = new Vector3(ring * Mathf.Cos(turn), y, ring * Mathf.Sin(turn));
                        float arc = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, u), -1, 1)) * 340;
                        if (arc < 190 || TrailerPlanet.GroundRadius(d) < 343.5f) continue;
                        found.Add(d);
                    }
                    found.Sort((x, y) => Vector3.Dot(y, u).CompareTo(Vector3.Dot(x, u)));
                    for (int i = 0; i < found.Count; i++)
                    {
                        float size = 74 + 44 * Mathf.Abs(Mathf.Sin(i * 12.9898f));
                        places.Add(new Vector4(found[i].x, found[i].y, found[i].z, size));
                        starts.Add(.25f + 4.3f * Mathf.Pow(i / (float)found.Count, .85f));
                    }
                },
                Sun = SpaceSun,
                Camera = t =>
                {
                    Vector3 from = Quaternion.AngleAxis(-8 + 9.5f * t, f) * (u * .84f + r * .54f).normalized;
                    return Cam.Look(from * (905 + 22 * t), Vector3.zero, 42).WithUp(Vector3.Cross(from, Vector3.Cross(f, from)).normalized);
                },
                Act = t =>
                {
                    int frame = Mathf.RoundToInt(t * 60);
                    for (int i = 0; i < places.Count; i++)
                    {
                        float share = (t - starts[i]) / 1.7f;
                        if (share <= 0 || share > 1.02f) continue;
                        Vector3 d = new Vector3(places[i].x, places[i].y, places[i].z);
                        float eased = TrailerKit.Ease(share);
                        TrailerPlanet.Carve(d * 340, places[i].w, places[i].w * .62f, eased, 9, i);
                        if ((frame + i) % 4 != 0 && share <= .98f) continue;
                        float ground = TrailerPlanet.GroundRadius(d), rim = places[i].w * Mathf.Lerp(.18f, 1, eased) * 1.12f;
                        TrailerKit.ClearPlants(d * ground, rim);
                        // What stands on the rim would hang over the wall: buildings go a little earlier than the plants.
                        Things(M.Planet.transform.TransformPoint(d * ground), rim * 1.15f + 6);
                    }
                }
            };
        }

        /// <summary>The end of the campaign as the game plays it: the heart of the planet bursts above it. The cutscene runs on real time, so it is stepped by hand.</summary>
        public static Shot Finale()
        {
            UI.FinaleCutscene finale = null;
            Progression.FinaleSequence sequence = null;
            MethodInfo pose = null;
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            float from = Progression.FinaleSequence.StartOf(Progression.FinalePhase.Explosion) - 1.5f;
            Action<float> step = until =>
            {
                while (sequence.TotalElapsed < until - 1e-4f)
                {
                    float d = Mathf.Min(.1f, until - sequence.TotalElapsed);
                    sequence.Advance(d);
                    pose.Invoke(finale, new object[] { d });
                }
            };
            return new Shot
            {
                Name = "19_Finale", Seconds = 5.6f, PreRoll = .2f, NoGround = true, GameCamera = true, Space = -1, Haze = -1,
                Setup = () =>
                {
                    Outside();
                    // The fire of the scene blooms as in the game.
                    TrailerDetail.BloomLimit(10);
                    finale = M.Finale;
                    if (!M.GetComponent<DeveloperMode>().PlayFinale()) throw new InvalidOperationException("Finale abgelehnt");
                    finale.enabled = false;
                    sequence = finale.Sequence;
                    pose = typeof(UI.FinaleCutscene).GetMethod("Pose", hidden);
                    var overlay = (GameObject)typeof(UI.FinaleCutscene).GetField("overlay", hidden).GetValue(finale);
                    foreach (var canvas in overlay.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
                    step(from);
                },
                Sun = SpaceSun,
                // The shake of the scene runs on the time of the film, not on the time the pictures take to draw.
                Act = t =>
                {
                    UI.FinaleCutscene.ShakeTime = 40 + t;
                    step(from + Mathf.Max(0, t));
                },
                Done = () =>
                {
                    UI.FinaleCutscene.ShakeTime = null;
                    finale.enabled = true;
                    sequence.Skip();
                    sequence.Skip();
                }
            };
        }
    }
}
