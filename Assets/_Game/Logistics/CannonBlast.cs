using PlanetHarvest.Art;
using PlanetHarvest.Planets;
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
        /// <summary>Present water lines of the planet, or null.</summary>
        public readonly WaterLevels Water;

        public CannonPlace(Vector3 muzzle, Vector3 up, Vector3 deck, Vector3 foot, float bore, float deckRadius, float segmentHeight,
            float sunk, VoxelPlanet planet, WaterLevels water = null)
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
            Water = water;
        }

        /// <summary>Centre of the planet (without one: far below the deck).</summary>
        public Vector3 Centre => Planet ? Planet.transform.position : Deck - Up * 1000;
    }

    /// <summary>
    /// What a shot of the orbital cannon looks like, following the <see cref="FiringSequence"/>: glowing coils climb the
    /// barrel, valves blow steam, then flash, pressure wave over deck and landscape, rain of embers, a column of smoke, the
    /// shell with its long tail, rings of cloud high up, a cooling muzzle and a flash in orbit. How much of it there is
    /// follows the <see cref="ShotProfile"/>: more rings, a hole in the clouds, lightning on the barrel, a dust storm over
    /// the land, a ring of light across the sky; a stage of water leaves as a jet (<see cref="WaterShot"/>). Every object,
    /// mesh and particle system is built once; a shot only moves and emits, so nothing is allocated while it plays. Driven
    /// by the replicated progress of the shot, so host and guests see the same.
    /// </summary>
    public sealed class CannonBlast : MonoBehaviour
    {
        /// <summary>
        /// Things high in the sky are drawn at most this far from the camera, scaled so they look the same (the far plane
        /// lies at 1000 m and the haze would swallow them much earlier).
        /// </summary>
        public const float DrawDistance = 380;
        /// <summary>The shell leaves smoke up to this height (m above the muzzle).</summary>
        public const float TrailHeight = 300;
        private const float FireballSeconds = .6f, JetSeconds = .5f, RingSeconds = .7f, RingPause = .26f, StarSeconds = 1.6f, TrailStep = 6, WaveStep = 11;
        private const int MostSpokes = 72, Valves = 6, MostRings = 4, Bolts = 9, BoltShapes = 3;
        /// <summary>The dust wave climbs and falls this far (m) from one ring to the next; a higher wall stops it.</summary>
        private const int WaveClimb = 26, WaveFall = 140;
        /// <summary>Embers that fall out of the sky after the largest shot: from this second to that one.</summary>
        private const float EmberRainFrom = 1.4f, EmberRainTo = 10;
        /// <summary>Heights (m above the muzzle) at which the shell tears a ring into the haze.</summary>
        private static readonly float[] CloudHeights = { 110, 220 };

        private static readonly Color Cold = new Color(.3f, .85f, 1f), Soot = new Color(.36f, .34f, .34f), Smoke = new Color(.68f, .66f, .63f),
            Steam = new Color(.9f, .92f, .94f), Dust = new Color(.66f, .58f, .46f), Lightning = new Color(.62f, .82f, 1f);

        /// <summary>The glow of a shot from its hottest to its coldest.</summary>
        private readonly struct Fire
        {
            public readonly Color White, Hot, Ember;
            public Fire(Color white, Color hot, Color ember)
            {
                White = white;
                Hot = hot;
                Ember = ember;
            }
        }

        private static readonly Fire Powder = new Fire(new Color(1f, .95f, .82f), new Color(1f, .6f, .22f), new Color(.75f, .1f, .03f)),
            Tide = new Fire(new Color(.86f, .97f, 1f), new Color(.30f, .72f, 1f), new Color(.08f, .26f, .6f)),
            Heart = new Fire(new Color(1f, .88f, .7f), new Color(1f, .42f, .16f), new Color(.7f, .05f, .12f));

        private ParticleSystem sparks, embers, smoke;
        private Material glow, dull, flareLight, ringLight;
        private Mesh mote, puff, hoop, cone, quad, ball;
        private readonly Mesh[] boltShapes = new Mesh[BoltShapes];
        private MaterialPropertyBlock block;
        private Renderer[] coils;
        private readonly Renderer[] rings = new Renderer[MostRings], bolts = new Renderer[Bolts];
        private readonly float[] boltLeft = new float[Bolts];
        /// <summary>Per spoke of the dust wave: distance of the ground it ran over last from the planet's centre; below 0 = stopped.</summary>
        private readonly float[] front = new float[MostSpokes];
        private Renderer lip, throat, fireball, jet, shell, tail, flare, halo, ringDeck;
        private WaterShot water;
        private Fire fire = Powder;
        private bool running;
        private float lastAge, lastSince, lastHeight, steamDue, sparkDue, inflowDue, smokeDue, emberDue, trailDue, skyDue;

        /// <summary>The shell of the last shot is still in sight (tests, screenshots).</summary>
        public bool ShellVisible => shell && shell.gameObject.activeSelf;
        /// <summary>The jet of a water shot stands over the muzzle.</summary>
        public bool JetVisible => water && water.JetVisible;
        /// <summary>Where the picture is taken from while a camera cut replaces the player's view (light quads face it).</summary>
        public Vector3? Viewer { get; set; }
        /// <summary>Firing sequences begun so far.</summary>
        public int Shots { get; private set; }

        internal void Prepare()
        {
            block = new MaterialPropertyBlock();
            mote = ShotParts.Octahedron("Mündungsfunke", Vector3.one);
            puff = ShotParts.Puff();
            hoop = ShotParts.Hoop();
            cone = ShotParts.Cone();
            quad = ShotParts.Quad();
            ball = ShotParts.Ball(24, 12);
            for (int i = 0; i < BoltShapes; i++) boltShapes[i] = ShotParts.Bolt(71 + i);
            glow = ShotParts.Glowing(4);
            dull = FieldProps.Finish();
            flareLight = ShotParts.Light("CannonGlow", "Mündungslicht");
            ringLight = ShotParts.Light("CannonGlow", "Druckwelle");
            ringLight.SetFloat(ShotParts.RingId, 1);
            sparks = ShotParts.Particles(transform, "Mündungsfeuer", mote, glow, 2600, ShotParts.Drift.Fade);
            embers = ShotParts.Particles(transform, "Glutregen", mote, glow, 2400, ShotParts.Drift.Fade);
            smoke = ShotParts.Particles(transform, "Pulverdampf", puff, dull, 3600, ShotParts.Drift.Billow);
            coils = new Renderer[SpaceElevatorRig.SegmentCount];
            for (int i = 0; i < coils.Length; i++) coils[i] = Part($"Ladering {i + 1}", hoop, glow);
            for (int i = 0; i < bolts.Length; i++) bolts[i] = Part($"Blitz {i + 1}", boltShapes[i % BoltShapes], glow);
            lip = Part("Glühende Mündung", hoop, glow);
            throat = Part("Glühendes Rohr", hoop, glow);
            jet = Part("Stichflamme", cone, glow);
            tail = Part("Leuchtspur", cone, glow);
            flare = Part("Mündungsblitz", quad, flareLight);
            halo = Part("Geschosslicht", quad, flareLight);
            for (int i = 0; i < rings.Length; i++) rings[i] = Part($"Druckwelle Mündung {i + 1}", quad, ringLight);
            ringDeck = Part("Druckwelle Deck", quad, ringLight);
            fireball = Part("Feuerball", ball, glow);
            shell = Part("Geschoss", ball, glow);
            water = new GameObject("Wasserschuss").AddComponent<WaterShot>();
            water.transform.SetParent(transform, false);
            water.Prepare();
        }

        private Renderer Part(string name, Mesh mesh, Material material) => ShotParts.Part(transform, name, mesh, material);

        /// <summary>A firing sequence was started (counted once per shot, not when a running one is joined or loaded).</summary>
        public void Begin() => Shots++;

        /// <summary>Nothing is fired: everything of the last shot is put away.</summary>
        public void Rest()
        {
            if (!running) return;
            running = false;
            foreach (var coil in coils) ShotParts.Hide(coil);
            foreach (var bolt in bolts) ShotParts.Hide(bolt);
            foreach (var ring in rings) ShotParts.Hide(ring);
            ShotParts.Hide(lip);
            ShotParts.Hide(throat);
            ShotParts.Hide(fireball);
            ShotParts.Hide(jet);
            ShotParts.Hide(shell);
            ShotParts.Hide(tail);
            ShotParts.Hide(flare);
            ShotParts.Hide(halo);
            ShotParts.Hide(ringDeck);
            water.Rest();
            // What still hangs in the air fades by itself.
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            embers.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            smoke.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            ShotParts.Darken();
            ShotSky.Clear();
        }

        /// <summary>
        /// Shows one moment of the firing sequence. <paramref name="fired"/> is true in the one frame in which the shot
        /// leaves the barrel; whoever joins later sees smoke, shell and glow of that moment but no second flash.
        /// </summary>
        public void Show(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, float seconds, bool fired)
        {
            if (!sparks) return;
            fire = shot.Kind == ShotKind.Water ? Tide : shot.Kind == ShotKind.Core ? Heart : Powder;
            if (!running || frame.Age < lastAge)
            {
                running = true;
                lastSince = frame.Since;
                lastHeight = frame.Height;
                steamDue = sparkDue = inflowDue = smokeDue = emberDue = trailDue = skyDue = 0;
                ResetWave(place);
                sparks.Play();
                embers.Play();
                smoke.Play();
            }
            if (fired)
            {
                lastSince = 0;
                lastHeight = 0;
                ResetWave(place);
            }
            Vector3 up = place.Up, side = ShotParts.Perpendicular(up), other = Vector3.Cross(up, side);
            ShowCharge(frame, place, shot, side, other, seconds);
            ShowMuzzle(frame, place, shot);
            ShowBolts(frame, place, shot, side, other, seconds);
            if (fired) Blast(place, shot, side, other);
            var camera = Camera.main;
            Vector3 eye = Viewer ?? (camera ? camera.transform.position : place.Deck);
            ShowFlash(frame, place, shot, side, eye);
            ShowSky(frame, place, shot, eye);
            if (frame.Fired)
            {
                ShowSmoke(frame, place, shot, side, other, eye, seconds);
                ShowWave(frame, place, shot, side, other);
                ShowShell(frame, place, shot, side, other, eye, seconds);
                if (shot.Kind == ShotKind.Water) water.Show(frame.Since, place, shot, side, other, eye, seconds);
            }
            else
            {
                ShotParts.Hide(shell);
                ShotParts.Hide(tail);
                ShotParts.Hide(halo);
                water.Rest();
            }
            lastAge = frame.Age;
            lastSince = frame.Since;
            lastHeight = frame.Height;
        }

        /// <summary>Coils that climb the barrel, steam from the valves, sparks at the charge, motes drawn into the muzzle.</summary>
        private void ShowCharge(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, float seconds)
        {
            Vector3 up = place.Up;
            float radius = place.Bore * 1.22f, share = .6f + shot.Power;
            var upright = Quaternion.LookRotation(side, up);
            Color colour = frame.Charge < .6f ? Color.Lerp(Cold, fire.Hot, frame.Charge / .6f) : Color.Lerp(fire.Hot, fire.White, (frame.Charge - .6f) / .4f);
            for (int i = 0; i < coils.Length; i++)
            {
                if (i >= frame.LitSegments) { ShotParts.Hide(coils[i]); continue; }
                // The topmost one flickers, those below burn steadily and brighter with the charge.
                float power = 1.5f + 3 * frame.Charge * share + (i == frame.Segment ? 1.5f * Mathf.Sin(frame.Age * 38) : 0);
                ShotParts.Place(coils[i], place.Foot + up * (place.SegmentHeight * (i + .5f) - place.Sunk), upright,
                    new Vector3(radius, radius * (1.2f + shot.Power), radius));
                ShotParts.Paint(block, coils[i], colour, power);
            }
            for (int n = ShotParts.Due(ref steamDue, 55 * frame.Steam * share, seconds); n > 0; n--)
            {
                float a = (Random.Range(0, Valves) + .25f) / Valves * Mathf.PI * 2;
                Vector3 out_ = ShotParts.Around(side, other, a);
                float height = Random.Range(0, Mathf.Max(1, frame.LitSegments)) * place.SegmentHeight + .6f;
                ShotParts.Emit(smoke, place.Foot + up * height + out_ * radius, out_ * Random.Range(12f, 26f) * share + up * Random.Range(1f, 7f),
                    Random.Range(.9f, 2f) * share, Random.Range(.7f, 1.6f), Steam);
            }
            if (frame.Phase != FiringPhase.Charge) return;
            Vector3 head = place.Foot + up * (place.SegmentHeight * (frame.Segment + .5f));
            for (int n = ShotParts.Due(ref sparkDue, (12 + 60 * frame.Charge) * share, seconds); n > 0; n--)
            {
                Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                ShotParts.Emit(sparks, head + out_ * radius, out_ * Random.Range(3f, 10f) + up * Random.Range(-6f, 6f), Random.Range(.12f, .35f) * share,
                    Random.Range(.25f, .6f), colour);
            }
            for (int n = ShotParts.Due(ref inflowDue, 160 * Mathf.Max(0, frame.Charge - .5f) * (share + shot.Power), seconds, 24); n > 0; n--)
            {
                float life = Random.Range(.35f, .7f), reach = Random.Range(1.8f, 3.6f) * (1 + shot.Power);
                Vector3 from = place.Muzzle + ShotParts.Around(side, other, Random.value * Mathf.PI * 2) * (place.Bore * reach) +
                               up * Random.Range(0f, place.Bore * reach);
                ShotParts.Emit(sparks, from, (place.Muzzle - from) / life, Random.Range(.25f, .6f) * share, life, Color.Lerp(Cold, fire.White, Random.value));
            }
        }

        /// <summary>The muzzle's lip and bore glow with the charge and cool down after the shot, the slower the larger it was.</summary>
        private void ShowMuzzle(in FiringFrame frame, in CannonPlace place, in ShotProfile shot)
        {
            float heat = frame.Fired && shot.Grade >= ShotProfile.SecondRing ? Mathf.Pow(frame.Heat, 1 / (1 + shot.Power)) : frame.Heat;
            if (shot.Kind == ShotKind.Water && frame.Fired) heat *= .35f;
            if (heat < .02f)
            {
                ShotParts.Hide(lip);
                ShotParts.Hide(throat);
                return;
            }
            Vector3 up = place.Up, mouth = place.Muzzle - up * place.Sunk;
            var upright = Quaternion.LookRotation(ShotParts.Perpendicular(up), up);
            Color colour = heat > .5f ? Color.Lerp(fire.Hot, fire.White, heat * 2 - 1) : Color.Lerp(fire.Ember, fire.Hot, heat * 2);
            ShotParts.Place(lip, mouth, upright, new Vector3(place.Bore * 1.03f, place.Bore * 2, place.Bore * 1.03f));
            ShotParts.Paint(block, lip, colour, 4.5f * heat);
            ShotParts.Place(throat, mouth - up * place.Bore * .5f, upright, new Vector3(place.Bore, place.Bore * 5, place.Bore));
            ShotParts.Paint(block, throat, colour, 5.5f * heat);
        }

        /// <summary>Lightning along the barrel while a large charge builds up, and out of the muzzle with the shot.</summary>
        private void ShowBolts(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, float seconds)
        {
            float storm = shot.Grade < ShotProfile.Storm ? 0 : frame.Phase == FiringPhase.Charge ? Mathf.Clamp01((frame.Charge - .3f) / .6f)
                : frame.Fired ? Mathf.Clamp01(1 - frame.Since / 1.8f) : 0;
            for (int i = 0; i < bolts.Length; i++)
            {
                if (storm <= 0)
                {
                    boltLeft[i] = 0;
                    ShotParts.Hide(bolts[i]);
                    continue;
                }
                boltLeft[i] -= seconds;
                if (boltLeft[i] > 0) continue;
                if (Random.value > storm * (shot.Grade >= ShotProfile.Spectacle ? .85f : .5f))
                {
                    boltLeft[i] = Random.Range(.06f, .24f);
                    ShotParts.Hide(bolts[i]);
                    continue;
                }
                // With reduced motion the bolts stand instead of flickering.
                boltLeft[i] = Random.Range(.05f, .12f) * (UI.UiMotion.Reduced ? 8 : 1);
                Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                bool free = frame.Fired || i % 3 == 0;
                float length = Random.Range(12f, 24f) * Mathf.Sqrt(shot.Size) * (free ? 1.5f : 1);
                Vector3 from = free ? place.Muzzle + out_ * place.Bore
                    : place.Foot + place.Up * (Random.value * Mathf.Max(0, Vector3.Distance(place.Foot, place.Muzzle) - length)) + out_ * place.Bore * 1.35f;
                Vector3 along = free ? (place.Up * Random.Range(-.3f, 1.4f) + out_).normalized : (place.Up + out_ * Random.Range(-.02f, .25f)).normalized;
                ShotParts.Place(bolts[i], from, Quaternion.LookRotation(ShotParts.Perpendicular(along), along), Vector3.one * length);
                ShotParts.Paint(block, bolts[i], Lightning, 6);
            }
        }

        /// <summary>Fireball, jet of flame, flare, pressure waves and the light on everything around.</summary>
        private void ShowFlash(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 eye)
        {
            Vector3 up = place.Up;
            float since = frame.Since, bore = place.Bore, grow = shot.Size;
            bool wet = shot.Kind == ShotKind.Water;
            float flash = frame.Flash * (wet ? .5f : 1), light = Mathf.Max(flash, .05f * frame.Heat);
            if (light > .004f)
                ShotParts.Illuminate(place.Muzzle + up * bore * 1.5f, shot.LightReach,
                    Color.Lerp(fire.Hot, fire.White, frame.Flash) * (5.5f * light * (.7f + .8f * shot.Power)));
            else ShotParts.Darken();
            if (flash > .01f)
            {
                float size = bore * grow * (frame.Fired ? 34 * Mathf.Sqrt(flash) : 40 * flash);
                Vector3 at = place.Muzzle + up * bore * (frame.Fired ? 1.5f : .3f);
                ShotParts.Place(flare, at, ShotParts.Facing(at - eye, up), Vector3.one * size);
                ShotParts.Shine(block, flare, Color.Lerp(fire.Hot, fire.White, flash * .6f) * (frame.Fired ? 3.2f * flash : 8 * flash));
            }
            else ShotParts.Hide(flare);
            float ball = FireballSeconds * Mathf.Sqrt(grow);
            if (!wet && since >= 0 && since < ball)
            {
                float u = since / ball, size = u < .15f ? Mathf.Lerp(1, 5.2f, u / .15f) : 5.2f * Mathf.Sqrt(1 - (u - .15f) / .85f);
                ShotParts.Place(fireball, place.Muzzle + up * bore * grow * (.8f + 3.2f * u), Quaternion.identity, Vector3.one * (bore * grow * size * .5f));
                ShotParts.Paint(block, fireball, u < .3f ? Color.Lerp(fire.White, fire.Hot, u / .3f) : Color.Lerp(fire.Hot, fire.Ember, (u - .3f) / .7f), 5);
            }
            else ShotParts.Hide(fireball);
            float flame = JetSeconds * grow;
            if (!wet && since >= 0 && since < flame)
            {
                float u = since / flame, reach = u < .2f ? u / .2f : 1, thin = (1 - u * u) * Mathf.Sqrt(grow);
                ShotParts.Place(jet, place.Muzzle, Quaternion.LookRotation(side, up), new Vector3(bore * .95f * thin, bore * 15 * grow * reach, bore * .95f * thin));
                ShotParts.Paint(block, jet, Color.Lerp(fire.White, fire.Hot, u), 5);
            }
            else ShotParts.Hide(jet);
            // One ring of pressure after the other, each wider than the last.
            var flat = Quaternion.LookRotation(up, side);
            float length = RingSeconds * (.8f + .7f * shot.Power);
            for (int i = 0; i < rings.Length; i++)
            {
                float u = (since - i * RingPause) / length;
                if (i >= shot.Rings || since < 0 || u < 0 || u >= 1) { ShotParts.Hide(rings[i]); continue; }
                float fade = (1 - u) * (1 - u), spread = 1 - fade;
                ShotParts.Place(rings[i], place.Muzzle + up * bore * 3 * i, flat, Vector3.one * Mathf.Lerp(bore * 2, 190 * grow * (1 + .35f * i), spread));
                ShotParts.Shine(block, rings[i], fire.White * (1.8f * fade));
            }
            if (since >= 0 && since < length)
            {
                float u = since / length, fade = (1 - u) * (1 - u);
                ShotParts.Place(ringDeck, place.Deck + up * 1.2f, flat, Vector3.one * Mathf.Lerp(bore * 3, place.DeckRadius * 4 * grow, 1 - fade));
                ShotParts.Shine(block, ringDeck, fire.White * (1.2f * fade));
            }
            else ShotParts.Hide(ringDeck);
        }

        /// <summary>The sky answers a large shot: clouds torn open, a flash from horizon to horizon, a ring of light that runs across it.</summary>
        private static void ShowSky(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 eye)
        {
            // The finale paints its own sky.
            if (shot.Kind == ShotKind.Core) return;
            if (shot.Grade < ShotProfile.CameraCut || !frame.Fired)
            {
                ShotSky.Clear();
                return;
            }
            float since = frame.Since, open = Mathf.Clamp01((since - .8f) / 2.4f), shut = Mathf.Clamp01((since - 14) / 6);
            float hole = Mathf.Lerp(.12f, .46f, Mathf.InverseLerp(.4f, 1, shot.Power)) * (1 - (1 - open) * (1 - open)) * (1 - shut);
            float flash = shot.Grade < ShotProfile.Storm ? 0 : frame.Flash * (shot.Grade >= ShotProfile.Spectacle ? 1 : .5f) * (UI.UiMotion.Reduced ? .3f : 1);
            float run = Mathf.Clamp01((since - .25f) / 6.5f);
            float ring = shot.Grade >= ShotProfile.Spectacle && run > 0 && run < 1 ? 1.5f * Mathf.Pow(1 - run, 1.3f) : 0;
            ShotSky.Show(place.Muzzle + place.Up * 600 - eye, hole, run * 2.7f, ring, flash,
                0, shot.Kind == ShotKind.Water ? Tide.White : Color.Lerp(Powder.Hot, Powder.White, .5f));
        }

        /// <summary>The moment the shot leaves the barrel: fire, embers, rings of smoke and dust from the deck.</summary>
        private void Blast(in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other)
        {
            Vector3 up = place.Up, muzzle = place.Muzzle;
            float bore = place.Bore, grow = shot.Size, many = shot.Amount;
            bool wet = shot.Kind == ShotKind.Water;
            // Embers rise with the blast and rain down around the cannon, towards the planet (never along world y).
            ShotParts.Pull(embers, up, 9);
            if (wet) water.Burst(place, shot, side, other);
            else
            {
                int fires = Mathf.RoundToInt(150 * many);
                for (int i = 0; i < fires; i++)
                {
                    float r = Mathf.Sqrt((i + .5f) / fires) * bore;
                    Vector3 ring = ShotParts.Around(side, other, i * 2.39996f);
                    ShotParts.Emit(sparks, muzzle + ring * r, (up * Random.Range(45f, 170f) + ring * Random.Range(3f, 34f)) * Mathf.Sqrt(grow),
                        Random.Range(1f, 3f) * grow, Random.Range(.3f, .95f) * Mathf.Sqrt(grow), i % 3 == 0 ? fire.White : fire.Hot);
                }
                for (int i = Mathf.RoundToInt(170 * many); i > 0; i--) Throw(place, side, other, Mathf.Sqrt(grow));
            }
            Color light = wet ? Steam : Smoke, dark = wet ? Steam : Soot;
            // Smoke ring rolling off the muzzle, and the first burst of the column.
            int around = Mathf.RoundToInt(88 * Mathf.Sqrt(many));
            for (int i = 0; i < around; i++)
            {
                Vector3 ring = ShotParts.Around(side, other, i / (float)around * Mathf.PI * 2);
                ShotParts.Emit(smoke, muzzle + ring * bore, (ring * Random.Range(30f, 58f) + up * Random.Range(2f, 14f)) * grow, Random.Range(4f, 8f) * grow,
                    Random.Range(3.5f, 6.5f), Color.Lerp(light, dark, Random.value * .5f));
            }
            for (int i = Mathf.RoundToInt(60 * many); i > 0; i--)
                ShotParts.Emit(smoke, muzzle + Random.insideUnitSphere * bore * .7f, (up * Random.Range(10f, 90f) + Random.insideUnitSphere * 6) * Mathf.Sqrt(grow),
                    Random.Range(3.5f, 7f) * grow, Random.Range(3f, 6f), Color.Lerp(dark, light, Random.value));
            // The pressure wave sweeps the deck.
            around = Mathf.RoundToInt(96 * Mathf.Sqrt(many));
            for (int i = 0; i < around; i++)
            {
                Vector3 ring = ShotParts.Around(side, other, i / (float)around * Mathf.PI * 2 + Random.Range(-.03f, .03f));
                ShotParts.Emit(smoke, place.Deck + ring * Random.Range(place.DeckRadius * .4f, place.DeckRadius * .7f) + up * .4f,
                    ring * Random.Range(24f, 46f) * Mathf.Sqrt(grow) + up * Random.Range(.5f, 5f), Random.Range(1.6f, 3.4f) * Mathf.Sqrt(grow), Random.Range(1.4f, 2.8f),
                    wet ? Steam : Dust);
            }
        }

        /// <summary>One ember thrown out of the muzzle; <paramref name="force"/> 1 = by the blast itself.</summary>
        private void Throw(in CannonPlace place, Vector3 side, Vector3 other, float force)
        {
            Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
            ShotParts.Emit(embers, place.Muzzle + out_ * (place.Bore * Random.value), place.Up * (Random.Range(8f, 42f) * force) + out_ * (Random.Range(2f, 19f) * force),
                Random.Range(.18f, .55f) * Mathf.Max(1, force), Random.Range(3f, 8f), Random.value < .3f ? fire.White : fire.Hot);
        }

        /// <summary>The column over the muzzle, the last embers, and after the largest shot embers that fall out of the sky all around.</summary>
        private void ShowSmoke(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, Vector3 eye, float seconds)
        {
            Vector3 up = place.Up;
            bool wet = shot.Kind == ShotKind.Water;
            float grow = Mathf.Sqrt(shot.Size);
            // A jet leaves only a little steam behind.
            float rate = wet ? 8 * frame.Smoke : 26 * frame.Smoke * shot.Amount;
            for (int n = ShotParts.Due(ref smokeDue, rate, seconds); n > 0; n--)
                ShotParts.Emit(smoke, place.Muzzle + Random.insideUnitSphere * place.Bore * .6f - up * place.Bore * .4f,
                    (up * Random.Range(14f, 70f) * (.35f + .65f * frame.Smoke) + Random.insideUnitSphere * 5) * grow,
                    Random.Range(3f, 6.5f) * (.5f + .5f * frame.Smoke) * (wet ? 1 : shot.Size), Random.Range(3.5f, 7f),
                    wet ? Steam : Color.Lerp(Smoke, Soot, frame.Smoke * Random.value));
            if (wet) return;
            for (int n = ShotParts.Due(ref emberDue, 45 * shot.Amount * Mathf.Clamp01(1 - frame.Since / (4 * grow)), seconds); n > 0; n--)
                Throw(place, side, other, .55f * grow);
            if (shot.Grade < ShotProfile.Spectacle || frame.Since < EmberRainFrom || frame.Since > EmberRainTo) return;
            float dense = Mathf.Clamp01((frame.Since - EmberRainFrom) / 1.5f) * Mathf.Clamp01((EmberRainTo - frame.Since) / 3);
            for (int n = ShotParts.Due(ref skyDue, 260 * dense, seconds); n > 0; n--)
            {
                // Half of them round the cannon, half over the viewer, if they stand anywhere near.
                bool here = Random.value < .5f && (eye - place.Deck).sqrMagnitude < 400 * 400;
                Vector3 centre = here ? eye : place.Deck, high = here ? (eye - place.Centre).normalized : up;
                Vector3 from = centre + Vector3.ProjectOnPlane(Random.insideUnitSphere, high) * (here ? 45 : 120) + high * Random.Range(35f, 70f);
                ShotParts.Emit(embers, from, -high * Random.Range(5f, 12f) + Random.insideUnitSphere * 3, here ? Random.Range(.15f, .5f) : Random.Range(.6f, 1.8f), Random.Range(2.5f, 4.5f),
                    Random.value < .3f ? fire.White : fire.Hot);
            }
        }

        private void ResetWave(in CannonPlace place)
        {
            float deck = Vector3.Distance(place.Deck, place.Centre);
            for (int i = 0; i < front.Length; i++) front[i] = deck;
        }

        /// <summary>
        /// The dust wave runs outwards along the ground as it is now: rings around the tower, each raised when the front
        /// passes it. It follows the ground up and down, blows up a wall it cannot climb and ends there, and tears spray
        /// instead of dust off water.
        /// </summary>
        private void ShowWave(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other)
        {
            float start = place.DeckRadius + 3, speed = shot.WaveSpeed, end = shot.WaveReach, step = WaveStep * (1 + .8f * shot.Power);
            float from = place.DeckRadius + speed * lastSince, to = place.DeckRadius + speed * frame.Since;
            if (from > end) return;
            int spokes = Mathf.RoundToInt(Mathf.Lerp(28, MostSpokes, shot.Power));
            float grow = Mathf.Sqrt(shot.Size);
            for (float arc = start; arc <= end; arc += step)
            {
                if (arc <= from || arc > to) continue;
                float strength = 1 - .6f * (arc - start) / (end - start);
                for (int i = 0; i < spokes; i++)
                {
                    if (front[i] < 0) continue;
                    Vector3 out_ = ShotParts.Around(side, other, (i + Random.value * .8f) / spokes * Mathf.PI * 2);
                    var ground = Ground(place, out_, arc + Random.Range(-3f, 3f), ref front[i], out Vector3 at, out Vector3 up, out Vector3 along);
                    if (ground == Footing.None) continue;
                    if (ground == Footing.Wall)
                    {
                        ShotParts.Emit(smoke, at, up * Random.Range(14f, 34f) * strength - along * Random.Range(2f, 8f), Random.Range(3f, 6f) * grow,
                            Random.Range(2f, 4f), Dust);
                        front[i] = -1;
                        continue;
                    }
                    bool sea = ground == Footing.Water;
                    ShotParts.Emit(smoke, at + up * .5f, along * (Random.Range(26f, 48f) * strength * grow) + up * Random.Range(1f, 7f) * grow,
                        Random.Range(2.4f, 5f) * (.6f + .4f * strength) * grow, Random.Range(1.6f, 3.4f), sea ? Steam : Dust);
                    if (sea && i % 9 == 0) WaterRipples.Add(at, 2 + 2 * shot.Power);
                }
            }
        }

        private enum Footing { None, Ground, Water, Wall }

        /// <summary>
        /// Where the front of the wave stands an arc away from the tower: the solid ground nearest to the height it ran at
        /// last, or the water above it at its present level.
        /// </summary>
        private static Footing Ground(in CannonPlace place, Vector3 out_, float arc, ref float height, out Vector3 at, out Vector3 up, out Vector3 along)
        {
            up = place.Up;
            along = out_;
            at = place.Deck + out_ * arc;
            if (!place.Planet || place.Planet.Data == null) return Footing.Ground;
            var planet = place.Planet.transform;
            Vector3 centre = planet.position, radial = place.Deck - centre;
            Vector3 axis = radial.normalized, tangent = Vector3.ProjectOnPlane(out_, axis).normalized;
            float angle = arc / Mathf.Max(30, radial.magnitude);
            // Not round the back of what is left of a small planet.
            if (angle > 2.4f) return Footing.None;
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            up = axis * cos + tangent * sin;
            along = tangent * cos - axis * sin;
            Vector3 way = planet.InverseTransformDirection(up);
            float cell = place.Planet.CellSize, r = height;
            var data = place.Planet.Data;
            int climbed = 0;
            while (climbed < WaveClimb && data.IsSolid(Vector3Int.FloorToInt(way * r / cell))) { r += 1; climbed++; }
            bool found = climbed > 0;
            if (climbed >= WaveClimb)
            {
                at = centre + up * height;
                return Footing.Wall;
            }
            for (int fallen = 0; !found && fallen < WaveFall && r > 1; fallen++)
            {
                if (data.IsSolid(Vector3Int.FloorToInt(way * (r - 1) / cell))) found = true;
                else r -= 1;
            }
            if (WaterShot.OnWater(place.Water, way, out float line) && line > r && line < height + WaveClimb)
            {
                height = line;
                at = centre + up * line;
                return Footing.Water;
            }
            if (!found) return Footing.None;
            height = r;
            at = centre + up * r;
            return Footing.Ground;
        }

        /// <summary>The shell with its tail and halo, the smoke it leaves, rings of cloud, and the flash in orbit.</summary>
        private void ShowShell(in FiringFrame frame, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, Vector3 eye, float seconds)
        {
            Vector3 up = place.Up, position = place.Muzzle + up * frame.Height;
            float drawn = Nearer(eye, ref position), grow = shot.Size;
            bool solid = shot.Kind == ShotKind.Solid;
            // The heart of the planet flies with the finale (UI/FinaleStage), water as a jet.
            if (frame.Phase == FiringPhase.Flight && solid)
            {
                float flight = frame.Since / (FiringSequence.ArriveAt - FiringSequence.BlastAt);
                float size = Mathf.Lerp(place.Bore * 1.2f, 20 * grow, flight) * drawn;
                float length = Mathf.Min(frame.Height, (60 + 34 * frame.Since) * grow) * drawn;
                ShotParts.Place(shell, position, Quaternion.identity, Vector3.one * (size * .5f));
                ShotParts.Paint(block, shell, fire.White, 5);
                ShotParts.Place(tail, position, Quaternion.LookRotation(side, -up), new Vector3(size * .42f, length, size * .42f));
                ShotParts.Paint(block, tail, fire.Hot, 4);
                ShotParts.Place(halo, position, ShotParts.Facing(position - eye, up), Vector3.one * (size * (6 + Mathf.Sin(frame.Age * 31))));
                ShotParts.Shine(block, halo, fire.Hot * Mathf.Lerp(1.6f, .8f, flight));
                for (int n = ShotParts.Due(ref trailDue, 70 * Mathf.Sqrt(shot.Amount), seconds); n > 0; n--)
                    ShotParts.Emit(sparks, position + Random.insideUnitSphere * (size * .4f), (-up * Random.Range(4f, 30f) + Random.insideUnitSphere * 5) * drawn,
                        Random.Range(.8f, 2.2f) * drawn * grow, Random.Range(.5f, 1.4f), fire.Hot);
            }
            else
            {
                ShotParts.Hide(shell);
                ShotParts.Hide(tail);
                float after = frame.Age - FiringSequence.ArriveAt;
                if (after >= 0 && after < StarSeconds && shot.Kind != ShotKind.Core)
                {
                    // Arrival in orbit: a star flares up and fades.
                    float power = after < .12f ? after / .12f : Mathf.Pow(1 - (after - .12f) / (StarSeconds - .12f), 2);
                    ShotParts.Place(halo, position, ShotParts.Facing(position - eye, up),
                        Vector3.one * (Vector3.Distance(eye, position) * .34f * Mathf.Sqrt(grow) * Mathf.Sqrt(power)));
                    ShotParts.Shine(block, halo, fire.White * (3.5f * power));
                    if (lastSince < FiringSequence.ArriveAt - FiringSequence.BlastAt)
                        for (int i = Mathf.RoundToInt(48 * Mathf.Sqrt(shot.Amount)); i > 0; i--)
                            ShotParts.Emit(sparks, position, Random.onUnitSphere * Random.Range(12f, 34f) * Mathf.Sqrt(grow), Random.Range(.8f, 2.2f) * Mathf.Sqrt(grow),
                                Random.Range(.7f, 1.8f), i % 2 == 0 ? fire.White : Cold);
                }
                else ShotParts.Hide(halo);
            }
            if (shot.Kind == ShotKind.Water) return;
            float thick = Mathf.Sqrt(grow);
            for (float height = (Mathf.Floor(lastHeight / TrailStep) + 1) * TrailStep; height <= Mathf.Min(frame.Height, TrailHeight); height += TrailStep)
                ShotParts.Emit(smoke, place.Muzzle + up * height + Random.insideUnitSphere * 1.5f, up * Random.Range(2f, 12f) + Random.insideUnitSphere * 4,
                    Random.Range(3.5f, 6f) * thick, Random.Range(5f, 9f), Color.Lerp(Smoke, Steam, Random.value));
            foreach (float height in CloudHeights)
            {
                if (height <= lastHeight || height > frame.Height) continue;
                int puffs = Mathf.RoundToInt(54 * thick);
                for (int i = 0; i < puffs; i++)
                {
                    Vector3 out_ = ShotParts.Around(side, other, i / (float)puffs * Mathf.PI * 2);
                    ShotParts.Emit(smoke, place.Muzzle + up * height + out_ * 8, out_ * Random.Range(52f, 74f) * grow + up * Random.Range(-3f, 3f),
                        Random.Range(6f, 10f) * thick, Random.Range(6f, 9f), Steam);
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

        private void OnDestroy()
        {
            ShotParts.Darken();
            ShotSky.Clear();
            Destroy(glow);
            Destroy(dull);
            Destroy(flareLight);
            Destroy(ringLight);
            Destroy(mote);
            Destroy(puff);
            Destroy(hoop);
            Destroy(cone);
            Destroy(quad);
            Destroy(ball);
            foreach (var shape in boltShapes) Destroy(shape);
        }
    }
}
