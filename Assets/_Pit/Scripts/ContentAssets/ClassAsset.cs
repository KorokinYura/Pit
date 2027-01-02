using System.Collections.Generic;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>A character class definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Class")]
    public sealed class ClassAsset : ScriptableObject
    {
        [Tooltip("What the interface calls it; read by presentation only.")]
        public string DisplayName = "";
        [Tooltip("Beside a character's name; read by presentation only. Empty: nothing is drawn there.")]
        public Sprite? Icon;
        [Tooltip("Self-sufficient solo; only a starter class can be picked for the first character.")]
        public bool IsStarter;
        [Tooltip("How it plays, for the screen where a new game's character is created; read by presentation only. A starter class needs exactly two. The others need none.")]
        public List<string> Lines = new List<string>();
        [Tooltip("MaxHp, Defense, MagicDefense, AttackSpeed, CastSpeed and MoveSpeed must be at least 1. Crit chances are permille (50 = 5%), crit powers percent of a normal hit (200 = double). MaxMana can't be negative. HpRegen and ManaRegen stay 0: a regeneration comes from the config's share of the maximum. ShotRange, DamageDealt, ShotMagic and HealDealt stay 0: they come from modifiers. So do BlockChance and BlockDefense: a shield gives them. Resistance is percent; with the modifiers it counts as 0 to 100. Attack and MagicAttack are the bare hands': a weapon's take their place.")]
        public StatBlock BaseStats = new StatBlock
        {
            AttackSpeed = 100,
            CastSpeed = 100,
            MoveSpeed = 100,
            // Every character starts with 5% and 200% in all three crit categories (Yura, 2026-12-03).
            BasicCritChance = 50,
            BasicCritPower = 200,
            PhysicalCritChance = 50,
            PhysicalCritPower = 200,
            MagicCritChance = 50,
            MagicCritPower = 200,
        };
        [Tooltip("Added to the base stats for every level above 1: MaxHp and MaxMana only. Both attacks, both defenses and the block defense grow by SimConfigAuthoring.LevelBonusPercent, and nothing else grows.")]
        public StatBlock GrowthPerLevel;
        [Tooltip("The six base stats, each at least 1; no level changes them. Each point above or below SimConfigAuthoring.NeutralBaseStat adds to, or takes from, the stats it multiplies.")]
        public BaseStatBlock CharacterStats = new BaseStatBlock { Strength = 30, Dexterity = 30, Vitality = 30, Intelligence = 30, Wisdom = 30, Willpower = 30 };
        [Tooltip("Above 0 and below 0.5, so the body fits a one-cell corridor.")]
        public float BodyRadius = 0.3f;
        [Tooltip("How it is drawn; read by presentation only, and only for a unit without an appearance (a character draws its appearance's body). A missing or incomplete clip is drawn from PresentationConfig.FallbackLook.")]
        public BodyLook Look = new BodyLook();
        public SkillAsset? BasicAttack;
        [Tooltip("What a new character starts with (the player changes it in the stats window): it uses its basic attack by itself, on autobattle between its looped skills, under manual control on enemies nearby (SimConfigAuthoring.AutoAttackRadius). Off: only on an attack order or to strike back after a parry; autobattle waits for its looped attack skills at their range.")]
        public bool AutoAttacks = true;
        [Tooltip("All class skills, the basic attack included.")]
        public List<SkillAsset> Skills = new List<SkillAsset>();
        [Tooltip("Skills learned later.")]
        public List<LearnableSkillEntry> Learnable = new List<LearnableSkillEntry>();
        [Tooltip("Main-slot equipment a new character of this class starts wearing (fresh, enhancement 0, free); at most one item per slot.")]
        public List<ItemAsset> StartingGear = new List<ItemAsset>();
    }
}
