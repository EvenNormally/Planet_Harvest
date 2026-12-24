using System.Text;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Final screen after the finale cutscene: statistics of the expedition and slowly rising credits. Buttons (and Esc)
    /// continue free mining or go back to the title screen.
    /// </summary>
    public sealed class EndingScreen : MonoBehaviour
    {
        private EarthMining mining;
        private TMP_FontAsset font;
        private RectTransform panel, crawl;
        private TextMeshProUGUI title, subtitle, stats, materials, credits, hint, keepMining, toTitle;
        private Button first;
        private Glide minedRing, orbitRing;
        private TextMeshProUGUI minedShare, orbitShare, minedName, orbitName;
        private float crawlOffset;

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            font = typeface;
            panel = UiKit.Panel(screen, "Endsequenz", new Vector2(760, 610), UiKit.Deep);
            panel.gameObject.AddComponent<FitToScreen>();
            UiKit.Raster(panel);
            title = UiKit.Label(panel, font, 30, 22, 700, 60, 44, UiKit.Mint, true, TextAlignmentOptions.Center);
            subtitle = UiKit.Label(panel, font, 30, 86, 700, 40, 18, UiKit.Paper, false, TextAlignmentOptions.Center);
            // Two columns: totals left, delivered volume per material right (12 materials do not fit one column).
            stats = UiKit.Label(panel, font, 50, 140, 320, 124, 17, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            materials = UiKit.Label(panel, font, 390, 140, 330, 240, 16, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            (minedRing, minedShare, minedName) = Share("Abgebaut", 72, UiKit.Orange);
            (orbitRing, orbitShare, orbitName) = Share("Im Orbit", 214, UiKit.Cyan);
            crawl = (RectTransform)UiKit.Box(panel, 30, 390, 700, 120, Color.clear).transform;
            crawl.gameObject.AddComponent<RectMask2D>();
            credits = UiKit.Label(crawl, font, 0, 120, 700, 240, 16, UiKit.Muted, false, TextAlignmentOptions.Top);
            first = Choice(50, 520, Icon.ActMine, () => mining.CloseMenu(), out keepMining);
            Choice(390, 520, Icon.ActOpen, () => mining.Crew.LeaveToTitle(true), out toTitle);
            hint = UiKit.Label(panel, font, 30, 572, 700, 26, 14, UiKit.Muted, false, TextAlignmentOptions.Center);
            panel.gameObject.SetActive(false);
        }

        /// <summary>Ring with its percentage inside and the name below.</summary>
        private (Glide ring, TextMeshProUGUI share, TextMeshProUGUI name) Share(string name, float x, Color32 colour)
        {
            const float size = 88, y = 274;
            var ring = UiGauges.Ring(panel, name, x, y, size, colour, 8);
            var share = UiKit.Label(panel, font, x + 12, y + 28, size - 24, 32, 18, UiKit.Paper, TextRole.Value, true, TextAlignmentOptions.Center);
            var caption = UiKit.Label(panel, font, x - 20, y + size + 4, size + 40, 20, 12, UiKit.Muted, TextRole.Caption, false, TextAlignmentOptions.Center);
            return (ring, share, caption);
        }

        private Button Choice(float x, float y, Icon icon, UnityEngine.Events.UnityAction action, out TextMeshProUGUI label)
        {
            var (button, caption) = FrameKit.Tile(panel, x, y, 320, 42, 17, icon, action);
            label = caption;
            return button;
        }

        private static void Fill(Glide ring, TextMeshProUGUI label, float share)
        {
            ring.Snap(share);
            label.text = Localization.Format("unit.percent", Mathf.FloorToInt(share * 100));
        }

        /// <summary>Fills the screen from the current expedition state.</summary>
        public string Describe(EarthFreight freight, PlanetProgress progress, float playSeconds)
        {
            var text = new StringBuilder();
            text.AppendLine($"{Localization.Text("finale.mined")}:   {progress.MinedFraction * 100:F2} %   ({Localization.Number(progress.RemovedCells)} m³)");
            text.AppendLine($"{Localization.Text("ending.orbit")}:   {progress.OrbitFraction * 100:F2} %   ({Localization.Number(progress.InOrbit / HarvestInventory.CubicMetre)} m³)");
            text.AppendLine($"{Localization.Text("ending.credits")}:   {Localization.Number(freight.Credits)}");
            text.AppendLine($"{Localization.Text("ending.contracts")}:   {freight.Contracts.Completed} / {freight.Contracts.Count}");
            text.AppendLine($"{Localization.Text("ending.time")}:   {(int)(playSeconds / 3600)} h {(int)(playSeconds / 60 % 60)} min");
            return text.ToString();
        }

        /// <summary>Delivered volume per material (second column).</summary>
        public static string DescribeMaterials(EarthFreight freight)
        {
            var text = new StringBuilder();
            foreach (var material in freight.Program.Materials)
                text.AppendLine($"{material.Name}   <b>{Localization.Number(freight.Delivered(material.Id) / HarvestInventory.CubicMetre)} m³</b>");
            return text.ToString();
        }

        private void LateUpdate()
        {
            bool open = mining && mining.Menu == FieldMenu.Ending;
            if (panel.gameObject.activeSelf != open)
            {
                panel.gameObject.SetActive(open);
                crawlOffset = 0;
                if (open)
                {
                    var freight = mining.Elevator.Freight;
                    title.text = Localization.Text("ending.title");
                    subtitle.text = Localization.Text(mining.FinaleDone ? "finale.subtitle" : "ending.subtitle");
                    var progress = mining.MeasureProgress(0);
                    stats.text = Describe(freight, progress, (float)mining.PlaySeconds).TrimEnd();
                    Fill(minedRing, minedShare, (float)progress.MinedFraction);
                    Fill(orbitRing, orbitShare, (float)progress.OrbitFraction);
                    minedName.text = Localization.Text("finale.mined");
                    orbitName.text = Localization.Text("ending.orbit");
                    materials.text = DescribeMaterials(freight);
                    credits.text = Localization.Text("ending.crew") + "\n\n" + Localization.Text("ending.title");
                    keepMining.text = Localization.Text("finale.keepMining");
                    toTitle.text = Localization.Text("finale.toTitle");
                    hint.text = UiText.Keys(Localization.Format("frame.keepMining", InputHints.Raw(GuideKey.Pause)));
                    EventSystem.current?.SetSelectedGameObject(first.gameObject);
                }
            }
            if (!open) return;
            crawlOffset = Mathf.Repeat(crawlOffset + Time.unscaledDeltaTime * 18, 360);
            credits.rectTransform.anchoredPosition = new Vector2(0, -120 + crawlOffset);
        }
    }
}
