using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Picks the targets of a manually controlled character that the player has no say in: of a skill used by hand that goes at
    /// once (Pick), and of the basic attack of an idle one (NearestEnemy). Entity.Null when none is in range. Whom an aimed
    /// skill takes the player says, and it is never picked here.
    /// </summary>
    public struct HandUseTarget
    {
        private UnitSensor _sensor;
        private ShotLine _line;
        private CombatRules _rules;
        [ReadOnly] private ComponentLookup<LocalTransform> _transforms;
        [ReadOnly] private ComponentLookup<BodyRadius> _radii;
        [ReadOnly] private ComponentLookup<FinalStats> _stats;

        public HandUseTarget(
            UnitSensor sensor,
            in ShotLine line,
            in CombatRules rules,
            ComponentLookup<LocalTransform> transforms,
            ComponentLookup<BodyRadius> radii,
            ComponentLookup<FinalStats> stats)
        {
            _sensor = sensor;
            _line = line;
            _rules = rules;
            _transforms = transforms;
            _radii = radii;
            _stats = stats;
        }

        /// <summary>
        /// Self and Group: the character itself. EnemiesAround: <paramref name="attackTarget"/> (the living enemy here its attack
        /// order names, Entity.Null without one) while the skill's reach at <paramref name="level"/> covers it, else the nearest
        /// enemy it covers. Any other target needs the player to point: Entity.Null.
        /// </summary>
        public Entity Pick(Entity character, Entity attackTarget, ref SkillBlob skill, int level)
        {
            switch (skill.Target)
            {
                case SkillTarget.Self:
                case SkillTarget.Group:
                    return character;

                case SkillTarget.EnemiesAround:
                    var reach = _rules.ReachOf(ref skill, level, _stats[character].Value);
                    bool isCovered = attackTarget != Entity.Null && reach.Covers(Body(character), Body(attackTarget), _line);
                    return isCovered ? attackTarget : NearestEnemy(character, reach);

                default:
                    return Entity.Null;
            }
        }

        /// <summary>
        /// The nearest enemy the reach covers; Entity.Null for none. A shot casts one ray per enemy in range, nearest first, up to
        /// the first clear one.
        /// </summary>
        public Entity NearestEnemy(Entity character, in SkillReach reach)
        {
            var body = Body(character);
            if (!reach.NeedsLine)
            {
                return _sensor.TryFindNearest(body, reach.Range, CollisionLayers.Enemy, character, out var found) ? found : Entity.Null;
            }

            var inRange = new NativeList<SensedUnit>(16, Allocator.Temp);
            _sensor.CollectNearestFirst(body, reach.Range, CollisionLayers.Enemy, character, ref inRange);
            var nearest = Entity.Null;
            for (int i = 0; i < inRange.Length && nearest == Entity.Null; i++)
            {
                if (reach.Covers(body, Body(inRange[i].Unit), _line))
                {
                    nearest = inRange[i].Unit;
                }
            }

            inRange.Dispose();
            return nearest;
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }
    }
}
