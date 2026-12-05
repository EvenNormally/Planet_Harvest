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
        private const string Red = "#FF8A80", Amber = "#FFB74D", Muted = "#A9B7BD";

        public static string Compose(in DemolishTarget target)
        {
            string body;
            if (target.Kind == DemolishKind.None) body = $"<color={Muted}>{Localization.Text("demolish.none")}</color>";
            else
            {
                string name = Localization.Text(target.NameKey);
                if (!target.Allowed)
                {
                    string locked = target.LockArgument != null ? Localization.Format(target.LockReason, target.LockArgument)
                        : Localization.Text(target.LockReason);
                    body = $"{name}  ·  <color={Amber}>{locked}</color>";
                }
                else
                {
                    body = $"<color={Red}>{Localization.Format("demolish.refund", name, target.Refund)}</color>";
                    if (target.Content > 0)
                        body += "  ·  " + Localization.Format(target.Destination == ContentDestination.Backpack ? "demolish.toPack" : "demolish.toCapsule",
                            (target.Content + HarvestInventory.CubicMetre - 1) / HarvestInventory.CubicMetre);
                    if (target.NoteKey != null)
                        body += "  ·  " + (target.NoteArgument != null ? Localization.Format(target.NoteKey, target.NoteArgument)
                            : Localization.Text(target.NoteKey));
                }
            }
            string keys = UiText.Keys(Localization.Format("demolish.hint", InputHints.Chip(RemoveAction), InputHints.Chip(EndAction)));
            return $"{Localization.Text("demolish.title")}  ·  {body}\n<size=85%>{keys}</size>";
        }
    }
}
