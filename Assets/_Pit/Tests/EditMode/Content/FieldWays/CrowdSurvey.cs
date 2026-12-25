using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unity.Mathematics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>What the memory counts for walkers it alone holds, against the length of their way: each pair once alone and once with eleven more.</summary>
    public sealed class CrowdSurvey
    {
        private const int CrowdSize = 12;
        private const int Alone = 1;
        private readonly ShippedFieldStage _stage;
        private readonly FieldSample _sample;

        public CrowdSurvey(ShippedFieldStage stage, FieldSample sample)
        {
            _stage = stage;
            _sample = sample;
        }

        /// <summary>
        /// The followers of so many pairs across the obstacles, farther apart than <paramref name="sight"/>, for one and for a crowd; prints a
        /// line for each size. A crowd whose members aren't all on a long way beyond that sight is left out.
        /// </summary>
        public List<FieldFollower> Follow(string walker, IReadOnlyList<int2> obstacles, float sight, float most, int count, Func<FieldPair, bool> isWanted, Func<IReadOnlyList<int2>, int2, List<FieldFollower>> follow)
        {
            var all = new List<FieldFollower>();
            var pairs = _sample.Across(obstacles, sight + 1f, most, count, isWanted);
            foreach (int size in new[] { Alone, CrowdSize })
            {
                var groups = pairs.Select(pair => follow(CellsAround(pair, size), pair.To)).Where(group => group.Count > 0).ToList();
                var followers = groups.SelectMany(group => group).ToList();
                if (followers.Count == 0)
                {
                    TestContext.WriteLine($"{walker}, {size} together: none of {pairs.Count} pairs had all on a long way");
                    continue;
                }

                var rooms = followers.Select(follower => follower.RoomPercent).OrderBy(room => room).ToList();
                TestContext.WriteLine($"{walker}, {size} together: {groups.Count} of {pairs.Count} pairs, ways of {followers.Min(follower => follower.Way):F1} to {followers.Max(follower => follower.Way):F1}; counted beyond the way {rooms[rooms.Count / 2]:F1} % (median), {rooms[rooms.Count * 95 / 100]:F1} % (95 of 100), at most {rooms[rooms.Count - 1]:F1} %; the longest blocked {followers.Max(follower => follower.LongestBlocked)} ticks; counted at most {followers.Max(follower => follower.CountedPercent):F1} % of the way before they saw it again; never did: {followers.Count(follower => !follower.HasSeenAgain)}");
                TestContext.WriteLine($"  the most: {string.Join("; ", followers.OrderByDescending(follower => follower.RoomPercent).Take(3))}");
                all.AddRange(followers);
            }

            return all;
        }

        /// <summary>The start and the walkable cells nearest to it on its side, no two walkers on one.</summary>
        private List<int2> CellsAround(FieldPair pair, int size)
        {
            const int reach = 6;
            var cells = new List<int2>();
            for (int i = 0; i < (2 * reach + 1) * (2 * reach + 1); i++)
            {
                cells.Add(pair.From + new int2(i % (2 * reach + 1) - reach, i / (2 * reach + 1) - reach));
            }

            return cells.Where(cell => _stage.Grid.IsWalkable(cell) && _stage.Grid.AreConnected(cell, pair.From))
                .OrderBy(cell => math.distancesq(cell, pair.From))
                .Take(size)
                .ToList();
        }
    }
}
