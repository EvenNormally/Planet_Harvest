using PlanetHarvest.Mining;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;

namespace PlanetHarvest.Station
{
    /// <summary>What the interaction key does at a mount of the tool wall.</summary>
    public enum MountAction
    {
        /// <summary>Nothing: the tool is in the hand already, or the last stage is bought.</summary>
        None = 0,
        /// <summary>Buys what hangs there (a tool, the scanner).</summary>
        Buy = 1,
        /// <summary>Takes an owned tool into the hand.</summary>
        Equip = 2,
        /// <summary>Buys the next stage of the scanner.</summary>
        Stage = 3,
        /// <summary>Buys a bundle of dynamite.</summary>
        Bundle = 4
    }

    /// <summary>Why the interaction key does nothing at a mount right now.</summary>
    public enum MountBlock
    {
        None = 0,
        /// <summary>A stage of the cannon is still to do (<see cref="ToolOffer.Number"/> = the stage, <see cref="ToolOffer.Word"/> = its title).</summary>
        Stage = 1,
        /// <summary>Not enough of a material delivered yet (<see cref="ToolOffer.Number"/> = cubic metres, <see cref="ToolOffer.Word"/> = the material).</summary>
        Delivery = 2,
        /// <summary>Credits are missing (<see cref="ToolOffer.Number"/> = how many).</summary>
        Credits = 3,
        /// <summary>The stock is full.</summary>
        Full = 4
    }

    /// <summary>
    /// What a mount of the tool wall offers a crew member (ENTSCHEIDUNGEN.md #524): looking at the tool and pressing the
    /// interaction key buys it, there is no window. Pure: the look card, the purchase of the local player and the host's
    /// check of a guest's request all read this one answer. Building it allocates nothing; only the texts do.
    /// </summary>
    public readonly struct ToolOffer
    {
        public readonly int Place;
        public readonly MountState State;
        /// <summary>What the key would do; with a <see cref="Block"/> it does not do it yet.</summary>
        public readonly MountAction Action;
        public readonly MountBlock Block;
        /// <summary>Credits the action costs (0 for equipping).</summary>
        public readonly int Price;
        /// <summary>Stage owned (tools, scanner).</summary>
        public readonly int Level;
        /// <summary>Stage bought next (<see cref="MountAction.Stage"/>) or pieces in the bundle (<see cref="MountAction.Bundle"/>).</summary>
        public readonly int Amount;
        /// <summary>Number and word of the <see cref="Block"/>.</summary>
        public readonly long Number;
        public readonly string Word;

        private ToolOffer(int place, MountState state, MountAction action, MountBlock block, int price, int level, int amount, long number, string word)
        {
            Place = place;
            State = state;
            Action = action;
            Block = block;
            Price = price;
            Level = level;
            Amount = amount;
            Number = number;
            Word = word;
        }

        /// <summary>The key does something now.</summary>
        public bool Possible => Action != MountAction.None && Block == MountBlock.None;

        /// <summary>The offer of <paramref name="place"/> for a crew member with these tools, this stock and the crew's wallet.</summary>
        public static ToolOffer For(int place, MiningTools tools, Consumables stock, EarthFreight wallet)
        {
            var state = ToolRoom.State(place, tools, wallet, out int gate, out int level);
            long credits = wallet != null ? wallet.Credits : 0;
            if (place == ToolRoom.ScannerPlace)
            {
                if (state == MountState.Locked) return Locked(place, level, gate, wallet);
                int price = tools != null ? tools.ScannerUpgradePrice : HandToolCatalog.ScannerPrice(1);
                if (price <= 0) return new ToolOffer(place, state, MountAction.None, MountBlock.None, 0, level, 0, 0, null);
                return Priced(place, state, level == 0 ? MountAction.Buy : MountAction.Stage, price, level, level + 1, credits);
            }
            if (place == ToolRoom.ExplosivePlace)
            {
                if (state == MountState.Locked) return Locked(place, level, gate, wallet);
                int bundle = stock != null ? stock.NextBundle(ConsumableKind.Dynamite) : Consumables.BundleSize;
                if (bundle <= 0) return new ToolOffer(place, state, MountAction.Bundle, MountBlock.Full, 0, 0, Consumables.BundleSize, 0, null);
                return Priced(place, state, MountAction.Bundle, bundle * Consumables.Price(ConsumableKind.Dynamite), 0, bundle, credits);
            }
            var tool = (MiningTool)place;
            if (state == MountState.Owned)
                return new ToolOffer(place, state, tools.Active == tool ? MountAction.None : MountAction.Equip, MountBlock.None, 0, level, 0, 0, null);
            var spec = MiningTools.Spec(tool);
            if (state == MountState.Locked)
            {
                // The stage may be done and a delivery still missing (the singularity launcher wants alien alloy in orbit).
                bool staged = wallet != null && wallet.CompletedContracts >= gate;
                if (!staged || spec.DeliveredMaterial == MaterialId.None) return Locked(place, level, gate, wallet);
                return new ToolOffer(place, state, MountAction.Buy, MountBlock.Delivery, spec.Price, level, 0, spec.DeliveredCubicMetres,
                    spec.DeliveredMaterial.Name());
            }
            return Priced(place, state, MountAction.Buy, spec.Price, level, 0, credits);
        }

        private static ToolOffer Locked(int place, int level, int gate, EarthFreight wallet) =>
            new ToolOffer(place, MountState.Locked, MountAction.Buy, MountBlock.Stage, 0, level, 0, gate, ToolRoom.StageTitle(wallet, gate));

        private static ToolOffer Priced(int place, MountState state, MountAction action, int price, int level, int amount, long credits) =>
            credits >= price ? new ToolOffer(place, state, action, MountBlock.None, price, level, amount, 0, null)
                : new ToolOffer(place, state, action, MountBlock.Credits, price, level, amount, price - credits, null);

        /// <summary>Why the key does nothing, in the current language; null when it works or there is nothing to do.</summary>
        public string Reason()
        {
            switch (Block)
            {
                case MountBlock.Stage: return Localization.Format("station.tool.locked", Number, Word);
                case MountBlock.Delivery: return Localization.Format("alien.delivered", Number, Word);
                case MountBlock.Credits: return Localization.Format("bank.missing", Localization.Number(Number));
                case MountBlock.Full: return Localization.Text("bank.dynamiteFull");
                default: return null;
            }
        }

        /// <summary>The reason as a notice for a guest: text key and its arguments joined by '|' (ExpeditionCrew.NoticeText).</summary>
        public bool Notice(out string key, out string argument)
        {
            key = null;
            argument = null;
            switch (Block)
            {
                case MountBlock.Stage: key = "station.tool.locked"; argument = Number + "|" + Word; return true;
                case MountBlock.Delivery: key = "alien.delivered"; argument = Number + "|" + Word; return true;
                case MountBlock.Credits: key = "bank.missing"; argument = Localization.Number(Number); return true;
                case MountBlock.Full: key = "bank.dynamiteFull"; return true;
                default: return false;
            }
        }

        /// <summary>Short reason for the key list (a text key without numbers); null when the key works.</summary>
        public string ReasonKey()
        {
            switch (Block)
            {
                case MountBlock.Stage:
                case MountBlock.Delivery: return "guide.reason.locked";
                case MountBlock.Credits: return "guide.reason.credits";
                case MountBlock.Full: return "guide.reason.stockFull";
                default: return Action == MountAction.None ? "guide.reason.nothingLeft" : null;
            }
        }

        /// <summary>Text key of the key's wording; its {0} is <see cref="Amount"/> (stage, pieces).</summary>
        public string VerbKey()
        {
            switch (Action)
            {
                case MountAction.Buy: return "bank.buy";
                case MountAction.Equip: return "bank.equip";
                case MountAction.Stage: return "station.tool.buyStage";
                case MountAction.Bundle: return "bank.dynamiteBuy";
                default: return Place == ToolRoom.ScannerPlace ? "bank.maxed" : "bank.equipped";
            }
        }

        /// <summary>The wording of the key: buy, equip, buy stage n, buy n pieces; what is done already when nothing is left.</summary>
        public string Verb() => Localization.Format(VerbKey(), Amount);

        /// <summary>Changes whenever the look card of the mount has to be written anew.</summary>
        public int Signature()
        {
            unchecked
            {
                int hash = Place * 31 + (int)State;
                hash = hash * 31 + (int)Action;
                hash = hash * 31 + (int)Block;
                hash = hash * 31 + Price;
                hash = hash * 31 + Level;
                hash = hash * 31 + Amount;
                return hash * 31 + (int)Number;
            }
        }

        /// <summary>The line below the name on the look card: the reason, else the price, else what is owned.</summary>
        public string Line()
        {
            if (Block != MountBlock.None) return Block == MountBlock.Credits
                ? Localization.Format("station.tool.priceShort", Localization.Number(Price), Localization.Number(Number)) : Reason();
            if (Action == MountAction.Buy || Action == MountAction.Stage || Action == MountAction.Bundle)
                return Localization.Format("bank.price", Localization.Number(Price));
            return Level > 0 ? Localization.Format("station.tool.stage", Level) : Localization.Text("bank.owned");
        }
    }
}
