using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>Has enemies and characters walk many ways round something on the shipped field, one after another.</summary>
    public sealed class ChaseSurvey
    {
        private readonly string[] _enemies = { "rat", "wolf", "bandit", "bandit_archer" };
        private readonly ShippedFieldStage _stage;
        private readonly FieldSample _sample;

        public ChaseSurvey(ShippedFieldStage stage, FieldSample sample)
        {
            _stage = stage;
            _sample = sample;
        }

        /// <summary>So many that see their target across the obstacles, so many shot from beyond their aggro range, and so many of those slowed.</summary>
        public List<FieldChase> WalkEnemies(IReadOnlyList<int2> obstacles, int count, Func<FieldPair, bool> isWanted)
        {
            var walks = new List<FieldChase>();
            for (int i = 0; i < count; i++)
            {
                string enemy = _enemies[i % _enemies.Length];
                float sight = _stage.BetweenMiddles(enemy, _stage.AggroRangeOf(enemy));
                foreach (var pair in _sample.Across(obstacles, 1f, sight, 1, isWanted))
                {
                    walks.Add(Judged(_stage.ChaseByEnemy(pair, enemy, isShot: false)));
                }

                foreach (bool isSlowed in new[] { false, true })
                {
                    foreach (var pair in _sample.Across(obstacles, sight + 0.01f, _stage.ShotReach, 1, isWanted))
                    {
                        walks.Add(Judged(_stage.ChaseByEnemy(pair, enemy, isShot: true, isSlowed)));
                    }
                }
            }

            return walks;
        }

        /// <summary>So many characters that see a rat across the obstacles.</summary>
        public List<FieldChase> WalkCharacters(IReadOnlyList<int2> obstacles, int count, float searchDistance, Func<FieldPair, bool> isWanted)
        {
            float sight = _stage.BetweenMiddles(ShippedFieldStage.Rat, searchDistance);
            return _sample.Across(obstacles, 1f, sight, count, isWanted)
                .Select(pair => Judged(_stage.ChaseByCharacter(pair, searchDistance)))
                .ToList();
        }

        /// <summary>With what the rule promises for its way.</summary>
        private FieldChase Judged(FieldChase walk)
        {
            float share = _stage.Rules.DetourPercent;
            walk.MustArrive = walk.RememberedDetourPercent > share;
            walk.IsHardlyAbove = !walk.MustArrive && walk.DetourPercent > share;
            return walk;
        }

        /// <summary>What came of them by who walked, and everyone that didn't arrive.</summary>
        public void Print(List<FieldChase> walks)
        {
            foreach (var kind in walks.GroupBy(walk => walk.Walker))
            {
                TestContext.WriteLine($"{kind.Key}: {kind.Count(walk => walk.HasArrived)} of {kind.Count()} arrived ({kind.Count(walk => walk.MustArrive && walk.HasArrived)} of the {kind.Count(walk => walk.MustArrive)} that must), {kind.Count(walk => walk.HasArrived && walk.MemoryTicks > 0)} of them only by memory; {kind.Count(walk => walk.WasPartial)} on a partial path; the longest way {kind.Max(walk => walk.Way):F1}, the most walk left {kind.Max(walk => walk.MostWalkLeft):F1}, the longest time {kind.Max(walk => walk.Ticks)} ticks");
            }

            var hardlyAbove = walks.Where(walk => walk.IsHardlyAbove).ToList();
            TestContext.WriteLine($"lost {walks.Count(walk => !walk.HasArrived)} of {walks.Count}; left out of those that must arrive, hardly above DetourPercent: {hardlyAbove.Count}, {hardlyAbove.Count(walk => !walk.HasArrived)} of them lost");
            TestContext.WriteLine($"the longest of all: {walks.OrderByDescending(walk => walk.Way).First()}");
            foreach (var walk in walks.Where(walk => !walk.HasArrived))
            {
                TestContext.WriteLine($"  {(walk.MustArrive ? "MUST ARRIVE, " : walk.IsHardlyAbove ? "hardly above, " : "")}longer by {walk.DetourPercent:F0} %: {walk}");
            }
        }
    }
}
