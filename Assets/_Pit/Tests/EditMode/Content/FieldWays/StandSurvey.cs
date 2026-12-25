using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using Random = Unity.Mathematics.Random;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>
    /// Has enemies or characters with bows go for a target across something on the shipped field, each twice from the same cell: as the
    /// game ships, and with the stands (Stands) switched off, so that it goes round. The target stands, or walks to and fro on its side.
    /// Every search for a stand is looked at from outside: one that ran out is made again without a bound, and of every turn the way
    /// between its two places is measured.
    /// </summary>
    public sealed class StandSurvey : IDisposable
    {
        private const string Archer = "bandit_archer";
        private const string ShortBow = "short_bow";
        /// <summary>A range no skill has, so nobody looks for a stand.</summary>
        private const float NoStands = 1000f;
        /// <summary>One without a target for so long has given up.</summary>
        private const int Patience = 10;
        private const int LongestWalk = 1500;
        /// <summary>What a straight step costs the path search.</summary>
        private const float CostPerTile = 10f;
        private const float JustBeyond = 0.01f;
        private readonly ShippedFieldStage _stage;
        private readonly FieldSample _sample;
        private readonly bool _areCharacters;
        private readonly float _minStandRange;
        private readonly float _shotRange;
        private Random _random;
        private PathScratch _scratch = new PathScratch(0);

        /// <param name="stage">One where the characters decide, or the enemies.</param>
        public StandSurvey(ShippedFieldStage stage, uint seed, bool areCharacters)
        {
            _stage = stage;
            _sample = new FieldSample(stage.Grid, seed);
            _random = Random.CreateFromIndex(seed);
            _areCharacters = areCharacters;
            _minStandRange = stage.Rules.MinStandRange;
            var sim = stage.Sim;
            if (areCharacters)
            {
                sim.Equip(stage.CharacterAt(0, new int2(8, 8)), ShortBow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            }

            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var shot = areCharacters
                ? content.Items[content.FindItem(new ContentId(ShortBow))].BasicAttackSkillId
                : content.Enemies[content.FindEnemy(new ContentId(Archer))].BasicAttackSkillId;
            _shotRange = sim.GetSingleton<CombatRules>().ReachOf(ref content.Skills[content.FindSkill(shot)], 1, default).Range;
        }

        /// <summary>
        /// So many of each kind of shooter that don't reach their target where they start: characters that see a rat; archers of the
        /// bandits that see a character, and those one shot from beyond their aggro range.
        /// </summary>
        /// <param name="isShotStopped">The obstacles stop shots, so they may start as near as they like.</param>
        /// <param name="areTargetsWalking">Each target walks to and fro, a leg and a rest of its own.</param>
        public List<(FieldShot With, FieldShot Without)> Shoot(IReadOnlyList<int2> obstacles, int count, bool isShotStopped, bool areTargetsWalking, Func<FieldPair, bool> isWanted)
        {
            string foe = _areCharacters ? ShippedFieldStage.Rat : Archer;
            float sight = _stage.BetweenMiddles(foe, _areCharacters ? _stage.Rules.DefaultSearchRadius : _stage.AggroRangeOf(Archer));
            float least = isShotStopped ? 1f : _stage.BetweenMiddles(foe, _shotRange) + JustBeyond;
            var shots = _sample.Across(obstacles, least, sight, count, isWanted).Select(pair => ShootTwice(pair, isHit: false, areTargetsWalking)).ToList();
            if (!_areCharacters)
            {
                shots.AddRange(_sample.Across(obstacles, sight + JustBeyond, _stage.ShotReach, count, isWanted).Select(pair => ShootTwice(pair, isHit: true, areTargetsWalking)));
            }

            return shots;
        }

        /// <summary>By who shot: how many found a stand, how much shorter that made it, and what the searches did.</summary>
        public void Print(string title, List<(FieldShot With, FieldShot Without)> shots)
        {
            foreach (var kind in shots.GroupBy(shot => shot.With.Shooter))
            {
                var stood = kind.Where(shot => shot.With.HadStand && shot.With.HasShot && shot.Without.HasShot).ToList();
                TestContext.WriteLine($"{title}, {kind.Key}: {kind.Count()}, of them {kind.Count(shot => shot.With.Searches > 0)} looked for a stand and {kind.Count(shot => shot.With.HadStand)} found one; shot {kind.Count(shot => shot.With.HasShot)} (without stands {kind.Count(shot => shot.Without.HasShot)}), from the own bank {kind.Count(shot => shot.With.HasShot && shot.With.IsFromOwnBank)} (without {kind.Count(shot => shot.Without.HasShot && shot.Without.IsFromOwnBank)})");
                if (stood.Count > 0)
                {
                    TestContext.WriteLine($"  those {stood.Count} with a stand walked {stood.Average(shot => shot.With.Walked):F1} tiles on average, median {Median(stood.Select(shot => shot.With.Walked)):F1}, most {stood.Max(shot => shot.With.Walked):F1}, in {stood.Average(shot => shot.With.Ticks):F0} ticks; without {stood.Average(shot => shot.Without.Walked):F1}, median {Median(stood.Select(shot => shot.Without.Walked)):F1}, most {stood.Max(shot => shot.Without.Walked):F1}, in {stood.Average(shot => shot.Without.Ticks):F0} ticks; farther than without: {stood.Count(shot => shot.With.Walked > shot.Without.Walked + 1f)}");
                }
            }

            var ranOut = shots.SelectMany(shot => shot.With.RanOut).ToList();
            var turns = shots.SelectMany(shot => shot.With.Turns).ToList();
            var missed = ranOut.Where(search => search.HasStand).ToList();
            TestContext.WriteLine($"  {shots.Sum(shot => shot.With.Searches)} searches, {ranOut.Count} ran out (of {shots.Count(shot => shot.With.RanOut.Count > 0)} shooters); {missed.Count} of those had a stand, {missed.Count(search => search.IsOnOwnBank)} on the own bank{(missed.Count > 0 ? $", {missed.Min(search => search.Cells)} to {missed.Max(search => search.Cells)} cells and rays off, median {Median(missed.Select(search => (float)search.Cells)):F0}, {missed.Min(search => search.Way):F1} to {missed.Max(search => search.Way):F1} tiles" : "")}");
            TestContext.WriteLine($"  turns made {turns.Count(turn => !turn.IsRefused)}, {turns.Count(turn => !turn.IsRefused && turn.IsOnOneBank)} of them on one bank; refused {turns.Count(turn => turn.IsRefused)}, {turns.Count(turn => turn.IsRefused && turn.IsOnOneBank)} on one bank; most turns of one shooter {shots.Max(shot => shot.With.Turns.Count(turn => !turn.IsRefused))}");
            foreach (var turn in turns.Where(turn => turn.IsOnOneBank).Take(10))
            {
                TestContext.WriteLine($"    {turn}");
            }

            var never = shots.Where(shot => shot.Without.HasShot && !shot.With.HasShot).ToList();
            TestContext.WriteLine($"  shot only without stands: {never.Count}, of them gave up {never.Count(shot => shot.With.HasGivenUp)}; still at it after {LongestWalk} ticks: {never.Count(shot => shot.With.Ticks >= LongestWalk)}, of all without stands {shots.Count(shot => shot.Without.Ticks >= LongestWalk)}");
            foreach (var (with, without) in shots.Where(shot => !shot.With.HasShot || shot.With.Ticks > shot.Without.Ticks + Patience).OrderByDescending(shot => shot.With.Ticks - shot.Without.Ticks).Take(10))
            {
                TestContext.WriteLine($"  LATER OR NEVER: {with}; without stands: {without}");
            }
        }

        public void Dispose() => _scratch.Dispose();

        private float Median(IEnumerable<float> values)
        {
            var sorted = values.OrderBy(value => value).ToList();
            return sorted[sorted.Count / 2];
        }

        private (FieldShot With, FieldShot Without) ShootTwice(FieldPair pair, bool isHit, bool isTargetWalking)
        {
            var walk = isTargetWalking ? WalkOf(pair.To) : default;
            return (Shoot(pair, isHit, walk, hasStands: true), Shoot(pair, isHit, walk, hasStands: false));
        }

        /// <summary>A leg of 3 to 8 tiles on the target's bank, each way so many ticks, with a rest at both ends.</summary>
        private TargetWalk WalkOf(int2 from)
        {
            const int least = 3;
            const int most = 8;
            const int tries = 1000;
            for (int i = 0; i < tries; i++)
            {
                var end = from + _random.NextInt2(-most, most + 1);
                float distance = math.distance(from, end);
                if (distance >= least && distance <= most && _stage.Grid.IsWalkable(end) && _stage.Grid.AreConnected(from, end) && _stage.Obstacles.AreOnOneBank(from, end))
                {
                    return new TargetWalk { From = from, To = end, WalkTicks = _random.NextInt(4, 25), RestTicks = _random.NextInt(0, 26) };
                }
            }

            throw new InvalidOperationException($"No place to walk to from {from}.");
        }

        private FieldShot Shoot(FieldPair pair, bool isHit, TargetWalk walk, bool hasStands)
        {
            var rules = _stage.Rules;
            rules.MinStandRange = hasStands ? _minStandRange : NoStands;
            Sim.SetSingleton(rules);
            var hero = _stage.CharacterAt(0, _areCharacters ? pair.From : pair.To);
            var foe = Sim.SpawnEnemy(_areCharacters ? ShippedFieldStage.Rat : Archer, ShippedFieldStage.FieldKey, (float2)(_areCharacters ? pair.To : pair.From) + 0.5f);
            if (isHit)
            {
                Sim.RequestDamage(foe, 1, source: hero);
            }

            var shot = new FieldShot(pair, _areCharacters ? "character with a bow" : isHit ? "bandit archer, shot" : "bandit archer that sees it");
            Watch(shot, _areCharacters ? hero : foe, _areCharacters ? foe : hero, walk);
            _stage.Remove(foe);
            return shot;
        }

        private void Watch(FieldShot shot, Entity shooter, Entity target, TargetWalk walk)
        {
            uint lastSwing = Sim.EntityManager.GetComponentData<Swing>(shooter).StartTick;
            int idle = 0;
            while (shot.Ticks < LongestWalk && idle < Patience && !shot.HasShot)
            {
                walk.Step(Sim, target, shot.Ticks);
                var before = Look(shooter, target);
                Sim.Tick();
                shot.Ticks++;
                shot.Walked += math.distance(before.Position, PositionOf(shooter));
                shot.HasShot = Sim.EntityManager.GetComponentData<Swing>(shooter).StartTick != lastSwing;
                LookAtStand(shot, shooter, before);
                bool isAfterIt = _areCharacters
                    ? Sim.EntityManager.IsComponentEnabled<MoveIntent>(shooter)
                    : Sim.EntityManager.GetComponentData<EnemyTarget>(shooter).Value != Entity.Null;
                idle = isAfterIt ? 0 : idle + 1;
            }

            shot.IsFromOwnBank = _stage.Obstacles.AreOnOneBank(shot.Pair.From, _stage.Grid.ToCell(Sim.LocalPosition(shooter)));
            shot.HasGivenUp = idle > 0;
            shot.End = $"it ended at {Sim.LocalPosition(shooter)}, the target at {Sim.LocalPosition(target)}, {Sim.EntityManager.GetComponentData<ChosenStand>(shooter).Answer}, {(shot.HasGivenUp ? "without a target" : "still after it")}";
        }

        /// <summary>What the decision of the next tick starts from.</summary>
        private Seen Look(Entity shooter, Entity target)
        {
            var position = PositionOf(shooter);
            var path = Sim.EntityManager.GetComponentData<PathState>(shooter);
            return new Seen
            {
                Position = position,
                Target = PositionOf(target),
                TargetRadius = Sim.EntityManager.GetComponentData<BodyRadius>(target).Value,
                Chosen = Sim.EntityManager.GetComponentData<ChosenStand>(shooter),
                WayLeft = path.IsPartial ? float.PositiveInfinity : default(PathLength).From(position, Sim.EntityManager.GetBuffer<PathWaypoint>(shooter, true)),
            };
        }

        private void LookAtStand(FieldShot shot, Entity shooter, in Seen before)
        {
            var counts = _areCharacters ? Sim.CharacterStandSearches() : Sim.EnemyStandSearches();
            shot.Searches += counts.Searches;
            var chosen = Sim.EntityManager.GetComponentData<ChosenStand>(shooter);
            shot.HadStand |= chosen.Answer == StandAnswer.Stand;
            if (counts.Searches == 0)
            {
                return;
            }

            float radius = Sim.EntityManager.GetComponentData<BodyRadius>(shooter).Value;
            if (chosen.Answer == StandAnswer.NotKnown)
            {
                float most = before.Chosen.Answer == StandAnswer.Stand ? float.PositiveInfinity : before.WayLeft;
                bool hasStand = TrySearch(before, chosen.Reach, radius, most, out var stand, out int cells, out float way);
                shot.RanOut.Add(new RanOutSearch(hasStand, hasStand && AreOnOneBank(before.Position, stand), cells, way));
            }

            // Stands.CountTurn refuses by "none" with no wait; a search that finds none waits.
            bool isRefused = before.Chosen.Answer == StandAnswer.Stand && chosen.Answer == StandAnswer.None && chosen.WaitTicks == 0 && chosen.AskAgainTick != ChosenStand.WhenTargetMoves;
            bool isMade = chosen.Turns > before.Chosen.Turns;
            if (isMade || isRefused)
            {
                var from = before.Chosen.Answer == StandAnswer.Stand ? before.Chosen.Place : before.Chosen.TargetPosition;
                var to = chosen.Place;
                if (isRefused)
                {
                    Assert.That(TrySearch(before, chosen.Reach, radius, float.PositiveInfinity, out to, out _, out _), Is.True, "the stand of a refused turn");
                }

                shot.Turns.Add(new FieldTurn(isRefused, AreOnOneBank(from, to), math.distance(from, to), WayBetween(from, to)));
            }
        }

        /// <summary>The search of Stands for one alone on the field, with no bound but the way.</summary>
        private bool TrySearch(in Seen seen, in SkillReach reach, float radius, float mostWay, out float2 stand, out int cells, out float way)
        {
            float room = Sim.GetSingleton<MovementRules>().WaypointReachDistance;
            var search = new StandSearch
            {
                User = new UnitBody(seen.Position, radius),
                Target = new UnitBody(seen.Target, seen.TargetRadius),
                Reach = new SkillReach(reach.Range - room, 0f, reach.NeedsLine, reach.IsBodyWide),
                Line = new ShotLine(Sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld),
                MaxCost = float.IsPositiveInfinity(mostWay) ? int.MaxValue : (int)(mostWay * CostPerTile),
                MaxCells = int.MaxValue,
            };
            bool isFound = Find(ref search, out stand, out way);
            cells = _scratch.LastClosedCount + search.Rays;
            return isFound;
        }

        private float WayBetween(float2 from, float2 to)
        {
            var search = new StandSearch
            {
                User = new UnitBody(from, 0f),
                Target = new UnitBody(to, 0f),
                Reach = new SkillReach(Sim.GetSingleton<MovementRules>().WaypointReachDistance, 0f, false, false),
                MaxCost = int.MaxValue,
                MaxCells = int.MaxValue,
            };
            return Find(ref search, out _, out float way) ? way : float.PositiveInfinity;
        }

        private bool Find(ref StandSearch search, out float2 place, out float way)
        {
            var map = Map;
            bool isFound = search.Find(map, ref _scratch, out var cell) == PathResult.Found;
            place = map.ToWorld(cell);
            way = isFound ? _scratch.Costs[cell.y * map.Size.x + cell.x] / CostPerTile : 0f;
            return isFound;
        }

        private bool AreOnOneBank(float2 a, float2 b) => _stage.Obstacles.AreOnOneBank(Map.ToCell(a), Map.ToCell(b));

        private float2 PositionOf(Entity unit) => Sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;

        private SimTestWorld Sim => _stage.Sim;

        /// <summary>The field where it lies in the world.</summary>
        private NavGridView Map
        {
            get
            {
                var location = Sim.EntityManager.GetComponentData<Pit.Sim.Locations.Location>(Sim.GetLocation(ShippedFieldStage.FieldKey));
                return new NavGridView(Sim.GetSingleton<ContentDatabase>().Blob, location.ContentIndex, location.Origin);
            }
        }

        private struct Seen
        {
            public float2 Position;
            public float2 Target;
            public float TargetRadius;
            public ChosenStand Chosen;
            /// <summary>Infinite for a path that ends short of the target.</summary>
            public float WayLeft;
        }

        /// <summary>How a target walks to and fro; one that is made by itself stands.</summary>
        private struct TargetWalk
        {
            public int2 From;
            public int2 To;
            public int WalkTicks;
            public int RestTicks;

            public readonly void Step(SimTestWorld sim, Entity target, int tick)
            {
                if (WalkTicks == 0)
                {
                    return;
                }

                int leg = WalkTicks + RestTicks;
                if (tick % leg == 0)
                {
                    sim.OrderMove(target, (float2)(tick / leg % 2 == 0 ? To : From) + 0.5f);
                }
                else if (tick % leg == WalkTicks)
                {
                    sim.EntityManager.SetComponentEnabled<MoveIntent>(target, false);
                }
            }
        }
    }
}
