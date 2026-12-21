using PlanetHarvest.Art;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.TestWorld
{
    /// <summary>Sign of a station: number and name over a post at the plot's edge, coloured by the station's state. Display only.</summary>
    public sealed class TestSign : MonoBehaviour
    {
        private const float Height = 4;
        private TestStation station;
        private TextMeshPro label;
        private StationState shown = (StationState)255;
        private int language = -1;

        public TestStation Station => station;
        public string Text => label ? label.text : string.Empty;

        internal static TestSign Create(TestStation station, StationKit kit)
        {
            var plot = station.Place;
            // Stations that share a plot stand side by side.
            int beside = 0;
            if (station.Plots.Count == 0) beside = 1 + station.Id[station.Id.Length - 1] % 4;
            Vector3 n = TestWorldLayout.Point(plot, beside * 3f, -plot.Radius + 1);
            Vector3 foot = kit.World(n * kit.Planet.Earth.SurfaceRadius(n));
            var sign = new GameObject("Schild " + station.Id).AddComponent<TestSign>();
            Vector3 up = kit.Up(foot);
            sign.transform.SetParent(kit.Planet.transform, false);
            sign.transform.SetPositionAndRotation(foot, Quaternion.FromToRotation(Vector3.up, up));
            sign.station = station;
            var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            post.name = "Pfosten";
            // No collider: a post must never refuse a building place or stop a vehicle.
            var collider = post.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            post.transform.SetParent(sign.transform, false);
            post.transform.localPosition = Vector3.up * (Height * .45f);
            post.transform.localScale = new Vector3(.12f, Height * .45f, .12f);
            sign.label = CrewNameTag.Create(sign.transform, Height);
            sign.label.fontSize = 7;
            sign.label.rectTransform.sizeDelta = new Vector2(14, 2);
            sign.label.gameObject.AddComponent<Billboard>();
            sign.Refresh();
            return sign;
        }

        /// <summary>Rewrites the text only when language or state changed.</summary>
        internal void Refresh()
        {
            if (language != Localization.Revision)
            {
                language = Localization.Revision;
                label.text = station.Id + "  " + Localization.Text(station.NameKey);
            }
            var state = station.Reserved ? StationState.Off : station.Report.State;
            if (state == shown) return;
            shown = state;
            label.color = Colour(state);
        }

        public static Color Colour(StationState state)
        {
            switch (state)
            {
                case StationState.Ok: return new Color(.45f, 1f, .5f);
                case StationState.Running: return new Color(1f, .85f, .3f);
                case StationState.Wrong: return new Color(1f, .38f, .3f);
                case StationState.Info: return new Color(.92f, 1f, .95f);
                default: return new Color(.65f, .7f, .72f);
            }
        }
    }
}
