using PlanetHarvest.Art;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PlanetHarvest.Characters
{
    /// <summary>
    /// Stage for the character screen (PF_CharacterPreview): one miner on a turntable far above the planet, filmed by its
    /// own camera into a render texture. It has no colliders, no network state and lights only its own small range, so
    /// it never touches the game world. The camera renders only while the screen is open. Drag turns, the wheel zooms,
    /// the close-up frames the helmet.
    /// </summary>
    public sealed class CharacterPreview : MonoBehaviour
    {
        public static readonly Vector3 Stage = new Vector3(0, 6500, 0);
        public const float MinDistance = 1.3f, MaxDistance = 5.2f;

        private Camera lens;
        private Transform turntable;
        private Light key, fill;
        private Material finish;
        private float yaw = 20, distance = 3.9f, shownDistance = 3.9f;
        private float focusHeight = 1.0f, shownFocus = 1.0f;
        private bool closeUp;

        public RenderTexture Texture { get; private set; }
        public CharacterAvatar Avatar { get; private set; }
        public bool CloseUp => closeUp;

        public static CharacterPreview Create(ModelLibrary models, CharacterLook look, int size = 768)
        {
            var preview = new GameObject("PF_CharacterPreview").AddComponent<CharacterPreview>();
            preview.Build(models, look, size);
            return preview;
        }

        private void Build(ModelLibrary models, CharacterLook look, int size)
        {
            transform.position = Stage;
            Texture = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32) { name = "Charakter-Vorschau", antiAliasing = 4 };
            turntable = new GameObject("Drehteller").transform;
            turntable.SetParent(transform, false);
            finish = FieldProps.Finish();
            Avatar = CharacterAvatar.Create("Figur", models, look, finish, turntable, false);
            Prepare();
            var plate = FieldProps.Part(turntable, "Sockel", PrimitiveType.Cylinder, Vector3.down * .03f, new Vector3(1.5f, .03f, 1.5f),
                new Color(.16f, .2f, .24f), finish);
            DestroyImmediate(plate.GetComponent<Collider>());
            var ring = FieldProps.Part(turntable, "Sockelring", PrimitiveType.Cylinder, Vector3.down * .045f, new Vector3(1.62f, .02f, 1.62f),
                new Color(.95f, .55f, .2f), finish);
            DestroyImmediate(ring.GetComponent<Collider>());
            lens = new GameObject("Vorschaukamera").AddComponent<Camera>();
            lens.transform.SetParent(transform, false);
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(0, 0, 0, 0);
            lens.fieldOfView = 30;
            lens.nearClipPlane = .2f;
            lens.farClipPlane = 12;
            lens.targetTexture = Texture;
            var data = lens.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            lens.enabled = false;
            key = AddLight("Vorschaulicht", new Vector3(1.8f, 3.0f, 2.4f), 2.6f, new Color(1f, .96f, .9f));
            fill = AddLight("Fülllicht", new Vector3(-2.2f, 1.6f, -1.2f), 1.1f, new Color(.75f, .85f, 1f));
            Place(true);
        }

        private Light AddLight(string name, Vector3 position, float intensity, Color color)
        {
            var light = new GameObject(name).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localPosition = position;
            light.type = LightType.Point;
            light.range = 8;
            light.intensity = intensity;
            light.color = color;
            light.shadows = LightShadows.None;
            return light;
        }

        public void Show(bool shown)
        {
            if (lens && lens.enabled != shown) lens.enabled = shown;
        }

        public void Apply(CharacterLook look)
        {
            if (!Avatar) return;
            int before = Avatar.Look != null ? Avatar.Look.Character : -1;
            Avatar.Apply(look);
            Prepare();
            // a newly chosen miner says hello
            if (before >= 0 && look != null && look.Character != before && Avatar.Rig) Avatar.Rig.Play(Gesture.Wave);
        }

        /// <summary>
        /// The figure moves although the title or the pause menu stops the game time, and stands on its plate instead of
        /// looking for ground. A new character brings a new rig, so this runs after every change.
        /// </summary>
        private void Prepare()
        {
            var rig = Avatar.Rig;
            if (!rig) return;
            rig.PlantFeet(false);
            if (rig.Animator) rig.Animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        }

        /// <summary>Turns the figure (degrees, drag).</summary>
        public void Rotate(float degrees) => yaw = Mathf.Repeat(yaw + degrees, 360);

        /// <summary>Moves the camera closer (positive) or away.</summary>
        public void Zoom(float amount) => distance = Mathf.Clamp(distance - amount, MinDistance, MaxDistance);

        public void SetCloseUp(bool on)
        {
            closeUp = on;
            distance = on ? 1.8f : 3.9f;
        }

        public void ResetView()
        {
            yaw = 20;
            SetCloseUp(false);
        }

        private void LateUpdate()
        {
            if (!lens || !lens.enabled) return;
            float dt = Time.unscaledDeltaTime;
            focusHeight = closeUp ? 1.68f : Mathf.Lerp(1.68f, .98f, Mathf.InverseLerp(1.6f, 3.6f, distance));
            shownDistance = Mathf.Lerp(shownDistance, distance, 1 - Mathf.Exp(-dt * 10));
            shownFocus = Mathf.Lerp(shownFocus, focusHeight, 1 - Mathf.Exp(-dt * 10));
            Place(false);
        }

        private void Place(bool snap)
        {
            if (snap)
            {
                shownDistance = distance;
                shownFocus = focusHeight;
            }
            turntable.localRotation = Quaternion.Euler(0, yaw, 0);
            var focus = new Vector3(0, shownFocus, 0);
            lens.transform.localPosition = focus + new Vector3(0, .12f, shownDistance);
            lens.transform.localRotation = Quaternion.LookRotation(focus - lens.transform.localPosition);
        }

        private void OnDestroy()
        {
            if (Texture) { Texture.Release(); Destroy(Texture); }
            if (finish) Destroy(finish);
        }
    }
}
