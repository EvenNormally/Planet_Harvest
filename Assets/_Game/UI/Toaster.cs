using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Fixed message area below the compass: status messages (build results, teleports, scanner, crew) and
    /// celebrations queue up here, one at a time, and fade out. They never cover buttons or cards; the menus keep
    /// their own space free (bank, pause) because the area sits above every panel's top edge.
    /// </summary>
    public sealed class Toaster : MonoBehaviour
    {
        public const float Seconds = 2.6f, CelebrationSeconds = 3.5f;
        private readonly Queue<(string text, bool celebrate)> queue = new Queue<(string, bool)>();
        private RectTransform panel;
        private Image background;
        private TextMeshProUGUI label;
        private CanvasGroup group;
        private float until, shownAt;
        private string current;

        public string Current => panel && panel.gameObject.activeSelf ? current : null;
        public int Pending => queue.Count;

        /// <summary>True if <paramref name="text"/> is on screen or waiting in the queue.</summary>
        public bool Holds(string text)
        {
            if (Current == text) return true;
            foreach (var (queued, _) in queue) if (queued == text) return true;
            return false;
        }

        public static Toaster Create(RectTransform root, TMP_FontAsset font)
        {
            var host = new GameObject("Meldungen", typeof(RectTransform)).AddComponent<Toaster>();
            var area = (RectTransform)host.transform;
            area.SetParent(root, false);
            area.anchorMin = area.anchorMax = area.pivot = new Vector2(.5f, 1);
            area.anchoredPosition = new Vector2(0, -58);
            area.sizeDelta = Vector2.zero; // only the toast panel itself takes space
            host.panel = UiKit.Panel(area, "Meldung", new Vector2(420, 40), UiKit.Navy);
            host.panel.anchorMin = host.panel.anchorMax = host.panel.pivot = new Vector2(.5f, 1);
            host.panel.anchoredPosition = Vector2.zero;
            host.background = host.panel.GetComponent<Image>();
            UiKit.Round(host.background, 20);
            host.panel.gameObject.AddComponent<Punch>();
            host.label = UiKit.Label(host.panel, font, 0, 0, 400, 40, 18, UiKit.Paper, TextRole.Hint, true, TextAlignmentOptions.Center);
            var box = host.panel.gameObject.AddComponent<AutoBox>();
            box.Label = host.label;
            box.MinWidth = 220;
            box.MaxWidth = 620;
            box.MinHeight = 40;
            // The toast fades itself; the kit's panel fader would fight over the alpha.
            Destroy(host.panel.GetComponent<UiFader>());
            host.group = host.panel.GetComponent<CanvasGroup>();
            if (!host.group) host.group = host.panel.gameObject.AddComponent<CanvasGroup>();
            host.group.blocksRaycasts = false;
            host.group.interactable = false;
            host.panel.gameObject.SetActive(false);
            return host;
        }

        /// <summary>Queues a message; the same text right after itself is not repeated.</summary>
        public void Show(string text, bool celebrate)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (text == current && panel.gameObject.activeSelf && !celebrate) { until = Time.unscaledTime + Seconds; return; }
            // Celebrations jump the queue so a contract never waits behind build chatter.
            if (celebrate && queue.Count > 0)
            {
                var rest = queue.ToArray();
                queue.Clear();
                queue.Enqueue((text, true));
                foreach (var item in rest) queue.Enqueue(item);
            }
            else queue.Enqueue((text, celebrate));
            while (queue.Count > 4) queue.Dequeue();
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            if (panel.gameObject.activeSelf)
            {
                group.alpha = Mathf.Clamp01((until - now) / .35f) * Mathf.Clamp01((now - shownAt) / .12f);
                if (now < until) return;
                panel.gameObject.SetActive(false);
                current = null;
            }
            if (queue.Count == 0) return;
            var (text, celebrate) = queue.Dequeue();
            current = text;
            label.text = UiText.Keys(text);
            label.color = celebrate ? new Color32(30, 30, 70, 255) : UiKit.Paper;
            background.color = celebrate ? UiKit.Selection : UiKit.Navy;
            panel.gameObject.SetActive(true);
            // Stay between the left column and the contract card (330 + 22 + margin on each side).
            var box = panel.GetComponent<AutoBox>();
            float room = ((RectTransform)transform.parent).rect.width - 2 * 366;
            box.MaxWidth = Mathf.Clamp(room, 260, 620);
            box.MinWidth = Mathf.Min(220, box.MaxWidth);
            box.Fit();
            if (celebrate) panel.GetComponent<Punch>().Play();
            shownAt = now;
            until = now + (celebrate ? CelebrationSeconds : Seconds);
        }
    }
}
