using PlanetHarvest.Art;
using PlanetHarvest.Planets;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// A stage of water leaves the cannon as a jet (part of <see cref="CannonBlast"/>): the column shoots up along the
    /// barrel's axis, stands for <see cref="ShotProfile.JetSeconds"/> and breaks off at the muzzle; a crown of spray falls
    /// back on the deck, a bell of mist rolls outwards, then it rains round the cannon, rings run over every water nearby,
    /// and a large shot leaves a rainbow. Thickness, height, length and rain follow the power of the shot. Built once;
    /// while it plays it only moves and emits.
    /// </summary>
    public sealed class WaterShot : MonoBehaviour
    {
        /// <summary>First drops of the rain (s after the shot) and the end of everything (the afterglow is over then).</summary>
        public const float RainStart = 2.2f, LastDrop = 20.5f;
        private const float RainFall = 30, RainRoom = 26, RippleSeconds = .6f;
        private const int CrownLimit = 40, RainLimit = 60;
        private static readonly Color Water = new Color(.30f, .70f, .95f), Foam = new Color(.93f, .98f, 1f), Mist = new Color(.86f, .93f, .98f),
            Drop = new Color(.62f, .84f, .98f);

        private ParticleSystem spray, clouds, rain;
        private Material jet, veil, bow, wet, dull;
        private Mesh tube, ball, quad, bead, puff, streak;
        private Renderer sheath, core, bell, rainbow;
        private MaterialPropertyBlock block;
        private float crownDue, headDue, cloudDue, rainDue, fallDue, nextRipple;
        private bool running;

        /// <summary>The jet is in the picture (tests, screenshots).</summary>
        public bool JetVisible => sheath && sheath.gameObject.activeSelf;

        public void Prepare()
        {
            block = new MaterialPropertyBlock();
            tube = ShotParts.Tube(28, 48);
            ball = ShotParts.Ball();
            quad = ShotParts.Quad();
            puff = ShotParts.Puff();
            bead = ShotParts.Octahedron("Wassertropfen", Vector3.one);
            streak = ShotParts.Octahedron("Regentropfen", new Vector3(.05f, .05f, 1));
            jet = ShotParts.Light("WaterBeam", "Wasserstrahl");
            veil = ShotParts.Light("ShotVeil", "Nebelglocke");
            bow = ShotParts.Light("ShotRainbow", "Regenbogen");
            wet = ShotParts.Glowing(.55f);
            dull = FieldProps.Finish();
            sheath = ShotParts.Part(transform, "Wassersäule", tube, jet);
            core = ShotParts.Part(transform, "Wassersäule Kern", tube, jet);
            bell = ShotParts.Part(transform, "Nebelglocke", ball, veil);
            rainbow = ShotParts.Part(transform, "Regenbogen", quad, bow);
            spray = ShotParts.Particles(transform, "Gischt", bead, wet, 2600, ShotParts.Drift.Fade);
            clouds = ShotParts.Particles(transform, "Nebel", puff, dull, 900, ShotParts.Drift.Billow);
            rain = ShotParts.Particles(transform, "Regen", streak, wet, 1800, ShotParts.Drift.Fall);
        }

        /// <summary>The moment the jet breaks out: a wall of spray, and waves on the water around.</summary>
        public void Burst(in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other)
        {
            ShotParts.Pull(spray, place.Up, 16);
            Begin();
            float bore = place.Bore;
            int count = Mathf.RoundToInt(130 * shot.Amount);
            for (int i = 0; i < count; i++)
            {
                Vector3 out_ = ShotParts.Around(side, other, i * 2.39996f);
                ShotParts.Emit(spray, place.Muzzle + out_ * bore, out_ * Random.Range(6f, 34f) * shot.Size + place.Up * Random.Range(10f, 70f),
                    Random.Range(.35f, 1.5f) * shot.Size, Random.Range(1.4f, 4.5f), i % 3 == 0 ? Foam : Water);
            }
            for (int i = 0; i < WaterRipples.Count; i++) Ripple(place, place.Deck, 14 + 40 * shot.Power, 2 + 3 * shot.Power);
        }

        private void Begin()
        {
            if (running) return;
            running = true;
            crownDue = headDue = cloudDue = rainDue = fallDue = 0;
            nextRipple = 0;
            spray.Play();
            clouds.Play();
            rain.Play();
        }

        /// <summary>Shows one moment; <paramref name="since"/> counts from the shot.</summary>
        public void Show(float since, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, Vector3 eye, float seconds)
        {
            Begin();
            float stands = shot.JetSeconds;
            ShowJet(since, stands, place, shot, side, other, seconds);
            ShowMist(since, stands, place, shot, side, other, seconds);
            ShowRain(since, stands, place, shot, side, other, eye, seconds);
            ShowRainbow(since, place, shot, eye);
        }

        /// <summary>Tail and front of the jet as shares of its height.</summary>
        public static (float tail, float front) Span(float since, float stands)
        {
            float rise = Mathf.Clamp01(since / 1.6f), gone = Mathf.Clamp01((since - stands) / 1.8f);
            return (gone * gone, 1 - (1 - rise) * (1 - rise));
        }

        private void ShowJet(float since, float stands, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, float seconds)
        {
            var (tail, front) = Span(since, stands);
            if (tail >= 1 || since < 0)
            {
                ShotParts.Hide(sheath);
                ShotParts.Hide(core);
                return;
            }
            // The pressure pushes in gulps and gives way at the end.
            float press = 1 + .06f * Mathf.Sin(since * 9) + .04f * Mathf.Sin(since * 23), left = Mathf.Clamp01((stands - since) / 1.5f);
            float radius = place.Bore * shot.JetRadius * press * Mathf.Lerp(.55f, 1, left), height = shot.JetHeight;
            float flow = Mathf.Lerp(95, 170, shot.Power);
            var upright = Quaternion.LookRotation(side, place.Up);
            Vector3 mouth = place.Muzzle - place.Up * (place.Sunk + place.Bore * .3f);
            Jet(sheath, mouth, upright, radius, height, flow, tail, front, .92f, 0);
            Jet(core, mouth, upright, radius * .52f, height, flow * 1.25f, tail, front, .95f, 1);
            // A crown of water round the muzzle, thrown out and falling back on the deck.
            if (tail <= 0)
                for (int n = ShotParts.Due(ref crownDue, 190 * shot.Amount, seconds, CrownLimit); n > 0; n--)
                {
                    Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                    ShotParts.Emit(spray, place.Muzzle + out_ * (place.Bore * Random.Range(.7f, 1.1f)),
                        out_ * Random.Range(4f, 17f) * (.7f + shot.Power) + place.Up * Random.Range(8f, 36f), Random.Range(.25f, .95f) * (.7f + shot.Power),
                        Random.Range(1.6f, 4f), Random.value < .4f ? Foam : Drop);
                }
            // Water torn off the jet on its whole way, most of all at its head.
            for (int n = ShotParts.Due(ref headDue, 90 * shot.Amount, seconds, CrownLimit); n > 0; n--)
            {
                Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                float y = Mathf.Lerp(tail, front, Random.value < .5f ? Random.Range(.8f, 1f) : Random.value) * Mathf.Min(height, 380);
                ShotParts.Emit(spray, place.Muzzle + place.Up * y + out_ * radius, out_ * Random.Range(5f, 22f) + place.Up * Random.Range(-4f, 26f),
                    Random.Range(.6f, 2.2f) * (.6f + shot.Power), Random.Range(1.5f, 4f), Foam);
            }
        }

        private void Jet(Renderer part, Vector3 mouth, Quaternion upright, float radius, float height, float flow, float tail, float front, float opacity,
            float dense)
        {
            ShotParts.Place(part, mouth, upright, new Vector3(radius, height, radius));
            block.Clear();
            block.SetColor(ShotParts.TintId, Water);
            block.SetVector(ShotParts.SizeId, new Vector4(radius, height, flow, .8f));
            block.SetVector(ShotParts.SpanId, new Vector4(tail, front, opacity, dense));
            part.SetPropertyBlock(block);
        }

        /// <summary>The bell of mist that rolls away from the cannon, and clouds that crawl over deck and ground.</summary>
        private void ShowMist(float since, float stands, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, float seconds)
        {
            float end = stands + 5, u = Mathf.Clamp01(since / end);
            if (u >= 1) ShotParts.Hide(bell);
            else
            {
                float reach = Mathf.Lerp(place.DeckRadius, place.DeckRadius + shot.RainReach * .55f, 1 - (1 - u) * (1 - u));
                float thick = Mathf.Clamp01(since / 1.2f) * Mathf.Clamp01((1 - u) * 2.5f) * Mathf.Lerp(.16f, .42f, shot.Power);
                ShotParts.Place(bell, place.Deck, Quaternion.LookRotation(side, place.Up), new Vector3(reach, reach * .7f, reach));
                Color tint = Mist;
                tint.a = thick;
                // No rim: the bell has no visible edge.
                ShotParts.Veil(block, bell, tint, 60, 1.3f, .8f, 1);
            }
            if (since > stands + 2) return;
            for (int n = ShotParts.Due(ref cloudDue, 24 * shot.Amount, seconds); n > 0; n--)
            {
                Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                bool high = Random.value < .4f;
                Vector3 from = high ? place.Muzzle + out_ * place.Bore * 1.4f : place.Deck + out_ * place.DeckRadius * Random.Range(.7f, 1.1f);
                ShotParts.Emit(clouds, from, out_ * Random.Range(12f, 40f) + place.Up * Random.Range(0f, 6f), Random.Range(2.5f, 6f) * (.6f + shot.Power),
                    Random.Range(3f, 6f), Mist);
            }
        }

        /// <summary>What went up comes down: dense drops where the viewer stands, long streaks round the cannon.</summary>
        private void ShowRain(float since, float stands, in CannonPlace place, in ShotProfile shot, Vector3 side, Vector3 other, Vector3 eye, float seconds)
        {
            float end = Mathf.Min(LastDrop, RainStart + stands * .5f + shot.RainSeconds);
            if (since < RainStart || since > end) return;
            float force = Mathf.Clamp01((since - RainStart) / 1.5f) * Mathf.Clamp01((end - since) / 3);
            Vector3 centre = place.Centre, way = eye - place.Deck;
            float away = Vector3.ProjectOnPlane(way, place.Up).magnitude;
            Vector3 up = (eye - centre).sqrMagnitude > 1 ? (eye - centre).normalized : place.Up;
            float near = 1 - Mathf.Clamp01((away - shot.RainReach * .7f) / (shot.RainReach * .3f));
            // High above the muzzle (station, flight) there is nothing left to fall, deep in a mine nothing gets in.
            float level = Vector3.Dot(way, place.Up);
            if (level > 160 || level < -30) near = 0;
            if (near > 0)
            {
                Vector3 across = ShotParts.Perpendicular(up), along = Vector3.Cross(up, across);
                for (int n = ShotParts.Due(ref rainDue, Mathf.Lerp(260, 1300, shot.Power) * force * near, seconds, RainLimit); n > 0; n--)
                {
                    Vector3 from = eye + ShotParts.Around(across, along, Random.value * Mathf.PI * 2) * (Mathf.Sqrt(Random.value) * RainRoom) +
                                   up * Random.Range(9f, 17f);
                    ShotParts.Drop(rain, from, -up * RainFall, Random.Range(.7f, 1.5f), .85f, Drop);
                }
            }
            for (int n = ShotParts.Due(ref fallDue, Mathf.Lerp(70, 420, shot.Power) * force, seconds, RainLimit); n > 0; n--)
            {
                Vector3 out_ = ShotParts.Around(side, other, Random.value * Mathf.PI * 2);
                Vector3 from = place.Deck + out_ * (Mathf.Sqrt(Random.value) * shot.RainReach) + place.Up * Random.Range(45f, 85f);
                ShotParts.Drop(rain, from, -place.Up * (RainFall * 1.4f), Random.Range(2.5f, 5.5f), 1.9f, Foam);
            }
            if (since < nextRipple) return;
            nextRipple = since + RippleSeconds;
            Ripple(place, near > 0 ? eye : place.Deck, 22, .8f + 1.6f * shot.Power * force);
        }

        /// <summary>A ring on the water within <paramref name="room"/> metres of a point, if there is any at its present level.</summary>
        private static void Ripple(in CannonPlace place, Vector3 near, float room, float strength)
        {
            if (place.Water == null || !place.Planet) return;
            var planet = place.Planet.transform;
            Vector3 local = planet.InverseTransformPoint(near + Random.insideUnitSphere * room);
            if (local.sqrMagnitude < 1) return;
            Vector3 way = local.normalized;
            if (OnWater(place.Water, way, out float line)) WaterRipples.Add(planet.TransformPoint(way * line), strength);
        }

        /// <summary>Radius of the water's surface over a planet-local direction at the present level; false over dry ground.</summary>
        internal static bool OnWater(WaterLevels water, Vector3 way, out float line)
        {
            line = 0;
            if (water == null) return false;
            int body = water.BodyAt(way);
            if (body < 0 || water.Empty(body)) return false;
            line = water.Shown(body);
            return line > water.GroundRadius(way);
        }

        private void ShowRainbow(float since, in CannonPlace place, in ShotProfile shot, Vector3 eye)
        {
            float shine = Mathf.Clamp01((since - 3.5f) / 3) * Mathf.Clamp01((LastDrop - since) / 3);
            if (shot.Grade < ShotProfile.Rainbow || shine <= 0)
            {
                ShotParts.Hide(rainbow);
                return;
            }
            Vector3 up = place.Up, flat = Vector3.ProjectOnPlane(place.Deck - eye, up);
            float distance = flat.magnitude;
            Vector3 centre = place.Deck + flat * .3f;
            if (distance < 70)
            {
                // Under the rain itself: opposite the sun, as rainbows are.
                var sun = RenderSettings.sun;
                Vector3 shade = sun ? Vector3.ProjectOnPlane(sun.transform.forward, up) : flat;
                if (shade.sqrMagnitude < .01f) shade = ShotParts.Perpendicular(up);
                centre = eye + shade.normalized * 170 - up * 25;
            }
            float width = Mathf.Clamp(Vector3.Distance(centre, eye) * 1.5f, 160, 760);
            ShotParts.Place(rainbow, centre, ShotParts.Facing(Vector3.ProjectOnPlane(centre - eye, up), up), Vector3.one * width);
            ShotParts.Shine(block, rainbow, Color.white * (.55f * shine * (.7f + .3f * shot.Power)));
        }

        public void Rest()
        {
            if (!running) return;
            running = false;
            ShotParts.Hide(sheath);
            ShotParts.Hide(core);
            ShotParts.Hide(bell);
            ShotParts.Hide(rainbow);
            spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            clouds.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            rain.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        private void OnDestroy()
        {
            foreach (var material in new[] { jet, veil, bow, wet, dull }) Destroy(material);
            foreach (var mesh in new[] { tube, ball, quad, bead, puff, streak }) Destroy(mesh);
        }
    }
}
