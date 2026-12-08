using PlanetHarvest.Planets;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Art
{
    /// <summary>
    /// Makes diving look and sound like diving. Sits on the game camera; every frame it asks
    /// <see cref="UnderwaterState"/> where the lens is and drives everything from that one answer: the full-screen
    /// pass (<see cref="UnderwaterFeature"/>) with the body's colours, the scene haze (off under water, the pass has its
    /// own), a second post-processing volume (cooler grade, vignette, a little chromatic aberration and lens
    /// distortion), drifting motes with a burst of bubbles on entry, and the sound (low-pass on the listener, a muffled
    /// rumble, a splash on entering and leaving). Purely visual and per client. No allocation per frame.
    /// </summary>
    public sealed class UnderwaterView : MonoBehaviour
    {
        /// <summary>Listener low-pass cutoff under water (Hz) and the open value.</summary>
        public const float MuffledCutoff = 650, OpenCutoff = 22000;
        /// <summary>Share of the body's haze and absorption the eye sees (a diver sees further than the view from above suggests).</summary>
        public const float HazeShare = .42f, AbsorbShare = .5f;

        private static readonly int ShallowId = Shader.PropertyToID("_PH_UnderShallow"), DeepId = Shader.PropertyToID("_PH_UnderDeep"),
            AbsorbId = Shader.PropertyToID("_PH_UnderAbsorb"), ParamsId = Shader.PropertyToID("_PH_UnderParams"),
            AxisUId = Shader.PropertyToID("_PH_UnderAxisU"), AxisVId = Shader.PropertyToID("_PH_UnderAxisV"),
            DetailId = Shader.PropertyToID("_PH_WaterDetail");

        private EarthLandscape landscape;
        private Volume volume;
        private VolumeProfile profile;
        private ParticleSystem motes;
        private Material moteMaterial;
        private AudioLowPassFilter lowPass;
        private AudioSource rumble, cue;
        private AudioClip rumbleClip, splashClip;
        private bool fogBefore, under;
        private int body = -1;

        /// <summary>0 = above water, 1 = under water.</summary>
        public float Blend { get; private set; }
        /// <summary>Metres of water above the eye (0 above water).</summary>
        public float Depth { get; private set; }
        /// <summary>Water body the eye is in (-1 = none).</summary>
        public int Body => body;
        /// <summary>The lens is mostly under water.</summary>
        public bool Under => under;
        public Volume Volume => volume;
        public AudioLowPassFilter LowPass => lowPass;
        public ParticleSystem Motes => motes;
        /// <summary>Splashes played (entering and leaving).</summary>
        public int Splashes { get; private set; }

        public void Initialize(EarthLandscape owner)
        {
            landscape = owner;
            Shader.SetGlobalTexture(DetailId, WaterTextures.Detail);
            BuildVolume();
            BuildMotes();
            BuildSound();
        }

        private void BuildVolume()
        {
            var host = new GameObject("Post-Processing (Unterwasser)");
            host.transform.SetParent(transform, false);
            volume = host.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20;
            volume.weight = 0;
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "Unterwasser";
            var grade = profile.Add<ColorAdjustments>(true);
            grade.colorFilter.Override(new Color(.80f, .97f, 1f));
            grade.saturation.Override(6);
            grade.contrast.Override(4);
            grade.postExposure.Override(.02f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(.36f);
            vignette.smoothness.Override(.5f);
            vignette.color.Override(new Color(.02f, .08f, .22f));
            var aberration = profile.Add<ChromaticAberration>(true);
            aberration.intensity.Override(.22f);
            var lens = profile.Add<LensDistortion>(true);
            lens.intensity.Override(-.16f);
            lens.scale.Override(1.04f);
            volume.sharedProfile = profile;
            volume.enabled = false;
        }

        private void BuildMotes()
        {
            var host = new GameObject("Schwebeteilchen");
            host.transform.SetParent(transform, false);
            motes = host.AddComponent<ParticleSystem>();
            var main = motes.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.02f, .12f);
            main.startSize = new ParticleSystem.MinMaxCurve(.015f, .05f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.85f, 1f, 1f, .35f), new Color(1f, 1f, 1f, .7f));
            var emission = motes.emission;
            emission.rateOverTime = 34;
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 7;
            var fade = motes.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(1, .75f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = .12f;
            noise.frequency = .4f;
            var renderer = host.GetComponent<ParticleSystemRenderer>();
            moteMaterial = new Material(Resources.Load<Shader>("WaterMote")) { name = "Schwebeteilchen" };
            renderer.sharedMaterial = moteMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void BuildSound()
        {
            lowPass = gameObject.AddComponent<AudioLowPassFilter>();
            lowPass.cutoffFrequency = OpenCutoff;
            lowPass.enabled = false;
            rumbleClip = Rumble();
            splashClip = Splash();
            // Set up while inactive: a new source plays on awake before it has a clip (warning in the log).
            var host = new GameObject("Unterwasser-Ton");
            host.SetActive(false);
            host.transform.SetParent(transform, false);
            rumble = host.AddComponent<AudioSource>();
            rumble.clip = rumbleClip;
            rumble.loop = true;
            rumble.playOnAwake = false;
            rumble.spatialBlend = 0;
            rumble.volume = 0;
            cue = host.AddComponent<AudioSource>();
            cue.playOnAwake = false;
            cue.spatialBlend = 0;
            // The splash is heard as it is, also with the head under water.
            cue.bypassListenerEffects = true;
            host.SetActive(true);
        }

        private void LateUpdate() => Show(transform.position, false);

        /// <summary>
        /// Evaluates the view for an eye position (world). The camera's own position every frame; another eye with
        /// <paramref name="instant"/> for an off-frame render (comparison shots), which the next frame overrides again.
        /// </summary>
        public void Show(Vector3 worldEye, bool instant)
        {
            if (!landscape || landscape.Water == null) return;
            Vector3 eye = landscape.transform.InverseTransformPoint(worldEye);
            bool wet = UnderwaterState.Evaluate(landscape.Water, eye, out var sample);
            Blend = wet ? sample.Blend : 0;
            Depth = wet ? Mathf.Max(0, sample.Depth) : 0;
            UnderwaterFeature.Blend = Blend;
            if (wet)
            {
                if (sample.Body != body)
                {
                    body = sample.Body;
                    Colours(landscape.WaterMaterialOf(body));
                }
                // World radius of the surface over the eye (the planet is not scaled).
                Shader.SetGlobalVector(ParamsId, new Vector4(hazePerMetre, sample.Depth, Blend, sample.Surface));
            }
            bool now = Blend > .5f;
            if (now != under) Cross(now);
            float weight = instant ? (now ? 1 : 0) : Mathf.MoveTowards(volume.weight, now ? 1 : 0, Time.unscaledDeltaTime * 5);
            if (weight != volume.weight) volume.weight = weight;
            bool shown = weight > 0;
            if (volume.enabled != shown) volume.enabled = shown;
            float cutoff = Mathf.Lerp(OpenCutoff, MuffledCutoff, weight * weight);
            if (lowPass.enabled != shown) lowPass.enabled = shown;
            if (shown) lowPass.cutoffFrequency = cutoff;
            float volumeNow = weight * .32f;
            if (rumble.volume != volumeNow) rumble.volume = volumeNow;
            if (shown && !rumble.isPlaying) rumble.Play();
            else if (!shown && rumble.isPlaying) rumble.Stop();
        }

        private float hazePerMetre;

        private void Colours(Material water)
        {
            Color shallow = new Color(.30f, .90f, .84f), deep = new Color(.04f, .30f, .86f);
            Vector4 absorb = new Vector4(.42f, .14f, .10f, 0), u = Vector3.right, v = Vector3.forward;
            float clarity = .28f;
            if (water)
            {
                shallow = water.GetColor("_Shallow");
                deep = water.GetColor("_Deep");
                absorb = water.GetVector("_Absorb");
                clarity = water.GetFloat("_Clarity");
                u = water.GetVector("_AxisU");
                v = water.GetVector("_AxisV");
            }
            hazePerMetre = clarity * HazeShare;
            Shader.SetGlobalVector(ShallowId, shallow.linear);
            Shader.SetGlobalVector(DeepId, deep.linear);
            Shader.SetGlobalVector(AbsorbId, absorb * AbsorbShare);
            Shader.SetGlobalVector(AxisUId, u);
            Shader.SetGlobalVector(AxisVId, v);
        }

        /// <summary>The lens went under or came up.</summary>
        private void Cross(bool down)
        {
            under = down;
            Splashes++;
            cue.pitch = down ? .8f : 1.15f;
            cue.PlayOneShot(splashClip, down ? .3f : .22f);
            if (down)
            {
                // The pass fogs what is seen through water; the scene haze belongs to the air.
                fogBefore = RenderSettings.fog;
                RenderSettings.fog = false;
                motes.Play(true);
                // Bubbles torn down with the head.
                motes.Emit(46);
            }
            else
            {
                motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (fogBefore) RenderSettings.fog = true;
            }
        }

        private void OnDisable()
        {
            UnderwaterFeature.Blend = 0;
            if (under && fogBefore) RenderSettings.fog = true;
            under = false;
            Blend = 0;
            if (volume) { volume.weight = 0; volume.enabled = false; }
            if (lowPass) lowPass.enabled = false;
            if (rumble) rumble.Stop();
        }

        private void OnDestroy()
        {
            UnderwaterFeature.Blend = 0;
            Destroy(profile);
            Destroy(moteMaterial);
            Destroy(rumbleClip);
            Destroy(splashClip);
        }

        /// <summary>Three seconds of deep, slowly swelling noise that loops without a click.</summary>
        private static AudioClip Rumble()
        {
            const int rate = 22050, length = rate * 3;
            var data = new float[length];
            var random = new System.Random(91);
            float low = 0, lower = 0;
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < length; i++)
                {
                    // Two one-pole low-passes; the first pass only settles the filters so the loop closes.
                    low += ((float)random.NextDouble() * 2 - 1 - low) * .035f;
                    lower += (low - lower) * .05f;
                    float swell = .75f + .25f * Mathf.Sin(2 * Mathf.PI * i / length * 2);
                    float hum = .05f * Mathf.Sin(2 * Mathf.PI * 46 * i / rate) + .03f * Mathf.Sin(2 * Mathf.PI * 69 * i / rate);
                    if (pass == 1) data[i] = Mathf.Clamp(lower * 7 * swell + hum, -1, 1);
                }
            // Cross-fade the seam.
            const int seam = 2048;
            for (int i = 0; i < seam; i++)
            {
                float t = i / (float)seam;
                data[i] = Mathf.Lerp(data[length - seam + i], data[i], t);
            }
            var clip = AudioClip.Create("Unterwasser-Rauschen", length - seam, 1, rate, false);
            var cut = new float[length - seam];
            System.Array.Copy(data, cut, cut.Length);
            clip.SetData(cut, 0);
            return clip;
        }

        /// <summary>A short burst of filtered noise that falls in pitch: a splash.</summary>
        private static AudioClip Splash()
        {
            const int rate = 22050;
            var data = new float[(int)(rate * .55f)];
            var random = new System.Random(17);
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length;
                float open = Mathf.Lerp(.55f, .06f, Mathf.Sqrt(t));
                low += ((float)random.NextDouble() * 2 - 1 - low) * open;
                data[i] = low * Mathf.Min(t * 60, 1) * (1 - t) * (1 - t) * 1.6f;
            }
            var clip = AudioClip.Create("Eintauchen", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
