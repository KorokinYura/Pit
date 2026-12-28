using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Who a landing use of a skill comes from and what it counts with (SkillHits.Request): the user as it is at a swing's
    /// impact, or as it was when its projectile left.
    /// </summary>
    public struct HitOrigin
    {
        /// <summary>The user: the source of the effect and the heal.</summary>
        public Entity User;
        /// <summary>Who the damage, and so a kill, is credited to: the user, or Entity.Null when it gets no credit any more.</summary>
        public Entity Credited;
        /// <summary>The skill's level the use counts at (Swing.Level).</summary>
        public int Level;
        /// <summary>The upgrade whose effect the hit applies beside the skill's own (SkillBonus.EffectUpgradeId); none for no effect.</summary>
        public ContentId EffectUpgradeId;
        public StatBlock Stats;
        /// <summary>The crit chance (x) and power (y) of the attack (CombatRules.CritOf).</summary>
        public int2 Crit;
        /// <summary>
        /// The part of the attack that the damage counts, of StatRules.WholeAttack: a blow of a pair's basic attack has its
        /// hand's (StatRules.ShareOfBlow), a shot that an effect launched the effect's strength (above the whole at a raised level),
        /// every other hit the whole. Effects and heals always count the whole attack.
        /// </summary>
        public int AttackShare;
        /// <summary>A projectile lands it (HitEvent.IsShot), not a swing.</summary>
        public bool IsShot;
        /// <summary>The way the hit pushes when a projectile lands it (HitEvent.ShotWay, PushRequest.Direction); zero for a swing's own hit.</summary>
        public float2 ShotWay;
    }
}
