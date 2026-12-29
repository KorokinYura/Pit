using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Tavern;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.NewGame
{
    /// <summary>
    /// One class of the creation screen, on its prefab (manifest newGame.card): its icon and name, how it plays in its
    /// lines, and a slot for each skill it starts with, whose tooltip tells the skill in full. A click anywhere on it, its
    /// slots too, chooses the class. Drawn once; only being chosen changes it.
    /// </summary>
    public sealed class ClassCardView : MonoBehaviour
    {
        [Tooltip("The card's background; Plain row, Chosen row_selected, highlighted row_hover; no navigation.")]
        public ChoiceButton Button = null!;
        [Tooltip("The class's icon at 1x; decoration.")]
        public Image Icon = null!;
        public TMP_Text Name = null!;
        [Tooltip("One per line of ClassAsset.Lines.")]
        public TMP_Text[] Lines = Array.Empty<TMP_Text>();
        [Tooltip("An inactive slot; the card makes one per skill from it, SkillPitch apart.")]
        public SlotView SkillTemplate = null!;
        [Tooltip("From one skill to the next, right.")]
        public float SkillPitch;

        private readonly List<SlotView> _skills = new List<SlotView>();
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private SkillTooltip _skillTooltip = null!;
        private ClassFacts _facts = null!;

        /// <summary>The class it shows; after <see cref="Draw"/>.</summary>
        public ContentId Class => _facts.Id;

        /// <summary>A slot per skill the class starts with, in its order; after <see cref="Draw"/>.</summary>
        public IReadOnlyList<SlotView> Skills => _skills;

        /// <summary>Once: everything the card shows.</summary>
        public void Draw(ClassFacts facts, UiConfig config, SlotLooks looks, Tooltip tooltip, SkillTooltip skillTooltip, Action<ContentId> clicked)
        {
            _facts = facts;
            _config = config;
            _tooltip = tooltip;
            _skillTooltip = skillTooltip;
            Icon.sprite = facts.Icon;
            Icon.enabled = facts.Icon != null;
            Name.SetText(facts.Name);
            Name.color = config.TextColor;
            for (int i = 0; i < Lines.Length; i++)
            {
                Lines[i].color = config.TextColor;
                Lines[i].SetText(i < facts.Lines.Count ? facts.Lines[i] : "");
            }

            Button.onClick.AddListener(() => clicked(facts.Id));
            SkillTemplate.gameObject.SetActive(false);
            for (int i = 0; i < facts.Skills.Count; i++)
            {
                AddSkill(facts.Skills[i], looks, clicked);
            }
        }

        public void Choose(bool isChosen)
        {
            Button.Choose(isChosen);
            Name.color = isChosen ? _config.TitleColor : _config.TextColor;
        }

        private void AddSkill(ContentId skill, SlotLooks looks, Action<ContentId> clicked)
        {
            var slot = Instantiate(SkillTemplate, SkillTemplate.transform.parent, false);
            slot.name = $"Skill{_skills.Count}";
            slot.Rect.anchoredPosition += new Vector2(_skills.Count * SkillPitch, 0f);
            slot.Attach(_config);
            slot.IsDraggable = false;
            slot.Show(looks.LookOf(skill, default));
            slot.Clicked = button =>
            {
                // As the card's own button: the left one chooses.
                if (button == PointerEventData.InputButton.Left)
                {
                    clicked(_facts.Id);
                }
            };
            slot.Hovered = isOver => ShowTooltip(slot, skill, isOver);
            slot.gameObject.SetActive(true);
            _skills.Add(slot);
        }

        private void ShowTooltip(SlotView slot, ContentId skill, bool isOver)
        {
            if (isOver)
            {
                _skillTooltip.Show(slot.Rect, slot.Rect, skill, 1, _facts.User);
            }
            else if (_tooltip.Hovered == slot.Rect)
            {
                _tooltip.Hide();
            }
        }
    }
}
