using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// The skill rules that starting a swing and landing it share: which units a skill reaches (self, an enemy or ally
    /// alive in the user's location and in range, or the user's group in its location and in range), which attack is the
    /// user's basic attack, and the damage, heal, mana and effect requests of one target. A system creates it in OnCreate and
    /// updates it at the start of every OnUpdate.
    /// Rules callers rely on: a Group skill always reaches its user, and of the user's group only the members alive in its
    /// location whose bodies' edges are within the skill's Range of the user's (only the user for a unit without a group);
    /// an Ally skill may target the user itself.
    /// </summary>
    public struct SkillHits
    {
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<Character> _characters;
        private ComponentLookup<EnemyUnit> _enemies;
        private ComponentLookup<GroupMember> _groupMembers;
        private BufferLookup<GroupMemberEntry> _groupEntries;
        private BufferLookup<ActiveEffect> _effects;
        private EntityManager _entities;
        private EntityArchetype _damageArchetype;
        private EntityArchetype _healArchetype;
        private EntityArchetype _manaArchetype;
        private EntityArchetype _effectArchetype;

        /// <summary>Takes the read-only lookups and the request archetypes it needs; call in the system's OnCreate.</summary>
        public SkillHits(ref SystemState state)
        {
            _teams = state.GetComponentLookup<Team>(true);
            _dead = state.GetComponentLookup<Dead>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _characters = state.GetComponentLookup<Character>(true);
            _enemies = state.GetComponentLookup<EnemyUnit>(true);
            _groupMembers = state.GetComponentLookup<GroupMember>(true);
            _groupEntries = state.GetBufferLookup<GroupMemberEntry>(true);
            _effects = state.GetBufferLookup<ActiveEffect>(true);
            _entities = state.EntityManager;
            // A request entity is created with its archetype: one structural change instead of two.
            Span<ComponentType> request = stackalloc ComponentType[1];
            request[0] = ComponentType.ReadWrite<DamageRequest>();
            _damageArchetype = state.EntityManager.CreateArchetype(request);
            request[0] = ComponentType.ReadWrite<HealRequest>();
            _healArchetype = state.EntityManager.CreateArchetype(request);
            request[0] = ComponentType.ReadWrite<RestoreManaRequest>();
            _manaArchetype = state.EntityManager.CreateArchetype(request);
            request[0] = ComponentType.ReadWrite<ApplyEffectRequest>();
            _effectArchetype = state.EntityManager.CreateArchetype(request);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _teams.Update(ref state);
            _dead.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _finalStats.Update(ref state);
            _characters.Update(ref state);
            _enemies.Update(ref state);
            _groupMembers.Update(ref state);
            _groupEntries.Update(ref state);
            _effects.Update(ref state);
            _entities = state.EntityManager;
        }

        /// <summary>Built on demand from the current lookups, so it never holds stale copies of them.</summary>
        private LivingUnits Living => new LivingUnits(_teams, _dead, _entities);

        /// <summary>Fills <paramref name="targets"/> for the skill; returns Used when there is at least one valid target in range.</summary>
        public SkillUseResult CollectTargets(Entity user, Entity chosenTarget, ref SkillBlob skill, ref NativeList<Entity> targets)
        {
            targets.Clear();
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    targets.Add(user);
                    return SkillUseResult.Used;

                case SkillTarget.Group:
                    CollectGroup(user, ref skill, ref targets);
                    return SkillUseResult.Used;

                case SkillTarget.Enemy:
                case SkillTarget.Ally:
                    return CollectChosenTarget(user, chosenTarget, ref skill, ref targets);

                default:
                    return SkillUseResult.InvalidTarget;
            }
        }

        /// <summary>
        /// The targets of a use that starts now, the one check the swing start and hand use share: CollectTargets, then
        /// StrongerEffectActive when the use at <paramref name="level"/> is a buff and nothing more
        /// (ExclusiveEffects.IsBuffOnly) and none of its targets would take it, each holding a higher level of its effect or
        /// of the effect's group. Used when at least one would: the others keep theirs (ApplyEffectSystem drops theirs).
        /// </summary>
        public SkillUseResult CollectStartTargets(Entity user, Entity chosenTarget, ref SkillBlob skill, int level, BlobAssetReference<ContentBlob> content, ref NativeList<Entity> targets)
        {
            var result = CollectTargets(user, chosenTarget, ref skill, ref targets);
            var exclusive = default(ExclusiveEffects);
            if (result != SkillUseResult.Used || !exclusive.IsBuffOnly(ref skill, ref skill.AtLevel(level), ref content.Value))
            {
                return result;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (!_effects.TryGetBuffer(targets[i], out var effects) || exclusive.WouldTake(effects, skill.EffectId, level, ref content.Value))
                {
                    return SkillUseResult.Used;
                }
            }

            return SkillUseResult.StrongerEffectActive;
        }

        /// <summary>Whether the skill is the class basic attack of a character or the definition basic attack of an enemy.</summary>
        public bool IsBasicAttack(Entity unit, ContentId skillId, BlobAssetReference<ContentBlob> content)
        {
            if (_characters.HasComponent(unit))
            {
                int classIndex = content.Value.FindClass(_characters[unit].ClassId);
                return classIndex >= 0 && content.Value.Classes[classIndex].BasicAttackSkillId == skillId;
            }

            if (_enemies.HasComponent(unit))
            {
                int enemyIndex = content.Value.FindEnemy(_enemies[unit].DefinitionId);
                return enemyIndex >= 0 && content.Value.Enemies[enemyIndex].BasicAttackSkillId == skillId;
            }

            return false;
        }

        /// <summary>
        /// Requests the skill's damage, heal, mana and effect for one target, with the user's stats as they are now and the
        /// values of <paramref name="level"/>, the skill's level <paramref name="levelNumber"/> the use counts at (its effect
        /// lands with that level and the level's power). A damaging hit sums its physical and magic parts
        /// (CombatRules.CalculateDamage), then varies by the damage spread (drawn first), then may crit, rolled with
        /// <paramref name="crit"/> (chance x, power y); heals, mana and effects never crit.
        /// </summary>
        public void Request(Entity user, Entity target, ref SkillBlob skill, ref SkillLevelBlob level, int levelNumber, in StatBlock userStats, int2 crit, in CombatRules rules, ref SimRandom random, ref EntityCommandBuffer commands)
        {
            if (level.Damages)
            {
                // Read in place: the indexer would copy the whole StatBlock.
                ref readonly var targetStats = ref _finalStats.GetRefRO(target).ValueRO.Value;
                int amount = rules.CalculateDamage(userStats.Attack, level.DamagePercent, targetStats.Defense, userStats.MagicAttack, level.MagicDamagePercent, targetStats.MagicDefense);
                amount = rules.ApplySpread(ref random, amount);
                bool isCritical = rules.RollCrit(ref random, crit.x);
                if (isCritical)
                {
                    amount = rules.ApplyCrit(amount, crit.y);
                }

                var damage = commands.CreateEntity(_damageArchetype);
                commands.SetComponent(damage, new DamageRequest { Target = target, Source = user, Amount = amount, IsCritical = isCritical });
            }

            if (level.Heals)
            {
                int amount = rules.CalculateHeal(_finalStats[target].Value.MaxHp, level.HealPercent, level.HealAmount);
                var heal = commands.CreateEntity(_healArchetype);
                commands.SetComponent(heal, new HealRequest { Target = target, Source = user, Amount = amount });
            }

            if (level.RestoresMana)
            {
                int amount = rules.CalculateManaRestore(_finalStats[target].Value.MaxMana, level.ManaPercent);
                var restore = commands.CreateEntity(_manaArchetype);
                commands.SetComponent(restore, new RestoreManaRequest { Target = target, Amount = amount });
            }

            if (!skill.EffectId.IsNone)
            {
                var effect = commands.CreateEntity(_effectArchetype);
                commands.SetComponent(effect, new ApplyEffectRequest
                {
                    Target = target,
                    Source = user,
                    EffectId = skill.EffectId,
                    ChancePermille = skill.EffectChancePermille,
                    Level = levelNumber,
                    PowerPercent = level.EffectPowerPercent,
                });
            }
        }

        /// <summary>The chosen unit when it is alive in the user's location, on the side the skill wants and in range.</summary>
        private SkillUseResult CollectChosenTarget(Entity user, Entity chosenTarget, ref SkillBlob skill, ref NativeList<Entity> targets)
        {
            bool wantsEnemy = skill.Target == SkillTarget.Enemy;
            if (!Living.IsAliveInLocationOf(chosenTarget, user) || (_teams[chosenTarget].Value != _teams[user].Value) != wantsEnemy)
            {
                return SkillUseResult.InvalidTarget;
            }

            if (Body(user).EdgeDistanceTo(Body(chosenTarget)) > skill.Range)
            {
                return SkillUseResult.OutOfRange;
            }

            targets.Add(chosenTarget);
            return SkillUseResult.Used;
        }

        /// <summary>
        /// The user and every member of its group that GroupReach reaches (alive in its location, its edge within the
        /// skill's Range of the user's); an enemy has no group.
        /// </summary>
        private void CollectGroup(Entity user, ref SkillBlob skill, ref NativeList<Entity> targets)
        {
            if (!_groupMembers.HasComponent(user) || !_groupEntries.HasBuffer(_groupMembers[user].Group))
            {
                targets.Add(user);
                return;
            }

            var reach = new GroupReach(Living, _transforms, _radii, _entities);
            int locationIndex = LocationOf(user);
            var body = Body(user);
            var members = _groupEntries[_groupMembers[user].Group];
            for (int i = 0; i < members.Length; i++)
            {
                var member = members[i].Character;
                if (member == user || reach.Reaches(body, locationIndex, member, skill.Range))
                {
                    targets.Add(member);
                }
            }
        }

        private int LocationOf(Entity unit)
        {
            return _entities.GetSharedComponent<LocationId>(unit).Index;
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }
    }
}
