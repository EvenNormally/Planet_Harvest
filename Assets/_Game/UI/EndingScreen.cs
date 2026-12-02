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
        private float crawlOffset;

        public void Initialize(EarthMining owner, RectTransform screen, TMP_FontAsset typeface)
        {
            mining = owner;
            font = typeface;
            panel = UiKit.Panel(screen, "Endsequenz", new Vector2(760, 610), UiKit.Ink);
            panel.gameObject.AddComponent<FitToScreen>();
            title = UiKit.Label(panel, font, 30, 22, 700, 60, 44, UiKit.Mint, true, TextAlignmentOptions.Center);
            subtitle = UiKit.Label(panel, font, 30, 86, 700, 40, 18, UiKit.Paper, false, TextAlignmentOptions.Center);
            // Two columns: totals left, delivered volume per material right (12 materials do not fit one column).
            stats = UiKit.Label(panel, font, 50, 140, 320, 240, 18, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            materials = UiKit.Label(panel, font, 390, 140, 330, 240, 16, UiKit.Paper, TextRole.Body, false, TextAlignmentOptions.TopLeft);
            crawl = (RectTransform)UiKit.Box(panel, 30, 390, 700, 120, new Color(0, 0, 0, 0)).transform;
            crawl.gameObject.AddComponent<RectMask2D>();
            credits = UiKit.Label(crawl, font, 0, 120, 700, 240, 16, UiKit.Muted, false, TextAlignmentOptions.Top);
            first = Choice(50, 520, () => mining.CloseMenu(), out keepMining);
            Choice(390, 520, () => mining.OpenMenu(FieldMenu.Title), out toTitle);
            hint = UiKit.Label(panel, font, 30, 572, 700, 26, 14, UiKit.Muted, false, TextAlignmentOptions.Center);
            panel.gameObject.SetActive(false);
        }

        private Button Choice(float x, float y, UnityEngine.Events.UnityAction action, out TextMeshProUGUI label)
        {
            var (button, caption) = UiKit.Button(panel, font, x, y, 320, 42, action);
            UiKit.Round((Image)button.targetGraphic, 21);
            label = caption;
            return button;
        }

        /// <summary>Fills the screen from the current expedition state.</summary>
        public string Describe(EarthFreight freight, PlanetProgress progress, float playSeconds)
        {
            var text = new StringBuilder();
            text.AppendLine($"{Localization.Text("finale.mined")}:   {progress.MinedFraction * 100:F2} %   ({progress.RemovedCells} m³)");
            text.AppendLine($"{Localization.Text("ending.orbit")}:   {progress.OrbitFraction * 100:F2} %   ({progress.InOrbit / HarvestInventory.CubicMetre} m³)");
            text.AppendLine($"{Localization.Text("ending.credits")}:   {freight.Credits}");
            text.AppendLine($"{Localization.Text("ending.contracts")}:   {freight.Contracts.Completed} / {freight.Contracts.Count}");
            text.AppendLine($"{Localization.Text("ending.time")}:   {(int)(playSeconds / 3600)} h {(int)(playSeconds / 60 % 60)} min");
            return text.ToString();
        }

        /// <summary>Delivered volume per material (second column).</summary>
        public static string DescribeMaterials(EarthFreight freight)
        {
            var text = new StringBuilder();
            foreach (var material in freight.Program.Materials)
                text.AppendLine($"{material.Name}   <b>{freight.Delivered(material.Id) / HarvestInventory.CubicMetre} m³</b>");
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
                    stats.text = Describe(freight, mining.MeasureProgress(0), (float)mining.PlaySeconds);
                    materials.text = DescribeMaterials(freight);
                    credits.text = Localization.Text("ending.crew") + "\n\n" + Localization.Text("ending.title");
                    keepMining.text = Localization.Text("finale.keepMining");
                    toTitle.text = Localization.Text("finale.toTitle");
                    hint.text = UiText.Keys(Localization.Text("ending.continue"));
                    EventSystem.current?.SetSelectedGameObject(first.gameObject);
                }
            }
            if (!open) return;
            crawlOffset = Mathf.Repeat(crawlOffset + Time.unscaledDeltaTime * 18, 360);
            credits.rectTransform.anchoredPosition = new Vector2(0, -120 + crawlOffset);
        }
    }
}
