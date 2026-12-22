using PlanetHarvest.Buildings;
using PlanetHarvest.Mining;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// HUD text of the demolish mode (plan §7): the title, the marked object with its refund and where its content goes
    /// (or why it is locked), a consequence if there is one, and the two controls with the keys really bound
    /// (<see cref="InputHints"/>). Built from the pure <see cref="DemolishTarget"/>; the HUD rebuilds it only when
    /// <see cref="EarthMining.DemolishRevision"/>, the language or the bindings change.
    /// </summary>
    public static class DemolishHud
    {
        /// <summary>Build-map actions of the two controls: remove the marked object, end the mode.</summary>
        public const string RemoveAction = "Build/Confirm", EndAction = "Build/Cancel";

        /// <summary>Title, the marked object and what removing it gives back (or why it is locked). No keys.</summary>
        public static string Body(in DemolishTarget target)
        {
            string body;
            if (target.Kind == DemolishKind.None) body = UiKit.MutedTag + Localization.Text("demolish.none") + UiKit.EndTag;
            else
            {
                string name = Localization.Text(target.NameKey);
                if (!target.Allowed)
                {
                    string locked = target.LockArgument != null ? Localization.Format(target.LockReason, target.LockArgument)
                        : Localization.Text(target.LockReason);
                    body = name + "  ·  " + UiKit.WarnTag + locked + UiKit.EndTag;
                }
                else
                {
                    body = UiKit.BadTag + Localization.Format("demolish.refund", name, target.Refund) + UiKit.EndTag;
                    if (target.Content > 0)
                        body += "  ·  " + Localization.Format(target.Destination == ContentDestination.Backpack ? "demolish.toPack" : "demolish.toCapsule",
                            (target.Content + HarvestInventory.CubicMetre - 1) / HarvestInventory.CubicMetre);
                    if (target.NoteKey != null)
                        body += "  ·  " + (target.NoteArgument != null ? Localization.Format(target.NoteKey, target.NoteArgument)
                            : Localization.Text(target.NoteKey));
                }
            }
            return Localization.Text("demolish.title") + "  ·  " + body;
        }

        /// <summary>The two controls with the keys really bound, as a key line for <see cref="ActionGuide.Parse(string, System.Collections.Generic.List{GuideRow})"/>.</summary>
        public static string KeyLine() => Localization.Format("demolish.hint", InputHints.Chip(RemoveAction), InputHints.Chip(EndAction));

        /// <summary>Body and keys in one text (two lines).</summary>
        public static string Compose(in DemolishTarget target) => Body(target) + "\n<size=85%>" + UiText.Keys(KeyLine()) + "</size>";
    }
}
