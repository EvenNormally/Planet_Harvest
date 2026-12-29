using System.Collections.Generic;
using PlanetHarvest.Audio;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// Fixed message area below the compass: status messages (build results, teleports, scanner, crew) and
    /// celebrations queue up here, one at a time, and fade out. They never cover buttons or cards; the menus keep
    /// their own space free (bank, pause) because the area sits above every panel's top edge.
    /// <para>A message is a small dark plate with a coloured edge: mint = done, ochre = notice, red = refused or failed.
    /// The tone comes from the text itself (<see cref="ToneOf"/>), because messages arrive as finished sentences. Only a
    /// celebration fills the plate with ochre.</para>
    /// </summary>
    public sealed class Toaster : MonoBehaviour
    {
        public const float Seconds = 2.6f, CelebrationSeconds = 3.5f;
        private readonly Queue<(string text, bool celebrate)> queue = new Queue<(string, bool)>();
        private RectTransform panel;
        private Image background, edge;
        private TextMeshProUGUI label;
        private CanvasGroup group;
        private float until, shownAt;
        private string current;
        /// <summary>Tone of the message that waits to be heard, and the frame it came in.</summary>
        private ToastTone tone;
        private int toneFrame = -1;
        /// <summary>Sounds played up to the end of each of the last frames, the newest first.</summary>
        private readonly int[] played = new int[UiCues.CoverFrames];

        /// <summary>Room the HUD needs beside the messages: contract strip (300) left, status chips (330) right, margins.</summary>
        private const float SideRoom = 330 + 16 + 8;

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
            area.anchoredPosition = new Vector2(0, -46);
            area.sizeDelta = Vector2.zero; // only the toast panel itself takes space
            host.panel = UiKit.Panel(area, "Meldung", new Vector2(420, 32), UiKit.Navy);
            host.panel.anchorMin = host.panel.anchorMax = host.panel.pivot = new Vector2(.5f, 1);
            host.panel.anchoredPosition = Vector2.zero;
            host.background = host.panel.GetComponent<Image>();
            UiKit.Round(host.background, 12);
            // Coloured edge along the left side, clear of the cut corner on top; it grows with the plate.
            host.edge = UiKit.Box(host.panel, 0, 0, 3, 0, UiKit.Selection);
            host.edge.name = "Kante";
            var strip = host.edge.rectTransform;
            strip.anchorMin = Vector2.zero;
            strip.anchorMax = Vector2.up;
            strip.offsetMin = new Vector2(4, 5);
            strip.offsetMax = new Vector2(7, -10);
            host.panel.gameObject.AddComponent<Punch>();
            host.label = UiKit.Label(host.panel, font, 0, 0, 400, 32, 15, UiKit.Paper, TextRole.Hint, true, TextAlignmentOptions.Center);
            var box = host.panel.gameObject.AddComponent<AutoBox>();
            box.Label = host.label;
            box.MinWidth = 220;
            box.MaxWidth = 560;
            box.MinHeight = 32;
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
            var heard = celebrate ? ToastTone.Celebrate : ToneOf(text);
            tone = toneFrame < 0 ? heard : UiCues.Stronger(tone, heard);
            if (toneFrame < 0) toneFrame = Time.frameCount;
        }

        /// <summary>The messages of this frame come from a loaded state, nothing just happened: they are only read.</summary>
        public void Hush() => toneFrame = -1;

        /// <summary>
        /// A message is heard when it arrives, not when its turn comes, and one frame late: by then the larger sound of the
        /// same event has played, which says it already. Several messages at once are one sound.
        /// </summary>
        private void LateUpdate()
        {
            if (toneFrame >= 0 && Time.frameCount > toneFrame)
            {
                toneFrame = -1;
                UiSound.Toast(tone, played[played.Length - 1]);
            }
            for (int i = played.Length - 1; i > 0; i--) played[i] = played[i - 1];
            played[0] = SoundBoard.PlayedTotal;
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
            label.color = celebrate ? UiKit.OnBright : UiKit.Paper;
            background.color = celebrate ? UiKit.Selection : UiKit.Navy;
            edge.enabled = !celebrate;
            if (!celebrate) edge.color = ColorOf(ToneOf(text));
            panel.gameObject.SetActive(true);
            // Stay between the contract strip and the status chips, centred below the compass.
            var box = panel.GetComponent<AutoBox>();
            float room = ((RectTransform)transform.parent).rect.width - 2 * SideRoom;
            box.MaxWidth = Mathf.Clamp(room, 260, 620);
            box.MinWidth = Mathf.Min(220, box.MaxWidth);
            box.Fit();
            if (celebrate) panel.GetComponent<Punch>().Play();
            shownAt = now;
            until = now + (celebrate ? CelebrationSeconds : Seconds);
        }

        // ------------------------------------------------------------------ tone

        /// <summary>Messages that report something done; everything else that is no refusal is a notice.</summary>
        private static readonly string[] DoneKeys =
        {
            "build.built", "unload.done", "unload.sold", "unload.both", "hud.arrival", "msg.saved", "skill.bought", "tool.stageBought", "survey.found",
            "teleporter.arrived", "teleport.arrivedField", "place.ok", "station.bought", "station.boughtBundle", "tutorial.chapterDone"
        };
        /// <summary>Refusals outside the placement rules ("place.*") and the "...Failed" messages.</summary>
        private static readonly string[] RefusedKeys =
        {
            "teleport.blocked", "device.tooFar", "link.tooFar", "link.none", "demolish.none", "panel.nothingAimed", "panel.noUpgrade",
            "panel.displayOnly", "unload.nothing", "fire.loading", "fire.arm", "fire.held", "fire.inFlight", "fire.noStage", "stage.nothing", "dynamite.empty", "tool.overheat",
            "tool.tooHardAll", "tool.waterLocked", "tool.notCharged", "heavy.full", "hint.packFull", "capsule.full", "stage.full", "beam.licenseNeeded", "license.needed", "station.deskFar", "vehicle.buyAtWorkshop", "module.limit",
            "msg.dismountFirst", "bank.missing", "station.tool.locked", "alien.delivered", "bank.dynamiteFull"
        };
        private static readonly List<(string head, string tail, bool done)> tones = new List<(string, string, bool)>();
        private static int toneLanguage = -1;

        /// <summary>
        /// Tone of a message: compares it with the fixed beginning and end of the known texts. The list is built
        /// once per language; a text it does not know is a notice.
        /// </summary>
        private static ToastTone ToneOf(string text)
        {
            if (toneLanguage != Localization.Revision)
            {
                toneLanguage = Localization.Revision;
                tones.Clear();
                foreach (string key in DoneKeys) AddTone(key, true);
                foreach (string key in RefusedKeys) AddTone(key, false);
                foreach (var entry in Localization.All)
                    if ((entry.Key.StartsWith("place.", System.StringComparison.Ordinal) && entry.Key != "place.ok" && entry.Key != "place.sentToHost") ||
                        entry.Key.EndsWith("Failed", System.StringComparison.Ordinal)) AddTone(entry.Key, false);
            }
            foreach (var (head, tail, done) in tones)
                if (text.StartsWith(head, System.StringComparison.Ordinal) && text.EndsWith(tail, System.StringComparison.Ordinal))
                    return done ? ToastTone.Done : ToastTone.Refused;
            return ToastTone.Notice;
        }

        /// <summary>Edge colour of a message.</summary>
        private static Color32 ColorOf(ToastTone tone) =>
            tone == ToastTone.Done ? UiKit.Mint : tone == ToastTone.Refused ? UiKit.Pink : UiKit.Selection;

        private static void AddTone(string key, bool done)
        {
            string text = Localization.Text(key);
            int open = text.IndexOf('{'), close = text.LastIndexOf('}');
            string head = open < 0 ? text : text.Substring(0, open), tail = close < 0 ? string.Empty : text.Substring(close + 1);
            // Too little fixed text would match anything.
            if (head.Length + tail.Length >= 5) tones.Add((head, tail, done));
        }
    }
}
