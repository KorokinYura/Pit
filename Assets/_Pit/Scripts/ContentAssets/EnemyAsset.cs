using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>An enemy definition; its key is the asset name.</summary>
    [CreateAssetMenu(menuName = "Pit/Content/Enemy")]
    public sealed class EnemyAsset : ScriptableObject
    {
        [Tooltip("What the interface calls it (a quest's objective); empty: its key. Presentation only: no rule reads it.")]
        public string DisplayName = "";
        [Tooltip("Humanoid or Beast. Only a humanoid drops gold; a beast pays with trophies in its loot table.")]
        public CreatureKind Kind;
        [Tooltip("MaxHp, Defense, MagicDefense, AttackSpeed, CastSpeed and MoveSpeed must be at least 1. Enemies crit only when given a crit chance (permille); powers are percent of a normal hit. MaxMana, HpRegen and ManaRegen stay 0: enemies have no mana and don't regenerate, but for one led out (LedOutHealPercent of the config). ShotRange, DamageDealt, ShotMagic and HealDealt stay 0: they come from modifiers. Resistance is percent, 0 to 100. An enemy that blocks has a BlockChance (permille, at most 1000; MaxBlockChance of the config caps it in play) and a BlockDefense above 0, any other neither.")]
        public StatBlock Stats = new StatBlock { AttackSpeed = 100, CastSpeed = 100, MoveSpeed = 100, BasicCritPower = 200, PhysicalCritPower = 200, MagicCritPower = 200 };
        [Tooltip("Above 0 and below 0.7. At 0.5 or more the enemy is wide: its zone's cells touch no wall, deep water or other low obstacle, and its region of the map has no one-cell passage.")]
        public float BodyRadius = 0.3f;
        [Tooltip("How it is drawn; read by presentation only. A missing or incomplete clip is drawn from PresentationConfig.FallbackLook.")]
        public BodyLook Look = new BodyLook();
        [Tooltip("More looks of the same enemy, empty for most: each one that appears is drawn with one of Look and these, evenly. Its stats, loot and name are the same. An incomplete clip is replaced as in Look.")]
        public List<BodyLook> OtherLooks = new List<BodyLook>();
        public SkillAsset? BasicAttack;
        public List<SkillAsset> Skills = new List<SkillAsset>();
        [Min(0)]
        public int XpReward;
        [Tooltip("The least gold a kill pays. 0 on a beast.")]
        [Min(0)]
        public int GoldMin;
        [Tooltip("At least GoldMin. 0 on a beast.")]
        [Min(0)]
        public int GoldMax;
        public LootTableAsset? LootTable;
        public float AggroRange;
        [Tooltip("Its territory: how far from its home, in tiles between the centers, a target may stand for the enemy to go for it. Whoever leaves the circle is let go, and with nobody in it the enemy walks home. The enemy itself may leave it, on a way round water or after its taunter. At least AggroRange.")]
        [Min(0f)]
        public float LeashRange;
        [Tooltip("Aggressive goes for whoever comes into its AggroRange. Passive does so only once it was attacked (damage, a knockback or a debuff, landed or not), until it has nobody left to fight.")]
        public Temperament Temperament;
        [Tooltip("The clan: a name shared by enemies who help each other. When one of them is attacked, those near it go for its attacker, passive ones too. Empty: it neither calls nor helps, and its AssistRange stays 0.")]
        public string Clan = "";
        [Tooltip("How near an attacked one of its clan has to be for this enemy to come, in tiles from edge to edge, walls or not. Above 0 with a clan.")]
        [Min(0f)]
        public float AssistRange;
        [Tooltip("A boss's: no stun lands on it and nothing pushes it. Poison, taunts and other debuffs still land, by its DebuffResist and Resistance.")]
        public bool IsControlImmune;
        [Tooltip("A training dummy: it never acts, moves or dies, heals at once and gives nothing; no character goes for it by itself. Its look is one still picture (Idle, a single frame). It needs no loot table, experience, gold, clan or skills, AggroRange 0 and Passive; its BasicAttack is never used.")]
        public bool IsDummy;

        /// <summary><see cref="Look"/>, then the <see cref="OtherLooks"/> in their order.</summary>
        public IEnumerable<BodyLook> AllLooks => OtherLooks.Prepend(Look);
    }
}
