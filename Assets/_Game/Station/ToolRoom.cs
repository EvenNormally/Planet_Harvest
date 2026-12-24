using PlanetHarvest.Art;
using PlanetHarvest.Player;
using PlanetHarvest.Progression;
using PlanetHarvest.UI;
using TMPro;
using UnityEngine;

namespace PlanetHarvest.Station
{
    /// <summary>What a mount of the tool wall shows.</summary>
    public enum MountState
    {
        /// <summary>Behind the locking bar, red light: the stage of the cannon that opens it is on the sign.</summary>
        Locked = 0,
        /// <summary>On sale: bar open, orange light, the price on the sign.</summary>
        Offered = 1,
        /// <summary>Owned by the crew member looking at it: bar open, mint light.</summary>
        Owned = 2
    }

    /// <summary>
    /// The tool room (ENTSCHEIDUNGEN.md #498): every hand tool hangs on the wall from the first minute, so the crew sees
    /// what it works towards. Places 0–11 are the tools in the order of <see cref="MiningTool"/>, then the residue scanner
    /// and the explosives. A locked tool is there to look at, behind its bar, with the stage that opens it. Looking at a
    /// mount and pressing the interaction key buys or equips exactly that tool, without a window
    /// (<see cref="ToolOffer"/>, <see cref="StationSpot"/>, #524).
    /// The state is the local crew member's own (tools are personal); nothing is saved or sent for the room.
    /// </summary>
    public sealed class ToolRoom : MonoBehaviour
    {
        public const int ScannerPlace = 12, ExplosivePlace = 13;
        /// <summary>Width a sign wraps at and its type size (world units × 10): the longest name fits one line.</summary>
        private const float SignWidth = 1.2f, SignFont = .8f, SignHeight = .99f;
        private const float OpenAngle = 90, ClampSpeed = 140;
        /// <summary>The tool looked at comes this far out of its niche (metres) and turns its side up by some degrees.</summary>
        private const float LiftOut = .08f, LiftTilt = 6, LiftSpeed = 5;
        /// <summary>Seconds the lamp of a mount flashes after a purchase.</summary>
        private const float FlashSeconds = .6f;
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private StationLayout layout;
        private readonly TextMeshPro[] signs = new TextMeshPro[StationLayout.ToolPlaces];
        private readonly Renderer[][] lamps = new Renderer[StationLayout.ToolPlaces][];
        private readonly MountState[] shown = new MountState[StationLayout.ToolPlaces];
        private readonly int[] shownLevel = new int[StationLayout.ToolPlaces];
        private readonly float[] angle = new float[StationLayout.ToolPlaces];
        private MaterialPropertyBlock block;
        private int language = -1;
        private bool written;
        private readonly Transform[] items = new Transform[StationLayout.ToolPlaces];
        private readonly Quaternion[] itemRest = new Quaternion[StationLayout.ToolPlaces];
        private readonly float[] lift = new float[StationLayout.ToolPlaces];
        private int looked = -1, preview = -1, flashing = -1;
        private float flash;
        // What the last refresh was asked with: a preview redraws the wall at once.
        private MiningTools seenTools;
        private EarthFreight seenWallet;

        /// <summary>
        /// State of a place for a crew member (pure). <paramref name="gate"/> = completed stages the thing asks for,
        /// <paramref name="level"/> = the stage owned (tools, scanner).
        /// </summary>
        public static MountState State(int place, MiningTools tools, EarthFreight wallet, out int gate, out int level)
        {
            level = 0;
            int done = wallet != null ? wallet.CompletedContracts : 0;
            if (place == ScannerPlace)
            {
                gate = HandToolCatalog.ScannerUnlockContracts;
                level = tools != null ? tools.ScannerLevel : 0;
                return level > 0 ? MountState.Owned : done >= gate ? MountState.Offered : MountState.Locked;
            }
            if (place == ExplosivePlace)
            {
                gate = Consumables.DynamiteContracts;
                return done >= gate ? MountState.Offered : MountState.Locked;
            }
            var tool = (MiningTool)place;
            gate = MiningTools.Spec(tool).RequiredContracts;
            if (tools != null && tools.Owns(tool))
            {
                level = tools.Level(tool);
                return MountState.Owned;
            }
            return MiningTools.Unlocked(tool, wallet) ? MountState.Offered : MountState.Locked;
        }

        /// <summary>Name of what hangs at a place, in the current language.</summary>
        public static string NameOf(int place) =>
            place == ScannerPlace ? Localization.Text("bank.scanner") : place == ExplosivePlace ? Localization.Text("bank.dynamite")
            : MiningTools.Spec((MiningTool)place).Name;

        public MountState Shown(int place) => shown[place];

        public void Build(Transform station, StationLayout places, ModelLibrary models, Material finish)
        {
            layout = places;
            block = new MaterialPropertyBlock();
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                var pose = layout.Tools[i];
                var holder = new GameObject("Werkzeugplatz " + (i + 1)).transform;
                holder.SetParent(transform, false);
                holder.SetLocalPositionAndRotation(pose.position, pose.rotation);
                items[i] = Hang(i, holder, models, finish);
                itemRest[i] = items[i].localRotation;
                // A thin box in front of the wall: the tools hang in a niche, the solid wall of the model closes it flat
                // 22 cm before the mount, so the interaction ray has to meet the spot before that. Tall enough for a look
                // straight ahead (eyes at 1.9 m) as well as one down at the tool.
                StationSpot.Create(transform, "Werkzeugwahl " + (i + 1), StationDesk.Tools, i, pose, new Vector3(0, .15f, .3f), new Vector3(1.4f, 1.9f, .12f));
                // Flat on the wall above the mount and narrower than the 1.6 m from mount to mount: fourteen signs that
                // turned to the camera would cover each other along the aisle. High enough to leave the lamp of the mount
                // (0.73 m above it) in view below the plate instead of shining through it.
                signs[i] = WorldLabel.CreateFixed(holder, "Schild", new Vector3(0, SignHeight, .24f), Quaternion.identity, SignWidth, SignFont);
                lamps[i] = layout.Lamps[i] ? layout.Lamps[i].GetComponentsInChildren<Renderer>(true) : new Renderer[0];
                shown[i] = (MountState)(-1);
                shownLevel[i] = -1;
            }
        }

        private static Transform Hang(int place, Transform holder, ModelLibrary models, Material finish)
        {
            // The tool lies along the wall, grip to the door, so its outline is seen from the aisle.
            var along = Quaternion.Euler(0, 90, 0);
            Transform item = null;
            float scale = 1;
            if (place == ExplosivePlace)
            {
                item = FieldEquipment.DynamiteStick(holder, finish).transform;
                item.gameObject.SetActive(true);
                scale = 2.2f;
            }
            else if (models)
            {
                GameModel model = GameModel.ResidueScanner;
                if (place != ScannerPlace) (model, scale) = FieldEquipment.HandModel((MiningTool)place);
                item = models.Spawn(model, holder, finish);
                scale *= 1.25f;
            }
            if (!item) item = FieldProps.Part(holder, "Werkzeug", PrimitiveType.Cube, Vector3.zero, new Vector3(.18f, .18f, .7f), UiKit.Steel, finish).transform;
            item.name = "Werkzeug";
            item.SetLocalPositionAndRotation(Vector3.zero, along);
            item.localScale = Vector3.one * scale;
            return item;
        }

        /// <summary>Brings signs, lamps and bars up to the crew member's state. Writes only what changed.</summary>
        public void Refresh(MiningTools tools, EarthFreight wallet)
        {
            if (layout == null) return;
            bool retell = language != Localization.Revision || !written;
            language = Localization.Revision;
            written = true;
            // Loading a stand or another crew member's tools changes many mounts at once, a purchase exactly one.
            bool sameCrew = tools == seenTools && preview < 0;
            seenTools = tools;
            seenWallet = wallet;
            int bought = -1, changes = 0;
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                var state = State(i, tools, wallet, out int gate, out int level);
                if (preview >= 0) state = (MountState)preview;
                if (sameCrew && shown[i] == MountState.Offered && state == MountState.Owned) { bought = i; changes++; }
                if (!retell && state == shown[i] && level == shownLevel[i]) continue;
                shown[i] = state;
                shownLevel[i] = level;
                Color accent = Accent(state);
                WorldLabel.Write(signs[i], WorldLabel.TwoLines(NameOf(i), Note(i, state, gate, level, wallet)));
                WorldLabel.Accent(signs[i], accent);
                Light(i, accent);
                enabled = true;
            }
            if (changes != 1) return;
            if (flashing >= 0) Light(flashing, Accent(shown[flashing]));
            flashing = bought;
            flash = FlashSeconds;
            enabled = true;
        }

        private static Color Accent(MountState state) =>
            state == MountState.Locked ? UiKit.Pink : state == MountState.Owned ? UiKit.Mint : UiKit.Orange;

        private void Light(int place, Color colour)
        {
            foreach (var lamp in lamps[place])
            {
                if (!lamp) continue;
                lamp.GetPropertyBlock(block);
                block.SetColor(TintId, colour);
                lamp.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Shows every mount as <paramref name="state"/> (the number of a <see cref="MountState"/>), -1 = the real state again.
        /// Display only, for the developer mode: signs, lamps and bars; what can be bought stays as it is.
        /// </summary>
        public void Preview(int state)
        {
            state = Mathf.Clamp(state, -1, (int)MountState.Owned);
            if (state == preview) return;
            // Going back from a shown "offered" to a tool that is owned is no purchase: every mount is written anew.
            for (int i = 0; i < shown.Length; i++) shown[i] = (MountState)(-1);
            preview = state;
            Refresh(seenTools, seenWallet);
        }

        /// <summary>The mount the crew member of this machine looks at (within reach), -1 = none: its tool comes forward.</summary>
        public void Look(int place)
        {
            if (place == looked || layout == null) return;
            looked = place;
            enabled = true;
        }

        /// <summary>What sign and look card say below the name: the stage that opens it, its price, or that it is owned.</summary>
        public static string Note(int place, MiningTools tools, EarthFreight wallet) =>
            Note(place, State(place, tools, wallet, out int gate, out int level), gate, level, wallet);

        private static string Note(int place, MountState state, int gate, int level, EarthFreight wallet) =>
            state == MountState.Locked ? LockNote(place, gate, wallet)
            : state == MountState.Owned ? (place == ExplosivePlace || level == 0 ? Localization.Text("bank.owned") : Localization.Format("station.tool.stage", level))
            : place == ExplosivePlace ? Localization.Text("station.tool.offered") : Localization.Format("bank.price", Localization.Number(PriceOf(place)));

        /// <summary>What still locks a place: the stage of the cannon, or after it the delivery a tool asks for.</summary>
        private static string LockNote(int place, int gate, EarthFreight wallet)
        {
            if (place < MiningTools.Count && wallet != null && wallet.CompletedContracts >= gate)
            {
                var spec = MiningTools.Spec((MiningTool)place);
                if (spec.DeliveredMaterial != Mining.MaterialId.None)
                    return Localization.Format("alien.delivered", spec.DeliveredCubicMetres, Mining.HarvestMaterial.Name(spec.DeliveredMaterial));
            }
            return Localization.Format("station.tool.locked", gate, StageTitle(wallet, gate));
        }

        private static int PriceOf(int place) =>
            place == ScannerPlace ? HandToolCatalog.ScannerPrice(1) : MiningTools.Spec((MiningTool)place).Price;

        /// <summary>Title of the stage that has to be done before a thing with <paramref name="gate"/> comes on sale.</summary>
        internal static string StageTitle(EarthFreight wallet, int gate)
        {
            var contracts = wallet?.Program.Contracts;
            return contracts != null && gate >= 1 && gate <= contracts.Count ? contracts[gate - 1].Title : string.Empty;
        }

        /// <summary>
        /// The bars swing to their place, the tool looked at comes forward, the lamp of a bought one flashes; the component
        /// sleeps once all is still.
        /// </summary>
        private void Update()
        {
            if (layout == null) { enabled = false; return; }
            float seconds = Time.deltaTime;
            bool moving = false;
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                float target = shown[i] == MountState.Locked ? 0 : OpenAngle;
                if (!Mathf.Approximately(angle[i], target))
                {
                    angle[i] = Mathf.MoveTowards(angle[i], target, ClampSpeed * seconds);
                    if (layout.Clamps[i]) layout.Clamps[i].localRotation = Quaternion.AngleAxis(angle[i], Vector3.right);
                    moving = true;
                }
                // A locked tool stays behind its bar; an opened one waits until the bar is out of the way.
                float forward = i == looked && target > 0 && angle[i] >= OpenAngle ? 1 : 0;
                if (lift[i] == forward) continue;
                lift[i] = Mathf.MoveTowards(lift[i], forward, LiftSpeed * seconds);
                float eased = Mathf.SmoothStep(0, 1, lift[i]);
                if (items[i])
                    items[i].SetLocalPositionAndRotation(Vector3.forward * (LiftOut * eased),
                        Quaternion.AngleAxis(-LiftTilt * eased, Vector3.right) * itemRest[i]);
                moving = true;
            }
            if (flashing >= 0)
            {
                flash -= seconds;
                Light(flashing, Accent(shown[flashing]) * (1 + 3 * Mathf.Clamp01(flash / FlashSeconds)));
                if (flash <= 0) flashing = -1;
                moving = true;
            }
            if (!moving) enabled = false;
        }
    }
}
