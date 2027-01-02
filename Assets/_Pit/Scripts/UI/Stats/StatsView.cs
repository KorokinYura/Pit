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
        private const string AutoAttackDescription = "Uses the weapon by itself: on autobattle between its skills, otherwise on any enemy nearby (after a move, follow or stop order only on those in reach). Off: only on your attack order or to strike back after a parry; on autobattle it then waits for its looped skills that deal damage, or follows its leader if it has none.";
        private const string AutoLootDescription = "On autobattle it goes to loot within its search distance, unless an enemy that attacks first or a provoked one is near. It picks up loot it passes either way.";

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
        [Tooltip("Checked: the character uses its basic attack without an attack order, on autobattle and under manual control. Its label is its child.")]
        public CheckBox AutoAttack = null!;
        public TMP_Text AutoAttackName = null!;
        public HoverTip AutoAttackTip = null!;
        [Tooltip("Checked: the character walks to loot on autobattle. Its label is its child.")]
        public CheckBox AutoLoot = null!;
        public TMP_Text AutoLootName = null!;
        public HoverTip AutoLootTip = null!;

        private readonly List<StatRowView> _rows = new List<StatRowView>();
        private readonly StringBuilder _text = new StringBuilder();
        private ContentFacts _facts = null!;
        private RosterCharacter _drawn;
        private uint _version;

        /// <summary>One per stat line of the config that is not for tooltips only, in its order.</summary>
        public IReadOnlyList<StatRowView> Rows => _rows;

        public Action? AutoAttackClicked { get; set; }

        public Action? AutoLootClicked { get; set; }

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
            Attach(AutoAttack, AutoAttackName, AutoAttackTip, AutoAttackDescription, config, tooltip);
            Attach(AutoLoot, AutoLootName, AutoLootTip, AutoLootDescription, config, tooltip);
            AutoAttack.onClick.AddListener(() => AutoAttackClicked?.Invoke());
            AutoLoot.onClick.AddListener(() => AutoLootClicked?.Invoke());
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
            AutoAttackClicked = null;
            AutoLootClicked = null;
        }

        /// <summary>The check box: whether the auto-attack is on.</summary>
        public void ShowAutoAttack(bool isOn)
        {
            Show(AutoAttack, isOn);
        }

        /// <summary>The check box: whether the character walks to loot on autobattle.</summary>
        public void ShowAutoLoot(bool isOn)
        {
            Show(AutoLoot, isOn);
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

        private void Attach(CheckBox box, TMP_Text label, HoverTip tip, string description, UiConfig config, Tooltip tooltip)
        {
            label.color = config.TextColor;
            tip.Attach(tooltip, label.text, description);
            // Its look and its state agree from here on: Show draws only a change.
            box.Set(true);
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
