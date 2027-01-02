using System.Text;
using PlanetHarvest.Buildings;
using PlanetHarvest.Logistics;
using PlanetHarvest.Mining;
using PlanetHarvest.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetHarvest.UI
{
    /// <summary>Texts of sorter rules (screen, benchmark report).</summary>
    public static class SorterText
    {
        /// <summary>"A: Eisenerz, Kupfererz · B: 50 % · C: Rest".</summary>
        public static string Summary(int[] config, FreightProgram program) => Localization.Format("sorter.summary",
            Outlet(config, 0, program), Outlet(config, 1, program), Outlet(config, 2, program));

        /// <summary>What one outlet hands out.</summary>
        public static string Outlet(int[] config, int outlet, FreightProgram program)
        {
            var mode = SorterRules.Mode(config, outlet);
            switch (mode)
            {
                case SorterMode.Filter: return Materials(SorterRules.Mask(config, outlet), program);
                case SorterMode.Share: return Localization.Format("unit.percent", SorterRules.Percent(config, outlet));
                case SorterMode.Priority: return Localization.Format("storage.priority", SorterRules.Weight(config, outlet));
                default: return Localization.Text("sorter.mode." + (int)mode);
            }
        }

        /// <summary>Material names of a mask in program order (all materials without a program).</summary>
        public static string Materials(int mask, FreightProgram program)
        {
            if (mask == 0) return Localization.Text("sorter.noFilter");
            var text = new StringBuilder(64);
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if ((mask & SorterRules.Bit(material)) == 0 || (program != null && !program.Contains(material))) continue;
                if (text.Length > 0) text.Append(", ");
                text.Append(material.Name());
            }
            return text.Length > 0 ? text.ToString() : Localization.Text("sorter.noFilter");
        }
    }

    /// <summary>Pieces the faces of sorter, merger, junction mast and cargo dock share: pipes on the glass, lamps, captions.</summary>
    internal static class FlowFace
    {
        /// <summary>
        /// Pipe on a glass through points in layout pixels from its top left; <paramref name="dashed"/>: what flows in it.
        /// </summary>
        internal static CasingFlow Route(RectTransform glass, string name, Color32 colour, bool dashed, float thickness, params Vector2[] points)
        {
            Vector2 size = glass.sizeDelta;
            var route = CasingGauges.Path(glass, name, 0, 0, size.x, size.y, colour, dashed, thickness);
            for (int i = 0; i < points.Length; i++) route.Shape.SetPoint(i, points[i].x / size.x, points[i].y / size.y);
            return route;
        }

        /// <summary>One straight section of the painted pipe, centred under a segment of the flow.</summary>
        internal static Image Tube(RectTransform glass, Sprite sprite, float x, float y, float length, bool vertical = false, float diameter = 14)
        {
            var tube = CasingKit.Picture(glass, "Rohr", sprite, x, y, length, diameter, Color.white);
            tube.preserveAspect = false;
            var rect = tube.rectTransform;
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, -y);
            if (vertical) rect.localRotation = Quaternion.Euler(0, 0, 90);
            return tube;
        }

        /// <summary>The dashes are seen only while something flows; a pipe that is linked is lighter than one that ends nowhere.</summary>
        internal static void Run(CasingFlow pipe, CasingFlow flow, bool linked, bool moving)
        {
            if (pipe) pipe.Shape.color = linked ? CasingKit.GlassLine : CasingKit.Track;
            flow.Rate = moving ? 1.5f : 0;
            StoragePart.Show((RectTransform)flow.transform, moving);
        }

        /// <summary>Lamp of a lane: dark = off, ochre = nothing can move here, green = runs, cyan = ready.</summary>
        internal static void Signal(Image lamp, bool on, bool warning, bool moving) =>
            CasingKit.SetLamp(lamp, !on ? CasingKit.Track : warning ? CasingKit.LampWarn : moving ? CasingKit.LampOk : CasingKit.Readout, false);

        internal static string Letter(int index) => Localization.Text(index == 0 ? "flow.a" : index == 1 ? "flow.b" : index == 2 ? "flow.c" : "flow.d");

        /// <summary>Station of a flow that carries a letter or number instead of a picture.</summary>
        internal static void Station(RectTransform glass, string name, float x, float y, float size, string sign, Color colour)
        {
            var socket = (RectTransform)CasingGauges.Node(glass, name, x, y, size, null).transform.parent;
            var label = CasingKit.Text(socket, "Zeichen", 0, 0, size, size, Mathf.Round(size * .46f), colour, TextRole.Value, true, TextAlignmentOptions.Center);
            label.text = sign;
        }

        internal static void Write(TextMeshProUGUI label, string text)
        {
            if (label.text != text) label.text = text;
        }

        /// <summary>
        /// Writes the caption of a setting row and fits the row to it. Call it while the row is shown, first and after a
        /// change of language: a text that was never shown measures itself wrong.
        /// </summary>
        internal static void Name(CasingDropdown row, string caption) => row.SetCaption(caption);
    }

    /// <summary>
    /// Face of a sorter (part of the building window, ENTSCHEIDUNGEN.md #238, #594 ff.). On its glass the hopper with what
    /// waits inside, a bin per material (each has its own buffer in a sorter, a full bin turns its frame ochre), and pipes
    /// down to the outlets A/B/C, each with its lamp, its target, what it measures and what leaves there: the materials
    /// when it sorts, the percent when it splits. A socket opens its own list. Materials are ticked on the page of the
    /// window and sent once. The limit per minute and the wait switch stay under each outlet. When the device splits,
    /// the ratio bar with two handles (<see cref="RatioBar"/>) replaces the choices. Modes of single outlets from older saves are
    /// only named; the next choice replaces them. Every change goes through
    /// <see cref="EarthMining.ConfigureSorter(int, int[])"/> (a guest asks the host).
    /// </summary>
    public sealed class SorterScreen : DevicePart
    {
        public const string PartName = "Sortierregeln";
        /// <summary>The two positions of the mode switch.</summary>
        public const string SortButton = "Sortierer:Sortieren", SplitButton = "Sortierer:Splitten";
        public const string HalvesButton = "Sortierer:5050", ThirdsButton = "Sortierer:Drittel", RatioName = "Sortierer:Verhältnis";
        /// <summary>Outlet control: the socket or the original row if the artwork is missing.</summary>
        public const string MaterialPrefix = "SorterMaterial:";
        public const int RestOption = 0, MaterialsOption = 1, OffOption = 2;
        public const string PriorityRow = "Sortierer:Auftrag", RatePrefix = "SorterRate:", WaitPrefix = "SorterWait:";
        /// <summary>Field with the bins of the content.</summary>
        public const string BinsName = "Sortierbestand";

        private const int Options = 3, Slots = HarvestInventory.MaterialSlots - 1;
        private const float Width = 576, GlassHeight = 182, ModeY = 190, ModeWidth = 296, ChoiceY = 240, RateY = 290, RateHeight = 40, WaitY = 336, WaitHeight = 28;
        private const float Column = (Width - (SorterRules.Outlets - 1) * CasingKit.Gap) / SorterRules.Outlets;
        // On the glass: hopper, pipes, stations and the three lines under each.
        private const float HopperY = 8, HopperWidth = 384, HopperHeight = 46, BusY = 65, StationY = 76, StationSize = 40;
        private const float NameY = 119, StateY = 137, ServedY = 157, ServedIcon = 18, ServedInset = 12;
        private const float BinWidth = 25, BinIcon = 18, BinColumn = 5, BinsWidth = 300;
        // The extra height on glass replaces the material row. Both modes keep the same window and control sizes.
        private const float FaceHeight = ChoiceY - CasingKit.Gap, IntakeWidth = 310, IntakeHeight = 74, IntakeY = 4;
        private const float WindowY = 24, WindowWidth = 232, WindowHeight = 24, CellWidth = 21, CellIcon = 16;
        private const float ForkWidth = 422, ForkY = 69, ForkHeight = 36, FlowY = ForkY + 16;
        private const float PortY = 96, PortSize = 56, PortMiddle = PortY + 31, FocusSize = 44;
        // In split mode the two readouts start just below the socket, in sort mode below its choice.
        private const float ValueY = PortY + PortSize, ValueHeight = 21, TargetY = ValueY + ValueHeight, OutputY = 208;
        private const float SplitTargetY = ValueY, TargetHeight = 17, BarY = SplitTargetY + 2 * TargetHeight;
        private bool painted;
        private Sprite intake, manifold, port;

        /// <summary>What waits inside of one material: its symbol and a column that is full at the buffer of a material.</summary>
        private sealed class Bin
        {
            public RectTransform Box;
            public Image Symbol, Full;
            public Glide Column;
            public MaterialId Material;
        }

        private sealed class Outlet
        {
            // On the glass
            public TextMeshProUGUI Name, State, Percent, Letter;
            public Image Lamp, Socket;
            public CasingFlow Pipe, Flow;
            public readonly Image[] Served = new Image[Slots];
            // On the paint
            public CasingDropdown Choice;
            public CasingStepper Rate;
            public RectTransform WaitBox;
            public TextMeshProUGUI WaitLabel;
            public CasingToggle Wait;
            // What is written now
            public string NameSeen, ChoiceText = string.Empty;
            public Written StateSeen, ServedSeen, ChoiceSeen, RateSeen, PercentSeen;
        }

        private readonly Outlet[] outlets = new Outlet[SorterRules.Outlets];
        private readonly Bin[] bins = new Bin[Slots];
        /// <summary>Materials of the program a sorter hands out, and the ones the open page offers.</summary>
        private readonly MaterialId[] listed = new MaterialId[Slots], offered = new MaterialId[Slots];
        private int listedCount, binsPlaced = -1, shownSorter;
        private RectTransform sortPage, splitPage;
        private CasingSwitch mode;
        private CasingDropdown priority;
        private CasingKey halves, thirds;
        private CasingFlow trunkPipe, trunkFlow;
        private RatioBar ratio;
        private Written priorityNamed, choicesNamed;

        protected override string ObjectName => PartName;
        public override Vector2 Size => new Vector2(Width, WaitY + WaitHeight);
        public override bool Glazed => false;
        public override GameObject First => mode.Buttons[splitPage.gameObject.activeSelf ? 1 : 0].gameObject;

        private static float Left(int outlet) => outlet * (Column + CasingKit.Gap);
        private static float Centre(int outlet) => Left(outlet) + Column * .5f;

        // ------------------------------------------------------------------ building the part

        protected override void Build(float w, float h)
        {
            intake = DeviceArtLibrary.Get("Sortierer/Hopper");
            manifold = DeviceArtLibrary.Get("Sortierer/Manifold");
            port = DeviceArtLibrary.Get("Sortierer/Outlet");
            painted = intake && manifold && port;
            var glass = CasingKit.Pane(root, "Glas", 0, 0, w, painted ? FaceHeight : GlassHeight).rectTransform;
            sortPage = Page("Seite:Sortieren");
            splitPage = Page("Seite:Splitten");
            BuildGlass(glass);

            float y = painted ? ChoiceY : ModeY;
            mode = CasingControls.Switch(root, "Sortierer:Art", 0, y, ModeWidth, CasingKit.Row, 2, at => Apply(SorterRules.WithDevice(Config, at == 1)));
            mode.Buttons[0].name = SortButton;
            mode.Buttons[1].name = SplitButton;
            priority = CasingControls.Dropdown(root, PriorityRow, ModeWidth + CasingKit.Gap, y, w - ModeWidth - CasingKit.Gap, CasingKit.Row,
                Localization.Text("sorter.precedence"));
            priority.Bind(() => 2, i => Localization.Text(i == 0 ? "sorter.equal" : "sorter.contractFirst"),
                () => target.Id > 0 && SorterRules.ContractFirst(Config) ? 1 : 0, i => PickPriority(i == 1));

            for (int o = 0; o < outlets.Length; o++) BuildSettings(outlets[o], o);
            BuildRatio();
            splitPage.gameObject.SetActive(false);
        }

        /// <summary>Holder of what only one mode shows, on the glass and on the paint.</summary>
        private RectTransform Page(string name)
        {
            var page = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            page.SetParent(root, false);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.up;
            page.anchoredPosition = Vector2.zero;
            // No size of its own: a page only switches its parts on and off, it must not lie over the rows beside it.
            page.sizeDelta = Vector2.zero;
            return page;
        }

        private void BuildGlass(RectTransform glass)
        {
            const float middle = Width * .5f;
            float spout = painted ? IntakeY + IntakeHeight - 3 : HopperY + HopperHeight - 2;
            float into = painted ? PortY + 5 : StationY + 6;
            float bus = painted ? FlowY : BusY;
            Vector2 top = new Vector2(middle, spout), fork = new Vector2(middle, bus);
            if (painted)
                CasingKit.Picture(glass, "Verteiler", manifold, (Width - ForkWidth) * .5f, ForkY, ForkWidth, ForkHeight, Color.white);
            else trunkPipe = FlowFace.Route(glass, "Rohr", CasingKit.Track, false, 10, top, fork);
            for (int o = 0; o < outlets.Length; o++)
            {
                outlets[o] = new Outlet();
                if (!painted)
                    outlets[o].Pipe = FlowFace.Route(glass, "Rohr", CasingKit.Track, false, 10, fork, new Vector2(Centre(o), bus), new Vector2(Centre(o), into));
            }
            // All dashes lie over all pipes.
            trunkFlow = FlowFace.Route(glass, "Fluss", CasingKit.Readout, true, 4, top, fork);
            for (int o = 0; o < outlets.Length; o++)
                outlets[o].Flow = FlowFace.Route(glass, "Fluss", CasingKit.Readout, true, 4, fork, new Vector2(Centre(o), bus), new Vector2(Centre(o), into));

            if (painted)
                CasingKit.Picture(glass, "Eingang", intake, middle - IntakeWidth * .5f, IntakeY, IntakeWidth, IntakeHeight, Color.white);
            else
            {
                var hopper = UiFaces.Container(glass, "Eingang", middle - HopperWidth * .5f, HopperY, HopperWidth, HopperHeight, false, .1f);
                hopper.Full = 1;
            }
            BuildBins(glass);

            for (int o = 0; o < outlets.Length; o++)
            {
                var row = outlets[o];
                float x = Left(o), centre = Centre(o);
                if (painted)
                {
                    row.Socket = CasingKit.Picture(glass, "Ausgang", port, centre - PortSize * .5f, PortY, PortSize, PortSize, Color.white);
                    row.Letter = CasingKit.Text(row.Socket.rectTransform, "Zeichen", 0, 6, PortSize, PortSize - 6, 24,
                        CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
                    row.Letter.text = FlowFace.Letter(o);
                    row.Lamp = CasingKit.Lamp(glass, "Lampe", centre - PortSize * .5f - 26, PortMiddle - 8, 16);
                }
                else
                {
                    FlowFace.Station(glass, "Ausgang", centre - StationSize * .5f, StationY, StationSize, FlowFace.Letter(o), BuildingModels.OutletColor(o));
                    row.Lamp = CasingKit.Lamp(glass, "Lampe", centre + StationSize * .5f + 8, StationY + 13, 14);
                }
                row.Name = CasingKit.Text(glass, "Ziel", x + 6, NameY, Column - 12, painted ? TargetHeight : 18, 14, CasingKit.Cream, TextRole.Caption, true, TextAlignmentOptions.Center);
                row.State = CasingKit.Text(glass, "Zustand", x + 6, StateY, Column - 12, TargetHeight, 12, CasingKit.Dim, TextRole.Caption, false, TextAlignmentOptions.Center);
                row.Percent = CasingKit.Text(splitPage, "Prozent", painted ? centre + 30 : x + 6, painted ? PortMiddle - 13 : StateY + 17,
                    painted ? 60 : Column - 12, 26, painted ? 17 : 20, CasingKit.Readout, TextRole.Value, true,
                    TextAlignmentOptions.Center);
                for (int i = 0; i < Slots; i++)
                {
                    row.Served[i] = CasingKit.Picture(sortPage, "Material", null, x, ServedY, ServedIcon, ServedIcon, Color.white);
                    row.Served[i].gameObject.SetActive(false);
                }
            }
        }

        private void BuildBins(RectTransform glass)
        {
            float width = painted ? WindowWidth : BinsWidth, height = painted ? WindowHeight : HopperHeight;
            float size = painted ? CellIcon : BinIcon, column = painted ? 3 : BinColumn, meter = painted ? 18 : 32;
            var field = CasingKit.Box(glass, (Width - width) * .5f, painted ? WindowY : HopperY, width, height, Color.clear).rectTransform;
            field.name = BinsName;
            for (int i = 0; i < bins.Length; i++)
            {
                var bin = bins[i] = new Bin { Box = CasingKit.Box(field, 0, 0, painted ? CellWidth : BinWidth, height, Color.clear).rectTransform };
                bin.Box.name = "Fach";
                bin.Symbol = CasingKit.Picture(bin.Box, "Material", null, 0, painted ? 4 : 11, size, size, Color.white);
                bin.Full = CasingKit.Box(bin.Box, size, painted ? 2 : 4, column + 2, meter + 2, CasingKit.LampWarn);
                bin.Full.name = "Fach voll";
                bin.Column = UiGauges.Column(bin.Box, "Füllung", size + 1, painted ? 3 : 5, column, meter, CasingKit.Readout);
                bin.Box.gameObject.SetActive(false);
            }
        }

        private CasingDropdown PortChoice(Outlet row, int outlet)
        {
            var hit = CasingKit.Box(sortPage, Left(outlet), PortY, Column, ValueY + ValueHeight - PortY, Color.clear);
            hit.name = MaterialPrefix + outlet;
            var frame = CasingKit.Picture(hit.rectTransform, "Fokus", UiKit.Ring, (Column - FocusSize) * .5f,
                PortMiddle - PortY - FocusSize * .5f, FocusSize, FocusSize, CasingKit.Readout);
            CasingKit.Picture(hit.rectTransform, "Pfeil", CasingArt.Glyph(CasingGlyph.ChevronDown),
                Column * .5f + PortSize * .5f + 10, PortMiddle - PortY - 7, 14, 14, CasingKit.Cream);
            var text = CasingKit.Text(hit.rectTransform, "Wert", 6, ValueY - PortY, Column - 12, ValueHeight, 16,
                CasingKit.Cream, TextRole.Value, true, TextAlignmentOptions.Center);
            return CasingControls.DiagramDropdown(hit, row.Socket, frame, row.Letter, text);
        }

        /// <summary>The settings under an outlet.</summary>
        private void BuildSettings(Outlet row, int outlet)
        {
            float x = Left(outlet);
            row.Choice = painted ? PortChoice(row, outlet) :
                CasingControls.Dropdown(sortPage, MaterialPrefix + outlet, x, ChoiceY, Column, CasingKit.Row, FlowFace.Letter(outlet));
            row.Choice.Bind(() => Options, OptionText, () => Chosen(outlet), option => Choose(outlet, option), OptionIcon);
            row.Rate = CasingControls.Stepper(root, RatePrefix + outlet, x, RateY, Column, RateHeight, () => Rate(outlet, -1), () => Rate(outlet, 1));

            row.WaitBox = CasingKit.Box(root, x, WaitY, Column, WaitHeight, Color.clear).rectTransform;
            row.WaitBox.name = "Blockade";
            row.WaitLabel = CasingKit.Text(row.WaitBox, "Text", 4, 0, Column - 58, WaitHeight, 14, CasingKit.Cream, TextRole.Value, true);
            row.Wait = CasingControls.Toggle(row.WaitBox, WaitPrefix + outlet, Column - 48, 2, () => ToggleWait(outlet));
        }

        /// <summary>The ratio takes the place of the materials: the slider and two common ratios.</summary>
        private void BuildRatio()
        {
            const float key = 84, slider = Width - 2 * (key + CasingKit.Gap), inset = 20;
            float y = painted ? BarY : ChoiceY;
            var field = CasingKit.Sunk(splitPage, "Verhältnis", 0, y, slider, CasingKit.Row).rectTransform;
            ratio = RatioBar.Make(field, RatioName, inset, 2, slider - 2 * inset, CasingKit.Row - 4);
            ratio.Moved += ShowRatio;
            ratio.Changed += () => Apply(SorterRules.WithSplit(Config, ratio.Share(0), ratio.Share(1), ratio.Share(2)));
            halves = CasingControls.Key(splitPage, HalvesButton, slider + CasingKit.Gap, y, key, CasingKit.Row, () => Preset(1, 1, 0), size: 14);
            // Exact thirds; the slider itself only knows steps of 5 %.
            thirds = CasingControls.Key(splitPage, ThirdsButton, slider + key + 2 * CasingKit.Gap, y, key, CasingKit.Row, () => Preset(1, 1, 1), size: 14);
        }

        // ------------------------------------------------------------------ changes

        private int[] Config => SorterRules.OrDefault(mining.ShownConfig(target.Id));

        private void Rate(int outlet, int direction) =>
            Apply(SorterRules.WithRate(Config, outlet, StorageRules.StepOf(StorageRules.RateSteps, SorterRules.Rate(Config, outlet), direction)));

        private void PickPriority(bool contract)
        {
            if (SorterRules.ContractFirst(Config) != contract) Apply(SorterRules.WithContractFirst(Config, contract));
        }

        private void ToggleWait(int outlet) => Apply(SorterRules.WithWaits(Config, outlet, !SorterRules.Waits(Config, outlet)));

        private void Preset(int a, int b, int c)
        {
            // Another ratio than the one the slider may still be waiting for.
            ratio.Forget();
            Apply(SorterRules.WithSplit(Config, a, b, c));
        }

        private static string OptionText(int option) => Localization.Text(option == RestOption ? "sorter.mode.3"
            : option == MaterialsOption ? "storage.page.materials" : "sorter.mode.0");

        private static Sprite OptionIcon(int option) => IconKit.Get(option == RestOption ? Icon.ActFlow : option == MaterialsOption ? Icon.ActList : Icon.ActPower);

        /// <summary>Which entry of its list an outlet has now; -1 = a mode of an older save.</summary>
        private int Chosen(int outlet)
        {
            // The rows ask once while the window is built.
            if (target.Id <= 0) return -1;
            var config = Config;
            switch (SorterRules.Mode(config, outlet))
            {
                case SorterMode.Rest: return RestOption;
                case SorterMode.Off: return OffOption;
                case SorterMode.Filter: return SorterRules.Mask(config, outlet) == 0 ? OffOption : MaterialsOption;
                default: return -1;
            }
        }

        private void Choose(int outlet, int option)
        {
            var config = Config;
            if (option == MaterialsOption) OpenMaterials(outlet);
            else if (option == OffOption) Apply(WithMaterials(config, outlet, 0, SorterRules.ValidMask));
            else if (SorterRules.Mode(config, outlet) != SorterMode.Rest) Apply(SorterRules.WithRest(config, outlet));
        }

        /// <summary>The page with a box for every material; it is sent once, when the player applies it.</summary>
        private void OpenMaterials(int outlet)
        {
            var config = Config;
            var now = SorterRules.Mode(config, outlet);
            // The rest outlet still knows what it named before.
            int mask = now == SorterMode.Filter || now == SorterMode.Rest ? SorterRules.Mask(config, outlet) : 0;
            System.Array.Copy(listed, offered, listedCount);
            window.Pick.Open(Localization.Format("sorter.pick", FlowFace.Letter(outlet)), listedCount, i => offered[i].Name(), i => GameIcons.Material(offered[i]),
                i => (mask & SorterRules.Bit(offered[i])) != 0, (states, count) => TakeMaterials(outlet, states, count));
        }

        private void TakeMaterials(int outlet, bool[] states, int count)
        {
            int wanted = 0, all = 0;
            for (int i = 0; i < count; i++)
            {
                int bit = SorterRules.Bit(offered[i]);
                all |= bit;
                if (states[i]) wanted |= bit;
            }
            Apply(WithMaterials(Config, outlet, wanted, all));
        }

        /// <summary>
        /// Rules after an outlet was given exactly the materials <paramref name="wanted"/> out of <paramref name="among"/>
        /// (masks): the same as naming and releasing them one by one (<see cref="SorterRules.WithMaterial"/>); an outlet
        /// for the rest gives that up first. Null = nothing changes.
        /// </summary>
        public static int[] WithMaterials(int[] config, int outlet, int wanted, int among)
        {
            var next = config = SorterRules.OrDefault(config);
            var before = SorterRules.Mode(config, outlet);
            if (before == SorterMode.Rest) next = SorterRules.WithRest(next, outlet);
            // A mode of an older save ends when the outlet names something, even if it lets it go again.
            else if (before != SorterMode.Off && before != SorterMode.Filter && (wanted & among) == 0)
                next = SorterRules.WithMaterial(SorterRules.WithMaterial(next, outlet, MaterialId.Stone), outlet, MaterialId.Stone);
            for (int m = 1; m < HarvestInventory.MaterialSlots && next != null; m++)
            {
                int bit = SorterRules.Bit((MaterialId)m);
                if ((among & bit) == 0) continue;
                bool named = SorterRules.Mode(next, outlet) == SorterMode.Filter && (SorterRules.Mask(next, outlet) & bit) != 0;
                if (named != ((wanted & bit) != 0)) next = SorterRules.WithMaterial(next, outlet, (MaterialId)m);
            }
            return ReferenceEquals(next, config) ? null : next;
        }

        /// <summary>Null: the click changes nothing (a mode that is on already).</summary>
        private void Apply(int[] config)
        {
            if (config == null) return;
            mining.ConfigureSorter(target.Id, config);
            window.Redraw();
        }

        // ------------------------------------------------------------------ texts

        protected override void Fill()
        {
            var building = mining.Buildings.Ledger.Find(target.Id);
            if (building == null) return;
            // A guest sees its own click at once, the host's answer replaces it.
            var config = Config;
            var program = mining.Elevator.Freight.Program;
            bool splits = SorterRules.Splits(config);
            mode.SetText(0, Localization.Text("sorter.device.sort"));
            mode.SetText(1, Localization.Text("sorter.device.split"));
            mode.Set(splits ? 1 : 0);
            if (priorityNamed.Changed(0)) FlowFace.Name(priority, Localization.Text("sorter.precedence"));
            priority.Refresh();
            if (shownSorter != building.Id)
            {
                shownSorter = building.Id;
                ratio.Forget();
            }
            List(program);
            FillBins(building.Content);
            StoragePart.Show(sortPage, !splits);
            StoragePart.Show(splitPage, splits);
            if (choicesNamed.Changed(splits ? 1 : 0))
            {
                for (int o = 0; o < outlets.Length; o++)
                {
                    var row = outlets[o];
                    if (!splits || painted) FlowFace.Name(row.Choice, FlowFace.Letter(o));
                    if (!painted) continue;
                    float targetY = splits ? SplitTargetY : TargetY;
                    row.Name.rectTransform.anchoredPosition = new Vector2(Left(o) + 6, -targetY);
                    row.State.rectTransform.anchoredPosition = new Vector2(Left(o) + 6, -targetY - TargetHeight);
                }
            }
            if (splits) FillSplit(config);
            else FillSort(config, program);
            bool flows = false;
            for (int o = 0; o < outlets.Length; o++) flows |= FillOutlet(outlets[o], o, config, building, splits);
            FlowFace.Run(trunkPipe, trunkFlow, true, flows);
        }

        /// <summary>The materials a sorter can name, in program order.</summary>
        private void List(FreightProgram program)
        {
            listedCount = 0;
            var materials = program.Materials;
            for (int i = 0; i < materials.Count && listedCount < Slots; i++)
            {
                var material = materials[i].Id;
                if (HarvestInventory.IsResource(material) && material != MaterialId.Water) listed[listedCount++] = material;
            }
        }

        /// <summary>The bins stand in program order; an empty one is dimmed.</summary>
        private void FillBins(HarvestInventory content)
        {
            for (int i = 0; i < listedCount; i++)
            {
                var material = listed[i];
                var bin = bins[i];
                if (bin.Material != material)
                {
                    bin.Material = material;
                    bin.Symbol.sprite = GameIcons.Material(material);
                    bin.Column.Shape.color = IconKit.MaterialColor(material);
                }
                float fill = content != null ? (float)(content.AmountOf(material) / (double)HarvestInventory.CubicMetre / SorterRules.BufferCubicMetres) : 0;
                bin.Column.Set(fill);
                StoragePart.Dim(bin.Symbol, fill <= 0);
                StoragePart.Show(bin.Full.rectTransform, fill >= .99f);
            }
            if (binsPlaced == listedCount) return;
            binsPlaced = listedCount;
            float width = painted ? WindowWidth : BinsWidth, cell = painted ? CellWidth : BinWidth;
            float step = Mathf.Min(34, width / Mathf.Max(1, listedCount)), start = (width - listedCount * step + step - cell) * .5f;
            for (int i = 0; i < bins.Length; i++)
            {
                StoragePart.Show(bins[i].Box, i < listedCount);
                bins[i].Box.anchoredPosition = new Vector2(start + i * step, 0);
            }
        }

        private void FillSplit(int[] config)
        {
            halves.SetText(Localization.Text("sorter.halves"));
            thirds.SetText(Localization.Text("sorter.thirds"));
            ratio.Set(SorterRules.Percent(config, 0), SorterRules.Percent(config, 1));
            ShowRatio();
        }

        /// <summary>The numbers follow the handles while they move.</summary>
        private void ShowRatio()
        {
            for (int o = 0; o < outlets.Length; o++)
            {
                int share = ratio.Share(o);
                var row = outlets[o];
                if (!row.PercentSeen.Changed(share)) continue;
                row.Percent.text = Localization.Format("unit.percent", share);
                row.Percent.color = share > 0 ? CasingKit.Readout : CasingKit.Dim;
            }
        }

        private void FillSort(int[] config, FreightProgram program)
        {
            for (int o = 0; o < outlets.Length; o++)
            {
                var row = outlets[o];
                if (row.ChoiceSeen.Changed((long)SorterRules.Mode(config, o) << 32 | (uint)SorterRules.Mask(config, o), SorterRules.Weight(config, o)))
                    row.ChoiceText = ChoiceText(config, o, program);
                row.Choice.Write(row.ChoiceText);
                FillServed(row, o, config);
            }
        }

        /// <summary>What an outlet hands out, short enough for its row: the rest, one name or how many materials.</summary>
        private string ChoiceText(int[] config, int outlet, FreightProgram program)
        {
            if (SorterRules.Mode(config, outlet) != SorterMode.Filter) return SorterText.Outlet(config, outlet, program);
            int mask = SorterRules.Mask(config, outlet), named = 0;
            var last = MaterialId.None;
            for (int i = 0; i < listedCount; i++)
            {
                if ((mask & SorterRules.Bit(listed[i])) == 0) continue;
                named++;
                last = listed[i];
            }
            return named == 0 ? Localization.Text("sorter.mode.0") : named == 1 ? last.Name() : Localization.Format("sorter.materials", named);
        }

        /// <summary>The materials that leave through an outlet, as small pictures under its station.</summary>
        private void FillServed(Outlet row, int outlet, int[] config)
        {
            int served = 0, count = 0;
            for (int i = 0; i < listedCount; i++)
                if (SorterRules.Serves(config, outlet, listed[i]))
                {
                    served |= SorterRules.Bit(listed[i]);
                    count++;
                }
            if (!row.ServedSeen.Changed(served, listedCount)) return;
            // Kept clear of the chamfered corners of the glass, also when one outlet takes every material.
            float step = Mathf.Min(22, (Column - ServedInset * 2) / Mathf.Max(1, count));
            float x = Mathf.Clamp(Centre(outlet) - count * step * .5f + (step - ServedIcon) * .5f, ServedInset, Width - ServedInset - count * step);
            int used = 0;
            for (int i = 0; i < listedCount; i++)
            {
                if ((served & SorterRules.Bit(listed[i])) == 0) continue;
                var picture = row.Served[used];
                picture.sprite = GameIcons.Material(listed[i]);
                picture.rectTransform.anchoredPosition = new Vector2(x + used * step, painted ? -OutputY : -ServedY);
                StoragePart.Show(picture.rectTransform, true);
                used++;
            }
            for (int i = used; i < Slots; i++) StoragePart.Show(row.Served[i].rectTransform, false);
        }

        /// <summary>Material waits for this outlet, but the target of its chain has not asked for any lately (only the host knows).</summary>
        private bool Blocked(Building building, int[] config, int outlet, float rate)
        {
            if (mining.Crew.IsGuest || rate > 0 || building.Content == null || EarthMining.IsSwitchedOff(building)) return false;
            for (int m = 1; m < HarvestInventory.MaterialSlots; m++)
            {
                var material = (MaterialId)m;
                if (building.Content.AmountOf(material) >= HarvestInventory.CubicMetre && SorterRules.Serves(config, outlet, material) &&
                    !building.Split.Asked(outlet, material, Time.time)) return true;
            }
            return false;
        }

        /// <summary>What both modes show of an outlet; returns whether material leaves through it now.</summary>
        private bool FillOutlet(Outlet row, int outlet, int[] config, Building building, bool splits)
        {
            var does = SorterRules.Mode(config, outlet);
            // The outlet hands anything out.
            bool on = splits ? SorterRules.Part(config, outlet) > 0 : does != SorterMode.Off && !(does == SorterMode.Filter && SorterRules.Mask(config, outlet) == 0);
            int chains = mining.Beams ? mining.Beams.LinkCount(new BeamLinkRef(BeamDevice.Building, building.Id, outlet)) : 0;
            var chain = chains > 0 ? StoragePart.ChainFrom(mining, building.Id, outlet) : null;
            float rate = building.Outflow.Rate(outlet + 1, Time.time);
            bool linked = chains > 0, blocked = on && linked && Blocked(building, config, outlet, rate);
            bool warning = on && (!linked || blocked), moving = on && linked && StoragePart.Moving(mining, chain, rate);

            string name = !linked ? Localization.Text("sorter.noChain")
                : chains == 1 && chain != null ? LinkHud.TargetName(mining, chain) : Localization.Format("sorter.chains", chains);
            if (row.NameSeen != name)
            {
                row.NameSeen = name;
                StoragePart.WriteName(row.Name, name);
            }
            row.Name.color = warning ? CasingKit.LampWarn : linked ? CasingKit.Cream : CasingKit.Dim;
            if (row.StateSeen.Changed(!linked ? 0 : blocked ? 1 : mining.Crew.IsGuest ? 2 : 3, Mathf.RoundToInt(rate)))
                row.State.text = !linked ? string.Empty : blocked ? Localization.Text("rules.blocked") : StoragePart.Measured(mining, rate);
            row.State.color = blocked ? CasingKit.LampWarn : CasingKit.Dim;
            FlowFace.Signal(row.Lamp, on, warning, moving);
            FlowFace.Run(row.Pipe, row.Flow, linked, moving);

            int limit = SorterRules.Rate(config, outlet);
            if (row.RateSeen.Changed(limit)) row.Rate.Write(StoragePart.RateText(limit));
            // Nobody waits for an outlet that is off or only takes what is left.
            StoragePart.Show(row.WaitBox, on && does != SorterMode.Overflow);
            FlowFace.Write(row.WaitLabel, Localization.Text("rules.blocked.wait"));
            row.Wait.Set(SorterRules.Waits(config, outlet));
            return moving;
        }
    }
}
