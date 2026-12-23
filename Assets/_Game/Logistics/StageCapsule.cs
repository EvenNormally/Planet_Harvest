using System.Collections.Generic;
using PlanetHarvest.Art;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Logistics
{
    /// <summary>
    /// The container of one material in the ring round the cannon. Every material has its own model (template
    /// SE_Capsule_&lt;<see cref="ContainerKind"/>&gt;: pivot at the foot, neck at the top) and its own pedestal, and all of
    /// them stand there all the time. While the running stage asks for the material the container is open: exactly as
    /// large as the requirement (ENTSCHEIDUNGEN.md #362), with fill level, sign and lit lamp. The loader arm fetches it
    /// once it is full, it disappears into the barrel, and the pedestal stays empty until the next stage. Otherwise it is
    /// sealed: dark, empty, lamp off; what arrives of its material is sold on the spot. E at an open container loads only
    /// its material from the backpack. Without a model a plain glass cylinder stands in.
    /// </summary>
    public sealed class StageCapsule : MonoBehaviour
    {
        /// <summary>Stage volumes (m³) at which the capsule shows its smallest and its largest size.</summary>
        public const float SmallCubicMetres = 5, LargeCubicMetres = 500000;
        /// <summary>Scale of the capsule at the largest stage (the smallest is 1): the size grows with the logarithm.</summary>
        public const float LargestScale = 1.75f;
        /// <summary>
        /// Height of every template and the largest diameter one may have at scale 1 (m; contract with
        /// Tools/Blender/kanone). The real size of a container is measured on its model.
        /// </summary>
        public const float TemplateHeight = 3, TemplateDiameter = 1.7f;
        /// <summary>Room a sign takes above a container (m).</summary>
        public const float SignRoom = 1.1f;

        /// <summary>Share of the screen height at which the container changes to its second and third detail level, and where it ends.</summary>
        private const float Lod1At = .11f, Lod2At = .04f, CulledAt = .006f;
        private const string Lod1Suffix = "_LOD1", Lod2Suffix = "_LOD2";
        /// <summary>Names of the parts of a template: its own name plus these.</summary>
        public const string FillSuffix = "_Fill", GlassSuffix = "_Glass", LampSuffix = "_Lamp";

        private static readonly int TintId = Shader.PropertyToID("_Tint"), AlphaId = Shader.PropertyToID("_Alpha"), GlowId = Shader.PropertyToID("_Glow");
        private const float GlassAlpha = .16f, GlassGlow = .3f, SealedGlassAlpha = .42f, SealedGlassGlow = .04f, LampOff = .02f;
        /// <summary>A sealed container is dimmed by this (its design stays readable), its glass goes smoky.</summary>
        private static readonly Color SealedTint = new Color(.70f, .72f, .76f), SealedGlassTint = new Color(.42f, .46f, .52f);

        /// <summary>What this container is for (never changes: one container per material).</summary>
        public MaterialId Material { get; private set; }
        /// <summary>The running stage asks for the material: the container is open and takes it.</summary>
        public bool InStage { get; private set; }
        /// <summary>Height of the neck above the foot at the current size (where the claw holds it).</summary>
        public float NeckHeight => height * transform.localScale.y;
        /// <summary>Radius of the neck the claw closes on, at the current size.</summary>
        public float NeckRadius => LoaderArm.ClosedRadius * transform.localScale.x;
        /// <summary>Largest radius at the current size.</summary>
        public float Radius => radius * transform.localScale.x;
        /// <summary>The visible contents (scaled in y with the load), or null.</summary>
        public Transform Filling => fill;
        /// <summary>
        /// Direction the front of the model looks at in its own frame (degrees, 0 = +z): model property ph_slot_angle of the
        /// template. The elevator turns it outwards.
        /// </summary>
        internal float Front { get; private set; }

        private Transform fill;
        private Vector3 fillRest;
        private Renderer[] fillRenderers;
        private readonly List<Renderer> shell = new List<Renderer>(), glass = new List<Renderer>();
        private readonly List<(Renderer renderer, int slot)> lamp = new List<(Renderer, int)>();
        private TextMeshPro label;
        private CapsuleCollider hitBox;
        /// <summary>Solid body of the sealed container, on a child of its own: aiming at it is not aiming at a container that takes something.</summary>
        private GameObject lid;
        private MaterialPropertyBlock block;
        private Color colour = Color.white;
        private float height = TemplateHeight, radius = TemplateDiameter * .5f, shownFill = -1;
        private long shownLoad = -1, shownCapacity = -1;
        private CapsuleState shownState = (CapsuleState)(-1);
        private int shownLanguage = -1;
        private bool shownKnown;
        private string materialName;

        /// <summary>Size of a capsule for a stage requirement: 1 at a few m³, <see cref="LargestScale"/> at the largest stages.</summary>
        public static float ScaleFor(long capacity)
        {
            float cubicMetres = Mathf.Max(1, capacity / (float)HarvestInventory.CubicMetre);
            float t = Mathf.InverseLerp(Mathf.Log10(SmallCubicMetres), Mathf.Log10(LargeCubicMetres), Mathf.Log10(cubicMetres));
            return Mathf.Lerp(1, LargestScale, t);
        }

        /// <summary>Builds the container of a material under <paramref name="parent"/> (hidden until the elevator opens or seals it).</summary>
        internal static StageCapsule Create(Transform parent, Transform template, Material hardware, in MaterialSpec spec)
        {
            Transform body;
            string part;
            if (template)
            {
                body = Instantiate(template.gameObject, parent).transform;
                part = template.name;
                body.gameObject.SetActive(true);
            }
            else
            {
                part = SpaceElevatorRig.CapsulePrefix;
                body = new GameObject().transform;
                body.SetParent(parent, false);
                FieldProps.Part(body, "Glaskolben", PrimitiveType.Cylinder, Vector3.up * 1.4f, new Vector3(TemplateDiameter, 1.4f, TemplateDiameter),
                    new Color(.62f, .8f, .86f), hardware);
                FieldProps.Part(body, "Hals", PrimitiveType.Cylinder, Vector3.up * 2.9f, new Vector3(.7f, .1f, .7f), new Color(.24f, .33f, .36f), hardware);
                var content = FieldProps.Part(body, "Inhalt", PrimitiveType.Cylinder, Vector3.up * 1.4f,
                    new Vector3(TemplateDiameter * .86f, 1.3f, TemplateDiameter * .86f), Color.white, hardware);
                // The stand-in's cylinder has its pivot in the middle: a holder at the bottom makes it grow upwards.
                var holder = new GameObject(part + FillSuffix).transform;
                holder.SetParent(body, false);
                holder.localPosition = Vector3.up * .1f;
                content.transform.SetParent(holder, true);
            }
            body.name = $"Behälter {spec.Id}";
            body.localRotation = Quaternion.identity;
            var capsule = body.gameObject.AddComponent<StageCapsule>();
            capsule.Material = spec.Id;
            capsule.colour = spec.ContainerColor;
            capsule.Build(template, part);
            return capsule;
        }

        private void Build(Transform template, string part)
        {
            block = new MaterialPropertyBlock();
            var info = template ? template.GetComponent<ModelPart>() : null;
            if (info) Front = info.SlotAngle;
            Measure(info);
            fill = ModelLibrary.Find(transform, part + FillSuffix);
            if (fill)
            {
                fillRest = fill.localScale;
                fillRenderers = fill.GetComponentsInChildren<Renderer>(true);
            }
            var pane = ModelLibrary.Find(transform, part + GlassSuffix);
            if (pane) glass.AddRange(pane.GetComponentsInChildren<Renderer>(true));
            var light = ModelLibrary.Find(transform, part + LampSuffix);
            var lampParts = new List<Renderer>();
            if (light) lampParts.AddRange(light.GetComponentsInChildren<Renderer>(true));
            foreach (var renderer in lampParts)
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++) if (ModelLibrary.IsGlow(slots[i])) lamp.Add((renderer, i));
            }
            // The stand-in carries its colours in property blocks: it is left as it is.
            foreach (var renderer in template ? GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>())
                if (!glass.Contains(renderer) && !lampParts.Contains(renderer) && !(fill && renderer.transform.IsChildOf(fill))) shell.Add(renderer);
            BuildLevels();
            // Colliders of the copy would stop the players twice: one clean hit box for aiming and standing.
            foreach (var old in GetComponentsInChildren<Collider>(true)) Destroy(old);
            hitBox = AddHull(gameObject);
            lid = new GameObject("Verschlossen") { layer = gameObject.layer };
            lid.transform.SetParent(transform, false);
            AddHull(lid);
            lid.SetActive(false);
            label = UI.WorldLabel.Create(transform, "Schild", Vector3.up * (height + .55f), new Vector2(3.2f, .9f), TextAlignmentOptions.Center);
            gameObject.SetActive(false);
        }

        private CapsuleCollider AddHull(GameObject owner)
        {
            var hull = owner.AddComponent<CapsuleCollider>();
            hull.direction = 1;
            hull.height = height;
            hull.radius = radius;
            hull.center = Vector3.up * height * .5f;
            return hull;
        }

        /// <summary>Neck height from the body of the template, radius from everything that belongs to the container.</summary>
        private void Measure(ModelPart info)
        {
            if (info && info.Bounds.size.y > .5f) height = info.Bounds.max.y;
            float widest = 0;
            foreach (var filter in GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh || IsLower(filter.name)) continue;
                var bounds = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = bounds.center + Vector3.Scale(bounds.extents, new Vector3(i & 1, (i >> 1) & 1, (i >> 2) & 1) * 2 - Vector3.one);
                    Vector3 local = transform.InverseTransformPoint(filter.transform.TransformPoint(corner));
                    // The corners of the box lie outside a round body: its half width is what counts.
                    widest = Mathf.Max(widest, Mathf.Abs(local.x), Mathf.Abs(local.z));
                }
            }
            if (widest > .1f) radius = Mathf.Min(widest, TemplateDiameter * .5f);
        }

        private static bool IsLower(string name) => name.EndsWith(Lod1Suffix) || name.EndsWith(Lod2Suffix);

        /// <summary>
        /// The model's lower detail levels hang under their part and belong to the LOD group of the cannon; the copy gets a
        /// group of its own, so a container far away costs next to nothing.
        /// </summary>
        private void BuildLevels()
        {
            List<Renderer> full = new List<Renderer>(), lower = new List<Renderer>(), lowest = new List<Renderer>();
            foreach (var renderer in GetComponentsInChildren<Renderer>(true))
                (renderer.name.EndsWith(Lod1Suffix) ? lower : renderer.name.EndsWith(Lod2Suffix) ? lowest : full).Add(renderer);
            if (lower.Count == 0 && lowest.Count == 0) return;
            var group = gameObject.AddComponent<LODGroup>();
            if (lower.Count == 0 || lowest.Count == 0)
                group.SetLODs(new[] { new LOD(Lod1At, full.ToArray()), new LOD(CulledAt, (lower.Count > 0 ? lower : lowest).ToArray()) });
            else
                group.SetLODs(new[] { new LOD(Lod1At, full.ToArray()), new LOD(Lod2At, lower.ToArray()), new LOD(CulledAt, lowest.ToArray()) });
            group.RecalculateBounds();
        }

        /// <summary>The pedestal stays empty: an older save has already covered the stage's requirement.</summary>
        internal void Hide()
        {
            InStage = false;
            gameObject.SetActive(false);
        }

        /// <summary>Opens the container for a stage requirement of <paramref name="capacity"/>.</summary>
        internal void Open(long capacity)
        {
            InStage = true;
            Forget();
            Resize(ScaleFor(capacity));
            lid.SetActive(false);
            Dress(false);
            gameObject.SetActive(true);
        }

        /// <summary>The stage does not ask for the material: closed, dark and in its smallest size.</summary>
        internal void Seal()
        {
            InStage = false;
            Forget();
            Resize(1);
            hitBox.enabled = false;
            lid.SetActive(true);
            if (fill) fill.gameObject.SetActive(false);
            Dress(true);
            label.gameObject.SetActive(false);
            gameObject.SetActive(true);
        }

        private void Forget()
        {
            materialName = null;
            shownLoad = shownCapacity = -1;
            shownFill = -1;
            shownState = (CapsuleState)(-1);
            shownLanguage = -1;
            shownKnown = false;
        }

        private void Resize(float scale)
        {
            transform.localScale = Vector3.one * scale;
            // The sign keeps its size whatever the capsule's.
            label.transform.localScale = Vector3.one / scale;
            label.transform.localPosition = Vector3.up * (height + .55f / scale);
        }

        /// <summary>Colours of the open or the sealed container.</summary>
        private void Dress(bool closed)
        {
            block.Clear();
            block.SetColor(TintId, SealedTint);
            // Open containers draw without a property block, like the rest of the cannon.
            foreach (var renderer in shell) renderer.SetPropertyBlock(closed ? block : null);
            // The see-through slot of the model is made for glowing fields; a jar is clear in the middle and only
            // shows at its grazing edge, so the load keeps its colour.
            block.Clear();
            block.SetColor(TintId, closed ? SealedGlassTint : Color.white);
            block.SetFloat(AlphaId, closed ? SealedGlassAlpha : GlassAlpha);
            block.SetFloat(GlowId, closed ? SealedGlassGlow : GlassGlow);
            foreach (var renderer in glass) renderer.SetPropertyBlock(block);
            if (fillRenderers != null)
            {
                block.Clear();
                block.SetColor(TintId, colour);
                foreach (var renderer in fillRenderers) renderer.SetPropertyBlock(block);
            }
            Light(closed ? SealedTint : Color.white, closed ? LampOff : ModelLibrary.GlowStrength);
        }

        private void Light(Color tint, float glow)
        {
            block.Clear();
            block.SetColor(TintId, tint);
            block.SetFloat(GlowId, glow);
            foreach (var (renderer, slot) in lamp) renderer.SetPropertyBlock(block, slot);
        }

        /// <summary>Open container: shows load and state. Text is rebuilt only when a shown number, the state or the language changed.</summary>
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
            if (state != shownState)
                // Lamp: ochre while it fills, mint once it is full and on its way.
                Light(state == CapsuleState.Filling ? (Color)UI.UiKit.Selection : (Color)UI.UiKit.Mint, ModelLibrary.GlowStrength);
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

        /// <summary>
        /// Sealed container: its sign says that the material is sold on the spot. A material the crew has not found yet
        /// (<paramref name="known"/> false) gets no sign.
        /// </summary>
        internal void ShowSealed(string name, bool known)
        {
            if (known == shownKnown && shownLanguage == UI.Localization.Revision && name == materialName) return;
            shownKnown = known;
            shownLanguage = UI.Localization.Revision;
            materialName = name;
            if (label.gameObject.activeSelf != known) label.gameObject.SetActive(known);
            if (!known) return;
            UI.WorldLabel.Write(label, UI.WorldLabel.TwoLines(name.ToUpperInvariant(), UI.Localization.Text("stage.sold")));
            UI.WorldLabel.Accent(label, UI.UiKit.Muted);
        }
    }
}
