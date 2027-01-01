using System.Collections.Generic;

namespace PlanetHarvest.UI
{
    /// <summary>What the player stands at or aims at; decides what the interact key does.</summary>
    public enum GuideSpot
    {
        None, Device, Capsule, PadToStation, PadToPlanet, PadDestinations, Vehicle, LiftToRim, LiftToDeck, Bank, Intake, Terminal, Bin, Arcade, Fire,
        /// <summary>A mount of the tool wall: the key buys or equips what hangs there, without a window.</summary>
        Mount,
        /// <summary>Furniture to sit on, a side of a game table, a crew member to nudge or to meet with a raised hand (#543–#547).</summary>
        Seat, Table, Mate, HighFive,
        /// <summary>The wardrobe in the quarters of the station: the only place to change the look of the figure (#561).</summary>
        Wardrobe,
        /// <summary>The red switch on the rail of the cupola: shuts and opens its shutters (#636).</summary>
        Shutters
    }

    /// <summary>What the player does for fun right now; each has its own short key list (<see cref="ActionGuide.Fun"/>).</summary>
    public enum GuideFun { None, Emote, Seat, Hockey, Football }

    /// <summary>What the selected hotbar tile holds; decides what the fire key does.</summary>
    public enum GuideHand { Empty, Tool, Scanner, Consumable, BuildPlan, Pin }

    /// <summary>How much room an action deserves: the thing in front of the player, the tool in hand, everything else.</summary>
    public enum GuideTier { Spot = 0, Hand = 1, Common = 2, More = 3 }

    /// <summary>
    /// Everything the key list needs to know about the moment, as plain values (no scene objects), so the rules are
    /// tested in EditMode. The HUD fills it from <c>EarthMining</c> a few times a second.
    /// </summary>
    public struct GuideContext
    {
        public bool OnPlanet;
        public GuideSpot Spot;
        /// <summary>Name shown with the spot action (vehicle, material of a container); may be null.</summary>
        public string SpotName;
        /// <summary>Whole cubic metres the interact key would move (unloading, loading).</summary>
        public long SpotAmount;
        /// <summary>The spot action is not possible right now; <see cref="SpotReason"/> says why.</summary>
        public bool SpotBlocked;
        /// <summary>The vehicle at the spot has a hold that can be reached by hand: holding the interact key stows the backpack.</summary>
        public bool SpotHold;
        public string SpotReason;
        /// <summary>Text key of what the interact key does at a <see cref="GuideSpot.Mount"/> (its {0} is <see cref="SpotAmount"/>).</summary>
        public string SpotVerb;

        public GuideHand Hand;
        /// <summary>The tool keeps working while the key is held (continuous cut, charge).</summary>
        public bool HoldToUse;
        /// <summary>Choices the option key cycles through (drill shape, lance, sorting flap); below 2 the key is hidden.</summary>
        public int ToolOptions;
        public bool ScannerFilter;
        /// <summary>A charge, a sweep or a planned tunnel can be dropped.</summary>
        public bool ToolBusy;
        public string HandName;

        public bool AimsRock, AimsPlant, AimsHeart, TargetLocked, TargetWaterLocked;
        public string TargetName;
        public bool PackFull;
        /// <summary>Excavation site under the crosshair (its earth or masonry); null = none.</summary>
        public string SiteName;
        /// <summary>Dug share of the site in whole percent, −1 while its cells are still being counted.</summary>
        public int SitePercent;
        public bool SiteDone;
        /// <summary>Landmark of the sea floor under the crosshair (null = none), its description or what is left to do.</summary>
        public string FindName, FindText;
        /// <summary>The water has fallen below the landmark's top.</summary>
        public bool FindKnown;

        /// <summary>What is unlocked or built, so the list never offers a key that does nothing.</summary>
        public bool Scanner, Sonar, Collector, Beams, Robots, GiantRobots, Removable, Skills, Dynamite, Dash, Thrust;
        /// <summary>A rock face too high to jump on, and the player needs a way up (backpack full, looking up, already climbing).</summary>
        public bool ClimbOut;
    }

    /// <summary>
    /// One thing the player can do right now: the key (an input action path, or a directly read key), a symbol, the
    /// wording, and when it is not possible the reason.
    /// </summary>
    public struct GuideAction
    {
        /// <summary>Input action path ("Player/Interact"); null when <see cref="Key"/> names a directly read key.</summary>
        public string Action;
        public GuideKey Key;
        public Icon Icon;
        /// <summary>Localization key of the wording; <see cref="Argument"/> fills its {0}.</summary>
        public string Text;
        public object Argument;
        public bool Enabled;
        /// <summary>Localization key of the reason while <see cref="Enabled"/> is false.</summary>
        public string Reason;
        public bool Hold;
        public GuideTier Tier;

        public GuideAction(string action, GuideKey key, Icon icon, string text, GuideTier tier, object argument = null, bool hold = false)
        {
            Action = action;
            Key = key;
            Icon = icon;
            Text = text;
            Argument = argument;
            Enabled = true;
            Reason = null;
            Hold = hold;
            Tier = tier;
        }

        public GuideAction Blocked(string reason)
        {
            Enabled = false;
            Reason = reason;
            return this;
        }
    }

    /// <summary>A resolved line of the key list: the key as it is bound now, the wording in the current language.</summary>
    public struct GuideRow
    {
        public string Keys, Label, Reason;
        public Icon Icon;
        public bool HasIcon, Enabled, Hold;
        public GuideTier Tier;
    }

    /// <summary>
    /// "What can I do right now": from a <see cref="GuideContext"/> the ordered list of actions, the most specific
    /// first (the thing in front of the player, the tool in hand, then what always works). It replaces the cascade of
    /// hint texts with fixed key letters: every key comes from <see cref="InputHints"/> and follows the device and a
    /// rebind. Pure rules, no scene objects.
    /// </summary>
    public static class ActionGuide
    {
        public const string Interact = "Player/Interact", Fire = "Player/Attack", BuildPlan = "Player/OpenBuildPanel",
            Collector = "Player/CallCollector", Dash = "Player/Dash", Jump = "Player/Jump", Sprint = "Player/Sprint";

        /// <summary>Rows the key list shows while nothing is expanded.</summary>
        public const int CompactRows = 5;

        /// <summary>On foot (planet or station), no mode active.</summary>
        public static void OnFoot(in GuideContext c, List<GuideAction> into)
        {
            into.Clear();
            Spot(c, into);
            Hand(c, into);
            if (c.ToolBusy) into.Add(new GuideAction(null, GuideKey.CancelTool, Icon.StateCross, "guide.cancel", GuideTier.Hand));
            if (c.Hand == GuideHand.Tool && c.ToolOptions > 1)
                into.Add(new GuideAction(null, GuideKey.ToolOption, Icon.ActRotate, "guide.option", GuideTier.Hand));
            else if (c.Hand == GuideHand.Scanner && c.ScannerFilter)
                into.Add(new GuideAction(null, GuideKey.ToolOption, Icon.ActRotate, "guide.filter", GuideTier.Hand));
            var climb = new GuideAction(Jump, GuideKey.None, Icon.ActJump, "guide.climb", c.ClimbOut ? GuideTier.Hand : GuideTier.More, null, true);
            if (c.OnPlanet && c.ClimbOut) into.Add(climb);
            if (c.OnPlanet) into.Add(new GuideAction(BuildPlan, GuideKey.None, Icon.ActBuild, "guide.buildPlan", GuideTier.Common));
            into.Add(new GuideAction(null, GuideKey.Inventory, Icon.Backpack, "guide.inventory", GuideTier.Common));
            into.Add(new GuideAction(null, GuideKey.Help, Icon.ActList, "guide.help", GuideTier.Common));

            into.Add(new GuideAction(null, GuideKey.Slots, Icon.ActList, "guide.slots", GuideTier.More));
            if (c.Scanner && c.Hand != GuideHand.Scanner) into.Add(new GuideAction(null, GuideKey.Scan, Icon.ActScan, "guide.scan", GuideTier.More));
            if (c.Sonar && c.OnPlanet) into.Add(new GuideAction(null, GuideKey.Sonar, Icon.ActScan, "guide.sonar", GuideTier.More));
            if (c.Dynamite && c.Hand != GuideHand.Consumable) into.Add(new GuideAction(null, GuideKey.QuickThrow, Icon.ActThrow, "guide.quickThrow", GuideTier.More));
            if (c.OnPlanet)
            {
                into.Add(new GuideAction(null, GuideKey.Map, Icon.ActScan, "guide.map", GuideTier.More));
                if (c.Collector) into.Add(new GuideAction(Collector, GuideKey.None, Icon.Collector, "guide.collector", GuideTier.More));
                if (c.Beams) into.Add(new GuideAction(null, GuideKey.Beam, Icon.ActFlow, "guide.beam", GuideTier.More));
                if (c.Beams) into.Add(new GuideAction(null, GuideKey.Link, Icon.ActLink, "guide.link", GuideTier.More));
                if (c.Robots) into.Add(new GuideAction(null, GuideKey.Robot, Icon.Robot, "guide.robot", GuideTier.More));
                if (c.GiantRobots) into.Add(new GuideAction(null, GuideKey.GiantRobot, Icon.Robot, "guide.giant", GuideTier.More));
                if (c.Removable) into.Add(new GuideAction(null, GuideKey.Demolish, Icon.StateCross, "guide.demolish", GuideTier.More));
                if (c.Beams) into.Add(new GuideAction(null, GuideKey.Logistics, Icon.ActFlow, "guide.logistics", GuideTier.More));
            }
            if (c.Skills) into.Add(new GuideAction(null, GuideKey.Skills, Icon.Star, "guide.skills", GuideTier.More));
            into.Add(new GuideAction(null, GuideKey.Emote, Icon.Emote, "guide.emote", GuideTier.More, null, true));
            into.Add(new GuideAction(Sprint, GuideKey.None, Icon.ActWalk, "guide.sprint", GuideTier.More, null, true));
            into.Add(new GuideAction(Jump, GuideKey.None, Icon.ActJump, c.Thrust ? "guide.thrust" : "guide.jump", GuideTier.More, null, c.Thrust));
            if (c.OnPlanet && !c.ClimbOut) into.Add(climb);
            if (c.Dash) into.Add(new GuideAction(Dash, GuideKey.None, Icon.Speed, "guide.dash", GuideTier.More));
            into.Add(new GuideAction(null, GuideKey.Settings, Icon.ActPower, "guide.settings", GuideTier.More));
            into.Add(new GuideAction(null, GuideKey.Pause, Icon.ActList, "guide.pause", GuideTier.More));
        }

        /// <summary>Held emote, seat or game table (#543–#547): the few keys that count there, the way out first.</summary>
        public static void Fun(GuideFun fun, List<GuideAction> into)
        {
            into.Clear();
            switch (fun)
            {
                case GuideFun.Emote:
                    into.Add(new GuideAction(null, GuideKey.Walk, Icon.ActWalk, "guide.emoteEnd", GuideTier.Spot));
                    into.Add(new GuideAction(null, GuideKey.Emote, Icon.Emote, "guide.emote", GuideTier.Hand, null, true));
                    break;
                case GuideFun.Seat:
                    into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActWalk, "guide.standUp", GuideTier.Spot));
                    into.Add(new GuideAction(null, GuideKey.Emote, Icon.Emote, "guide.emote", GuideTier.Hand, null, true));
                    break;
                case GuideFun.Hockey:
                    into.Add(new GuideAction(null, GuideKey.Steer, Icon.ActRotate, "guide.mallet", GuideTier.Spot));
                    into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActWalk, "guide.leaveTable", GuideTier.Hand));
                    break;
                case GuideFun.Football:
                    into.Add(new GuideAction(null, GuideKey.Steer, Icon.ActRotate, "guide.rods", GuideTier.Spot));
                    into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActThrow, "guide.kick", GuideTier.Spot));
                    into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActWalk, "guide.leaveTable", GuideTier.Hand));
                    break;
            }
        }

        /// <summary>Riding a light vehicle (heavy vehicles bring their own key line, see <see cref="Parse"/>).</summary>
        public static void Riding(string vehicle, List<GuideAction> into, bool openHold = false)
        {
            into.Clear();
            into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActMount, "guide.dismount", GuideTier.Spot));
            // An open hold (hover hauler): holding the same key stows the backpack.
            if (openHold) into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActLoad, "guide.stow", GuideTier.Spot, null, true));
            into.Add(new GuideAction(Sprint, GuideKey.None, Icon.Speed, "guide.sprint", GuideTier.Hand, null, true));
            into.Add(new GuideAction(null, GuideKey.Inventory, Icon.Backpack, "guide.inventory", GuideTier.Common));
            into.Add(new GuideAction(null, GuideKey.Help, Icon.ActList, "guide.help", GuideTier.Common));
            into.Add(new GuideAction(null, GuideKey.Map, Icon.ActScan, "guide.map", GuideTier.More));
            into.Add(new GuideAction(null, GuideKey.Pause, Icon.ActList, "guide.pause", GuideTier.More));
        }

        private static void Spot(in GuideContext c, List<GuideAction> into)
        {
            GuideAction action;
            switch (c.Spot)
            {
                case GuideSpot.Device: action = new GuideAction(Interact, GuideKey.None, Icon.ActOpen, "guide.open", GuideTier.Spot); break;
                case GuideSpot.Capsule: action = new GuideAction(Interact, GuideKey.None, Icon.ActLoad, "guide.take", GuideTier.Spot, c.SpotAmount); break;
                case GuideSpot.PadToStation: action = new GuideAction(Interact, GuideKey.None, Icon.Teleport, "guide.toStation", GuideTier.Spot); break;
                case GuideSpot.PadToPlanet: action = new GuideAction(Interact, GuideKey.None, Icon.Teleport, "guide.toPlanet", GuideTier.Spot); break;
                case GuideSpot.PadDestinations: action = new GuideAction(Interact, GuideKey.None, Icon.Teleport, "guide.destinations", GuideTier.Spot); break;
                case GuideSpot.Vehicle: action = new GuideAction(Interact, GuideKey.None, Icon.ActMount, "guide.ride", GuideTier.Spot, c.SpotName); break;
                case GuideSpot.LiftToRim: action = new GuideAction(Interact, GuideKey.None, Icon.ActJump, "guide.liftRim", GuideTier.Spot); break;
                case GuideSpot.LiftToDeck: action = new GuideAction(Interact, GuideKey.None, Icon.ActJump, "guide.liftDeck", GuideTier.Spot); break;
                case GuideSpot.Bank: action = new GuideAction(Interact, GuideKey.None, Icon.ActUpgrade, "guide.bank", GuideTier.Spot); break;
                case GuideSpot.Intake: action = new GuideAction(Interact, GuideKey.None, Icon.ActUnload, "guide.unload", GuideTier.Spot, c.SpotAmount, true); break;
                case GuideSpot.Terminal: action = new GuideAction(Interact, GuideKey.None, Icon.ActUnload, "guide.terminal", GuideTier.Spot); break;
                case GuideSpot.Bin: action = new GuideAction(Interact, GuideKey.None, Icon.ActLoad, "guide.binLoad", GuideTier.Spot, c.SpotName); break;
                case GuideSpot.Fire: action = new GuideAction(Interact, GuideKey.None, Icon.ActJump, "guide.fire", GuideTier.Spot, null, true); break;
                case GuideSpot.Arcade: action = new GuideAction(Interact, GuideKey.None, Icon.Star, "guide.arcade", GuideTier.Spot); break;
                case GuideSpot.Wardrobe: action = new GuideAction(Interact, GuideKey.None, Icon.Figure, "guide.wardrobe", GuideTier.Spot); break;
                case GuideSpot.Shutters: action = new GuideAction(Interact, GuideKey.None, Icon.ActPower, c.SpotVerb ?? "guide.shuttersShut", GuideTier.Spot); break;
                case GuideSpot.Seat: action = new GuideAction(Interact, GuideKey.None, Icon.Seat, "guide.sit", GuideTier.Spot); break;
                case GuideSpot.Table: action = new GuideAction(Interact, GuideKey.None, Icon.Star, "guide.playTable", GuideTier.Spot); break;
                case GuideSpot.Mate: action = new GuideAction(Interact, GuideKey.None, Icon.Emote, "guide.nudge", GuideTier.Spot, c.SpotName); break;
                case GuideSpot.HighFive: action = new GuideAction(Interact, GuideKey.None, Icon.Emote, "guide.highFive", GuideTier.Spot); break;
                case GuideSpot.Mount: action = new GuideAction(Interact, GuideKey.None, Icon.ActUpgrade, c.SpotVerb ?? "bank.buy", GuideTier.Spot, c.SpotAmount); break;
                default: return;
            }
            into.Add(c.SpotBlocked ? action.Blocked(c.SpotReason ?? "guide.reason.notNow") : action);
            if (c.Spot == GuideSpot.Vehicle && c.SpotHold)
                into.Add(new GuideAction(Interact, GuideKey.None, Icon.ActLoad, "guide.stow", GuideTier.Spot, null, true));
        }

        private static void Hand(in GuideContext c, List<GuideAction> into)
        {
            switch (c.Hand)
            {
                case GuideHand.Tool:
                    if (!c.OnPlanet) return;
                    if (c.AimsPlant)
                    {
                        // Every tool clears while the button is held; a full backpack only loses the yield, it never stops.
                        into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActMine, "guide.clear", GuideTier.Hand, null, true));
                        return;
                    }
                    var mine = c.AimsRock && c.TargetName != null
                        ? new GuideAction(Fire, GuideKey.None, Icon.ActMine, "guide.mine", GuideTier.Hand, c.TargetName, c.HoldToUse)
                        : new GuideAction(Fire, GuideKey.None, Icon.ActMine, "guide.use", GuideTier.Hand, c.HandName, c.HoldToUse);
                    into.Add(c.AimsHeart ? mine.Blocked("guide.reason.heart") : c.TargetWaterLocked ? mine.Blocked("guide.reason.water") : c.TargetLocked ? mine.Blocked("guide.reason.tooHard")
                        : c.PackFull ? mine.Blocked("guide.reason.packFull") : mine);
                    return;
                case GuideHand.Scanner:
                    into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActScan, "guide.scan", GuideTier.Hand));
                    return;
                case GuideHand.Consumable:
                    if (c.OnPlanet) into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActThrow, "guide.throw", GuideTier.Hand, c.HandName));
                    return;
                case GuideHand.BuildPlan:
                    if (c.OnPlanet) into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActBuild, "guide.buildPlan", GuideTier.Hand));
                    return;
                case GuideHand.Pin:
                    if (c.OnPlanet) into.Add(new GuideAction(Fire, GuideKey.None, Icon.ActBuild, "guide.pin", GuideTier.Hand, c.HandName));
                    return;
                default:
                    // An empty tile: the number keys bring a tool back.
                    if (c.AimsRock) into.Add(new GuideAction(null, GuideKey.Slots, Icon.ActList, "guide.slots", GuideTier.Hand));
                    return;
            }
        }

        /// <summary>
        /// The excavation site gets the look card: nothing else in front of the player claims it, and a finished one no
        /// longer stands in front of the rock behind it.
        /// </summary>
        public static bool ShowsSite(in GuideContext c) => c.OnPlanet && c.SiteName != null && c.Spot == GuideSpot.None &&
            !c.AimsPlant && !c.AimsHeart && !(c.SiteDone && c.AimsRock);

        /// <summary>The aim card names the landmark of the sea floor in front of the player; anything of the crew's goes first.</summary>
        public static bool ShowsFind(in GuideContext c) => c.OnPlanet && c.FindName != null && c.SiteName == null && c.Spot == GuideSpot.None &&
            !c.AimsPlant && !c.AimsHeart;

        /// <summary>The key of an action as it is bound for the device used last.</summary>
        public static string KeyOf(in GuideAction action) =>
            action.Action != null ? InputHints.Key(action.Action) : InputHints.Raw(action.Key);

        /// <summary>
        /// Turns actions into display rows (current keys, current language). Actions without a key on the device in hand
        /// are left out. Allocates strings: call it when the context, the language or <see cref="InputHints.Revision"/> changed.
        /// </summary>
        public static void Resolve(List<GuideAction> actions, List<GuideRow> rows)
        {
            rows.Clear();
            for (int i = 0; i < actions.Count; i++)
            {
                GuideAction action = actions[i];
                string key = KeyOf(action);
                if (key == InputHints.Unbound || key == InputHints.Unknown) continue;
                string label = action.Argument != null ? Localization.Format(action.Text, action.Argument) : Localization.Text(action.Text);
                rows.Add(new GuideRow
                {
                    Keys = key, Label = action.Hold ? Localization.Format("guide.hold", label) : label, Icon = action.Icon, HasIcon = true,
                    Enabled = action.Enabled, Hold = action.Hold, Tier = action.Tier,
                    Reason = action.Enabled || action.Reason == null ? null : Localization.Text(action.Reason)
                });
            }
        }

        /// <summary>
        /// Reads a key line of a mode ("[LMB]/[E] Bauen   [RMB] Abbrechen", parts divided by three spaces or " · ") into
        /// rows: the bracketed keys become the key cap, the rest the wording. Parts without a key ("Maus lenkt") keep
        /// their text (see the overload with <c>plain</c>). The modes (build preview, demolish, link, heavy vehicles) keep composing their
        /// lines from the bound keys; this only changes how they are shown.
        /// </summary>
        public static void Parse(string line, List<GuideRow> rows) => Parse(line, rows, out _);

        /// <summary>As <see cref="Parse(string, List{GuideRow})"/>; parts without a key are joined into <paramref name="plain"/> instead of becoming rows.</summary>
        public static void Parse(string line, List<GuideRow> rows, out string plain)
        {
            rows.Clear();
            plain = null;
            if (string.IsNullOrEmpty(line)) return;
            int at = 0;
            while (at < line.Length)
            {
                int end = NextBreak(line, at, out int skip);
                int before = rows.Count;
                AddPart(line, at, end, rows);
                if (rows.Count > before && rows[before].Keys.Length == 0)
                {
                    plain = plain == null ? rows[before].Label : plain + "  ·  " + rows[before].Label;
                    rows.RemoveAt(before);
                }
                at = end + System.Math.Max(skip, end < line.Length ? 1 : 0);
            }
        }

        private static int NextBreak(string line, int from, out int skip)
        {
            int depth = 0;
            for (int i = from; i < line.Length; i++)
            {
                char c = line[i];
                if (c == '[') depth++;
                else if (c == ']') depth--;
                else if (c == '\n') { skip = 1; return i; }
                else if (depth == 0 && c == ' ' && i + 1 < line.Length && (line[i + 1] == ' ' || line[i + 1] == '·'))
                {
                    // Two or more spaces, with or without a centre dot between them, divide two parts.
                    int j = i;
                    while (j < line.Length && (line[j] == ' ' || line[j] == '·')) j++;
                    skip = j - i;
                    return i;
                }
            }
            skip = 0;
            return line.Length;
        }

        private static readonly System.Text.StringBuilder keys = new System.Text.StringBuilder(24);

        private static void AddPart(string line, int from, int to, List<GuideRow> rows)
        {
            keys.Length = 0;
            int at = from;
            while (at < to && line[at] == ' ') at++;
            // Leading "[A]/[B]+[C]" groups are the keys.
            while (at < to && line[at] == '[')
            {
                int close = line.IndexOf(']', at);
                if (close < 0 || close >= to) break;
                keys.Append(line, at + 1, close - at - 1);
                at = close + 1;
                if (at < to && (line[at] == '/' || line[at] == '+') && at + 1 < to && line[at + 1] == '[') keys.Append(line[at++]);
            }
            while (at < to && line[at] == ' ') at++;
            int stop = to;
            while (stop > at && line[stop - 1] == ' ') stop--;
            if (stop <= at && keys.Length == 0) return;
            string label = stop > at ? line.Substring(at, stop - at).Replace("[", string.Empty).Replace("]", string.Empty) : string.Empty;
            rows.Add(new GuideRow { Keys = keys.ToString(), Label = label, Enabled = true, Tier = GuideTier.Hand });
        }
    }
}
