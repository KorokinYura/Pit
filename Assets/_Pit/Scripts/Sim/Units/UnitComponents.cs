using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Units
{
    // Components every unit in a location has (characters and enemies), added by UnitFactory.

    public struct Team : IComponentData
    {
        public TeamKind Value;
    }

    public struct BodyRadius : IComponentData
    {
        public float Value;
    }

    /// <summary>World position the unit returns to (entry point for characters, the center of the spawn cell for enemies).</summary>
    public struct HomePosition : IComponentData
    {
        public float2 Value;
    }

    /// <summary>Who dealt the last damage; the kill is credited to it.</summary>
    public struct LastDamagedBy : IComponentData
    {
        public Entity Source;
    }

    public struct Dead : IComponentData, IEnableableComponent
    {
    }

    /// <summary>
    /// When a skill the unit has used is ready again; at most one entry a skill. Four lie in the chunk, for the chunk budget:
    /// no shipped enemy has more skills, a character that used more keeps them outside the chunk.
    /// </summary>
    [InternalBufferCapacity(4)]
    public struct SkillCooldown : IBufferElementData
    {
        public ContentId SkillId;
        public uint ReadyTick;
    }

    /// <summary>Where the unit wants to go. Written by AI and manual orders, consumed by movement.</summary>
    public struct MoveIntent : IComponentData, IEnableableComponent
    {
        public float2 TargetPosition;
        /// <summary>Edge distance from the body to the target that the unit stops within; 0 means standing on the target point.</summary>
        public float StopDistance;
    }

    /// <summary>Which skill the unit wants to use on whom. Written by AI, manual orders and the blow back after a parry (CounterSystem), consumed by skill execution.</summary>
    public struct ActionIntent : IComponentData, IEnableableComponent
    {
        public ContentId SkillId;
        /// <summary>Whom; Entity.Null with a place in <see cref="Aim"/>.</summary>
        public Entity Target;
        /// <summary>The consumable used up to cast the skill; none for a plain skill.</summary>
        public ContentId ItemId;
        /// <summary>
        /// For a use by hand the place an aimed skill goes to, already within its reach but for a cone, which only points
        /// there, or the living unit the player named, which is <see cref="Target"/> then; none for every other use.
        /// </summary>
        public SkillAim Aim;
    }

    /// <summary>
    /// An effect on the unit. Its modifiers on the unit are its asset's scaled by <see cref="PowerPercent"/>, and its damage
    /// or healing over time is <see cref="HitDamage"/>; it keeps both until it is applied again (a raise of the skill doesn't change them).
    /// The buffer's order is by when each place was taken, and readers rely on it: a new effect goes last, one applied again
    /// keeps its place, one that replaces a rival of its exclusive group takes the rival's, and an end leaves the others' order.
    /// </summary>
    public struct ActiveEffect : IBufferElementData
    {
        /// <summary>
        /// The RemainingTicks of an effect without an end (a toggle's, whose asset lasts 0 ticks): never counted down; it goes
        /// only with its toggle, its unit's death or leaving the location.
        /// </summary>
        public const int Endless = int.MaxValue;
        /// <summary>The highest <see cref="Level"/> and <see cref="PowerPercent"/> it can hold; a content bake refuses more.</summary>
        public const int MaxStrength = ushort.MaxValue;

        public ContentId EffectId;
        public Entity Source;
        /// <summary>Counted down every tick (EffectTickSystem), but for <see cref="Endless"/>.</summary>
        public int RemainingTicks;
        /// <summary>The tick it landed in; it is counted down from the next one on.</summary>
        public uint AppliedTick;
        /// <summary>
        /// What each hit of it takes, or gives for one that heals, with its strength already in: counted from the source's stats
        /// when it landed (EffectRules.CalculateHit), so nothing the source does later changes it. In hundredths of a point; 0 for one
        /// without hits. Of two applications of one effect the one with more stays (ExclusiveEffects).
        /// </summary>
        public int HitDamage;
        // Two bytes each: with four, an enemy's chunk holds fewer than sixteen (dots-guidelines, Components: the chunk budget).
        private ushort _level;
        private ushort _powerPercent;

        /// <summary>The level of the use that applied it.</summary>
        public int Level
        {
            readonly get => _level;
            set => _level = (ushort)value;
        }

        /// <summary>
        /// A percent of the effect asset's modifiers: 100 is the asset's own strength, 0 no strength at all (zero modifiers),
        /// so an effect made by hand (a test, a tool) sets 100.
        /// </summary>
        public int PowerPercent
        {
            readonly get => _powerPercent;
            set => _powerPercent = (ushort)value;
        }
    }

    public struct EnemyUnit : IComponentData
    {
        public ContentId DefinitionId;
        /// <summary>Index into the location's SpawnSlotState buffer; -1 for an enemy not created by a spawn zone.</summary>
        public int SpawnSlotIndex;
    }

    public enum SkillUseResult
    {
        None = 0,
        Used = 10,
        OnCooldown = 20,
        OutOfRange = 30,
        InvalidTarget = 40,
        /// <summary>The intent named an item the user's inventory doesn't hold.</summary>
        NoItem = 50,
        /// <summary>
        /// The unit's previous swing has not landed yet, it is on its charge, or a knockback carries it (BusyUnits); nothing new
        /// starts.
        /// </summary>
        Swinging = 60,
        /// <summary>The user holds or wears none of the skill's types (SkillRequirements).</summary>
        RequirementsNotMet = 70,
        /// <summary>
        /// A buff, and nothing more, that none of its targets would take: each holds a higher level of it or of its group,
        /// or an equal one with more time left than it would last, or a healing over time that heals more a hit
        /// (ExclusiveEffects).
        /// </summary>
        StrongerEffectActive = 80,
        /// <summary>The user has mana, but less than the skill costs at the level it knows it at.</summary>
        NoMana = 90,
        /// <summary>The skill is a toggle: it is switched on and off (SwitchToggleRequest), never used.</summary>
        IsToggle = 100,
        /// <summary>
        /// A skill that needs a clear line, or a charge, at a target in range, but something is in the way (ShotLine): a wall, a tree or whatever else is on the
        /// wall layer, for a charge what is low too.
        /// </summary>
        NoClearLine = 110,
        /// <summary>The user is stunned (Stunned): it uses nothing until the stun runs out.</summary>
        Stunned = 120,
        /// <summary>The target stands nearer than the skill's MinRange (SkillReach.IsTooClose); asked only when a use starts.</summary>
        TooClose = 130,
        /// <summary>The target knows the skill, which is never used on one who does (SkillBlob.SkipsItsKnowers); asked before the range.</summary>
        TargetKnowsSkill = 140,
    }

    /// <summary>Outcome of the unit's last skill attempt; read by tests.</summary>
    public struct LastSkillResult : IComponentData
    {
        public SkillUseResult Value;
        public ContentId SkillId;
    }
}
