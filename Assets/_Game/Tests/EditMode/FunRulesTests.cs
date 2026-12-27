using System.Collections.Generic;
using NUnit.Framework;
using PlanetHarvest.Buildings;
using PlanetHarvest.Characters;
using PlanetHarvest.Construction;
using PlanetHarvest.Core;
using PlanetHarvest.Fun;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The pure rules of the fun (#543–#548): the emote bits of the pose, the wheel, the high-five, seats, the
    /// trampoline, doors and gates, and the furniture in the catalogue.
    /// </summary>
    public class FunRulesTests
    {
        // ------------------------------------------------------------------ emote bits

        [Test]
        public void EveryGestureAndEveryHeldEmoteSurvivesThePose()
        {
            foreach (Gesture gesture in System.Enum.GetValues(typeof(Gesture)))
            foreach (Emote emote in System.Enum.GetValues(typeof(Emote)))
            {
                int act = EmoteCode.GestureBits((int)gesture) | EmoteCode.StateBits(emote);
                Assert.AreEqual(act, act & ExpeditionCrew.ActMask, $"{gesture}/{emote} passes the mask");
                Assert.AreEqual((int)gesture, EmoteCode.Gesture(act), $"{gesture} with {emote}");
                Assert.AreEqual(emote, EmoteCode.State(act), $"{emote} with {gesture}");
            }
        }

        [Test]
        public void TheEmoteBitsLeaveTheOtherFlagsAlone()
        {
            int flags = ExpeditionCrew.ActHolding | ExpeditionCrew.ActWorking | ExpeditionCrew.ActSwimming | ExpeditionCrew.ActRiding |
                        ExpeditionCrew.ActAirborne | ExpeditionCrew.ActAiming | ExpeditionCrew.ActToolOut | 7 << ExpeditionCrew.ActCounterShift;
            Assert.AreEqual(0, flags & EmoteCode.Bits);
            int act = flags | EmoteCode.GestureBits((int)Gesture.HighFive) | EmoteCode.StateBits(Emote.Dance);
            Assert.AreEqual(flags, act & ~EmoteCode.Bits);
            // The first four gestures keep the two bits they always had: an older figure reads them as before.
            for (int code = 0; code < 4; code++) Assert.AreEqual(code << ExpeditionCrew.ActGestureShift, EmoteCode.GestureBits(code));
        }

        [Test]
        public void AnUnknownHeldStateIsNoEmoteAndTheSwitchIsNoGesture()
        {
            Assert.AreEqual(Emote.None, EmoteCode.State(15 << EmoteCode.StateShift));
            Assert.AreEqual(Emote.Play, EmoteCode.State(EmoteCode.StateBits(Emote.Play)));
            Assert.IsFalse(EmoteCode.Playable((int)Gesture.Switch));
            Assert.IsTrue(EmoteCode.Playable((int)Gesture.Wave));
            Assert.IsTrue(EmoteCode.Playable((int)Gesture.HighFive));
            Assert.IsFalse(EmoteCode.Playable((int)Gesture.HighFive + 1));
            Assert.LessOrEqual((int)Gesture.HighFive, EmoteCode.MaxGesture);
        }

        [Test]
        public void TheNumbersOfGesturesAndEmotesAreNetworkFormat()
        {
            Assert.AreEqual(3, (int)Gesture.Wave);
            Assert.AreEqual(4, (int)Gesture.Clap);
            Assert.AreEqual(5, (int)Gesture.Point);
            Assert.AreEqual(6, (int)Gesture.Shrug);
            Assert.AreEqual(7, (int)Gesture.HighFive);
            Assert.AreEqual(1, (int)Emote.Dance);
            Assert.AreEqual(2, (int)Emote.SitGround);
            Assert.AreEqual(3, (int)Emote.SitSeat);
            Assert.AreEqual(4, (int)Emote.Cheer);
            Assert.AreEqual(5, (int)Emote.Play);
        }

        // ------------------------------------------------------------------ wheel

        [Test]
        public void EveryFieldOfTheWheelIsFoundAtItsOwnDirection()
        {
            Assert.AreEqual(EmoteWheelRule.Slots, EmoteWheelRule.Entries.Length);
            for (int slot = 0; slot < EmoteWheelRule.Slots; slot++)
            {
                EmoteWheelRule.Direction(slot, out float x, out float y);
                Assert.AreEqual(1, x * x + y * y, 1e-4f);
                Assert.AreEqual(slot, EmoteWheelRule.Slot(x, y), "middle of field " + slot);
                Assert.AreEqual(slot, EmoteWheelRule.Slot(x * .4f, y * .4f), "just outside the dead zone");
                Assert.AreEqual(-1, EmoteWheelRule.Slot(x * .2f, y * .2f), "inside the dead zone");
            }
            Assert.AreEqual(0, EmoteWheelRule.Slot(0, 1), "up is the first field");
            Assert.AreEqual(2, EmoteWheelRule.Slot(1, 0), "clockwise: right is the third");
            Assert.AreEqual(4, EmoteWheelRule.Slot(0, -1));
            Assert.AreEqual(6, EmoteWheelRule.Slot(-1, 0));
        }

        [Test]
        public void ThePointerStaysInsideTheWheel()
        {
            float x = 0, y = 0;
            EmoteWheelRule.Move(ref x, ref y, .3f, .1f);
            Assert.AreEqual(.3f, x, 1e-5f);
            EmoteWheelRule.Move(ref x, ref y, 40, 0);
            Assert.AreEqual(1, Mathf.Sqrt(x * x + y * y), 1e-4f);
            Assert.AreEqual(2, EmoteWheelRule.Slot(x, y));
        }

        [Test]
        public void EveryEntryOfTheWheelHasWordingAndDoesOneThing()
        {
            var ids = new HashSet<string>();
            foreach (var entry in EmoteWheelRule.Entries)
            {
                Assert.IsTrue(ids.Add(entry.Id), entry.Id);
                Assert.AreNotEqual(entry.IsHeld, EmoteCode.Playable((int)entry.Gesture), entry.Id + ": a gesture or a held emote, never both");
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    Assert.AreNotEqual(entry.Key, Localization.Text(entry.Key), $"{language}: {entry.Key}");
                }
            }
            Localization.Language = GameLanguage.German;
        }

        // ------------------------------------------------------------------ high five

        [Test]
        public void TwoRaisedHandsMeetOnlyFaceToFaceInReachAndInTime()
        {
            Vector3 up = Vector3.up, a = Vector3.zero, b = new Vector3(0, 0, 1.2f);
            Assert.IsTrue(HighFiveRule.Meets(a, Vector3.forward, 10, b, Vector3.back, 11, up));
            Assert.IsFalse(HighFiveRule.Meets(a, Vector3.forward, 10, b, Vector3.back, 10 + HighFiveRule.Window + .1f, up), "too late");
            Assert.IsFalse(HighFiveRule.Meets(a, Vector3.back, 10, b, Vector3.back, 10, up), "A looks away");
            Assert.IsFalse(HighFiveRule.Meets(a, Vector3.forward, 10, b, Vector3.forward, 10, up), "B looks away");
            Assert.IsFalse(HighFiveRule.Meets(a, Vector3.forward, 10, new Vector3(0, 0, HighFiveRule.Reach + .2f), Vector3.back, 10, up), "too far");
            Assert.IsFalse(HighFiveRule.Meets(a, Vector3.forward, 10, b + up * 2, Vector3.back, 10, up), "a storey apart");
            // A little to the side is fine: nobody lines up exactly.
            Assert.IsTrue(HighFiveRule.Meets(a, Vector3.forward, 10, new Vector3(.5f, .2f, 1.1f), Vector3.back, 10, up));
        }

        [Test]
        public void TheHighFiveKnowsNoWorldUp()
        {
            // On the far side of the planet "up" points down the world's y.
            Vector3 up = new Vector3(.6f, -.8f, 0), forward = Vector3.Cross(up, Vector3.forward).normalized;
            Vector3 a = up * 500, b = a + forward * 1.3f;
            Assert.IsTrue(HighFiveRule.Meets(a, forward, 0, b, -forward, 0, up));
            Vector3 point = HighFiveRule.Point(a, b, up);
            Assert.AreEqual(1.35f, Vector3.Dot(point - a, up), 1e-3f, "the hands meet above the feet along the local up");
        }

        // ------------------------------------------------------------------ seats and tables

        [Test]
        public void APlaceIsTakenByABodyThatHoldsItsEmoteThere()
        {
            Vector3 place = new Vector3(3, 2, 1);
            Assert.IsTrue(SeatRule.Holds(place, place + Vector3.right * .2f, Emote.SitSeat, Emote.SitSeat));
            Assert.IsFalse(SeatRule.Holds(place, place + Vector3.right * (SeatRule.Radius + .05f), Emote.SitSeat, Emote.SitSeat), "the next seat of a bench is free");
            Assert.IsFalse(SeatRule.Holds(place, place, Emote.None, Emote.SitSeat), "somebody who only stands there");
            Assert.IsFalse(SeatRule.Holds(place, place, Emote.SitSeat, Emote.Play), "a seat is no side of a table");
            Assert.IsTrue(SeatRule.Yields(2, 0), "the higher crew seat gets up");
            Assert.IsFalse(SeatRule.Yields(0, 2));
            // Two seats of a bench lie 0.9 m apart: both can be held.
            Assert.Less(SeatRule.Radius * 2, .9f + 1e-3f);
        }

        [Test]
        public void ASittingBodyHasItsFeetOnTheFloor()
        {
            Vector3 up = new Vector3(0, .6f, .8f), anchor = up * 100 + up * Furnishings.SeatHeight;
            Vector3 centre = SeatRule.SeatCentre(anchor, up);
            Assert.AreEqual(100, Vector3.Dot(centre - up * CharacterAvatar.CentreHeight, up), 1e-3f);
            Assert.AreEqual(CharacterAvatar.CentreHeight, Vector3.Dot(SeatRule.SideCentre(up * 100, up) - up * 100, up), 1e-3f);
        }

        [Test]
        public void TheTrampolineThrowsHigherAfterAHarderLandingUpToItsLimit()
        {
            Assert.AreEqual(BounceRule.Least, BounceRule.TakeOff(0), "walking on it is a small hop");
            Assert.AreEqual(BounceRule.Least, BounceRule.TakeOff(-3));
            float last = BounceRule.TakeOff(0);
            for (float landing = 1; landing < 40; landing += 1)
            {
                float speed = BounceRule.TakeOff(landing);
                Assert.GreaterOrEqual(speed, last, "landing " + landing);
                Assert.LessOrEqual(speed, BounceRule.Most);
                last = speed;
            }
            Assert.AreEqual(BounceRule.Most, BounceRule.TakeOff(40));
            Assert.Greater(BounceRule.TakeOff(12), 12 * .9f, "a few jumps in a row climb");
            Assert.AreEqual(0, BounceRule.Cloth(-1));
            Assert.AreEqual(0, BounceRule.Cloth(BounceRule.SwingSeconds));
            Assert.AreEqual(-BounceRule.Dip, BounceRule.Cloth(0), 1e-4f, "the cloth dips at the bounce");
            for (float t = 0; t < BounceRule.SwingSeconds; t += .01f) Assert.LessOrEqual(Mathf.Abs(BounceRule.Cloth(t)), BounceRule.Dip + 1e-4f);
        }

        // ------------------------------------------------------------------ doors

        [Test]
        public void ADoorOpensInReachAndShutsALittleLater()
        {
            foreach (var kind in new[] { ModuleKind.Door, ModuleKind.BarDoor, ModuleKind.Gate })
            {
                Assert.IsTrue(DoorRule.Moves(kind), kind.ToString());
                float reach = DoorRule.ReachOf(kind);
                Assert.IsTrue(DoorRule.Wanted((reach - .1f) * (reach - .1f), kind, false));
                Assert.IsFalse(DoorRule.Wanted((reach + .1f) * (reach + .1f), kind, false));
                Assert.IsTrue(DoorRule.Wanted((reach + .1f) * (reach + .1f), kind, true), "an open door does not flutter at the edge");
                Assert.IsFalse(DoorRule.Wanted((reach + DoorRule.Slack + .1f) * (reach + DoorRule.Slack + .1f), kind, true));
                // From shut to open in its time, never beyond.
                float open = 0, time = 0;
                while (open < 1 && time < 5) { open = DoorRule.Step(open, true, .05f, kind); time += .05f; }
                Assert.AreEqual(1, open);
                Assert.AreEqual(DoorRule.SecondsOf(kind), time, .051f);
                Assert.AreEqual(1, DoorRule.Step(1, true, 1, kind));
                Assert.AreEqual(0, DoorRule.Step(.1f, false, 1, kind));
            }
            foreach (var kind in new[] { ModuleKind.Wall, ModuleKind.DoorFrame, ModuleKind.Window, ModuleKind.Railing, ModuleKind.Floor })
                Assert.IsFalse(DoorRule.Moves(kind), kind.ToString());
            Assert.Greater(DoorRule.GateReach, DoorRule.Reach, "a vehicle comes faster than a walker");
        }

        [Test]
        public void TheLeavesStayInsideTheTravelTheModelsWereCheckedFor()
        {
            Assert.AreEqual(0, DoorRule.Slide(0));
            Assert.AreEqual(1.25f, DoorRule.Slide(1), 1e-5f, "Tools/Blender/konstruktion k11/k12: checked travel");
            Assert.AreEqual(1.25f, DoorRule.Slide(3), 1e-5f);
            Assert.AreEqual(90, DoorRule.Angle(1, 1), 1e-4f, "k14: checked swing");
            Assert.AreEqual(-90, DoorRule.Angle(1, -1), 1e-4f);
            for (float open = 0; open <= 1; open += .05f)
            {
                Assert.LessOrEqual(DoorRule.Slide(open), DoorRule.Travel);
                Assert.LessOrEqual(Mathf.Abs(DoorRule.Angle(open, 1)), DoorRule.Swing);
            }
            // A gate swings away from whoever comes: from outside (+z) to the inside.
            Assert.AreEqual(1, DoorRule.SwingSide(2));
            Assert.AreEqual(-1, DoorRule.SwingSide(-2));
            // Its leaves never sweep a body: they block only while shut. A sliding leaf is always solid.
            Assert.IsTrue(DoorRule.Solid(ModuleKind.Gate, 0));
            Assert.IsFalse(DoorRule.Solid(ModuleKind.Gate, .01f));
            Assert.IsTrue(DoorRule.Solid(ModuleKind.Door, .5f));
        }

        [Test]
        public void DoorsGateAndWindowAreEdgePartsLikeTheWall()
        {
            var wall = ConstructionCatalog.Get(ModuleKind.Wall);
            foreach (var kind in new[] { ModuleKind.Door, ModuleKind.BarDoor, ModuleKind.Gate, ModuleKind.Window })
            {
                var entry = ConstructionCatalog.Get(kind);
                Assert.IsNotNull(entry, kind.ToString());
                Assert.AreEqual(ModuleSlot.Edge, entry.Slot);
                Assert.AreEqual(wall.Cells, entry.Cells);
                Assert.AreEqual(wall.Height, entry.Height);
                Assert.IsNotNull(ModuleModels.ModelName(kind));
                Assert.AreEqual(DoorRule.Moves(kind), ModuleModels.LeafName(kind) != null, kind + ": a leaf of its own exactly when it moves");
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    Assert.AreNotEqual(entry.NameKey, Localization.Text(entry.NameKey), $"{language}: {entry.NameKey}");
                    Assert.AreNotEqual(entry.PurposeKey, Localization.Text(entry.PurposeKey), $"{language}: {entry.PurposeKey}");
                }
            }
            Localization.Language = GameLanguage.German;
        }

        // ------------------------------------------------------------------ furniture

        [Test]
        public void TheNumbersOfTheFurnitureAreSaveFormat()
        {
            Assert.AreEqual(20, (int)BuildingKind.Bench);
            Assert.AreEqual(21, (int)BuildingKind.Armchair);
            Assert.AreEqual(22, (int)BuildingKind.Table);
            Assert.AreEqual(23, (int)BuildingKind.PlantPot);
            Assert.AreEqual(24, (int)BuildingKind.PlantTree);
            Assert.AreEqual(25, (int)BuildingKind.FlowerBed);
            Assert.AreEqual(26, (int)BuildingKind.Lamp);
            Assert.AreEqual(27, (int)BuildingKind.Trampoline);
            Assert.AreEqual(28, (int)BuildingKind.AirHockey);
            Assert.AreEqual(29, (int)BuildingKind.Foosball);
            Assert.AreEqual(6, (int)BuildingCategory.Furnishing);
        }

        [Test]
        public void EveryPieceOfFurnitureIsACheapSingleLevelEntryWithModelAndWording()
        {
            int found = 0;
            foreach (var entry in BuildingCatalog.Entries)
            {
                Assert.AreEqual(entry.Category == BuildingCategory.Furnishing, Furnishings.Is(entry.Kind), entry.Id + ": furniture and its tab are the same set");
                if (!Furnishings.Is(entry.Kind)) continue;
                found++;
                Assert.AreEqual(BuildingPlacement.Grid, entry.Placement, entry.Id);
                Assert.AreEqual(1, entry.Tiers, entry.Id + ": one level");
                Assert.IsFalse(entry.Upgradeable, entry.Id);
                Assert.LessOrEqual(entry.Price(0), 400, entry.Id);
                Assert.Greater(entry.Price(0), 0, entry.Id);
                Assert.IsTrue(BuildRules.AllowedOnDeck(entry.Kind), entry.Id + ": stands in the rooms the players build");
                Assert.IsNotNull(BuildingModels.ModelName(entry.Kind), entry.Id);
                Assert.AreEqual(Furnishings.IsTable(entry.Kind) ? Furnishings.TableLimit : Furnishings.Limit, BuildingCatalog.Limit(entry, 12, -1), entry.Id);
                Assert.AreEqual(0, entry.StorageVolume(0), entry.Id + ": furniture holds no material");
                foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                {
                    Localization.Language = language;
                    Assert.AreNotEqual(entry.NameKey, Localization.Text(entry.NameKey), $"{language}: {entry.NameKey}");
                    Assert.AreNotEqual(entry.PurposeKey, Localization.Text(entry.PurposeKey), $"{language}: {entry.PurposeKey}");
                }
            }
            Localization.Language = GameLanguage.German;
            Assert.AreEqual(10, found);
        }

        [Test]
        public void SeatsTablesAndTheTrampolineAreWhatTheNamesSay()
        {
            Assert.AreEqual(2, Furnishings.Seats(BuildingKind.Bench));
            Assert.AreEqual(1, Furnishings.Seats(BuildingKind.Armchair));
            Assert.AreEqual(0, Furnishings.Seats(BuildingKind.Table));
            Assert.AreEqual("Sitz1", Furnishings.SeatName(0));
            Assert.AreEqual("Sitz2", Furnishings.SeatName(1));
            Assert.IsTrue(Furnishings.IsTable(BuildingKind.AirHockey));
            Assert.IsTrue(Furnishings.IsTable(BuildingKind.Foosball));
            Assert.IsFalse(Furnishings.IsTable(BuildingKind.Table), "a table to sit at is no game");
            Assert.IsTrue(Furnishings.IsTrampoline(BuildingKind.Trampoline));
            Assert.IsInstanceOf<AirHockeyRules>(Furnishings.NewGame(BuildingKind.AirHockey));
            Assert.IsInstanceOf<FoosballRules>(Furnishings.NewGame(BuildingKind.Foosball));
            Assert.IsNull(Furnishings.NewGame(BuildingKind.Bench));
            Assert.IsFalse(Furnishings.Is(BuildingKind.Buffer));
            Assert.IsFalse(Furnishings.Is(BuildingKind.None));
            Assert.AreEqual(-1, Furnishings.LimitOf(BuildingKind.Hangar));
            // The rods of the football table: keeper to attack, per side, as the model names them.
            Assert.AreEqual("Stange_A1", Furnishings.RodName(0, 0));
            Assert.AreEqual("Stange_B4", Furnishings.RodName(1, 3));
            for (int rod = 0; rod < FoosballRules.Rods; rod++) Assert.AreEqual(rod / 4, FoosballRules.RodSide(rod), "rod " + rod);
        }

        [Test]
        public void TheKeyListsOfTheFunHaveKeysAndWording()
        {
            var actions = new List<GuideAction>();
            foreach (GuideFun fun in System.Enum.GetValues(typeof(GuideFun)))
            {
                ActionGuide.Fun(fun, actions);
                Assert.AreEqual(fun == GuideFun.None, actions.Count == 0, fun.ToString());
                foreach (var action in actions)
                {
                    // Keys of the input asset are named in the running game; the directly read ones have a name here.
                    if (action.Action == null) Assert.AreNotEqual(InputHints.Unknown, InputHints.Raw(action.Key, InputScheme.KeyboardMouse), $"{fun}: {action.Text}");
                    foreach (var language in new[] { GameLanguage.German, GameLanguage.English })
                    {
                        Localization.Language = language;
                        Assert.AreNotEqual(action.Text, Localization.Text(action.Text), $"{language}: {action.Text}");
                    }
                }
            }
            Localization.Language = GameLanguage.German;
        }

        [Test]
        public void WhoSitsPlaysRidesOrSwimsTakesNoNudge()
        {
            Assert.IsFalse(Core.ExpeditionCrew.Unpushable(0), "standing");
            Assert.IsFalse(Core.ExpeditionCrew.Unpushable(EmoteCode.StateBits(Emote.Dance)), "a dancer may be pushed");
            Assert.IsFalse(Core.ExpeditionCrew.Unpushable(EmoteCode.StateBits(Emote.SitGround)), "sitting on the ground");
            Assert.IsTrue(Core.ExpeditionCrew.Unpushable(EmoteCode.StateBits(Emote.SitSeat)), "on a seat");
            Assert.IsTrue(Core.ExpeditionCrew.Unpushable(EmoteCode.StateBits(Emote.Play)), "at a game table");
            Assert.IsTrue(Core.ExpeditionCrew.Unpushable(Core.ExpeditionCrew.ActRiding));
            Assert.IsTrue(Core.ExpeditionCrew.Unpushable(Core.ExpeditionCrew.ActSwimming));
        }

        [Test]
        public void TheLobbyShowsNoSeatOrTableEmoteAndKeepsOnlyItsOwnBits()
        {
            Assert.AreEqual(Emote.Dance, LobbyEmotes.Shown(EmoteCode.StateBits(Emote.Dance)));
            Assert.AreEqual(Emote.SitGround, LobbyEmotes.Shown(EmoteCode.StateBits(Emote.SitGround)));
            Assert.AreEqual(Emote.None, LobbyEmotes.Shown(EmoteCode.StateBits(Emote.SitSeat)), "the room has no furniture");
            Assert.AreEqual(Emote.None, LobbyEmotes.Shown(EmoteCode.StateBits(Emote.Play)), "nor a game table");
            int all = ~0 & LobbyEmotes.ActBits;
            Assert.AreEqual(0, all & (Core.ExpeditionCrew.ActRiding | Core.ExpeditionCrew.ActSwimming | Core.ExpeditionCrew.ActAirborne),
                "a lobby pose carries emote flags only");
            Assert.AreEqual(7, all >> LobbyEmotes.CounterShift & 7, "the gesture counter rides along");
            Assert.AreEqual(EmoteCode.MaxGesture, EmoteCode.Gesture(all));
        }
    }
}
