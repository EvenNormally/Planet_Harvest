using PlanetHarvest.Art;
using UnityEngine;

namespace PlanetHarvest.UI
{
    /// <summary>
    /// 3D figure for the inventory: the alien crew model (Blender, the same model the partner avatar uses) on a
    /// small turntable far away from the planet, filmed by its own camera into a transparent render texture. The
    /// camera renders only while the inventory is open, so the preview costs nothing during play.
    /// </summary>
    public sealed class InventoryPreview : MonoBehaviour
    {
        private static readonly Vector3 Stage = new Vector3(0, 6000, 0);
        private Camera lens;
        private Transform turntable;
        private Material finish;

        public RenderTexture Texture { get; private set; }

        public static InventoryPreview Create(ModelLibrary models)
        {
            var preview = new GameObject("Inventar-Vorschau").AddComponent<InventoryPreview>();
            preview.Build(models);
            return preview;
        }

        private void Build(ModelLibrary models)
        {
            transform.position = Stage;
            Texture = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32) { name = "Inventar-Vorschau", antiAliasing = 4 };
            turntable = new GameObject("Drehteller").transform;
            turntable.SetParent(transform, false);
            // Face the camera first (the model looks along +z, the camera sits on +z looking back).
            turntable.localRotation = Quaternion.identity;
            finish = FieldProps.Finish();
            var figure = models ? models.Spawn(GameModel.AlienCrew, turntable, finish) : null;
            if (figure)
            {
                if (models.CrewController)
                {
                    var animator = figure.GetComponentInChildren<Animator>();
                    if (!animator) animator = figure.gameObject.AddComponent<Animator>();
                    animator.runtimeAnimatorController = models.CrewController;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                }
            }
            else FieldProps.Part(turntable, "Figur", PrimitiveType.Capsule, Vector3.zero, new Vector3(.8f, 1.1f, .8f), UiKit.Orange, finish);
            var plate = FieldProps.Part(turntable, "Sockel", PrimitiveType.Cylinder, Vector3.down * 1.14f, new Vector3(1.4f, .04f, 1.4f),
                new Color(.2f, .55f, .75f), finish);
            Destroy(plate.GetComponent<Collider>());
            lens = new GameObject("Vorschaukamera").AddComponent<Camera>();
            lens.transform.SetParent(transform, false);
            lens.transform.localPosition = new Vector3(0, .15f, 3.6f);
            lens.transform.localRotation = Quaternion.LookRotation(new Vector3(0, -.05f, -1));
            lens.clearFlags = CameraClearFlags.SolidColor;
            lens.backgroundColor = new Color(0, 0, 0, 0);
            lens.fieldOfView = 34;
            lens.nearClipPlane = .5f;
            lens.farClipPlane = 8;
            lens.targetTexture = Texture;
            lens.enabled = false;
            var light = new GameObject("Vorschaulicht").AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localRotation = Quaternion.Euler(35, 150, 0);
            light.type = LightType.Point;
            light.range = 9;
            light.intensity = 2.2f;
            light.transform.localPosition = new Vector3(1.6f, 2.2f, 2.6f);
        }

        /// <summary>Renders while shown; off otherwise.</summary>
        public void Show(bool shown)
        {
            if (lens && lens.enabled != shown) lens.enabled = shown;
        }

        private void Update()
        {
            if (lens && lens.enabled) turntable.Rotate(0, 24 * Time.unscaledDeltaTime, 0, Space.Self);
        }

        private void OnDestroy()
        {
            if (Texture) { Texture.Release(); Destroy(Texture); }
            if (finish) Destroy(finish);
        }
    }
}
