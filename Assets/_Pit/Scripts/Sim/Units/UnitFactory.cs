using Pit.Sim.Content;
using Pit.Sim.Core;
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
    /// (transform, physics body, combat state, intents) and removes them again when it leaves. Skill cooldowns are not
    /// among them: a character keeps its SkillCooldown buffer (ready ticks) from hire on, so leaving a location (death,
    /// recall, wipe) never resets them; an enemy gets its buffer when it is created.
    /// </summary>
    public struct UnitFactory
    {
        private EntityCommandBuffer _commands;

        public UnitFactory(EntityCommandBuffer commands)
        {
            _commands = commands;
        }

        public void AddUnitComponents(Entity unit, int locationIndex, float2 position, float2 homePosition, TeamKind team, float bodyRadius, BlobAssetReference<Collider> collider, int maxHp)
        {
            _commands.AddSharedComponent(unit, new LocationId { Index = locationIndex });

            // Dynamic body on the ground plane: no gravity, no rotation, no damping; movement sets the velocity.
            _commands.AddComponent(unit, LocalTransform.FromPosition(new float3(position, 0f)));
            _commands.AddComponent(unit, new PhysicsCollider { Value = collider });
            _commands.AddComponent(unit, new PhysicsVelocity());
            var mass = PhysicsMass.CreateDynamic(collider.Value.MassProperties, 1f);
            mass.InverseInertia = float3.zero;
            _commands.AddComponent(unit, mass);
            _commands.AddComponent(unit, new PhysicsDamping { Linear = 0f, Angular = 0f });
            _commands.AddComponent(unit, new PhysicsGravityFactor { Value = 0f });
            _commands.AddSharedComponent(unit, new PhysicsWorldIndex { Value = 0 });

            _commands.AddComponent(unit, new Team { Value = team });
            _commands.AddComponent(unit, new BodyRadius { Value = bodyRadius });
            _commands.AddComponent(unit, new HomePosition { Value = homePosition });
            _commands.AddComponent(unit, new Health { Current = maxHp });
            _commands.AddComponent(unit, new LastDamagedBy { Source = Entity.Null });
            _commands.AddComponent<Dead>(unit);
            _commands.SetComponentEnabled<Dead>(unit, false);
            _commands.AddComponent<MoveIntent>(unit);
            _commands.SetComponentEnabled<MoveIntent>(unit, false);
            _commands.AddComponent(unit, new PathState());
            _commands.AddBuffer<PathWaypoint>(unit);
            _commands.AddComponent<ActionIntent>(unit);
            _commands.SetComponentEnabled<ActionIntent>(unit, false);
            _commands.AddBuffer<ActiveEffect>(unit);
            _commands.AddComponent(unit, new LastSkillResult());
            if (team == TeamKind.Players)
            {
                _commands.AddComponent(unit, new ManualOrder());
            }
        }

        public void RemoveUnitComponents(Entity unit)
        {
            var location = new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<LocationId>(),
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
            var state = new FixedList128Bytes<ComponentType>
            {
                ComponentType.ReadWrite<LastDamagedBy>(),
                ComponentType.ReadWrite<Dead>(),
                ComponentType.ReadWrite<MoveIntent>(),
                ComponentType.ReadWrite<PathState>(),
                ComponentType.ReadWrite<PathWaypoint>(),
                ComponentType.ReadWrite<ActionIntent>(),
                ComponentType.ReadWrite<ActiveEffect>(),
                ComponentType.ReadWrite<LastSkillResult>(),
                ComponentType.ReadWrite<ManualOrder>(),
            };
            _commands.RemoveComponent(unit, new ComponentTypeSet(location));
            _commands.RemoveComponent(unit, new ComponentTypeSet(state));
        }

        /// <summary>Creates an enemy unit with full health at <paramref name="position"/>, which is also its home.</summary>
        public Entity CreateEnemy(ref EnemyBlob enemy, int locationIndex, int spawnPointIndex, float2 position, ulong persistentId, BlobAssetReference<Collider> collider)
        {
            var unit = _commands.CreateEntity();
            _commands.AddComponent(unit, new PersistentId { Value = persistentId });
            _commands.AddComponent(unit, new EnemyUnit { DefinitionId = enemy.Id, SpawnPointIndex = spawnPointIndex });
            _commands.AddComponent(unit, new BaseStats { Value = enemy.Stats });
            _commands.AddComponent(unit, new FinalStats { Value = enemy.Stats });
            _commands.AddBuffer<StatModifier>(unit);
            _commands.AddComponent<StatsDirty>(unit);
            _commands.AddBuffer<SkillCooldown>(unit);
            AddUnitComponents(unit, locationIndex, position, position, TeamKind.Enemies, enemy.BodyRadius, collider, enemy.Stats.MaxHp);
            return unit;
        }
    }
}
