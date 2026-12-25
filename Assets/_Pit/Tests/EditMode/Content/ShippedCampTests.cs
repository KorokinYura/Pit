using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Content.FieldWays;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The bandits' camp on the shipped field: the ways in through the gates of its fence, and an archer behind that fence, which stops
    /// feet and lets shots over.
    /// </summary>
    public sealed class ShippedCampTests
    {
        private const uint Seed = 20261225;
        private const string Bandit = "bandit";
        private const string BanditArcher = "bandit_archer";
        private const string Bow = "short_bow";
        private const string BowShot = "bow_shot";
        private const int LongestFight = 600;

        /// <summary>
        /// Gates on every side (Yura, 2026-12-25): from no cell that a character on autobattle sees a bandit's place from is it far to walk
        /// there. With two gates the longest way was over 80 tiles.
        /// </summary>
        [Test]
        public void Camp_FromAnySide_IsNoLongWayIn()
        {
            const float mostTiles = 35f;
            // The longest from cell to cell; smoothing only shortens a way, and all of them about alike.
            const int candidates = 50;
            using var stage = new ShippedFieldStage(ShippedFieldStage.Deciding.Nobody);
            var cells = new FieldCamps(stage.Zones).All.Where(camp => camp.Kind == Bandit).SelectMany(camp => camp.Cells).ToList();
            float sight = stage.BetweenMiddles(Bandit, stage.Rules.DefaultSearchRadius);

            var pairs = new LongestWays(stage.Grid, stage.Definition.Size).ToEach(cells, sight);

            Assert.That(pairs, Has.Count.EqualTo(cells.Count), "precondition: there is a way to every place");
            var longest = stage.Measure(pairs.Take(candidates).ToList()).OrderByDescending(way => way.Length).First();
            TestContext.WriteLine($"the longest: {longest}, {longest.Length / stage.TilesPerSecond:F0} s");
            Assert.That(longest.Length, Is.LessThanOrEqualTo(mostTiles), longest.ToString());
        }

        [Test, Explicit("Prints what becomes of an archer that shoots into the camp over its fence.")]
        public void Camp_ShotAtOverItsFence_Report()
        {
            const int fights = 40;
            using var stage = new ShippedFieldStage(ShippedFieldStage.Deciding.Everybody);
            var camps = new FieldCamps(stage.Zones);
            var hero = stage.CharacterAt(0, new int2(8, 8));
            stage.Sim.Equip(hero, Bow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var content = stage.Sim.GetSingleton<ContentDatabase>().Blob;
            float bowRange = content.Value.Skills[content.Value.FindSkill(new ContentId(BowShot))].AtLevel(1).Range;
            var pairs = new FieldSample(stage.Grid, Seed).Across(stage.Obstacles.CellsOf(ObstacleKind.Fence), 3f, stage.BetweenMiddles(Bandit, bowRange), fights,
                pair => camps.At(pair.To)?.Kind == Bandit && stage.Obstacles.Between(pair) == ObstacleKind.Fence);
            Assert.That(pairs, Is.Not.Empty, "precondition: somebody in the camp is in a bow's reach over the fence");
            var inReach = pairs.Select(pair => pair.To).Distinct().ToList();
            TestContext.WriteLine($"in a bow's reach from outside: {inReach.Count} of the {camps.All.Where(camp => camp.Kind == Bandit).Sum(camp => camp.Cells.Count)} cells they live on, as sampled: {string.Join(", ", inReach)}");

            var seen = pairs.Select(pair => Fight(stage, camps.At(pair.To)!, pair)).ToList();

            var reached = seen.Where(fight => fight.IsReached).OrderBy(fight => fight.Ticks).ToList();
            TestContext.WriteLine($"{seen.Count} places behind the fence, {reached.Count} reached by a bandit within {LongestFight / 10} s; the bandit archers shot back in {seen.Count(fight => fight.ShotsBack > 0)}");
            if (reached.Count > 0)
            {
                var middle = reached[reached.Count / 2];
                TestContext.WriteLine($"reached after {reached[0].Ticks / 10f:F1} to {reached[^1].Ticks / 10f:F1} s, median {middle.Ticks / 10f:F1}; shots by then {reached.Min(fight => fight.Shots)} to {reached.Max(fight => fight.Shots)}, on average {reached.Average(fight => fight.Shots):F1}; shots back {reached.Average(fight => fight.ShotsBack):F1}");
            }

            foreach (var fight in seen)
            {
                TestContext.WriteLine($"  {fight.Pair}: {(fight.IsReached ? "reached" : "NOT REACHED")} after {fight.Ticks / 10f:F1} s, {fight.Shots} shots, {fight.ShotsBack} back, the first after {fight.FirstBack / 10f:F1} s");
            }
        }

        /// <summary>The camp as its zones fill it, on its cells; nobody dies. It ends with a bandit's first swing at the archer.</summary>
        private CampFight Fight(ShippedFieldStage stage, FieldCamp camp, FieldPair pair)
        {
            var bandits = new List<Entity>();
            var archers = new List<Entity>();
            foreach (var zone in stage.Zones.Where(zone => camp.Cells.Contains(zone.Cells[0])))
            {
                for (int i = 0; i < zone.Count; i++)
                {
                    // The first stands where the pair ends, the others spread over the zone.
                    var cell = i == 0 && zone.Cells.Contains(pair.To) ? pair.To : zone.Cells[i * zone.Cells.Count / zone.Count];
                    (zone.Enemy == BanditArcher ? archers : bandits).Add(stage.Sim.SpawnEnemy(zone.Enemy, ShippedFieldStage.FieldKey, (float2)cell + 0.5f));
                }
            }

            var hero = stage.CharacterAt(0, pair.From);
            var fight = new CampFight { Pair = pair };
            var swings = archers.Append(hero).Concat(bandits).ToDictionary(unit => unit, unit => SwingStart(stage, unit));
            while (!fight.IsReached && fight.Ticks < LongestFight)
            {
                stage.Sim.Tick();
                fight.Ticks++;
                foreach (var unit in swings.Keys.ToList())
                {
                    uint start = SwingStart(stage, unit);
                    if (start == swings[unit])
                    {
                        continue;
                    }

                    swings[unit] = start;
                    if (unit == hero)
                    {
                        // Not a cry on itself.
                        fight.Shots += stage.Sim.EntityManager.GetComponentData<Swing>(unit).SkillId == new ContentId(BowShot) ? 1 : 0;
                    }
                    else if (archers.Contains(unit))
                    {
                        fight.FirstBack = fight.ShotsBack == 0 ? fight.Ticks : fight.FirstBack;
                        fight.ShotsBack++;
                    }
                    else
                    {
                        fight.IsReached = true;
                    }
                }
            }

            stage.Remove(bandits.Concat(archers).ToArray());
            return fight;
        }

        private uint SwingStart(ShippedFieldStage stage, Entity unit) => stage.Sim.EntityManager.GetComponentData<Swing>(unit).StartTick;

        private sealed class CampFight
        {
            public FieldPair Pair;
            public int Ticks;
            public int Shots;
            public int ShotsBack;
            public int FirstBack;
            public bool IsReached;
        }
    }
}
