using System.Collections.Generic;
using System.Linq;
using Pit.Authoring;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Ten minutes of one hired character alone in the shipped field, with the shipped content and settings and a raised search
    /// distance, on autobattle. When it falls the player recalls it and sends it again; one that lives and stands still gets
    /// no help.
    /// </summary>
    public sealed class FarmRun
    {
        // Asked about in thirds.
        private const int Thirds = 3;
        private const int ThirdTicks = 2000;
        // Set by the player with the slider: the rat zone nearest the entry is two arcs either side of the road, and from the end
        // of one the default doesn't reach the other, so with an unlucky spawn the character would stand there for good.
        private const float SearchRadius = 15f;

        public FarmResult Run(string classKey)
        {
            using var subscene = new SimulationSubscene();
            var settings = subscene.Find<SimConfigAuthoring>();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: settings, ticks: 1);
            sim.Gold = 2 * settings.CreateEconomyRules().HireCost;
            var hero = sim.HireAfterStarter("hero", classKey);
            sim.SetSearchRadius(hero, SearchRadius);
            sim.Gold = 0;
            int[] kills = new int[Thirds];
            var swings = new List<ContentId>();
            Farm(sim, hero, sim.CreateGroup(hero), kills, swings);

            var character = sim.EntityManager.GetComponentData<Character>(hero);
            return new FarmResult(kills, character.Level > 1 || character.Xp > 0, sim.Gold, swings);
        }

        private void Farm(SimTestWorld sim, Entity hero, Entity group, int[] kills, List<ContentId> swings)
        {
            sim.SendGroup(group, "field");
            using var died = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            uint lastSwing = 0;
            for (int tick = 0; tick < Thirds * ThirdTicks; tick++)
            {
                if (sim.EntityManager.GetComponentData<Group>(group).Location == Entity.Null)
                {
                    sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
                }
                else if (sim.EntityManager.IsComponentEnabled<Fallen>(hero))
                {
                    sim.Queue(new RecallGroupRequest { Group = group });
                }

                sim.Tick();
                using (var deaths = died.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp))
                {
                    kills[tick / ThirdTicks] += deaths.Count(death => death.Killer == hero);
                }

                if (!sim.EntityManager.HasComponent<Swing>(hero))
                {
                    continue;
                }

                var swing = sim.EntityManager.GetComponentData<Swing>(hero);
                if (swing.StartTick > lastSwing)
                {
                    swings.Add(swing.SkillId);
                }

                lastSwing = swing.StartTick;
            }
        }
    }
}
