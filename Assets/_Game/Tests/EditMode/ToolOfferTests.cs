using NUnit.Framework;
using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.Station;
using PlanetHarvest.UI;

namespace PlanetHarvest.Tests
{
    /// <summary>
    /// The tool wall without a window (#524): what a mount offers a crew member, what the interaction key does there and
    /// why it does nothing. Pure rules, the same answer for the look card, the purchase and the host's check.
    /// </summary>
    public class ToolOfferTests
    {
        private const long Rich = 10000000;

        private static ToolOffer Offer(int place, MiningTools tools, EarthFreight wallet, Consumables stock = null) =>
            ToolOffer.For(place, tools, stock ?? new Consumables(), wallet);

        [Test]
        public void EveryMountSaysWhatTheKeyDoesOrWhyItDoesNothing()
        {
            foreach (int stage in new[] { 0, StageGate.ToolForge, StageGate.Workshop, StageGate.CoreBore, 16 })
            foreach (long credits in new[] { 0L, Rich })
            {
                var wallet = BuildingFixture.Wallet(stage, credits);
                var tools = new MiningTools();
                for (int place = 0; place < StationLayout.ToolPlaces; place++)
                {
                    var offer = Offer(place, tools, wallet);
                    string where = $"mount {place + 1} at stage {stage} with {credits} credits";
                    Assert.AreEqual(ToolRoom.State(place, tools, wallet, out _, out _), offer.State, where);
                    Assert.IsFalse(string.IsNullOrEmpty(offer.Verb()), where + ": the key has a wording");
                    Assert.IsFalse(string.IsNullOrEmpty(offer.Line()), where + ": the card has a line");
                    Assert.AreEqual(offer.Possible, offer.ReasonKey() == null, where + ": the key list blocks exactly what does not work");
                    if (offer.ReasonKey() != null)
                        Assert.AreNotEqual(offer.ReasonKey(), Localization.Text(offer.ReasonKey()), where + ": the short reason has a text");
                    Assert.AreEqual(offer.Block != MountBlock.None, offer.Reason() != null, where);
                    Assert.AreEqual(offer.Block != MountBlock.None, offer.Notice(out string key, out _), where + ": a guest is told every refusal");
                    if (key != null) Assert.AreNotEqual(key, Localization.Text(key), where + ": the notice has a text");
                    switch (offer.State)
                    {
                        case MountState.Locked:
                            Assert.IsFalse(offer.Possible, where);
                            Assert.That(offer.Block, Is.EqualTo(MountBlock.Stage).Or.EqualTo(MountBlock.Delivery), where);
                            break;
                        case MountState.Offered:
                            Assert.Greater(offer.Price, 0, where + ": what is on sale has a price");
                            Assert.AreEqual(credits >= offer.Price, offer.Possible, where);
                            if (!offer.Possible)
                            {
                                Assert.AreEqual(MountBlock.Credits, offer.Block, where);
                                Assert.AreEqual(offer.Price - credits, offer.Number, where + ": the missing credits");
                            }
                            break;
                        default:
                            Assert.AreEqual(MountBlock.None, offer.Block, where + ": what is owned is never blocked");
                            Assert.AreEqual(0, offer.Price, where + ": taking an owned tool costs nothing");
                            break;
                    }
                }
            }
        }

        [Test]
        public void AToolIsBoughtOnceAndEquippedAfterThat()
        {
            var wallet = BuildingFixture.Wallet(16, Rich);
            var tools = new MiningTools();
            Assert.AreEqual(MountAction.None, Offer((int)MiningTool.Pick, tools, wallet).Action, "the hand drill is in the hand already");
            int bought = 0;
            for (int place = 0; place < MiningTools.Count; place++)
            {
                var tool = (MiningTool)place;
                var offer = Offer(place, tools, wallet);
                if (offer.State != MountState.Offered) continue;
                Assert.AreEqual(MountAction.Buy, offer.Action, tool.ToString());
                Assert.AreEqual(MiningTools.Spec(tool).Price, offer.Price, tool.ToString());
                long before = wallet.Credits;
                Assert.IsTrue(tools.Select(tool, wallet, true), $"what the offer calls possible is sold: {tool}");
                Assert.AreEqual(before - offer.Price, wallet.Credits, $"for the price the card named: {tool}");
                Assert.AreEqual(MountAction.None, Offer(place, tools, wallet).Action, $"{tool} is in the hand after the purchase");
                Assert.IsTrue(tools.Select(MiningTool.Pick, wallet, false));
                var again = Offer(place, tools, wallet);
                Assert.AreEqual(MountAction.Equip, again.Action, $"a second press equips {tool}");
                Assert.IsTrue(again.Possible);
                Assert.AreEqual(0, again.Price);
                bought++;
            }
            Assert.Greater(bought, 3, "the wall sells tools at the last stage");
        }

        [Test]
        public void AToolBehindItsStageOrItsDeliveryNamesTheRealReason()
        {
            var launcher = MiningTool.SingularityLauncher;
            var spec = MiningTools.Spec(launcher);
            Assert.AreNotEqual(MaterialId.None, spec.DeliveredMaterial, "the launcher asks for a delivery");
            var tools = new MiningTools();
            var early = Offer((int)launcher, tools, BuildingFixture.Wallet(spec.RequiredContracts - 1, Rich));
            Assert.AreEqual(MountBlock.Stage, early.Block);
            Assert.AreEqual(spec.RequiredContracts, early.Number, "the stage that opens it");
            // The stage is done, the alloy is not in orbit yet: the card must not name the stage any more.
            var staged = Offer((int)launcher, tools, BuildingFixture.Wallet(spec.RequiredContracts, Rich));
            Assert.AreEqual(MountState.Locked, staged.State);
            Assert.AreEqual(MountBlock.Delivery, staged.Block);
            Assert.AreEqual(spec.DeliveredCubicMetres, staged.Number);
            Assert.AreEqual(Localization.Format("alien.delivered", spec.DeliveredCubicMetres, spec.DeliveredMaterial.Name()), staged.Reason());
            StringAssert.Contains(staged.Reason(), ToolRoom.Note((int)launcher, tools, BuildingFixture.Wallet(spec.RequiredContracts, Rich)),
                "the sign on the wall names the same reason");
        }

        [Test]
        public void TheScannerMountSellsTheScannerAndThenItsStages()
        {
            var tools = new MiningTools();
            var locked = Offer(ToolRoom.ScannerPlace, tools, BuildingFixture.Wallet(HandToolCatalog.ScannerUnlockContracts - 1, Rich));
            Assert.AreEqual(MountBlock.Stage, locked.Block);
            Assert.AreEqual(HandToolCatalog.ScannerUnlockContracts, locked.Number);
            var wallet = BuildingFixture.Wallet(HandToolCatalog.ScannerUnlockContracts, Rich);
            for (int level = 0; level < HandToolCatalog.ScannerMaxLevel; level++)
            {
                var offer = Offer(ToolRoom.ScannerPlace, tools, wallet);
                Assert.AreEqual(level == 0 ? MountAction.Buy : MountAction.Stage, offer.Action, $"at stage {level}");
                Assert.AreEqual(level + 1, offer.Amount, "the stage bought next");
                Assert.AreEqual(HandToolCatalog.ScannerPrice(level + 1), offer.Price);
                Assert.IsTrue(offer.Possible);
                long before = wallet.Credits;
                Assert.IsTrue(tools.UpgradeScanner(wallet, true));
                Assert.AreEqual(before - offer.Price, wallet.Credits);
            }
            var done = Offer(ToolRoom.ScannerPlace, tools, wallet);
            Assert.AreEqual(MountAction.None, done.Action, "nothing is sold after the last stage");
            Assert.IsFalse(done.Possible);
            Assert.AreEqual("bank.maxed", done.VerbKey());
        }

        [Test]
        public void TheDynamiteMountSellsBundlesUntilTheStockIsFull()
        {
            var tools = new MiningTools();
            var stock = new Consumables();
            var wallet = BuildingFixture.Wallet(Consumables.DynamiteContracts, Rich);
            var offer = Offer(ToolRoom.ExplosivePlace, tools, wallet, stock);
            Assert.AreEqual(MountAction.Bundle, offer.Action);
            Assert.AreEqual(stock.NextBundle(ConsumableKind.Dynamite), offer.Amount);
            Assert.AreEqual(stock.NextBundlePrice(ConsumableKind.Dynamite), offer.Price);
            Assert.IsTrue(offer.Possible);
            for (int guard = 0; guard < 20 && Offer(ToolRoom.ExplosivePlace, tools, wallet, stock).Possible; guard++)
                Assert.IsTrue(stock.TryBuy(ConsumableKind.Dynamite, wallet, true), "what the offer calls possible is sold");
            Assert.AreEqual(Consumables.MaxStack, stock.Count(ConsumableKind.Dynamite));
            var full = Offer(ToolRoom.ExplosivePlace, tools, wallet, stock);
            Assert.AreEqual(MountBlock.Full, full.Block);
            Assert.IsFalse(full.Possible);
            Assert.AreEqual(Localization.Text("bank.dynamiteFull"), full.Reason());
            Assert.AreEqual(MountBlock.Credits, Offer(ToolRoom.ExplosivePlace, tools, BuildingFixture.Wallet(Consumables.DynamiteContracts, 1)).Block);
        }

        [Test]
        public void TheLookCardChangesWithEverythingItShows()
        {
            var tools = new MiningTools();
            var poor = BuildingFixture.Wallet(16, 10);
            var rich = BuildingFixture.Wallet(16, Rich);
            int place = -1;
            for (int i = 0; i < MiningTools.Count && place < 0; i++)
                if (Offer(i, tools, rich).State == MountState.Offered) place = i;
            Assert.GreaterOrEqual(place, 0);
            Assert.AreNotEqual(Offer(place, tools, poor).Signature(), Offer(place, tools, rich).Signature(), "credits change the card");
            Assert.AreNotEqual(Offer(place, tools, rich).Signature(), Offer((int)MiningTool.Pick, tools, rich).Signature(), "the mount changes the card");
            Assert.IsTrue(tools.Select((MiningTool)place, rich, true));
            Assert.AreNotEqual(Offer(place, tools, rich).Signature(), Offer((int)MiningTool.Pick, tools, rich).Signature());
        }
    }
}
