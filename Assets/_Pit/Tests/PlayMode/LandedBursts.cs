using System.Collections.Generic;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Unity.Collections;
using Unity.Entities;
using Unity.Transforms;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Lands bursts of a skill at some units in every tick, as the tick itself would have left them (an <see cref="AreaHitEvent"/>
    /// lives until the next one): only their pictures, nobody is hurt. A test adds it to the running world and takes it out again.
    /// </summary>
    [DisableAutoCreation]
    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup), OrderLast = true)]
    public partial class LandedBursts : SystemBase
    {
        private int _turn;

        public ContentId Skill { get; set; }

        public int PerTick { get; set; }

        public int LocationIndex { get; set; }

        /// <summary>Where they land, in turns.</summary>
        public List<Entity> Units { get; } = new List<Entity>();

        protected override void OnUpdate()
        {
            var commands = new EntityCommandBuffer(Allocator.Temp);
            for (int i = 0; i < PerTick; i++)
            {
                var unit = Units[_turn++ % Units.Count];
                var burst = commands.CreateEntity();
                commands.AddComponent(burst, new AreaHitEvent { Source = unit, SkillId = Skill, IsShot = true, LocationIndex = LocationIndex, Position = EntityManager.GetComponentData<LocalTransform>(unit).Position.xy });
                commands.AddComponent<SimEvent>(burst);
            }

            commands.Playback(EntityManager);
            commands.Dispose();
        }
    }
}
