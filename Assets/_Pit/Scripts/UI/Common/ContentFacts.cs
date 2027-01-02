using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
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
    /// What each skill (on each of its levels), consumable, effect, weapon's own basic attack and armor set's step gives,
    /// written from the baked content a line each, for the tooltips and the item card, and which items each set holds. The texts are built
    /// when the content changes, so a tooltip only looks one up. Two are written when first asked for, then kept until the
    /// content changes: an effect's at a strength other than its own, from the values kept here, and, reading the content
    /// singleton, a skill's with what a character brings to it (its shot range, its upgrades). Stats are named and
    /// written as the stats window has them (<see cref="UiConfig.StatLines"/>).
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
        // The field font has its glyph.
        private const char NoBreakSpace = '\u00A0';

        // The damage types, by the attack a part scales with.
        private const string PhysicalDamage = "Physical damage ";
        private const string MagicDamage = "Magic damage ";

        private readonly UiConfig _config;
        // Only for the content's words: an upgraded skill's name, its own and the one an upgrade gives it.
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly EntityQuery _simConfig;
        private readonly EntityQuery _effectRules;
        private readonly EntityQuery _combatRules;
        private readonly EntityQuery _regenRules;
        private readonly EntityQuery _statRules;
        private readonly Dictionary<ContentId, string> _uses = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _basicAttacks = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _effects = new Dictionary<ContentId, string>();
        // Each skill's texts by level (index 0 = level 1).
        private readonly Dictionary<ContentId, LevelTexts> _levels = new Dictionary<ContentId, LevelTexts>();
        // A skill's text with a character's shot range and upgrades in it: written when first asked for, then kept.
        private readonly Dictionary<(ContentId Skill, int Level, bool LacksMana, int ShotRange, SkillBonus Bonus), string> _usersSkills = new Dictionary<(ContentId Skill, int Level, bool LacksMana, int ShotRange, SkillBonus Bonus), string>();
        // Each effect's modifiers and damage over time, kept from the blob for the texts at other strengths.
        private readonly Dictionary<ContentId, EffectValues> _effectValues = new Dictionary<ContentId, EffectValues>();
        // An effect's text as a unit has it, other than its own: written when first asked for, then kept.
        private readonly Dictionary<(ContentId Effect, int PowerPercent, int HitDamage), string> _heldEffects = new Dictionary<(ContentId Effect, int PowerPercent, int HitDamage), string>();
        private readonly Dictionary<ContentId, (int Pieces, string Text)[]> _setSteps = new Dictionary<ContentId, (int Pieces, string Text)[]>();
        // The sets' membership, from the blob as their steps are: each set item's first set, each set's items.
        private readonly Dictionary<ContentId, ContentId> _firstSets = new Dictionary<ContentId, ContentId>();
        private readonly Dictionary<ContentId, ContentId[]> _setPieces = new Dictionary<ContentId, ContentId[]>();
        // Only the skills that need a type.
        private readonly Dictionary<ContentId, Needs> _needs = new Dictionary<ContentId, Needs>();
        private readonly Dictionary<StatType, StatLine> _stats = new Dictionary<StatType, StatLine>();
        private readonly Dictionary<StatType, string> _baseStats = new Dictionary<StatType, string>();
        private readonly StringBuilder _text = new StringBuilder();
        // The content query's order version at the last build: a re-bake replaces the content entity.
        private int? _contentVersion;
        private int _ticksPerSecond;
        private int _regenIntervalTicks;
        private int _toggleWakePercent;
        private StatRules _readStatRules;
        // How an effect's strength scales its values, as the simulation scales them; read with the content.
        private EffectRules _rules;
        // How far a skill reaches, as the simulation reaches; read with the content.
        private CombatRules _combat;

        public ContentFacts(World world, UiConfig config, ContentAssetIndex assets)
        {
            _config = config;
            _assets = assets;
            Markup = new LineMarkup(config);
            // Owned by the world and disposed with it.
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _simConfig = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            _effectRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EffectRules>());
            _combatRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
            _regenRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<RegenRules>());
            _statRules = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>());
        }

        /// <summary>
        /// Rebuilds the texts when the content entity, the tick rate, the regeneration step or the toggles' waking share
        /// changed since the last build, the base stats' when the stat rules did; while the content is missing, as during a subscene's re-bake, it keeps what it has.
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
                || !_statRules.TryGetSingleton<StatRules>(out var statRules)
                || !content.Blob.IsCreated)
            {
                return;
            }

            if (_contentVersion == null || !statRules.Equals(_readStatRules))
            {
                _readStatRules = statRules;
                BuildBaseStats(statRules);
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

        /// <summary>The colors of a skill's and an item's lines.</summary>
        public LineMarkup Markup { get; }

        /// <summary>How a character's regeneration ends, by the regeneration step's length: " / 5 s", for the stats window.</summary>
        public string PerInterval { get; private set; } = "";

        /// <summary>What a sleeping toggle waits for, by RegenRules: "Asleep: wakes at 30% mana", in <see cref="Markup"/>'s color.</summary>
        public string AsleepToggle { get; private set; } = "";

        /// <summary>
        /// What a base stat is and what every point of it does ("Physical attack 3%"), by StatRules, for the stats window's
        /// tooltip; empty for any other stat and before the content is read.
        /// </summary>
        public string BaseStat(StatType stat) => _baseStats.TryGetValue(stat, out string text) ? text : string.Empty;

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

        /// <summary>What using an item gives, each line in its kind's color (<see cref="Markup"/>); empty for an item without a use skill.</summary>
        public string Use(ContentId item) => Find(_uses, item);

        /// <summary>How the basic attack an item gives whoever holds it goes (a bow's shot, a spear's blow): its range in a skill's line, before the holder's shot range; empty for an item without one.</summary>
        public string BasicAttack(ContentId item) => Find(_basicAttacks, item);

        /// <summary>
        /// What a skill needs, a line for its weapons ("Weapon: sword, axe", "Weapon: one-handed sword in each hand") and one for its armor ("Armor: heavy"); a line
        /// the gear doesn't meet (SkillRequirements) in <see cref="UiConfig.WarningColor"/>. Empty for a skill that needs nothing.
        /// </summary>
        public string Requirements(ContentId skill, GearTypes gear)
        {
            if (!_needs.TryGetValue(skill, out var needs))
            {
                return string.Empty;
            }

            var requirements = default(SkillRequirements);
            int unmet = (requirements.IsWeaponMet(needs.Weapons, needs.NeedsPair, gear) ? 0 : WeaponUnmet) | (requirements.IsArmorMet(needs.Armors, gear.Worn) ? 0 : ArmorUnmet);
            return needs.Texts[unmet];
        }

        /// <summary>What an effect does, without its duration; empty for an unknown one.</summary>
        public string Effect(ContentId effect) => Find(_effects, effect);

        /// <summary>
        /// What an effect does on a unit, without its duration: each modifier part at its strength (ActiveEffect.PowerPercent,
        /// EffectRules.ScaleModifier) and the damage over time in whole points of health (RosterEffect.HitDamage; 0 for an
        /// effect without it); empty for an unknown one. A text is written the first time it is asked for, then kept until the content changes.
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
        /// A set's steps, "2 pieces: Physical defense +1", each with its piece count (<see cref="WornSets.IsReached"/> takes it), in
        /// the baked order; empty for an unknown set. For the card, which reads markup: each modifier is kept whole on a line
        /// (&lt;nobr&gt;), so a step wraps between them.
        /// </summary>
        public IReadOnlyList<(int Pieces, string Text)> SetSteps(ContentId set)
        {
            return _setSteps.TryGetValue(set, out var steps) ? steps : System.Array.Empty<(int Pieces, string Text)>();
        }

        /// <summary>Whether the item is in a set (<see cref="ItemBlob.SetIds"/>).</summary>
        public bool IsSetPiece(ContentId item) => _firstSets.ContainsKey(item);

        /// <summary>
        /// The set an item's text shows beside this gear (<see cref="WornSets.SetOf"/>), its first while the content is missing; false for
        /// an item of no set.
        /// </summary>
        public bool TryGetSetOf(ContentId item, in WornSets worn, out ContentId set)
        {
            if (!_firstSets.TryGetValue(item, out set))
            {
                return false;
            }

            var content = _content.TryGetSingleton<ContentDatabase>(out var database) ? database.Blob : default;
            int index = content.IsCreated ? content.Value.FindItem(item) : -1;
            set = index >= 0 ? worn.SetOf(ref content.Value.Items[index], ref content.Value) : set;
            return !set.IsNone;
        }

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

            text = TextOf(ref content.Value, ref content.Value.Skills[index], level, TextPlace.Skill, lacksMana, shotRange, bonus);
            _usersSkills[key] = text;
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

        private void BuildBaseStats(in StatRules rules)
        {
            _baseStats.Clear();
            foreach (var baseLine in _config.StatLines)
            {
                if (!default(BaseStatBlock).Holds(baseLine.Stat))
                {
                    continue;
                }

                _text.Clear().Append(baseLine.Description);
                bool hasShare = false;
                foreach (var line in _config.StatLines)
                {
                    if (!rules.TryFindBaseStat(line.Stat, out var baseStat, out int permille) || baseStat != baseLine.Stat || permille == 0)
                    {
                        continue;
                    }

                    if (!hasShare)
                    {
                        hasShare = true;
                        default(NumberText).AppendWhole(NewLine().Append("Each point above "), rules.NeutralBaseStat).Append(" adds, each below takes away (of total):");
                    }

                    default(NumberText).AppendPermilleAsPercent(NewLine().Append(line.Name).Append(' '), permille);
                }

                _baseStats[baseLine.Stat] = _text.ToString();
            }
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
            _heldEffects.Clear();
            _effectValues.Clear();
            _uses.Clear();
            _basicAttacks.Clear();
            _effects.Clear();
            _setSteps.Clear();
            _firstSets.Clear();
            _setPieces.Clear();
            _needs.Clear();
            // First: the skills' effect lines read them.
            for (int i = 0; i < blob.Effects.Length; i++)
            {
                ref var effect = ref blob.Effects[i];
                var values = new EffectValues(effect.Modifiers.ToArray(), effect.HitAttackPercent, effect.HitMagicAttackPercent, effect.HitIntervalTicks, effect.HitsHeal, effect.IsTaunt, effect.IsStun, ShotsOf(ref blob, effect.LaunchedSkillId));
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
                if (item.SetIds.Length > 0)
                {
                    _firstSets[item.Id] = item.SetIds[0];
                }

                int skill = item.UseSkillId.IsNone ? -1 : blob.FindSkill(item.UseSkillId);
                if (skill >= 0)
                {
                    _uses[item.Id] = TextOf(ref blob, ref blob.Skills[skill], 1, TextPlace.ItemUse);
                }

                int basicAttack = item.BasicAttackSkillId.IsNone ? -1 : blob.FindSkill(item.BasicAttackSkillId);
                if (basicAttack >= 0)
                {
                    _basicAttacks[item.Id] = TextOf(ref blob, ref blob.Skills[basicAttack], 1, TextPlace.ItemBasicAttack);
                }
            }

            for (int i = 0; i < blob.Sets.Length; i++)
            {
                ref var set = ref blob.Sets[i];
                _setSteps[set.Id] = StepsOf(ref set);
                _setPieces[set.Id] = set.ItemIds.ToArray();
            }
        }

        /// <summary>"2 pieces: Physical defense +1", "4 pieces: Magic defense +1, Max health +10", each modifier in &lt;nobr&gt;.</summary>
        private (int Pieces, string Text)[] StepsOf(ref SetBlob set)
        {
            var steps = new (int Pieces, string Text)[set.Steps.Length];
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

                steps[s] = (step.Pieces, _text.ToString());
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
                    if (skill.NeedsPair)
                    {
                        _text.Append(" in each hand");
                    }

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

            return new Needs(skill.Weapons, skill.NeedsPair, skill.Armors, texts);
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

        /// <summary>Every level's texts of a skill: what it gives, and its "Level 2" line.</summary>
        private LevelTexts LevelTextsOf(ref ContentBlob blob, ref SkillBlob skill)
        {
            int count = skill.MaxLevel;
            var texts = new LevelTexts(skill.IsShot, values: new string[count], lackingMana: new string[count], titles: new string[count]);
            for (int level = 1; level <= count; level++)
            {
                texts.Values[level - 1] = TextOf(ref blob, ref skill, level, TextPlace.Skill);
                texts.LackingMana[level - 1] = skill.AtLevel(level).ManaCost > 0 ? TextOf(ref blob, ref skill, level, TextPlace.Skill, lacksMana: true) : texts.Values[level - 1];
                texts.Titles[level - 1] = count > 1 ? $"{Markup.Level}Level {level}{ColorTag.End}" : string.Empty;
            }

            return texts;
        }

        /// <param name="place">Where the text stands (<see cref="TextPlace"/>).</param>
        /// <param name="lacksMana">What a use costs is in the warning color.</param>
        /// <param name="shotRange">Added to a shot's range, in tenths of a tile.</param>
        /// <param name="bonus">What its working upgrades add: hits, area, an effect.</param>
        private string TextOf(ref ContentBlob blob, ref SkillBlob skill, int level, TextPlace place, bool lacksMana = false, int shotRange = 0, SkillBonus bonus = default)
        {
            var number = default(NumberText);
            _text.Clear();
            AppendLevel(ref blob, ref skill, level, place, lacksMana, shotRange, bonus);
            int start = _text.Length;
            if (skill.InventorySlotBonus > 0)
            {
                number.AppendWhole(NewLine().Append("Inventory +"), skill.InventorySlotBonus).Append(" slots");
            }

            if (skill.PairedWeapons != WeaponType.None)
            {
                default(GearNames).AppendWeapons(NewLine().Append("A second weapon fits the off hand: "), skill.PairedWeapons).Append('.');
            }

            if (skill.ShieldBeside != WeaponType.None)
            {
                default(GearNames).AppendWeapons(NewLine().Append("A shield fits the off hand beside: "), skill.ShieldBeside).Append('.');
            }

            if (skill.ParryChancePermille > 0)
            {
                number.AppendPermilleAsPercent(NewLine().Append("Parries a blow ("), skill.ParryChancePermille).Append(" chance)");
            }

            if (skill.CounterChancePermille > 0)
            {
                number.AppendPermilleAsPercent(NewLine().Append("Strikes back after a parry ("), skill.CounterChancePermille).Append(" chance)");
            }

            if (!skill.UpgradedSkillId.IsNone)
            {
                AppendUpgrade(ref blob, ref skill, ref blob.Skills[blob.FindSkill(skill.UpgradedSkillId)]);
            }

            Paint(start, Markup.Gain);
            return _text.ToString();
        }

        /// <summary>
        /// What a level gives, a line each: whom an area hits, damage (with how many hits deal it), how far it pushes, heal (and for
        /// how many wounded autobattle waits), mana restore (and when autobattle keeps the mana), resurrection, effect (at the
        /// level's strength; then an upgrade's) and how long it lasts, reach, what a toggle drains or a use costs, that
        /// autobattle doesn't switch a toggle, how long it is cast, its cooldown, then a passive's modifiers. That it shoots or is
        /// aimed (Yura, 2026-12-26), rushes or stays on is not said. Each line is in its kind's color (<see cref="Markup"/>).
        /// </summary>
        /// <param name="place">Where the text stands (<see cref="TextPlace"/>).</param>
        /// <param name="lacksMana">What a use costs is in the warning color.</param>
        /// <param name="shotRange">Added to a shot's range, in tenths of a tile.</param>
        /// <param name="bonus">What its working upgrades add: hits, area, an effect.</param>
        private void AppendLevel(ref ContentBlob blob, ref SkillBlob skill, int levelNumber, TextPlace place, bool lacksMana, int shotRange, SkillBonus bonus)
        {
            ref var level = ref skill.AtLevel(levelNumber);
            int hits = skill.HitCount + bonus.Hits;
            int start = _text.Length;
            if (place == TextPlace.Skill)
            {
                AppendArea(ref skill, skill.AreaRadiusWith(bonus.AreaRadius));
                AppendHits(ref level, hits);
            }

            if (skill.PushDistance > 0f)
            {
                default(NumberText).AppendTenths(NewLine().Append("Pushes "), (long)math.round(skill.PushDistance * 10f)).Append(" away");
            }

            if (level.Heals)
            {
                AppendHeal(ref level);
                if (skill.LeastInNeed > 1)
                {
                    default(NumberText).AppendWhole(NewLine().Append("On autobattle waits for "), skill.LeastInNeed).Append(" wounded");
                }
            }

            if (level.RestoresMana)
            {
                AppendManaRestore(ref level);
                if (skill.Target == SkillTarget.Ally && level.ManaCost > 0)
                {
                    NewLine().Append("On autobattle waits while its user's mana is below the threshold");
                }
            }

            if (level.Revives)
            {
                default(NumberText).AppendWhole(NewLine().Append("Raises a dead member of the group with "), level.RevivePercent).Append("% of health and mana");
            }

            Paint(start, Markup.Gain);
            AppendEffectAndDuration(ref blob, skill.EffectId, skill.EffectChancePermille, level.EffectPowerPercent);
            int upgrade = bonus.EffectUpgradeId.IsNone ? -1 : blob.FindSkill(bonus.EffectUpgradeId);
            if (upgrade >= 0)
            {
                ref var adding = ref blob.Skills[upgrade];
                AppendEffectAndDuration(ref blob, adding.ExtraEffectId, adding.EffectChancePermille, adding.AtLevel(1).EffectPowerPercent);
            }

            start = _text.Length;
            // An item names it where it matters: its holder's basic attack, a shot, and what raises the dead, whose user goes to the body.
            if (place != TextPlace.ItemUse || skill.IsShot || skill.Target == SkillTarget.FallenAlly)
            {
                AppendReach(ref skill, levelNumber, shotRange);
            }

            Paint(start, Markup.Use);
            start = _text.Length;
            if (level.ManaDrain > 0)
            {
                default(NumberText).AppendHundredths(NewLine().Append("Drains "), level.ManaDrain).Append(" mana per second");
            }

            if (level.ManaCost > 0)
            {
                default(NumberText).AppendWhole(NewLine().Append("Costs "), level.ManaCost).Append(" mana");
            }

            Paint(start, lacksMana ? Markup.Warning : Markup.Mana);
            start = _text.Length;
            if (skill.IsToggle)
            {
                NewLine().Append("Autobattle doesn't switch it");
            }

            Paint(start, Markup.Use);
            start = _text.Length;
            // The base time, whatever the user's speeds (Yura, 2026-12-29). A charge's would hide the run before its blow.
            if (place == TextPlace.Skill && skill.ImpactTicks > 0 && !skill.IsCharge)
            {
                AppendSeconds(NewLine().Append("Cast "), skill.ImpactTicks);
            }

            if (level.CooldownTicks > 0 && place != TextPlace.ItemBasicAttack)
            {
                AppendSeconds(NewLine().Append("Cooldown "), level.CooldownTicks);
            }

            Paint(start, Markup.Cooldown);
            start = _text.Length;
            for (int i = 0; i < level.PassiveModifiers.Length; i++)
            {
                AppendModifier(level.PassiveModifiers[i], "\n");
            }

            Paint(start, Markup.Gain);
        }

        /// <summary>What the shots an effect launches do; none for an effect that launches nothing.</summary>
        private ShotValues ShotsOf(ref ContentBlob blob, ContentId launchedSkill)
        {
            int index = launchedSkill.IsNone ? -1 : blob.FindSkill(launchedSkill);
            if (index < 0)
            {
                return default;
            }

            ref var skill = ref blob.Skills[index];
            ref var level = ref skill.AtLevel(1);
            return new ShotValues(skill.HitCount, level.DamagePercent, level.MagicDamagePercent, level.CooldownTicks, level.Range);
        }

        /// <summary>What an effect does and, below, how long it lasts, each in its color; nothing for none, or for one that does nothing a line could say.</summary>
        private void AppendEffectAndDuration(ref ContentBlob blob, ContentId effectId, int chancePermille, int powerPercent)
        {
            int index = effectId.IsNone ? -1 : blob.FindEffect(effectId);
            int start = _text.Length;
            if (index < 0 || !TryAppendEffectLine(ref blob.Effects[index], chancePermille, powerPercent))
            {
                return;
            }

            Paint(start, Markup.Gain);
            start = _text.Length;
            if (blob.Effects[index].DurationTicks > 0)
            {
                AppendSeconds(NewLine().Append("Duration "), blob.Effects[index].DurationTicks);
            }

            Paint(start, Markup.Duration);
        }

        /// <summary>Colors the lines written from a place on, each inside its own tag.</summary>
        /// <param name="start">The text's length before them.</param>
        private void Paint(int start, string color)
        {
            if (_text.Length == start)
            {
                return;
            }

            // Past the break that ends the line before them.
            int first = _text[start] == '\n' ? start + 1 : start;
            _text.Insert(first, color).Replace("\n", $"{ColorTag.End}\n{color}", first, _text.Length - first).Append(ColorTag.End);
        }

        /// <summary>
        /// "Physical damage 150%" and "Magic damage 50%", a line for each attack the skill scales with, of several hits "Physical
        /// damage 2 x 100%"; "2 hits" when they deal none, and no line for a single one without damage.
        /// </summary>
        private void AppendHits(ref SkillLevelBlob level, int hits)
        {
            if (!level.Damages)
            {
                if (hits > 1)
                {
                    default(NumberText).AppendWhole(NewLine(), hits).Append(" hits");
                }

                return;
            }

            if (level.DamagePercent > 0)
            {
                NewLine();
                AppendDamage(PhysicalDamage, level.DamagePercent, hits);
            }

            if (level.MagicDamagePercent > 0)
            {
                NewLine();
                AppendDamage(MagicDamage, level.MagicDamagePercent, hits);
            }
        }

        /// <summary>"Physical damage 150%", of several hits "Physical damage 2 x 100%".</summary>
        private void AppendDamage(string type, int percent, int hits = 1)
        {
            var number = default(NumberText);
            _text.Append(type);
            if (hits > 1)
            {
                number.AppendWhole(_text, hits).Append(" x ");
            }

            number.AppendWhole(_text, percent).Append('%');
        }

        /// <summary>
        /// "Blade storm: 1 more hit", "Power shot: also hits enemies within 1 of the target" or, for a skill with an area of its
        /// own, "Fireball: its area reaches 0.5 farther", then the effect it adds, "Fireball: Magic damage 20% per second for 5 s",
        /// and "Blade storm: becomes Double blade storm" for one that renames it, a line each; the skill by its own name, whoever
        /// reads it, since the lines say what is changed.
        /// </summary>
        private void AppendUpgrade(ref ContentBlob blob, ref SkillBlob upgrade, ref SkillBlob upgraded)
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

            if (!upgrade.ExtraEffectId.IsNone)
            {
                ref var effect = ref blob.Effects[blob.FindEffect(upgrade.ExtraEffectId)];
                if (TryAppendEffectLine(ref effect, upgrade.EffectChancePermille, upgrade.AtLevel(1).EffectPowerPercent, name) && effect.DurationTicks > 0)
                {
                    AppendSeconds(_text.Append(" for "), effect.DurationTicks, NoBreakSpace);
                }
            }

            string newName = _assets.UpgradedName(upgrade.Id);
            if (newName.Length > 0)
            {
                raw.AppendName(raw.AppendName(NewLine(), name).Append(": becomes "), newName);
            }
        }

        /// <summary>"Restores 20% of maximum mana and 5 mana": only the parts it has.</summary>
        private void AppendManaRestore(ref SkillLevelBlob level)
        {
            var number = default(NumberText);
            NewLine().Append("Restores ");
            if (level.ManaPercent > 0)
            {
                number.AppendWhole(_text, level.ManaPercent).Append("% of maximum mana");
            }

            if (level.ManaPercent > 0 && level.ManaAmount > 0)
            {
                _text.Append(" and ");
            }

            if (level.ManaAmount > 0)
            {
                number.AppendWhole(_text, level.ManaAmount).Append(" mana");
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
                number.AppendWhole(_text, default(ShownPoints).Amount(level.HealAmount)).Append(" health");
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
        /// "Physical defense -2 (50% chance)": what the effect does on one line, and a debuff's base chance below 100% (before the
        /// target's resist; a buff always lands). False, with no line, for one that does nothing a line could say.
        /// </summary>
        /// <param name="ofSkill">Whose effect it is, before the rest as "Fireball: "; none where the text is that skill's own.</param>
        private bool TryAppendEffectLine(ref EffectBlob effect, int chancePermille, int powerPercent, string? ofSkill = null)
        {
            int start = _text.Length;
            NewLine();
            if (ofSkill != null)
            {
                default(RawText).AppendName(_text, ofSkill).Append(": ");
            }

            int parts = _text.Length;
            AppendEffect(_effectValues[effect.Id], ", ", powerPercent);
            if (_text.Length == parts)
            {
                _text.Length = start;
                return false;
            }

            if (effect.IsDebuff && chancePermille < Always)
            {
                default(NumberText).AppendPermilleAsPercent(_text.Append(" ("), chancePermille).Append(" chance)");
            }

            return true;
        }

        /// <summary>
        /// That it stuns or taunts, each modifier, what its shots deal ("Magic damage 3 x 50% every 3 s at enemies within 5") and the
        /// damage over time ("Physical damage 40% per second", "Magic damage 50% every 3 s") or the healing ("Restores 35% of magic
        /// attack as health every 2 s") at a strength (EffectRules, as a unit has them), apart by a separator.
        /// </summary>
        /// <param name="hitDamage">On a unit what a hit takes or gives, written in place of the percents ("Physical damage 6 per second"); 0 elsewhere.</param>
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

            AppendShots(PhysicalDamage, effect.Shots, effect.Shots.AttackPercent, separator, start, powerPercent);
            AppendShots(MagicDamage, effect.Shots, effect.Shots.MagicAttackPercent, separator, start, powerPercent);
            if (!effect.HasHits)
            {
                return;
            }

            if (hitDamage > 0)
            {
                Separate(separator, start);
                AppendHeldHit(effect, hitDamage);
                AppendInterval(effect.HitIntervalTicks);
                return;
            }

            AppendHitPart(PhysicalDamage, "physical attack", effect, effect.HitAttackPercent, separator, start, powerPercent);
            AppendHitPart(MagicDamage, "magic attack", effect, effect.HitMagicAttackPercent, separator, start, powerPercent);
        }

        /// <summary>"Physical damage 6"; "6 damage" for an effect of both attacks, whose hit is one number; "Restores 7 health" for one that heals.</summary>
        private void AppendHeldHit(in EffectValues effect, int hitDamage)
        {
            var number = default(NumberText);
            if (effect.HitsHeal)
            {
                number.AppendWhole(_text.Append("Restores "), hitDamage).Append(" health");
                return;
            }

            if (effect.HitAttackPercent > 0 && effect.HitMagicAttackPercent > 0)
            {
                number.AppendWhole(_text, hitDamage).Append(" damage");
                return;
            }

            number.AppendWhole(_text.Append(effect.HitAttackPercent > 0 ? PhysicalDamage : MagicDamage), hitDamage);
        }

        /// <summary>One attack's part of the damage or the healing over time, "Physical damage 40% per second"; nothing for a part of 0.</summary>
        private void AppendHitPart(string type, string attack, in EffectValues effect, int percent, string separator, int start, int powerPercent)
        {
            if (percent == 0)
            {
                return;
            }

            Separate(separator, start);
            if (effect.HitsHeal)
            {
                default(NumberText).AppendWhole(_text.Append("Restores "), HitPercentAt(percent, powerPercent)).Append("% of ").Append(attack).Append(" as health");
            }
            else
            {
                AppendDamage(type, HitPercentAt(percent, powerPercent));
            }

            AppendInterval(effect.HitIntervalTicks);
        }

        /// <summary>One attack's part of what the effect's shots deal, how often each is back and how far they reach; nothing for a part of 0.</summary>
        private void AppendShots(string type, in ShotValues shots, int percent, string separator, int start, int powerPercent)
        {
            if (percent > 0)
            {
                Separate(separator, start);
                AppendDamage(type, HitPercentAt(percent, powerPercent), shots.Count);
                AppendInterval(shots.BackTicks);
                default(NumberText).AppendTenths(_text.Append(" at enemies within "), (long)math.round(shots.Range * 10f));
            }
        }

        private void AppendInterval(int ticks)
        {
            if (ticks == _ticksPerSecond)
            {
                _text.Append(" per second");
            }
            else
            {
                AppendSeconds(_text.Append(" every "), ticks, NoBreakSpace);
            }
        }

        /// <summary>A hit's percent of attack at a strength, at least 1, as its damage is at least 1.</summary>
        private int HitPercentAt(int percent, int powerPercent)
        {
            return math.max(1, _rules.ScaleByPower(percent, powerPercent));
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
        /// <param name="space">Before the unit: <see cref="NoBreakSpace"/> inside a sentence, which may wrap there.</param>
        private void AppendSeconds(StringBuilder text, int ticks, char space = ' ')
        {
            long perSecond = math.max(1, _ticksPerSecond);
            default(NumberText).AppendTenths(text, (ticks * 10L + perSecond / 2) / perSecond).Append(space).Append('s');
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
        /// A skill's texts by level, index 0 = level 1: what it gives, the same with its cost in the warning color, and its level
        /// line.
        /// </summary>
        private readonly struct LevelTexts
        {
            /// <summary>Whether it reaches as far as its user shoots, so that its text depends on the user.</summary>
            public readonly bool IsShot;
            public readonly string[] Values;
            public readonly string[] LackingMana;
            public readonly string[] Titles;

            public LevelTexts(bool isShot, string[] values, string[] lackingMana, string[] titles)
            {
                IsShot = isShot;
                Values = values;
                LackingMana = lackingMana;
                Titles = titles;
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

        /// <summary>Where a skill's text stands, which decides what of it is said.</summary>
        private enum TextPlace
        {
            /// <summary>The skill's own: everything.</summary>
            Skill = 0,
            /// <summary>What using an item does: no damage and nobody it hits, its reach only of a shot and of what raises the dead.</summary>
            ItemUse = 10,
            /// <summary>The basic attack an item gives: as a use, but always its reach, and no cooldown, since the item's attack speed, among its stats, changes it.</summary>
            ItemBasicAttack = 20,
        }

        /// <summary>An effect's own values, as its asset has them.</summary>
        private readonly struct EffectValues
        {
            public readonly StatModifier[] Modifiers;
            public readonly int HitAttackPercent;
            public readonly int HitMagicAttackPercent;
            public readonly int HitIntervalTicks;
            public readonly bool HitsHeal;
            public readonly bool IsTaunt;
            public readonly bool IsStun;
            public readonly ShotValues Shots;

            public EffectValues(StatModifier[] modifiers, int hitAttackPercent, int hitMagicAttackPercent, int hitIntervalTicks, bool hitsHeal, bool isTaunt, bool isStun, ShotValues shots)
            {
                Modifiers = modifiers;
                HitAttackPercent = hitAttackPercent;
                HitMagicAttackPercent = hitMagicAttackPercent;
                HitIntervalTicks = hitIntervalTicks;
                HitsHeal = hitsHeal;
                IsTaunt = isTaunt;
                IsStun = isStun;
                Shots = shots;
            }

            public bool HasHits => HitAttackPercent > 0 || HitMagicAttackPercent > 0;
        }

        /// <summary>The shots an effect launches (EffectBlob.LaunchedSkillId): how many, what each deals, when it is back and how far it flies.</summary>
        private readonly struct ShotValues
        {
            public readonly int Count;
            public readonly int AttackPercent;
            public readonly int MagicAttackPercent;
            public readonly int BackTicks;
            public readonly float Range;

            public ShotValues(int count, int attackPercent, int magicAttackPercent, int backTicks, float range)
            {
                Count = count;
                AttackPercent = attackPercent;
                MagicAttackPercent = magicAttackPercent;
                BackTicks = backTicks;
                Range = range;
            }
        }

        /// <summary>A skill's required types and its requirement lines, indexed by the unmet bits.</summary>
        private readonly struct Needs
        {
            public readonly WeaponType Weapons;
            public readonly bool NeedsPair;
            public readonly ArmorType Armors;
            public readonly string[] Texts;

            public Needs(WeaponType weapons, bool needsPair, ArmorType armors, string[] texts)
            {
                Weapons = weapons;
                NeedsPair = needsPair;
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
