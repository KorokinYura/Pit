using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.Tests.Timing;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Crowded locations with a group of sturdy tanks fighting in each; measures the average tick after a warm-up and
    /// remembers each tank's experience before the measurement.
    /// </summary>
    public sealed class CrowdRun
    {
        public const int WarmUpTicks = 100;
        public const int MeasuredTicks = 600;
        /// <summary>The last measured ticks, in which even a provoked walled crowd has arrived at its tanks: the approach's long searches are over.</summary>
        public const int SettledTicks = 300;
        /// <summary>How near a rat of a shooting crowd sees a player by itself, in tiles.</summary>
        public const float ArcherAggroRange = 2f;
        public const float ClanAssistRange = 5f;
        /// <summary>Half speed: most rats are still on their way when they die.</summary>
        private const int ArcherRatMoveSpeed = 50;
        /// <summary>Twice as far and three times as often as the shipped bow shoots, so many arrows fly and many rats have far to run.</summary>
        private const float ArcherShotRange = 12f;
        private const int ArcherShotCooldownTicks = 10;
        private const string RatArcher = "rat_archer";
        private const string BladeStorm = "blade_storm";
        // The tanks' basic attack.
        private const string Slash = "slash";
        private const string DoubleStrike = "double_strike";
        /// <summary>More than the skills cost in a whole run, so no tank ever waits for mana.</summary>
        private const int LoopingTankMaxMana = 100_000;
        /// <summary>Four times as often as the shipped Power shot, so that many shots burst.</summary>
        private const int LoopedShotCooldownTicks = 20;
        /// <summary>Magic attack for the shipped heal, whose amount is a share of it.</summary>
        private const int RaisingTankMagicAttack = 40;
        /// <summary>Of the first location's group of a taunting crowd, how many walk and taunt by hand.</summary>
        private const int WalkingTaunterCount = 2;
        /// <summary>Slot 0 has battle_cry, which every tank knows from the start.</summary>
        private const int FirstLoopedSlot = 1;
        private const int GroupSize = 8;
        /// <summary>Below RetaliationTicks (TestConfig), so a provoked rat never forgets its attacker.</summary>
        private const int ProvokeIntervalTicks = 40;

        private readonly int _locationCount;
        private readonly int _enemiesPerLocation;
        private readonly int _tanksPerLocation;
        private readonly int2 _size;
        private readonly bool _walled;
        private readonly bool _provoked;
        private readonly int _groupSize;
        private readonly CrowdArms _arms;
        private WalkingTaunters? _walkingTaunters;
        private Entity[] _tanks = Array.Empty<Entity>();
        private long[] _xpBefore = Array.Empty<long>();
        private long[] _xpAfter = Array.Empty<long>();
        private bool[] _aliveAfter = Array.Empty<bool>();
        private (ControlMode Mode, ManualOrderKind Order, bool IsHolding)[] _ordersAfter = Array.Empty<(ControlMode, ManualOrderKind, bool)>();

        /// <param name="provoked">
        /// Every rat, however far, is hurt by a tank again and again (<see cref="Provoke"/>), so the whole location walks
        /// after its attackers through the serpentine.
        /// </param>
        /// <param name="arms">What the tanks fight with; a crowd of basic attacks when null.</param>
        /// <param name="groupSize">The most tanks in one group; a location's last group takes what is left.</param>
        public CrowdRun(int locationCount, int enemiesPerLocation, int tanksPerLocation, int2 size, bool walled = false, bool provoked = false, CrowdArms? arms = null, int groupSize = GroupSize)
        {
            _arms = arms ?? new CrowdArms();
            if (_arms.IsFalling && _arms.IsTaunting)
            {
                throw new ArgumentException("A crowd either dies by schedule or taunts: the tanks that walk and taunt by hand must live.", nameof(arms));
            }

            if (_arms.IsCaring && (locationCount != 1 || tanksPerLocation > groupSize))
            {
                throw new ArgumentException("The Clerics are one group in one location.", nameof(arms));
            }

            _groupSize = groupSize;
            Blocks = new BlockCounts(_arms.Stance);
            Charges = new ChargeCounts(new ContentId(_arms.AreRatsCharging ? BoarContent.Charge : ChargeContent.Charge));
            Falls = new CrowdFalls(_arms.BodiesPerGroup, _arms.LoopsRaising);
            _provoked = provoked;
            _size = size;
            _walled = walled;
            _locationCount = locationCount;
            _enemiesPerLocation = enemiesPerLocation;
            _tanksPerLocation = tanksPerLocation;
        }

        public int UnitCount => _locationCount * (_enemiesPerLocation + _tanksPerLocation);

        /// <summary>The first tick after the world is built (the mass spawn), in milliseconds; set by Measure.</summary>
        public double SpawnTickMs { get; private set; }

        /// <summary>The 99th percentile of the measured ticks, in milliseconds (a spike number steadier than the worst); set by Measure.</summary>
        public double P99TickMs { get; private set; }

        /// <summary>The slowest measured tick, in milliseconds; set by Measure.</summary>
        public double WorstTickMs { get; private set; }

        /// <summary>Each measured tick's path requests; set by Measure.</summary>
        public List<PathSearchCounts> Searches { get; } = new List<PathSearchCounts>();

        /// <summary>Each measured tick's searches of the tanks for a place to shoot from; set by Measure.</summary>
        public List<StandSearchCounts> StandSearches { get; } = new List<StandSearchCounts>();

        /// <summary>The tanks that attack somebody by themselves after each measured tick (none on autobattle).</summary>
        public List<int> AutoTargets { get; } = new List<int>();

        /// <summary>Why the units asked for them, tick by tick.</summary>
        public List<PathRequestReasons.Requests> Reasons { get; } = new List<PathRequestReasons.Requests>();

        /// <summary>The lines of the rats that shoot, over the measured ticks (none are watched without bows).</summary>
        public ShotLineChanges Lines { get; } = new ShotLineChanges(new ContentId(RatArcher), new ContentId(BowContent.Shot));

        /// <summary>Each measured tick's milliseconds; set by Measure.</summary>
        public double[] TickMs { get; private set; } = Array.Empty<double>();

        /// <summary>The measured ticks' indexes, the slowest tick's first; set by Measure.</summary>
        public int[] SlowestFirst { get; private set; } = Array.Empty<int>();

        /// <summary>The last <see cref="SettledTicks"/> ticks' indexes, the slowest tick's first; set by Measure.</summary>
        public int[] SettledSlowestFirst => SlowestFirst.Where(tick => tick >= MeasuredTicks - SettledTicks).ToArray();

        /// <summary>The projectiles in the air after each measured tick.</summary>
        public List<int> Flying { get; } = new List<int>();

        /// <summary>What the tanks' area skills did in the measured ticks (all empty without them).</summary>
        public AreaHitCounts AreaHits { get; } = new AreaHitCounts(BladeStorm, DoubleStrike, Slash);

        /// <summary>How often a second spin of Blade storm hit somebody in the measured ticks.</summary>
        public int SecondSpins => AreaHits.SecondHitsOf(BladeStorm);

        /// <summary>How often the second blow of Double strike landed in the measured ticks.</summary>
        public int SecondStrikes => AreaHits.SecondHitsOf(DoubleStrike);

        /// <summary>How often the off hand's blow of a basic attack with two weapons landed in the measured ticks.</summary>
        public int SecondBlows => AreaHits.SecondHitsOf(Slash);

        /// <summary>The deaths of a crowd that dies by schedule and what came of them (all empty without them).</summary>
        public CrowdFalls Falls { get; }

        /// <summary>What the tanks' taunts did in the measured ticks (all empty without them).</summary>
        public TauntCounts Taunts { get; } = new TauntCounts();

        /// <summary>What the tanks' force waves did in the measured ticks (all empty without them).</summary>
        public PushCounts Pushes { get; } = new PushCounts();

        /// <summary>The rats the clan called in the measured ticks (all empty without one clan).</summary>
        public ClanCallCounts ClanCalls { get; } = new ClanCallCounts();

        /// <summary>The damage over time on the rats in the measured ticks (all empty without it).</summary>
        public CrowdWounds Wounds { get; } = new CrowdWounds();

        /// <summary>What a group of Clerics is short of and what its skills did in the measured ticks (all empty without one).</summary>
        public CrowdCare Care { get; } = new CrowdCare();

        /// <summary>What the charges of the tanks, or of the rats, did in the measured ticks (all empty without them).</summary>
        public ChargeCounts Charges { get; }

        /// <summary>The hits on tanks in a stance and their blocks in the measured ticks (all empty without one).</summary>
        public BlockCounts Blocks { get; }

        /// <summary>The blows on tanks that hold a pair, their parries and the counters in the measured ticks (all empty without a pair).</summary>
        public ParryCounts Parries { get; } = new ParryCounts();

        /// <summary>How many shots left the tanks' buffs by themselves in the measured ticks.</summary>
        public int Spikes { get; private set; }

        /// <summary>How many hits of damage over time landed in the measured ticks of a crowd of mages.</summary>
        public int Burns { get; private set; }

        /// <summary>How many swings of a basic attack the tanks started in the measured ticks.</summary>
        public int BasicAttacks { get; private set; }

        /// <summary>The enemies walking toward a target farther than their aggro range, after each measured tick.</summary>
        public List<int> FarChasers { get; } = new List<int>();

        /// <summary>The farthest of <see cref="FarChasers"/> in any measured tick, edge to edge in tiles.</summary>
        public float FarthestChase { get; private set; }

        public string DescribeShooting()
        {
            int searches = Searches.Sum(tick => tick.Searches);
            long closed = Searches.Sum(tick => (long)tick.ClosedCells);
            return $"path requests {searches} closing {closed} cells in all, per tick {Searches.Average(tick => tick.Searches):F2} (most {Searches.Max(tick => tick.Searches)}) closing {Searches.Average(tick => tick.ClosedCells):F0} (most {Searches.Max(tick => tick.ClosedCells)}; most in one request {Searches.Max(tick => tick.MostClosedCells)}), failed {Searches.Sum(tick => tick.FailedPaths)}; " +
                $"arrows in the air {Flying.Average():F2} (most {Flying.Max()}); " +
                $"enemies walking after a target beyond their aggro range {FarChasers.Average():F2} (most {FarChasers.Max()}), the farthest {FarthestChase:F1} tiles away";
        }

        /// <summary>Whom the tanks attacked by themselves, and what their searches for a place to shoot from cost.</summary>
        public string DescribeAutoAttacks()
        {
            return $"tanks with a target of their own {AutoTargets.Average():F1} of {_tanks.Length} (fewest {AutoTargets.Min()}), basic attacks {BasicAttacks}; " +
                $"searches for a stand {StandSearches.Sum(tick => tick.Searches)} (most in a tick {StandSearches.Max(tick => tick.Searches)}), bends {StandSearches.Sum(tick => tick.Bends)}, closing {StandSearches.Sum(tick => (long)tick.ClosedCells)} cells (most {StandSearches.Max(tick => tick.ClosedCells)}), rays {StandSearches.Sum(tick => (long)tick.Rays)} (most {StandSearches.Max(tick => tick.Rays)})";
        }

        /// <summary>What the area skills did, and the <paramref name="count"/> slowest ticks with their damage requests, the slowest first.</summary>
        public string DescribeAreaHits(int count)
        {
            return $"{AreaHits.Describe()} (second spins {SecondSpins}, second strikes {SecondStrikes}); " +
                $"the {count} slowest ticks: {string.Join("; ", SlowestFirst.Take(count).Select(tick => $"{tick}: {TickMs[tick]:F3} ms, {AreaHits.DescribeTick(tick)}"))}";
        }

        /// <summary>What came of the deaths, and the <paramref name="count"/> slowest ticks with their bodies and path requests, the slowest first.</summary>
        public string DescribeFalls(int count)
        {
            return $"{Falls.Describe()}; path requests per tick {Searches.Average(tick => tick.Searches):F2} (most {Searches.Max(tick => tick.Searches)}) closing {Searches.Average(tick => tick.ClosedCells):F0} cells (most {Searches.Max(tick => tick.ClosedCells)}); " +
                $"the {count} slowest ticks: {string.Join("; ", SlowestFirst.Take(count).Select(tick => $"{tick}: {TickMs[tick]:F3} ms, {Falls.DescribeTick(tick)}, {Searches[tick].Searches} requests closing {Searches[tick].ClosedCells} cells"))}";
        }

        /// <summary>
        /// What the taunts did, the tick in which the most enemies turned at once, and the tick in which the most taunts landed
        /// with the next. The tanks taunt again before a taunt ends, so several waves overlap there.
        /// </summary>
        public string DescribeTaunts()
        {
            int turned = Taunts.MostTurnedTick;
            return $"{Taunts.Describe()}; the tick in which the most turned, {turned}: {TickMs[turned]:F3} ms, {Taunts.Turned[turned]} enemies turned, {Searches[turned].Searches} path requests closing {Searches[turned].ClosedCells} cells; " +
                $"overlapping waves, {Taunts.DescribeWave(TickMs, Searches)}";
        }

        /// <summary>The time of the last <see cref="SettledTicks"/> ticks alone, and the <paramref name="count"/> slowest of them with what the taunts did in each.</summary>
        public string DescribeSettled(int count)
        {
            int[] settled = SettledSlowestFirst;
            return $"the settled last {settled.Length} ticks, the approach over: {settled.Average(tick => TickMs[tick]):F3} ms per tick (average), p99 {TickMs[settled[settled.Length - 1 - (int)(settled.Length * 0.99)]]:F3} ms, worst {TickMs[settled[0]]:F3} ms, " +
                $"{settled.Average(tick => Searches[tick].Searches):F1} path requests closing {settled.Average(tick => Searches[tick].ClosedCells):F0} cells per tick; the {count} slowest: " +
                string.Join("; ", settled.Take(count).Select(tick => $"{tick}: {TickMs[tick]:F3} ms, {Searches[tick].Searches} requests closing {Searches[tick].ClosedCells} cells{TauntsIn(tick)}"));
        }

        /// <summary>Why the paths were asked for, over all measured ticks, and what the watched lines of sight did.</summary>
        public string DescribeRequests()
        {
            var all = Reasons.Aggregate((sum, tick) => sum.Plus(tick));
            return $"path requests by reason, {all.DescribeShares()}; " +
                $"early (the same target again before the interval) {all.Early}, most in a tick {Reasons.Max(tick => tick.Early)}; " +
                $"lines of the rats that shoot, in range of their target: {Lines.InRange} looks, {Lines.Blocked} blocked, opened {Lines.Opened} and closed {Lines.Closed} times, {Lines.Flickers} of these within RepathIntervalTicks of the rat's last change";
        }

        /// <summary>The slowest ticks with their path requests, and how the time goes with the closed cells over all of them.</summary>
        public string DescribeSlowest(int count)
        {
            int tenth = TickMs.Length / 10;
            int[] mostCellsFirst = Enumerable.Range(0, TickMs.Length).OrderByDescending(tick => Searches[tick].ClosedCells).ToArray();
            return $"the {count} slowest ticks: {string.Join("; ", SlowestFirst.Take(count).Select(tick => $"{tick}: {TickMs[tick]:F3} ms, {Searches[tick].Searches} requests closing {Searches[tick].ClosedCells} cells, {FarChasers[tick]} far chasers, most requests toward one point {Reasons[tick].MostForOneTarget} ({Reasons[tick].Describe()}){TauntsIn(tick)}"))}; " +
                $"the {tenth} ticks that closed the most cells: {Cells(mostCellsFirst.Take(tenth))}; the {tenth} that closed the fewest: {Cells(mostCellsFirst.Skip(TickMs.Length - tenth))}";
        }

        /// <summary>The measured ticks in runs of <paramref name="length"/>: how the crowd and its cost change over the measurement.</summary>
        public string DescribeCourse(int length)
        {
            var runs = Enumerable.Range(0, TickMs.Length / length).Select(run => Enumerable.Range(run * length, length).ToArray());
            return $"every {length} ticks (ms, requests, closed cells, far chasers per tick): " +
                string.Join("; ", runs.Select(ticks => $"{ticks.Average(tick => TickMs[tick]):F3}, {ticks.Average(tick => Searches[tick].Searches):F1}, {ticks.Average(tick => Searches[tick].ClosedCells):F0}, {ticks.Average(tick => FarChasers[tick]):F0}"));
        }

        /// <summary>What the taunts did in a tick; nothing in a crowd without the taunt.</summary>
        private string TauntsIn(int tick)
        {
            return _arms.IsTaunting ? $", {Taunts.DescribeTick(tick)}" : string.Empty;
        }

        private string Cells(IEnumerable<int> ticks)
        {
            return $"{ticks.Average(tick => TickMs[tick]):F3} ms and {ticks.Average(tick => Searches[tick].ClosedCells):F0} cells on average";
        }

        /// <summary>
        /// Builds the world, warms it up and returns the measured milliseconds per tick (the average). With
        /// <paramref name="splits"/> the ticks run system by system (<see cref="SimTestWorld.TickBySystem"/>), each tick's
        /// times by system added to it.
        /// </summary>
        public double Measure(List<Dictionary<string, double>>? splits = null)
        {
            var content = new CrowdedContent().Create(_locationCount, _enemiesPerLocation, _size, _walled);
            if (_arms.RatMaxHp > 0)
            {
                content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MaxHp = _arms.RatMaxHp;
            }

            if (_arms.IsParrying)
            {
                var parry = content.Skills.Find(skill => skill.Key == TestContent.Parry);
                (parry.ParryChancePermille, parry.CounterChancePermille) = (ParryCounts.ChancePermille, ParryCounts.ChancePermille);
            }

            if (_arms.AreRatsOneClan)
            {
                var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
                rat.Clan = "rats";
                rat.AssistRange = ClanAssistRange;
            }

            if (_arms.AreRatsCharging)
            {
                new BoarContent().AddCharge(content);
                var charge = content.Skills.Find(skill => skill.Key == BoarContent.Charge);
                charge.CooldownTicks = _arms.LoopedCooldownTicks;
                if (_arms.AreChargesAtTheFarthest)
                {
                    (charge.PicksFarthest, charge.Range) = (true, PackContent.LeapRange);
                }

                content.Enemies.Find(enemy => enemy.Key == "rat").Skills.Add(BoarContent.Charge);
            }

            if (_arms.AreRatsShooting)
            {
                GiveBows(content);
            }

            if (_arms.Skills.Any())
            {
                GiveSkills(content);
            }

            if (_arms.IsFalling)
            {
                Falls.AddContent(content, _locationCount);
                var stats = content.Classes.Find(definition => definition.Key == "tank").BaseStats;
                stats.MaxMana = LoopingTankMaxMana;
                stats.MagicAttack = RaisingTankMagicAttack;
                content.Classes.Find(definition => definition.Key == "tank").BaseStats = stats;
            }

            if (_arms.IsWounding)
            {
                Wounds.AddContent(content);
            }

            if (_arms.IsCaring)
            {
                Care.AddContent(content);
            }

            KeepTankStrength(content);
            int shippedMaxBlockChance = _arms.Shield.Length > 0 ? ReadShippedMaxBlockChance() : 0;
            using var sim = new SimTestWorld(content);
            using var measured = new MeasuredTime();
            var spawnStopwatch = Stopwatch.StartNew();
            sim.Tick();
            spawnStopwatch.Stop();
            SpawnTickMs = spawnStopwatch.Elapsed.TotalMilliseconds;
            measured.Add(SpawnTickMs);
            sim.ActiveCharacterLimit = _locationCount * _tanksPerLocation;
            sim.CharacterLimit = _locationCount * _tanksPerLocation;
            if (_arms.Shield.Length > 0)
            {
                var rules = sim.GetSingleton<StatRules>();
                rules.MaxBlockChance = shippedMaxBlockChance;
                sim.SetSingleton(rules);
            }

            if (_arms.IsManual)
            {
                // The rats stand farther than the shipped auto-attack looks.
                var rules = sim.GetSingleton<DecisionRules>();
                rules.AutoAttackRadius = rules.DefaultSearchRadius;
                sim.SetSingleton(rules);
            }

            _tanks = new Entity[_locationCount * _tanksPerLocation];
            for (int l = 0; l < _locationCount; l++)
            {
                var members = new Entity[_tanksPerLocation];
                for (int t = 0; t < _tanksPerLocation; t++)
                {
                    members[t] = sim.Hire($"tank{l}_{t}", "tank");
                    Assert.That(members[t], Is.Not.EqualTo(Entity.Null), "precondition: every hire was accepted");
                    _tanks[l * _tanksPerLocation + t] = members[t];
                    if (_arms.Weapon.Length > 0)
                    {
                        sim.Equip(members[t], _arms.WeaponOf(t), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
                    }

                    if (_arms.IsPair)
                    {
                        sim.Equip(members[t], _arms.Weapon, default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
                    }

                    if (_arms.IsParrying)
                    {
                        sim.SetKnownLevel(members[t], TestContent.Parry, 1);
                    }

                    if (_arms.Shield.Length > 0)
                    {
                        sim.Equip(members[t], _arms.Shield, default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
                    }

                    LoopSkills(sim, members[t], t);
                    sim.EntityManager.SetComponentData(members[t], new AutoAttack { IsOn = !_arms.IsAutoAttackOff });
                    if (_arms.IsManual)
                    {
                        // Not by request: each would run a tick.
                        sim.EntityManager.SetComponentData(members[t], new Control { Mode = ControlMode.Manual });
                    }
                }

                for (int first = 0; first < members.Length; first += _groupSize)
                {
                    var grouped = members.Skip(first).Take(_groupSize).ToArray();
                    var group = sim.CreateGroup(grouped);
                    sim.SendGroup(group, $"crowd{l}");
                    if (_arms.IsHoldingPlace)
                    {
                        foreach (var tank in grouped)
                        {
                            sim.EntityManager.SetComponentData(tank, new ManualOrder { IsHoldingPlace = true });
                        }
                    }

                    if (_arms.IsFalling)
                    {
                        Falls.Follow(sim, grouped, l);
                    }

                    if (_arms.IsTaunting && l == 0 && first == 0)
                    {
                        _walkingTaunters = new WalkingTaunters(sim, group, grouped.Skip(grouped.Length - WalkingTaunterCount).ToArray(), "crowd0", FirstLoopedSlot + Array.IndexOf(_arms.Looped, TauntContent.Taunt), _arms.LoopsTaunt);
                    }

                    if (_arms.IsShooting)
                    {
                        sim.SetGroupTargetMode(group, GroupTargetMode.Spread);
                    }
                }
            }

            var xp = new XpTotals(sim.GetSingleton<LevelingRules>());
            // From the warm-up on, so every unit's last push or charge is known when the measured ticks start.
            var reasons = new PathRequestReasons(sim);
            for (int i = 0; i < WarmUpTicks; i++)
            {
                Prepare(sim, i);
                sim.Tick();
                reasons.Count(sim);
            }

            AreaHits.Look(sim, _tanks, isCounted: false);
            if (_arms.IsTaunting)
            {
                Taunts.Look(sim, isCounted: false);
            }

            if (_arms.IsPushing)
            {
                Pushes.Look(sim, isCounted: false);
            }

            if (_arms.IsCharging)
            {
                Charges.Look(sim, isCounted: false);
            }

            _xpBefore = _tanks.Select(tank => xp.Of(sim.EntityManager.GetComponentData<Character>(tank))).ToArray();
            var tickStopwatch = new Stopwatch();
            TickMs = new double[MeasuredTicks];
            for (int i = 0; i < MeasuredTicks; i++)
            {
                Prepare(sim, WarmUpTicks + i);
                var split = splits != null ? new Dictionary<string, double>() : null;
                tickStopwatch.Restart();
                if (split != null)
                {
                    sim.TickBySystem(split);
                }
                else
                {
                    sim.Tick();
                }

                tickStopwatch.Stop();
                TickMs[i] = tickStopwatch.Elapsed.TotalMilliseconds;
                measured.Add(TickMs[i]);
                Searches.Add(sim.LastPathSearches());
                StandSearches.Add(sim.CharacterStandSearches());
                AutoTargets.Add(_tanks.Count(tank => OrderOf(sim, tank).AutoTarget != Entity.Null));
                Reasons.Add(reasons.Count(sim));
                Flying.Add(sim.CountEntitiesWith<Projectile>());
                FarChasers.Add(CountFarChasers(sim, content));
                BasicAttacks += CountBasicAttacks(sim);
                if (_arms.AreRatsShooting)
                {
                    Lines.Look(sim);
                }

                if (_arms.Looped.Length > 0 || _arms.IsPair)
                {
                    AreaHits.Look(sim, _tanks, isCounted: true);
                }

                if (_arms.IsPair)
                {
                    Parries.Look(sim, _tanks);
                }

                if (_arms.IsFalling)
                {
                    Falls.Look(sim);
                }

                if (_arms.IsTaunting)
                {
                    Taunts.Look(sim, isCounted: true);
                }

                if (_arms.IsPushing)
                {
                    Pushes.Look(sim, isCounted: true);
                }

                if (_arms.IsCharging)
                {
                    Charges.Look(sim, isCounted: true);
                }

                if (_arms.IsSpiking)
                {
                    Spikes += CountSpikes(sim);
                    Burns += CountBurns(sim);
                }

                if (_arms.AreRatsOneClan)
                {
                    ClanCalls.Look(sim);
                }

                if (_arms.IsWounding)
                {
                    Wounds.Look(sim);
                }

                if (_arms.IsCaring)
                {
                    Care.Look(sim, _tanks);
                }

                if (_arms.Stance.Length > 0)
                {
                    Blocks.Look(sim, _tanks);
                }

                if (split != null)
                {
                    splits!.Add(split);
                }
            }

            _aliveAfter = _tanks.Select(tank => sim.EntityManager.HasComponent<LocalTransform>(tank)).ToArray();
            _ordersAfter = _tanks.Select(tank => (sim.EntityManager.GetComponentData<Control>(tank).Mode, OrderOf(sim, tank).Kind, OrderOf(sim, tank).IsHoldingPlace)).ToArray();
            _xpAfter = _tanks.Select(tank => xp.Of(sim.EntityManager.GetComponentData<Character>(tank))).ToArray();
            SlowestFirst = Enumerable.Range(0, MeasuredTicks).OrderByDescending(tick => TickMs[tick]).ToArray();
            P99TickMs = TickMs[SlowestFirst[MeasuredTicks - 1 - (int)(MeasuredTicks * 0.99)]];
            WorstTickMs = TickMs[SlowestFirst[0]];
            return TickMs.Average();
        }

        private void GiveBows(ContentDefinitions content)
        {
            new BowContent().Add(content);
            var shot = content.Skills.Find(skill => skill.Key == BowContent.Shot);
            shot.Range = ArcherShotRange;
            shot.CooldownTicks = ArcherShotCooldownTicks;
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            rat.Stats.MoveSpeed = ArcherRatMoveSpeed;
            rat.AggroRange = ArcherAggroRange;
            // Every enemy needs a table of its own; this one drops nothing.
            content.LootTables.Add(new LootTableDefinition { Key = RatArcher });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = RatArcher,
                BodyRadius = rat.BodyRadius,
                Stats = rat.Stats,
                BasicAttackSkill = BowContent.Shot,
                XpReward = rat.XpReward,
                GoldMin = rat.GoldMin,
                GoldMax = rat.GoldMax,
                LootTable = RatArcher,
                AggroRange = ArcherAggroRange,
                LeashRange = rat.LeashRange,
            });
            for (int l = 0; l < _locationCount; l++)
            {
                var zones = content.Locations.Find(location => location.Key == $"crowd{l}").SpawnZones;
                for (int zone = 0; zone < zones.Count; zone += 2)
                {
                    zones[zone].Enemy = RatArcher;
                }
            }
        }

        /// <summary>The cap the game is baked with; with the test config's 1000 a hit on a Shield wall would not be rolled.</summary>
        private int ReadShippedMaxBlockChance()
        {
            using var subscene = new SimulationSubscene();
            return subscene.Find<SimConfigAuthoring>().CreateStatRules().MaxBlockChance;
        }

        /// <summary>
        /// The held weapon gets at least the tank's own attacks, whose place it takes, so an armed crowd kills no slower than a
        /// bare-handed one.
        /// </summary>
        private void KeepTankStrength(ContentDefinitions content)
        {
            var tank = content.Classes.Find(definition => definition.Key == "tank").BaseStats;
            foreach (string weapon in _arms.Weapons)
            {
                var modifiers = content.Items.Find(item => item.Key == weapon).Modifiers;
                for (int i = 0; i < modifiers.Count; i++)
                {
                    var modifier = modifiers[i];
                    if (modifier.Stat == StatType.Attack || modifier.Stat == StatType.MagicAttack)
                    {
                        modifier.Flat = math.max(modifier.Flat, modifier.Stat == StatType.Attack ? tank.Attack : tank.MagicAttack);
                        modifiers[i] = modifier;
                    }
                }
            }
        }

        /// <summary>
        /// The shipped skills the tanks use join the content, with the shipped weapons it lacks and the shipped shield, a shooting crowd's made longer and
        /// faster, and the tanks get mana for them.
        /// </summary>
        private void GiveSkills(ContentDefinitions content)
        {
            var shipped = new ShippedContent().Create();
            // A falling crowd's staff is no shipped item; it comes with the resurrection (CrowdFalls.AddContent).
            foreach (string key in _arms.Weapons.Where(key => !_arms.IsFalling && !content.Items.Exists(item => item.Key == key)))
            {
                var weapon = shipped.Items.Find(item => item.Key == key);
                content.Items.Add(weapon);
                if (!string.IsNullOrEmpty(weapon.BasicAttackSkill) && !content.Skills.Exists(skill => skill.Key == weapon.BasicAttackSkill))
                {
                    content.Skills.Add(shipped.Skills.Find(skill => skill.Key == weapon.BasicAttackSkill));
                }
            }

            if (_arms.Shield.Length > 0)
            {
                // The test content's own shield of that name blocks next to nothing.
                content.Items.RemoveAll(item => item.Key == _arms.Shield);
                content.Items.Add(shipped.Items.Find(item => item.Key == _arms.Shield));
            }

            foreach (string key in _arms.Skills)
            {
                var skill = shipped.Skills.Find(candidate => candidate.Key == key);
                content.Skills.Add(skill);
                foreach (string? applied in new[] { skill.Effect, skill.ExtraEffect })
                {
                    if (string.IsNullOrEmpty(applied) || content.Effects.Exists(effect => effect.Key == applied))
                    {
                        continue;
                    }

                    var added = shipped.Effects.Find(effect => effect.Key == applied);
                    content.Effects.Add(added);
                    if (added.LaunchedSkill != null)
                    {
                        content.Skills.Add(shipped.Skills.Find(candidate => candidate.Key == added.LaunchedSkill));
                    }
                }

                if (_arms.LoopedCooldownTicks > 0 && !skill.IsPassive)
                {
                    skill.CooldownTicks = _arms.LoopedCooldownTicks;
                }
            }

            content.Classes.Find(definition => definition.Key == "tank").BaseStats.MaxMana = LoopingTankMaxMana;
            if (!_arms.IsShooting)
            {
                return;
            }

            foreach (string key in _arms.Looped)
            {
                var shot = content.Skills.Find(skill => skill.Key == key);
                shot.Range = ArcherShotRange;
                shot.CooldownTicks = LoopedShotCooldownTicks;
            }
        }

        private void LoopSkills(SimTestWorld sim, Entity tank, int index)
        {
            foreach (string upgrade in _arms.Upgrades)
            {
                sim.SetKnownLevel(tank, upgrade, 1);
            }

            int slot = FirstLoopedSlot;
            if (_arms.IsFalling)
            {
                Falls.PutOnBar(sim, tank, slot);
                slot += 2;
            }

            foreach (string skill in _arms.IsEverySecond(index) ? _arms.Looped.Concat(_arms.LoopedByEverySecond) : _arms.Looped)
            {
                if (_arms.IsCaring && !Care.Knows(index, skill))
                {
                    continue;
                }

                sim.SetKnownLevel(tank, skill, 1);
                sim.PutOnBar(tank, slot++, skill, isLooped: skill != TauntContent.Taunt || _arms.LoopsTaunt);
            }

            if (_arms.Stance.Length > 0)
            {
                sim.SetKnownLevel(tank, _arms.Stance, 1);
                // Only a toggle on the bar can be switched on.
                sim.PutOnBar(tank, slot, _arms.Stance);
                sim.SwitchToggle(tank, _arms.Stance, true);
            }
        }

        /// <summary>What the crowd's staging asks for in the next tick: scratches, deaths, walks and taunts by hand, wounds, the Clerics' health and mana.</summary>
        private void Prepare(SimTestWorld sim, int tick)
        {
            Provoke(sim, tick);
            Falls.Kill(sim);
            _walkingTaunters?.Order(sim, tick);
            if (_arms.IsWounding)
            {
                Wounds.Land(sim, _tanks, tick);
            }

            if (_arms.IsCaring)
            {
                Care.Set(sim, _tanks, tick - WarmUpTicks);
            }
        }

        /// <summary>
        /// Of a provoked crowd, asks for a scratch on every living rat once in <see cref="ProvokeIntervalTicks"/>, in turn,
        /// by one of its location's tanks: what an arrow from afar leaves behind.
        /// </summary>
        private void Provoke(SimTestWorld sim, int tick)
        {
            if (!_provoked)
            {
                return;
            }

            var entityManager = sim.EntityManager;
            var tanksByLocation = _tanks.ToLookup(tank => entityManager.GetSharedComponent<LocationId>(tank).Index);
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            foreach (var enemy in enemies)
            {
                // The content's other locations have rats too, and no tanks.
                var tanks = tanksByLocation[entityManager.GetSharedComponent<LocationId>(enemy).Index];
                // Not the entity's index: the worlds of a run share the numbers, so it would differ from run to run.
                int turn = (int)entityManager.GetComponentData<PersistentId>(enemy).Value;
                if ((turn + tick) % ProvokeIntervalTicks == 0 && tanks.Any())
                {
                    sim.RequestDamage(enemy, 1, source: tanks.ElementAt(turn % _tanksPerLocation));
                }
            }
        }

        /// <summary>A dead tank has none.</summary>
        private ManualOrder OrderOf(SimTestWorld sim, Entity tank)
        {
            return sim.EntityManager.HasComponent<ManualOrder>(tank) ? sim.EntityManager.GetComponentData<ManualOrder>(tank) : default;
        }

        /// <summary>The tanks whose basic attack began in the last tick, one that already hit too.</summary>
        private int CountBasicAttacks(SimTestWorld sim)
        {
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            int count = 0;
            foreach (var tank in _tanks)
            {
                // A disabled Swing keeps its last values.
                if (!sim.EntityManager.HasComponent<Swing>(tank))
                {
                    continue;
                }

                var swing = sim.EntityManager.GetComponentData<Swing>(tank);
                int skill = content.FindSkill(swing.SkillId);
                if (swing.StartTick == sim.CurrentTick && skill >= 0 && content.Skills[skill].IsBasicAttack)
                {
                    count++;
                }
            }

            return count;
        }

        /// <summary>The hits of damage over time of the last tick.</summary>
        private int CountBurns(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            using var hits = query.ToComponentDataArray<HitEvent>(Allocator.Temp);
            int count = 0;
            foreach (var hit in hits)
            {
                count += hit.IsOverTime ? 1 : 0;
            }

            return count;
        }

        /// <summary>The shots the tanks' buffs launched in the last tick.</summary>
        private int CountSpikes(SimTestWorld sim)
        {
            int count = 0;
            foreach (var tank in _tanks)
            {
                if (!sim.EntityManager.HasBuffer<AwayShot>(tank))
                {
                    continue;
                }

                foreach (var shot in sim.EntityManager.GetBuffer<AwayShot>(tank, true))
                {
                    count += shot.LaunchTick == sim.CurrentTick ? 1 : 0;
                }
            }

            return count;
        }

        /// <summary>See <see cref="FarChasers"/>; raises <see cref="FarthestChase"/>.</summary>
        private int CountFarChasers(SimTestWorld sim, ContentDefinitions content)
        {
            var entityManager = sim.EntityManager;
            // Enableable: All takes only the enabled ones, None only those whose Dead is disabled.
            using var query = entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<EnemyTarget>(), ComponentType.ReadOnly<LocalTransform>(), ComponentType.ReadOnly<BodyRadius>(), ComponentType.ReadOnly<MoveIntent>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            int far = 0;
            foreach (var enemy in enemies)
            {
                var target = entityManager.GetComponentData<EnemyTarget>(enemy).Value;
                if (target == Entity.Null || !entityManager.HasComponent<LocalTransform>(target))
                {
                    continue;
                }

                var body = new UnitBody(entityManager.GetComponentData<LocalTransform>(enemy).Position.xy, entityManager.GetComponentData<BodyRadius>(enemy).Value);
                var targetBody = new UnitBody(entityManager.GetComponentData<LocalTransform>(target).Position.xy, entityManager.GetComponentData<BodyRadius>(target).Value);
                float distance = body.EdgeDistanceTo(targetBody);
                var kind = entityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId;
                if (distance > content.Enemies.Find(definition => new ContentId(definition.Key) == kind).AggroRange)
                {
                    far++;
                    FarthestChase = math.max(FarthestChase, distance);
                }
            }

            return far;
        }

        /// <summary>
        /// The experience a location's tanks gained in the measured ticks: tells whether they fought, also where some of them
        /// lie dead at the end.
        /// </summary>
        public long ExperienceGainedIn(int location)
        {
            return Enumerable.Range(location * _tanksPerLocation, _tanksPerLocation).Sum(tank => _xpAfter[tank] - _xpBefore[tank]);
        }

        /// <summary>The measured world was busy: every tank survived and kept earning experience the whole time.</summary>
        public void AssertTanksFoughtThroughout()
        {
            AssertTanksSurvived();
            for (int i = 0; i < _tanks.Length; i++)
            {
                Assert.That(_xpAfter[i], Is.GreaterThan(_xpBefore[i]), $"tank {i} stopped fighting");
            }
        }

        /// <summary>The tanks of a manual crowd stayed under manual control without an order, and hold their place if they did at the start.</summary>
        public void AssertManual()
        {
            Assert.That(_ordersAfter, Is.All.EqualTo((ControlMode.Manual, ManualOrderKind.None, _arms.IsHoldingPlace)));
        }

        public void AssertTanksSurvived()
        {
            for (int i = 0; i < _tanks.Length; i++)
            {
                Assert.That(_aliveAfter[i], Is.True, $"tank {i} died");
            }
        }
    }
}
