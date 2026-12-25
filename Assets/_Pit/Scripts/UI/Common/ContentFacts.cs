using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// What each skill (on each of its levels), consumable, effect, bow's shot and armor set's step gives, written from the
    /// baked content a line each, for the tooltips and the item card, and which items each set holds. The texts are built
    /// when the content changes, so a tooltip only looks one up. Three are written when first asked for, then kept until the
    /// content changes: an effect's at a strength other than its own, from the values kept here, and, reading the content
    /// singleton, a skill's with what a character brings to it (its shot range, its upgrades) and the next level's lines with
    /// its extra hits. Stats are named and written as the stats window has them (<see cref="UiConfig.StatLines"/>).
    /// </summary>
    public sealed class ContentFacts
    {
        private const int Always = 1000;
        // An effect's own strength: its asset's values.
        private const int FullPower = 100;
        // The bits of an index into Needs.Texts.
        private const int WeaponUnmet = 1;
        private const int ArmorUnmet = 2;
        // Kept whole on a line, in a text that reads markup.
        private const string NoBreak = "<nobr>";
        private const string NoBreakEnd = "</nobr>";

        private readonly UiConfig _config;
        // Only for the content's words: a shot's, and an upgraded skill's name, its own and the one an upgrade gives it.
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly EntityQuery _simConfig;
        private readonly EntityQuery _effectRules;
        private readonly EntityQuery _combatRules;
        private readonly EntityQuery _regenRules;
        private readonly Dictionary<ContentId, string> _uses = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _basicAttacks = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _effects = new Dictionary<ContentId, string>();
        // Each skill's texts by level (index 0 = level 1).
        private readonly Dictionary<ContentId, LevelTexts> _levels = new Dictionary<ContentId, LevelTexts>();
        // A skill's text with a character's shot range and upgrades in it: written when first asked for, then kept.
        private readonly Dictionary<(ContentId Skill, int Level, bool LacksMana, int ShotRange, SkillBonus Bonus), string> _usersSkills = new Dictionary<(ContentId Skill, int Level, bool LacksMana, int ShotRange, SkillBonus Bonus), string>();
        // The next level's lines with a character's shot range and extra hits in them, by the level it knows: likewise.
        private readonly Dictionary<(ContentId Skill, int Level, int ShotRange, int ExtraHits), string> _usersNext = new Dictionary<(ContentId Skill, int Level, int ShotRange, int ExtraHits), string>();
        // Each effect's modifiers and damage over time, kept from the blob for the texts at other strengths.
        private readonly Dictionary<ContentId, EffectValues> _effectValues = new Dictionary<ContentId, EffectValues>();
        // An effect's text as a unit has it, other than its own: written when first asked for, then kept.
        private readonly Dictionary<(ContentId Effect, int PowerPercent, int HitDamage), string> _heldEffects = new Dictionary<(ContentId Effect, int PowerPercent, int HitDamage), string>();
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
        private int _regenIntervalTicks;
        private int _toggleWakePercent;
        // How an effect's strength scales its values, as the simulation scales them; read with the content.
        private EffectRules _rules;
        // How far a skill reaches, as the simulation reaches; read with the content.
        private CombatRules _combat;

        public ContentFacts(World world, UiConfig config, ContentAssetIndex assets)
        {
            _config = config;
            _assets = assets;
            Markup = new SkillMarkup(config);
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _simConfig = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            _effectRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EffectRules>());
            _combatRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
            _regenRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RegenRules>());
        }

        /// <summary>
        /// Rebuilds the texts when the content entity, the tick rate, the regeneration step or the toggles' waking share
        /// changed since the last build; while the content is missing, as during a subscene's re-bake, it keeps what it has.
        /// </summary>
        public void Read()
        {
            // Changes whenever a content entity is created or destroyed.
            int version = _content.GetCombinedComponentOrderVersion(false);
            if (!_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_simConfig.TryGetSingleton<SimConfig>(out var config)
                || !_effectRules.TryGetSingleton<EffectRules>(out var rules)
                || !_combatRules.TryGetSingleton<CombatRules>(out var combat)
                || !_regenRules.TryGetSingleton<RegenRules>(out var regen)
                || !content.Blob.IsCreated)
            {
                return;
            }

            if (version == _contentVersion
                && config.TicksPerSecond == _ticksPerSecond
                && regen.IntervalTicks == _regenIntervalTicks
                && regen.ToggleWakePercent == _toggleWakePercent)
            {
                return;
            }

            _contentVersion = version;
            _ticksPerSecond = config.TicksPerSecond;
            _regenIntervalTicks = regen.IntervalTicks;
            _toggleWakePercent = regen.ToggleWakePercent;
            _rules = rules;
            _combat = combat;
            _text.Clear().Append(" / ");
            AppendSeconds(_text, _regenIntervalTicks);
            PerInterval = _text.ToString();
            AsleepToggle = $"{Markup.Mana}Asleep: wakes at {_toggleWakePercent}% mana{ColorTag.End}";
            Build(ref content.Blob.Value);
        }

        /// <summary>The colors of a skill's lines.</summary>
        public SkillMarkup Markup { get; }

        /// <summary>How a regeneration's number ends, by the regeneration step's length: " / 5 s".</summary>
        public string PerInterval { get; private set; } = "";

        /// <summary>What a sleeping toggle waits for, by RegenRules: "Asleep: wakes at 30% mana", in <see cref="Markup"/>'s color.</summary>
        public string AsleepToggle { get; private set; } = "";

        /// <summary>
        /// What a skill gives on a level (1: as learning gives it), cut into 1…its maximum, each line in its kind's color
        /// (<see cref="Markup"/>); empty for an unknown one.
        /// </summary>
        /// <param name="lacksMana">The character's mana is short of the cost: its line is in <see cref="UiConfig.WarningColor"/>.</param>
        /// <param name="shotRange">The character's ShotRange, in tenths of a tile, for a shot's range; 0 for the skill's own.</param>
        /// <param name="bonus">What the character's working upgrades add to the skill (<see cref="SkillUser.BonusOf"/>); none for the skill's own hits and area.</param>
        public string Skill(ContentId skill, int level = 1, bool lacksMana = false, int shotRange = 0, SkillBonus bonus = default)
        {
            if (!_levels.TryGetValue(skill, out var texts))
            {
                return string.Empty;
            }

            int index = texts.IndexOf(level);
            string own = (lacksMana ? texts.LackingMana : texts.Values)[index];
            int range = texts.IsShot ? shotRange : 0;
            return range != 0 || !bonus.IsNone ? UsersSkill(skill, index + 1, lacksMana, range, bonus, own) : own;
        }

        /// <summary>"Level 2", in <see cref="Markup"/>'s color, the level cut into 1…the maximum; empty for a skill of one level and an unknown one.</summary>
        public string SkillLevel(ContentId skill, int level) => _levels.TryGetValue(skill, out var texts) ? texts.Titles[texts.IndexOf(level)] : string.Empty;

        /// <summary>
        /// "Next level:" and the next level's lines, each in its kind's color, that differ from this level's (no aiming, an effect without its duration and
        /// chance, a reach or a cooldown only when it changes); "Maximum level" on the last; empty for a skill of one level and an
        /// unknown one.
        /// </summary>
        /// <param name="bonus">As <see cref="Skill"/> takes it: its extra hits stand in the damage line.</param>
        /// <param name="shotRange">As <see cref="Skill"/> takes it.</param>
        public string NextLevel(ContentId skill, int level, SkillBonus bonus = default, int shotRange = 0)
        {
            if (!_levels.TryGetValue(skill, out var texts))
            {
                return string.Empty;
            }

            int index = texts.IndexOf(level);
            bool isLast = index == texts.Next.Length - 1;
            int range = texts.IsShot ? shotRange : 0;
            return (bonus.Hits != 0 || range != 0) && !isLast ? UsersNext(skill, index + 1, range, bonus, texts.Next[index]) : texts.Next[index];
        }

        /// <summary>What using an item gives; empty for an item without a use skill.</summary>
        public string Use(ContentId item) => Find(_uses, item);

        /// <summary>The basic attack an item gives whoever holds it, on one line (a bow's shot); empty for an item without one.</summary>
        public string BasicAttack(ContentId item) => Find(_basicAttacks, item);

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
        /// What an effect does on a unit, without its duration: each modifier part at its strength (ActiveEffect.PowerPercent,
        /// EffectRules.ScaleModifier) and the damage over time in health (ActiveEffect.HitDamage; 0 for an effect without it);
        /// empty for an unknown one. A text is written the first time it is asked for, then kept until the content changes.
        /// </summary>
        public string Effect(ContentId effect, int powerPercent, int hitDamage)
        {
            if (powerPercent == FullPower && hitDamage == 0)
            {
                return Effect(effect);
            }

            var key = (effect, powerPercent, hitDamage);
            if (_heldEffects.TryGetValue(key, out string text))
            {
                return text;
            }

            if (!_effectValues.TryGetValue(effect, out var values))
            {
                return string.Empty;
            }

            _text.Clear();
            AppendEffect(values, "\n", powerPercent, hitDamage);
            text = _text.ToString();
            _heldEffects[key] = text;
            return text;
        }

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

        /// <param name="own">The text with the skill's own values, said while the content is missing.</param>
        private string UsersSkill(ContentId skill, int level, bool lacksMana, int shotRange, SkillBonus bonus, string own)
        {
            var key = (skill, level, lacksMana, shotRange, bonus);
            if (_usersSkills.TryGetValue(key, out string text))
            {
                return text;
            }

            if (!TryFindSkill(skill, out var content, out int index))
            {
                return own;
            }

            text = TextOf(ref content.Value, ref content.Value.Skills[index], level, isUse: false, lacksMana, shotRange, bonus);
            _usersSkills[key] = text;
            return text;
        }

        /// <param name="level">The level the character knows, below the last.</param>
        /// <param name="own">The lines with the skill's own range and hits, said while the content is missing.</param>
        private string UsersNext(ContentId skill, int level, int shotRange, SkillBonus bonus, string own)
        {
            var key = (skill, level, shotRange, bonus.Hits);
            if (_usersNext.TryGetValue(key, out string text))
            {
                return text;
            }

            if (!TryFindSkill(skill, out var content, out int index))
            {
                return own;
            }

            text = NextLevelOf(ref content.Value, ref content.Value.Skills[index], level + 1, shotRange, bonus);
            _usersNext[key] = text;
            return text;
        }

        /// <summary>The skill in the content there is now; false while that is missing.</summary>
        private bool TryFindSkill(ContentId skill, out BlobAssetReference<ContentBlob> content, out int index)
        {
            index = -1;
            content = _content.TryGetSingleton<ContentDatabase>(out var database) ? database.Blob : default;
            if (content.IsCreated)
            {
                index = content.Value.FindSkill(skill);
            }

            return index >= 0;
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

            _levels.Clear();
            _usersSkills.Clear();
            _usersNext.Clear();
            _heldEffects.Clear();
            _effectValues.Clear();
            _uses.Clear();
            _basicAttacks.Clear();
            _effects.Clear();
            _setSteps.Clear();
            _setOfItems.Clear();
            _setPieces.Clear();
            _needs.Clear();
            // First: the skills' effect lines read them.
            for (int i = 0; i < blob.Effects.Length; i++)
            {
                ref var effect = ref blob.Effects[i];
                var values = new EffectValues(effect.Modifiers.ToArray(), effect.HitAttackPercent, effect.HitMagicAttackPercent, effect.HitIntervalTicks, effect.IsTaunt, effect.IsStun);
                _effectValues[effect.Id] = values;
                _text.Clear();
                AppendEffect(values, "\n", FullPower);
                _effects[effect.Id] = _text.ToString();
            }

            for (int i = 0; i < blob.Skills.Length; i++)
            {
                ref var skill = ref blob.Skills[i];
                _levels[skill.Id] = LevelTextsOf(ref blob, ref skill);
                if (default(SkillRequirements).IsBound(ref skill))
                {
                    _needs[skill.Id] = NeedsOf(ref skill);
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
                    _uses[item.Id] = TextOf(ref blob, ref blob.Skills[skill], 1, isUse: true);
                }

                int basicAttack = item.BasicAttackSkillId.IsNone ? -1 : blob.FindSkill(item.BasicAttackSkillId);
                if (basicAttack >= 0)
                {
                    _basicAttacks[item.Id] = ShotOf(ref blob.Skills[basicAttack]);
                }
            }

            for (int i = 0; i < blob.Sets.Length; i++)
            {
                ref var set = ref blob.Sets[i];
                _setSteps[set.Id] = StepsOf(ref set);
                _setPieces[set.Id] = set.ItemIds.ToArray();
            }
        }

        /// <summary>
        /// "Shoots an arrow: 250% of physical attack, range 6, every 3 s": a bow's shot in its own words and by the skill's own
        /// numbers, before the holder's attack speed and shot range; the bake gives only bows one, and only a physical shot.
        /// </summary>
        private string ShotOf(ref SkillBlob shot)
        {
            ref var level = ref shot.AtLevel(1);
            var number = default(NumberText);
            _text.Clear();
            string words = _assets.ShotText(shot.Id);
            if (words.Length > 0)
            {
                default(RawText).AppendName(_text, words).Append(": ");
            }

            number.AppendWhole(_text, level.DamagePercent).Append("% of physical attack, range ");
            number.AppendTenths(_text, (long)math.round(level.Range * 10f)).Append(", every ");
            AppendSeconds(_text, level.CooldownTicks);
            return _text.ToString();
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
        private Needs NeedsOf(ref SkillBlob skill)
        {
            var texts = new string[(WeaponUnmet | ArmorUnmet) + 1];
            for (int unmet = 0; unmet < texts.Length; unmet++)
            {
                _text.Clear();
                if (skill.Weapons != WeaponType.None)
                {
                    AppendNeed("Weapon: ", (unmet & WeaponUnmet) != 0);
                    default(GearNames).AppendWeapons(_text, skill.Weapons);
                    CloseNeed((unmet & WeaponUnmet) != 0);
                }

                if (skill.Armors != ArmorType.None)
                {
                    AppendNeed("Armor: ", (unmet & ArmorUnmet) != 0);
                    default(GearNames).AppendArmors(_text, skill.Armors);
                    CloseNeed((unmet & ArmorUnmet) != 0);
                }

                texts[unmet] = _text.ToString();
            }

            return new Needs(skill.Weapons, skill.Armors, texts);
        }

        private void AppendNeed(string label, bool isUnmet)
        {
            NewLine();
            if (isUnmet)
            {
                _text.Append(Markup.Warning);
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

        /// <summary>Every level's texts of a skill: what it gives, its "Level 2" line and what the next level gives.</summary>
        private LevelTexts LevelTextsOf(ref ContentBlob blob, ref SkillBlob skill)
        {
            int count = skill.MaxLevel;
            var texts = new LevelTexts(skill.IsShot, values: new string[count], lackingMana: new string[count], titles: new string[count], next: new string[count]);
            for (int level = 1; level <= count; level++)
            {
                texts.Values[level - 1] = TextOf(ref blob, ref skill, level, isUse: false);
                texts.LackingMana[level - 1] = skill.AtLevel(level).ManaCost > 0 ? TextOf(ref blob, ref skill, level, isUse: false, lacksMana: true) : texts.Values[level - 1];
                texts.Titles[level - 1] = count > 1 ? $"{Markup.Level}Level {level}{ColorTag.End}" : string.Empty;
                texts.Next[level - 1] = count == 1 ? string.Empty : level == count ? $"{Markup.Level}Maximum level{ColorTag.End}" : NextLevelOf(ref blob, ref skill, level + 1);
            }

            return texts;
        }

        /// <summary>
        /// "Next level:", then the level's lines that differ from the previous level's, each written without what no level
        /// changes (an effect's duration and chance). A raise keeps its skill's shape (the bake refuses one that doesn't), so the
        /// two levels' lines stand in the same order.
        /// </summary>
        private string NextLevelOf(ref ContentBlob blob, ref SkillBlob skill, int level, int shotRange = 0, SkillBonus bonus = default)
        {
            _text.Clear();
            AppendLevel(ref blob, ref skill, level - 1, isUse: false, isWhole: false, shotRange: shotRange, bonus: bonus);
            string[] current = _text.ToString().Split('\n');
            _text.Clear();
            AppendLevel(ref blob, ref skill, level, isUse: false, isWhole: false, shotRange: shotRange, bonus: bonus);
            string[] next = _text.ToString().Split('\n');
            _text.Clear();
            _text.Append(Markup.Level).Append("Next level:").Append(ColorTag.End);
            for (int i = 0; i < next.Length; i++)
            {
                if (i >= current.Length || next[i] != current[i])
                {
                    _text.Append('\n').Append(next[i]);
                }
            }

            return _text.ToString();
        }

        /// <param name="isUse">A consumable's use: no damage, no reach but of one that raises the dead, and no colors (its item's text has its own).</param>
        /// <param name="lacksMana">What a use costs is in the warning color.</param>
        /// <param name="shotRange">Added to a shot's range, in tenths of a tile.</param>
        /// <param name="bonus">Added to the skill's hits and area.</param>
        private string TextOf(ref ContentBlob blob, ref SkillBlob skill, int level, bool isUse, bool lacksMana = false, int shotRange = 0, SkillBonus bonus = default)
        {
            var number = default(NumberText);
            _text.Clear();
            AppendLevel(ref blob, ref skill, level, isUse, isWhole: true, lacksMana, shotRange, bonus);
            int start = _text.Length;
            if (skill.InventorySlotBonus > 0)
            {
                number.AppendWhole(NewLine().Append("Inventory +"), skill.InventorySlotBonus).Append(" slots");
            }

            if (skill.AllowsDualWield)
            {
                NewLine().Append("A one-handed weapon fits the off hand.");
            }

            if (!skill.UpgradedSkillId.IsNone)
            {
                AppendUpgrade(ref skill, ref blob.Skills[blob.FindSkill(skill.UpgradedSkillId)]);
            }

            Paint(start, Markup.Gain, isUse);
            return _text.ToString();
        }

        /// <summary>
        /// What a level gives, a line each: a charge's run, a shot's words (SkillAsset.ShotText), whom an area hits, damage (with how many hits
        /// deal it), how far it pushes, heal, mana restore, resurrection, effect (at the level's strength), reach, that it is aimed
        /// by hand, then for a toggle how it works and what it drains, else what a use costs and its cooldown, then a passive's
        /// modifiers. Each line is in its kind's color (<see cref="Markup"/>).
        /// </summary>
        /// <param name="isUse">A consumable's use: no damage, no reach but of one that raises the dead, and no colors.</param>
        /// <param name="isWhole">
        /// With what no level changes: a charge's run, a shot's words, an area, several hits without damage, a push, that it is aimed, that a
        /// toggle stays on, and an effect's duration and chance. False for a next level's lines.
        /// </param>
        /// <param name="lacksMana">What a use costs is in the warning color.</param>
        /// <param name="shotRange">Added to a shot's range, in tenths of a tile.</param>
        /// <param name="bonus">Added to the skill's hits and area.</param>
        private void AppendLevel(ref ContentBlob blob, ref SkillBlob skill, int levelNumber, bool isUse, bool isWhole, bool lacksMana = false, int shotRange = 0, SkillBonus bonus = default)
        {
            ref var level = ref skill.AtLevel(levelNumber);
            int hits = skill.HitCount + bonus.Hits;
            int start = _text.Length;
            if (isWhole && !isUse && skill.IsCharge)
            {
                NewLine().Append("Rushes at the enemy");
            }

            string shotWords = isWhole && !isUse && skill.IsShot ? _assets.ShotText(skill.Id) : string.Empty;
            if (shotWords.Length > 0)
            {
                default(RawText).AppendName(NewLine(), shotWords);
            }

            if (isWhole && !isUse)
            {
                AppendArea(ref skill, skill.AreaRadiusWith(bonus.AreaRadius));
            }

            if (!isUse && level.Damages)
            {
                AppendDamage(ref skill, ref level, hits);
            }
            else if (isWhole && !isUse && hits > 1)
            {
                AppendHits(hits);
            }

            if (isWhole && skill.PushDistance > 0f)
            {
                default(NumberText).AppendTenths(NewLine().Append("Pushes "), (long)math.round(skill.PushDistance * 10f)).Append(" away");
            }

            if (level.Heals)
            {
                AppendHeal(ref level);
            }

            if (level.RestoresMana)
            {
                default(NumberText).AppendWhole(NewLine().Append("Restores "), level.ManaPercent).Append("% of maximum mana");
            }

            if (level.Revives)
            {
                default(NumberText).AppendWhole(NewLine().Append("Raises a dead member of the group with "), level.RevivePercent).Append("% of health and mana");
            }

            int effect = skill.EffectId.IsNone ? -1 : blob.FindEffect(skill.EffectId);
            if (effect >= 0)
            {
                AppendEffectLine(ref blob.Effects[effect], skill.EffectChancePermille, level.EffectPowerPercent, isWhole);
            }

            Paint(start, Markup.Gain, isUse);
            start = _text.Length;
            // The user of what raises the dead goes to the body, so a consumable names that range too.
            if (!isUse || skill.Target == SkillTarget.FallenAlly)
            {
                AppendReach(ref skill, levelNumber, shotRange);
                if (isWhole && IsAimedByHand(ref skill))
                {
                    NewLine().Append("Aimed with the mouse");
                }
            }

            if (isWhole && skill.IsToggle)
            {
                NewLine().Append("Stays on until switched off");
            }

            Paint(start, Markup.Use, isUse);
            start = _text.Length;
            // A next level's lines are compared by place, so they name a drain or a cost of 0 too when another level has one.
            if (level.ManaDrain > 0 || (!isWhole && skill.IsToggle))
            {
                default(NumberText).AppendHundredths(NewLine().Append("Drains "), level.ManaDrain).Append(" mana per second");
            }

            if (level.ManaCost > 0 || (!isWhole && CostsMana(ref skill)))
            {
                default(NumberText).AppendWhole(NewLine().Append("Costs "), level.ManaCost).Append(" mana");
            }

            Paint(start, lacksMana ? Markup.Warning : Markup.Mana, isUse);
            start = _text.Length;
            if (level.CooldownTicks > 0)
            {
                AppendSeconds(NewLine().Append("Cooldown "), level.CooldownTicks);
            }

            Paint(start, Markup.Cooldown, isUse);
            start = _text.Length;
            for (int i = 0; i < level.PassiveModifiers.Length; i++)
            {
                AppendModifier(level.PassiveModifiers[i], "\n");
            }

            Paint(start, Markup.Gain, isUse);
        }

        /// <summary>Colors the lines written from a place on, each by itself: a next level's lines are picked one by one.</summary>
        /// <param name="start">The text's length before them.</param>
        /// <param name="isUse">A consumable's use, which stays plain.</param>
        private void Paint(int start, string color, bool isUse)
        {
            if (isUse || _text.Length == start)
            {
                return;
            }

            // Past the break that ends the line before them.
            int first = _text[start] == '\n' ? start + 1 : start;
            _text.Insert(first, color).Replace("\n", $"{ColorTag.End}\n{color}", first, _text.Length - first).Append(ColorTag.End);
        }

        /// <summary>On any of its levels.</summary>
        private bool CostsMana(ref SkillBlob skill)
        {
            for (int level = 1; level <= skill.MaxLevel; level++)
            {
                if (skill.AtLevel(level).ManaCost > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// "Damage 150% of physical attack": each part the skill scales with, both on one line; its kind (which crit stats and
        /// speed it uses) in brackets only where it says more: a hybrid ("Damage 100% of physical attack + 50% of magic attack
        /// (magic)") or a single part of the other type ("Damage 100% of physical attack (magic)"). Of several hits "2 hits, each
        /// 100% of physical attack".
        /// </summary>
        private void AppendDamage(ref SkillBlob skill, ref SkillLevelBlob level, int hits)
        {
            bool isMagicKind = skill.Kind == SkillKind.Magic;
            bool hasMagic = level.MagicDamagePercent > 0;
            bool showsKind = (level.DamagePercent > 0 && hasMagic) || hasMagic != isMagicKind;
            if (hits > 1)
            {
                AppendHits(hits);
                _text.Append(", each ");
            }
            else
            {
                NewLine().Append("Damage ");
            }

            AppendAttackPercents(level.DamagePercent, level.MagicDamagePercent);

            if (showsKind)
            {
                _text.Append(" (").Append(isMagicKind ? "magic" : "physical").Append(')');
            }
        }

        private void AppendHits(int hits)
        {
            default(NumberText).AppendWhole(NewLine(), hits).Append(" hits");
        }

        /// <summary>
        /// "Blade storm: 1 more hit", "Power shot: also hits enemies within 1 of the target" or, for a skill with an area of its
        /// own, "Fireball: its area reaches 0.5 farther", then "Blade storm: becomes Double blade storm" for one that renames it, a
        /// line each; the skill by its own name, whoever reads it, since the lines say what is changed.
        /// </summary>
        private void AppendUpgrade(ref SkillBlob upgrade, ref SkillBlob upgraded)
        {
            string name = _assets.SkillName(upgraded.Id);
            var raw = default(RawText);
            var number = default(NumberText);
            if (upgrade.ExtraHits > 0)
            {
                number.AppendWhole(raw.AppendName(NewLine(), name).Append(": "), upgrade.ExtraHits).Append(upgrade.ExtraHits == 1 ? " more hit" : " more hits");
            }

            if (upgrade.ExtraAreaRadius > 0f)
            {
                bool hasArea = upgraded.AreaRadius > 0f;
                raw.AppendName(NewLine(), name).Append(hasArea ? ": its area reaches " : ": also hits enemies within ");
                number.AppendTenths(_text, (long)math.round(upgrade.ExtraAreaRadius * 10f)).Append(hasArea ? " farther" : " of the target");
            }

            string newName = _assets.UpgradedName(upgrade.Id);
            if (newName.Length > 0)
            {
                raw.AppendName(raw.AppendName(NewLine(), name).Append(": becomes "), newName);
            }
        }

        /// <summary>"Restores 30% of maximum health and 5 health and 150% of magic attack as health": only the parts it has.</summary>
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

            if (level.HealMagicPercent > 0)
            {
                if (level.HealPercent > 0 || level.HealAmount > 0)
                {
                    _text.Append(" and ");
                }

                number.AppendWhole(_text, level.HealMagicPercent).Append("% of magic attack as health");
            }
        }

        /// <summary>
        /// "Physical attack +20% for 10 s (50% chance)": what the effect does on one line, how long, and a debuff's base chance below 100%
        /// (before the target's resist; a buff always lands).
        /// </summary>
        /// <param name="isWhole">With the duration and the chance; false for a next level's line, which only says the strength.</param>
        private void AppendEffectLine(ref EffectBlob effect, int chancePermille, int powerPercent, bool isWhole)
        {
            int start = _text.Length;
            NewLine();
            int parts = _text.Length;
            AppendEffect(_effectValues[effect.Id], ", ", powerPercent);
            if (_text.Length == parts)
            {
                // It does nothing a line could say.
                _text.Length = start;
                return;
            }

            if (isWhole && effect.DurationTicks > 0)
            {
                AppendSeconds(_text.Append(" for "), effect.DurationTicks);
            }

            if (isWhole && effect.IsDebuff && chancePermille < Always)
            {
                default(NumberText).AppendPermilleAsPercent(_text.Append(" ("), chancePermille).Append(" chance)");
            }
        }

        /// <summary>
        /// That it stuns or taunts, each modifier and the damage over time ("40% of physical attack per second", "50% of magic
        /// attack every 3 s") at a strength (EffectRules, as a unit has them), apart by a separator.
        /// </summary>
        /// <param name="hitDamage">On a unit what a hit takes, written in place of the percents ("6 damage per second"); 0 elsewhere.</param>
        private void AppendEffect(in EffectValues effect, string separator, int powerPercent, int hitDamage = 0)
        {
            var rules = _rules;
            int start = _text.Length;
            if (effect.IsStun)
            {
                _text.Append("Can't do anything");
            }
            else if (effect.IsTaunt)
            {
                _text.Append("Attacks only the taunter");
            }

            for (int i = 0; i < effect.Modifiers.Length; i++)
            {
                AppendModifier(rules.ScaleModifier(effect.Modifiers[i], powerPercent), separator, start);
            }

            if (!effect.HasHits)
            {
                return;
            }

            Separate(separator, start);
            if (hitDamage > 0)
            {
                default(NumberText).AppendWhole(_text, hitDamage).Append(" damage");
            }
            else
            {
                AppendAttackPercents(HitPercentAt(effect.HitAttackPercent, powerPercent), HitPercentAt(effect.HitMagicAttackPercent, powerPercent));
            }

            if (effect.HitIntervalTicks == _ticksPerSecond)
            {
                _text.Append(" per second");
            }
            else
            {
                AppendSeconds(_text.Append(" every "), effect.HitIntervalTicks);
            }
        }

        /// <summary>A hit's percent of attack at a strength, at least 1 for a part it has, as its damage is at least 1.</summary>
        private int HitPercentAt(int percent, int powerPercent)
        {
            return percent > 0 ? math.max(1, _rules.ScaleByPower(percent, powerPercent)) : 0;
        }

        /// <summary>"100% of physical attack + 50% of magic attack": each part above 0.</summary>
        private void AppendAttackPercents(int physical, int magic)
        {
            var number = default(NumberText);
            if (physical > 0)
            {
                number.AppendWhole(_text, physical).Append("% of physical attack");
            }

            if (physical > 0 && magic > 0)
            {
                _text.Append(" + ");
            }

            if (magic > 0)
            {
                number.AppendWhole(_text, magic).Append("% of magic attack");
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
                stat.AppendAmount(_text.Append(isWhole ? NoBreak : "").Append(stat.Name).Append(' '), modifier.Flat, isPercent: false, PerInterval);
                _text.Append(isWhole ? NoBreakEnd : "");
            }

            if (modifier.Percent != 0)
            {
                Separate(separator, start);
                stat.AppendAmount(_text.Append(isWhole ? NoBreak : "").Append(stat.Name).Append(' '), modifier.Percent, isPercent: true, PerInterval);
                _text.Append(isWhole ? NoBreakEnd : "");
            }
        }

        /// <summary>
        /// By hand its slot is pressed first and the player points then: at a place, an enemy, an ally or a body. Nobody has a basic
        /// attack in a slot: it goes by an order.
        /// </summary>
        private bool IsAimedByHand(ref SkillBlob skill)
        {
            return !skill.IsPassive && !skill.IsBasicAttack && (skill.IsAimed || skill.TakesNamedUnit || skill.Target == SkillTarget.FallenAlly);
        }

        /// <summary>"Range 0.5" for an enemy or an ally, "Range 2 to 6" with a minimum, "Radius 20" for the group, nothing for oneself; how far, as the simulation reaches.</summary>
        /// <param name="shotRange">The user's, in tenths of a tile: only a shot has it.</param>
        private void AppendReach(ref SkillBlob skill, int level, int shotRange)
        {
            if (skill.IsPassive || skill.Target == SkillTarget.Self)
            {
                return;
            }

            NewLine().Append(skill.Target == SkillTarget.Group || skill.Target == SkillTarget.EnemiesAround ? "Radius " : "Range ");
            var reach = _combat.ReachOf(ref skill, level, new StatBlock { ShotRange = shotRange });
            if (reach.MinRange > 0f)
            {
                default(NumberText).AppendTenths(_text, (long)math.round(reach.MinRange * 10f)).Append(" to ");
            }

            default(NumberText).AppendTenths(_text, (long)math.round(reach.Range * 10f));
            if (skill.Target == SkillTarget.EnemiesInCone)
            {
                default(NumberText).AppendWhole(_text.Append(", "), skill.ConeAngle).Append(" degrees wide");
            }
        }

        /// <summary>
        /// "Hits every enemy around", "Hits every enemy in front" or "Hits every enemy within 1.5 of the target", and "Up to 5
        /// targets" with a cap; nothing for a skill without an area.
        /// </summary>
        /// <param name="radius">Around the target; 0 for none.</param>
        private void AppendArea(ref SkillBlob skill, float radius)
        {
            if (skill.Target == SkillTarget.EnemiesAround)
            {
                NewLine().Append("Hits every enemy around");
            }
            else if (skill.Target == SkillTarget.EnemiesInCone)
            {
                NewLine().Append("Hits every enemy in front");
            }
            else if (radius > 0f)
            {
                default(NumberText).AppendTenths(NewLine().Append("Hits every enemy within "), (long)math.round(radius * 10f)).Append(" of the target");
            }

            if (skill.MaxTargets > 0)
            {
                default(NumberText).AppendWhole(NewLine().Append("Up to "), skill.MaxTargets).Append(" targets");
            }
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

        /// <summary>
        /// A skill's texts by level, index 0 = level 1: what it gives, the same with its cost in the warning color, its level
        /// line and what the next level gives.
        /// </summary>
        private readonly struct LevelTexts
        {
            /// <summary>Whether it reaches as far as its user shoots, so that its text depends on the user.</summary>
            public readonly bool IsShot;
            public readonly string[] Values;
            public readonly string[] LackingMana;
            public readonly string[] Titles;
            public readonly string[] Next;

            public LevelTexts(bool isShot, string[] values, string[] lackingMana, string[] titles, string[] next)
            {
                IsShot = isShot;
                Values = values;
                LackingMana = lackingMana;
                Titles = titles;
                Next = next;
            }

            /// <summary>
            /// The level cut into 1…the maximum, as an index: the arrays are MaxLevel long, written from the blob, so this is
            /// SkillBlob.ClampLevel's range; the facts keep no blob to call it on (a re-bake disposes it), only these texts.
            /// </summary>
            public int IndexOf(int level)
            {
                return math.clamp(level, 1, Values.Length) - 1;
            }
        }

        /// <summary>An effect's own values, as its asset has them.</summary>
        private readonly struct EffectValues
        {
            public readonly StatModifier[] Modifiers;
            public readonly int HitAttackPercent;
            public readonly int HitMagicAttackPercent;
            public readonly int HitIntervalTicks;
            public readonly bool IsTaunt;
            public readonly bool IsStun;

            public EffectValues(StatModifier[] modifiers, int hitAttackPercent, int hitMagicAttackPercent, int hitIntervalTicks, bool isTaunt, bool isStun)
            {
                Modifiers = modifiers;
                HitAttackPercent = hitAttackPercent;
                HitMagicAttackPercent = hitMagicAttackPercent;
                HitIntervalTicks = hitIntervalTicks;
                IsTaunt = isTaunt;
                IsStun = isStun;
            }

            public bool HasHits => HitAttackPercent > 0 || HitMagicAttackPercent > 0;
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
