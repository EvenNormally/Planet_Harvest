using PlanetHarvest.Mining;
using PlanetHarvest.Art;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PlanetHarvest.Player
{
    public sealed class FieldEquipment : MonoBehaviour
    {
        [SerializeField] private GameObject[] items;
        [SerializeField] private ToolUpgradeSet upgradeSet;
        [SerializeField] private ModelLibrary modelLibrary;
        private static readonly Key[] Keys =
            { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };
        private readonly System.Collections.Generic.List<HotbarEntry> entries = new System.Collections.Generic.List<HotbarEntry>(Hotbar.MaxSlots);
        public bool ShowingTool => HoldsTool && models[(int)Tools.Active].activeSelf;
        /// <summary>Index of the selected hotbar tile (see <see cref="Hotbar"/>).</summary>
        public int Slot { get; private set; }
        /// <summary>Hotbar tiles: owned tools, scanner, unlocked buildings. Never materials.</summary>
        public System.Collections.Generic.IReadOnlyList<HotbarEntry> Entries => entries;
        public HotbarEntry Current => Slot < entries.Count ? entries[Slot] : HotbarEntry.ForTool(Tools.Active);
        /// <summary>The selected tile is a hand tool (mining, harvesting).</summary>
        public bool HoldsTool => Current.Kind == HotbarKind.Tool;
        /// <summary>Changes whenever the tiles change (HUD rebuild).</summary>
        public int EntriesRevision { get; private set; }
        public MiningTools Tools { get; } = new MiningTools();
        /// <summary>This crew member's consumables (dynamite stock, blast charge level).</summary>
        public Consumables Consumables { get; } = new Consumables();
        /// <summary>The selected tile is a consumable (left click throws it).</summary>
        public bool HoldsConsumable => Current.Kind == HotbarKind.Consumable;
        public ToolUpgrades Upgrades { get; private set; }
        public UpgradeCatalog UpgradeCatalog => Upgrades.Catalog;
        private readonly GameObject[] models = new GameObject[MiningTools.Count];
        private readonly Transform[][] spindles = new Transform[MiningTools.Count][];
        /// <summary>Inner motion per tool (v3 models, <see cref="ToolRigs"/>); null keeps the older spin-while-striking.</summary>
        private readonly ToolRig[] rigs = new ToolRig[MiningTools.Count];
        private readonly ToolRigBinding[] bindings = new ToolRigBinding[MiningTools.Count];
        /// <summary>When a tool was last put away (its recharge keeps running meanwhile).</summary>
        private readonly float[] hiddenSince = new float[MiningTools.Count];
        private ToolRig scannerRig;
        private ToolRigBinding scannerBinding;
        private int shownTool = -1;
        private bool scannerShown;
        /// <summary>
        /// Hand model per tool tier and, for models without a rig, the parts that spin while cutting. Models with a rig
        /// (Tools/Blender/werkzeuge → <see cref="ToolRigs"/>) take their scale, hand pose and motion from it.
        /// </summary>
        private static readonly (GameModel model, float scale, string[] spinning)[] ToolModels =
        {
            (GameModel.HandDrill, .82f, new[] { "Spindel" }),
            (GameModel.LaserPick, 1.1f, new[] { "Emitter" }),
            (GameModel.DrillGlove, 1.2f, new[] { "Spindel" }),
            (GameModel.SuctionTrunk, .95f, new[] { "Duese" }),
            (GameModel.PlasmaDrill, .85f, new[] { "Spindel" }),
            (GameModel.TwinRotorDrill, .74f, new[] { "Spindel_L", "Spindel_R" }),
            // Alien tools: floating rings and lenses turn instead of spindles (Art Bible „Alien-Tech“).
            (GameModel.AlienResonanceFork, 1f, new[] { "Ring" }),
            (GameModel.AlienPlasmaLash, 1f, new[] { "Ring" }),
            (GameModel.AlienGravityGrapple, 1f, new[] { "Ring" }),
            (GameModel.AlienPhaseSplitter, 1f, new[] { "Ring" }),
            (GameModel.AlienNaniteHive, 1f, new[] { "Ring" }),
            (GameModel.AlienSingularityLauncher, 1f, new[] { "Ring" }),
        };

        private GameObject scanner, dynamite;
        private float scannerUntil;
        private Material finish;
        private float swing, draw;
        private Quaternion rest;
        private Vector3 restPosition;

        private void Awake()
        {
            if (upgradeSet == null) throw new MissingReferenceException($"{name}: Werkzeug-Upgrades fehlen.");
            Upgrades = new ToolUpgrades(upgradeSet.CreateCatalog());
            Hotbar.Compose(Tools, Consumables, false, false, false, entries);
            rest = transform.localRotation;
            restPosition = transform.localPosition;
            finish = FieldProps.Finish();
            items[0].SetActive(false);
            var drill = new GameObject("Kernbohrer");
            drill.transform.SetParent(transform, false);
            models[2] = drill;
            var model = modelLibrary ? modelLibrary.Spawn(GameModel.HandDrill, drill.transform, finish) : null;
            if (model) model.name = "Modell";
            Color mint = new Color(.25f,.77f,.64f), dark = new Color(.16f,.23f,.26f);
            if (model) { FinishVariants(drill); return; }
            FieldProps.Part(drill.transform, "Griff", PrimitiveType.Cube, new Vector3(0,-.08f,0),
                new Vector3(.063f,.20f,.085f), dark, finish);
            FieldProps.Part(drill.transform, "Motor", PrimitiveType.Cube, new Vector3(0,.07f,.02f),
                new Vector3(.15f,.145f,.24f), mint, finish);
            Color orange = new Color(.98f,.57f,.16f);
            FieldProps.Part(drill.transform, "Motorschutz", PrimitiveType.Cube, new Vector3(0,.13f,-.035f),
                new Vector3(.165f,.05f,.19f), orange, finish);
            FieldProps.Part(drill.transform, "Griffbügel", PrimitiveType.Cube, new Vector3(0,.19f,-.025f),
                new Vector3(.035f,.03f,.125f), dark, finish);
            for (int side = -1; side <= 1; side += 2)
            {
                FieldProps.Part(drill.transform, "Bügelstütze", PrimitiveType.Cube, new Vector3(0,.16f,-.025f + side*.06f),
                    new Vector3(.035f,.07f,.025f), dark, finish);
                FieldProps.Part(drill.transform, "Anzeige", PrimitiveType.Cube, new Vector3(side*.078f,.072f,-.025f),
                    new Vector3(.009f,.044f,.067f), new Color(.25f,1,.89f), finish);
            }
            var chuck = FieldProps.Part(drill.transform, "Bohrfutter", PrimitiveType.Cylinder, new Vector3(0,.07f,.14f),
                new Vector3(.127f,.033f,.127f), orange, finish);
            chuck.transform.localRotation = Quaternion.Euler(90,0,0);
            var spindle = new GameObject("Spindel").transform;
            spindle.SetParent(drill.transform, false);
            spindle.localPosition = new Vector3(0,.07f,.13f);
            for (int i = 0; i < 6; i++)
            {
                float width = .085f - i*.011f;
                var tooth = FieldProps.Part(spindle, "Schneide", PrimitiveType.Cube, Vector3.forward * (.02f+i*.031f),
                    new Vector3(width,width,.048f), i%2==0 ? Color.gray : dark, finish);
                tooth.transform.localRotation = Quaternion.Euler(0,0,i*28);
            }
            FinishVariants(drill);
        }

        private void FinishVariants(GameObject drill)
        {
            // Each tier holds its own Blender model; a missing model falls back to a copy of the drill assembly.
            for (int i = 0; i < models.Length; i++)
            {
                var (model, scale, spinning) = ToolModels[i];
                var holder = new GameObject(MiningTools.Spec((MiningTool)i).Name);
                holder.transform.SetParent(transform, false);
                var instance = modelLibrary ? modelLibrary.Spawn(model, holder.transform, finish) : null;
                if (!instance) Instantiate(drill, holder.transform).SetActive(true);
                var rig = instance ? ToolRigs.For(model) : null;
                holder.transform.localScale = Vector3.one * (rig != null ? rig.HandScale : scale);
                if (rig != null) holder.transform.SetLocalPositionAndRotation(rig.HandPosition, Quaternion.Euler(rig.HandEuler));
                models[i] = holder;
                var parts = new System.Collections.Generic.List<Transform>();
                foreach (var name in spinning)
                {
                    var part = ModelLibrary.Find(holder.transform, name);
                    if (part) parts.Add(part);
                }
                if (parts.Count == 0) parts.Add(ModelLibrary.Find(holder.transform, "Spindel"));
                spindles[i] = parts.ToArray();
                if (rig != null)
                {
                    rigs[i] = new ToolRig(rig) { Recharge = MiningTools.Spec((MiningTool)i).RepeatSeconds };
                    bindings[i] = new ToolRigBinding(rig, instance.transform);
                }
                holder.SetActive(i == 0);
            }
            var scan = modelLibrary ? modelLibrary.Spawn(GameModel.ResidueScanner, transform, finish) : null;
            if (scan)
            {
                scanner = scan.gameObject;
                var rig = ToolRigs.For(GameModel.ResidueScanner);
                if (rig != null)
                {
                    // v3 scanner: dish along +Z, display towards the player
                    scan.SetLocalPositionAndRotation(rig.HandPosition, Quaternion.Euler(rig.HandEuler));
                    scan.localScale = Vector3.one * rig.HandScale;
                    scannerRig = new ToolRig(rig);
                    scannerBinding = new ToolRigBinding(rig, scan);
                }
                else
                {
                    scan.localRotation = Quaternion.Euler(0, 180, 0);
                    scan.localScale = Vector3.one * 1.1f;
                }
                scanner.SetActive(false);
            }
            dynamite = DynamiteStick(transform, finish);
            drill.SetActive(false);
        }

        /// <summary>Hand model of a dynamite stick: red tube, dark cap, short fuse.</summary>
        private static GameObject DynamiteStick(Transform parent, Material finish)
        {
            var stick = new GameObject("Dynamitstange");
            stick.transform.SetParent(parent, false);
            stick.transform.localRotation = Quaternion.Euler(-20, 0, -12);
            var tube = FieldProps.Part(stick.transform, "Huelse", PrimitiveType.Cylinder, Vector3.zero,
                new Vector3(.055f, .11f, .055f), new Color(.86f, .16f, .12f), finish);
            tube.transform.localRotation = Quaternion.identity;
            FieldProps.Part(stick.transform, "Kappe", PrimitiveType.Cylinder, Vector3.up * .112f,
                new Vector3(.058f, .006f, .058f), new Color(.16f, .12f, .14f), finish);
            FieldProps.Part(stick.transform, "Zuendschnur", PrimitiveType.Cube, Vector3.up * .145f,
                new Vector3(.008f, .06f, .008f), new Color(.92f, .86f, .7f), finish);
            stick.SetActive(false);
            return stick;
        }

        /// <summary>Steps a rig and puts its parts where it says.</summary>
        private static void Animate(ToolRig rig, ToolRigBinding binding, float dt)
        {
            rig.Step(dt);
            binding.Apply(rig);
        }

        /// <summary>Shows the residue scanner in the hand for a moment (Z). A scan that actually ran turns the dish and
        /// sends the search pulse over the display; a find brings up the target mark.</summary>
        public void ShowScanner(bool scanned = false, bool found = false)
        {
            if (!scanner) return;
            scannerUntil = Time.time + 1.6f;
            draw = .16f;
            if (!scanned || scannerRig == null) return;
            if (!scannerShown)
            {
                scannerRig.Reset();
                scannerShown = true;
            }
            scannerRig.Strike();
            if (found) scannerRig.Mark();
        }

        /// <summary>Inner motion of the residue scanner (tests, previews); null without a v3 model.</summary>
        public ToolRig ScannerRig => scannerRig;

        private void OnDestroy() => Destroy(finish);

        /// <summary>Rebuilds the tiles from what is owned and unlocked; the selection follows the active tool.</summary>
        public void Compose(bool scanner, bool beam, bool robot)
        {
            var previous = Current;
            int count = entries.Count;
            ComposeBuffer.Clear();
            ComposeBuffer.AddRange(entries);
            Hotbar.Compose(Tools, Consumables, scanner, beam, robot, entries);
            bool changed = count != entries.Count;
            for (int i = 0; !changed && i < count; i++) changed = !entries[i].SameCount(ComposeBuffer[i]);
            if (changed) EntriesRevision++;
            if (previous.Kind == HotbarKind.Tool) previous = HotbarEntry.ForTool(Tools.Active);
            int index = IndexOf(previous);
            if (index < 0) index = IndexOf(HotbarEntry.ForTool(Tools.Active));
            if (index != Slot && index >= 0) { Slot = index; draw = .16f; RefreshHands(); }
            else if (changed) RefreshHands();
        }

        private static readonly System.Collections.Generic.List<HotbarEntry> ComposeBuffer = new System.Collections.Generic.List<HotbarEntry>(Hotbar.MaxSlots);

        public int IndexOf(HotbarEntry entry)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].Same(entry)) return i;
            return -1;
        }

        public void Select(int slot, HarvestInventory pack)
        {
            Slot = Mathf.Clamp(slot, 0, Mathf.Max(0, entries.Count - 1));
            draw = .16f;
            Refresh(pack);
        }

        private void RefreshHands()
        {
            bool scanning = Time.time < scannerUntil || Current.Kind == HotbarKind.Scanner;
            bool tool = HoldsTool && !scanning;
            for (int i = 0; i < models.Length; i++) if (models[i]) models[i].SetActive(tool && i == (int)Tools.Active);
            if (scanner) scanner.SetActive(scanning && Current.Kind != HotbarKind.Building && Current.Kind != HotbarKind.BuildTool);
            if (dynamite) dynamite.SetActive(HoldsConsumable && !scanning);
        }

        public void Refresh(HarvestInventory pack)
        {
            // Materials are no longer held in the hand; the old sample models stay hidden.
            for (int i = 0; i < items.Length; i++) if (items[i]) items[i].SetActive(false);
            RefreshHands();
        }

        /// <summary>
        /// Reads keys 1–9 and 0, the mouse wheel and the shoulder buttons. Returns the newly chosen tile index or -1.
        /// The caller decides what a tile does (equip, scan, build mode).
        /// </summary>
        public int ReadSelection()
        {
            if (entries.Count == 0) return -1;
            int next = Slot;
            var keyboard = Keyboard.current;
            for (int i = 0; i < Keys.Length && i < entries.Count; i++)
                if (keyboard != null && keyboard[Keys[i]].wasPressedThisFrame) next = i;
            float scroll = Mouse.current?.scroll.ReadValue().y ?? 0;
            var pad = Gamepad.current;
            if (scroll < 0 || (pad != null && pad.rightShoulder.wasPressedThisFrame)) next++;
            if (scroll > 0 || (pad != null && pad.leftShoulder.wasPressedThisFrame)) next--;
            next = (next + entries.Count) % entries.Count;
            return next != Slot ? next : (keyboard != null && next < Keys.Length && keyboard[Keys[next]].wasPressedThisFrame ? next : -1);
        }

        /// <summary>A cut actually happened: hand swing plus the tool's work motion. Rejected uses never call this.</summary>
        public void Strike()
        {
            Swing();
            rigs[(int)Tools.Active]?.Strike();
        }

        /// <summary>Hand swing only (throwing dynamite): the held tool's work motion stays at rest.</summary>
        public void Swing() => swing = 0.28f;

        /// <summary>Inner motion of the active tool (tests, previews); null for tools without a v3 model.</summary>
        public ToolRig ActiveRig => rigs[(int)Tools.Active];

        private void LateUpdate()
        {
            swing = Mathf.Max(0, swing - Time.deltaTime);
            draw = Mathf.Max(0, draw - Time.deltaTime);
            float phase = 1 - swing / .28f;
            float arc = Mathf.Sin(Mathf.PI * Mathf.Pow(phase, .67f));
            float lift = Mathf.Sin(Mathf.PI * draw / .16f);
            bool drill = HoldsTool;
            if (scanner && scanner.activeSelf != ((drill && Time.time < scannerUntil) || Current.Kind == HotbarKind.Scanner)) RefreshHands();
            int active = (int)Tools.Active;
            int shown = drill && models[active] && models[active].activeSelf ? active : -1;
            if (shown != shownTool)
            {
                // equip or switch (also mid-animation): the newly shown tool starts in its idle state
                if (shownTool >= 0) hiddenSince[shownTool] = Time.time;
                if (shown >= 0) rigs[shown]?.Reset(Time.time - hiddenSince[shown]);
                shownTool = shown;
            }
            bool scanning = scanner && scanner.activeSelf;
            if (scanning != scannerShown)
            {
                if (scanning) scannerRig?.Reset();
                scannerShown = scanning;
            }
            if (scanning && scannerRig != null) Animate(scannerRig, scannerBinding, Time.deltaTime);
            var rig = shown >= 0 ? rigs[shown] : null;
            if (rig != null) Animate(rig, bindings[shown], Time.deltaTime);
            else if (drill && swing > 0)
                foreach (var spindle in spindles[active])
                    if (spindle) spindle.Rotate(0,0,Time.deltaTime * (spindle.name.EndsWith("_L") ? -1050 : 1050));
            transform.localPosition = restPosition + new Vector3(0, -.075f*lift - .025f*arc, (drill ? .06f : .032f)*arc);
            transform.localRotation = rest * Quaternion.Euler((drill ? 4 : 38)*arc + 12*lift,-14*arc,7*arc);
        }

    }
}
