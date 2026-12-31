using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// A charge in progress (enabled): UnitMovementSystem runs the unit straight at the target, and ChargeSystem, the only one
    /// that ends it, starts its blow on arrival. Whoever has it starts nothing new (BusyUnits). On characters
    /// and on enemies with a skill for it (EnemyBlob.CanCharge).
    /// </summary>
    public struct Charge : IComponentData, IEnableableComponent
    {
        public Entity Target;
        public ContentId SkillId;
        /// <summary>The skill's level when it started: its blow's (Swing.Level).</summary>
        public int Level;
        /// <summary>The tick in which it gives up, wherever the target is.</summary>
        public uint EndTick;
        /// <summary>
        /// Something broke it off (ActionBreaker): it moves nobody and holds nobody busy any more, and ChargeSystem ends it in its
        /// next update.
        /// </summary>
        public bool IsCancelled;

        /// <summary>
        /// Whether <paramref name="unit"/>, whose charge this is, still has somebody to run at: the skill exists and the target
        /// lives in the unit's location. One broken off is not asked about here.
        /// </summary>
        /// <param name="skillIndex">The skill's place in the content; negative when it is gone.</param>
        public readonly bool HasTarget(Entity unit, ref ContentBlob content, in LivingUnits living, out int skillIndex)
        {
            skillIndex = content.FindSkill(SkillId);
            return skillIndex >= 0 && living.IsAliveInLocationOf(Target, unit);
        }
    }
}
