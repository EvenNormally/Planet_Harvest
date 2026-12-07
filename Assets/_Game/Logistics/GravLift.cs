using PlanetHarvest.Art;
using PlanetHarvest.Planets.Placement;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// Grav lift that replaces a retracted ramp (ENTSCHEIDUNGEN.md #117): a tractor mast on the nearest level ground of
    /// the pit rim along the ramp axis and a violet beam to the connector. Players ride it with E in both directions
    /// (<see cref="GravLiftPath"/>). It follows from the platform depth and the terrain alone, so every client builds the
    /// same lift without network state; each client moves its own player.
    /// </summary>
    public sealed class GravLift
    {
        /// <summary>Capsule centre above the standing ground at both ends (m).</summary>
        public const float BodyHeight = 1.15f;
        /// <summary>Distance from an end within which E starts the ride (m).</summary>
        public const float UseRange = 2.4f;
        /// <summary>The deck end lies at least this far inside the first hinge (m).</summary>
        public const float DeckInset = 1.6f;
        /// <summary>The mast stands beside the landing so arriving players do not land in it (m).</summary>
        public const float MastSide = 1.8f;
        private static readonly Color Violet = new Color(.62f, .38f, .95f);
        private const float OrbHeight = 3.2f;

        public RampSet Ramp { get; }
        public bool Active { get; private set; }
        /// <summary>Rider body centre at the rim end (world, valid while active).</summary>
        public Vector3 GroundEnd { get; private set; }
        /// <summary>Rider body centre on the connector (world, valid while active).</summary>
        public Vector3 DeckEnd { get; private set; }

        private readonly Transform root, mast, beam, span, drop;
        private readonly Transform core;

        public GravLift(RampSet ramp, Transform parent, ModelLibrary models, Material finish)
        {
            Ramp = ramp;
            root = new GameObject($"Grav-Lift {ramp.Prefix}").transform;
            root.SetParent(parent, false);
            mast = new GameObject("Mast").transform;
            mast.SetParent(root, false);
            var model = models ? models.Spawn(GameModel.TractorMast, mast, finish) : null;
            core = model ? ModelLibrary.Find(model, "Strahlkern") : null;
            beam = FieldProps.Part(root, "Liftstrahl Säule", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Violet, finish).transform;
            span = FieldProps.Part(root, "Liftstrahl Bogen", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Violet, finish).transform;
            drop = FieldProps.Part(root, "Liftstrahl Mast", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Violet, finish).transform;
            root.gameObject.SetActive(false);
        }

        private static void Span(Transform part, Vector3 from, Vector3 to)
        {
            part.position = (from + to) * .5f;
            part.rotation = Quaternion.FromToRotation(Vector3.up, to - from);
            part.localScale = new Vector3(.16f, Vector3.Distance(from, to) * .5f, .16f);
        }

        public void Hide()
        {
            Active = false;
            if (root.gameObject.activeSelf) root.gameObject.SetActive(false);
        }

        /// <summary>Shows the lift with its rim landing (ramp frame) and places mast and beam.</summary>
        /// <param name="deckEndZ">Distance of the deck end from the tower axis: on the deck itself, because the connector
        /// beyond the platform rim may already lie in the pit wall.</param>
        public void Show(Vector3 landingFrame, float deckEndZ, Vector3 planetCentre, Vector3 planetForward, System.Func<Vector3, float?> frameProbe)
        {
            var g = Ramp.Geometry;
            Vector3 landing = Ramp.ToWorld(landingFrame);
            Vector3 up = (landing - planetCentre).normalized;
            GroundEnd = landing + up * BodyHeight;
            Vector3 deck = Ramp.ToWorld(new Vector3(0, g.Hinge.y, Mathf.Min(deckEndZ, g.Hinge.z - DeckInset)));
            DeckEnd = deck + (deck - planetCentre).normalized * BodyHeight;
            // Mast beside the landing, on the ground there (the probe gives its height above it).
            Vector3 side = landingFrame + Vector3.right * MastSide;
            float above = frameProbe(side) ?? 0;
            Vector3 foot = Ramp.ToWorld(side);
            foot -= (foot - planetCentre).normalized * above;
            Vector3 towards = Vector3.ProjectOnPlane(deck - foot, up);
            float yaw = towards.sqrMagnitude > 1e-4f ? Vector3.SignedAngle(Vector3.ProjectOnPlane(planetForward, up), towards, up) : 0;
            mast.SetPositionAndRotation(foot, PlacementService.Frame(foot, planetCentre, planetForward, yaw));
            Vector3 orb = core ? core.position : foot + up * OrbHeight;
            // The beam traces the ride (never through the pit wall): a column over the deck end, the span across at the
            // ride height, and down to the mast's orb.
            GravLiftPath.Corners(DeckEnd, GroundEnd, planetCentre, out var overDeck, out var overGround, Ramp.Up);
            Span(beam, deck + (deck - planetCentre).normalized * .3f, overDeck);
            Span(span, overDeck, overGround);
            Span(drop, overGround, orb);
            Active = true;
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }
    }
}
