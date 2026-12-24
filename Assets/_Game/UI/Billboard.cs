using System;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Keeps a world-space label facing the active camera (hopper filter labels); no allocation per frame.</summary>
    public sealed class Billboard : MonoBehaviour
    {
        private Camera view;

        private void LateUpdate()
        {
            if (!view || !view.isActiveAndEnabled) view = Camera.main;
            if (!view) return;
            Vector3 away = transform.position - view.transform.position;
            if (away.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(away, view.transform.up);
        }
    }

    /// <summary>
    /// One look for every sign in the world (hopper filters, link marks, containers): light text on the dark cut-corner
    /// plate of the UI kit, with a strip below in the colour of the state (mint, ochre, red, cyan) or of the material.
    /// The plate fits itself whenever the text mesh is built, so nothing runs per frame. The caller keeps position and
    /// rotation; plate and strip only follow the label they hang on.
    /// </summary>
    public static class WorldLabel
    {
        /// <summary>Font size of a free-standing sign (world units × 10).</summary>
        public const float FontSize = 3.4f;
        private const string PlateName = "Tafel", StripName = "Zustandskante";
        /// <summary>Size of the 9-slice corners in the world, relative to the sprite's own size.</summary>
        private const float PlateScale = .2f;
        private const float PadX = .16f, PadY = .1f, StripHeight = .035f;
        private static readonly Action<TMP_TextInfo> Fitting = Fit;
        private static Sprite line;

        /// <summary>Plain white area for the strip; it is only scaled, so it keeps straight ends.</summary>
        private static Sprite Line
        {
            get
            {
                if (line) return line;
                var white = Texture2D.whiteTexture;
                line = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect);
                line.name = "UI Leiste";
                return line;
            }
        }

        /// <summary>New sign under <paramref name="parent"/>, turned to the camera by a <see cref="Billboard"/>.</summary>
        public static TextMeshPro Create(Transform parent, string name, Vector3 local, Vector2 size, TextAlignmentOptions alignment)
        {
            var label = new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            label.transform.localPosition = local;
            label.fontSize = FontSize;
            label.alignment = alignment;
            label.rectTransform.sizeDelta = size;
            label.gameObject.AddComponent<Billboard>();
            Dress(label, .02f);
            return label;
        }

        /// <summary>
        /// New sign fixed to a wall instead of turning to the camera: read from the side <paramref name="facing"/> looks to
        /// (in the space of <paramref name="parent"/>). For rooms, where signs hang side by side and must not turn into
        /// each other. <paramref name="width"/> is where the text wraps.
        /// </summary>
        public static TextMeshPro CreateFixed(Transform parent, string name, Vector3 local, Quaternion facing, float width, float fontSize)
        {
            var label = new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false);
            // A text is read against its own +z.
            label.transform.SetLocalPositionAndRotation(local, facing * Quaternion.Euler(0, 180, 0));
            label.fontSize = fontSize;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.rectTransform.sizeDelta = new Vector2(width, fontSize * .3f);
            Dress(label, .02f);
            return label;
        }

        /// <summary>
        /// Gives a label the common look; safe to call again (copies of a dressed label keep their plate).
        /// <paramref name="depth"/> is how far the plate stands behind the text.
        /// </summary>
        public static void Dress(TextMeshPro label, float depth)
        {
            label.font = UiKit.Font;
            label.color = UiKit.Paper;
            var plate = Part(label, PlateName, UiKit.Plate, UiKit.Navy, 0);
            plate.drawMode = SpriteDrawMode.Sliced;
            plate.transform.localPosition = Vector3.forward * depth;
            plate.transform.localScale = Vector3.one * PlateScale;
            var strip = Part(label, StripName, Line, UiKit.Cyan, 1);
            strip.transform.localPosition = Vector3.forward * depth * .5f;
            label.sortingOrder = 2;
            label.OnPreRenderText -= Fitting;
            label.OnPreRenderText += Fitting;
            Show(label, !string.IsNullOrEmpty(label.text));
            label.SetAllDirty();
        }

        /// <summary>Writes the sign; an empty text hides it with its plate.</summary>
        public static void Write(TextMeshPro label, string text)
        {
            label.text = text;
            Show(label, !string.IsNullOrEmpty(text));
        }

        /// <summary>Colour of the strip: state of the thing or its material.</summary>
        public static void Accent(TextMeshPro label, Color colour)
        {
            var strip = label.transform.Find(StripName);
            if (strip && strip.TryGetComponent(out SpriteRenderer image) && image.color != colour) image.color = colour;
        }

        /// <summary>Name in bold, below it the state in smaller, quieter type.</summary>
        public static string TwoLines(string name, string state) =>
            "<b>" + name + "</b>\n<size=75%>" + UiKit.MutedTag + state + UiKit.EndTag + "</size>";

        private static SpriteRenderer Part(TextMeshPro label, string name, Sprite sprite, Color colour, int order)
        {
            var known = label.transform.Find(name);
            var image = known ? known.GetComponent<SpriteRenderer>() : new GameObject(name).AddComponent<SpriteRenderer>();
            if (!known)
            {
                image.transform.SetParent(label.transform, false);
                image.gameObject.layer = label.gameObject.layer;
            }
            image.sprite = sprite;
            image.color = colour;
            image.sortingOrder = order;
            return image;
        }

        private static void Show(TextMeshPro label, bool shown)
        {
            foreach (string part in Parts)
            {
                var found = label.transform.Find(part);
                if (found && found.gameObject.activeSelf != shown) found.gameObject.SetActive(shown);
            }
        }

        private static readonly string[] Parts = { PlateName, StripName };

        /// <summary>Lays plate and strip around the text that was just built.</summary>
        private static void Fit(TMP_TextInfo info)
        {
            var label = info.textComponent;
            if (!label || info.characterCount == 0) return;
            var plate = label.transform.Find(PlateName);
            var strip = label.transform.Find(StripName);
            if (!plate || !strip) return;
            Bounds text = label.textBounds;
            Vector2 size = new Vector2(text.size.x + PadX * 2, text.size.y + PadY * 2 + StripHeight);
            Vector2 centre = new Vector2(text.center.x, text.center.y - StripHeight * .5f);
            plate.localPosition = new Vector3(centre.x, centre.y, plate.localPosition.z);
            plate.GetComponent<SpriteRenderer>().size = size / PlateScale;
            // The strip ends before the cut corner at the lower right, like the light strip of a tile.
            float cut = PlateScale * .44f, width = Mathf.Max(.05f, size.x - cut - .08f);
            Vector2 drawn = Line.bounds.size;
            strip.localPosition = new Vector3(centre.x - cut * .5f, centre.y - size.y * .5f + StripHeight * 1.5f, strip.localPosition.z);
            strip.localScale = new Vector3(width / drawn.x, StripHeight / drawn.y, 1);
        }
    }
}
