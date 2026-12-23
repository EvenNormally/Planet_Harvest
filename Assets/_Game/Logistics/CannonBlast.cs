using PlanetHarvest.Art;
using PlanetHarvest.Voxel;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>Where the parts of the cannon are while a shot is shown (world space, handed over every frame).</summary>
    public readonly struct CannonPlace
    {
        /// <summary>Centre of the muzzle's mouth, barrel axis, deck centre, foot of the lowest barrel segment.</summary>
        public readonly Vector3 Muzzle, Up, Deck, Foot;
        /// <summary>Radius of bore and deck, height of a barrel segment, way the barrel has sunk into the breech (m).</summary>
        public readonly float Bore, DeckRadius, SegmentHeight, Sunk;
        public readonly VoxelPlanet Planet;

        public CannonPlace(Vector3 muzzle, Vector3 up, Vector3 deck, Vector3 foot, float bore, float deckRadius, float segmentHeight,
            float sunk, VoxelPlanet planet)
        {
            Muzzle = muzzle;
            Up = up;
            Deck = deck;
            Foot = foot;
            Bore = bore;
            DeckRadius = deckRadius;
            SegmentHeight = segmentHeight;
            Sunk = sunk;
            Planet = planet;
        }
    }

    /// <summary>
    /// What a shot of the orbital cannon looks like, following the <see cref="FiringSequence"/>: glowing coils climb the
    /// barrel, valves blow steam, then flash, pressure wave over deck and landscape, rain of embers, a column of smoke, the
    /// shell with its long tail, rings of cloud high up, a cooling muzzle and a flash in orbit. Every object, mesh and
    /// particle system is built once; a shot only moves and emits, so nothing is allocated while it plays. Driven by the
    /// replicated progress of the shot, so host and guests see the same.
    /// </summary>
    public sealed class CannonBlast : MonoBehaviour
    {
        /// <summary>Reach (m) of the light of a shot around the muzzle.</summary>
        public const float LightReach = 260;
        /// <summary>Speed (m/s) and end (m from the tower, along the ground) of the dust wave.</summary>
        public const float WaveSpeed = 62, WaveReach = 104;
        /// <summary>
        /// Things high in the sky are drawn at most this far from the camera, scaled so they look the same (the far plane
        /// lies at 1000 m and the haze would swallow them much earlier).
        /// </summary>
        public const float DrawDistance = 380;
        /// <summary>The shell leaves smoke up to this height (m above the muzzle).</summary>
        public const float TrailHeight = 300;
        private const float FireballSeconds = .6f, JetSeconds = .5f, WaveSeconds = .7f, StarSeconds = 1.6f, TrailStep = 6, WaveStep = 11;
        private const int WaveSpokes = 34, Valves = 6;
        /// <summary>Heights (m above the muzzle) at which the shell tears a ring into the haze.</summary>
        private static readonly float[] CloudHeights = { 110, 220 };

        private static readonly int GlowId = Shader.PropertyToID("_Glow"), TintId = Shader.PropertyToID("_Tint"), RingId = Shader.PropertyToID("_Ring"),
            LightId = Shader.PropertyToID("_PH_Blast"), LightColourId = Shader.PropertyToID("_PH_BlastColor");
        private static readonly Color Cold = new Color(.3f, .85f, 1f), Hot = new Color(1f, .6f, .22f), White = new Color(1f, .95f, .82f),
            Ember = new Color(.75f, .1f, .03f), Soot = new Color(.36f, .34f, .34f), Smoke = new Color(.68f, .66f, .63f),
            Steam = new Color(.9f, .92f, .94f), Dust = new Color(.66f, .58f, .46f);

        private ParticleSystem sparks, embers, smoke;
        private Material glow, dull, flareLight, ringLight;
        private Mesh mote, hoop, cone, quad;
        private MaterialPropertyBlock block;
        private Renderer[] coils;
        private Renderer lip, throat, fireball, jet, shell, tail, flare, halo, waveMouth, waveDeck;
        private bool running;
        private float lastAge, lastSince, lastHeight, steamDue, sparkDue, inflowDue, smokeDue, emberDue, trailDue;

        /// <summary>The shell of the last shot is still in sight (tests, screenshots).</summary>
        public bool ShellVisible => shell && shell.gameObject.activeSelf;
        /// <summary>Firing sequences begun so far.</summary>
        public int Shots { get; private set; }

        internal void Prepare()
        {
            block = new MaterialPropertyBlock();
            mote = Octahedron();
            hoop = Hoop();
            cone = Cone();
            quad = Quad();
            glow = FieldProps.Finish();
            glow.SetFloat(GlowId, 4f);
            dull = FieldProps.Finish();
            var light = Resources.Load<Shader>("CannonGlow");
            flareLight = new Material(light) { name = "Mündungslicht" };
            ringLight = new Material(light) { name = "Druckwelle" };
            ringLight.SetFloat(RingId, 1);
            sparks = Particles("Mündungsfeuer", glow, 700, false);
            embers = Particles("Glutregen", glow, 420, false);
            smoke = Particles("Pulverdampf", dull, 950, true);
            coils = new Renderer[SpaceElevatorRig.SegmentCount];
            for (int i = 0; i < coils.Length; i++) coils[i] = Part($"Ladering {i + 1}", hoop, glow);
            lip = Part("Glühende Mündung", hoop, glow);
            throat = Part("Glühendes Rohr", hoop, glow);
            jet = Part("Stichflamme", cone, glow);
            tail = Part("Leuchtspur", cone, glow);
            flare = Part("Mündungsblitz", quad, flareLight);
            halo = Part("Geschosslicht", quad, flareLight);
            waveMouth = Part("Druckwelle Mündung", quad, ringLight);
            waveDeck = Part("Druckwelle Deck", quad, ringLight);
            fireball = Ball("Feuerball");
            shell = Ball("Geschoss");
        }

        private Renderer Part(string name, Mesh mesh, Material material)
        {
            var part = new GameObject(name);
            part.transform.SetParent(transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            return Finish(part.AddComponent<MeshRenderer>(), material);
        }

        private Renderer Ball(string name)
        {
            var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name = name;
            ball.transform.SetParent(transform, false);
            Destroy(ball.GetComponent<Collider>());
            return Finish(ball.GetComponent<Renderer>(), glow);
        }

        private static Renderer Finish(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.gameObject.SetActive(false);
            return renderer;
        }

        private ParticleSystem Particles(string name, Material material, int max, bool grows)
        {
            var system = new GameObject(name).AddComponent<ParticleSystem>();
            system.transform.SetParent(transform, false);
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = false;
            // Runs from the button to the last smoke; it only shows what is emitted by hand.
            main.loop = true;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.maxParticles = max;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;
            var size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = grows ? new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .35f), new Keyframe(.35f, 1), new Keyframe(1, 0)))
                : new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, 0));
            if (grows)
            {
                // Smoke slows down quickly and hangs.
                var drag = system.limitVelocityOverLifetime;
                drag.enabled = true;
                drag.dampen = .08f;
                drag.limit = 1.5f;
            }
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = mote;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sharedMaterial = material;
            return system;
        }

        /// <summary>A firing sequence was started (counted once per shot, not when a running one is joined or loaded).</summary>
        public void Begin() => Shots++;

        /// <summary>Nothing is fired: everything of the last shot is put away.</summary>
        public void Rest()
        {
            if (!running) return;
            running = false;
            foreach (var coil in coils) Hide(coil);
            Hide(lip);
            Hide(throat);
            Hide(fireball);
            Hide(jet);
            Hide(shell);
            Hide(tail);
            Hide(flare);
            Hide(halo);
            Hide(waveMouth);
            Hide(waveDeck);
            // What still hangs in the air fades by itself.
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Darken();
        }

        /// <summary>
        /// Shows one moment of the firing sequence. <paramref name="fired"/> is true in the one frame in which the shot
        /// leaves the barrel; whoever joins later sees smoke, shell and glow of that moment but no second flash.
        /// </summary>
        public void Show(in FiringFrame frame, in CannonPlace place, float seconds, bool fired)
        {
            if (!sparks) return;
            if (!running || frame.Age < lastAge)
            {
                running = true;
                lastSince = frame.Since;
                lastHeight = frame.Height;
                steamDue = sparkDue = inflowDue = smokeDue = emberDue = trailDue = 0;
                sparks.Play();
                embers.Play();
                smoke.Play();
            }
            if (fired)
            {
                lastSince = 0;
                lastHeight = 0;
            }
            Vector3 up = place.Up, side = Perpendicular(up), other = Vector3.Cross(up, side);
            ShowCharge(frame, place, side, other, seconds);
            ShowMuzzle(frame, place);
            if (fired) Blast(place, side, other);
            var camera = Camera.main;
            Vector3 eye = camera ? camera.transform.position : place.Deck;
            ShowFlash(frame, place, side, eye);
            if (frame.Fired)
            {
                ShowSmoke(frame, place, side, other, seconds);
                ShowWave(frame, place, side, other);
                ShowShell(frame, place, side, other, eye, seconds);
            }
            else
            {
                Hide(shell);
                Hide(tail);
                Hide(halo);
            }
            lastAge = frame.Age;
            lastSince = frame.Since;
            lastHeight = frame.Height;
        }

        /// <summary>Coils that climb the barrel, steam from the valves, sparks at the charge, motes drawn into the muzzle.</summary>
        private void ShowCharge(in FiringFrame frame, in CannonPlace place, Vector3 side, Vector3 other, float seconds)
        {
            Vector3 up = place.Up;
            float radius = place.Bore * 1.22f;
            var upright = Quaternion.LookRotation(side, up);
            Color colour = frame.Charge < .6f ? Color.Lerp(Cold, Hot, frame.Charge / .6f) : Color.Lerp(Hot, White, (frame.Charge - .6f) / .4f);
            for (int i = 0; i < coils.Length; i++)
            {
                if (i >= frame.LitSegments) { Hide(coils[i]); continue; }
                // The topmost one flickers, those below burn steadily and brighter with the charge.
                float power = 1.5f + 3 * frame.Charge + (i == frame.Segment ? 1.5f * Mathf.Sin(frame.Age * 38) : 0);
                Place(coils[i], place.Foot + up * (place.SegmentHeight * (i + .5f) - place.Sunk), upright, new Vector3(radius, radius * 1.6f, radius));
                Paint(coils[i], colour, power);
            }
            for (int n = Due(ref steamDue, 55 * frame.Steam, seconds); n > 0; n--)
            {
                float a = (Random.Range(0, Valves) + .25f) / Valves * Mathf.PI * 2;
                Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                float height = Random.Range(0, Mathf.Max(1, frame.LitSegments)) * place.SegmentHeight + .6f;
                Emit(smoke, place.Foot + up * height + out_ * radius, out_ * Random.Range(12f, 26f) + up * Random.Range(1f, 7f),
                    Random.Range(.9f, 2f), Random.Range(.7f, 1.6f), Steam);
            }
            if (frame.Phase != FiringPhase.Charge) return;
            Vector3 head = place.Foot + up * (place.SegmentHeight * (frame.Segment + .5f));
            for (int n = Due(ref sparkDue, 12 + 60 * frame.Charge, seconds); n > 0; n--)
            {
                float a = Random.value * Mathf.PI * 2;
                Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(sparks, head + out_ * radius, out_ * Random.Range(3f, 10f) + up * Random.Range(-6f, 6f), Random.Range(.12f, .35f),
                    Random.Range(.25f, .6f), colour);
            }
            for (int n = Due(ref inflowDue, 160 * Mathf.Max(0, frame.Charge - .5f), seconds); n > 0; n--)
            {
                float a = Random.value * Mathf.PI * 2, life = Random.Range(.35f, .7f);
                Vector3 from = place.Muzzle + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * (place.Bore * Random.Range(1.8f, 3.6f)) +
                               up * Random.Range(0f, place.Bore * 2);
                Emit(sparks, from, (place.Muzzle - from) / life, Random.Range(.25f, .6f), life, Color.Lerp(Cold, White, Random.value));
            }
        }

        /// <summary>The muzzle's lip and bore glow with the charge and cool down slowly after the shot.</summary>
        private void ShowMuzzle(in FiringFrame frame, in CannonPlace place)
        {
            if (frame.Heat < .02f)
            {
                Hide(lip);
                Hide(throat);
                return;
            }
            Vector3 up = place.Up, mouth = place.Muzzle - up * place.Sunk;
            var upright = Quaternion.LookRotation(Perpendicular(up), up);
            Color colour = frame.Heat > .5f ? Color.Lerp(Hot, White, frame.Heat * 2 - 1) : Color.Lerp(Ember, Hot, frame.Heat * 2);
            Place(lip, mouth, upright, new Vector3(place.Bore * 1.03f, place.Bore * 2, place.Bore * 1.03f));
            Paint(lip, colour, 4.5f * frame.Heat);
            Place(throat, mouth - up * place.Bore * .5f, upright, new Vector3(place.Bore, place.Bore * 5, place.Bore));
            Paint(throat, colour, 5.5f * frame.Heat);
        }

        /// <summary>Fireball, jet of flame, flare, pressure waves and the light on everything around.</summary>
        private void ShowFlash(in FiringFrame frame, in CannonPlace place, Vector3 side, Vector3 eye)
        {
            Vector3 up = place.Up;
            float since = frame.Since, bore = place.Bore;
            float light = Mathf.Max(frame.Flash, .05f * frame.Heat);
            if (light > .004f)
            {
                Vector3 at = place.Muzzle + up * bore * 1.5f;
                Shader.SetGlobalVector(LightId, new Vector4(at.x, at.y, at.z, LightReach));
                Color colour = Color.Lerp(Hot, White, frame.Flash) * (5.5f * light);
                Shader.SetGlobalVector(LightColourId, new Vector4(colour.r, colour.g, colour.b, 1));
            }
            else Darken();
            if (frame.Flash > .01f)
            {
                float size = bore * (frame.Fired ? 34 * Mathf.Sqrt(frame.Flash) : 40 * frame.Flash);
                Vector3 at = place.Muzzle + up * bore * (frame.Fired ? 1.5f : .3f);
                Place(flare, at, Facing(at - eye, up), Vector3.one * size);
                Shine(flare, Color.Lerp(Hot, White, frame.Flash * .6f) * (frame.Fired ? 3.2f * frame.Flash : 8 * frame.Flash));
            }
            else Hide(flare);
            if (since >= 0 && since < FireballSeconds)
            {
                float u = since / FireballSeconds, size = u < .15f ? Mathf.Lerp(1, 5.2f, u / .15f) : 5.2f * Mathf.Sqrt(1 - (u - .15f) / .85f);
                Place(fireball, place.Muzzle + up * bore * (.8f + 3.2f * u), Quaternion.identity, Vector3.one * (bore * size));
                Paint(fireball, u < .3f ? Color.Lerp(White, Hot, u / .3f) : Color.Lerp(Hot, Ember, (u - .3f) / .7f), 5);
            }
            else Hide(fireball);
            if (since >= 0 && since < JetSeconds)
            {
                float u = since / JetSeconds, reach = u < .2f ? u / .2f : 1, thin = 1 - u * u;
                Place(jet, place.Muzzle, Quaternion.LookRotation(side, up), new Vector3(bore * .95f * thin, bore * 15 * reach, bore * .95f * thin));
                Paint(jet, Color.Lerp(White, Hot, u), 5);
            }
            else Hide(jet);
            if (since >= 0 && since < WaveSeconds)
            {
                float u = since / WaveSeconds, fade = (1 - u) * (1 - u), spread = 1 - (1 - u) * (1 - u);
                var flat = Quaternion.LookRotation(up, side);
                Place(waveMouth, place.Muzzle, flat, Vector3.one * Mathf.Lerp(bore * 2, 190, spread));
                Shine(waveMouth, White * (1.8f * fade));
                Place(waveDeck, place.Deck + up * 1.2f, flat, Vector3.one * Mathf.Lerp(bore * 3, place.DeckRadius * 4, spread));
                Shine(waveDeck, White * (1.2f * fade));
            }
            else
            {
                Hide(waveMouth);
                Hide(waveDeck);
            }
        }

        /// <summary>The moment the shot leaves the barrel: fire, embers, rings of smoke and dust from the deck.</summary>
        private void Blast(in CannonPlace place, Vector3 side, Vector3 other)
        {
            Vector3 up = place.Up, muzzle = place.Muzzle;
            float bore = place.Bore;
            // Embers rise with the blast and rain down around the cannon, towards the planet (never along world y).
            var pull = embers.forceOverLifetime;
            pull.enabled = true;
            pull.space = ParticleSystemSimulationSpace.World;
            pull.x = new ParticleSystem.MinMaxCurve(-up.x * 9);
            pull.y = new ParticleSystem.MinMaxCurve(-up.y * 9);
            pull.z = new ParticleSystem.MinMaxCurve(-up.z * 9);
            for (int i = 0; i < 150; i++)
            {
                float a = i * 2.39996f, r = Mathf.Sqrt((i + .5f) / 150) * bore;
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(sparks, muzzle + ring * r, up * Random.Range(45f, 170f) + ring * Random.Range(3f, 34f), Random.Range(1f, 3f),
                    Random.Range(.3f, .95f), i % 3 == 0 ? White : Hot);
            }
            for (int i = 0; i < 170; i++) Throw(place, side, other, 1);
            // Smoke ring rolling off the muzzle, and the first burst of the column.
            for (int i = 0; i < 88; i++)
            {
                float a = i / 88f * Mathf.PI * 2;
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(smoke, muzzle + ring * bore, ring * Random.Range(30f, 58f) + up * Random.Range(2f, 14f), Random.Range(4f, 8f),
                    Random.Range(3.5f, 6.5f), Color.Lerp(Smoke, Soot, Random.value * .5f));
            }
            for (int i = 0; i < 60; i++)
                Emit(smoke, muzzle + Random.insideUnitSphere * bore * .7f, up * Random.Range(10f, 90f) + Random.insideUnitSphere * 6,
                    Random.Range(3.5f, 7f), Random.Range(3f, 6f), Color.Lerp(Soot, Smoke, Random.value));
            // The pressure wave sweeps the deck.
            for (int i = 0; i < 96; i++)
            {
                float a = i / 96f * Mathf.PI * 2 + Random.Range(-.03f, .03f);
                Vector3 ring = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                Emit(smoke, place.Deck + ring * Random.Range(place.DeckRadius * .4f, place.DeckRadius * .7f) + up * .4f,
                    ring * Random.Range(24f, 46f) + up * Random.Range(.5f, 5f), Random.Range(1.6f, 3.4f), Random.Range(1.4f, 2.8f), Dust);
            }
        }

        /// <summary>One ember thrown out of the muzzle; <paramref name="force"/> 1 = by the blast itself.</summary>
        private void Throw(in CannonPlace place, Vector3 side, Vector3 other, float force)
        {
            float a = Random.value * Mathf.PI * 2;
            Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
            Emit(embers, place.Muzzle + out_ * (place.Bore * Random.value), place.Up * (Random.Range(8f, 42f) * force) + out_ * (Random.Range(2f, 19f) * force),
                Random.Range(.18f, .55f), Random.Range(3f, 8f), Random.value < .3f ? White : Hot);
        }

        /// <summary>The column over the muzzle and the last embers.</summary>
        private void ShowSmoke(in FiringFrame frame, in CannonPlace place, Vector3 side, Vector3 other, float seconds)
        {
            Vector3 up = place.Up;
            for (int n = Due(ref smokeDue, 26 * frame.Smoke, seconds); n > 0; n--)
                Emit(smoke, place.Muzzle + Random.insideUnitSphere * place.Bore * .6f - up * place.Bore * .4f,
                    up * Random.Range(14f, 70f) * (.35f + .65f * frame.Smoke) + Random.insideUnitSphere * 5, Random.Range(3f, 6.5f) * (.5f + .5f * frame.Smoke),
                    Random.Range(3.5f, 7f), Color.Lerp(Smoke, Soot, frame.Smoke * Random.value));
            for (int n = Due(ref emberDue, 45 * Mathf.Clamp01(1 - frame.Since / 4), seconds); n > 0; n--) Throw(place, side, other, .55f);
        }

        /// <summary>
        /// The dust wave runs outwards along the ground: rings around the tower, each raised when the front passes it, on
        /// the planet's surface below (directions turn with the planet's curvature).
        /// </summary>
        private void ShowWave(in FiringFrame frame, in CannonPlace place, Vector3 side, Vector3 other)
        {
            float start = place.DeckRadius + 3, from = place.DeckRadius + WaveSpeed * lastSince, to = place.DeckRadius + WaveSpeed * frame.Since;
            if (from > WaveReach) return;
            for (float arc = start; arc <= WaveReach; arc += WaveStep)
            {
                if (arc <= from || arc > to) continue;
                float strength = 1 - .6f * (arc - start) / (WaveReach - start);
                for (int i = 0; i < WaveSpokes; i++)
                {
                    float a = (i + Random.value) / WaveSpokes * Mathf.PI * 2;
                    Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    Vector3 at = Ground(place, out_, arc + Random.Range(-3f, 3f), out Vector3 up, out Vector3 along);
                    Emit(smoke, at + up * .5f, along * (Random.Range(26f, 48f) * strength) + up * Random.Range(1f, 7f), Random.Range(2.4f, 5f) * (.6f + .4f * strength),
                        Random.Range(1.6f, 3.4f), Dust);
                }
            }
        }

        /// <summary>Point on the planet's surface (or the sea) an arc away from the tower, with its up and outward directions.</summary>
        private static Vector3 Ground(in CannonPlace place, Vector3 out_, float arc, out Vector3 up, out Vector3 along)
        {
            up = place.Up;
            along = out_;
            var field = place.Planet ? place.Planet.Earth : null;
            if (field == null) return place.Deck + out_ * arc;
            Vector3 centre = place.Planet.transform.position, radial = place.Deck - centre;
            Vector3 axis = radial.normalized;
            Vector3 tangent = Vector3.ProjectOnPlane(out_, axis).normalized;
            float angle = arc / Mathf.Max(1, field.Radius), cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            up = axis * cos + tangent * sin;
            along = tangent * cos - axis * sin;
            float height = field.SurfaceRadius(place.Planet.transform.InverseTransformDirection(up));
            if (field.SeaIndex >= 0) height = Mathf.Max(height, field.WaterLevel);
            return centre + up * height;
        }

        /// <summary>The shell with its tail and halo, the smoke it leaves, rings of cloud, and the flash in orbit.</summary>
        private void ShowShell(in FiringFrame frame, in CannonPlace place, Vector3 side, Vector3 other, Vector3 eye, float seconds)
        {
            Vector3 up = place.Up, position = place.Muzzle + up * frame.Height;
            float drawn = Nearer(eye, ref position);
            if (frame.Phase == FiringPhase.Flight)
            {
                float flight = frame.Since / (FiringSequence.ArriveAt - FiringSequence.BlastAt);
                float size = Mathf.Lerp(place.Bore * 1.2f, 20, flight) * drawn;
                float length = Mathf.Min(frame.Height, 60 + 34 * frame.Since) * drawn;
                Place(shell, position, Quaternion.identity, Vector3.one * size);
                Paint(shell, White, 5);
                Place(tail, position, Quaternion.LookRotation(side, -up), new Vector3(size * .42f, length, size * .42f));
                Paint(tail, Hot, 4);
                Place(halo, position, Facing(position - eye, up), Vector3.one * (size * (6 + Mathf.Sin(frame.Age * 31))));
                Shine(halo, Hot * Mathf.Lerp(1.6f, .8f, flight));
                for (int n = Due(ref trailDue, 70, seconds); n > 0; n--)
                    Emit(sparks, position + Random.insideUnitSphere * (size * .4f), (-up * Random.Range(4f, 30f) + Random.insideUnitSphere * 5) * drawn,
                        Random.Range(.8f, 2.2f) * drawn, Random.Range(.5f, 1.4f), Hot);
            }
            else
            {
                Hide(shell);
                Hide(tail);
                float after = frame.Age - FiringSequence.ArriveAt;
                if (after < StarSeconds)
                {
                    // Arrival in orbit: a star flares up and fades.
                    float power = after < .12f ? after / .12f : Mathf.Pow(1 - (after - .12f) / (StarSeconds - .12f), 2);
                    Place(halo, position, Facing(position - eye, up), Vector3.one * (Vector3.Distance(eye, position) * .34f * Mathf.Sqrt(power)));
                    Shine(halo, White * (3.5f * power));
                }
                else Hide(halo);
                if (lastSince < FiringSequence.ArriveAt - FiringSequence.BlastAt)
                    for (int i = 0; i < 48; i++)
                        Emit(sparks, position, Random.onUnitSphere * Random.Range(12f, 34f), Random.Range(.8f, 2.2f), Random.Range(.7f, 1.8f), i % 2 == 0 ? White : Cold);
            }
            for (float height = (Mathf.Floor(lastHeight / TrailStep) + 1) * TrailStep; height <= Mathf.Min(frame.Height, TrailHeight); height += TrailStep)
                Emit(smoke, place.Muzzle + up * height + Random.insideUnitSphere * 1.5f, up * Random.Range(2f, 12f) + Random.insideUnitSphere * 4,
                    Random.Range(3.5f, 6f), Random.Range(5f, 9f), Color.Lerp(Smoke, Steam, Random.value));
            foreach (float height in CloudHeights)
            {
                if (height <= lastHeight || height > frame.Height) continue;
                for (int i = 0; i < 54; i++)
                {
                    float a = i / 54f * Mathf.PI * 2;
                    Vector3 out_ = side * Mathf.Cos(a) + other * Mathf.Sin(a);
                    Emit(smoke, place.Muzzle + up * height + out_ * 8, out_ * Random.Range(52f, 74f) + up * Random.Range(-3f, 3f), Random.Range(6f, 10f),
                        Random.Range(6f, 9f), Steam);
                }
            }
        }

        /// <summary>Moves a point beyond <see cref="DrawDistance"/> towards the eye; returns the scale that keeps its size in view.</summary>
        private static float Nearer(Vector3 eye, ref Vector3 point)
        {
            float distance = Vector3.Distance(eye, point);
            if (distance <= DrawDistance) return 1;
            float scale = DrawDistance / distance;
            point = eye + (point - eye) * scale;
            return scale;
        }

        /// <summary>Particles due in this frame at a rate per second (a long frame does not make up for all of them).</summary>
        private static int Due(ref float carry, float rate, float seconds)
        {
            carry += Mathf.Max(0, rate) * seconds;
            int count = (int)carry;
            carry -= count;
            return Mathf.Min(count, 14);
        }

        private static Vector3 Perpendicular(Vector3 up)
        {
            Vector3 side = Vector3.Cross(up, Mathf.Abs(up.y) > .9f ? Vector3.right : Vector3.up);
            return side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.forward;
        }

        private static Quaternion Facing(Vector3 direction, Vector3 up) =>
            direction.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(direction, up) : Quaternion.identity;

        private static void Place(Renderer part, Vector3 position, Quaternion rotation, Vector3 scale)
        {
            var t = part.transform;
            t.SetPositionAndRotation(position, rotation);
            t.localScale = scale;
            if (!part.gameObject.activeSelf) part.gameObject.SetActive(true);
        }

        private static void Hide(Renderer part)
        {
            if (part && part.gameObject.activeSelf) part.gameObject.SetActive(false);
        }

        /// <summary>Colour and glow of a solid part.</summary>
        private void Paint(Renderer part, Color colour, float power)
        {
            block.Clear();
            block.SetColor(TintId, colour);
            block.SetFloat(GlowId, power);
            part.SetPropertyBlock(block);
        }

        /// <summary>Colour times brightness of a light quad.</summary>
        private void Shine(Renderer part, Color colour)
        {
            block.Clear();
            block.SetColor(TintId, colour);
            part.SetPropertyBlock(block);
        }

        private static void Darken()
        {
            Shader.SetGlobalVector(LightId, Vector4.zero);
            Shader.SetGlobalVector(LightColourId, Vector4.zero);
        }

        private static void Emit(ParticleSystem system, Vector3 position, Vector3 velocity, float size, float lifetime, Color colour)
        {
            var emit = new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startSize = size, startLifetime = lifetime, startColor = colour,
                rotation3D = new Vector3(Random.value * 360, Random.value * 360, 0)
            };
            system.Emit(emit, 1);
        }

        private static Mesh Octahedron()
        {
            var points = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            int[] faces = { 0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5 };
            var vertices = new Vector3[faces.Length];
            var triangles = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = points[faces[i]] * .5f;
                triangles[i] = i;
            }
            return Build("Mündungsfunke", vertices, triangles, null);
        }

        /// <summary>Thin ring of radius 1 around local y.</summary>
        private static Mesh Hoop()
        {
            const int around = 48, section = 6;
            const float thickness = .032f;
            var vertices = new Vector3[around * section];
            var triangles = new int[around * section * 6];
            for (int i = 0; i < around; i++)
            for (int j = 0; j < section; j++)
            {
                float a = i * Mathf.PI * 2 / around, b = j * Mathf.PI * 2 / section, r = 1 + Mathf.Cos(b) * thickness;
                vertices[i * section + j] = new Vector3(Mathf.Sin(a) * r, Mathf.Sin(b) * thickness, Mathf.Cos(a) * r);
                int t = (i * section + j) * 6, i1 = (i + 1) % around, j1 = (j + 1) % section;
                triangles[t] = i * section + j;
                triangles[t + 1] = i1 * section + j;
                triangles[t + 2] = i1 * section + j1;
                triangles[t + 3] = i * section + j;
                triangles[t + 4] = i1 * section + j1;
                triangles[t + 5] = i * section + j1;
            }
            return Build("Ladering", vertices, triangles, null);
        }

        /// <summary>Cone with its base (radius 1) at the origin and its tip at y = 1.</summary>
        private static Mesh Cone()
        {
            const int sides = 18;
            var vertices = new Vector3[sides + 1];
            var triangles = new int[sides * 3];
            vertices[sides] = Vector3.up;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2 / sides;
                vertices[i] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                triangles[i * 3] = i;
                triangles[i * 3 + 1] = (i + 1) % sides;
                triangles[i * 3 + 2] = sides;
            }
            return Build("Stichflamme", vertices, triangles, null);
        }

        private static Mesh Quad() => Build("Lichtfläche",
            new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
            new[] { 0, 1, 2, 0, 2, 3 }, new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right });

        private static Mesh Build(string name, Vector3[] vertices, int[] triangles, Vector2[] uv)
        {
            var colours = new Color32[vertices.Length];
            for (int i = 0; i < colours.Length; i++) colours[i] = new Color32(255, 255, 255, 255);
            var mesh = new Mesh { name = name, vertices = vertices, colors32 = colours, triangles = triangles };
            if (uv != null) mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            Darken();
            Destroy(glow);
            Destroy(dull);
            Destroy(flareLight);
            Destroy(ringLight);
            Destroy(mote);
            Destroy(hoop);
            Destroy(cone);
            Destroy(quad);
        }
    }
}
