using System;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Progression
{
    /// <summary>
    /// Rewards enemy kills made by a character in a group: random gold from the enemy's range to the wallet, and the
    /// enemy's experience split evenly among the living members of the killer's group in the kill's location (the
    /// remainder to the smallest PersistentId); fallen members are not in the location and get none. A killer that died
    /// in this same tick still credits its group.
    /// Deaths are handled by victim PersistentId, so the gold rolls are deterministic.
    /// </summary>
    [UpdateInGroup(typeof(SimRewardGroup), OrderFirst = true)]
    public partial struct KillRewardSystem : ISystem
    {
        private EntityQuery _deaths;

        [BurstCompile]
        public void OnCreate(ref SystemState state)
        {
            _deaths = SystemAPI.QueryBuilder().WithAll<UnitDiedEvent>().Build();
            state.RequireForUpdate(_deaths);
            state.RequireForUpdate<PlayerWallet>();
            state.RequireForUpdate<SimRandom>();
            state.RequireForUpdate<ContentDatabase>();
        }

        [BurstCompile]
        public void OnUpdate(ref SystemState state)
        {
            state.CompleteDependency();
            var content = SystemAPI.GetSingleton<ContentDatabase>().Blob;
            ref var wallet = ref SystemAPI.GetSingletonRW<PlayerWallet>().ValueRW;
            ref var random = ref SystemAPI.GetSingletonRW<SimRandom>().ValueRW;
            var persistentIds = SystemAPI.GetComponentLookup<PersistentId>(true);
            var enemies = SystemAPI.GetComponentLookup<EnemyUnit>(true);
            var groupMembers = SystemAPI.GetComponentLookup<GroupMember>(true);
            var groupEntries = SystemAPI.GetBufferLookup<GroupMemberEntry>(true);
            var credit = new KillCredit(enemies, groupMembers, groupEntries, SystemAPI.GetComponentLookup<Fallen>(true));
            var characters = SystemAPI.GetComponentLookup<Character>();
            var dead = SystemAPI.GetComponentLookup<Dead>(true);
            var receivers = new NativeList<Receiver>(8, Allocator.Temp);

            var deaths = new UnitDiedEventOrder(persistentIds).ToOrderedArray(_deaths, Allocator.Temp);
            for (int i = 0; i < deaths.Length; i++)
            {
                var death = deaths[i];
                if (!credit.IsCredited(death))
                {
                    continue;
                }

                int enemyIndex = content.Value.FindEnemy(enemies[death.Victim].DefinitionId);
                if (enemyIndex < 0)
                {
                    continue;
                }

                ref var enemy = ref content.Value.Enemies[enemyIndex];
                wallet.Gold += random.Value.NextInt(enemy.GoldMin, enemy.GoldMax + 1);

                // Living members standing in the kill's location share the experience.
                receivers.Clear();
                var members = groupEntries[groupMembers[death.Killer].Group];
                for (int m = 0; m < members.Length; m++)
                {
                    var member = members[m].Character;
                    if (dead.HasComponent(member) && !dead.IsComponentEnabled(member)
                        && state.EntityManager.GetSharedComponent<LocationId>(member).Index == death.LocationIndex)
                    {
                        receivers.Add(new Receiver { Id = persistentIds[member].Value, Character = member });
                    }
                }

                ShareXp(receivers, enemy.XpReward, ref characters);
            }

            deaths.Dispose();
            receivers.Dispose();
        }

        /// <summary>Equal integer shares; the remainder goes to the smallest PersistentId.</summary>
        private void ShareXp(NativeList<Receiver> receivers, int xp, ref ComponentLookup<Character> characters)
        {
            if (receivers.Length == 0)
            {
                return;
            }

            receivers.Sort();
            int share = xp / receivers.Length;
            int remainder = xp % receivers.Length;
            for (int i = 0; i < receivers.Length; i++)
            {
                var character = characters[receivers[i].Character];
                character.Xp += share + (i == 0 ? remainder : 0);
                characters[receivers[i].Character] = character;
            }
        }

        private struct Receiver : IComparable<Receiver>
        {
            public ulong Id;
            public Entity Character;

            public int CompareTo(Receiver other)
            {
                return Id.CompareTo(other.Id);
            }
        }
    }
}
