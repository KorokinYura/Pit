#nullable enable
using System.Collections.Generic;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    // Managed content model. Filled by the authoring converter (from ScriptableObjects) or by tests,
    // then turned into a ContentBlob by ContentBlobBuilder. Never read by systems directly.
    // References between definitions are keys; the builder resolves and validates them.

    /// <summary>All content of the game, grouped by kind.</summary>
    public sealed class ContentDefinitions
    {
        public List<ClassDefinition> Classes = new List<ClassDefinition>();
        public List<SkillDefinition> Skills = new List<SkillDefinition>();
        public List<EffectDefinition> Effects = new List<EffectDefinition>();
        public List<EnemyDefinition> Enemies = new List<EnemyDefinition>();
        public List<ItemDefinition> Items = new List<ItemDefinition>();
        public List<LootTableDefinition> LootTables = new List<LootTableDefinition>();
        public List<LocationDefinition> Locations = new List<LocationDefinition>();
        public List<ShopDefinition> Shops = new List<ShopDefinition>();
        public List<RecipeDefinition> Recipes = new List<RecipeDefinition>();
        public List<QuestDefinition> Quests = new List<QuestDefinition>();
        /// <summary>Armor sets; an item may be in one of each armor type.</summary>
        public List<SetDefinition> Sets = new List<SetDefinition>();
        /// <summary>The characters' look options; null for content without them (most test content): hires then get the default look.</summary>
        public AppearanceDefinition? Appearance;
    }

    /// <summary>
    /// The options a character's look is made of, each a key (never renamed: saves keep their ids; unique across every list).
    /// Each hairstyle belongs to one body; each body's first hairstyle and the first skin tone are the defaults; no beard is
    /// the default <see cref="ContentId"/>, never an entry.
    /// </summary>
    public sealed class AppearanceDefinition
    {
        /// <summary>The asset's name, for the build's messages.</summary>
        public string Key = string.Empty;
        /// <summary>The male body's hairstyles; at least one.</summary>
        public List<string> MaleHairstyles = new List<string>();
        /// <summary>The female body's hairstyles; at least one.</summary>
        public List<string> FemaleHairstyles = new List<string>();
        /// <summary>Male bodies only; may be empty.</summary>
        public List<string> Beards = new List<string>();
        /// <summary>At least one.</summary>
        public List<string> SkinTones = new List<string>();
        /// <summary>0…1000; today's even odds by default, which content without a definition gets too.</summary>
        public int FemaleChancePermille = 500;
        /// <summary>The chance of a beard on a male body, 0…1000; today's even odds by default.</summary>
        public int BeardChancePermille = 500;
    }

    public sealed class ClassDefinition
    {
        public string Key = string.Empty;
        /// <summary>Self-sufficient solo; only a starter class can be the first character.</summary>
        public bool IsStarter;
        public StatBlock BaseStats;
        /// <summary>MaxHp and MaxMana only.</summary>
        public StatBlock GrowthPerLevel;
        /// <summary>The six base stats, each at least 1.</summary>
        public BaseStatBlock CharacterStats;
        public float BodyRadius;
        public string BasicAttackSkill = string.Empty;
        /// <summary>A new character uses its basic attack by itself, on autobattle and under manual control without an order.</summary>
        public bool AutoAttacks = true;
        /// <summary>Known from the hire; never passive.</summary>
        public List<string> Skills = new List<string>();
        /// <summary>Learned later; none of them is also in <see cref="Skills"/>.</summary>
        public List<LearnableSkillDefinition> Learnable = new List<LearnableSkillDefinition>();
        /// <summary>Main-slot equipment a new character of the class starts wearing; at most one item per slot.</summary>
        public List<string> StartingGear = new List<string>();
    }

    /// <summary>A skill a class learns: free when it costs no gold and needs no book.</summary>
    public sealed class LearnableSkillDefinition
    {
        public string Skill = string.Empty;
        public int Level = 1;
        public int GoldCost;
        /// <summary>A SkillBook item taken from the character's inventory, or from the stash in the hub; null for none.</summary>
        public string? Book;
    }

    public sealed class SkillDefinition
    {
        public string Key = string.Empty;
        public SkillTarget Target;
        /// <summary>Edge distance in world units.</summary>
        public float Range;
        /// <summary>
        /// The nearest edge distance a use may start from, on every level; 0: none. Finite, ≥ 0 and below every level's range;
        /// above 0 only on an active skill used on one chosen enemy: no toggle, no area of its own, nobody's basic attack.
        /// </summary>
        public float MinRange;
        public int CooldownTicks;
        /// <summary>
        /// Mana a use costs, taken at its swing's start; ≥ 0. 0 on a passive, a basic attack, an enemy's skill and a
        /// consumable's use skill.
        /// </summary>
        public int ManaCost;
        /// <summary>
        /// Switched on and off instead of used (SwitchToggleSystem): an active Self skill whose endless buff works while it is
        /// awake (ToggleUpkeepSystem). It has no cost, cooldown, impact ticks, damage, heal or mana restore.
        /// </summary>
        public bool IsToggle;
        /// <summary>Only for toggles: of a group, a character has one switched on, the newest; empty for none.</summary>
        public string ToggleGroup = string.Empty;
        /// <summary>Only for toggles: hundredths of a point of mana taken every second while it is awake; ≥ 0.</summary>
        public int ManaDrain;
        /// <summary>Percent of the user's physical attack (Attack) in a hit, divided by the target's Defense; ≥ 0.</summary>
        public int DamagePercent;
        /// <summary>Percent of the user's MagicAttack in a hit, divided by the target's MagicDefense; ≥ 0, only on a skill used on enemies.</summary>
        public int MagicDamagePercent;
        /// <summary>Which crit stats the skill uses and which speed times its hit (AttackSpeed for Physical, CastSpeed for Magic); the user's basic attack always uses the basic crit stats and AttackSpeed.</summary>
        public SkillKind Kind;
        /// <summary>
        /// Ticks from the swing's start to its impact at a speed of 100 (0 lands in the start tick); scaled by AttackSpeed
        /// (basic attack, Physical) or CastSpeed (Magic). 0…ContentBlobBuilder.MaxImpactTicks; 0 for a passive skill. A
        /// consumable's use ignores it.
        /// </summary>
        public int ImpactTicks;
        /// <summary>
        /// How many hits one use lands, each with rolls of its own; mana and cooldown are spent once.
        /// 1…ContentBlobBuilder.MaxHitCount; above 1 only on an active skill used on enemies that is no toggle and
        /// nobody's basic attack.
        /// </summary>
        public int HitCount = 1;
        /// <summary>
        /// Ticks between two hits at a speed of 100, scaled as <see cref="ImpactTicks"/> is, never below one tick.
        /// 0…ContentBlobBuilder.MaxImpactTicks; at least 1 with a <see cref="HitCount"/> above 1.
        /// </summary>
        public int HitIntervalTicks;
        /// <summary>
        /// Tiles a second its projectile flies at (ProjectileFlightSystem); 0: none, the hit lands at the impact. Finite and
        /// ≥ 0; above 0 only on an active Enemy skill that is no toggle.
        /// </summary>
        public float ProjectileSpeed;
        /// <summary>
        /// A use starts only on a clear line, as a shot's does, though nothing flies; the impact never asks for it. Only on an
        /// active Enemy skill without a <see cref="ProjectileSpeed"/> or a <see cref="ChargeSpeed"/>, which have a rule of their
        /// own, that is no toggle.
        /// </summary>
        public bool NeedsClearLine;
        /// <summary>
        /// Tiles from the point of the hit to a body's edge: the hit lands on every enemy of the user around its target, the
        /// target included; 0: no area. Finite and ≥ 0; above 0 only on an active Enemy skill that is no toggle and nobody's
        /// basic attack.
        /// </summary>
        public float AreaRadius;
        /// <summary>
        /// The whole opening, in degrees, of the cone an EnemiesInCone skill hits; ContentBlobBuilder.MinConeAngle…MaxConeAngle
        /// on such a skill, 0 on any other.
        /// </summary>
        public int ConeAngle;
        /// <summary>
        /// The most enemies one area hits, the nearest first (the target before all); 0: no cap. ≥ 0; above 0 only on a skill
        /// with an area (AreaRadius, EnemiesAround or EnemiesInCone).
        /// </summary>
        public int MaxTargets;
        /// <summary>The effect it applies; a debuff only on a skill used on enemies.</summary>
        public string? Effect;
        /// <summary>0…1000; 1000 with a buff or a stun, which always land.</summary>
        public int EffectChancePermille = 1000;
        /// <summary>
        /// Only for an enemy's skill at one enemy, never its basic attack: with a target to fight, the enemy uses it on the farthest
        /// character it covers (EnemyDecisionSystem).
        /// </summary>
        public bool PicksFarthest;
        /// <summary>
        /// The enemy it calls, <see cref="SummonCount"/> of them each time its user's health falls to one of the
        /// <see cref="HealthTriggers"/>; the three only together, on an enemy's Self skill that does nothing else. Null for none.
        /// </summary>
        public string? Summon;
        /// <summary>1…ContentBlobBuilder.MaxSummonCount with a <see cref="Summon"/>, else 0.</summary>
        public int SummonCount;
        /// <summary>The nearest and the farthest the called ones appear, in tiles from its user's center to a cell's; 0 ≤ nearest ≤ farthest, farthest above 0 with a <see cref="Summon"/>, both 0 without one.</summary>
        public float SummonMinDistance;
        public float SummonMaxDistance;
        /// <summary>Percents of the user's maximum health, 1…99, falling; at most ContentBlobBuilder.MaxHealthTriggers, and none without a <see cref="Summon"/>.</summary>
        public List<int> HealthTriggers = new List<int>();
        /// <summary>Percent of each target's MaxHp restored at once (0…100); adds to <see cref="HealAmount"/> and <see cref="HealMagicPercent"/>.</summary>
        public int HealPercent;
        /// <summary>HP restored to each target at once (≥ 0); adds to <see cref="HealPercent"/> and <see cref="HealMagicPercent"/>.</summary>
        public int HealAmount;
        /// <summary>Percent of the user's MagicAttack restored to each target at once (≥ 0, may be above 100); adds to <see cref="HealPercent"/> and <see cref="HealAmount"/>.</summary>
        public int HealMagicPercent;
        /// <summary>
        /// Percent of each target's MaxMana restored at once (0…100); above 0 only on an active Self, Ally or Group skill.
        /// </summary>
        public int ManaPercent;
        /// <summary>Whole points of mana each target gets back at once, with <see cref="ManaPercent"/> or alone; ≥ 0, on the same skills.</summary>
        public int ManaAmount;
        /// <summary>
        /// Only for an active Ally skill: it can't be used on one who knows it at any level, so never on its user
        /// (SkillUseResult.TargetKnowsSkill).
        /// </summary>
        public bool SkipsItsKnowers;
        /// <summary>
        /// Autobattle uses it only when at least this many of those it would reach, the user counted, are below their heal
        /// thresholds; ≥ 1, and above 1 only on an active Group skill that heals. A use by hand asks for nobody.
        /// </summary>
        public int LeastInNeed = 1;
        /// <summary>Percent of its max health and mana a fallen member gets up with: 1…100 on a FallenAlly skill, 0 on any other.</summary>
        public int RevivePercent;
        /// <summary>Never used; it works through its passive data while the character knows it.</summary>
        public bool IsPassive;
        /// <summary>Only for passive skills: stat changes for as long as the skill is known.</summary>
        public List<StatModifier> PassiveModifiers = new List<StatModifier>();
        /// <summary>Only for passive skills: extra inventory slots.</summary>
        public int InventorySlotBonus;
        /// <summary>Only for passive skills: while it is known, a one-handed weapon of one of these types fits the off hand, alone or beside another of them (EquipmentFit.AreHandsValid).</summary>
        public WeaponType PairedWeapons;
        /// <summary>Only for passive skills: while it is known, a shield fits the off hand beside a two-handed melee weapon of one of these types (EquipmentFit.AreHandsValid).</summary>
        public WeaponType ShieldBeside;
        /// <summary>Only for passive skills whose Weapons are one-handed: they need a weapon of those types in each hand (SkillRequirements).</summary>
        public bool NeedsPair;
        /// <summary>Only for passive skills with NeedsPair: the chance to parry a blow, in permille. Such a skill has no raises.</summary>
        public int ParryChancePermille;
        /// <summary>Only for passive skills with a ParryChancePermille: the chance to strike back after a parry, in permille.</summary>
        public int CounterChancePermille;
        /// <summary>
        /// Only for passive skills: the skill this one upgrades (SkillUpgrades), an active one used on enemies that is no toggle
        /// and nobody's basic attack; null for none. An upgrade gives extra hits, extra area or both, and has no raises.
        /// </summary>
        public string? UpgradedSkill;
        /// <summary>
        /// Only for upgrades: hits added to each use of <see cref="UpgradedSkill"/>; ≥ 0. The upgraded skill's
        /// <see cref="HitCount"/> with all its upgrades' is at most ContentBlobBuilder.MaxHitCount.
        /// </summary>
        public int ExtraHits;
        /// <summary>
        /// Only for upgrades: tiles added to the <see cref="AreaRadius"/> of <see cref="UpgradedSkill"/>, an Enemy skill, which
        /// may have none of its own; finite and ≥ 0.
        /// </summary>
        public float ExtraAreaRadius;
        /// <summary>
        /// Only for upgrades: a debuff each hit of <see cref="UpgradedSkill"/> applies besides that skill's own <see cref="Effect"/>,
        /// by this upgrade's <see cref="EffectChancePermille"/>, at the effect's own strength. Only one upgrade of a skill has one.
        /// </summary>
        public string? ExtraEffect;
        /// <summary>
        /// Only for an EnemiesAround skill: it is for whoever comes near. Autobattle uses it when the user's target, or an enemy
        /// after a member of its group, is within it, and never walks up for it.
        /// </summary>
        public bool StrikesWhoComesNear;
        /// <summary>
        /// Tiles each hit knocks its target back, before the target's resistance, on every level; 0: none. Finite and ≥ 0; above
        /// 0 only on an active skill used on enemies that is no toggle.
        /// </summary>
        public float PushDistance;
        /// <summary>
        /// Tiles a second the user runs straight at the target before the blow, on every level; 0: no charge. Finite and ≥ 0;
        /// above 0 only on an active skill with one blow at one chosen enemy (no AreaRadius, no ProjectileSpeed, a HitCount of 1)
        /// that is no toggle, a class's or an enemy's, but nobody's basic attack. Never a consumable's use skill, and nothing upgrades it.
        /// </summary>
        public float ChargeSpeed;
        /// <summary>
        /// The weapon types of which the user must hold one, in either hand (SkillRequirements); None: no weapon needed.
        /// Never on a basic attack, a consumable's use skill, an enemy's skill or a passive that changes slots.
        /// </summary>
        public WeaponType Weapons;
        /// <summary>
        /// Only for passive skills: the armor types of which the body armor must be one (SkillRequirements); None: any.
        /// </summary>
        public ArmorType Armors;
        /// <summary>
        /// Levels 2 and up, in order (the fields above are level 1, with effect power 100 and no needs of its own: learning's
        /// are on the class); empty for a skill of one level. Each has level 1's shape.
        /// </summary>
        public List<SkillLevelDefinition> Raises = new List<SkillLevelDefinition>();

        /// <summary>Level 1: this skill's own values, with effect power 100 and no needs (a new object on every read).</summary>
        public SkillLevelDefinition FirstLevel => new SkillLevelDefinition
        {
            Range = Range,
            CooldownTicks = CooldownTicks,
            ManaCost = ManaCost,
            ManaDrain = ManaDrain,
            DamagePercent = DamagePercent,
            MagicDamagePercent = MagicDamagePercent,
            HealPercent = HealPercent,
            HealAmount = HealAmount,
            HealMagicPercent = HealMagicPercent,
            ManaPercent = ManaPercent,
            ManaAmount = ManaAmount,
            RevivePercent = RevivePercent,
            PassiveModifiers = PassiveModifiers,
        };

        /// <summary>An attack: its hit lands on enemies of the user; see SkillBlob.IsUsedOnEnemies.</summary>
        public bool IsUsedOnEnemies => Target == SkillTarget.Enemy || IsAreaFromUser;

        /// <summary>Its hit is an area that starts at the user; see SkillBlob.IsAreaFromUser.</summary>
        public bool IsAreaFromUser => Target == SkillTarget.EnemiesAround || Target == SkillTarget.EnemiesInCone;

        /// <summary>Restores HP on every level: see <see cref="SkillLevelDefinition.Heals"/>.</summary>
        public bool Heals => FirstLevel.Heals;

        /// <summary>Deals damage on every level: see <see cref="SkillLevelDefinition.Damages"/>.</summary>
        public bool Damages => FirstLevel.Damages;

        /// <summary>Restores mana on every level: see <see cref="SkillLevelDefinition.RestoresMana"/>.</summary>
        public bool RestoresMana => FirstLevel.RestoresMana;

        /// <summary>Raises a fallen member on every level: see <see cref="SkillLevelDefinition.Revives"/>.</summary>
        public bool Revives => FirstLevel.Revives;
    }

    /// <summary>A skill's level from 2 up: what raising the skill to it needs, and the values the skill has on it.</summary>
    public sealed class SkillLevelDefinition
    {
        /// <summary>The character's level it needs (≥ 1, at least the previous raise's).</summary>
        public int Level = 1;
        public int GoldCost;
        /// <summary>A SkillBook item taken from the character's inventory, or from the stash in the hub; null for none.</summary>
        public string? Book;
        /// <summary>Edge distance in world units; 0 on a raise: level 1's.</summary>
        public float Range;
        public int CooldownTicks;
        /// <summary>Mana a use costs on this level; ≥ 0, in any relation to the other levels'.</summary>
        public int ManaCost;
        /// <summary>A toggle's drain on this level, in hundredths of a point a second; ≥ 0, in any relation to the other levels'.</summary>
        public int ManaDrain;
        public int DamagePercent;
        public int MagicDamagePercent;
        /// <summary>0…100.</summary>
        public int HealPercent;
        public int HealAmount;
        /// <summary>≥ 0; of the user's MagicAttack.</summary>
        public int HealMagicPercent;
        /// <summary>0…100.</summary>
        public int ManaPercent;
        /// <summary>Whole points; ≥ 0.</summary>
        public int ManaAmount;
        /// <summary>1…100 on every level of a FallenAlly skill, 0 on any other.</summary>
        public int RevivePercent;
        /// <summary>The strength of the skill's effect: a percent of its effect's modifiers and damage or healing over time; above 0 with an effect, 100 without.</summary>
        public int EffectPowerPercent = 100;
        /// <summary>A passive's stat changes on this level: level 1's stats, in the same order.</summary>
        public List<StatModifier> PassiveModifiers = new List<StatModifier>();

        /// <summary>Restores HP: a percent of the target's max HP, a flat amount, a percent of the user's magic attack, or several of them.</summary>
        public bool Heals => HealPercent > 0 || HealAmount > 0 || HealMagicPercent > 0;

        /// <summary>Deals damage: a physical percent, a magic percent, or both.</summary>
        public bool Damages => DamagePercent > 0 || MagicDamagePercent > 0;

        /// <summary>Restores mana: a percent of the target's max mana, a flat amount, or both.</summary>
        public bool RestoresMana => ManaPercent > 0 || ManaAmount > 0;

        /// <summary>Raises a fallen member with a percent of its max health and mana.</summary>
        public bool Revives => RevivePercent > 0;
    }

    public sealed class EffectDefinition
    {
        public string Key = string.Empty;
        public bool IsDebuff;
        /// <summary>0: endless, which a toggle's effect is and no other.</summary>
        public int DurationTicks;
        public List<StatModifier> Modifiers = new List<StatModifier>();
        /// <summary>Damage over time, or healing (<see cref="HitsHeal"/>): percent of its source's physical attack each hit counts; 0: none of it.</summary>
        public int HitAttackPercent;
        /// <summary>The same of its source's magic attack.</summary>
        public int HitMagicAttackPercent;
        /// <summary>Ticks between two hits; with hits at least 1, and the duration is a multiple of it.</summary>
        public int HitIntervalTicks;
        /// <summary>Its hits give health instead of taking it: a buff then, without modifiers or a group; else one with hits is a debuff.</summary>
        public bool HitsHeal;
        /// <summary>
        /// The exclusive group's name, empty for none: a unit holds one effect of a group at a time (ExclusiveEffects).
        /// Buffs only.
        /// </summary>
        public string ExclusiveGroup = string.Empty;
        /// <summary>
        /// Who has it attacks only its source while that can be got at (TauntRule). A debuff, applied only by characters'
        /// skills used on enemies.
        /// </summary>
        public bool IsTaunt;
        /// <summary>Who has it can do nothing (Stunned). A debuff that lands without a roll, never a taunt too.</summary>
        public bool IsStun;
        /// <summary>
        /// The skill whose shots leave its holder by themselves (EffectLaunchSystem); none: it launches nothing. A character's
        /// buff only, and a plain shot that nobody uses by itself (EffectContentBuilder.RejectBadLaunches).
        /// </summary>
        public string? LaunchedSkill;

        /// <summary>Whether it damages or heals over time.</summary>
        public bool HasHits => HitAttackPercent > 0 || HitMagicAttackPercent > 0;
    }

    public sealed class EnemyDefinition
    {
        public string Key = string.Empty;
        /// <summary>Only for the bake's check of the gold; not in the blob.</summary>
        public CreatureKind Kind;
        public StatBlock Stats;
        public float BodyRadius;
        public string BasicAttackSkill = string.Empty;
        public List<string> Skills = new List<string>();
        public int XpReward;
        public int GoldMin;
        public int GoldMax;
        public string? LootTable;
        public float AggroRange;
        public float LeashRange;
        public Temperament Temperament;
        /// <summary>A name that enemies who help each other share; empty: none.</summary>
        public string Clan = string.Empty;
        public float AssistRange;
        /// <summary>No stun lands on it and nothing pushes it; other debuffs land.</summary>
        public bool IsControlImmune;
        /// <summary>A training dummy: it stands, can't die and gives nothing (Dummy).</summary>
        public bool IsDummy;
    }

    public sealed class ItemDefinition
    {
        public string Key = string.Empty;
        /// <summary>Keys of items that are gone and became this one: a save that names one loads this item. No living item's, and each on one item only.</summary>
        public List<string> FormerKeys = new List<string>();
        public ItemKind Kind;
        public int MaxStack;
        /// <summary>None for anything that is not <see cref="ItemKind.Equipment"/>.</summary>
        public EquipmentType Equipment;
        /// <summary>
        /// One type, required on a weapon or a shield and only there; it decides the hands, so <see cref="Equipment"/> must
        /// equal EquipmentFit.EquipmentTypeOf(Weapon).
        /// </summary>
        public WeaponType Weapon;
        /// <summary>
        /// The basic attack of whoever holds it, in place of its class's: a bow's shot or a spear's blow; required on a physical or
        /// magic bow and on a spear, and only there.
        /// </summary>
        public string? BasicAttackSkill;
        /// <summary>Percent; above 0 on every weapon, which needs a flat Attack and MagicAttack above 0 too, and 0 on a shield and anything else.</summary>
        public int AttackSpeed;
        /// <summary>One type, required on a helmet or an armor; gloves and boots may have one (None: for any armor), other items none.</summary>
        public ArmorType Armor;
        /// <summary>0 is the starting rank; higher ranks exist only for main-slot equipment and scrolls.</summary>
        public int Rank;
        /// <summary>Stat changes while the item is equipped.</summary>
        public List<StatModifier> Modifiers = new List<StatModifier>();
        /// <summary>0 = can't be enhanced; only main-slot equipment above the starting rank can.</summary>
        public int MaxEnhancementLevel;
        /// <summary>Added once per enhancement level while the item is equipped.</summary>
        public List<StatModifier> EnhancementModifiers = new List<StatModifier>();
        /// <summary>Only for <see cref="ItemKind.Scroll"/>.</summary>
        public ScrollCategory ScrollCategory;
        /// <summary>Only for <see cref="ItemKind.Scroll"/>.</summary>
        public ScrollType ScrollType;
        /// <summary>The base price in gold: what a shop charges; selling pays a share of it.</summary>
        public int Price;
        public bool IsSellable = true;
        /// <summary>The skill a <see cref="ItemKind.Consumable"/> casts when used; required for consumables only.</summary>
        public string? UseSkill;
        /// <summary>Only for <see cref="ItemKind.Consumable"/>: when autobattle uses it from a looped slot.</summary>
        public ConsumableTrigger UseTrigger;
        /// <summary>
        /// The level the use skill's effect counts at (ExclusiveEffects), at least 1; above 1 only on a consumable whose use
        /// skill applies an effect.
        /// </summary>
        public int EffectPriority = 1;
        /// <summary>The recipe an item of kind <see cref="ItemKind.Recipe"/> teaches; required there and only there, and no other item teaches it.</summary>
        public string? TaughtRecipe;
        public ItemRarity Rarity;
    }

    /// <summary>
    /// An armor set (Plan 06 M2): two or more of a helmet, an armor, gloves and boots, and its steps in ascending piece counts;
    /// every step whose <see cref="SetStepDefinition.Pieces"/> is at most the number of its worn pieces adds its modifiers;
    /// of sets with a worn piece in common only one's do. Sets that share an item have a body armor each, of
    /// different types, the same first step, and later steps only for all their pieces.
    /// </summary>
    public sealed class SetDefinition
    {
        public string Key = string.Empty;
        public List<string> Items = new List<string>();
        public List<SetStepDefinition> Steps = new List<SetStepDefinition>();
    }

    /// <summary>A set bonus: the modifiers worn from <see cref="Pieces"/> of the set's items on (1 to as many as it has).</summary>
    public sealed class SetStepDefinition
    {
        public int Pieces;
        public List<StatModifier> Modifiers = new List<StatModifier>();
    }

    /// <summary>A shop and the items it sells, listed explicitly.</summary>
    public sealed class ShopDefinition
    {
        public string Key = string.Empty;
        public List<string> Items = new List<string>();
    }

    /// <summary>A crafting or refining recipe: resources and parts from the stash become the result there.</summary>
    public sealed class RecipeDefinition
    {
        public string Key = string.Empty;
        public List<RecipeIngredientDefinition> Ingredients = new List<RecipeIngredientDefinition>();
        public string Result = string.Empty;
        public int ResultCount = 1;
        /// <summary>Every player knows it, so no item teaches it. Another one is learned from its item, or by nobody while it has none.</summary>
        public bool IsKnownFromStart;
        /// <summary>A save from before recipes were learned knows it: it was in the game then.</summary>
        public bool IsKnownToOldSaves;
    }

    public sealed class RecipeIngredientDefinition
    {
        public string Item = string.Empty;
        public int Count = 1;
    }

    /// <summary>A quest: every objective must be met before the player claims the rewards.</summary>
    public sealed class QuestDefinition
    {
        public string Key = string.Empty;
        public List<QuestObjectiveDefinition> Objectives = new List<QuestObjectiveDefinition>();
        /// <summary>A quest that must be completed first; null for none.</summary>
        public string? Requires;
        /// <summary>The level the player's highest character must have before it can be taken; 0 for none.</summary>
        public int RequiredLevel;
        /// <summary>The NPC that gives it, who stands in some location; null for a quest of the board.</summary>
        public string? Giver;
        public bool IsRepeatable;
        public int RewardGold;
        public int RewardActiveCharacterSlots;
        public int RewardFreeHires;
        public List<QuestRewardDefinition> RewardItems = new List<QuestRewardDefinition>();
        /// <summary>A step of the training; its quests are one chain.</summary>
        public bool IsTraining;
        /// <summary>No longer given; kept for the saves that have it.</summary>
        public bool IsRetired;
        /// <summary>The locations its claim opens.</summary>
        public List<string> OpensLocations = new List<string>();
    }

    public sealed class QuestObjectiveDefinition
    {
        public QuestObjectiveKind Kind;
        /// <summary>Kill and HitEnemy only.</summary>
        public string? Enemy;
        /// <summary>Kill (null = any location) and Visit only.</summary>
        public string? Location;
        /// <summary>BringItems, WearItem and Craft only.</summary>
        public string? Item;
        /// <summary>TalkTo only.</summary>
        public string? Npc;
        /// <summary>Kills, items, hits, crafts, the level to reach, or characters; 1 for the others.</summary>
        public int Count = 1;
    }

    public sealed class QuestRewardDefinition
    {
        public string Item = string.Empty;
        public int Count = 1;
    }

    public sealed class LootEntryDefinition
    {
        public string Item = string.Empty;
        public int ChancePermille;
        public int Min;
        public int Max;
    }

    /// <summary>One chance for the whole list, then one piece of one of its items, each as likely as the others.</summary>
    public sealed class LootRollDefinition
    {
        public int ChancePerMillion;
        public List<string> Items = new List<string>();
    }

    public sealed class LootTableDefinition
    {
        public string Key = string.Empty;
        public List<LootEntryDefinition> Entries = new List<LootEntryDefinition>();
        public List<LootRollDefinition> Rolls = new List<LootRollDefinition>();
    }

    /// <summary>
    /// An area of a location holding <see cref="Count"/> enemies of one type at once; each spawns, and respawns
    /// <see cref="RespawnTicks"/> after its death, at the center of a random cell of the zone.
    /// </summary>
    public sealed class SpawnZoneDefinition
    {
        /// <summary>Nav grid cells, all walkable; order and repeats don't matter (the bake sorts them and drops repeats).</summary>
        public List<int2> Cells = new List<int2>();
        public string Enemy = string.Empty;
        /// <summary>1…ContentBlobBuilder.MaxZoneEnemies; may exceed the number of cells (enemies share cells).</summary>
        public int Count = 1;
        /// <summary>0, never again, in a boss location and only there.</summary>
        public int RespawnTicks;
    }

    public sealed class LocationDefinition
    {
        public string Key = string.Empty;
        /// <summary>Nav grid size in cells; one cell is one tile and one world unit.</summary>
        public int2 Size;
        public List<int2> BlockedCells = new List<int2>();
        /// <summary>The blocked cells with something low, deep water or a fence: they stop feet, not shots. Each is in <see cref="BlockedCells"/> too.</summary>
        public List<int2> LowCells = new List<int2>();
        /// <summary>None in the hub.</summary>
        public List<SpawnZoneDefinition> SpawnZones = new List<SpawnZoneDefinition>();
        /// <summary>Local to the location.</summary>
        public float2 EntryPosition;
        public bool IsHub;
        /// <summary>The item of kind BossKey an entry takes, which makes this a boss location; empty for any other.</summary>
        public string? KeyItem;
        /// <summary>Who stands here without being a unit, each on a free cell of its own; the bake makes that cell blocked and low.</summary>
        public List<NpcDefinition> Npcs = new List<NpcDefinition>();
        /// <summary>The ways to other locations; none in the hub.</summary>
        public List<PassageDefinition> Passages = new List<PassageDefinition>();
    }

    public sealed class NpcDefinition
    {
        public string Key = string.Empty;
        public int2 Cell;
        /// <summary>Which way it looks, on the ground; any length but zero.</summary>
        public float2 Faces;
    }

    public sealed class PassageDefinition
    {
        /// <summary>Local to the location, on ground that can be walked to from its entry.</summary>
        public float2 Position;
        public PassageArea Area;
        /// <summary>The location it leads to; the hub's is the way home.</summary>
        public string Target = string.Empty;
        /// <summary>Whoever comes near opens the target; never the hub.</summary>
        public bool IsFoundByWalking;
    }
}
