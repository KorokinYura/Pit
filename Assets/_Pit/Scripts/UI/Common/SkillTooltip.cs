using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The tooltip of a skill, wherever it is. A known one: its level ("Level 2/5"), its description, what its level gives
    /// (from the content; what a use costs in the warning color while the character's mana is short), when it wakes (a
    /// toggle asleep for mana, on the bar), what it needs (the lines the shown character's gear doesn't meet in the warning
    /// color; Yura, 2026-12-21), then what the next level gives and what the caller adds, its needs. One not known: its
    /// description, what level 1 gives, what it needs, then what the caller adds. A shot's range is the shown character's, and
    /// a skill's hits, area and name (<see cref="SkillUser.NameOf"/>) are those its working upgrades give it.
    /// </summary>
    public sealed class SkillTooltip
    {
        private readonly Tooltip _tooltip;
        private readonly ContentAssetIndex _assets;
        private readonly ContentFacts _facts;
        private readonly StringBuilder _body = new StringBuilder();

        public SkillTooltip(Tooltip tooltip, ContentAssetIndex assets, ContentFacts facts)
        {
            _tooltip = tooltip;
            _assets = assets;
            _facts = facts;
        }

        /// <summary>A skill not known: what learning gives, level 1.</summary>
        /// <param name="over">The rect the tooltip stands over.</param>
        /// <param name="user">What the character the bar or the window shows brings to its skills.</param>
        /// <param name="more">Said last, as markup: the caller wraps the content's words in it (<see cref="RawText"/>).</param>
        public void Show(RectTransform hovered, RectTransform over, ContentId skill, in SkillUser user, string more = "")
        {
            _body.Clear();
            AddDescription(skill);
            AddLine(_facts.Skill(skill, shotRange: user.ShotRange, bonus: user.BonusOf(skill)));
            AddLine(_facts.Requirements(skill, user.Gear));
            AddLine(more);
            _tooltip.Show(hovered, over, user.NameOf(skill, _assets), _body);
        }

        /// <summary>A known skill at its level, with what the next level gives.</summary>
        /// <param name="level">The level the character knows it at.</param>
        /// <param name="availability">Whether the character can use it now: <see cref="SkillAvailability.LacksMana"/> colors its cost.</param>
        /// <param name="nextNeeds">After the next level's values, as markup: what raising the skill to it takes; empty for none.</param>
        /// <param name="isWaitingForMana">A switched-on toggle that waits for mana: it says at how much it wakes.</param>
        public void ShowKnown(RectTransform hovered, RectTransform over, ContentId skill, int level, in SkillUser user, SkillAvailability availability, string nextNeeds = "", bool isWaitingForMana = false)
        {
            var bonus = user.BonusOf(skill);
            _body.Clear();
            AddLine(_facts.SkillLevel(skill, level));
            AddDescription(skill);
            AddLine(_facts.Skill(skill, level, availability == SkillAvailability.LacksMana, user.ShotRange, bonus));
            AddLine(isWaitingForMana ? _facts.AsleepToggle : string.Empty);
            AddLine(_facts.Requirements(skill, user.Gear));
            AddLine(_facts.NextLevel(skill, level, bonus, user.ShotRange));
            AddLine(nextNeeds);
            _tooltip.Show(hovered, over, user.NameOf(skill, _assets), _body);
        }

        private void AddDescription(ContentId skill)
        {
            string description = _assets.SkillDescription(skill);
            if (description.Length == 0)
            {
                return;
            }

            if (_body.Length > 0)
            {
                _body.Append('\n');
            }

            // The body reads markup (an unmet requirement's warning color), so the content's words go in as they are.
            default(RawText).Append(_body, description);
        }

        private void AddLine(string line)
        {
            if (line.Length == 0)
            {
                return;
            }

            if (_body.Length > 0)
            {
                _body.Append('\n');
            }

            _body.Append(line);
        }
    }
}
