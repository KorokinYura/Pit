using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Unity.Entities;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// A fight as the wiki sees it: an enemy's kills grow in every tick, and every <see cref="DropTicks"/> ticks a drop is found. In
    /// the tick, so the window draws it in the tick's own frame. A test adds it to the running world and takes it out again.
    /// </summary>
    [DisableAutoCreation]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup), OrderLast = true)]
    public partial class BusyDiscoveries : SystemBase
    {
        public const int DropTicks = 30;

        private int _ticks;

        public ContentId Enemy { get; set; }

        /// <summary>What is still to be found, in this order; one the game itself found meanwhile is left out.</summary>
        public Queue<FoundDrop> Drops { get; } = new Queue<FoundDrop>();

        /// <summary>The drops it found so far.</summary>
        public int Found { get; private set; }

        protected override void OnCreate()
        {
            RequireForUpdate<Discoveries>();
        }

        protected override void OnUpdate()
        {
            var met = SystemAPI.GetSingletonBuffer<MetEnemy>();
            for (int i = 0; i < met.Length; i++)
            {
                if (met[i].EnemyId == Enemy)
                {
                    met.ElementAt(i).Kills++;
                }
            }

            if (++_ticks % DropTicks != 0)
            {
                return;
            }

            var found = SystemAPI.GetSingletonBuffer<FoundDrop>();
            while (Drops.TryDequeue(out var drop))
            {
                if (!IsListed(found, drop))
                {
                    found.Add(drop);
                    Found++;
                    return;
                }
            }
        }

        private bool IsListed(DynamicBuffer<FoundDrop> found, FoundDrop drop)
        {
            foreach (var listed in found)
            {
                if (listed.EnemyId == drop.EnemyId && listed.ItemId == drop.ItemId)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
