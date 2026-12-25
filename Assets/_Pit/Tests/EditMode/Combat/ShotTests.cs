using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// What a shot may be aimed at (Plan 06 M5): the range of a skill that flies, its ShotRange and its clear line, at the
    /// swing start and in autobattle's basic attack. The test's shoot reaches 7 tiles (edge to edge, bodies are 0.3 in
    /// radius) and has no ImpactTicks; where the hero decides by itself, shoot is the warrior's basic attack.
    /// </summary>
    public sealed class ShotTests
    {
        private const string Arena = "arena";
        private const string Shoot = ShootContent.Shoot;
        private const int ArenaSize = 10;
        private const int ManyTicks = 200;
        /// <summary>The arena's entry, where a lone hero stands.</summary>
        private static readonly float2 Entry = new float2(1.5f, 1.5f);
        /// <summary>6 tiles from the entry, center to center.</summary>
        private static readonly float2 Far = new float2(7.5f, 1.5f);
        /// <summary>A cell on the straight line from the entry to <see cref="Far"/>.</summary>
        private static readonly int2 Tree = new int2(4, 1);

        /// <summary>
        /// Every cell of a shipped map that no path crosses stops a line over it when something tall stands there, a house, a tree, a
        /// boulder, and lets it over a low thing, a fence, a stump, a log, and over deep water.
        /// </summary>
        [Test]
        public void Line_ShippedMaps_OnlyTallThingsBlock()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var content = new ContentAssetConverter(new MapReader()).Convert(assets);
            using var sim = new SimTestWorld(content, decisions: false, ticks: 2);
            var line = Line(sim);
            var blocking = new HashSet<string>();
            var open = new HashSet<string>();
            foreach (var location in assets.OfType<LocationAsset>())
            {
                var walls = location.Map!.Walls;
                var read = content.Locations.Find(definition => definition.Key == location.name);
                foreach (var cell in read.BlockedCells)
                {
                    var tile = walls.GetTile(new UnityEngine.Vector3Int(cell.x, cell.y, 0));
                    // Over the cell alone, end to end.
                    var center = sim.ToWorld(location.name, cell + new float2(0.5f));
                    bool isClear = line.IsClear(center - new float2(0f, 0.49f), center + new float2(0f, 0.49f));
                    (isClear ? open : blocking).Add(tile == null ? "no wall" : tile.name);
                }
            }

            Assert.That(open.Intersect(blocking), Is.Empty, "each kind does the same everywhere");
            foreach (string name in new[] { "house", "tree", "pine", "boulder", "well" })
            {
                Assert.That(blocking, Has.Some.Contains(name));
            }

            foreach (string name in new[] { "fence_tile", "fence_y_tile", "fence_post", "fence_broken", "fence_y_broken", "stump", "log", "no wall" })
            {
                Assert.That(open, Has.Some.Contains(name));
            }
        }

        [Test]
        public void Line_UnitsBetween_Clear()
        {
            using var sim = NewSim(ShotContent());
            var hero = Solo(sim);
            var between = sim.SpawnEnemy("rat", Arena, new float2(3.5f, 1.5f));
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            sim.Tick(2);
            var bodies = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld.Bodies.ToArray();
            Assert.That(bodies.Select(body => body.Entity), Does.Contain(between), "precondition: a body in the way");

            Assert.That(IsClear(sim, Entry, Far), Is.True);
            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
        }

        /// <summary>The line is thin: it passes beside a blocked cell's edge and its corner, and never over them.</summary>
        [Test]
        public void Line_BesideEdgeAndCorner()
        {
            using var sim = NewSim(ShotContent(Tree));
            sim.Tick(2);

            Assert.That(IsClear(sim, new float2(1.5f, 2.01f), new float2(7.5f, 2.01f)), Is.True, "along its upper edge, just outside");
            Assert.That(IsClear(sim, new float2(1.5f, 1.99f), new float2(7.5f, 1.99f)), Is.False, "along its upper edge, just inside");
            Assert.That(IsClear(sim, new float2(3.5f, 2.5f), new float2(5.5f, 0.5f)), Is.False, "from corner to corner");
            Assert.That(IsClear(sim, new float2(4.5f, 2.51f), new float2(5.5f, 1.51f)), Is.True, "past its upper right corner");
            Assert.That(IsClear(sim, new float2(4.5f, 2.49f), new float2(5.5f, 1.49f)), Is.False, "over that corner");
            Assert.That(IsClear(sim, new float2(2f, 2f), new float2(2f, 2f)), Is.True, "nothing between a point and itself");
        }

        /// <summary>The line says what the grid does, wherever the two ends stand.</summary>
        [Test]
        public void Line_RandomEnds_AsTheCellsBetween()
        {
            var random = new Random(7);
            var blocked = RandomCells(ref random, 25);
            using var sim = NewSim(ShotContent(blocked));
            sim.Tick(2);
            int clear = 0;
            int closed = 0;
            for (int i = 0; i < 300; i++)
            {
                var from = random.NextFloat2(0.3f, ArenaSize - 0.3f);
                var to = random.NextFloat2(0.3f, ArenaSize - 0.3f);
                float depth = DeepestIn(blocked, from, to);
                bool isInside = blocked.Contains((int2)math.floor(from)) || blocked.Contains((int2)math.floor(to));
                bool isGrazing = depth > 0f && depth < 0.01f;
                if (isInside || isGrazing)
                {
                    continue;
                }

                bool isClear = depth == 0f;
                Assert.That(IsClear(sim, from, to), Is.EqualTo(isClear), $"{from} to {to}");
                clear += isClear ? 1 : 0;
                closed += isClear ? 0 : 1;
            }

            Assert.That(clear, Is.GreaterThan(30), "precondition");
            Assert.That(closed, Is.GreaterThan(30), "precondition");
        }

        /// <summary>A wall and a pond of one length in one world, whichever comes first: only the wall stops a line.</summary>
        [TestCase(1, 4)]
        [TestCase(4, 1)]
        public void Line_WallAndWaterOfOneLength_OnlyTheWallStops(int wallRow, int waterRow)
        {
            var content = ShotContent(new int2(4, wallRow), new int2(5, wallRow));
            AddLow(content, new int2(4, waterRow), new int2(5, waterRow));
            using var sim = NewSim(content);
            sim.Tick(2);

            Assert.That(IsClear(sim, new float2(1.5f, wallRow + 0.5f), new float2(7.5f, wallRow + 0.5f)), Is.False, "the wall");
            Assert.That(IsClear(sim, new float2(1.5f, waterRow + 0.5f), new float2(7.5f, waterRow + 0.5f)), Is.True, "the water");
        }

        [Test]
        public void Shot_AcrossWater_NotThroughTheTreeBesideIt()
        {
            var content = ShotContent(new int2(4, 4));
            AddLow(content, Column(4, 0, 3));
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var overWater = sim.SpawnEnemy("rat", Arena, Far);
            var behindTree = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 6.5f));

            sim.OrderSkill(hero, Shoot, behindTree);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.NoClearLine));

            sim.OrderSkill(hero, Shoot, overWater);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            sim.Tick(10);
            Assert.That(IsHurt(sim, overWater), Is.True);
        }

        /// <summary>Water splits the arena: an enemy on the other shore is shot from where the hero stands.</summary>
        [Test]
        public void FarShore_NoWay_ShotAtOnce()
        {
            var content = ShotContent();
            AddLow(content, Column(4, 0, ArenaSize - 1));
            using var sim = NewAutobattle(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            sim.Tick(20);

            Assert.That(IsHurt(sim, rat), Is.True);
            AssertAt(sim, hero, Entry);
        }

        /// <summary>The same enemy is no target for a sword, which has no way there.</summary>
        [Test]
        public void FarShore_NoWay_NoTargetForASword()
        {
            var content = ShotContent();
            AddLow(content, Column(4, 0, ArenaSize - 1));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            for (int i = 0; i < 20; i++)
            {
                sim.Tick();
                Assert.That(IsWalking(sim, hero), Is.False, $"tick {i}: there is no way to it");
            }

            Assert.That(IsHurt(sim, rat), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.False, "and none is searched for");
        }

        [Test]
        public void SwingStart_BlockedLine_NoClearLine()
        {
            using var sim = NewSim(ShotContent(Tree));
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);
            var tooFar = sim.SpawnEnemy("rat", Arena, new float2(9.5f, 1.5f));

            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.NoClearLine));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(hero).Length, Is.Zero, "no cooldown is spent");
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.Zero);

            sim.OrderSkill(hero, Shoot, tooFar);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "the range is asked first");
        }

        /// <summary>A skill that does not fly ignores walls, whatever its range.</summary>
        [Test]
        public void Melee_AcrossWall_StillHits()
        {
            var content = ShotContent(Tree);
            content.Skills.Add(new SkillDefinition { Key = "lunge", Target = SkillTarget.Enemy, Range = 7f, CooldownTicks = 10, DamagePercent = 100 });
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            sim.OrderSkill(hero, "lunge", rat);
            sim.Tick(2);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(IsHurt(sim, rat), Is.True);
        }

        /// <summary>The line is asked for when the swing starts and not after (Yura: neither side walks out of an arrow's way).</summary>
        [Test]
        public void TargetBehindTreeMidSwing_StillShot()
        {
            var content = ShotContent(Tree);
            Skill(content, Shoot).ImpactTicks = 5;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(7.5f, 5.5f));
            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick(2);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");

            sim.Teleport(rat, Far);
            sim.Tick(15);

            Assert.That(IsClear(sim, sim.LocalPosition(hero), sim.LocalPosition(rat)), Is.False, "precondition");
            Assert.That(IsHurt(sim, rat), Is.True);
        }

        private static IEnumerable<TestCaseData> Obstacles()
        {
            yield return Obstacle("tree", Far, Tree);
            yield return Obstacle("right behind a tree", new float2(5.3f, 1.5f), Tree);
            yield return Obstacle("end of a wall", Far, Column(4, 0, 6));
            yield return Obstacle("right behind a wall", new float2(5.3f, 1.5f), Column(4, 0, 6));
            yield return Obstacle("inner corner", new float2(5.3f, 5.3f), new int2(4, 4), new int2(5, 4), new int2(4, 5));
            yield return Obstacle("winding way", new float2(8.5f, 1.5f), Column(3, 0, 7).Concat(Column(6, 2, 9)).ToArray());
            // The line opens and closes on the way around them.
            yield return Obstacle("staggered trees", Far, Tree, new int2(4, 3), new int2(5, 2), new int2(3, 0));
        }

        /// <summary>It walks until the line opens, then stands and shoots, over many ticks: it never starts to walk again.</summary>
        [TestCaseSource(nameof(Obstacles))]
        public void BlockedLine_WalksUntilClear(float2 target, int2[] blocked)
        {
            using var sim = NewAutobattle(blocked);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, target);

            sim.Tick();

            Assert.That(IsWalking(sim, hero), Is.True, "no line from where it stands");
            AssertStandsOnceItShoots(sim, hero, rat, blocked, "");
        }

        /// <summary>The same among random blocked cells, for every layout in which the hero can get to the rat or shoot it.</summary>
        [Test]
        public void BlockedLine_RandomObstacles_WalksUntilClear()
        {
            var random = new Random(11);
            int walks = 0;
            for (int layout = 0; layout < 20; layout++)
            {
                var blocked = RandomCells(ref random, 25).Where(cell => math.any(cell != (int2)Entry)).ToArray();
                var free = Enumerable.Range(0, ArenaSize * ArenaSize)
                    .Select(i => new int2(i % ArenaSize, i / ArenaSize))
                    .Where(cell => math.csum(cell) > 6 && !blocked.Contains(cell))
                    .ToArray();
                var target = free[random.NextInt(free.Length)] + new float2(0.5f);
                using var sim = NewAutobattle(blocked);
                var hero = Solo(sim);
                var rat = sim.SpawnEnemy("rat", Arena, target);

                sim.Tick();
                if (!IsWalking(sim, hero))
                {
                    // It shoots at once, or there is neither a line nor a way.
                    continue;
                }

                walks++;
                AssertStandsOnceItShoots(sim, hero, rat, blocked, $"Layout {layout}: {string.Join(" ", blocked)}, target {target}");
            }

            Assert.That(walks, Is.GreaterThan(5), "precondition: enough of them have a way and no line at first");
        }

        /// <summary>The near rat, in range, is walled in: no line and no way to it. The far one is shot.</summary>
        [Test]
        public void BlockedLine_Unreachable_PicksAnother()
        {
            using var sim = NewAutobattle(Around(new int2(4, 4)));
            var hero = Solo(sim);
            var walledIn = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 4.5f));
            var far = sim.SpawnEnemy("rat", Arena, Far);

            sim.Tick(20);

            Assert.That(IsHurt(sim, far), Is.True);
            Assert.That(IsHurt(sim, walledIn), Is.False);
            AssertAt(sim, hero, Entry);
        }

        [Test]
        public void BlockedLine_UnreachableAlone_Ignored()
        {
            using var sim = NewAutobattle(Around(new int2(4, 4)));
            var hero = Solo(sim);
            var walledIn = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 4.5f));

            for (int i = 0; i < 20; i++)
            {
                sim.Tick();
                Assert.That(IsWalking(sim, hero), Is.False, "there is no way to it");
            }

            Assert.That(IsHurt(sim, walledIn), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.False, "and none is searched for");
        }

        /// <summary>
        /// In range without a line, and the search finds no way there: it is dropped, as an enemy out of range is, and once
        /// it stands in a clear line it is fought again, dropped or not.
        /// </summary>
        [Test]
        public void BlockedLine_PathFails_PicksAnother()
        {
            using var sim = NewAutobattle(new int2(1, 3));
            var hero = Solo(sim);
            var near = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 5.5f));
            var far = sim.SpawnEnemy("rat", Arena, Far);
            int budget = sim.GetSingleton<MovementRules>().MaxSearchNodes;
            sim.SetSearchBudget(1);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<PathState>(hero).PathFailed, Is.True, "precondition: it went for the near one");
            sim.SetSearchBudget(budget);

            sim.Tick(10);

            Assert.That(IsHurt(sim, far), Is.True);
            Assert.That(IsWalking(sim, hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<DroppedTarget>(hero).Entries[0].RetryTick, Is.GreaterThan(sim.CurrentTick + 20), "precondition: still dropped");
            sim.Teleport(near, new float2(3.5f, 3.5f));
            sim.Tick(20);
            Assert.That(IsHurt(sim, near), Is.True);
        }

        /// <summary>An enemy beyond the search distance is shot at from where the hero stands, and not walked to for a line.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void OutsideSearchDistance_ShotOnlyWithALine(bool hasLine)
        {
            using var sim = NewAutobattle(hasLine ? new int2[0] : new[] { Tree });
            var hero = Solo(sim);
            sim.SetSearchRadius(hero, 3f);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<SearchRadius>(hero).Value, Is.EqualTo(3f), "precondition");
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            sim.Tick(20);

            Assert.That(IsHurt(sim, rat), Is.EqualTo(hasLine));
            AssertAt(sim, hero, Entry);
        }

        [Test]
        public void InRange_ClearLine_Stands()
        {
            using var sim = NewAutobattle();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Far);

            for (int i = 0; i < 30; i++)
            {
                sim.Tick();
                Assert.That(IsWalking(sim, hero), Is.False, $"tick {i}, on its cooldown too");
            }

            AssertAt(sim, hero, Entry);
            Assert.That(IsHurt(sim, rat), Is.True);
        }

        /// <summary>One tile more brings a rat 7.5 from the hero's edge within the shot's 7, and leaves the slash its 0.5.</summary>
        [Test]
        public void ShotRange_AddsToShots_NotToMelee()
        {
            using var sim = NewSim(ShotContent());
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Entry + new float2(8.1f, 0f));
            var near = sim.SpawnEnemy("rat", Arena, Entry + new float2(0f, 1.5f));
            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "precondition");

            AddShotRange(sim, hero, 10);
            sim.OrderSkill(hero, "slash", near);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "0.9 from its edge");
            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
        }

        /// <summary>Autobattle knows the bonus too: from 7.5 it shoots where it stands, and does not walk into the shot's own 7.</summary>
        [Test]
        public void ShotRange_Autobattle_ShootsFromFarther()
        {
            using var sim = NewAutobattle();
            var hero = Solo(sim);
            AddShotRange(sim, hero, 10);
            var rat = sim.SpawnEnemy("rat", Arena, Entry + new float2(8.1f, 0f));

            for (int i = 0; i < 30; i++)
            {
                sim.Tick();
                Assert.That(IsWalking(sim, hero), Is.False, $"tick {i}");
            }

            AssertAt(sim, hero, Entry);
            Assert.That(IsHurt(sim, rat), Is.True);
        }

        /// <summary>The impact asks for the shot's range as the swing's start did, the stat included.</summary>
        [Test]
        public void ShotRange_AtImpact_NotWasted()
        {
            var content = ShotContent();
            Skill(content, Shoot).ImpactTicks = 5;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            AddShotRange(sim, hero, 10);
            var rat = sim.SpawnEnemy("rat", Arena, Entry + new float2(8.1f, 0f));

            sim.OrderSkill(hero, Shoot, rat);
            sim.Tick(6);

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).ImpactTick, Is.EqualTo(sim.CurrentTick), "precondition: it lands now");
            Assert.That(sim.CountEntitiesWith<Projectile>(), Is.EqualTo(1));
        }

        /// <summary>
        /// Over many ticks: once the hero stands it never walks again, its AI starts no shot that is refused, it shoots over
        /// and over, and never over a blocked cell.
        /// </summary>
        private void AssertStandsOnceItShoots(SimTestWorld sim, Entity hero, Entity rat, int2[] blocked, string layout)
        {
            bool hasStood = false;
            int shots = 0;
            for (int i = 0; i < ManyTicks; i++)
            {
                sim.Tick();
                bool isWalking = IsWalking(sim, hero);
                Assert.That(hasStood && isWalking, Is.False, $"it walks again at tick {i}. {layout}");
                hasStood |= !isWalking;
                Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.None).Or.EqualTo(SkillUseResult.Used), $"tick {i}. {layout}");
                if (sim.EntityManager.GetComponentData<Swing>(hero).StartTick == sim.CurrentTick)
                {
                    shots++;
                    Assert.That(DeepestIn(blocked, sim.LocalPosition(hero), sim.LocalPosition(rat)), Is.LessThan(0.05f), $"over a blocked cell at tick {i}. {layout}");
                }
            }

            Assert.That(shots, Is.GreaterThan(3), $"over and over. {layout}");
            Assert.That(IsHurt(sim, rat), Is.True, layout);
        }

        /// <summary>How deep the segment gets into any of the cells, from the cell's nearest edge; 0 when it enters none.</summary>
        private float DeepestIn(int2[] cells, float2 from, float2 to)
        {
            const int Steps = 1000;
            var blocked = new HashSet<int2>(cells);
            float deepest = 0f;
            for (int i = 0; i <= Steps; i++)
            {
                var point = math.lerp(from, to, i / (float)Steps);
                var cell = (int2)math.floor(point);
                if (blocked.Contains(cell))
                {
                    var inside = point - cell;
                    deepest = math.max(deepest, math.cmin(math.min(inside, 1f - inside)));
                }
            }

            return deepest;
        }

        /// <summary>A world in which nobody decides.</summary>
        private SimTestWorld NewSim(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false);
        }

        /// <summary>A world in which only the characters decide, the warrior's basic attack and only skill being shoot.</summary>
        private SimTestWorld NewAutobattle(params int2[] blocked)
        {
            return NewAutobattle(ShotContent(blocked));
        }

        private SimTestWorld NewAutobattle(ContentDefinitions content)
        {
            var warrior = content.Classes.Find(c => c.Key == "warrior");
            warrior.BasicAttackSkill = Shoot;
            warrior.Skills = new List<string> { Shoot };
            return new SimTestWorld(content, enemyDecisions: false);
        }

        /// <summary>The test content with shoot, rats no test kills and these cells of the arena blocked.</summary>
        private ContentDefinitions ShotContent(params int2[] blocked)
        {
            var content = new ShootContent().Add(new TestContent().Create());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = 100_000;
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(blocked);
            return content;
        }

        private void AddLow(ContentDefinitions content, params int2[] cells)
        {
            new TestContent().AddLow(content.Locations.Find(location => location.Key == Arena), cells);
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        private static TestCaseData Obstacle(string name, float2 target, params int2[] blocked)
        {
            return new TestCaseData(target, blocked).SetName($"BlockedLine_WalksUntilClear({name})");
        }

        private static int2[] Column(int x, int fromY, int toY)
        {
            return Enumerable.Range(fromY, toY - fromY + 1).Select(y => new int2(x, y)).ToArray();
        }

        /// <summary>The eight cells around one.</summary>
        private int2[] Around(int2 center)
        {
            return Enumerable.Range(0, 9).Where(i => i != 4).Select(i => center + new int2((i % 3) - 1, (i / 3) - 1)).ToArray();
        }

        private int2[] RandomCells(ref Random random, int count)
        {
            var cells = new HashSet<int2>();
            for (int i = 0; i < count; i++)
            {
                cells.Add(random.NextInt2(0, ArenaSize));
            }

            return cells.ToArray();
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry.</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        /// <summary>Gives the unit the modifier and runs the tick that counts it in.</summary>
        private void AddShotRange(SimTestWorld sim, Entity unit, int tenths)
        {
            sim.AddModifier(unit, StatType.ShotRange, tenths);
            sim.Tick();
        }

        private ShotLine Line(SimTestWorld sim)
        {
            return new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
        }

        private bool IsClear(SimTestWorld sim, float2 from, float2 to)
        {
            return Line(sim).IsClear(sim.ToWorld(Arena, from), sim.ToWorld(Arena, to));
        }

        private bool IsWalking(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<MoveIntent>(unit);
        }

        private SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private bool IsHurt(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current < sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp;
        }

        private void AssertAt(SimTestWorld sim, Entity unit, float2 position)
        {
            Assert.That(math.distance(sim.LocalPosition(unit), position), Is.LessThan(0.05f), "it shoots from where it stands");
        }
    }
}
