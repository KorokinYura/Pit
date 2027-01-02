using System;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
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
    /// alive in the user's location and in reach, with the enemies around it for a skill with an area, every enemy around the
    /// user or in a cone in front of it, the user's group in its location and in range, or a dead member of it whose body lies in
    /// reach), and the damage, heal, mana, effect, push and revive requests of one target. ProjectileFlightSystem lands its
    /// shots, bursts too, through the same rules. A system creates it in OnCreate and updates it at the start of every OnUpdate. Rules
    /// callers rely on: a Group skill always reaches its user, and of the user's group only the members alive in its location
    /// whose bodies' edges are within the skill's Range of the user's (only the user for a unit without a group); an Ally skill
    /// may target the user itself, unless it skips those who know it.
    /// </summary>
    public struct SkillHits
    {
        private ComponentLookup<Team> _teams;
        private ComponentLookup<Dead> _dead;
        private ComponentLookup<LocalTransform> _transforms;
        private ComponentLookup<BodyRadius> _radii;
        private ComponentLookup<FinalStats> _finalStats;
        private ComponentLookup<GroupMember> _groupMembers;
        private ComponentLookup<Fallen> _fallen;
        private ComponentLookup<FallenBody> _bodies;
        private BufferLookup<GroupMemberEntry> _groupEntries;
        private BufferLookup<ActiveEffect> _effects;
        private ComponentLookup<Push> _pushes;
        private ComponentLookup<Parry> _parries;
        private StunnedUnits _stunned;
        private SkillLevels _levels;
        private EntityManager _entities;
        private EntityArchetype _damageArchetype;
        private EntityArchetype _healArchetype;
        private EntityArchetype _manaArchetype;
        private EntityArchetype _effectArchetype;
        private EntityArchetype _reviveArchetype;
        private EntityArchetype _pushArchetype;
        private EntityArchetype _areaArchetype;

        /// <summary>Takes the read-only lookups and the request and event archetypes it needs; call in the system's OnCreate.</summary>
        public SkillHits(ref SystemState state)
        {
            _teams = state.GetComponentLookup<Team>(true);
            _dead = state.GetComponentLookup<Dead>(true);
            _transforms = state.GetComponentLookup<LocalTransform>(true);
            _radii = state.GetComponentLookup<BodyRadius>(true);
            _finalStats = state.GetComponentLookup<FinalStats>(true);
            _groupMembers = state.GetComponentLookup<GroupMember>(true);
            _fallen = state.GetComponentLookup<Fallen>(true);
            _bodies = state.GetComponentLookup<FallenBody>(true);
            _groupEntries = state.GetBufferLookup<GroupMemberEntry>(true);
            _effects = state.GetBufferLookup<ActiveEffect>(true);
            _pushes = state.GetComponentLookup<Push>(true);
            _parries = state.GetComponentLookup<Parry>(true);
            _stunned = new StunnedUnits(ref state);
            _levels = new SkillLevels(ref state);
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
            request[0] = ComponentType.ReadWrite<ReviveRequest>();
            _reviveArchetype = state.EntityManager.CreateArchetype(request);
            request[0] = ComponentType.ReadWrite<PushRequest>();
            _pushArchetype = state.EntityManager.CreateArchetype(request);
            Span<ComponentType> area = stackalloc ComponentType[] { ComponentType.ReadWrite<AreaHitEvent>(), ComponentType.ReadWrite<SimEvent>() };
            _areaArchetype = state.EntityManager.CreateArchetype(area);
        }

        /// <summary>Brings the lookups up to date; call at the start of every OnUpdate before using it.</summary>
        public void Update(ref SystemState state)
        {
            _teams.Update(ref state);
            _dead.Update(ref state);
            _transforms.Update(ref state);
            _radii.Update(ref state);
            _finalStats.Update(ref state);
            _groupMembers.Update(ref state);
            _fallen.Update(ref state);
            _bodies.Update(ref state);
            _groupEntries.Update(ref state);
            _effects.Update(ref state);
            _pushes.Update(ref state);
            _parries.Update(ref state);
            _stunned.Update(ref state);
            _levels.Update(ref state);
            _entities = state.EntityManager;
        }

        /// <summary>Built on demand from the current lookups, so it never holds stale copies of them.</summary>
        private LivingUnits Living => new LivingUnits(_teams, _dead, _entities);

        /// <summary>
        /// Fills <paramref name="targets"/> for the skill; returns Used when there is at least one valid target in range. The
        /// impact's check: it asks for no clear line and no MinRange, so a target that stepped behind a tree or nearer during the
        /// swing is still hit. The range is the one at <paramref name="level"/>.
        /// EnemiesAround and EnemiesInCone ignore the chosen target and are OutOfRange with nobody around or in the cone, which
        /// points along <paramref name="direction"/> (DirectionOf at the swing's start). An area around the
        /// target is wider by <paramref name="extraAreaRadius"/>, what the use's upgrades add; the target itself must be in the
        /// skill's own range unless <paramref name="isAnyDistance"/>: the use lands on it wherever in the location it went. A shot
        /// is launched at its target alone: who its burst hits is asked when it arrives. A use at a
        /// place (<paramref name="aim"/>) has no target: an area around it is collected there, OutOfRange with nobody in it, its
        /// range not asked for again; a cone needs only its direction; a shot at a place is launched without asking here. A
        /// FallenAlly skill's target is the dead character, not its body.
        /// </summary>
        public SkillUseResult CollectTargets(Entity user, Entity chosenTarget, in SkillAim aim, bool isAnyDistance, float2 direction, float extraAreaRadius, ref SkillBlob skill, int level, in CombatRules rules, UnitSensor sensor, ref NativeList<Entity> targets)
        {
            targets.Clear();
            switch (skill.Target)
            {
                case SkillTarget.Self:
                    targets.Add(user);
                    return SkillUseResult.Used;

                case SkillTarget.Group:
                    CollectGroup(user, rules.ReachOf(ref skill, level, _finalStats[user].Value).Range, ref targets);
                    return SkillUseResult.Used;

                case SkillTarget.Enemy when aim.IsPlace:
                    CollectArea(aim.Place, _teams[user].Value, skill.RadiusAtImpact(extraAreaRadius), skill.MaxTargets, Entity.Null, sensor, ref targets);
                    return targets.Length > 0 ? SkillUseResult.Used : SkillUseResult.OutOfRange;

                case SkillTarget.Enemy:
                case SkillTarget.Ally:
                    var result = CollectChosenTarget(user, chosenTarget, isAnyDistance, ref skill, rules.ReachOf(ref skill, level, _finalStats[user].Value), ref targets);
                    float areaRadius = skill.RadiusAtImpact(extraAreaRadius);
                    if (result == SkillUseResult.Used && areaRadius > 0f)
                    {
                        CollectArea(_transforms[chosenTarget].Position.xy, _teams[user].Value, areaRadius, skill.MaxTargets, chosenTarget, sensor, ref targets);
                    }

                    return result;

                case SkillTarget.EnemiesAround:
                    CollectOpponents(Body(user), _teams[user].Value, rules.ReachOf(ref skill, level, _finalStats[user].Value).Range, skill.MaxTargets, Entity.Null, sensor, ref targets);
                    return targets.Length > 0 ? SkillUseResult.Used : SkillUseResult.OutOfRange;

                case SkillTarget.EnemiesInCone:
                    CollectCone(rules.ConeOf(ref skill, level, Body(user), direction, _finalStats[user].Value), _teams[user].Value, skill.MaxTargets, sensor, ref targets);
                    return targets.Length > 0 ? SkillUseResult.Used : SkillUseResult.OutOfRange;

                case SkillTarget.FallenAlly:
                    return CollectFallenMember(user, chosenTarget, rules.ReachOf(ref skill, level, _finalStats[user].Value), ref targets);

                default:
                    return SkillUseResult.InvalidTarget;
            }
        }

        /// <summary>
        /// The targets of a use that starts now, the one check the swing start and hand use share. At a place
        /// (<paramref name="aim"/>, already within reach) it needs nobody: NoClearLine for a skill that needs a line and whose line there is blocked, else
        /// Used, and <paramref name="targets"/> stays empty. On a target: InvalidTarget for a cone without a living enemy here to
        /// point at, then CollectTargets, then TooClose for a target nearer than the skill's MinRange, then NoClearLine for such a skill
        /// whose line to its target is blocked or a charge whose body doesn't fit through to it, then StrongerEffectActive when
        /// the use at <paramref name="level"/> is a buff and nothing more (ExclusiveEffects.IsBuffOnly) and none of its targets
        /// would take it, each holding a higher level of its effect or of the effect's group, or a healing over time that gives
        /// more than this one would with the user's stats of now. Used when at least one would: the
        /// others keep theirs (ApplyEffectSystem drops theirs).
        /// </summary>
        public SkillUseResult CollectStartTargets(Entity user, Entity chosenTarget, in SkillAim aim, ref SkillBlob skill, int level, BlobAssetReference<ContentBlob> content, in CombatRules rules, in EffectRules effectRules, in ShotLine line, UnitSensor sensor, ref NativeList<Entity> targets)
        {
            if (aim.IsPlace)
            {
                targets.Clear();
                return aim.IsLineClear(_transforms[user].Position.xy, ref skill, line) ? SkillUseResult.Used : SkillUseResult.NoClearLine;
            }

            if (skill.Target == SkillTarget.EnemiesInCone && !IsAliveOnSide(user, chosenTarget, wantsEnemy: true))
            {
                targets.Clear();
                return SkillUseResult.InvalidTarget;
            }

            // Whether a use may start never depends on upgrades: whoever an extra area adds stands beside a target in range. One the
            // player named must be in range at the start too.
            var result = CollectTargets(user, chosenTarget, aim, isAnyDistance: false, DirectionOf(user, chosenTarget, aim, ref skill), 0f, ref skill, level, rules, sensor, ref targets);
            var reach = rules.ReachOf(ref skill, level, _finalStats[user].Value);
            if (result == SkillUseResult.Used && (reach.NeedsLine || reach.MinRange > 0f))
            {
                bool isTooClose = reach.IsTooClose(Body(user), Body(chosenTarget));
                if (isTooClose || !reach.Covers(Body(user), Body(chosenTarget), line))
                {
                    targets.Clear();
                    return isTooClose ? SkillUseResult.TooClose : SkillUseResult.NoClearLine;
                }
            }

            if (result != SkillUseResult.Used || !default(ExclusiveEffects).IsBuffOnly(ref skill, ref skill.AtLevel(level), ref content.Value))
            {
                return result;
            }

            for (int i = 0; i < targets.Length; i++)
            {
                if (WouldTakeEffect(user, targets[i], ref skill, level, effectRules, ref content.Value))
                {
                    return SkillUseResult.Used;
                }
            }

            return SkillUseResult.StrongerEffectActive;
        }

        /// <summary>
        /// Whether the user's use at <paramref name="level"/> on this unit alone would be StrongerEffectActive, wherever it stands:
        /// a buff and nothing more that it would not take. Asked before a character walks up to it (ManualOrders).
        /// </summary>
        public bool IsBuffRefused(Entity user, Entity target, ref SkillBlob skill, int level, in EffectRules effectRules, BlobAssetReference<ContentBlob> content)
        {
            return default(ExclusiveEffects).IsBuffOnly(ref skill, ref skill.AtLevel(level), ref content.Value)
                && !WouldTakeEffect(user, target, ref skill, level, effectRules, ref content.Value);
        }

        /// <summary>
        /// The way a cone used on this unit, or at the aim's place, now points: from the user's center to there, a unit vector,
        /// and along the x axis when the two are on one spot. For another skill used at a place the way there, zero on one spot;
        /// zero for one used on a unit.
        /// </summary>
        public float2 DirectionOf(Entity user, Entity chosenTarget, in SkillAim aim, ref SkillBlob skill)
        {
            if (skill.Target != SkillTarget.EnemiesInCone && !aim.IsPlace)
            {
                return float2.zero;
            }

            // A cone used on a unit points as one aimed at the unit's center does.
            var goal = aim.IsPlace ? aim : new SkillAim { Kind = AimKind.Place, Place = _transforms[chosenTarget].Position.xy };
            return goal.DirectionFrom(_transforms[user].Position.xy, ref skill);
        }

        /// <summary>
        /// Every living opponent of the team whose edge is within <paramref name="radius"/> of the point, nearest first (ties by
        /// PersistentId), at most <paramref name="maxTargets"/> of them unless it is 0; walls don't matter. The living target the
        /// area lands on, <paramref name="first"/>, is always hit and comes before all, under a cap too; Entity.Null for none.
        /// It asks for a team, not for a user, who may be gone. Clears <paramref name="targets"/> first.
        /// </summary>
        public void CollectArea(float2 center, TeamKind userTeam, float radius, int maxTargets, Entity first, UnitSensor sensor, ref NativeList<Entity> targets)
        {
            CollectOpponents(new UnitBody(center, 0f), userTeam, radius, maxTargets, first, sensor, ref targets);
        }

        /// <summary>
        /// Every living opponent of the team whose body touches the cone, in CollectArea's order and with its cap; walls don't
        /// matter. Clears <paramref name="targets"/> first.
        /// </summary>
        public void CollectCone(in ConeArea cone, TeamKind userTeam, int maxTargets, UnitSensor sensor, ref NativeList<Entity> targets)
        {
            targets.Clear();
            var found = new NativeList<SensedUnit>(16, Allocator.Temp);
            sensor.CollectNearestFirst(new UnitBody(cone.Apex, 0f), cone.Reach, default(CollisionLayers).OpponentsOf(userTeam), Entity.Null, ref found);
            for (int i = 0; i < found.Length && (maxTargets == 0 || targets.Length < maxTargets); i++)
            {
                if (cone.Overlaps(Body(found[i].Unit)))
                {
                    targets.Add(found[i].Unit);
                }
            }

            found.Dispose();
        }

        /// <summary>
        /// The opponents within an edge distance of the body, nearest first, after <paramref name="first"/> (the target of an
        /// area around it, always hit; Entity.Null for none), cut at the cap when it is above 0.
        /// </summary>
        private void CollectOpponents(in UnitBody origin, TeamKind userTeam, float maxEdgeDistance, int maxTargets, Entity first, UnitSensor sensor, ref NativeList<Entity> targets)
        {
            targets.Clear();
            if (first != Entity.Null)
            {
                targets.Add(first);
            }

            var found = new NativeList<SensedUnit>(16, Allocator.Temp);
            sensor.CollectNearestFirst(origin, maxEdgeDistance, default(CollisionLayers).OpponentsOf(userTeam), first, ref found);
            for (int i = 0; i < found.Length && (maxTargets == 0 || targets.Length < maxTargets); i++)
            {
                targets.Add(found[i].Unit);
            }

            found.Dispose();
        }

        /// <summary>Raises the event of one area that landed, whomever it hurt.</summary>
        public void RaiseArea(in AreaHitEvent area, ref EntityCommandBuffer commands)
        {
            commands.SetComponent(commands.CreateEntity(_areaArchetype), area);
        }

        /// <summary>
        /// Requests the skill's damage, heal, mana, effect, push and rise for one target, with the stats, crit and level of
        /// <paramref name="origin"/> and the target's stats as they are now (the effect lands with that level and the level's
        /// power). A hit may be parried (drawn first, and only where it can be): then a damage of 0 that says so is all that is
        /// requested. A damaging hit may be blocked (drawn next, and only where it can be), sums its physical and magic parts
        /// (CombatRules.CalculateDamage), of which a blow of a pair of weapons takes its share, then varies by the damage spread, then
        /// may crit, and last changes by the
        /// user's DamageDealt (CombatRules.ApplyDamageDealt);
        /// heals, mana, effects, pushes and rises never crit. A basic attack that flies has the user's ShotMagic on top of its
        /// magic percent; a blow and a skill's shot don't. A push goes the way PushWay says. A raised target is no unit:
        /// nothing of it but its fall is read. Returns whether the hit was parried.
        /// </summary>
        public bool Request(in HitOrigin origin, Entity target, ref SkillBlob skill, ref ContentBlob content, in CombatRules rules, ref SimRandom random, ref EntityCommandBuffer commands)
        {
            ref var level = ref skill.AtLevel(origin.Level);
            if (IsParried(origin, target, ref skill, ref level, rules, ref random))
            {
                var parried = commands.CreateEntity(_damageArchetype);
                commands.SetComponent(parried, new DamageRequest { Target = target, Source = origin.Credited, IsParried = true, SkillId = skill.Id });
                return true;
            }

            if (level.Damages)
            {
                bool isBlocked = IsBlocked(target, ref skill, ref level, rules, ref random);
                int amount = rules.ApplySpread(ref random, DamageBeforeSpread(origin, target, ref skill, rules, isBlocked));
                bool isCritical = rules.RollCrit(ref random, origin.Crit.x);
                if (isCritical)
                {
                    amount = rules.ApplyCrit(amount, origin.Crit.y);
                }

                amount = rules.ApplyDamageDealt(amount, origin.Stats.DamageDealt);

                var damage = commands.CreateEntity(_damageArchetype);
                commands.SetComponent(damage, new DamageRequest { Target = target, Source = origin.Credited, Amount = amount, IsCritical = isCritical, IsBlocked = isBlocked, SkillId = skill.Id, IsShot = origin.IsShot, ShotWay = origin.ShotWay });
            }

            if (level.Heals)
            {
                int amount = rules.CalculateHeal(_finalStats[target].Value.MaxHp, level.HealPercent, level.HealAmount, origin.Stats.MagicAttack, level.HealMagicPercent, origin.Stats.HealDealt);
                var heal = commands.CreateEntity(_healArchetype);
                commands.SetComponent(heal, new HealRequest { Target = target, Source = origin.User, Amount = amount });
            }

            if (level.RestoresMana)
            {
                int amount = rules.CalculateManaRestore(_finalStats[target].Value.MaxMana, level.ManaPercent, level.ManaAmount);
                var restore = commands.CreateEntity(_manaArchetype);
                commands.SetComponent(restore, new RestoreManaRequest { Target = target, Amount = amount });
            }

            if (level.Revives)
            {
                var revive = commands.CreateEntity(_reviveArchetype);
                commands.SetComponent(revive, new ReviveRequest { Character = target, Percent = level.RevivePercent });
            }

            if (!skill.EffectId.IsNone)
            {
                RequestEffect(origin, target, skill.EffectId, skill.EffectChancePermille, level.EffectPowerPercent, ref commands);
            }

            int upgradeIndex = origin.EffectUpgradeId.IsNone ? -1 : content.FindSkill(origin.EffectUpgradeId);
            if (upgradeIndex >= 0)
            {
                ref var upgrade = ref content.Skills[upgradeIndex];
                RequestEffect(origin, target, upgrade.ExtraEffectId, upgrade.EffectChancePermille, upgrade.AtLevel(1).EffectPowerPercent, ref commands);
            }

            if (skill.PushDistance > 0f)
            {
                var push = commands.CreateEntity(_pushArchetype);
                commands.SetComponent(push, new PushRequest { Target = target, Source = origin.User, Direction = PushWay(origin, target), Distance = skill.PushDistance });
            }

            return false;
        }

        /// <summary>
        /// The least the skill's hit takes from this target as both are now, whatever is rolled: blocked if it ever can be, the lowest
        /// spread and no crit. A stunned target counts as one that blocks: the stun may be over when a shot lands. 0 for a skill that
        /// does no damage and for a target that is no unit.
        /// </summary>
        public int LeastDamage(in HitOrigin origin, Entity target, ref SkillBlob skill, in CombatRules rules)
        {
            ref var level = ref skill.AtLevel(origin.Level);
            if (!level.Damages || !_finalStats.HasComponent(target))
            {
                return 0;
            }

            int amount = DamageBeforeSpread(origin, target, ref skill, rules, CanEverBlock(target, ref skill, ref level));
            return rules.ApplyDamageDealt(rules.LeastSpread(amount), origin.Stats.DamageDealt);
        }

        /// <summary>What a projectile's hit counts with: its shooter as it was at the launch. Whom it is credited to and its way are the landing's to say.</summary>
        public HitOrigin OriginOf(in Projectile projectile)
        {
            return new HitOrigin { User = projectile.Source, Level = projectile.Level, EffectUpgradeId = projectile.EffectUpgradeId, Stats = projectile.SourceStats, Crit = projectile.Crit, AttackShare = projectile.AttackShare, IsShot = true };
        }

        /// <summary>A physical skill with a physical part, a basic attack among them: what a shield can block and, from near, a pair of swords parry.</summary>
        private bool IsBlow(ref SkillBlob skill, ref SkillLevelBlob level)
        {
            return skill.Kind == SkillKind.Physical && level.DamagePercent > 0;
        }

        /// <summary>One stunned or carried by a push neither blocks nor parries, and nothing is drawn for it.</summary>
        private bool CanDefend(Entity target)
        {
            return !_stunned.Contains(target) && !(_pushes.HasComponent(target) && _pushes.IsComponentEnabled(target));
        }

        /// <summary>
        /// Rolls whether the target parries the hit that lands now: a blow, no shot. Whoever has no chance costs one lookup and draws
        /// nothing.
        /// </summary>
        private bool IsParried(in HitOrigin origin, Entity target, ref SkillBlob skill, ref SkillLevelBlob level, in CombatRules rules, ref SimRandom random)
        {
            return !origin.IsShot
                && IsBlow(ref skill, ref level)
                && _parries.TryGetComponent(target, out var parry)
                && parry.ChancePermille > 0
                && CanDefend(target)
                && rules.RollParry(ref random, parry.ChancePermille);
        }

        /// <summary>
        /// Whether the target could block this skill's hit if nothing held it: a blow or a shot (<see cref="IsBlow"/>), against one
        /// that has both a chance and a defense to block with. A chance without a held shield has no BlockDefense beside it.
        /// </summary>
        private bool CanEverBlock(Entity target, ref SkillBlob skill, ref SkillLevelBlob level)
        {
            if (!IsBlow(ref skill, ref level))
            {
                return false;
            }

            ref readonly var targetStats = ref _finalStats.GetRefRO(target).ValueRO.Value;
            return targetStats.BlockDefense > 0 && targetStats.BlockChance > 0;
        }

        /// <summary>Rolls whether the target blocks the hit that lands now.</summary>
        private bool IsBlocked(Entity target, ref SkillBlob skill, ref SkillLevelBlob level, in CombatRules rules, ref SimRandom random)
        {
            return CanEverBlock(target, ref skill, ref level)
                && CanDefend(target)
                && rules.RollBlock(ref random, _finalStats.GetRefRO(target).ValueRO.Value.BlockChance);
        }

        /// <summary>
        /// A damaging hit's two parts against the target's defenses of now, the physical one against its BlockDefense too when it is
        /// blocked, and the share of them the hit takes.
        /// </summary>
        private int DamageBeforeSpread(in HitOrigin origin, Entity target, ref SkillBlob skill, in CombatRules rules, bool isBlocked)
        {
            ref var level = ref skill.AtLevel(origin.Level);
            // Read in place: the indexer would copy the whole StatBlock.
            ref readonly var targetStats = ref _finalStats.GetRefRO(target).ValueRO.Value;
            int magicPercent = level.MagicDamagePercent + (skill.IsBasicAttack && skill.IsShot ? origin.Stats.ShotMagic : 0);
            int defense = isBlocked ? (int)math.min((long)targetStats.Defense + targetStats.BlockDefense, int.MaxValue) : targetStats.Defense;
            int amount = rules.CalculateDamage(origin.Stats.Attack, level.DamagePercent, defense, origin.Stats.MagicAttack, magicPercent, targetStats.MagicDefense);
            return rules.TakeShare(amount, origin.AttackShare);
        }

        private void RequestEffect(in HitOrigin origin, Entity target, ContentId effectId, int chancePermille, int powerPercent, ref EntityCommandBuffer commands)
        {
            var effect = commands.CreateEntity(_effectArchetype);
            commands.SetComponent(effect, new ApplyEffectRequest
            {
                Target = target,
                Source = origin.User,
                EffectId = effectId,
                ChancePermille = chancePermille,
                Level = origin.Level,
                PowerPercent = powerPercent,
                Attack = origin.Stats.Attack,
                MagicAttack = origin.Stats.MagicAttack,
                HealDealt = origin.Stats.HealDealt,
            });
        }

        /// <summary>
        /// The way a hit pushes its target: a projectile's along HitOrigin.ShotWay (its user may be gone), a swing's from the
        /// user's center to the target's, and along the x axis when the two are on one spot.
        /// </summary>
        private float2 PushWay(in HitOrigin origin, Entity target)
        {
            var way = origin.IsShot ? origin.ShotWay : _transforms[target].Position.xy - _transforms[origin.User].Position.xy;
            return math.normalizesafe(way, new float2(1f, 0f));
        }

        private bool WouldTakeEffect(Entity user, Entity target, ref SkillBlob skill, int level, in EffectRules effectRules, ref ContentBlob content)
        {
            if (!_effects.TryGetBuffer(target, out var effects))
            {
                return true;
            }

            // Asked for buffs alone (IsBuffOnly), which no resistance shortens; the effect is in the content then.
            ref var effect = ref content.Effects[content.FindEffect(skill.EffectId)];
            // Read in place: the indexer would copy the whole StatBlock.
            ref readonly var stats = ref _finalStats.GetRefRO(user).ValueRO.Value;
            int hitAmount = effectRules.CalculateHit(ref effect, stats.Attack, stats.MagicAttack, stats.HealDealt, skill.AtLevel(level).EffectPowerPercent);
            return default(ExclusiveEffects).WouldTake(effects, skill.EffectId, level, effect.FullTicks, hitAmount, ref content, out _);
        }

        /// <summary>
        /// The chosen unit when it is alive in the user's location, on the side the skill wants and in range, or at any distance. That it
        /// knows a skill which skips its knowers is said before the range, so nobody walks up to it (ManualOrders).
        /// </summary>
        private SkillUseResult CollectChosenTarget(Entity user, Entity chosenTarget, bool isAnyDistance, ref SkillBlob skill, in SkillReach reach, ref NativeList<Entity> targets)
        {
            if (!IsAliveOnSide(user, chosenTarget, wantsEnemy: skill.Target == SkillTarget.Enemy))
            {
                return SkillUseResult.InvalidTarget;
            }

            if (skill.SkipsItsKnowers && _levels.Knows(chosenTarget, skill.Id))
            {
                return SkillUseResult.TargetKnowsSkill;
            }

            if (!isAnyDistance && !reach.IsInRange(Body(user), Body(chosenTarget)))
            {
                return SkillUseResult.OutOfRange;
            }

            targets.Add(chosenTarget);
            return SkillUseResult.Used;
        }

        /// <summary>
        /// The chosen character when it is a dead member of the user's group whose body lies in the user's location, doesn't get
        /// up yet (FallenReach) and is in range.
        /// </summary>
        private SkillUseResult CollectFallenMember(Entity user, Entity chosenTarget, in SkillReach reach, ref NativeList<Entity> targets)
        {
            var fallenReach = new FallenReach(_fallen, _bodies, _transforms, _entities);
            if (!AreInOneGroup(user, chosenTarget) || !fallenReach.TryFindPlace(chosenTarget, LocationOf(user), out var place))
            {
                return SkillUseResult.InvalidTarget;
            }

            if (!reach.IsInRange(Body(user), new UnitBody(place, 0f)))
            {
                return SkillUseResult.OutOfRange;
            }

            targets.Add(chosenTarget);
            return SkillUseResult.Used;
        }

        private bool AreInOneGroup(Entity user, Entity other)
        {
            return _groupMembers.TryGetComponent(user, out var own)
                && _groupMembers.TryGetComponent(other, out var others)
                && own.Group != Entity.Null
                && own.Group == others.Group;
        }

        /// <summary>The unit is alive in the user's location and its enemy, or on its side when no enemy is wanted.</summary>
        private bool IsAliveOnSide(Entity user, Entity unit, bool wantsEnemy)
        {
            return Living.IsAliveInLocationOf(unit, user) && (_teams[unit].Value != _teams[user].Value) == wantsEnemy;
        }

        /// <summary>
        /// The user and every member of its group that GroupReach reaches (alive in its location, its edge within the
        /// skill's range of the user's); an enemy has no group.
        /// </summary>
        private void CollectGroup(Entity user, float range, ref NativeList<Entity> targets)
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
                if (member == user || reach.Reaches(body, locationIndex, member, range))
                {
                    targets.Add(member);
                }
            }
        }

        /// <summary>
        /// Whether the swing's target died after the swing began (for a later hit, after the hit before), though it may be up again: a
        /// use on the dead was at another fall, one on a unit named by hand at its last life.
        /// A use on the dead starts at the earliest in the tick after the fall (death comes last in a tick), so the fall it
        /// was used on is always before StartTick, for an instant one too.
        /// </summary>
        public bool HasFallenSinceStart(in Swing swing)
        {
            return _fallen.TryGetComponent(swing.Target, out var fall) && fall.HasFallenSince(swing.StartTick);
        }

        /// <summary>
        /// The swing's target is dead, has left the user's location or has fallen since the swing's start, although a Rejoin may have
        /// raised it since.
        /// </summary>
        public bool IsTargetLost(Entity user, in Swing swing)
        {
            return !Living.IsStillAliveInLocationOf(swing.Target, user, swing.StartTick, _fallen);
        }

        /// <summary>The index of the location a unit is in.</summary>
        public int LocationOf(Entity unit)
        {
            return _entities.GetSharedComponent<LocationId>(unit).Index;
        }

        /// <summary>From edge to edge, as every range counts.</summary>
        public float EdgeDistanceBetween(Entity unit, Entity other)
        {
            return Body(unit).EdgeDistanceTo(Body(other));
        }

        private UnitBody Body(Entity unit)
        {
            return new UnitBody(_transforms[unit].Position.xy, _radii[unit].Value);
        }
    }
}
