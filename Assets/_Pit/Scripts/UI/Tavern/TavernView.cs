using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The tavern window's content, on its prefab (manifest tavern, decisions 45 to 53): the tabs Hire and Appearance
    /// (Looks in code) over one panel. Hire has the class list on the left (virtualized: only UiConfig.ClassRows row views
    /// exist, scrolled by whole rows), the chosen class's level 1 numbers and what it starts wearing under it, the name
    /// with its die, the price and Hire. Looks has the hub's characters on the left (virtualized the same way,
    /// UiConfig.TavernRows rows), Reset and Apply. The drawing (the character drawn large, `tavern.portrait.scale`, over
    /// the tavern's wall, its name on a plate) and the editor's rows (body, hairstyle, beard, skin tone, Random look) are
    /// shared; Looks has no name row and hides the body row (a hired character's body is fixed), the rows under them two
    /// rows higher; an empty Looks list hides them and the drawing. Each tab's line runs along the bottom, left of its
    /// buttons, cut with "…" and whole in its tooltip. It writes only what changed, tells <see cref="TavernController"/>
    /// what the player did, and decides nothing.
    /// </summary>
    public sealed class TavernView : MonoBehaviour, IViewReset
    {
        private const string Title = "Tavern";
        private const string NameHint = "Name";
        private const string NoBeard = "None";
        private const string MoreLines = "…";
        private const string FreeHiresLeft = "Free hires left: ";

        // The stats the hire card shows, one per label and value, in the stats window's order.
        private readonly StatType[] _shownStats =
        {
            StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower,
            StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense,
        };

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        [Tooltip("Hire and Looks, in TavernTab's order; no navigation.")]
        public ChoiceButton[] Tabs = Array.Empty<ChoiceButton>();
        public TMP_Text[] TabLabels = Array.Empty<TMP_Text>();
        [Tooltip("The Hire tab's own parts; shown on Hire only.")]
        public GameObject HirePage = null!;
        [Tooltip("The Looks tab's own parts (Task 21c); shown on Looks only.")]
        public GameObject LooksPage = null!;

        [Header("Classes")]
        [Tooltip("The class list; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll ClassScroll = null!;
        [Tooltip("An inactive row in the list's content; the list makes its rows from it.")]
        public ClassRowView ClassRowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float ClassPitch;
        [Tooltip("The headers' labels: 'Class', then '<class>, level 1'.")]
        public TMP_Text[] Headers = Array.Empty<TMP_Text>();
        [Tooltip("The six base stats, max health, the physical and the magic attack, the two defenses, left aligned; named at Attach from UiConfig.StatLines (the stats window's names), so the prefab's text is a placeholder.")]
        public TMP_Text[] StatLabels = Array.Empty<TMP_Text>();
        [Tooltip("The numbers a hire of the chosen class will have, right aligned, in the labels' order.")]
        public TMP_Text[] StatValues = Array.Empty<TMP_Text>();
        [Tooltip("'Starts wearing:'.")]
        public TMP_Text WearLabel = null!;
        [Tooltip("One starting item per line, each cut with an ellipsis; more items than lines: the last says '…'.")]
        public TMP_Text[] WearLines = Array.Empty<TMP_Text>();

        [Header("Drawing")]
        [Tooltip("The new character, drawn at the manifest's tavern.portrait.scale (its local scale) over the backdrop.")]
        public CharacterPortrait Portrait = null!;
        [Tooltip("Under the drawing: the name.")]
        public TMP_Text Plate = null!;

        // The editor's rows' places in EditorLabels (Name, Gender, Hair, Beard, Skin).
        public const int NameRow = 0;
        public const int BodyRow = 1;
        public const int HairRow = 2;
        public const int BeardRow = 3;

        [Header("Editor")]
        [Tooltip("The editor's rows' labels: Name, Gender, Hair, Beard, Skin (NameRow…BeardRow, then Skin).")]
        public TMP_Text[] EditorLabels = Array.Empty<TMP_Text>();
        public NameField Name = null!;
        [Tooltip("Another random name.")]
        public Button Die = null!;
        public HoverTip DieTip = null!;
        [Tooltip("Male and Female, in BodyType's order; the chosen one pressed.")]
        public ChoiceButton[] Bodies = Array.Empty<ChoiceButton>();
        public TMP_Text[] BodyLabels = Array.Empty<TMP_Text>();
        public Button HairLeft = null!;
        public Button HairRight = null!;
        [Tooltip("The hairstyle's name, centered.")]
        public TMP_Text HairBox = null!;
        public Button BeardLeft = null!;
        public Button BeardRight = null!;
        [Tooltip("The beard's name or 'None', centered.")]
        public TMP_Text BeardBox = null!;
        [Tooltip("On the beard's box: why the row is off.")]
        public HoverTip BeardTip = null!;
        [Tooltip("An inactive swatch; the editor makes one per skin tone from it, a pitch apart.")]
        public SwatchView SwatchTemplate = null!;
        [Tooltip("From one swatch to the next, right.")]
        public float SwatchPitch;
        public TextButton RandomLook = null!;

        [Header("Price")]
        [Tooltip("'Price'.")]
        public TMP_Text PriceLabel = null!;
        [Tooltip("'Free', while the hire costs nothing.")]
        public TMP_Text Free = null!;
        [Tooltip("The gold icon, left of the price.")]
        public Image GoldIcon = null!;
        [Tooltip("The price in gold; the warning color while the wallet holds less.")]
        public TMP_Text Gold = null!;
        [Tooltip("'Free hires left: N', while N > 0.")]
        public TMP_Text FreeLeft = null!;

        [Header("Looks")]
        [Tooltip("'In the hub'.")]
        public TMP_Text HubHeader = null!;
        [Tooltip("The hub's characters; it scrolls by whole rows (its step is the rows' pitch).")]
        public PixelScroll HubScroll = null!;
        [Tooltip("An inactive row in the list's content; the list makes its rows from it.")]
        public HubRowView HubRowTemplate = null!;
        [Tooltip("From one row to the next, down.")]
        public float HubPitch;
        [Tooltip("'No one is in the hub.', shown over an empty list.")]
        public TMP_Text HubEmpty = null!;
        [Tooltip("The editor's rows (shared by the tabs), moved up by LooksEditorShift on Looks, which has no name row and hides the body row.")]
        public GameObject EditorRoot = null!;
        [Tooltip("How far up the editor's rows sit on Looks (manifest tavern.editor rowsHire.hair minus rowsLooks.hair).")]
        public float LooksEditorShift;
        [Tooltip("Looks' line: a refusal, or 'Look changed: <name>.'.")]
        public TMP_Text LooksMessage = null!;
        public FullNameTip LooksMessageTip = null!;
        public TextButton Reset = null!;
        public TextButton Apply = null!;

        [Header("Bottom")]
        [Tooltip("The window's line: a refusal, or 'Hired: <name>.'.")]
        public TMP_Text Message = null!;
        public FullNameTip MessageTip = null!;
        public TextButton Hire = null!;
        [Tooltip("On Hire: why it is off.")]
        public HoverTip HireTip = null!;

        private readonly StringBuilder _text = new StringBuilder(32);
        private readonly List<SwatchView> _swatches = new List<SwatchView>();
        private RowList<ClassRowView> _classes = null!;
        private RowList<HubRowView> _hub = null!;
        private TabStrip _tabs = null!;
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private Tooltip _tooltip = null!;
        // What was drawn last; nulls, -1 and "" for nothing since the view was made or forgotten.
        private ClassFacts? _class;
        // Whether _class was: none chosen blanks the prefab's texts the first time, and is written once like any class.
        private bool _isClassDrawn;
        private string _plate = "";
        private Appearance? _look;
        private uint _optionsVersion;
        private int _shownSwatches;
        private bool? _isFree;
        private long _cost = -1;
        private bool? _isShort;
        private int _freeLeft = -1;
        private bool _isHireUsable = true;
        private string _whyNot = "";
        private string _message = "";
        private bool _isMessageSuccess;
        private string _looksMessage = "";
        private bool _isLooksMessageSuccess;
        private bool? _isBlank;
        private bool? _canReset;
        private bool? _canApply;

        public TavernTab Tab { get; private set; }

        /// <summary>The list's row views, made once; those past the classes are hidden.</summary>
        public IReadOnlyList<ClassRowView> ClassRows => _classes.Rows;

        /// <summary>The Looks list's row views, made once; those past the characters are hidden.</summary>
        public IReadOnlyList<HubRowView> HubRows => _hub.Rows;

        /// <summary>The swatches made so far, one per skin tone the content has; those past them hidden.</summary>
        public IReadOnlyList<SwatchView> Swatches => _swatches;

        /// <summary>What the drawing shows, made with the view by its factory.</summary>
        public PortraitLook Look { get; private set; } = null!;

        public Action<TavernTab>? TabClicked { get; set; }

        public Action<ContentId>? ClassClicked { get; set; }

        public Action? DieClicked { get; set; }

        public Action<BodyType>? BodyClicked { get; set; }

        /// <summary>A hairstyle arrow: 1 for the next, -1 for the previous.</summary>
        public Action<int>? HairClicked { get; set; }

        /// <summary>A beard arrow: 1 for the next, -1 for the previous.</summary>
        public Action<int>? BeardClicked { get; set; }

        public Action<ContentId>? SkinClicked { get; set; }

        public Action? RandomClicked { get; set; }

        public Action? HireClicked { get; set; }

        /// <summary>A Looks row: its character.</summary>
        public Action<Unity.Entities.Entity>? CharacterClicked { get; set; }

        public Action? ResetClicked { get; set; }

        public Action? ApplyClicked { get; set; }

        /// <summary>Once, when the view is made: the list's rows, the buttons, the texts' colors.</summary>
        /// <param name="looks">Makes what a portrait draws: the drawing's and each Looks row's head.</param>
        public void Attach(UiConfig config, ContentAssetIndex assets, Tooltip tooltip, Func<CharacterPortrait, PortraitLook> looks)
        {
            _config = config;
            _assets = assets;
            _tooltip = tooltip;
            Look = looks(Portrait);
            _tabs = new TabStrip(Tabs, TabLabels, config);
            TitleTip.Attach(tooltip);
            Frame.SetTitle(Title);
            _classes = new RowList<ClassRowView>(ClassScroll, ClassRowTemplate, ClassPitch);
            _classes.Attach(config.ClassRows, row =>
            {
                row.Attach(config, tooltip);
                row.Button.onClick.AddListener(() => ClassClicked?.Invoke(row.Class));
            });

            _hub = new RowList<HubRowView>(HubScroll, HubRowTemplate, HubPitch);
            _hub.Attach(config.TavernRows, row =>
            {
                row.Attach(config, tooltip, looks(row.Head));
                row.Button.onClick.AddListener(() => CharacterClicked?.Invoke(row.Character));
            });

            for (int i = 0; i < Tabs.Length; i++)
            {
                var tab = (TavernTab)i;
                Tabs[i].onClick.AddListener(() => TabClicked?.Invoke(tab));
            }

            Name.Attach(config, FixedString64Bytes.UTF8MaxLengthInBytes);
            Name.ShowHint(NameHint);
            Die.onClick.AddListener(() => DieClicked?.Invoke());
            DieTip.Attach(tooltip, "Random name", "");
            for (int i = 0; i < Bodies.Length; i++)
            {
                var body = (BodyType)i;
                Bodies[i].onClick.AddListener(() => BodyClicked?.Invoke(body));
            }

            HairLeft.onClick.AddListener(() => HairClicked?.Invoke(-1));
            HairRight.onClick.AddListener(() => HairClicked?.Invoke(1));
            BeardLeft.onClick.AddListener(() => BeardClicked?.Invoke(-1));
            BeardRight.onClick.AddListener(() => BeardClicked?.Invoke(1));
            BeardTip.Attach(tooltip, "", "");
            SwatchTemplate.gameObject.SetActive(false);
            RandomLook.Attach(config);
            RandomLook.onClick.AddListener(() => RandomClicked?.Invoke());
            Hire.Attach(config);
            Hire.onClick.AddListener(() => HireClicked?.Invoke());
            HireTip.Attach(tooltip, "", "");
            MessageTip.Attach(tooltip);
            LooksMessageTip.Attach(tooltip);
            Reset.Attach(config);
            Reset.onClick.AddListener(() => ResetClicked?.Invoke());
            Apply.Attach(config);
            Apply.onClick.AddListener(() => ApplyClicked?.Invoke());
            HubHeader.color = config.HotkeyColor;
            HubEmpty.color = config.DisabledTextColor;
            foreach (var header in Headers)
            {
                header.color = config.HotkeyColor;
            }

            foreach (var label in EditorLabels)
            {
                label.color = config.HotkeyColor;
            }

            for (int i = 0; i < StatLabels.Length; i++)
            {
                StatLabels[i].color = config.TextColor;
                StatLabels[i].SetText(NameOf(config, _shownStats[i]));
            }

            foreach (var value in StatValues)
            {
                value.color = config.DigitColor;
            }

            foreach (var line in WearLines)
            {
                line.color = config.TextColor;
            }

            WearLabel.color = config.HotkeyColor;
            PriceLabel.color = config.HotkeyColor;
            Free.color = config.SuccessColor;
            FreeLeft.color = config.DisabledTextColor;
            Plate.color = config.TitleColor;
            HairBox.color = config.TextColor;
            Message.color = config.WarningColor;
            Forget();
        }

        /// <summary>Nothing of the last opening: on Hire, nothing drawn, the name empty, the list at its top.</summary>
        public void Forget()
        {
            TabClicked = null;
            ClassClicked = null;
            DieClicked = null;
            BodyClicked = null;
            HairClicked = null;
            BeardClicked = null;
            SkinClicked = null;
            RandomClicked = null;
            HireClicked = null;
            CharacterClicked = null;
            ResetClicked = null;
            ApplyClicked = null;
            _classes.Forget();
            _hub.Forget();
            Name.Forget();
            Name.ShowHint(NameHint);
            Look?.Forget();
            foreach (var swatch in _swatches)
            {
                swatch.Forget();
                swatch.gameObject.SetActive(false);
            }

            DrawClass(null);
            _plate = "";
            Plate.SetText("");
            _look = null;
            _optionsVersion = 0;
            _shownSwatches = 0;
            _isFree = null;
            _cost = -1;
            _isShort = null;
            _freeLeft = -1;
            _isHireUsable = true;
            Hire.interactable = true;
            _whyNot = "";
            HireTip.Say("", "");
            DrawMessage("", false);
            DrawLooksMessage("", false);
            _isBlank = null;
            _canReset = null;
            _canApply = null;
            DrawLooksButtons(false, false);
            Present(TavernTab.Hire);
        }

        /// <summary>Shows a tab, drawn at the next draw.</summary>
        public void ShowTab(TavernTab tab)
        {
            if (tab != Tab)
            {
                Present(tab);
            }
        }

        /// <summary>
        /// The classes by whole rows from the list's scroll, the chosen one chosen, each with the reason it can't be the first
        /// character (dimmed) or none. Drawn again only when the version, the scroll's first row or the chosen class changed.
        /// </summary>
        /// <param name="reasonOf">A class's reason, a kept string; empty for none.</param>
        public void DrawClasses(IReadOnlyList<ClassFacts> classes, ContentId chosen, uint version, Func<ClassFacts, string> reasonOf)
        {
            if (!_classes.Place(classes.Count, version, chosen))
            {
                return;
            }

            for (int i = 0; i < _classes.Rows.Count; i++)
            {
                int place = _classes.PlaceOf(i);
                if (place >= 0)
                {
                    var facts = classes[place];
                    _classes.Rows[i].Show(facts, facts.Id == chosen, reasonOf(facts));
                }
            }
        }

        /// <summary>
        /// The hub's characters by whole rows from the list's scroll, the chosen one chosen. Drawn again only when the version,
        /// the scroll's first row or the count changed; a row draws only what changed in its character. The rows' heads
        /// follow the helmet setting on every call.
        /// </summary>
        /// <param name="version">Grows when the list, a character in it or the chosen one changed.</param>
        public void DrawHub(IReadOnlyList<HubCharacter> characters, Unity.Entities.Entity chosen, uint version)
        {
            bool isPlaced = _hub.Place(characters.Count, version, default);
            for (int i = 0; i < _hub.Rows.Count; i++)
            {
                int place = _hub.PlaceOf(i);
                if (place < 0)
                {
                    continue;
                }

                if (isPlaced)
                {
                    var character = characters[place];
                    _hub.Rows[i].Show(character, character.Character == chosen);
                }

                _hub.Rows[i].FollowHelmets();
            }
        }

        /// <summary>
        /// Whether Looks is blank (no one in the hub): "No one is in the hub." over the list, no drawing, no plate, no editor's
        /// rows. Hire is never blank. Written when it changed.
        /// </summary>
        public void DrawLooksBlank(bool isBlank)
        {
            if (isBlank == _isBlank)
            {
                return;
            }

            _isBlank = isBlank;
            HubEmpty.gameObject.SetActive(isBlank);
            EditorRoot.SetActive(!isBlank);
            Portrait.gameObject.SetActive(!isBlank);
            Plate.transform.parent.gameObject.SetActive(!isBlank);
            if (isBlank)
            {
                DrawPlate("");
            }
        }

        /// <summary>Reset and Apply: whether each can be clicked. Written when it changed.</summary>
        public void DrawLooksButtons(bool canReset, bool canApply)
        {
            if (canReset != _canReset)
            {
                _canReset = canReset;
                Reset.interactable = canReset;
            }

            if (canApply != _canApply)
            {
                _canApply = canApply;
                Apply.interactable = canApply;
            }
        }

        /// <summary>Looks' line: a refusal in the warning color, a done look change in the success color; empty for none.</summary>
        public void DrawLooksMessage(string message, bool isSuccess)
        {
            if (string.Equals(message, _looksMessage, StringComparison.Ordinal) && isSuccess == _isLooksMessageSuccess)
            {
                return;
            }

            _looksMessage = message;
            _isLooksMessageSuccess = isSuccess;
            LooksMessage.SetText(message);
            LooksMessageTip.Refresh();
            LooksMessage.color = isSuccess ? _config.SuccessColor : _config.WarningColor;
        }

        /// <summary>The chosen class's header, its numbers and what it starts wearing; blank for none. Written when the class changed.</summary>
        public void DrawClass(ClassFacts? facts)
        {
            if (facts == _class && _isClassDrawn)
            {
                return;
            }

            _isClassDrawn = true;
            _class = facts;
            Headers[1].SetText(facts?.StatsTitle ?? "");
            for (int i = 0; i < StatValues.Length; i++)
            {
                WriteStat(i, facts?.Stats.Get(_shownStats[i]));
            }

            var wearing = facts?.Wearing;
            int count = wearing?.Count ?? 0;
            for (int i = 0; i < WearLines.Length; i++)
            {
                bool isCut = count > WearLines.Length && i == WearLines.Length - 1;
                WearLines[i].SetText(isCut ? MoreLines : i < count ? wearing![i] : "");
            }
        }

        /// <summary>The name on the plate under the drawing; a kept string, compared by reference.</summary>
        public void DrawPlate(string name)
        {
            if (!ReferenceEquals(name, _plate))
            {
                _plate = name;
                Plate.SetText(name);
            }
        }

        /// <summary>
        /// The editor's rows for a look: the chosen body pressed, the hairstyle's and the beard's names, the beard row off on
        /// the female body (its tooltip says why), the chosen skin tone's swatch. Written when the look or the options changed.
        /// </summary>
        public void DrawEditor(in Appearance look, LookOptions options)
        {
            bool isNewOptions = options.Version != _optionsVersion;
            if (isNewOptions)
            {
                _optionsVersion = options.Version;
                MakeSwatches(options);
            }

            if (!isNewOptions && _look.HasValue && _look.Value.Equals(look))
            {
                return;
            }

            _look = look;
            for (int i = 0; i < Bodies.Length; i++)
            {
                bool isChosen = (int)look.Body == i;
                Bodies[i].Choose(isChosen);
                BodyLabels[i].color = isChosen ? _config.TitleColor : _config.TextColor;
            }

            HairBox.SetText(look.Hair.IsNone ? "" : _assets.HairstyleName(look.Hair));
            bool hasBeard = look.Body == BodyType.Male;
            BeardBox.SetText(!hasBeard || look.Beard.IsNone ? NoBeard : _assets.BeardName(look.Beard));
            BeardBox.color = hasBeard ? _config.TextColor : _config.DisabledTextColor;
            EditorLabels[BeardRow].color = hasBeard ? _config.HotkeyColor : _config.DisabledTextColor;
            BeardLeft.interactable = hasBeard;
            BeardRight.interactable = hasBeard;
            BeardTip.Say(hasBeard ? "" : "Beard", hasBeard ? "" : TavernTexts.BeardsMaleOnly);
            for (int i = 0; i < _shownSwatches; i++)
            {
                var tone = options.SkinTones[i];
                bool hasColor = _assets.TryGetSkinTone(tone, out var skin);
                _swatches[i].Show(tone, hasColor, hasColor ? skin!.Color : default, _assets.SkinToneName(tone), tone == look.Skin);
            }
        }

        /// <summary>
        /// The price: "Free" with the free hires left while the hire costs nothing, else the gold icon and the price, in the
        /// warning color while the wallet holds less. Written when a value changed.
        /// </summary>
        public void DrawPrice(long cost, bool isShort, int freeLeft)
        {
            bool isFree = cost == 0;
            if (isFree != _isFree)
            {
                _isFree = isFree;
                Free.gameObject.SetActive(isFree);
                GoldIcon.gameObject.SetActive(!isFree);
                Gold.gameObject.SetActive(!isFree);
            }

            if (cost != _cost)
            {
                _cost = cost;
                Gold.SetText(default(NumberText).AppendGrouped(_text.Clear(), cost));
            }

            if (isShort != _isShort)
            {
                _isShort = isShort;
                Gold.color = isShort ? _config.WarningColor : _config.DigitColor;
            }

            if (freeLeft != _freeLeft)
            {
                _freeLeft = freeLeft;
                FreeLeft.gameObject.SetActive(freeLeft > 0);
                FreeLeft.SetText(_text.Clear().Append(FreeHiresLeft).Append(freeLeft));
            }
        }

        /// <summary>Hire: whether it can be clicked, the tooltip saying why not (empty while held).</summary>
        public void DrawHire(bool isUsable, string whyNot)
        {
            if (isUsable != _isHireUsable)
            {
                _isHireUsable = isUsable;
                Hire.interactable = isUsable;
            }

            if (!ReferenceEquals(whyNot, _whyNot))
            {
                _whyNot = whyNot;
                HireTip.Say(whyNot, "");
            }
        }

        /// <summary>The window's line: a refusal in the warning color, a done hire in the success color; empty for none.</summary>
        public void DrawMessage(string message, bool isSuccess)
        {
            if (string.Equals(message, _message, StringComparison.Ordinal) && isSuccess == _isMessageSuccess)
            {
                return;
            }

            _message = message;
            _isMessageSuccess = isSuccess;
            Message.SetText(message);
            MessageTip.Refresh();
            Message.color = isSuccess ? _config.SuccessColor : _config.WarningColor;
        }

        /// <summary>The stat's name in the stats window's lines; empty for a stat they leave out.</summary>
        private string NameOf(UiConfig config, StatType stat)
        {
            foreach (var line in config.StatLines)
            {
                if (line.Stat == stat)
                {
                    return line.Name;
                }
            }

            return "";
        }

        private void WriteStat(int index, int? value)
        {
            if (value.HasValue)
            {
                StatValues[index].SetText(default(NumberText).AppendGrouped(_text.Clear(), value.Value));
            }
            else
            {
                StatValues[index].SetText("");
            }
        }

        /// <summary>One swatch per skin tone, a pitch apart from the template's place; those past them hidden.</summary>
        private void MakeSwatches(LookOptions options)
        {
            int count = options.SkinTones.Count;
            while (_swatches.Count < count)
            {
                var swatch = Instantiate(SwatchTemplate, SwatchTemplate.transform.parent, false);
                swatch.name = $"Swatch{_swatches.Count}";
                var rect = (RectTransform)swatch.transform;
                rect.anchoredPosition += new Vector2(_swatches.Count * SwatchPitch, 0f);
                swatch.Attach(_tooltip);
                var view = swatch;
                swatch.Button.onClick.AddListener(() => SkinClicked?.Invoke(view.Tone));
                _swatches.Add(swatch);
            }

            for (int i = 0; i < _swatches.Count; i++)
            {
                _swatches[i].gameObject.SetActive(i < count);
                if (i >= count)
                {
                    _swatches[i].Forget();
                }
            }

            _shownSwatches = count;
        }

        private void Present(TavernTab tab)
        {
            Tab = tab;
            HirePage.SetActive(tab == TavernTab.Hire);
            LooksPage.SetActive(tab == TavernTab.Looks);
            _tabs.Choose((int)tab);
            _classes.Rewind();
            _hub.Rewind();
            ((RectTransform)EditorRoot.transform).anchoredPosition = new Vector2(0f, tab == TavernTab.Looks ? LooksEditorShift : 0f);
            // A hired character's body is fixed (Yura, 2026-12-18): Looks has no body row.
            foreach (var body in Bodies)
            {
                body.gameObject.SetActive(tab != TavernTab.Looks);
            }

            EditorLabels[BodyRow].gameObject.SetActive(tab != TavernTab.Looks);
            if (tab == TavernTab.Hire)
            {
                DrawLooksBlank(false);
            }

            // The tooltip may be gone before this, with the scene.
            if (_tooltip != null && _tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(transform))
            {
                _tooltip.Hide();
            }
        }
    }
}
