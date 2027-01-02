using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Sim.Units
{
    /// <summary>
    /// Records, into a command buffer, the components that turn an entity into a unit in a location
    /// (transform, physics body, combat state, intents, swing, a player's own state) removes them again when it leaves, and moves a player's unit to another location.
    /// Skill cooldowns are not among them: a character keeps its SkillCooldown buffer (ready ticks) from hire on, so leaving a
    /// location (death, recall) never resets them; an enemy gets its buffer when it is created.
    /// </summary>
    public struct UnitFactory
    {
        private EntityCommandBuffer _commands;

        public UnitFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        /// <summary>
        /// Makes the entity a unit. The entity must not be a unit yet; a type it already has keeps its value (the set
        /// overload only adds missing types with defaults). It starts with <paramref name="health"/>, and a player's unit with
        /// <paramref name="mana"/> (the maxima, but for a character raised where it lay); an enemy has neither mana nor a
        /// regeneration.
        /// </summary>
        public void AddUnitComponents(Entity unit, int locationIndex, float2 position, float2 homePosition, TeamKind team, float bodyRadius, BlobAssetReference<Collider> collider, int health, int mana)
        {
            // Three structural changes, for a player's unit four, instead of one per component: the shared LocationId with its
            // value, then the body, state and player sets with default values; the values that are not default are set after.
            _commands.AddSharedComponent(unit, new LocationId { Index = locationIndex });
            _commands.AddComponent(unit, new ComponentTypeSet(BodyTypes()));
            _commands.AddComponent(unit, new ComponentTypeSet(StateTypes()));
            if (team == TeamKind.Players)
            {
                _commands.AddComponent(unit, new ComponentTypeSet(PlayerTypes()));
            }

            // Dynamic body on the ground plane: no gravity, no rotation, no damping (PhysicsVelocity, PhysicsDamping,
            // PhysicsGravityFactor and PhysicsWorldIndex keep their zero defaults); movement sets the velocity.
            _commands.SetComponent(unit, LocalTransform.FromPosition(new float3(position, 0f)));
            _commands.SetComponent(unit, new PhysicsCollider { Value = collider });
            var mass = PhysicsMass.CreateDynamic(collider.Value.MassProperties, 1f);
            mass.InverseInertia = float3.zero;
            _commands.SetComponent(unit, mass);

            _commands.SetComponent(unit, new Team { Value = team });
            _commands.SetComponent(unit, new BodyRadius { Value = bodyRadius });
            _commands.SetComponent(unit, new HomePosition { Value = homePosition });
            _commands.SetComponent(unit, new Health { Current = health });
            _commands.SetComponentEnabled<Dead>(unit, false);
            _commands.SetComponentEnabled<MoveIntent>(unit, false);
            _commands.SetComponentEnabled<ActionIntent>(unit, false);
            _commands.SetComponentEnabled<Swing>(unit, false);
            _commands.SetComponentEnabled<Stunned>(unit, false);
            _commands.SetComponentEnabled<Push>(unit, false);
            if (team == TeamKind.Players)
            {
                _commands.SetComponent(unit, new Mana { Current = mana });
                _commands.SetComponentEnabled<Charge>(unit, false);
            }
        }

        /// <summary>
        /// Puts a player's living unit into another location as it is: health, mana, effects, stun and cooldowns stay, where it was
        /// going and whomever it had in mind stays behind. The caller breaks off its swing or charge first (ActionBreaker), since
        /// ending a charge gives back its collider too: whatever its own system puts back is ended through that system. A new unit component of <see cref="AddUnitComponents"/> that names
        /// a unit, a place or something under way is cleared here too.
        /// </summary>
        public void MoveUnit(Entity unit, int locationIndex, float2 position, float2 homePosition)
        {
            _commands.SetSharedComponent(unit, new LocationId { Index = locationIndex });
            _commands.SetComponent(unit, LocalTransform.FromPosition(new float3(position, 0f)));
            _commands.SetComponent(unit, new HomePosition { Value = homePosition });
            _commands.SetComponent(unit, default(PhysicsVelocity));
            _commands.SetComponentEnabled<MoveIntent>(unit, false);
            _commands.SetComponentEnabled<ActionIntent>(unit, false);
            _commands.SetComponentEnabled<Push>(unit, false);
            _commands.SetComponentEnabled<Counter>(unit, false);
            _commands.SetComponent(unit, default(PathState));
            _commands.SetBuffer<PathWaypoint>(unit);
            _commands.SetComponent(unit, default(ManualOrder));
            _commands.SetComponent(unit, default(ChasedTarget));
            _commands.SetComponent(unit, default(ChosenStand));
            _commands.SetComponent(unit, default(DroppedTarget));
            _commands.SetComponent(unit, default(LastDamagedBy));
            _commands.SetComponent(unit, default(LastBlow));
        }

        public void RemoveUnitComponents(Entity unit)
        {
            var body = BodyTypes();
            body.Add(ComponentType.ReadWrite<LocationId>());
            _commands.RemoveComponent(unit, new ComponentTypeSet(body));
            _commands.RemoveComponent(unit, new ComponentTypeSet(StateTypes()));
            _commands.RemoveComponent(unit, new ComponentTypeSet(PlayerTypes()));
        }

        /// <summary>
        /// Creates an enemy unit with full health at <paramref name="position"/>, which is also its home. It acts before
        /// RecalculateStatsSystem first runs, so its final stats are set here.
        /// </summary>
        public Entity CreateEnemy(ref EnemyBlob enemy, in StatRules rules, int locationIndex, int spawnSlotIndex, float2 position, ulong persistentId, BlobAssetReference<Collider> collider)
        {
            var unit = _commands.CreateEntity();
            var enemyTypes = new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<PersistentId>(),
                ComponentType.ReadWrite<EnemyUnit>(),
                ComponentType.ReadWrite<BaseStats>(),
                ComponentType.ReadWrite<FinalStats>(),
                ComponentType.ReadWrite<StatModifier>(),
                ComponentType.ReadWrite<StatsDirty>(),
                ComponentType.ReadWrite<SkillCooldown>(),
                ComponentType.ReadWrite<EnemyTarget>(),
                ComponentType.ReadWrite<LastAttacker>(),
                ComponentType.ReadWrite<LedOut>(),
            };
            if (enemy.CanCharge)
            {
                enemyTypes.Add(ComponentType.ReadWrite<Charge>());
            }

            if (enemy.CanSummon)
            {
                enemyTypes.Add(ComponentType.ReadWrite<SummonState>());
            }

            // StatsDirty is added enabled, so the first tick recalculates FinalStats.
            _commands.AddComponent(unit, new ComponentTypeSet(enemyTypes));
            _commands.SetComponentEnabled<LedOut>(unit, false);
            if (enemy.CanCharge)
            {
                _commands.SetComponentEnabled<Charge>(unit, false);
            }

            _commands.SetComponent(unit, new PersistentId { Value = persistentId });
            _commands.SetComponent(unit, new EnemyUnit { DefinitionId = enemy.Id, SpawnSlotIndex = spawnSlotIndex });
            _commands.SetComponent(unit, new BaseStats { Value = enemy.Stats });
            var finalStats = rules.CalculateFinalStats(enemy.Stats);
            _commands.SetComponent(unit, new FinalStats { Value = finalStats });
            AddUnitComponents(unit, locationIndex, position, position, TeamKind.Enemies, enemy.BodyRadius, collider, finalStats.MaxHp, mana: 0);
            if (enemy.IsDummy)
            {
                _commands.AddComponent<Dummy>(unit);
            }

            return unit;
        }

        /// <summary>The body, team and health components; at most 15 types fit a ComponentTypeSet.</summary>
        private FixedList128Bytes<ComponentType> BodyTypes()
        {
            return new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<PhysicsCollider>(),
                ComponentType.ReadWrite<PhysicsVelocity>(),
                ComponentType.ReadWrite<PhysicsMass>(),
                ComponentType.ReadWrite<PhysicsDamping>(),
                ComponentType.ReadWrite<PhysicsGravityFactor>(),
                ComponentType.ReadWrite<PhysicsWorldIndex>(),
                ComponentType.ReadWrite<Team>(),
                ComponentType.ReadWrite<BodyRadius>(),
                ComponentType.ReadWrite<HomePosition>(),
                ComponentType.ReadWrite<Health>(),
            };
        }

        /// <summary>
        /// What a player's unit has on top of <see cref="StateTypes"/>: a set of its own, since a ComponentTypeSet holds 15 and the
        /// two together are more.
        /// </summary>
        private FixedList128Bytes<ComponentType> PlayerTypes()
        {
            return new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<ManualOrder>(),
                ComponentType.ReadWrite<DroppedTarget>(),
                ComponentType.ReadWrite<Mana>(),
                ComponentType.ReadWrite<Charge>(),
                ComponentType.ReadWrite<AwayShot>(),
                ComponentType.ReadWrite<LastBlow>(),
            };
        }

        /// <summary>The combat and intent state of a unit in a location, without the players' own types.</summary>
        private FixedList128Bytes<ComponentType> StateTypes()
        {
            return new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<LastDamagedBy>(),
                ComponentType.ReadWrite<Dead>(),
                ComponentType.ReadWrite<MoveIntent>(),
                ComponentType.ReadWrite<PathState>(),
                ComponentType.ReadWrite<PathWaypoint>(),
                ComponentType.ReadWrite<ActionIntent>(),
                ComponentType.ReadWrite<ActiveEffect>(),
                ComponentType.ReadWrite<LastSkillResult>(),
                ComponentType.ReadWrite<Swing>(),
                ComponentType.ReadWrite<Stunned>(),
                ComponentType.ReadWrite<Push>(),
                ComponentType.ReadWrite<ChasedTarget>(),
                ComponentType.ReadWrite<ChosenStand>(),
            };
        }
    }
}
