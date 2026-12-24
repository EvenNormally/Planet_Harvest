using PlanetHarvest.Art;
using PlanetHarvest.Logistics;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetHarvest.Station
{
    /// <summary>Where a crew member is. Values are save and network data: append only.</summary>
    public enum CrewLocation
    {
        Planet = 0,
        Station = 1
    }

    /// <summary>
    /// Teleporter pad: one at the landing base, one in the orbital station. Standing on it and pressing E sends the
    /// player to the other pad. A jump is shown by <see cref="TeleportPadRules"/>: a column of light with rising sparks on
    /// both pads; aboard, the rings of the station model rise out of the floor around the traveller and the lens opens, on
    /// the cannon deck the hovering ring speeds up. Only a picture, along the pad's own up axis; nothing is allocated while
    /// it runs.
    /// </summary>
    public sealed class TeleportPad : MonoBehaviour
    {
        public const float Radius = 1.45f;
        /// <summary>Ring and status light of the teleporter built into the space elevator deck (model v5).</summary>
        public const string DeckRing = "SE_Teleporter_Ring", DeckLamp = "SE_Teleporter_Lamp";
        /// <summary>Radius of the light column: inside the rings of both pads.</summary>
        private const float ColumnRadius = 1.22f;
        private const float SparkRate = 90;
        private static readonly int TintId = Shader.PropertyToID("_Tint");
        private static readonly Color Beam = new Color(.35f, .9f, 1f);

        // The hovering ring and light of the cannon deck and of the pad model.
        private Transform ring, lamp;
        private float spin;
        // The parts of the station model.
        private readonly Transform[] rings = new Transform[TeleportPadRules.RingCount];
        private readonly Vector3[] ringRest = new Vector3[TeleportPadRules.RingCount];
        private readonly float[] ringLift = new float[TeleportPadRules.RingCount], ringTurn = new float[TeleportPadRules.RingCount];
        private Transform iris;
        private float irisTurn;
        private Renderer[] lampLights = System.Array.Empty<Renderer>();

        private Renderer column;
        private float columnHeight;
        private Material columnLight, sparkLight;
        private Mesh sparkMesh;
        private ParticleSystem sparks;
        private float sparksDue;
        private MaterialPropertyBlock block;
        /// <summary>Share of the running show, or -1 at rest.</summary>
        private float show = -1;

        public CrewLocation Location { get; private set; }

        /// <summary>
        /// Builds the pad. <paramref name="existing"/> reuses a pad that is part of a bigger model; its ring and status
        /// light are found by <paramref name="ringName"/> and <paramref name="lampName"/>.
        /// </summary>
        public void Assemble(CrewLocation location, ModelLibrary models, Material finish, Transform existing = null,
            string ringName = null, string lampName = "Statusleuchte")
        {
            Location = location;
            var model = existing ? existing : models ? models.Spawn(GameModel.TeleportPad, transform, finish) : null;
            ring = ModelLibrary.Find(model, ringName ?? (existing ? "TeleporterRing" : "Ring"));
            lamp = ModelLibrary.Find(model, lampName);
            if (!model)
            {
                FieldProps.Part(transform, "Plattform", PrimitiveType.Cylinder, Vector3.up * .1f, new Vector3(2.9f, .1f, 2.9f),
                    new Color(.13f, .6f, .62f), finish);
                ring = FieldProps.Part(transform, "Ring", PrimitiveType.Cylinder, Vector3.up * 1.6f, new Vector3(2.2f, .02f, 2.2f),
                    new Color(.72f, .42f, 1f), finish).transform;
            }
            Effects(TeleportPadRules.DeckColumn);
        }

        /// <summary>
        /// Builds the pad of the station: rings, floor lens and status light are parts of the station model. A model without
        /// the rings (an older file, the stand-in) gets the pad model as before.
        /// </summary>
        public void Assemble(CrewLocation location, StationLayout layout, ModelLibrary models, Material finish)
        {
            float top = layout != null ? layout.PadTop.position.y - layout.Pad.position.y : 0;
            if (top < 1) top = TeleportPadRules.StationColumn;
            if (layout == null || !layout.HasPadRings)
            {
                Assemble(location, models, finish);
                columnHeight = top;
                return;
            }
            Location = location;
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = layout.PadRings[i];
                ringRest[i] = rings[i].localPosition;
            }
            iris = layout.PadIris;
            lampLights = layout.PadLamp;
            Effects(top);
        }

        /// <summary>The light column and its sparks: built once, dark until the first jump.</summary>
        private void Effects(float height)
        {
            columnHeight = height;
            if (column) return;
            block ??= new MaterialPropertyBlock();
            columnLight = ShotParts.Light("ShotVeil", "Teleporterlicht");
            column = FieldProps.Part(transform, "Lichtsäule", PrimitiveType.Cylinder, Vector3.zero, Vector3.one, Color.black, columnLight)
                .GetComponent<Renderer>();
            column.shadowCastingMode = ShadowCastingMode.Off;
            column.receiveShadows = false;
            column.enabled = false;
            sparkMesh = ShotParts.Octahedron("Teleporterfunke", new Vector3(.35f, 2.2f, .35f));
            sparkLight = ShotParts.Glowing(2.2f);
            sparks = ShotParts.Particles(transform, "Teleporterfunken", sparkMesh, sparkLight, 120, ShotParts.Drift.Fade);
            // The station flies on while they rise: they live in the frame of the pad, upright along its own axis.
            var main = sparks.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            sparks.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.Local;
        }

        /// <summary>True if a world position stands on the pad (feet within the ring, body up to 2.5 m above).</summary>
        public bool Contains(Vector3 world)
        {
            Vector3 local = transform.InverseTransformPoint(world);
            return local.y > -.6f && local.y < 2.6f && new Vector2(local.x, local.z).sqrMagnitude < Radius * Radius;
        }

        /// <summary>World pose a traveller arrives at: centre of the pad, capsule centre 1.15 m above, facing <paramref name="look"/>.</summary>
        public Pose Arrival(Vector3 look)
        {
            Vector3 up = transform.up;
            Vector3 forward = Vector3.ProjectOnPlane(look, up);
            if (forward.sqrMagnitude < 1e-4f) forward = transform.forward;
            return new Pose(transform.position + up * 1.2f, Quaternion.LookRotation(forward.normalized, up));
        }

        /// <summary>Starts the show of a jump (somebody leaves or arrives).</summary>
        public void Flash()
        {
            show = show < 0 ? 0 : TeleportPadRules.Resume(show);
            if (sparks && !sparks.isPlaying) sparks.Play();
        }

        private void Update()
        {
            float seconds = Time.deltaTime;
            if (show >= 0)
            {
                show += seconds / TeleportPadRules.Duration;
                if (show >= 1)
                {
                    show = -1;
                    if (sparks) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
            }
            float t = Mathf.Max(0, show), flash = TeleportPadRules.Flash(t);
            if (ring)
            {
                spin = Mathf.Repeat(spin + seconds * (40 + 600 * flash), 360);
                ring.localRotation = Quaternion.Euler(0, spin, 0);
                ring.localScale = Vector3.one * (1 + .25f * flash);
            }
            if (lamp) lamp.localScale = Vector3.one * (1 + .3f * Mathf.Sin(Time.time * 3) + flash);
            Rings(t, seconds);
            Shine(t, flash);
            if (show >= 0 && TeleportPadRules.Sparks(t)) Rise(seconds);
        }

        /// <summary>The rings of the station and the lens in its floor. They never grow: the traveller stands inside them.</summary>
        private void Rings(float t, float seconds)
        {
            for (int i = 0; i < rings.Length; i++)
            {
                float lift = TeleportPadRules.RingLift(i, t);
                if (!rings[i] || (lift <= 0 && ringLift[i] <= 0)) continue;
                // On time in a single jump; when a second one cuts in, the ring runs there instead of leaping.
                ringLift[i] = Mathf.MoveTowards(ringLift[i], lift, TeleportPadRules.LiftSpeed * seconds);
                ringTurn[i] = Mathf.Repeat(ringTurn[i] + TeleportPadRules.RingSpin(i, t) * seconds, 360);
                rings[i].localPosition = ringRest[i] + Vector3.up * ringLift[i];
                rings[i].localRotation = Quaternion.AngleAxis(ringTurn[i], Vector3.up);
            }
            float open = TeleportPadRules.Iris(t);
            if (!iris || (open <= 0 && irisTurn <= 0)) return;
            irisTurn = Mathf.MoveTowards(irisTurn, open, TeleportPadRules.IrisSpeed * seconds);
            iris.localRotation = Quaternion.AngleAxis(irisTurn, Vector3.up);
        }

        /// <summary>Status light and light column.</summary>
        private void Shine(float t, float flash)
        {
            if (lampLights.Length > 0)
            {
                Color light = Beam * TeleportPadRules.Lamp(Time.time, t);
                light.a = 1;
                foreach (var part in lampLights)
                {
                    if (!part) continue;
                    part.GetPropertyBlock(block);
                    block.SetColor(TintId, light);
                    part.SetPropertyBlock(block);
                }
            }
            if (!column) return;
            float strength = TeleportPadRules.Column(t);
            bool lit = strength > .002f;
            if (column.enabled != lit) column.enabled = lit;
            if (!lit) return;
            // Off the floor and below the lens, so the light never lies in a surface of the model.
            const float gap = .03f;
            float half = Mathf.Max(.1f, columnHeight * .5f - gap), wide = 2 * ColumnRadius * Mathf.Lerp(.6f, 1, strength);
            column.transform.localPosition = Vector3.up * (half + gap);
            column.transform.localScale = new Vector3(wide, half, wide);
            // Bright at its rim; from inside only the filling is seen, so the traveller keeps the view but for the flash.
            // The flash stays a coloured light: seen from two metres away a white one filled the whole picture.
            Color colour = Color.Lerp(Beam, Color.white, .25f * flash) * (strength * (1.15f + .55f * flash));
            colour.a = 1;
            ShotParts.Veil(block, column, colour, 1.6f, .12f + .22f * flash, .55f, 0);
        }

        /// <summary>Sparks rise in the column around the traveller and are gone before the ceiling.</summary>
        private void Rise(float seconds)
        {
            if (!sparks) return;
            for (int n = ShotParts.Due(ref sparksDue, SparkRate, seconds); n > 0; n--)
            {
                float angle = Random.value * Mathf.PI * 2, out_ = Random.Range(.75f, ColumnRadius - .08f), from = Random.Range(.05f, .9f);
                float speed = Random.Range(1.6f, 3.6f), life = Mathf.Min(Random.Range(.35f, .85f), (columnHeight - from - .15f) / speed);
                ShotParts.Drop(sparks, new Vector3(Mathf.Cos(angle) * out_, from, Mathf.Sin(angle) * out_), Vector3.up * speed,
                    Random.Range(.03f, .06f), life, Color.Lerp(Beam, Color.white, Random.value * .6f));
            }
        }

        private void OnDestroy()
        {
            if (columnLight) Destroy(columnLight);
            if (sparkLight) Destroy(sparkLight);
            if (sparkMesh) Destroy(sparkMesh);
        }
    }
}
