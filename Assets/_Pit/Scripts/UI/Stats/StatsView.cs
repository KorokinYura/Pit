using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Presentation.Stats;
using Pit.Sim.Stats;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Stats
{
    /// <summary>
    /// The stats window's content, on its prefab: the level, the two bars, a row per stat of the config but those for
    /// tooltips only (StatLine.IsInTooltipsOnly), in groups, the six base stats in two columns above the others, the three
    /// sliders and the two check boxes. It tells <see cref="StatsController"/> what the player did; it decides nothing.
    /// </summary>
    public sealed class StatsView : MonoBehaviour, IViewReset
    {
        private const string Kind = "Stats";
        private const string BasicAttackDescription = "On autobattle, attacks with the weapon while looped skills that deal damage cool down. Off: waits for them at their range. Attacks anyway when none of them can be used.";
        private const string AutoAttackDescription = "Without autobattle and with no order, walks up to enemies nearby and attacks them with the weapon. After a move order holds its place until an attack order or a skill; there, and beside an ally it follows, attacks only those in reach. Off: doesn't attack by itself.";

        public WindowView Frame = null!;
        [Tooltip("On the title band: the title in full when it is cut.")]
        public FullNameTip TitleTip = null!;
        public TMP_Text Level = null!;
        public TMP_Text Class = null!;
        public Image XpFill = null!;
        public TMP_Text Xp = null!;
        [Tooltip("\"XP\", at the left inside the bar, so it isn't taken for the mana.")]
        public TMP_Text XpName = null!;
        public PixelText XpPixels = null!;
        public PixelText XpNamePixels = null!;
        public Image HealthFill = null!;
        public TMP_Text Health = null!;
        [Tooltip("An inactive row; one is made from it per stat.")]
        public StatRowView Template = null!;
        [Tooltip("The same for a base stat, in the two columns above the others.")]
        public StatRowView BaseTemplate = null!;
        [Tooltip("The empty room between two groups of rows, inactive; one is made from it above each row that starts a group (StatLine.StartsGroup).")]
        public RectTransform GapTemplate = null!;
        public TMP_Text HealName = null!;
        public PixelSlider Heal = null!;
        public TMP_Text ManaName = null!;
        public PixelSlider Mana = null!;
        public TMP_Text SearchName = null!;
        public PixelSlider Search = null!;
        [Tooltip("Checked: autobattle uses the basic attack while the looped attack skills cool down. Its label is its child.")]
        public CheckBox BasicAttack = null!;
        public TMP_Text BasicAttackName = null!;
        public HoverTip BasicAttackTip = null!;
        [Tooltip("Checked: under manual control and without an order the character attacks enemies nearby. Its label is its child.")]
        public CheckBox AutoAttack = null!;
        public TMP_Text AutoAttackName = null!;
        public HoverTip AutoAttackTip = null!;

        private readonly List<StatRowView> _rows = new List<StatRowView>();
        private readonly StringBuilder _text = new StringBuilder();
        private ContentFacts _facts = null!;
        private RosterCharacter _drawn;
        private uint _version;

        /// <summary>One per stat line of the config that is not for tooltips only, in its order.</summary>
        public IReadOnlyList<StatRowView> Rows => _rows;

        public Action? BasicAttackClicked { get; set; }

        public Action? AutoAttackClicked { get; set; }

        /// <summary>Once, when the view is made: it makes the rows.</summary>
        public void Attach(UiConfig config, ContentFacts facts, Tooltip tooltip)
        {
            _facts = facts;
            Level.color = config.TitleColor;
            Class.color = config.TextColor;
            Xp.color = config.DigitColor;
            XpName.color = config.DigitColor;
            // On the experience's gold.
            XpPixels.Ring(config.TextShadowColor);
            XpNamePixels.Ring(config.TextShadowColor);
            Health.color = config.DigitColor;
            HealName.color = config.TextColor;
            ManaName.color = config.TextColor;
            SearchName.color = config.TextColor;
            BasicAttackName.color = config.TextColor;
            AutoAttackName.color = config.TextColor;
            BasicAttackTip.Attach(tooltip, BasicAttackName.text, BasicAttackDescription);
            AutoAttackTip.Attach(tooltip, AutoAttackName.text, AutoAttackDescription);
            // Their looks and their state agree from here on: ShowCheckBoxes draws only a change.
            BasicAttack.Set(true);
            AutoAttack.Set(true);
            AutoAttack.onClick.AddListener(() => AutoAttackClicked?.Invoke());
            BasicAttack.onClick.AddListener(() => BasicAttackClicked?.Invoke());
            TitleTip.Attach(tooltip);
            Heal.Step = config.ThresholdStep;
            Mana.Step = config.ThresholdStep;
            Search.Step = config.SearchRadiusStep;
            Heal.Attach(config);
            Mana.Attach(config);
            Search.Attach(config);
            foreach (var line in config.StatLines)
            {
                if (line.IsInTooltipsOnly)
                {
                    continue;
                }

                if (line.StartsGroup)
                {
                    Instantiate(GapTemplate, GapTemplate.parent, false).gameObject.SetActive(true);
                }

                var template = default(BaseStatBlock).Holds(line.Stat) ? BaseTemplate : Template;
                var row = Instantiate(template, template.transform.parent, false);
                row.Attach(config, tooltip, line);
                row.gameObject.SetActive(true);
                _rows.Add(row);
            }

            GapTemplate.gameObject.SetActive(false);
            Template.gameObject.SetActive(false);
            BaseTemplate.gameObject.SetActive(false);
        }

        /// <summary>Nothing of the last opening: drawn whole at the next draw, the sliders let go.</summary>
        public void Forget()
        {
            _version = 0;
            _drawn = default;
            foreach (var row in _rows)
            {
                row.Forget();
            }

            Heal.Forget();
            Mana.Forget();
            Search.Forget();
            BasicAttackClicked = null;
            AutoAttackClicked = null;
        }

        /// <summary>
        /// The check boxes: whether the basic attack is used between the skills, and whether the auto-attack is on.
        /// </summary>
        public void ShowCheckBoxes(bool isBasicAttackUsed, bool isAutoAttackOn)
        {
            Show(BasicAttack, isBasicAttackUsed);
            Show(AutoAttack, isAutoAttackOn);
        }

        /// <summary>Draws what changed since the last draw; not the sliders and the check boxes.</summary>
        public void Draw(ObservableData<StatsSnapshot> data)
        {
            foreach (var row in _rows)
            {
                // The rules' numbers, which can change while no stat does.
                row.Describe(_facts.BaseStat(row.Stat));
            }

            if (data.Version == _version)
            {
                return;
            }

            bool isFirst = _version == 0;
            _version = data.Version;
            var stats = data.Value;
            DrawCharacter(stats.Character, isFirst);
            foreach (var row in _rows)
            {
                row.Show(stats.Stats, _text, _facts.PerInterval);
            }
        }

        private void Show(CheckBox box, bool isOn)
        {
            if (isOn != box.IsOn)
            {
                box.Set(isOn);
            }
        }

        private void DrawCharacter(in RosterCharacter character, bool isFirst)
        {
            if (isFirst || character.Name != _drawn.Name)
            {
                Frame.SetTitle($"{Kind}: {character.Name}");
                TitleTip.Refresh();
            }

            if (isFirst || character.Level != _drawn.Level)
            {
                Level.SetText("Level {0}", character.Level);
            }

            if (character.ClassName != _drawn.ClassName)
            {
                Class.SetText(character.ClassName);
            }

            if (isFirst || character.Xp != _drawn.Xp || character.XpToNext != _drawn.XpToNext)
            {
                DrawBar(XpFill, Xp, character.Xp, character.XpToNext);
            }

            if (isFirst || character.Health != _drawn.Health || character.MaxHealth != _drawn.MaxHealth)
            {
                DrawBar(HealthFill, Health, character.Health, character.MaxHealth);
            }

            _drawn = character;
        }

        private void DrawBar(Image fill, TMP_Text text, long value, long max)
        {
            fill.fillAmount = max > 0 ? (float)value / max : 0f;
            text.SetText(_text.Clear().Append(value).Append('/').Append(max));
        }
    }
}
