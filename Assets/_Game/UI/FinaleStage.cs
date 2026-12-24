using PlanetHarvest.Logistics;
using PlanetHarvest.Progression;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>Where the last shot takes place (world space), fixed for one run of the scene.</summary>
    internal readonly struct FinaleSpot
    {
        /// <summary>Centre of the heart at the start, centre of the planet, foot of the barrel, muzzle, centre of the deck.</summary>
        public readonly Vector3 Heart, Centre, Foot, Muzzle, Deck;
        public readonly Vector3 Up, Side, Other;
        /// <summary>Radius of heart, bore and platform (m).</summary>
        public readonly float Radius, Bore, DeckRadius;

        public FinaleSpot(Vector3 heart, Vector3 centre, Vector3 foot, Vector3 muzzle, Vector3 deck, Vector3 up, Vector3 side, float radius, float bore,
            float deckRadius)
        {
            Heart = heart;
            Centre = centre;
            Foot = foot;
            Muzzle = muzzle;
            Deck = deck;
            Up = up;
            Side = side;
            Other = Vector3.Cross(up, side).normalized;
            Radius = radius;
            Bore = bore;
            DeckRadius = deckRadius;
        }

        /// <summary>Where the heart bursts.</summary>
        public Vector3 Burst => Muzzle + Up * FinaleStage.HeightAt(FinaleSequence.ShotSeconds + FinaleSequence.FlightSeconds);
    }

    /// <summary>
    /// Everything of the finale that is not the cannon: the heart of the planet on its way through the barrel into space,
    /// the clamps that grip it, the debris it drags along, its burst and the wave that comes back. A pure picture of
    /// <see cref="FinaleSequence"/>; built once per run on the stage "Finale", which takes everything with it when it goes.
    /// </summary>
    internal sealed class FinaleStage : MonoBehaviour
    {
        public const int Grips = 6;
        /// <summary>Visual heart radius relative to the voxel heart: covers the voxel surface completely.</summary>
        public const float CoverScale = 1.08f;
        /// <summary>Speed (m/s) and acceleration (m/s²) of the heart after the shot.</summary>
        public const float HeartSpeed = 30, HeartPush = 14;
        /// <summary>Shares of the swallowing after which the heart comes loose, and is inside the barrel.</summary>
        public const float LooseAt = .18f, InsideAt = .68f;
        /// <summary>Largest radius of fireball and blast wave (m).</summary>
        public const float FireRadius = 270, WaveRadius = 1500;
        /// <summary>The wave sweeps over the cannon this long after the start of its phase (s).</summary>
        public const float WaveArrives = .9f;
        private const int Arcs = 8, Bows = 3;

        private static readonly Color Glow = new Color(1f, .5f, .22f), Ember = new Color(.9f, .24f, .07f), Hot = new Color(1f, .9f, .72f),
            Deep = new Color(.95f, .16f, .10f),
            Grip = new Color(.35f, .9f, 1f), Rock = new Color(.36f, .30f, .28f), Dust = new Color(.62f, .55f, .47f), Nebula = new Color(.62f, .22f, .55f);

        private Material hot, dull, flareLight, ringLight, veil;
        private Mesh ball, mote, puff, hoop, tube, cone, quad;
        private readonly Mesh[] boltShapes = new Mesh[3];
        private MaterialPropertyBlock block;
        private Renderer heart, corona, halo, trail, band, fire, shock, cloud, star;
        private readonly Renderer[] grips = new Renderer[Grips], arcs = new Renderer[Arcs], bows = new Renderer[Bows];
        private readonly float[] arcLeft = new float[Arcs];
        private ParticleSystem debris, sparks, smoke;
        private float debrisDue, sparkDue, trailDue, meteorDue, windDue;
        private int gripped;
        private bool shattered;

        /// <summary>Where the heart is, and how large it is drawn (m).</summary>
        public Vector3 HeartAt { get; private set; }
        public float HeartSize { get; private set; }

        /// <summary>Second of the scene in which a clamp closes.</summary>
        public static float GripAt(int index) => FinaleSequence.ClampSeconds * (.22f + .11f * index);

        /// <summary>Height of the heart above the muzzle some seconds after the shot (m).</summary>
        public static float HeightAt(float since) => since <= 0 ? 0 : HeartSpeed * since + HeartPush * since * since;

        public void Prepare()
        {
            block = new MaterialPropertyBlock();
            ball = ShotParts.Ball();
            mote = ShotParts.Octahedron("Trümmer", new Vector3(1, .8f, .9f));
            puff = ShotParts.Puff();
            hoop = ShotParts.Hoop();
            tube = ShotParts.Tube(10, 1);
            cone = ShotParts.Cone();
            quad = ShotParts.Quad();
            for (int i = 0; i < boltShapes.Length; i++) boltShapes[i] = ShotParts.Bolt(311 + i);
            hot = ShotParts.Glowing(4);
            dull = Art.FieldProps.Finish();
            flareLight = ShotParts.Light("CannonGlow", "Herzlicht");
            ringLight = ShotParts.Light("CannonGlow", "Explosionsring");
            ringLight.SetFloat(ShotParts.RingId, 1);
            veil = ShotParts.Light("ShotVeil", "Explosion");
            heart = ShotParts.Part(transform, "Planetenherz", ball, hot);
            corona = ShotParts.Part(transform, "Herzglut", ball, veil);
            halo = ShotParts.Part(transform, "Herzschein", quad, flareLight);
            trail = ShotParts.Part(transform, "Herzschweif", cone, hot);
            band = ShotParts.Part(transform, "Herzschein am Rohr", hoop, hot);
            fire = ShotParts.Part(transform, "Kernexplosion", ball, veil);
            shock = ShotParts.Part(transform, "Explosionswelle", ball, veil);
            cloud = ShotParts.Part(transform, "Explosionswolke", ball, veil);
            star = ShotParts.Part(transform, "Explosionslicht", quad, flareLight);
            for (int i = 0; i < Grips; i++) grips[i] = ShotParts.Part(transform, $"Klammerstrahl {i + 1}", tube, hot);
            for (int i = 0; i < Arcs; i++) arcs[i] = ShotParts.Part(transform, $"Herzblitz {i + 1}", boltShapes[i % boltShapes.Length], hot);
            for (int i = 0; i < Bows; i++) bows[i] = ShotParts.Part(transform, $"Explosionsring {i + 1}", quad, ringLight);
            debris = ShotParts.Particles(transform, "Trümmerstrom", mote, dull, 1600, ShotParts.Drift.Fade);
            sparks = ShotParts.Particles(transform, "Herzfunken", mote, hot, 2600, ShotParts.Drift.Fade);
            smoke = ShotParts.Particles(transform, "Finale-Staub", puff, dull, 1400, ShotParts.Drift.Billow);
            debris.Play();
            sparks.Play();
            smoke.Play();
        }

        /// <summary>Shows one moment; <paramref name="seconds"/> since the last one.</summary>
        public void Show(FinaleSequence sequence, in FinaleSpot spot, Vector3 eye, float seconds)
        {
            PlaceHeart(sequence, spot);
            ShowHeart(sequence, spot, eye, seconds);
            ShowGrips(sequence, spot);
            ShowArcs(sequence, spot, seconds);
            ShowDebris(sequence, spot, seconds);
            ShowBurst(sequence, spot, eye);
            ShowWave(sequence, spot, eye, seconds);
            Light(sequence, spot);
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        /// <summary>The way of the heart: out of its chamber into the barrel, up to the muzzle, out into space.</summary>
        private void PlaceHeart(FinaleSequence sequence, in FinaleSpot spot)
        {
            float t = sequence.PhaseProgress, whole = spot.Radius * CoverScale, slim = spot.Bore * .92f;
            float beat = .5f + .5f * Mathf.Sin(sequence.TotalElapsed * Mathf.Lerp(5, 21, sequence.TotalElapsed / FinaleSequence.StartOf(FinalePhase.Shot)));
            switch (sequence.Phase)
            {
                case FinalePhase.Clamp:
                    HeartAt = spot.Heart;
                    HeartSize = whole * (1 + .015f * beat);
                    break;
                case FinalePhase.Swallow:
                    if (t < LooseAt)
                    {
                        // It resists: trembles and swells before it comes loose.
                        float pull = t / LooseAt;
                        HeartAt = spot.Heart + (spot.Side * Mathf.Sin(t * 260) + spot.Other * Mathf.Cos(t * 310)) * (.35f * pull);
                        HeartSize = whole * (1 + .05f * pull + .03f * beat);
                    }
                    else if (t < InsideAt)
                    {
                        float rise = (t - LooseAt) / (InsideAt - LooseAt);
                        HeartAt = Vector3.LerpUnclamped(spot.Heart, spot.Foot, rise * rise);
                        HeartSize = Mathf.Lerp(whole * 1.05f, slim, Smooth(rise * 1.05f));
                    }
                    else
                    {
                        HeartAt = Vector3.LerpUnclamped(spot.Foot, spot.Muzzle - spot.Up * spot.Bore * .8f, Smooth((t - InsideAt) / (1 - InsideAt)));
                        HeartSize = slim;
                    }
                    break;
                case FinalePhase.Overload:
                    HeartAt = spot.Muzzle + spot.Up * (spot.Bore * (.12f * beat - .8f + .25f * t));
                    HeartSize = slim * (1 + .06f * beat * t);
                    break;
                case FinalePhase.Shot:
                case FinalePhase.Flight:
                    float since = Mathf.Max(0, sequence.SinceShot);
                    HeartAt = spot.Muzzle + spot.Up * HeightAt(since);
                    HeartSize = Mathf.Lerp(slim, spot.Radius * .95f, Smooth(since / 1.6f)) * (1 + .03f * beat);
                    // The last second it falls into itself.
                    if (sequence.SinceBurst > -1.1f) HeartSize *= Mathf.Lerp(1, .22f, Smooth((sequence.SinceBurst + 1.1f) / 1.05f));
                    break;
                default:
                    HeartAt = spot.Burst;
                    HeartSize = 0;
                    break;
            }
        }

        private void ShowHeart(FinaleSequence sequence, in FinaleSpot spot, Vector3 eye, float seconds)
        {
            if (sequence.Phase >= FinalePhase.Explosion)
            {
                ShotParts.Hide(heart);
                ShotParts.Hide(corona);
                ShotParts.Hide(halo);
                ShotParts.Hide(trail);
                ShotParts.Hide(band);
                return;
            }
            float strain = Mathf.Clamp01(sequence.TotalElapsed / FinaleSequence.StartOf(FinalePhase.Shot));
            float dying = Mathf.Clamp01(1 + sequence.SinceBurst / 1.1f), pulse = .5f + .5f * Mathf.Sin(sequence.TotalElapsed * 6);
            Color colour = Color.Lerp(Ember, Hot, Mathf.Max(strain * strain * .35f, dying)), shine = Color.Lerp(Glow, Hot, dying);
            ShotParts.Place(heart, HeartAt, Quaternion.AngleAxis(sequence.TotalElapsed * 14, spot.Up), Vector3.one * HeartSize);
            ShotParts.Paint(block, heart, colour, .5f + .35f * pulse + .7f * strain * strain + 5 * dying);
            ShotParts.Place(corona, HeartAt, heart.transform.rotation, Vector3.one * (HeartSize * (1.03f + .02f * pulse)));
            // Molten clouds roll over the surface.
            ShotParts.Veil(block, corona, Color.Lerp(Deep, Glow, .4f + .6f * pulse) * (.9f + .8f * strain + 2 * dying), 3, .8f, 1, 0);
            // Inside the barrel only its light is seen.
            float open = sequence.Phase == FinalePhase.Swallow && sequence.PhaseProgress > InsideAt ? .35f : 1;
            ShotParts.Place(halo, HeartAt, ShotParts.Facing(HeartAt - eye, spot.Up), Vector3.one * (HeartSize * (5 + pulse) * (1 + 1.5f * dying)));
            ShotParts.Shine(block, halo, shine * (open * (.55f + .5f * strain + 2.2f * dying)));
            // Outside the barrel a glowing band climbs with it.
            if (sequence.Phase == FinalePhase.Swallow && sequence.PhaseProgress > InsideAt)
            {
                float wide = spot.Bore * 1.28f;
                ShotParts.Place(band, HeartAt, Quaternion.LookRotation(spot.Side, spot.Up), new Vector3(wide, spot.Bore * 22, wide));
                ShotParts.Paint(block, band, Glow, 3 + 1.5f * pulse);
                for (int n = ShotParts.Due(ref sparkDue, 160, seconds); n > 0; n--)
                {
                    Vector3 out_ = ShotParts.Around(spot.Side, spot.Other, Random.value * Mathf.PI * 2);
                    ShotParts.Emit(sparks, HeartAt + out_ * wide, out_ * Random.Range(3f, 12f) + spot.Up * Random.Range(-4f, 14f), Random.Range(.2f, .7f),
                        Random.Range(.4f, 1.1f), Glow);
                }
            }
            else ShotParts.Hide(band);
            float since = sequence.SinceShot;
            if (since <= 0) { ShotParts.Hide(trail); return; }
            float length = Mathf.Min(HeightAt(since), 60 + 45 * since) * (1 - .8f * dying);
            ShotParts.Place(trail, HeartAt, Quaternion.LookRotation(spot.Side, -spot.Up), new Vector3(HeartSize * .5f, length, HeartSize * .5f));
            ShotParts.Paint(block, trail, Color.Lerp(Deep, Glow, .35f), 1.6f);
            for (int n = ShotParts.Due(ref trailDue, 150, seconds, 20); n > 0; n--)
                ShotParts.Emit(sparks, HeartAt + Random.onUnitSphere * HeartSize * .9f, spot.Up * Random.Range(10f, 90f) + Random.insideUnitSphere * 22,
                    Random.Range(.8f, 3.2f), Random.Range(.8f, 2.4f), Random.value < .3f ? Hot : Glow);
        }

        /// <summary>Six beams shoot out of the platform's rim and close on the heart, one after the other.</summary>
        private void ShowGrips(FinaleSequence sequence, in FinaleSpot spot)
        {
            float now = sequence.TotalElapsed, let = FinaleSequence.ClampSeconds + FinaleSequence.SwallowSeconds * InsideAt;
            for (int i = 0; i < Grips; i++)
            {
                float reach = Mathf.Clamp01((now - GripAt(i) + .28f) / .28f), hold = 1 - Mathf.Clamp01((now - let) / .4f);
                if (reach <= 0 || hold <= 0) { ShotParts.Hide(grips[i]); continue; }
                Vector3 out_ = ShotParts.Around(spot.Side, spot.Other, (i + .5f) / Grips * Mathf.PI * 2);
                Vector3 from = spot.Deck + out_ * spot.DeckRadius * .92f - spot.Up * 2.6f;
                Vector3 to = HeartAt + (out_ * .82f + spot.Up * .3f).normalized * HeartSize * .97f, way = (to - from) * reach;
                float length = way.magnitude;
                if (length < .1f) { ShotParts.Hide(grips[i]); continue; }
                float thick = (.35f + .12f * Mathf.Sin(now * 30 + i)) * hold;
                ShotParts.Place(grips[i], from, Quaternion.LookRotation(ShotParts.Perpendicular(way / length), way / length), new Vector3(thick, length, thick));
                ShotParts.Paint(block, grips[i], Grip, 4);
                if (reach < 1 || (gripped & 1 << i) != 0) continue;
                gripped |= 1 << i;
                if (now - GripAt(i) > .5f) continue;
                for (int n = 0; n < 40; n++)
                {
                    ShotParts.Emit(sparks, to, ((to - HeartAt).normalized + Random.insideUnitSphere * .9f) * Random.Range(6f, 26f), Random.Range(.2f, .7f),
                        Random.Range(.4f, 1.3f), n % 2 == 0 ? Grip : Hot);
                    if (n % 4 == 0) ShotParts.Emit(debris, to, ((to - HeartAt).normalized + Random.insideUnitSphere) * Random.Range(3f, 12f), Random.Range(.5f, 1.8f),
                        Random.Range(1f, 2.5f), Rock);
                }
            }
        }

        /// <summary>Lightning over the heart while it is torn loose, overcharged and just before it bursts.</summary>
        private void ShowArcs(FinaleSequence sequence, in FinaleSpot spot, float seconds)
        {
            float wild = sequence.Phase switch
            {
                FinalePhase.Clamp => .15f * sequence.PhaseProgress,
                FinalePhase.Swallow => sequence.PhaseProgress < InsideAt ? .55f : 0,
                FinalePhase.Overload => .3f + .6f * sequence.PhaseProgress,
                FinalePhase.Shot or FinalePhase.Flight => .25f + .7f * Mathf.Clamp01(1 + sequence.SinceBurst / 2),
                _ => 0
            };
            for (int i = 0; i < Arcs; i++)
            {
                arcLeft[i] -= seconds;
                if (wild > 0 && arcLeft[i] > 0) continue;
                bool lit = Random.value < wild;
                arcLeft[i] = lit ? Random.Range(.05f, .13f) * (UiMotion.Reduced ? 8 : 1) : Random.Range(.06f, .3f);
                if (!lit) { ShotParts.Hide(arcs[i]); continue; }
                Vector3 out_ = Random.onUnitSphere, along = (out_ + Random.insideUnitSphere * .8f).normalized;
                if (Vector3.Dot(along, out_) < .2f) along = out_;
                ShotParts.Place(arcs[i], HeartAt + out_ * HeartSize * .95f, Quaternion.LookRotation(ShotParts.Perpendicular(along), along),
                    Vector3.one * (HeartSize * Random.Range(.8f, 1.9f)));
                ShotParts.Paint(block, arcs[i], i % 3 == 0 ? Hot : Grip, 5);
            }
        }

        /// <summary>Rock and glowing splinters race the heart into the barrel; at full charge everything loose is drawn to the muzzle.</summary>
        private void ShowDebris(FinaleSequence sequence, in FinaleSpot spot, float seconds)
        {
            float t = sequence.PhaseProgress;
            if (sequence.Phase == FinalePhase.Swallow && t < .92f)
            {
                float pull = Mathf.Clamp01(t / LooseAt);
                for (int n = ShotParts.Due(ref debrisDue, 260 * pull, seconds, 24); n > 0; n--)
                {
                    float life = Random.Range(.7f, 1.5f);
                    Vector3 out_ = Random.onUnitSphere;
                    Vector3 from = spot.Heart + out_ * spot.Radius * Random.Range(1.1f, 2.6f);
                    ShotParts.Emit(debris, from, (spot.Foot - from) / life, Random.Range(.5f, 2.6f), life, Rock);
                }
                for (int n = ShotParts.Due(ref sparkDue, 220 * pull, seconds, 24); n > 0; n--)
                {
                    float life = Random.Range(.4f, 1f);
                    Vector3 from = HeartAt + Random.onUnitSphere * HeartSize * 1.05f;
                    ShotParts.Emit(sparks, from, (spot.Foot - from) / life + Random.insideUnitSphere * 5, Random.Range(.3f, 1.2f), life, Random.value < .4f ? Hot : Glow);
                }
            }
            else if (sequence.Phase == FinalePhase.Overload)
                for (int n = ShotParts.Due(ref sparkDue, 90 + 330 * t, seconds, 24); n > 0; n--)
                {
                    float life = Random.Range(.5f, 1.1f), reach = spot.Bore * Random.Range(4f, 13f);
                    Vector3 from = spot.Muzzle + (Random.onUnitSphere + spot.Up * .5f) * reach;
                    ShotParts.Emit(sparks, from, (spot.Muzzle - from) / life, Random.Range(.3f, 1f), life, Color.Lerp(Grip, Hot, Random.value));
                }
        }

        /// <summary>The burst: a fireball that cools to a nebula, a wave of light, tilted rings, splinters to all sides.</summary>
        private void ShowBurst(FinaleSequence sequence, in FinaleSpot spot, Vector3 eye)
        {
            float since = sequence.SinceBurst;
            // Skipped scenes jump over the burst: nothing of it appears in the fade then.
            if (since < 0 || sequence.Phase == FinalePhase.Fade && !shattered)
            {
                ShotParts.Hide(fire);
                ShotParts.Hide(shock);
                ShotParts.Hide(cloud);
                ShotParts.Hide(star);
                foreach (var bow in bows) ShotParts.Hide(bow);
                return;
            }
            Vector3 at = spot.Burst;
            if (!shattered)
            {
                shattered = true;
                for (int i = 0; i < 1100; i++)
                {
                    Vector3 out_ = Random.onUnitSphere;
                    float speed = Random.Range(30f, 210f);
                    ShotParts.Emit(sparks, at + out_ * 10, out_ * speed, Random.Range(3f, 13f), Random.Range(2.5f, 9f), i % 3 == 0 ? Hot : i % 3 == 1 ? Glow : Deep);
                }
                for (int i = 0; i < 260; i++)
                {
                    Vector3 out_ = Random.onUnitSphere;
                    ShotParts.Emit(debris, at + out_ * 12, out_ * Random.Range(20f, 120f), Random.Range(5f, 18f), Random.Range(5f, 10f), Rock);
                }
            }
            float grow = 1 - Mathf.Exp(-since * 2.4f), cool = Mathf.Clamp01(since / 3.2f);
            if (cool < 1)
            {
                ShotParts.Place(fire, at, Quaternion.AngleAxis(since * 9, spot.Side), Vector3.one * Mathf.Lerp(6, FireRadius, grow));
                Color colour = cool < .35f ? Color.Lerp(Hot, Glow, cool / .35f) : Color.Lerp(Glow, Deep, (cool - .35f) / .65f);
                float power = 5 * (1 - cool) * (1 - cool);
                ShotParts.Veil(block, fire, new Color(colour.r * power, colour.g * power, colour.b * power, 1), 1.2f, 1, .55f * cool, 0);
            }
            else ShotParts.Hide(fire);
            float run = Mathf.Clamp01(since / FinaleSequence.ExplosionSeconds);
            if (run < 1)
            {
                ShotParts.Place(shock, at, Quaternion.identity, Vector3.one * Mathf.Lerp(20, WaveRadius, run * (2 - run)));
                ShotParts.Veil(block, shock, Color.Lerp(Hot, Grip, run) * (2.4f * (1 - run)), 5, .02f, .25f, 0);
            }
            else ShotParts.Hide(shock);
            float haze = Mathf.Clamp01((since - .8f) / 2);
            ShotParts.Place(cloud, at, Quaternion.AngleAxis(since * 5, spot.Up), new Vector3(1.3f, .85f, 1.1f) * (FireRadius * (1 + .7f * (1 - Mathf.Exp(-since * .5f)))));
            ShotParts.Veil(block, cloud, Color.Lerp(Deep, Nebula, haze) * (.42f * haze * Mathf.Clamp01((16 - since) / 6)), 60, 1.1f, 1, 0);
            float light = Mathf.Exp(-since * 1.5f);
            ShotParts.Place(star, at, ShotParts.Facing(at - eye, spot.Up), Vector3.one * (Mathf.Lerp(900, 2600, light) * Mathf.Clamp01(since / .06f)));
            ShotParts.Shine(block, star, Color.Lerp(Glow, Hot, light) * (4 * light + .35f * Mathf.Clamp01((14 - since) / 5)));
            for (int i = 0; i < Bows; i++)
            {
                float u = Mathf.Clamp01((since - i * .22f) / 3.4f);
                if (u <= 0 || u >= 1) { ShotParts.Hide(bows[i]); continue; }
                Vector3 axis = Quaternion.AngleAxis(24 + 38 * i, spot.Side) * Quaternion.AngleAxis(30 * i, spot.Up) * spot.Up;
                float fade = (1 - u) * (1 - u);
                ShotParts.Place(bows[i], at, Quaternion.LookRotation(axis, ShotParts.Perpendicular(axis)), Vector3.one * Mathf.Lerp(40, 1900 - 350 * i, 1 - fade));
                ShotParts.Shine(block, bows[i], (i == 1 ? Grip : Hot) * (2.6f * fade));
            }
        }

        /// <summary>The wave sweeps over what is left of the planet: a wall of dust, glowing splinters out of the sky.</summary>
        private void ShowWave(FinaleSequence sequence, in FinaleSpot spot, Vector3 eye, float seconds)
        {
            if (!shattered || sequence.Phase < FinalePhase.Shockwave) return;
            float since = sequence.TotalElapsed - FinaleSequence.StartOf(FinalePhase.Shockwave);
            float wind = Mathf.Clamp01((since - WaveArrives + .25f) / .25f) * Mathf.Clamp01((WaveArrives + 2 - since) / 1.8f);
            for (int n = ShotParts.Due(ref windDue, 900 * wind, seconds, 30); n > 0; n--)
            {
                // From above and outwards, past the cannon and the viewer.
                Vector3 out_ = ShotParts.Around(spot.Side, spot.Other, Random.value * Mathf.PI * 2);
                Vector3 from = spot.Deck + out_ * Random.Range(4f, 80f) + spot.Up * Random.Range(-6f, 70f);
                ShotParts.Emit(smoke, from, out_ * Random.Range(60f, 130f) - spot.Up * Random.Range(10f, 45f), Random.Range(.7f, 2.4f), Random.Range(.8f, 2f), Dust);
            }
            float rain = Mathf.Clamp01((since - WaveArrives) / .6f);
            for (int n = ShotParts.Due(ref meteorDue, 55 * rain, seconds, 8); n > 0; n--)
            {
                Vector3 from = eye + spot.Up * Random.Range(110f, 190f) + ShotParts.Around(spot.Side, spot.Other, Random.value * Mathf.PI * 2) * Random.Range(20f, 170f);
                ShotParts.Emit(sparks, from, -spot.Up * Random.Range(28f, 60f) + Random.insideUnitSphere * 14, Random.Range(.7f, 2.4f), Random.Range(2.5f, 4.5f),
                    Random.value < .4f ? Hot : Glow);
            }
        }

        /// <summary>The heart lights up what is around it; its burst lights up the planet.</summary>
        private void Light(FinaleSequence sequence, in FinaleSpot spot)
        {
            float since = sequence.SinceBurst;
            if (since >= 0)
            {
                float left = shattered ? Mathf.Exp(-since * .9f) : 0;
                ShotParts.Illuminate(spot.Burst, 4200, Color.Lerp(Deep, Hot, left) * (5 * left));
                return;
            }
            // The flash of the shot itself belongs to the cannon.
            if (sequence.SinceShot is > 0 and < 1.6f) return;
            float beat = .75f + .25f * Mathf.Sin(sequence.TotalElapsed * 6), strain = Mathf.Clamp01(sequence.TotalElapsed / FinaleSequence.StartOf(FinalePhase.Shot));
            ShotParts.Illuminate(HeartAt, spot.Radius * (6 + 8 * strain), Glow * (beat * (.9f + 1.6f * strain)));
        }

        private void OnDestroy()
        {
            ShotParts.Darken();
            foreach (var material in new[] { hot, dull, flareLight, ringLight, veil }) Destroy(material);
            foreach (var mesh in new[] { ball, mote, puff, hoop, tube, cone, quad }) Destroy(mesh);
            foreach (var mesh in boltShapes) Destroy(mesh);
        }
    }
}
