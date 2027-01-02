using Pit.Sim.Content;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Combat
{
    /// <summary>Request to deal <see cref="Amount"/> damage to <see cref="Target"/>, credited to <see cref="Source"/>.</summary>
    public struct DamageRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        /// <summary>In hundredths of a point (StatRules.Point).</summary>
        public int Amount;
        /// <summary>A crit (shown as a bigger number); damage over time never is.</summary>
        public bool IsCritical;
        /// <summary>A shield took a part of it (SkillHits); damage over time is never blocked.</summary>
        public bool IsBlocked;
        /// <summary>Two swords parried the whole hit (SkillHits): <see cref="Amount"/> is 0 and nothing else of the hit is requested.</summary>
        public bool IsParried;
        /// <summary>The effect whose damage over time this is (EffectTickSystem); none for a blow.</summary>
        public ContentId EffectId;
        /// <summary>The skill that hit, a basic attack too; none for damage over time. For what draws the hit: no rule reads it.</summary>
        public ContentId SkillId;
        /// <summary>A projectile landed it, not a swing or an effect.</summary>
        public bool IsShot;
        /// <summary>
        /// The way the projectile that landed this flew, a unit vector along the ground; for whom a burst hits beside its target,
        /// the way from the burst's middle to it. Zero for what no projectile brought, and for a shot whose shooter and target
        /// were at one point.
        /// </summary>
        public float2 ShotWay;
    }

    /// <summary>
    /// A unit's attack or skill between its start and its impact: enabled when the skill is used (its cooldown starts
    /// then) and disabled once SkillImpactSystem has landed it at <see cref="ImpactTick"/> (its last hit, of several), or when
    /// ActionBreaker breaks it off. While it is enabled the unit stands still and starts nothing new. Every unit has one
    /// (UnitFactory); it leaves with the unit, so a swing never lands after death or recall, and it is not saved.
    /// </summary>
    public struct Swing : IComponentData, IEnableableComponent
    {
        public ContentId SkillId;
        /// <summary>
        /// The chosen target of the intent; Self and Group skills ignore it, EnemiesAround only turns the user to it, and
        /// EnemiesInCone takes its <see cref="Direction"/> from it. Entity.Null for a use at a place (<see cref="Aim"/>), and
        /// once a swing that <see cref="FollowsTarget"/> has lost it.
        /// </summary>
        public Entity Target;
        /// <summary>
        /// What the player pointed at; the kind and the named unit are fixed at the start. The place an aimed skill used by hand
        /// goes to: every hit of the use lands there or flies there. Or the living unit it was used on by hand, which is
        /// <see cref="Target"/> then: every hit lands on it though it left the reach. None for every other use (a basic attack,
        /// autobattle, a resurrection). While the swing <see cref="FollowsTarget"/> its Place is where that one stood when
        /// SkillImpactSystem last looked, whatever its kind; with the target lost before the first hit it becomes a use at that
        /// place, and lost after it the aim is None and the next hit reaches nobody.
        /// </summary>
        public SkillAim Aim;
        /// <summary>The consumable used up at the start; none for a plain skill.</summary>
        public ContentId ItemId;
        /// <summary>The tick the skill was used in; for a later hit of several, the tick the hit before it landed in.</summary>
        public uint StartTick;
        /// <summary>The tick the next hit lands in; equal to <see cref="StartTick"/> for an instant skill.</summary>
        public uint ImpactTick;
        /// <summary>
        /// The level the swing counts at, fixed at its start (SkillLevels.LevelOfUse: a skill's known level; a consumable's
        /// item's EffectPriority, its priority among exclusive effects), so a raise mid-swing changes nothing until the next swing.
        /// </summary>
        public int Level
        {
            readonly get => _level;
            set => _level = (ushort)value;
        }

        // Four bytes for the three: with four each, an enemy's chunk holds fewer than sixteen (dots-guidelines, Components: the
        // chunk budget). A level is at most ActiveEffect.MaxStrength, a use's hits ContentBlobBuilder.MaxHitCount.
        private ushort _level;
        private byte _hitsLeft;
        private byte _hitIndex;
        /// <summary>
        /// The way an EnemiesInCone skill's cone points, a unit vector along the ground, fixed at the start
        /// (SkillHits.DirectionOf) wherever the target goes. For another skill used at a place the way from the user to it, which
        /// only turns the user there (zero with the two on one spot); zero for every other use.
        /// </summary>
        public float2 Direction;
        /// <summary>
        /// The hits after the next one (at the start SkillBlob.HitCount and the upgrades' extra hits, - 1; 1 for
        /// <see cref="IsDual"/>). Each hit that reaches somebody restarts the swing for the next with its own
        /// <see cref="StartTick"/> and <see cref="ImpactTick"/>; one that reaches nobody ends it.
        /// </summary>
        public int HitsLeft
        {
            readonly get => _hitsLeft;
            set => _hitsLeft = (byte)value;
        }

        /// <summary>
        /// Which hit of the use lands next, from 0. It tells which of a clip's blows is drawn and, for <see cref="IsDual"/>, which
        /// hand strikes.
        /// </summary>
        public int HitIndex
        {
            readonly get => _hitIndex;
            set => _hitIndex = (byte)value;
        }

        /// <summary>Tiles the user's upgrades add to the skill's AreaRadius, fixed at the start (SkillUpgrades); 0 for none.</summary>
        public float ExtraAreaRadius;
        /// <summary>The upgrade whose ExtraEffect every hit applies too, fixed at the start (SkillUpgrades); none for no such effect.</summary>
        public ContentId EffectUpgradeId;
        /// <summary>
        /// Of a basic attack begun with a weapon in each hand the main hand's part of the attack (StatRules.MainHandShareOf), fixed at
        /// the start whatever the hands hold at the blows; 0 for every other swing.
        /// </summary>
        public int MainHandShare;

        /// <summary>
        /// Its first hit comes although the target dies, leaves or walks out of reach (SkillBlob.OutlivesTarget), fixed at the
        /// start: SkillImpactSystem looks at the target every tick until the last hit or until it is lost, which is final.
        /// </summary>
        public bool FollowsTarget;

        /// <summary>A basic attack with a weapon in each hand: two blows, the main hand's and the off hand's.</summary>
        public bool IsDual => MainHandShare > 0;
    }

    /// <summary>Event (with SimEvent) created when a unit's health reaches 0; the kill is credited to <see cref="Killer"/>.</summary>
    public struct UnitDiedEvent : IComponentData
    {
        public Entity Victim;
        public Entity Killer;
        public int LocationIndex;
        /// <summary>World position at the moment of death.</summary>
        public float2 Position;
    }

    /// <summary>
    /// Event (with SimEvent) for one applied damage request: <see cref="Amount"/> damage to <see cref="Target"/>, crediting
    /// <see cref="Source"/>. <see cref="Position"/> is the target's world position at the hit; <see cref="TargetTeam"/> is
    /// kept because a killed enemy is destroyed before presentation reads the event.
    /// </summary>
    public struct HitEvent : IComponentData
    {
        public Entity Target;
        public Entity Source;
        /// <summary>In hundredths of a point (StatRules.Point).</summary>
        public int Amount;
        public bool IsCritical;
        /// <summary>A shield took a part of it (<see cref="DamageRequest.IsBlocked"/>).</summary>
        public bool IsBlocked;
        /// <summary>The whole hit was parried: the only hit with an <see cref="Amount"/> of 0 (<see cref="DamageRequest.IsParried"/>).</summary>
        public bool IsParried;
        /// <summary>The effect whose damage over time this is (EffectTickSystem); none for a blow.</summary>
        public ContentId EffectId;
        /// <summary>The skill that hit (<see cref="DamageRequest.SkillId"/>).</summary>
        public ContentId SkillId;
        /// <summary>A projectile landed it, not a swing or an effect.</summary>
        public bool IsShot;
        /// <summary>
        /// The way the projectile that landed this flew, a unit vector along the ground; for whom a burst hits beside its target,
        /// the way from the burst's middle to it. Zero for what no projectile brought, and for a shot whose shooter and target
        /// were at one point.
        /// </summary>
        public float2 ShotWay;
        public TeamKind TargetTeam;
        public int LocationIndex;
        public float2 Position;

        /// <summary>An effect's damage over time, not a blow.</summary>
        public bool IsOverTime => !EffectId.IsNone;
    }

    /// <summary>
    /// Event (with SimEvent) for a heal that restored anything: <see cref="Amount"/> is what was actually restored, in
    /// hundredths of a point (never above max HP), and of a regeneration the whole points passed. <see cref="Position"/> is the target's world position at the heal.
    /// </summary>
    public struct HealEvent : IComponentData
    {
        public Entity Target;
        public int Amount;
        /// <summary>The character's own regeneration (RegenerationSystem) or that of an enemy led out (HealLedOutSystem), not a heal.</summary>
        public bool IsRegeneration;
        /// <summary>The effect whose healing over time this is (EffectTickSystem); none for any other heal.</summary>
        public ContentId EffectId;
        public int LocationIndex;
        public float2 Position;

        /// <summary>An effect's healing over time, not a cast heal.</summary>
        public bool IsOverTime => !EffectId.IsNone;
    }

    /// <summary>
    /// Event (with SimEvent) for mana that came back, at least 1 point: <see cref="Amount"/> is the whole points actually
    /// restored (never above max mana). <see cref="Position"/> is the target's world position then.
    /// </summary>
    public struct ManaEvent : IComponentData
    {
        public Entity Target;
        public int Amount;
        /// <summary>The character's own regeneration (RegenerationSystem), not a restore (RestoreManaSystem).</summary>
        public bool IsRegeneration;
        public int LocationIndex;
        public float2 Position;
    }
}
