using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Four locations, each with a group of twelve archers on autobattle and twelve bandit archers on the other bank, 20 tiles away, a stream
    /// or a wall between them whose one gap lies far to the side: 48 characters and 48 enemies that all look for a stand, after targets
    /// that don't stop, since either side walks. Over the stream the characters have one; the wall stops shots, so nobody has on its own
    /// side and the searches run out. Every round puts everyone back; in its middle all enemies are moved along the barrier at once, so
    /// that every stand of the characters is lost.
    /// </summary>
    public sealed class StandCrowd : IDisposable
    {
        public const int LocationCount = 4;
        public const int PerSide = 12;
        public const int RoundTicks = 40;
        public const int MeasuredTicks = 600;
        private const int WarmUpTicks = 2 * RoundTicks;
        /// <summary>By then nobody has got to its place, and all characters have one over the stream.</summary>
        private const int MoveTick = 16;
        private const int Size = 48;
        /// <summary>The barrier's columns.</summary>
        private const int BarrierLow = 23;
        private const int BarrierWidth = 3;
        /// <summary>The first row of the gap.</summary>
        private const int GapRow = 44;
        private const int Rows = 6;
        private readonly int2 _charactersCorner = new int2(13, 6);
        private readonly int2 _enemiesCorner = new int2(27, 21);
        /// <summary>So many rows along the barrier all enemies are moved.</summary>
        private const int MovedRows = -12;
        private const float SearchDistance = 25f;
        private const float NoStands = 1000f;
        private const string BanditArcher = "bandit_archer";
        private const string BanditShot = "bandit_shot";

        private readonly SimTestWorld _sim;
        private readonly Entity[] _characters;
        private readonly Entity[] _enemies;
        private int _tick;

        /// <param name="hasStands">False: the same crowd with the rule of the stand switched off.</param>
        public StandCrowd(bool isWall, bool hasStands)
        {
            _sim = new SimTestWorld(Content(isWall));
            try
            {
                if (!hasStands)
                {
                    var rules = _sim.GetSingleton<DecisionRules>();
                    rules.MinStandRange = NoStands;
                    _sim.SetSingleton(rules);
                }

                _sim.Tick();
                _sim.ActiveCharacterLimit = LocationCount * PerSide;
                _characters = new Entity[LocationCount * PerSide];
                _enemies = new Entity[LocationCount * PerSide];
                for (int l = 0; l < LocationCount; l++)
                {
                    for (int i = 0; i < PerSide; i++)
                    {
                        var archer = _sim.Hire($"archer{l}_{i}", "warrior");
                        _sim.Equip(archer, BowContent.ShortBow, 0);
                        _sim.EntityManager.SetComponentData(archer, new SearchRadius { Value = SearchDistance });
                        _characters[l * PerSide + i] = archer;
                        _enemies[l * PerSide + i] = _sim.SpawnEnemy(BanditArcher, KeyOf(l), PlaceOf(_enemiesCorner, i));
                    }

                    var group = _sim.CreateGroup(_characters.Skip(l * PerSide).Take(PerSide).ToArray());
                    _sim.SendGroup(group, KeyOf(l));
                    _sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
                }
            }
            catch
            {
                _sim.Dispose();
                throw;
            }
        }

        public DecisionRules Rules => _sim.GetSingleton<DecisionRules>();

        public StandCounts Stands { get; } = new StandCounts();

        public List<double> TickMs { get; } = new List<double>();

        public List<PathSearchCounts> Searches { get; } = new List<PathSearchCounts>();

        public int[] SlowestFirst => Enumerable.Range(0, TickMs.Count).OrderByDescending(tick => TickMs[tick]).ToArray();

        public double P99Ms => TickMs[SlowestFirst[TickMs.Count - 1 - (int)(TickMs.Count * 0.99)]];

        public void Measure()
        {
            using var measured = new MeasuredTime();
            var stopwatch = new Stopwatch();
            for (int i = 0; i < WarmUpTicks + MeasuredTicks; i++)
            {
                Step();
                stopwatch.Restart();
                _sim.Tick();
                stopwatch.Stop();
                bool isCounted = i >= WarmUpTicks;
                Stands.Look(_sim, isCounted);
                if (isCounted)
                {
                    TickMs.Add(stopwatch.Elapsed.TotalMilliseconds);
                    measured.Add(TickMs[^1]);
                    Searches.Add(_sim.LastPathSearches());
                }
            }
        }

        /// <summary>The ticks from the one that moves the enemies on, on average over the rounds: what losing every stand at once costs.</summary>
        public string DescribeLoss()
        {
            const int shown = 6;
            var rounds = Enumerable.Range(0, TickMs.Count / RoundTicks).Select(round => round * RoundTicks + MoveTick).ToList();
            int worst = rounds.SelectMany(first => Enumerable.Range(first, shown)).OrderByDescending(tick => TickMs[tick]).First();
            return $"from the tick in which all enemies are moved, on average: {string.Join("; ", Enumerable.Range(0, shown).Select(after => $"T+{after} {rounds.Average(tick => TickMs[tick + after]):F3} ms, characters' stands {rounds.Average(tick => Stands.CostOf(Stands.Characters[tick + after])):F0} cells and rays, enemies' {rounds.Average(tick => Stands.CostOf(Stands.Enemies[tick + after])):F0}, paths {rounds.Average(tick => Searches[tick + after].ClosedCells):F0} cells of {rounds.Average(tick => Searches[tick + after].Searches):F0} requests"))}; the worst of them {TickMs[worst]:F3} ms, {DescribeTick(worst)}";
        }

        public string DescribeTick(int tick)
        {
            return $"{tick % RoundTicks} ticks into its round, {Searches[tick].Searches} path requests closing {Searches[tick].ClosedCells} cells, {Stands.DescribeTick(tick)}";
        }

        public void Dispose() => _sim.Dispose();

        private void Step()
        {
            int roundTick = _tick % RoundTicks;
            var reset = new UnitReset(_sim);
            for (int i = 0; i < _characters.Length && roundTick == 0; i++)
            {
                reset.PutBack(_characters[i], PlaceOf(_charactersCorner, i % PerSide));
                reset.PutBack(_enemies[i], PlaceOf(_enemiesCorner, i % PerSide));
            }

            for (int i = 0; i < _enemies.Length && roundTick == MoveTick; i++)
            {
                _sim.Teleport(_enemies[i], _sim.LocalPosition(_enemies[i]) + new float2(0f, MovedRows));
            }

            _tick++;
        }

        private float2 PlaceOf(int2 corner, int index) => (float2)corner + new float2(index / Rows + 0.5f, index % Rows + 0.5f);

        private string KeyOf(int location) => $"crowd{location}";

        private ContentDefinitions Content(bool isWall)
        {
            var content = new BowContent().Create();
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = UnitReset.SturdyHp;
            content.Skills.Add(new SkillDefinition { Key = BanditShot, Target = SkillTarget.Enemy, Range = 5f, CooldownTicks = 30, ImpactTicks = 4, DamagePercent = 1, ProjectileSpeed = 12f });
            content.LootTables.Add(new LootTableDefinition { Key = BanditArcher });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = BanditArcher,
                BodyRadius = 0.3f,
                Stats = new StatBlock { MaxHp = UnitReset.SturdyHp, Attack = 1, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = BanditShot,
                LootTable = BanditArcher,
                AggroRange = SearchDistance,
                LeashRange = TestContent.WholeMapLeash,
            });
            var barrier = Enumerable.Range(0, GapRow * BarrierWidth).Select(i => new int2(BarrierLow + i % BarrierWidth, i / BarrierWidth)).ToArray();
            for (int l = 0; l < LocationCount; l++)
            {
                var location = new LocationDefinition { Key = KeyOf(l), Size = new int2(Size, Size), EntryPosition = new float2(1.5f, 1.5f) };
                if (isWall)
                {
                    location.BlockedCells.AddRange(barrier);
                }
                else
                {
                    new TestContent().AddLow(location, barrier);
                }

                content.Locations.Add(location);
            }

            return content;
        }
    }
}
