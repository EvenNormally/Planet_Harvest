using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// One container of the running stage in the loading bay of the cannon: a glass capsule exactly as large as what
    /// the stage asks of its material (ENTSCHEIDUNGEN.md #362). It fills where it stands, the loader arm fetches it
    /// once it is full, and it disappears into the barrel. The body is a copy of the model's template (SE_Capsule:
    /// pivot at the foot, neck at the top); without a model a plain glass cylinder stands in. E at a capsule loads
    /// only its material from the backpack.
    /// </summary>
    public sealed class StageCapsule : MonoBehaviour
    {
        /// <summary>Stage volumes (m³) at which the capsule shows its smallest and its largest size.</summary>
        public const float SmallCubicMetres = 5, LargeCubicMetres = 500000;
        /// <summary>Scale of the capsule at the largest stage (the smallest is 1): the size grows with the logarithm.</summary>
        public const float LargestScale = 1.75f;
        /// <summary>Height and diameter of the template at scale 1 (m); read from the model where it has one.</summary>
        public const float TemplateHeight = 3, TemplateDiameter = 1.7f;

        private static readonly int TintId = Shader.PropertyToID("_Tint"), AlphaId = Shader.PropertyToID("_Alpha"), GlowId = Shader.PropertyToID("_Glow");
        private const float GlassAlpha = .16f, GlassGlow = .3f;

        public MaterialId Material { get; private set; }
        /// <summary>Height of the neck above the foot at the current size (where the claw holds it).</summary>
        public float NeckHeight => height * transform.localScale.y;
        /// <summary>Radius of the neck the claw closes on, at the current size.</summary>
        public float NeckRadius => LoaderArm.ClosedRadius * transform.localScale.x;
        /// <summary>Largest radius at the current size.</summary>
        public float Radius => TemplateDiameter * .5f * transform.localScale.x;

        private Transform fill;
        private Vector3 fillRest;
        private Renderer[] fillRenderers;
        private TextMeshPro label;
        private CapsuleCollider hitBox;
        private MaterialPropertyBlock block;
        private float height = TemplateHeight, shownFill = -1;
        private long shownLoad = -1, shownCapacity = -1;
        private CapsuleState shownState = (CapsuleState)(-1);
        private int shownLanguage = -1;
        private string materialName;

        /// <summary>Size of a capsule for a stage requirement: 1 at a few m³, <see cref="LargestScale"/> at the largest stages.</summary>
        public static float ScaleFor(long capacity)
        {
            float cubicMetres = Mathf.Max(1, capacity / (float)HarvestInventory.CubicMetre);
            float t = Mathf.InverseLerp(Mathf.Log10(SmallCubicMetres), Mathf.Log10(LargeCubicMetres), Mathf.Log10(cubicMetres));
            return Mathf.Lerp(1, LargestScale, t);
        }

        /// <summary>Builds an empty capsule under <paramref name="parent"/> (hidden until a stage needs it).</summary>
        internal static StageCapsule Create(Transform parent, Transform template, Material hardware, int number)
        {
            Transform body;
            if (template)
            {
                body = Instantiate(template.gameObject, parent).transform;
                // The model's lower detail levels hang under their part and belong to the LOD group of the cannon; a
                // copy would draw all of them at once.
                foreach (var part in body.GetComponentsInChildren<Transform>(true))
                {
                    if (!part || part == body || !(part.name.EndsWith("_LOD1") || part.name.EndsWith("_LOD2"))) continue;
                    part.SetParent(null, false);
                    Destroy(part.gameObject);
                }
                body.gameObject.SetActive(true);
            }
            else
            {
                body = new GameObject().transform;
                body.SetParent(parent, false);
                FieldProps.Part(body, "Glaskolben", PrimitiveType.Cylinder, Vector3.up * 1.4f, new Vector3(TemplateDiameter, 1.4f, TemplateDiameter),
                    new Color(.62f, .8f, .86f), hardware);
                FieldProps.Part(body, "Hals", PrimitiveType.Cylinder, Vector3.up * 2.9f, new Vector3(.7f, .1f, .7f), new Color(.24f, .33f, .36f), hardware);
                var content = FieldProps.Part(body, SpaceElevatorRig.CapsuleFillName, PrimitiveType.Cylinder, Vector3.up * 1.4f,
                    new Vector3(TemplateDiameter * .86f, 1.3f, TemplateDiameter * .86f), Color.white, hardware);
                // The stand-in's cylinder has its pivot in the middle: a holder at the bottom makes it grow upwards.
                var holder = new GameObject(SpaceElevatorRig.CapsuleFillName + " Halter").transform;
                holder.SetParent(body, false);
                holder.localPosition = Vector3.up * .1f;
                content.transform.SetParent(holder, true);
                content.name = "Inhalt";
                holder.name = SpaceElevatorRig.CapsuleFillName;
            }
            body.name = $"Stufenkapsel {number}";
            body.localRotation = Quaternion.identity;
            var capsule = body.gameObject.AddComponent<StageCapsule>();
            capsule.Build(template);
            return capsule;
        }

        private void Build(Transform template)
        {
            block = new MaterialPropertyBlock();
            var info = template ? template.GetComponent<ModelPart>() : null;
            if (info && info.Bounds.size.y > .5f) height = info.Bounds.max.y;
            fill = ModelLibrary.Find(transform, SpaceElevatorRig.CapsuleFillName);
            if (fill)
            {
                fillRest = fill.localScale;
                fillRenderers = fill.GetComponentsInChildren<Renderer>(true);
            }
            // The see-through slot of the model is made for glowing fields; a jar is clear in the middle and only
            // shows at its grazing edge, so the load keeps its colour.
            var glass = ModelLibrary.Find(transform, SpaceElevatorRig.CapsuleGlassName);
            if (glass)
            {
                foreach (var renderer in glass.GetComponentsInChildren<Renderer>(true))
                {
                    renderer.GetPropertyBlock(block);
                    block.SetFloat(AlphaId, GlassAlpha);
                    block.SetFloat(GlowId, GlassGlow);
                    renderer.SetPropertyBlock(block);
                }
                block.Clear();
            }
            // Colliders of the copy would stop the players in the bay twice: one clean hit box for aiming and standing.
            foreach (var old in GetComponentsInChildren<Collider>(true)) Destroy(old);
            hitBox = gameObject.AddComponent<CapsuleCollider>();
            hitBox.direction = 1;
            hitBox.height = height;
            hitBox.radius = TemplateDiameter * .5f;
            hitBox.center = Vector3.up * height * .5f;
            label = UI.WorldLabel.Create(transform, "Schild", Vector3.up * (height + .55f), new Vector2(3.2f, .9f), TextAlignmentOptions.Center);
            gameObject.SetActive(false);
        }

        /// <summary>The bay stays empty: the stage has no (further) requirement for it.</summary>
        internal void Clear()
        {
            Material = MaterialId.None;
            gameObject.SetActive(false);
        }

        /// <summary>Makes this the container of a stage requirement.</summary>
        internal void Assign(MaterialSpec spec, long capacity)
        {
            Material = spec.Id;
            materialName = null;
            shownLoad = shownCapacity = -1;
            shownFill = -1;
            shownState = (CapsuleState)(-1);
            float scale = ScaleFor(capacity);
            transform.localScale = Vector3.one * scale;
            // The sign keeps its size whatever the capsule's.
            label.transform.localScale = Vector3.one / scale;
            label.transform.localPosition = Vector3.up * (height + .55f / scale);
            if (fillRenderers != null)
            {
                Color colour = spec.ContainerColor;
                foreach (var renderer in fillRenderers)
                {
                    renderer.GetPropertyBlock(block);
                    block.SetColor(TintId, colour);
                    renderer.SetPropertyBlock(block);
                }
            }
        }

        /// <summary>Shows load and state. Text is rebuilt only when a shown number, the state or the language changed.</summary>
        internal void Show(long load, long capacity, CapsuleState state, string name)
        {
            float level = capacity > 0 ? Mathf.Clamp01((float)load / capacity) : 0;
            if (state == CapsuleState.Lifting || state == CapsuleState.Chambered) level = 1;
            if (fill && !Mathf.Approximately(level, shownFill))
            {
                shownFill = level;
                fill.gameObject.SetActive(level > .002f);
                fill.localScale = new Vector3(fillRest.x, fillRest.y * Mathf.Max(.01f, level), fillRest.z);
            }
            const long unit = HarvestInventory.CubicMetre;
            if (load / unit == shownLoad && capacity == shownCapacity && state == shownState && shownLanguage == UI.Localization.Revision &&
                name == materialName) return;
            shownLoad = load / unit;
            shownCapacity = capacity;
            shownState = state;
            shownLanguage = UI.Localization.Revision;
            materialName = name;
            bool docked = state == CapsuleState.Filling || state == CapsuleState.Ready;
            if (label.gameObject.activeSelf != docked) label.gameObject.SetActive(docked);
            hitBox.enabled = docked;
            if (!docked) return;
            string status = state == CapsuleState.Ready ? UI.Localization.Text("stage.ready")
                : UI.Localization.Format("stage.fill", load / unit, (capacity + unit - 1) / unit);
            UI.WorldLabel.Write(label, UI.WorldLabel.TwoLines(name.ToUpperInvariant(), status));
            UI.WorldLabel.Accent(label, state == CapsuleState.Ready ? (Color)UI.UiKit.Mint : (Color)UI.IconKit.MaterialColor(Material));
        }
    }
}
