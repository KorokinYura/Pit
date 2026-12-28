using System;
using System.Text;
using Pit.Sim.Stats;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// The numbers a character of a class starts with, under "&lt;class&gt;, level 1", in the stats window's order and names:
    /// the tavern's and the new game's. Its owner draws it when the class changed.
    /// </summary>
    public sealed class ClassStatsView : MonoBehaviour
    {
        // One per label and value.
        private readonly StatType[] _shownStats =
        {
            StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower,
            StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense,
        };

        private readonly StringBuilder _text = new StringBuilder(16);

        [Tooltip("'<class>, level 1'.")]
        public TMP_Text Title = null!;
        [Tooltip("The six base stats, max health, the physical and the magic attack, the two defenses, left aligned; named at Attach from UiConfig.StatLines (the stats window's names), so the prefab's text is a placeholder.")]
        public TMP_Text[] Labels = Array.Empty<TMP_Text>();
        [Tooltip("The numbers of a new character of the class, right aligned, in the labels' order.")]
        public TMP_Text[] Values = Array.Empty<TMP_Text>();

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config)
        {
            Title.color = config.HotkeyColor;
            for (int i = 0; i < Labels.Length; i++)
            {
                Labels[i].color = config.TextColor;
                Labels[i].SetText(NameOf(config, _shownStats[i]));
            }

            foreach (var value in Values)
            {
                value.color = config.DigitColor;
            }
        }

        /// <summary>A class's title and numbers; blank for none.</summary>
        public void Draw(ClassFacts? facts)
        {
            Title.SetText(facts?.StatsTitle ?? "");
            for (int i = 0; i < Values.Length; i++)
            {
                if (facts == null)
                {
                    Values[i].SetText("");
                    continue;
                }

                Values[i].SetText(default(NumberText).AppendGrouped(_text.Clear(), facts.Stats.Get(_shownStats[i])));
            }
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
    }
}
