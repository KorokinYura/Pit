using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What a search for a stand costs, by its cells and its rays: the extra time of CharacterDecisionSystem in a tick with one. Printed,
    /// with no ceiling.
    /// </summary>
    [Category("Performance")]
    public sealed class StandTimes
    {
        /// <summary>
        /// A stand on a bank nothing crosses, 34 tiles off. A flood of cells alone, behind a wall, that runs out of its budget. A target in
        /// a closed room: every cell in range casts a ray over open ground that ends at the room's wall, at the bow's range and at twice
        /// that; and with a reach that needs no line, where the first cell in range does. The flood gives a cell's time, what the rooms
        /// take beyond their cells a ray's.
        /// </summary>
        [TestCase("bank", 6f)]
        [TestCase("flood", 6f)]
        [TestCase("room", 6f)]
        [TestCase("room", 12f)]
        [TestCase("room, no line", 6f)]
        public void StandSearch_Printed(string where, float range)
        {
            bool isRoom = where.StartsWith("room");
            new SynchronousBurst().Require();
            var content = new BowContent().Add(new TestContent().Create());
            var shot = content.Skills.Find(skill => skill.Key == BowContent.Shot);
            shot.Range = range;
            content.Skills.Add(new SkillDefinition { Key = "smite", Target = SkillTarget.Enemy, Range = range, CooldownTicks = 10, DamagePercent = 1 });
            var field = content.Locations.Find(location => location.Key == "field");
            field.Size = new int2(200, 200);
            field.SpawnZones.Clear();
            if (isRoom)
            {
                field.BlockedCells.AddRange(new[] { new int2(99, 59), new int2(100, 59), new int2(101, 59), new int2(99, 60), new int2(101, 60), new int2(99, 61), new int2(100, 61), new int2(101, 61) });
            }
            else
            {
                new TestContent().AddDeepWater(field, Enumerable.Range(0, 600).Select(i => new int2(97 + i % 3, i / 3)).ToArray());
            }

            if (where == "flood")
            {
                field.BlockedCells.AddRange(Enumerable.Range(20, 80).Select(y => new int2(75, y)));
            }

            using var sim = new SimTestWorld(content, enemyDecisions: false);
            if (where == "flood")
            {
                sim.SetSearchBudget(600);
            }

            var archer = sim.Hire("archer", "warrior");
            sim.Equip(archer, BowContent.ShortBow, 0);
            sim.SetControlMode(archer, ControlMode.Manual);
            var group = sim.CreateGroup(archer);
            sim.Observe(group);
            sim.SendGroup(group, "field");
            var start = isRoom ? new float2(99.5f - range - 1f, 60.5f) : new float2(62.5f, 60.5f);
            sim.Teleport(archer, start);
            var rat = sim.SpawnEnemy("rat", "field", isRoom ? new float2(100.5f, 60.5f) : new float2(102.5f, 60.5f));
            sim.Tick(3);
            if (where == "room, no line")
            {
                sim.PutOnBar(archer, 1, "smite");
                sim.Queue(new UseSkillBarSlotRequest { Character = archer, Slot = 1, SkillId = new ContentId("smite"), Aim = new SkillAim { Kind = AimKind.Unit, Unit = rat } });
                sim.Tick();
            }
            else
            {
                sim.OrderManualAttack(archer, rat);
            }

            var held = new List<double>();
            var asked = new List<double>();
            var counts = new StandSearchCounts();
            for (int i = 0; i < 800; i++)
            {
                bool isAsked = i % 2 == 0;
                sim.Teleport(archer, start);
                if (isAsked)
                {
                    sim.EntityManager.SetComponentData(archer, new ChosenStand());
                }

                var ms = new Dictionary<string, double>();
                sim.TickBySystem(ms);
                var latest = LatestCounts(sim);
                Assert.That(latest.Searches, Is.EqualTo(isAsked ? 1 : 0), $"tick {i}");
                counts = isAsked ? latest : counts;
                (isAsked ? asked : held).Add(ms.First(pair => pair.Key.Contains(nameof(CharacterDecisionSystem))).Value);
            }

            held.Sort();
            asked.Sort();
            double time = (asked[asked.Count / 2] - held[held.Count / 2]) * 1000;
            TestContext.WriteLine($"[Perf] StandSearch {where}, range {range}: {counts.ClosedCells} cells, {counts.Rays} rays, median {time:F1} us (a tick without one {held[held.Count / 2] * 1000:F1} us)");
        }

        private StandSearchCounts LatestCounts(SimTestWorld sim)
        {
            var handle = sim.World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            return sim.World.Unmanaged.GetUnsafeSystemRef<CharacterDecisionSystem>(handle).LastStandSearches;
        }
    }
}
