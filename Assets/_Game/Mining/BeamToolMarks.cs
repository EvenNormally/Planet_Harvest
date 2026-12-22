using PlanetHarvest.Art;
using PlanetHarvest.UI;
using UnityEngine;

namespace PlanetHarvest.Mining
{
    /// <summary>
    /// Lights of the mast tool: the remembered source, the outlet, inlet or port under the crosshair, and the beam a click
    /// on it would make. Three pooled pieces, created with the first use; moving them allocates nothing.
    /// </summary>
    internal sealed class BeamToolMarks
    {
        private static readonly int Tint = Shader.PropertyToID("_Tint");
        private const float LightSize = .45f, BeamWidth = .09f;

        private readonly Material finish = FieldProps.Finish();
        private readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        private readonly Renderer source, aimed, beam;

        public BeamToolMarks()
        {
            source = Piece("Quellenmarke", PrimitiveType.Sphere);
            aimed = Piece("Zielmarke", PrimitiveType.Sphere);
            beam = Piece("Strahlvorschau", PrimitiveType.Cylinder);
        }

        private Renderer Piece(string name, PrimitiveType shape)
        {
            var piece = FieldProps.Part(null, name, shape, Vector3.zero, Vector3.one * LightSize, UiKit.Cyan, finish);
            piece.SetActive(false);
            return piece.GetComponent<Renderer>();
        }

        /// <summary>The outlet the next mast draws from.</summary>
        public void Source(bool shown, Vector3 at) => Light(source, shown, at, UiKit.Cyan);

        /// <summary>What the crosshair rests on: mint = a click takes it, pink = refused.</summary>
        public void Aim(bool shown, Vector3 at, bool allowed) => Light(aimed, shown, at, allowed ? UiKit.Mint : UiKit.Pink);

        public void Beam(bool shown, Vector3 from, Vector3 to, bool allowed)
        {
            if (!Shown(beam, shown)) return;
            var t = beam.transform;
            float width = BeamWidth * (1 + .25f * Pulse);
            t.position = (from + to) * .5f;
            t.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            t.localScale = new Vector3(width, Vector3.Distance(from, to) * .5f, width);
            Colour(beam, allowed ? UiKit.Mint : UiKit.Pink);
        }

        public void Hide()
        {
            Shown(source, false);
            Shown(aimed, false);
            Shown(beam, false);
        }

        public void Destroy()
        {
            if (source) Object.Destroy(source.gameObject);
            if (aimed) Object.Destroy(aimed.gameObject);
            if (beam) Object.Destroy(beam.gameObject);
            if (finish) Object.Destroy(finish);
        }

        private static float Pulse => Mathf.Sin(Time.unscaledTime * 8);

        private void Light(Renderer piece, bool shown, Vector3 at, Color color)
        {
            if (!Shown(piece, shown)) return;
            piece.transform.position = at;
            piece.transform.localScale = Vector3.one * (LightSize * (1 + .15f * Pulse));
            Colour(piece, color);
        }

        private void Colour(Renderer piece, Color color)
        {
            block.SetColor(Tint, color);
            piece.SetPropertyBlock(block);
        }

        private static bool Shown(Renderer piece, bool shown)
        {
            if (!piece) return false;
            if (piece.gameObject.activeSelf != shown) piece.gameObject.SetActive(shown);
            return shown;
        }
    }
}
