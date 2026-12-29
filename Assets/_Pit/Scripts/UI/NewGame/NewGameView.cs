using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Tavern;
using TMPro;
using Unity.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.NewGame
{
    /// <summary>
    /// The creation screen, on its prefab (manifest newGame): over the whole screen, in its middle a frame with a card per
    /// starter class, the chosen one's numbers under them, and on the right the character drawn large, its name on a plate,
    /// the name's field with its die and the look's rows; Back to the menu, a line for a refusal, and Begin. Made for one
    /// new game and destroyed after it. It writes only what changed, tells <see cref="NewGameController"/> what the player
    /// did, and decides nothing.
    /// </summary>
    public sealed class NewGameView : MonoBehaviour
    {
        private const string NameHint = "Name";

        [Tooltip("Over the whole screen: nothing under it is seen or takes the pointer.")]
        public Image Background = null!;
        [Tooltip("Everything else; put in the middle of the screen on whole canvas units (anchored at the bottom left).")]
        public RectTransform Frame = null!;
        public TMP_Text Title = null!;

        [Header("Classes")]
        [Tooltip("'Class', over the cards.")]
        public TMP_Text ClassHeader = null!;
        [Tooltip("An inactive card; the view makes one per starter class from it, CardPitch apart.")]
        public ClassCardView CardTemplate = null!;
        [Tooltip("From one card to the next, down.")]
        public float CardPitch;
        [Tooltip("The chosen class's numbers.")]
        public ClassStatsView Stats = null!;

        [Header("Character")]
        [Tooltip("The new character, drawn at the manifest's newGame.portrait.scale (its local scale).")]
        public CharacterPortrait Portrait = null!;
        [Tooltip("Under the drawing: the name.")]
        public TMP_Text Plate = null!;
        [Tooltip("'Name', beside the field.")]
        public TMP_Text NameLabel = null!;
        public NameField Name = null!;
        [Tooltip("Another random name.")]
        public Button Die = null!;
        public HoverTip DieTip = null!;
        public LookRowsView LookRows = null!;

        [Header("Bottom")]
        public TextButton Back = null!;
        [Tooltip("Why the game was not begun.")]
        public TMP_Text Message = null!;
        public FullNameTip MessageTip = null!;
        public TextButton Begin = null!;
        [Tooltip("On Begin: why it is off.")]
        public HoverTip BeginTip = null!;

        private readonly List<ClassCardView> _cards = new List<ClassCardView>();
        private UiConfig _config = null!;
        private SlotLooks _slotLooks = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        // What was drawn last; nulls and "" for nothing.
        private ClassFacts? _class;
        private string _plate = "";
        private string _message = "";
        private string _whyNot = "";

        /// <summary>A card per starter class, in the content's order.</summary>
        public IReadOnlyList<ClassCardView> Cards => _cards;

        /// <summary>What the drawing shows.</summary>
        public PortraitLook Look { get; private set; } = null!;

        public Action<ContentId>? ClassClicked { get; set; }

        public Action? DieClicked { get; set; }

        public Action? BeginClicked { get; set; }

        public Action? BackClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        /// <param name="looks">Makes what the portrait draws.</param>
        public void Attach(UiConfig config, ContentAssetIndex assets, SlotLooks slotLooks, Tooltip tooltip, SkillTooltip skillTooltip, Func<CharacterPortrait, PortraitLook> looks)
        {
            _config = config;
            _slotLooks = slotLooks;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            Look = looks(Portrait);
            Background.color = config.MenuBackgroundColor;
            Title.color = config.TitleColor;
            ClassHeader.color = config.HotkeyColor;
            NameLabel.color = config.HotkeyColor;
            Plate.color = config.TitleColor;
            Message.color = config.WarningColor;
            CardTemplate.gameObject.SetActive(false);
            Stats.Attach(config);
            Stats.Draw(null);
            LookRows.Attach(config, assets, tooltip);
            Name.Attach(config, FixedString64Bytes.UTF8MaxLengthInBytes);
            Name.ShowHint(NameHint);
            Die.onClick.AddListener(() => DieClicked?.Invoke());
            DieTip.Attach(tooltip, "Random name", "");
            Back.Attach(config);
            Back.onClick.AddListener(() => BackClicked?.Invoke());
            Begin.Attach(config);
            Begin.onClick.AddListener(() => BeginClicked?.Invoke());
            BeginTip.Attach(tooltip, "", "");
            MessageTip.Attach(tooltip);
        }

        /// <summary>Before it is destroyed: a tooltip about anything on it goes with it.</summary>
        public void Leave()
        {
            if (_tooltip.Hovered != null && _tooltip.Hovered.IsChildOf(transform))
            {
                _tooltip.Hide();
            }
        }

        /// <summary>The frame in the middle of the screen, on whole canvas units, or its pixels would be uneven on a canvas of an odd size.</summary>
        public void Center()
        {
            var middle = (((RectTransform)transform).rect.size - Frame.rect.size) / 2f;
            var place = new Vector2(Mathf.Floor(middle.x), Mathf.Floor(middle.y));
            // Called every frame: a screen that didn't change writes nothing.
            if (Frame.anchoredPosition != place)
            {
                Frame.anchoredPosition = place;
            }
        }

        /// <summary>Once: a card for each class that can be the first character.</summary>
        public void DrawClasses(IReadOnlyList<ClassFacts> classes)
        {
            for (int i = 0; i < classes.Count; i++)
            {
                if (!classes[i].IsStarter)
                {
                    continue;
                }

                var card = Instantiate(CardTemplate, CardTemplate.transform.parent, false);
                card.name = $"Card{_cards.Count}";
                ((RectTransform)card.transform).anchoredPosition += new Vector2(0f, -_cards.Count * CardPitch);
                card.Draw(classes[i], _config, _slotLooks, _tooltip, _skillTooltip, id => ClassClicked?.Invoke(id));
                card.gameObject.SetActive(true);
                _cards.Add(card);
            }
        }

        /// <summary>The chosen class: its card chosen, its numbers. Written when it changed.</summary>
        public void DrawClass(ClassFacts? facts)
        {
            if (facts == _class)
            {
                return;
            }

            _class = facts;
            foreach (var card in _cards)
            {
                card.Choose(facts != null && card.Class == facts.Id);
            }

            Stats.Draw(facts);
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

        /// <summary>Begin: whether it can be clicked, the tooltip saying why not (empty while the start is on its way).</summary>
        public void DrawBegin(bool isUsable, string whyNot)
        {
            if (Begin.interactable != isUsable)
            {
                Begin.interactable = isUsable;
            }

            if (!string.Equals(whyNot, _whyNot, StringComparison.Ordinal))
            {
                _whyNot = whyNot;
                BeginTip.Say(whyNot, "");
            }
        }

        /// <summary>Why the game was not begun; empty for nothing to say.</summary>
        public void DrawMessage(string message)
        {
            if (!string.Equals(message, _message, StringComparison.Ordinal))
            {
                _message = message;
                Message.SetText(message);
                MessageTip.Refresh();
            }
        }
    }
}
