using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The rows a look is chosen in, on a prefab of its own parts (manifest tavern.editor): the body, the hairstyle and the
    /// beard with their arrows, the skin tones' swatches, Random look; the tavern's and the new game's. It writes only what
    /// changed, tells its owner what the player did, and decides nothing (<see cref="LookEditor"/> does).
    /// </summary>
    public sealed class LookRowsView : MonoBehaviour
    {
        // The rows' places in Labels.
        public const int BodyRow = 0;
        public const int HairRow = 1;
        public const int BeardRow = 2;

        private const string NoBeard = "None";

        [Tooltip("The rows' labels: Gender, Hair, Beard, Skin (BodyRow…BeardRow, then Skin).")]
        public TMP_Text[] Labels = Array.Empty<TMP_Text>();
        [Tooltip("Male and Female, in BodyType's order; the chosen one in a golden frame.")]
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
        [Tooltip("An inactive swatch; the view makes one per skin tone from it, a pitch apart.")]
        public SwatchView SwatchTemplate = null!;
        [Tooltip("From one swatch to the next, right.")]
        public float SwatchPitch;
        public TextButton RandomLook = null!;

        private readonly List<SwatchView> _swatches = new List<SwatchView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private Tooltip _tooltip = null!;
        // What was drawn last; null for nothing since the view was made or forgotten.
        private Appearance? _look;
        private uint _optionsVersion;
        private int _shownSwatches;

        /// <summary>The swatches made so far, one per skin tone the content has; those past them hidden.</summary>
        public IReadOnlyList<SwatchView> Swatches => _swatches;

        public Action<BodyType>? BodyClicked { get; set; }

        /// <summary>A hairstyle arrow: 1 for the next, -1 for the previous.</summary>
        public Action<int>? HairClicked { get; set; }

        /// <summary>A beard arrow: 1 for the next, -1 for the previous.</summary>
        public Action<int>? BeardClicked { get; set; }

        public Action<ContentId>? SkinClicked { get; set; }

        public Action? RandomClicked { get; set; }

        /// <summary>Once, when the view is made: the buttons and the texts' colors.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, Tooltip tooltip)
        {
            _config = config;
            _assets = assets;
            _tooltip = tooltip;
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
            HairBox.color = config.TextColor;
            foreach (var label in Labels)
            {
                label.color = config.HotkeyColor;
            }
        }

        /// <summary>Nothing of the last opening: no owner told, nothing drawn.</summary>
        public void Forget()
        {
            BodyClicked = null;
            HairClicked = null;
            BeardClicked = null;
            SkinClicked = null;
            RandomClicked = null;
            foreach (var swatch in _swatches)
            {
                swatch.Forget();
                swatch.gameObject.SetActive(false);
            }

            _look = null;
            _optionsVersion = 0;
            _shownSwatches = 0;
        }

        /// <summary>Whether the body can be chosen: a hired character's is fixed (Yura, 2026-12-18), so its row is hidden.</summary>
        public void ShowBodyRow(bool isShown)
        {
            foreach (var body in Bodies)
            {
                body.gameObject.SetActive(isShown);
            }

            Labels[BodyRow].gameObject.SetActive(isShown);
        }

        /// <summary>
        /// The rows for a look: the chosen body framed, the hairstyle's and the beard's names, the beard row off on
        /// the female body (its tooltip says why), the chosen skin tone's swatch. Written when the look or the options changed.
        /// </summary>
        public void Draw(in Appearance look, LookOptions options)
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
            Labels[BeardRow].color = hasBeard ? _config.HotkeyColor : _config.DisabledTextColor;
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
    }
}
