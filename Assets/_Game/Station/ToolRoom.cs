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
    /// What a finished stage has just put on sale (<see cref="UnlockMemory"/>) keeps its bar shut until the crew member sees the
    /// mount, and its lamp breathes until they look at it or buy it.
    /// </summary>
    public sealed class ToolRoom : MonoBehaviour
    {
        public const int ScannerPlace = 12, ExplosivePlace = 13;
        /// <summary>Width a sign wraps at and its type size (world units × 10): the longest name fits one line.</summary>
        private const float SignWidth = 1.2f, SignFont = .8f, SignHeight = .99f;
        /// <summary>The tool looked at comes out of its niche (<see cref="ToolMountRules.LookOut"/>) and turns its side up by some degrees.</summary>
        private const float LiftTilt = 6, LiftSpeed = 5;
        /// <summary>Seconds the lamp of a mount flashes after a purchase.</summary>
        private const float FlashSeconds = .6f;
        private static readonly int TintId = Shader.PropertyToID("_Tint");

        private StationLayout layout;
        private readonly TextMeshPro[] signs = new TextMeshPro[StationLayout.ToolPlaces];
        private readonly Renderer[][] lamps = new Renderer[StationLayout.ToolPlaces][];
        private readonly MountState[] shown = new MountState[StationLayout.ToolPlaces];
        private readonly int[] shownLevel = new int[StationLayout.ToolPlaces];
        /// <summary>Angle of every bar, where it swings from and to, and the seconds since it set off.</summary>
        private readonly float[] angle = new float[StationLayout.ToolPlaces], from = new float[StationLayout.ToolPlaces],
            to = new float[StationLayout.ToolPlaces], since = new float[StationLayout.ToolPlaces];
        private MaterialPropertyBlock block;
        private int language = -1;
        private bool written;
        private readonly Transform[] items = new Transform[StationLayout.ToolPlaces];
        private readonly Quaternion[] itemRest = new Quaternion[StationLayout.ToolPlaces];
        private readonly float[] lift = new float[StationLayout.ToolPlaces];
        /// <summary>What every place is called in <see cref="UnlockMemory"/>.</summary>
        private static readonly string[] Keys = MarkKeys();
        /// <summary>Marks of the memory; marked and on sale; the bar was seen since; the bar still waits for that.</summary>
        private readonly bool[] marks = new bool[StationLayout.ToolPlaces], news = new bool[StationLayout.ToolPlaces],
            met = new bool[StationLayout.ToolPlaces], held = new bool[StationLayout.ToolPlaces];
        private int marksRead = -1, newsCount;
        private int looked = -1, preview = -1, flashing = -1, boughtPlace = -1;
        private float flash, boughtSince;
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

        /// <summary>What the mount looks like: a thing on sale whose bar still waits for the crew member counts as locked.</summary>
        public MountState Shown(int place) => held[place] ? MountState.Locked : shown[place];

        private static string[] MarkKeys()
        {
            var keys = new string[StationLayout.ToolPlaces];
            for (int i = 0; i < keys.Length; i++)
                keys[i] = i == ScannerPlace ? UnlockFeed.ScannerKey : i == ExplosivePlace ? UnlockFeed.DynamiteKey : UnlockFeed.ToolKey((MiningTool)i);
            return keys;
        }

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
            ReadMarks();
            newsCount = 0;
            bool viewed = Viewer(out var eye, out var gaze);
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                var state = State(i, tools, wallet, out int gate, out int level);
                if (preview >= 0) state = (MountState)preview;
                if (sameCrew && shown[i] == MountState.Offered && state == MountState.Owned) { bought = i; changes++; }
                bool fresh = preview < 0 && marks[i] && state == MountState.Offered, told = fresh == news[i];
                news[i] = fresh;
                if (fresh) newsCount++;
                if (!marks[i]) met[i] = false;
                else if (fresh && viewed && Sees(i, eye, gaze)) met[i] = true;
                bool hold = ToolMountRules.Held(state, fresh, met[i]);
                // Nobody sees this mount now: a bar that stood open already (the marks came after it) is simply shut again.
                if (hold && !held[i]) ShutUnseen(i);
                held[i] = hold;
                if (!retell && told && state == shown[i] && level == shownLevel[i]) continue;
                shown[i] = state;
                shownLevel[i] = level;
                Color accent = Accent(state);
                WorldLabel.Write(signs[i], WorldLabel.TwoLines(NameOf(i), Note(i, state, gate, level, wallet)));
                WorldLabel.Accent(signs[i], accent);
                Light(i, accent);
                enabled = true;
            }
            if (newsCount > 0) enabled = true;
            if (changes != 1) return;
            UnlockMemory.Current?.MarkSeen(Keys[bought]);
            if (flashing >= 0) Light(flashing, Accent(shown[flashing]));
            flashing = bought;
            flash = FlashSeconds;
            boughtPlace = bought;
            boughtSince = 0;
            enabled = true;
        }

        /// <summary>Takes the marks over whenever the memory changed. No allocation.</summary>
        private void ReadMarks()
        {
            var memory = UnlockMemory.Current;
            if (marksRead == UnlockMemory.Revision) return;
            marksRead = UnlockMemory.Revision;
            for (int i = 0; i < marks.Length; i++) marks[i] = memory != null && memory.IsNew(Keys[i]);
        }

        /// <summary>Eye and view direction of the player in the frame of the mounts.</summary>
        private bool Viewer(out Vector3 eye, out Vector3 gaze)
        {
            var view = Camera.main;
            eye = view ? transform.InverseTransformPoint(view.transform.position) : Vector3.zero;
            gaze = view ? transform.InverseTransformDirection(view.transform.forward) : Vector3.forward;
            return view;
        }

        private bool Sees(int place, Vector3 eye, Vector3 gaze) => place == looked || ToolMountRules.InSight(eye, gaze, layout.Tools[place]);

        private void ShutUnseen(int place)
        {
            angle[place] = from[place] = to[place] = ToolMountRules.Shut;
            since[place] = 0;
            if (layout.Clamps[place]) layout.Clamps[place].localRotation = Quaternion.AngleAxis(ToolMountRules.Shut, Vector3.right);
        }

        /// <summary>
        /// A new thing: its bar is let go once the crew member sees the mount, its lamp breathes while they are around, and the
        /// first look at the thing takes the mark off. False when nobody is around.
        /// </summary>
        private bool Present(int place, Vector3 eye, Vector3 gaze)
        {
            if (!met[place] && Sees(place, eye, gaze))
            {
                met[place] = true;
                held[place] = false;
            }
            if (place == looked)
            {
                news[place] = marks[place] = false;
                newsCount--;
                Light(place, Accent(shown[place]));
                UnlockMemory.Current?.MarkSeen(Keys[place]);
                return true;
            }
            if ((layout.Tools[place].position - eye).sqrMagnitude > ToolMountRules.BreathReach * ToolMountRules.BreathReach) return false;
            Light(place, Accent(shown[place]) * ToolMountRules.Breath(Time.time, UiMotion.Reduced));
            return true;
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
        /// The bars swing to their place, the tool looked at comes forward, a bought one shows itself and its lamp flashes
        /// (<see cref="ToolMountRules"/>), the lamp of a new thing breathes; the component sleeps once all is still.
        /// </summary>
        private void Update()
        {
            if (layout == null) { enabled = false; return; }
            float seconds = Time.deltaTime;
            bool moving = false;
            int shows = boughtPlace;
            if (boughtPlace >= 0)
            {
                boughtSince += seconds;
                if (boughtSince >= ToolMountRules.BoughtSeconds) boughtPlace = -1;
                moving = true;
            }
            Vector3 eye = default, gaze = default;
            bool viewed = newsCount > 0 && Viewer(out eye, out gaze);
            for (int i = 0; i < StationLayout.ToolPlaces; i++)
            {
                if (viewed && news[i] && Present(i, eye, gaze)) moving = true;
                float target = Shown(i) == MountState.Locked ? ToolMountRules.Shut : ToolMountRules.Open;
                if (to[i] != target)
                {
                    from[i] = angle[i];
                    to[i] = target;
                    since[i] = 0;
                }
                if (angle[i] != target || since[i] < ToolMountRules.BarSeconds && from[i] != target)
                {
                    since[i] += seconds;
                    angle[i] = ToolMountRules.Bar(from[i], target, since[i]);
                    if (layout.Clamps[i]) layout.Clamps[i].localRotation = Quaternion.AngleAxis(angle[i], Vector3.right);
                    moving = true;
                }
                // A locked tool stays behind its bar; an opened one waits until the bar is out of the way.
                bool clear = target == ToolMountRules.Open && angle[i] > ToolMountRules.Open - ToolMountRules.Slack;
                float forward = i == looked && clear ? 1 : 0;
                if (lift[i] == forward && i != shows) continue;
                lift[i] = Mathf.MoveTowards(lift[i], forward, LiftSpeed * seconds);
                float eased = Mathf.SmoothStep(0, 1, lift[i]), shownOff = i == shows ? ToolMountRules.Bought(boughtSince) : 0;
                float way = Mathf.Max(ToolMountRules.LookOut * eased, ToolMountRules.BoughtOut * shownOff);
                eased = Mathf.Max(eased, shownOff);
                if (items[i])
                    items[i].SetLocalPositionAndRotation(Vector3.forward * way,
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
