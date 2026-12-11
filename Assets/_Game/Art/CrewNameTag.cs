using TMPro;
using UnityEngine;

namespace PlanetHarvest.Art
{
    /// <summary>Name label over a crew avatar (planet and lobby room), always turned to the viewer.</summary>
    public static class CrewNameTag
    {
        /// <summary>A world-space label <paramref name="height"/> metres above the avatar's origin (its local up).</summary>
        public static TextMeshPro Create(Transform avatar, float height)
        {
            var tag = new GameObject("Name").AddComponent<TextMeshPro>();
            tag.transform.SetParent(avatar, false);
            tag.transform.localPosition = Vector3.up * height;
            tag.fontSize = 2.4f;
            tag.alignment = TextAlignmentOptions.Center;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.color = new Color(.92f, 1f, .95f);
            tag.outlineWidth = .2f;
            tag.outlineColor = new Color32(20, 16, 52, 255);
            tag.rectTransform.sizeDelta = new Vector2(6, 1);
            return tag;
        }

        /// <summary>Turns the label so the viewer reads it (the viewer's own up stays up).</summary>
        public static void Face(Transform tag, Transform viewer)
        {
            Vector3 away = tag.position - viewer.position;
            if (away.sqrMagnitude > 1e-4f) tag.rotation = Quaternion.LookRotation(away, viewer.up);
        }
    }
}
