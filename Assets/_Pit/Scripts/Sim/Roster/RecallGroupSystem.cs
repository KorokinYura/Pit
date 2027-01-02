using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Roster
{
    /// <summary>
    /// Brings a group back to the hub instantly: living members stop being units, are no longer on their way to
    /// the group (Rejoining), lose modifiers from active effects (permanent ones stay), get their stats recalculated and
    /// keep their toggles switched on, none asleep (ActiveToggle), and a counter that waits (Counter) is lost; fallen members
    /// come back with them, fallen no more, their bodies gone (FallenMembers.Raise), also those that were getting up
    /// (ReviveSystem), and their toggles awake too. The group itself is kept. Refused while the hub isn't open
    /// (OpenedLocation). Requests are handled in group PersistentId order; a second request for a group recalled this tick is
    /// rejected.
    /// </summary>
    [UpdateInGroup(typeof(SimCommandGroup))]
    [UpdateAfter(typeof(SendGroupSystem))]
    public partial struct RecallGroupSystem : ISystem
    {
        private EntityQuery _requests;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _requests = SystemAPI.QueryBuilder().WithAll<RecallGroupRequest>().Build();
            state.RequireForUpdate(_requests);
            state.RequireForUpdate<ContentDatabase>();
            state.RequireForUpdate<OpenedLocations>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            // Main-thread buffer writes; the permanent stats and stat recalculation jobs use modifiers.
            state.CompleteDependency();
            bool isHubOpen = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true)).IsHubOpen(ref SystemAPI.GetSingleton<ContentDatabase>().Blob.Value);
            var groups = SystemAPI.GetComponentLookup<Group>(true);
            var entries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var modifiers = SystemAPI.GetBufferLookup<StatModifier>();
            var seenToggles = SystemAPI.GetBufferLookup<ActiveToggle>(true);
            var toggles = SystemAPI.GetBufferLookup<ActiveToggle>();
            var fallen = SystemAPI.GetComponentLookup<Fallen>(true);
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            var units = new UnitFactory(commands);
            var fallenMembers = new FallenMembers(commands, fallen);

            var requests = _requests.ToComponentDataArray<RecallGroupRequest>(Allocator.Temp);
            var keys = new NativeArray<GroupRequestKey>(requests.Length, Allocator.Temp);
            for (int i = 0; i < requests.Length; i++)
            {
                keys[i] = new GroupRequestKey(requests[i].Group, 0, i, persistentIds);
            }

            keys.Sort();
            // The lookups show the state before this tick's recalls play back.
            var recalled = new NativeHashSet<Entity>(requests.Length, Allocator.Temp);
            for (int k = 0; k < keys.Length; k++)
            {
                var group = requests[keys[k].Index].Group;
                if (!groups.HasComponent(group))
                {
                    rejections.Reject("Group does not exist.");
                    continue;
                }

                if (groups[group].Location == Entity.Null || recalled.Contains(group))
                {
                    rejections.Reject("Group is already in the village.");
                    continue;
                }

                if (!isHubOpen)
                {
                    rejections.Reject(LocationRefusals.HubClosed);
                    continue;
                }

                var members = entries[group];
                for (int i = 0; i < members.Length; i++)
                {
                    var character = members[i].Character;
                    if (new ActiveToggleEditor(seenToggles[character]).HasAsleep)
                    {
                        new ActiveToggleEditor(toggles[character]).WakeAll();
                    }

                    if (fallen.IsComponentEnabled(character))
                    {
                        fallenMembers.Raise(character);
                        continue;
                    }

                    units.RemoveUnitComponents(character);
                    commands.SetComponentEnabled<Rejoining>(character, false);
                    commands.SetComponentEnabled<Counter>(character, false);
                    new StatModifierEditor(modifiers[character]).RemoveEffectModifiers();
                    commands.SetComponentEnabled<StatsDirty>(character, true);
                }

                commands.SetComponent(group, new Group { Location = Entity.Null });
                recalled.Add(group);
            }

            requests.Dispose();
            keys.Dispose();
            recalled.Dispose();
            commands.DestroyEntity(_requests, EntityQueryCaptureMode.AtPlayback);
            commands.Playback(state.EntityManager);
            commands.Dispose();
        }
    }
}
