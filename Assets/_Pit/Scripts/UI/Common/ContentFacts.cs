using System.Collections.Generic;
using System.Text;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// What each skill, consumable, effect and armor set's step gives, written from the baked content a line each, for the
    /// tooltips and the item card, and which items each set holds. The texts
    /// are built when the content changes, so a tooltip only looks one up and no view reads the world. Stats are named and
    /// written as the stats window has them (<see cref="UiConfig.StatLines"/>).
    /// </summary>
    public sealed class ContentFacts
    {
        private const int Always = 1000;
        // The bits of an index into Needs.Texts.
        private const int WeaponUnmet = 1;
        private const int ArmorUnmet = 2;
        // Kept whole on a line, in a text that reads markup.
        private const string NoBreak = "<nobr>";
        private const string NoBreakEnd = "</nobr>";

        private readonly UiConfig _config;
        private readonly EntityQuery _content;
        private readonly EntityQuery _simConfig;
        private readonly Dictionary<ContentId, string> _skills = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _uses = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _effects = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string[]> _setSteps = new Dictionary<ContentId, string[]>();
        // The sets' membership, from the blob as their counts and steps are: each set item's set, each set's items.
        private readonly Dictionary<ContentId, ContentId> _setOfItems = new Dictionary<ContentId, ContentId>();
        private readonly Dictionary<ContentId, ContentId[]> _setPieces = new Dictionary<ContentId, ContentId[]>();
        // Only the skills that need a type.
        private readonly Dictionary<ContentId, Needs> _needs = new Dictionary<ContentId, Needs>();
        private readonly Dictionary<StatType, StatLine> _stats = new Dictionary<StatType, StatLine>();
        private readonly StringBuilder _text = new StringBuilder();
        // The content query's order version at the last build: a re-bake replaces the content entity.
        private int? _contentVersion;
        private int _ticksPerSecond;

        public ContentFacts(World world, UiConfig config)
        {
            _config = config;
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _simConfig = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
        }

        /// <summary>
        /// Rebuilds the texts when the content entity (or the tick rate) changed since the last build; while the content is
        /// missing, as during a subscene's re-bake, it keeps what it has.
        /// </summary>
        public void Read()
        {
            // Changes whenever a content entity is created or destroyed.
            int version = _content.GetCombinedComponentOrderVersion(false);
            if (!_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_simConfig.TryGetSingleton<SimConfig>(out var config)
                || !content.Blob.IsCreated)
            {
                return;
            }

            if (version == _contentVersion && config.TicksPerSecond == _ticksPerSecond)
            {
                return;
            }

            _contentVersion = version;
            _ticksPerSecond = config.TicksPerSecond;
            Build(ref content.Blob.Value);
        }

        /// <summary>What a skill gives; empty for an unknown one.</summary>
        public string Skill(ContentId skill) => Find(_skills, skill);

        /// <summary>What using an item gives; empty for an item without a use skill.</summary>
        public string Use(ContentId item) => Find(_uses, item);

        /// <summary>
        /// What a skill needs, a line for its weapons ("Weapon: sword, axe") and one for its armor ("Armor: heavy"); a line
        /// the gear doesn't meet (SkillRequirements) in <see cref="UiConfig.WarningColor"/>. Empty for a skill that needs nothing.
        /// </summary>
        public string Requirements(ContentId skill, GearTypes gear)
        {
            if (!_needs.TryGetValue(skill, out var needs))
            {
                return string.Empty;
            }

            var requirements = default(SkillRequirements);
            int unmet = (requirements.IsWeaponMet(needs.Weapons, gear.Held) ? 0 : WeaponUnmet) | (requirements.IsArmorMet(needs.Armors, gear.Worn) ? 0 : ArmorUnmet);
            return needs.Texts[unmet];
        }

        /// <summary>What an effect does, without its duration; empty for an unknown one.</summary>
        public string Effect(ContentId effect) => Find(_effects, effect);

        /// <summary>
        /// A set's steps, "2 pieces: Physical defense +1", one each in the baked order, so a step's index is its index in
        /// the set's <see cref="SetBlob.Steps"/> (which WornSets' reached steps use); empty for an unknown set. For the card,
        /// which reads markup: each modifier is kept whole on a line (&lt;nobr&gt;), so a step wraps between them.
        /// </summary>
        public IReadOnlyList<string> SetSteps(ContentId set)
        {
            return _setSteps.TryGetValue(set, out var steps) ? steps : System.Array.Empty<string>();
        }

        /// <summary>The set an item belongs to (<see cref="ItemBlob.SetId"/>); false for an item of no set.</summary>
        public bool TryGetSetOf(ContentId item, out ContentId set) => _setOfItems.TryGetValue(item, out set);

        /// <summary>A set's pieces in the set's order (<see cref="SetBlob.ItemIds"/>); empty for an unknown set.</summary>
        public IReadOnlyList<ContentId> SetPieces(ContentId set)
        {
            return _setPieces.TryGetValue(set, out var pieces) ? pieces : System.Array.Empty<ContentId>();
        }

        private string Find(Dictionary<ContentId, string> texts, ContentId id)
        {
            return texts.TryGetValue(id, out string text) ? text : string.Empty;
        }

        private void Build(ref ContentBlob blob)
        {
            _stats.Clear();
            foreach (var line in _config.StatLines)
            {
                _stats[line.Stat] = line;
            }

            _skills.Clear();
            _uses.Clear();
            _effects.Clear();
            _setSteps.Clear();
            _setOfItems.Clear();
            _setPieces.Clear();
            _needs.Clear();
            string warning = default(ColorTag).Of(_config.WarningColor);
            for (int i = 0; i < blob.Skills.Length; i++)
            {
                ref var skill = ref blob.Skills[i];
                _skills[skill.Id] = TextOf(ref blob, ref skill, isUse: false);
                if (default(SkillRequirements).IsBound(ref skill))
                {
                    _needs[skill.Id] = NeedsOf(ref skill, warning);
                }
            }

            for (int i = 0; i < blob.Items.Length; i++)
            {
                ref var item = ref blob.Items[i];
                if (!item.SetId.IsNone)
                {
                    _setOfItems[item.Id] = item.SetId;
                }

                int skill = item.UseSkillId.IsNone ? -1 : blob.FindSkill(item.UseSkillId);
                if (skill >= 0)
                {
                    _uses[item.Id] = TextOf(ref blob, ref blob.Skills[skill], isUse: true);
                }
            }

            for (int i = 0; i < blob.Effects.Length; i++)
            {
                ref var effect = ref blob.Effects[i];
                _text.Clear();
                AppendEffect(ref effect, "\n");
                _effects[effect.Id] = _text.ToString();
            }

            for (int i = 0; i < blob.Sets.Length; i++)
            {
                ref var set = ref blob.Sets[i];
                _setSteps[set.Id] = StepsOf(ref set);
                _setPieces[set.Id] = set.ItemIds.ToArray();
            }
        }

        /// <summary>"2 pieces: Physical defense +1", "4 pieces: Magic defense +1, Max health +10", each modifier in &lt;nobr&gt;.</summary>
        private string[] StepsOf(ref SetBlob set)
        {
            var steps = new string[set.Steps.Length];
            for (int s = 0; s < steps.Length; s++)
            {
                ref var step = ref set.Steps[s];
                _text.Clear();
                default(NumberText).AppendWhole(_text, step.Pieces).Append(step.Pieces == 1 ? " piece: " : " pieces: ");
                int start = _text.Length;
                for (int m = 0; m < step.Modifiers.Length; m++)
                {
                    AppendModifier(step.Modifiers[m], ", ", start, isWhole: true);
                }

                steps[s] = _text.ToString();
            }

            return steps;
        }

        /// <summary>The requirement lines for each way the gear can fall short, by the unmet bits.</summary>
        private Needs NeedsOf(ref SkillBlob skill, string warning)
        {
            var texts = new string[(WeaponUnmet | ArmorUnmet) + 1];
            for (int unmet = 0; unmet < texts.Length; unmet++)
            {
                _text.Clear();
                if (skill.Weapons != WeaponType.None)
                {
                    AppendNeed("Weapon: ", (unmet & WeaponUnmet) != 0, warning);
                    default(GearNames).AppendWeapons(_text, skill.Weapons);
                    CloseNeed((unmet & WeaponUnmet) != 0);
                }

                if (skill.Armors != ArmorType.None)
                {
                    AppendNeed("Armor: ", (unmet & ArmorUnmet) != 0, warning);
                    default(GearNames).AppendArmors(_text, skill.Armors);
                    CloseNeed((unmet & ArmorUnmet) != 0);
                }

                texts[unmet] = _text.ToString();
            }

            return new Needs(skill.Weapons, skill.Armors, texts);
        }

        private void AppendNeed(string label, bool isUnmet, string warning)
        {
            NewLine();
            if (isUnmet)
            {
                _text.Append(warning);
            }

            _text.Append(label);
        }

        private void CloseNeed(bool isUnmet)
        {
            if (isUnmet)
            {
                _text.Append(ColorTag.End);
            }
        }

        /// <param name="isUse">A consumable's use: no damage and no reach.</param>
        private string TextOf(ref ContentBlob blob, ref SkillBlob skill, bool isUse)
        {
            var number = default(NumberText);
            ref var level = ref skill.AtLevel(1);
            _text.Clear();
            if (!isUse && level.Damages)
            {
                AppendDamage(skill.Kind, ref level);
            }

            if (level.Heals)
            {
                AppendHeal(ref level);
            }

            int effect = skill.EffectId.IsNone ? -1 : blob.FindEffect(skill.EffectId);
            if (effect >= 0)
            {
                AppendEffectLine(ref blob.Effects[effect], skill.EffectChancePermille);
            }

            if (!isUse)
            {
                AppendReach(ref skill);
            }

            if (level.CooldownTicks > 0)
            {
                AppendSeconds(NewLine().Append("Cooldown "), level.CooldownTicks);
            }

            for (int i = 0; i < level.PassiveModifiers.Length; i++)
            {
                AppendModifier(level.PassiveModifiers[i], "\n");
            }

            if (skill.InventorySlotBonus > 0)
            {
                number.AppendWhole(NewLine().Append("Inventory +"), skill.InventorySlotBonus).Append(" slots");
            }

            if (skill.AllowsDualWield)
            {
                NewLine().Append("A one-handed weapon fits the off hand.");
            }

            return _text.ToString();
        }

        /// <summary>
        /// "Damage 150% of physical attack": each part the skill scales with, both on one line; its kind (which crit stats and
        /// speed it uses) in brackets only where it says more: a hybrid ("Damage 100% of physical attack + 50% of magic attack
        /// (magic)") or a single part of the other type ("Damage 100% of physical attack (magic)").
        /// </summary>
        private void AppendDamage(SkillKind kind, ref SkillLevelBlob level)
        {
            var number = default(NumberText);
            bool isMagicKind = kind == SkillKind.Magic;
            bool hasMagic = level.MagicDamagePercent > 0;
            bool showsKind = (level.DamagePercent > 0 && hasMagic) || hasMagic != isMagicKind;
            NewLine().Append("Damage ");
            if (level.DamagePercent > 0)
            {
                number.AppendWhole(_text, level.DamagePercent).Append("% of physical attack");
            }

            if (level.DamagePercent > 0 && level.MagicDamagePercent > 0)
            {
                _text.Append(" + ");
            }

            if (level.MagicDamagePercent > 0)
            {
                number.AppendWhole(_text, level.MagicDamagePercent).Append("% of magic attack");
            }

            if (showsKind)
            {
                _text.Append(" (").Append(isMagicKind ? "magic" : "physical").Append(')');
            }
        }

        private void AppendHeal(ref SkillLevelBlob level)
        {
            var number = default(NumberText);
            NewLine().Append("Restores ");
            if (level.HealPercent > 0)
            {
                number.AppendWhole(_text, level.HealPercent).Append("% of maximum health");
            }

            if (level.HealPercent > 0 && level.HealAmount > 0)
            {
                _text.Append(" and ");
            }

            if (level.HealAmount > 0)
            {
                number.AppendWhole(_text, level.HealAmount).Append(" health");
            }
        }

        /// <summary>
        /// "Physical attack +20% for 10 s (50% chance)": what the effect does on one line, how long, and a debuff's base chance below 100%
        /// (before the target's resist; a buff always lands).
        /// </summary>
        private void AppendEffectLine(ref EffectBlob effect, int chancePermille)
        {
            int start = _text.Length;
            NewLine();
            int parts = _text.Length;
            AppendEffect(ref effect, ", ");
            if (_text.Length == parts)
            {
                // It does nothing a line could say.
                _text.Length = start;
                return;
            }

            if (effect.DurationTicks > 0)
            {
                AppendSeconds(_text.Append(" for "), effect.DurationTicks);
            }

            if (effect.IsDebuff && chancePermille < Always)
            {
                default(NumberText).AppendPermilleAsPercent(_text.Append(" ("), chancePermille).Append(" chance)");
            }
        }

        /// <summary>Each modifier and the damage per second, apart by a separator.</summary>
        private void AppendEffect(ref EffectBlob effect, string separator)
        {
            int start = _text.Length;
            for (int i = 0; i < effect.Modifiers.Length; i++)
            {
                AppendModifier(effect.Modifiers[i], separator, start);
            }

            if (effect.DamagePerSecond > 0)
            {
                Separate(separator, start);
                default(NumberText).AppendWhole(_text, effect.DamagePerSecond).Append(" damage per second");
            }
        }

        /// <summary>A flat part and a percent part, each as "Physical attack +3" and "Physical attack +20%".</summary>
        /// <param name="isWhole">Each part kept whole on a line (&lt;nobr&gt;), for a text that reads markup.</param>
        private void AppendModifier(in StatModifier modifier, string separator, int start = 0, bool isWhole = false)
        {
            var stat = LineOf(modifier.Stat);
            if (modifier.Flat != 0)
            {
                Separate(separator, start);
                stat.AppendAmount(_text.Append(isWhole ? NoBreak : "").Append(stat.Name).Append(' '), modifier.Flat, isPercent: false);
                _text.Append(isWhole ? NoBreakEnd : "");
            }

            if (modifier.Percent != 0)
            {
                Separate(separator, start);
                stat.AppendAmount(_text.Append(isWhole ? NoBreak : "").Append(stat.Name).Append(' '), modifier.Percent, isPercent: true);
                _text.Append(isWhole ? NoBreakEnd : "");
            }
        }

        /// <summary>"Range 0.5" for an enemy or an ally, "Radius 20" for the group, nothing for oneself.</summary>
        private void AppendReach(ref SkillBlob skill)
        {
            if (skill.IsPassive || skill.Target == SkillTarget.Self)
            {
                return;
            }

            NewLine().Append(skill.Target == SkillTarget.Group ? "Radius " : "Range ");
            default(NumberText).AppendTenths(_text, (long)math.round(skill.Range * 10f));
        }

        /// <summary>Ticks as seconds with at most one decimal: "15 s", "2.5 s".</summary>
        private void AppendSeconds(StringBuilder text, int ticks)
        {
            long perSecond = math.max(1, _ticksPerSecond);
            default(NumberText).AppendTenths(text, (ticks * 10L + perSecond / 2) / perSecond).Append(" s");
        }

        /// <summary>The stats window's line of a stat; one named by the stat itself when it has none.</summary>
        private StatLine LineOf(StatType stat)
        {
            return _stats.TryGetValue(stat, out var line) ? line : new StatLine { Stat = stat, Name = stat.ToString(), Format = StatFormat.Whole };
        }

        private StringBuilder NewLine()
        {
            return _text.Length > 0 ? _text.Append('\n') : _text;
        }

        /// <summary>A skill's required types and its requirement lines, indexed by the unmet bits.</summary>
        private readonly struct Needs
        {
            public readonly WeaponType Weapons;
            public readonly ArmorType Armors;
            public readonly string[] Texts;

            public Needs(WeaponType weapons, ArmorType armors, string[] texts)
            {
                Weapons = weapons;
                Armors = armors;
                Texts = texts;
            }
        }

        /// <summary>The separator, unless this is the first part since <paramref name="start"/>.</summary>
        private void Separate(string separator, int start)
        {
            if (_text.Length > start)
            {
                _text.Append(separator);
            }
        }
    }
}
