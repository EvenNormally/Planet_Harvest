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
        /// <summary>
        /// Index of the selected hotbar tile (fixed slots, see <see cref="Hotbar.ComposeFixed"/>): key 1–9 and 0 are the
        /// indices 0–9. Never an empty slot. The build plan and pin tiles are selected only while the wheel or a shoulder
        /// button rests on them; using them returns to the tile held before (<see cref="ReturnToHeld"/>).
        /// </summary>
        public int Slot { get; private set; }
        /// <summary>Always <see cref="Hotbar.MaxSlots"/> tiles: tools, build plan, pins, consumables, scanner, empty slots. Never materials.</summary>
        public System.Collections.Generic.IReadOnlyList<HotbarEntry> Entries => entries;
        public HotbarEntry Current => Slot < entries.Count ? entries[Slot] : HotbarEntry.ForTool(Tools.Active);
        /// <summary>The selected tile is a hand tool (mining, harvesting).</summary>
        public bool HoldsTool => Current.Kind == HotbarKind.Tool;
        /// <summary>This crew member's build shortcuts on the hotbar (saved per player, ENTSCHEIDUNGEN.md #174).</summary>
        public HotbarPins Pins { get; } = new HotbarPins();
        /// <summary>Last tile that was really in the hand (tool, scanner, consumable); the build plan never becomes it.</summary>
        private HotbarEntry held = HotbarEntry.ForTool(MiningTool.Pick);

        /// <summary>Tiles that go into the hand when selected (the build plan and pins are actions, empty slots nothing).</summary>
        public static bool Holdable(HotbarKind kind) =>
            kind == HotbarKind.Tool || kind == HotbarKind.Scanner || kind == HotbarKind.Consumable;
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

        /// <summary>Hand model and its first-person scale for a tool (remote avatars hold the same model, Characters/CharacterRig).</summary>
        public static (GameModel model, float scale) HandModel(MiningTool tool)
        {
            int i = Mathf.Clamp((int)tool, 0, ToolModels.Length - 1);
            return (ToolModels[i].model, ToolModels[i].scale);
        }

        /// <summary>Inner motion of a tool with the times of its bought stage (first person and figures alike).</summary>
        public static ToolRig CreateRig(MiningTool tool, ToolRigSpec spec, int level = 0)
        {
            float repeat = HandToolCatalog.Stage(tool, level).RepeatSeconds;
            // A sweep lasts as long as the tool needs until the next one: the whip stays out for the whole cut.
            return new ToolRig(spec) { Recharge = repeat, Sustain = HandToolCatalog.Input(tool) == ToolInput.Sweep ? repeat : 0 };
        }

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
            Hotbar.ComposeFixed(Tools, Consumables, false, Pins, entries);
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
                    rigs[i] = CreateRig((MiningTool)i, rig);
                    bindings[i] = new ToolRigBinding(rig, instance.transform);
                    bindings[i].Apply(rigs[i]); // effect parts are hidden from the first frame on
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
                    scannerBinding.Apply(scannerRig);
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

        /// <summary>Hand model of a dynamite stick: red tube, dark cap, short fuse (also what its icon is baked from). Starts hidden.</summary>
        public static GameObject DynamiteStick(Transform parent, Material finish)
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

        /// <summary>
        /// Rebuilds the fixed tiles from what is owned and pinned (<see cref="Hotbar.ComposeFixed"/>); the selection follows
        /// the active tool. A selected tile that is gone (pin removed, last stick thrown) falls back to the held tile.
        /// </summary>
        public void Compose(bool scanner)
        {
            var previous = Current;
            int count = entries.Count;
            ComposeBuffer.Clear();
            ComposeBuffer.AddRange(entries);
            Hotbar.ComposeFixed(Tools, Consumables, scanner, Pins, entries);
            bool changed = count != entries.Count;
            for (int i = 0; !changed && i < count; i++) changed = !entries[i].SameCount(ComposeBuffer[i]);
            if (changed) EntriesRevision++;
            if (previous.Kind == HotbarKind.Tool) previous = HotbarEntry.ForTool(Tools.Active);
            int index = previous.Kind == HotbarKind.Empty ? -1 : IndexOf(previous);
            if (index < 0) index = HeldIndex();
            if (index != Slot && index >= 0) { Slot = index; draw = .16f; Remember(); RefreshHands(); }
            else if (changed) RefreshHands();
        }

        private static readonly System.Collections.Generic.List<HotbarEntry> ComposeBuffer = new System.Collections.Generic.List<HotbarEntry>(Hotbar.MaxSlots);

        /// <summary>Index of a tile (empty slots are never looked up), or -1.</summary>
        public int IndexOf(HotbarEntry entry)
        {
            for (int i = 0; i < entries.Count; i++) if (entries[i].Same(entry)) return i;
            return -1;
        }

        public void Select(int slot, HarvestInventory pack)
        {
            Slot = Mathf.Clamp(slot, 0, Mathf.Max(0, entries.Count - 1));
            draw = .16f;
            Remember();
            Refresh(pack);
        }

        /// <summary>
        /// Back to the tile that was in the hand before the build plan or a pin tile was selected with the wheel (the
        /// build plan never stays the held tile). Nothing happens when that tile is selected already.
        /// </summary>
        public void ReturnToHeld(HarvestInventory pack)
        {
            int index = HeldIndex();
            if (index >= 0 && index != Slot) Select(index, pack);
        }

        /// <summary>Index of the held tile; the active tool when it is gone.</summary>
        private int HeldIndex()
        {
            int index = held.Kind == HotbarKind.Tool ? -1 : IndexOf(held);
            return index >= 0 ? index : IndexOf(HotbarEntry.ForTool(Tools.Active));
        }

        private void Remember()
        {
            if (Slot < entries.Count && Holdable(entries[Slot].Kind)) held = entries[Slot];
        }

        private void RefreshHands()
        {
            bool scanning = Time.time < scannerUntil || Current.Kind == HotbarKind.Scanner;
            bool tool = HoldsTool && !scanning;
            for (int i = 0; i < models.Length; i++) if (models[i]) models[i].SetActive(tool && i == (int)Tools.Active);
            if (scanner) scanner.SetActive(scanning && Current.Kind != HotbarKind.Building && Current.Kind != HotbarKind.BuildTool &&
                Current.Kind != HotbarKind.Pin);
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
        /// The caller decides what a tile does (equip, scan, build plan, pin).
        /// </summary>
        public int ReadSelection() => ReadSelection(out _);

        /// <summary>
        /// Same, and tells how the tile was chosen: a number key (fixed index, <paramref name="cycled"/> false) uses the
        /// tile, also the one already selected; the wheel and LB/RB (<paramref name="cycled"/> true) only move the
        /// selection and skip empty slots. A number key on an empty slot does nothing.
        /// </summary>
        public int ReadSelection(out bool cycled)
        {
            cycled = false;
            int count = entries.Count;
            if (count == 0) return -1;
            var keyboard = Keyboard.current;
            for (int i = 0; keyboard != null && i < Keys.Length && i < count; i++)
                if (keyboard[Keys[i]].wasPressedThisFrame && entries[i].Kind != HotbarKind.Empty) return i;
            float scroll = Mouse.current?.scroll.ReadValue().y ?? 0;
            var pad = Gamepad.current;
            int step = 0;
            if (scroll < 0 || (pad != null && pad.rightShoulder.wasPressedThisFrame)) step++;
            if (scroll > 0 || (pad != null && pad.leftShoulder.wasPressedThisFrame)) step--;
            if (step == 0) return -1;
            int next = Mathf.Clamp(Slot, 0, count - 1);
            for (int n = 0; n < count; n++)
            {
                next = (next + step + count) % count;
                if (entries[next].Kind != HotbarKind.Empty) break;
            }
            if (next == Slot || entries[next].Kind == HotbarKind.Empty) return -1;
            cycled = true;
            return next;
        }

        /// <summary>
        /// A cut actually happened: hand swing plus the tool's work motion. Rejected uses never call this.
        /// <paramref name="readyIn"/> is the real time until the tool can be used again, so the charge display follows it
        /// (0: the use cost no charge).
        /// </summary>
        public void Strike(float readyIn)
        {
            lastStrike = Time.time;
            preparedFrame = -10;
            struckFrame = Time.frameCount;
            Swing();
            var rig = rigs[(int)Tools.Active];
            if (rig == null) return;
            rig.Recharge = StageRecharge;
            rig.Strike(readyIn);
        }

        /// <summary>The tool recharges although nothing was cut (refused after its recharge began): only the charge display.</summary>
        public void Spend(float readyIn)
        {
            var rig = rigs[(int)Tools.Active];
            if (rig == null) return;
            rig.Recharge = StageRecharge;
            rig.Spend(readyIn);
        }

        /// <summary>Seconds between two uses at the bought stage of the active tool.</summary>
        private float StageRecharge => HandToolCatalog.Stage(Tools.Active, Tools.Level(Tools.Active)).RepeatSeconds;

        private int preparedFrame = -10, struckFrame = -10;
        /// <summary>A cut happened in this frame: whoever holds the tool ready must let go now, so armed and hit pose never add up.</summary>
        public bool StruckThisFrame => struckFrame == Time.frameCount;
        /// <summary>
        /// The active tool is held ready in this frame (charging, planned tunnel). Called every frame while it lasts; the
        /// first frame without it (fired, cancelled, menu open) lets the tool relax.
        /// </summary>
        public void Prepare() => preparedFrame = Time.frameCount;
        /// <summary>The tool is held ready (other players see it, Characters/CharacterRig); true up to one frame longer.</summary>
        public bool Preparing => Time.frameCount - preparedFrame <= 1;
        /// <summary>The active tool's swarm or thrown charge is still out (set by EarthMining every frame).</summary>
        public bool ToolOut { get; set; }

        private float lastStrike = -10;
        /// <summary>A cut happened a moment ago (other players see this miner work, Characters/CharacterRig).</summary>
        public bool Working => Time.time - lastStrike < .45f;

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
            if (rig != null)
            {
                rig.Aim(preparedFrame == Time.frameCount);
                rig.Busy = ToolOut;
                Animate(rig, bindings[shown], Time.deltaTime);
            }
            else if (drill && swing > 0)
                foreach (var spindle in spindles[active])
                    if (spindle) spindle.Rotate(0,0,Time.deltaTime * (spindle.name.EndsWith("_L") ? -1050 : 1050));
            transform.localPosition = restPosition + new Vector3(0, -.075f*lift - .025f*arc, (drill ? .06f : .032f)*arc);
            transform.localRotation = rest * Quaternion.Euler((drill ? 4 : 38)*arc + 12*lift,-14*arc,7*arc);
        }

    }
}
