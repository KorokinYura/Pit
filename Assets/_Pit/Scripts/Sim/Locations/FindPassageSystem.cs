using System;
using Pit.Sim.AI;
using Pit.Sim.Core;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// Opens the target of every passage found by walking (Passage.IsFoundByWalking) that a living character of any group has come
    /// near to (PassageRule), in the order of locations and of their lists. After the tick's deaths, so the dead find nothing.
    /// </summary>
    [UpdateInGroup(typeof(SimResolveGroup))]
    [UpdateAfter(typeof(HealLedOutSystem))]
    public partial struct FindPassageSystem : ISystem
    {
        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<Passage>();
            state.RequireForUpdate<OpenedLocations>();
            state.RequireForUpdate<SimConfig>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            var opened = new OpenedLocationLookup(SystemAPI.GetSingletonBuffer<OpenedLocation>(true));
            var hidden = new NativeList<HiddenPassage>(Allocator.Temp);
            foreach (var (passage, entity) in SystemAPI.Query<RefRO<Passage>>().WithEntityAccess())
            {
                if (passage.ValueRO.IsFoundByWalking && !opened.IsOpen(passage.ValueRO.Target))
                {
                    hidden.Add(new HiddenPassage { Entity = entity, Passage = passage.ValueRO, LocationIndex = state.EntityManager.GetSharedComponent<LocationId>(entity).Index });
                }
            }

            // Places are read, and the jobs that move bodies waited for, only while something is still to be found.
            if (!hidden.IsEmpty)
            {
                hidden.Sort();
                var rule = new PassageRule(SystemAPI.GetSingleton<SimConfig>());
                for (int i = 0; i < hidden.Length; i++)
                {
                    if (IsAnyoneAt(ref state, rule, hidden[i]))
                    {
                        new LocationOpener(SystemAPI.GetSingletonBuffer<OpenedLocation>()).Open(hidden[i].Passage.Target);
                    }
                }
            }

            hidden.Dispose();
        }

        private bool IsAnyoneAt(ref SystemState state, in PassageRule rule, in HiddenPassage hidden)
        {
            var place = SystemAPI.GetComponent<LocalTransform>(hidden.Entity).Position.xy;
            foreach (var (transform, radius) in SystemAPI.Query<RefRO<LocalTransform>, RefRO<BodyRadius>>()
                         .WithAll<Character>()
                         .WithDisabled<Dead>()
                         .WithSharedComponentFilter(new LocationId { Index = hidden.LocationIndex }))
            {
                if (rule.IsAt(true, new UnitBody(transform.ValueRO.Position.xy, radius.ValueRO.Value), place))
                {
                    return true;
                }
            }

            return false;
        }

        private struct HiddenPassage : IComparable<HiddenPassage>
        {
            public Entity Entity;
            public Passage Passage;
            public int LocationIndex;

            public int CompareTo(HiddenPassage other)
            {
                int order = LocationIndex.CompareTo(other.LocationIndex);
                return order != 0 ? order : Passage.Index.CompareTo(other.Passage.Index);
            }
        }
    }
}
