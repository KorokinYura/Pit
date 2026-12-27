using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Content.FieldWays
{
    /// <summary>
    /// The shipped field with the shipped config and nobody on it but whom a test puts there, all too sturdy to die and every enemy aggressive: measures the ways
    /// between two places as movement plans them, and has enemies and characters really walk them after a target that stands.
    /// </summary>
    public sealed class ShippedFieldStage : IDisposable
    {
        public const string FieldKey = "field";
        public const string Rat = "rat";
        /// <summary>What a slowed walker loses of its speed, as the shipped hobbling arrow takes, but for the whole way.</summary>
        public const int SlowedBy = 40;
        private const string Warrior = "warrior";
        /// <summary>The MoveSpeed stat every class and enemy ships with.</summary>
        private const int OrdinaryMoveSpeed = 100;
        private const int SturdyHp = 1_000_000;
        /// <summary>Units that ask for a way in one tick.</summary>
        private const int MeterSize = 400;
        /// <summary>A hit and its answer, the first plan, the first tick that remembers.</summary>
        private const int SetOutTicks = 4;
        /// <summary>After this many ticks nobody arrives any more.</summary>
        private const int LongestFollow = 1500;
        /// <summary>Where a unit without a job waits: in the corner by the entry.</summary>
        private readonly int2 _aside = new int2(8, 8);
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly int _contentIndex;
        private readonly List<Entity> _meter = new List<Entity>();
        private readonly List<Entity> _characters = new List<Entity>();

        /// <param name="who">Who decides by itself; the others stand.</param>
        public ShippedFieldStage(Deciding who)
        {
            using var subscene = new SimulationSubscene();
            var assets = subscene.Catalog.Assets;
            var content = new ContentAssetConverter(new MapReader()).Convert(assets);
            new ShippedContent().MakeEnemiesAggressive(content);
            Definition = content.Locations.Find(location => location.Key == FieldKey);
            Zones = Definition.SpawnZones.ToArray();
            Definition.SpawnZones.Clear();
            Obstacles = new FieldObstacles(Definition, assets.OfType<LocationAsset>().Single(location => location.name == FieldKey).Map!);
            content.Classes.Find(character => character.Key == Warrior).BaseStats.MaxHp = SturdyHp;
            foreach (var enemy in content.Enemies)
            {
                enemy.Stats.MaxHp = SturdyHp;
            }

            Sim = new SimTestWorld(content, settings: subscene.Find<SimConfigAuthoring>(), decisions: who != Deciding.Nobody, enemyDecisions: who == Deciding.Enemies || who == Deciding.Everybody);
            try
            {
                if (who == Deciding.Enemies)
                {
                    Sim.DisableSystem<CharacterDecisionSystem>();
                }

                // A share of so much health would hide a rat's bite.
                Sim.DisableSystem<RegenerationSystem>();
                Sim.Tick();
                Sim.Gold = 1_000_000_000L;
                _content = Sim.GetSingleton<ContentDatabase>().Blob;
                _contentIndex = _content.Value.FindLocation(new ContentId(FieldKey));
            }
            catch
            {
                Sim.Dispose();
                throw;
            }
        }

        public enum Deciding
        {
            Nobody = 0,
            Enemies = 10,
            Characters = 20,
            Everybody = 30,
        }

        public SimTestWorld Sim { get; }

        public LocationDefinition Definition { get; }

        /// <summary>The zones the field ships with, empty here.</summary>
        public IReadOnlyList<SpawnZoneDefinition> Zones { get; }

        public FieldObstacles Obstacles { get; }

        public NavGridView Grid => new NavGridView(_content, _contentIndex, float2.zero);

        public DecisionRules Rules => Sim.GetSingleton<DecisionRules>();

        /// <summary>From how far an enemy of the field can be shot, between the two middles (<see cref="LongestShot"/>, which finds no enemy's body in the emptied zones).</summary>
        public float ShotReach => new LongestShot(_content, Sim.GetSingleton<CombatRules>()).ReachIn(_contentIndex) + Zones.Max(zone => BodyRadiusOf(zone.Enemy));

        /// <summary>Of an enemy, edge to edge.</summary>
        public float AggroRangeOf(string enemy) => _content.Value.Enemies[_content.Value.FindEnemy(new ContentId(enemy))].AggroRange;

        /// <summary>Between two middles, for that much between the edges of a character and the enemy.</summary>
        public float BetweenMiddles(string enemy, float edgeDistance)
        {
            return edgeDistance + _content.Value.Classes[_content.Value.FindClass(new ContentId(Warrior))].BodyRadius + BodyRadiusOf(enemy);
        }

        /// <summary>What a character or an enemy at its ordinary speed walks in a second.</summary>
        public float TilesPerSecond => Sim.GetSingleton<MovementRules>().CalculateMoveSpeed(OrdinaryMoveSpeed);

        /// <summary>The ways movement plans for a rat's body, which is as wide as a character's; nobody may decide here.</summary>
        public List<FieldWay> Measure(IReadOnlyList<FieldPair> pairs)
        {
            while (_meter.Count < math.min(MeterSize, pairs.Count))
            {
                _meter.Add(Sim.SpawnEnemy(Rat, FieldKey, Middle(_aside)));
            }

            var ways = new List<FieldWay>();
            for (int first = 0; first < pairs.Count; first += MeterSize)
            {
                int count = math.min(MeterSize, pairs.Count - first);
                for (int i = 0; i < _meter.Count; i++)
                {
                    PutAnew(_meter[i], i < count ? pairs[first + i].From : _aside);
                    if (i < count)
                    {
                        Sim.OrderMove(_meter[i], Middle(pairs[first + i].To));
                    }
                }

                Sim.Tick();
                for (int i = 0; i < count; i++)
                {
                    ways.Add(ReadWay(_meter[i], pairs[first + i]));
                }
            }

            return ways;
        }

        /// <summary>One enemy after one character that stands, seen across or hit once from afar.</summary>
        public FieldChase ChaseByEnemy(FieldPair pair, string enemyKey, bool isShot, bool isSlowed = false)
        {
            var hero = CharacterAt(0, pair.To);
            Sim.EntityManager.SetHealth(hero, SturdyHp);
            var enemy = Sim.SpawnEnemy(enemyKey, FieldKey, Middle(pair.From));
            if (isSlowed)
            {
                Sim.AddModifier(enemy, StatType.MoveSpeed, -SlowedBy);
            }

            if (isShot)
            {
                Sim.RequestDamage(enemy, 1, source: hero);
            }

            var chase = new FieldChase(pair, $"{(isSlowed ? "slowed " : "")}{enemyKey} {(isShot ? "shot" : "that sees it")}");
            Watch(chase, enemy, () => Sim.EntityManager.HealthInHundredths(hero) < PointReads.Hundredths(SturdyHp));
            Remove(enemy);
            return chase;
        }

        /// <summary>One character on autobattle after one rat that stands.</summary>
        public FieldChase ChaseByCharacter(FieldPair pair, float searchDistance)
        {
            var hero = CharacterAt(0, pair.From);
            Sim.EntityManager.SetComponentData(hero, new SearchRadius { Value = searchDistance });
            var rat = Sim.SpawnEnemy(Rat, FieldKey, Middle(pair.To));
            var chase = new FieldChase(pair, $"character that looks {searchDistance:F0} far");
            Watch(chase, hero, () => Sim.EntityManager.HealthInHundredths(rat) < PointReads.Hundredths(SturdyHp));
            Remove(rat);
            return chase;
        }

        /// <summary>
        /// Enemies that were hit once, each from its cell after the character on the last one, held by nothing but the memory once all are on
        /// their way; empty when one of them isn't on a long way then. Give the world room enough that nobody gives up.
        /// </summary>
        public List<FieldFollower> FollowByEnemies(string enemyKey, IReadOnlyList<int2> starts, int2 target)
        {
            var hero = CharacterAt(0, target);
            var enemies = starts.Select(cell => Sim.SpawnEnemy(enemyKey, FieldKey, Middle(cell))).ToArray();
            foreach (var enemy in enemies)
            {
                Sim.RequestDamage(enemy, 1, source: hero);
            }

            Sim.Tick(SetOutTicks);
            foreach (var enemy in enemies)
            {
                Sim.EntityManager.SetComponentData(enemy, default(LastAttacker));
            }

            var followers = Follow(enemies, starts, hero, target, AggroRangeOf(enemyKey));
            Remove(enemies);
            return followers;
        }

        /// <summary>The same with characters, each a group of its own, after a rat: once on their way they look only as far as one can at least.</summary>
        public List<FieldFollower> FollowByCharacters(IReadOnlyList<int2> starts, int2 target)
        {
            var rat = Sim.SpawnEnemy(Rat, FieldKey, Middle(target));
            var heroes = starts.Select((cell, i) => CharacterAt(i, cell)).ToArray();
            SetSearchDistance(heroes, Rules.MaxSearchRadius);
            Sim.Tick(SetOutTicks);
            SetSearchDistance(heroes, Rules.MinSearchRadius);
            var followers = Follow(heroes, starts, rat, target, Rules.MinSearchRadius);
            foreach (var hero in heroes)
            {
                PutAnew(hero, _aside);
            }

            Remove(rat);
            return followers;
        }

        public void Dispose() => Sim.Dispose();

        private List<FieldFollower> Follow(Entity[] walkers, IReadOnlyList<int2> starts, Entity target, int2 targetCell, float sight)
        {
            float room = 1f + Rules.ChaseRoomPercent / 100f;
            var walks = walkers.Select(walker => Sim.EntityManager.GetComponentData<ChasedTarget>(walker).WalkLeft).ToArray();
            if (walks.Any(walk => walk <= 0f) || walkers.Any(walker => EdgeDistance(walker, target) <= sight))
            {
                return new List<FieldFollower>();
            }

            var followers = walks.Select((walk, i) => new FieldFollower { Pair = new FieldPair(starts[i], targetCell), Way = walk / room }).ToList();
            var blocked = new int[walkers.Length];
            for (int tick = 0; tick < LongestFollow && followers.Any(follower => !follower.HasSeenAgain); tick++)
            {
                Sim.Tick();
                for (int i = 0; i < walkers.Length; i++)
                {
                    if (followers[i].HasSeenAgain)
                    {
                        continue;
                    }

                    blocked[i] = IsBlocked(walkers[i]) ? blocked[i] + 1 : 0;
                    followers[i].LongestBlocked = math.max(followers[i].LongestBlocked, blocked[i]);
                    followers[i].Counted = walks[i] - Sim.EntityManager.GetComponentData<ChasedTarget>(walkers[i]).WalkLeft;
                    followers[i].HasSeenAgain = EdgeDistance(walkers[i], target) <= sight;
                    followers[i].Ahead = default(PathLength).From(Sim.LocalPosition(walkers[i]) + Origin, Sim.EntityManager.GetBuffer<PathWaypoint>(walkers[i], true));
                }
            }

            return followers;
        }

        private float BodyRadiusOf(string enemy) => _content.Value.Enemies[_content.Value.FindEnemy(new ContentId(enemy))].BodyRadius;

        private float2 Origin => Sim.ToWorld(FieldKey, float2.zero);

        private bool IsBlocked(Entity walker)
        {
            float speed = Sim.GetSingleton<MovementRules>().CalculateMoveSpeed(Sim.EntityManager.GetComponentData<FinalStats>(walker).Value.MoveSpeed);
            return !Sim.EntityManager.GetComponentData<PathState>(walker).IsHeld
                && math.length(Sim.EntityManager.GetComponentData<PhysicsVelocity>(walker).Linear.xy) < speed * Rules.BlockedStepPercent / 100f;
        }

        /// <summary>Ticks until the blow landed, or the walker has no more target, or far longer than the way takes.</summary>
        private void Watch(FieldChase chase, Entity walker, Func<bool> hasArrived)
        {
            // Several times the ticks of the longest chase: whoever is still under way then never arrives.
            const int longest = 3000;
            // One without a target for so long has given up; it takes a tick or two to find it at first.
            const int patience = 10;
            var memory = new MemoryFollowers();
            memory.Look(Sim, isCounted: false);
            int idle = 0;
            bool wasAfterIt = false;
            for (int tick = 0; tick < longest && idle < patience && !chase.HasArrived; tick++)
            {
                Sim.Tick();
                memory.Look(Sim, isCounted: true);
                var path = Sim.EntityManager.GetComponentData<PathState>(walker);
                bool isWalking = Sim.EntityManager.IsComponentEnabled<MoveIntent>(walker);
                bool isAfterIt = Sim.EntityManager.HasComponent<EnemyTarget>(walker)
                    ? Sim.EntityManager.GetComponentData<EnemyTarget>(walker).Value != Entity.Null
                    : isWalking || Sim.EntityManager.IsComponentEnabled<Swing>(walker);
                if (chase.Way == 0f && isAfterIt && isWalking && Sim.EntityManager.GetBuffer<PathWaypoint>(walker, true).Length > 0)
                {
                    chase.Way = ReadWay(walker, chase.Pair).Length;
                    chase.RememberedDetourPercent = DetourAhead(walker);
                }

                chase.SetOuts += isAfterIt && !wasAfterIt ? 1 : 0;
                wasAfterIt = isAfterIt;
                idle = isAfterIt ? 0 : idle + 1;
                chase.Ticks++;
                chase.MemoryTicks += memory.IsFollowing(walker) ? 1 : 0;
                chase.MostWalkLeft = math.max(chase.MostWalkLeft, Sim.EntityManager.GetComponentData<ChasedTarget>(walker).WalkLeft);
                chase.WasPartial |= path.IsPartial;
                chase.HasArrived = hasArrived();
            }

            var chased = Sim.EntityManager.GetComponentData<ChasedTarget>(walker);
            chase.End = $"it ended at {Sim.LocalPosition(walker)} {(idle > 0 ? "without a target" : "still after it")}, walk left {chased.WalkLeft:F1}, path failed {Sim.EntityManager.GetComponentData<PathState>(walker).PathFailed}";
        }

        /// <summary>How much longer than the straight line the way ahead is where the walker stands, as the memory asks it in the next tick.</summary>
        private float DetourAhead(Entity walker)
        {
            var waypoints = Sim.EntityManager.GetBuffer<PathWaypoint>(walker, true);
            var position = Sim.LocalPosition(walker) + Origin;
            return (default(PathLength).From(position, waypoints) / math.distance(position, waypoints[waypoints.Length - 1].Position) - 1f) * 100f;
        }

        /// <summary>The path planned in the last tick, which began on the pair's first cell.</summary>
        private FieldWay ReadWay(Entity walker, FieldPair pair)
        {
            var path = Sim.EntityManager.GetComponentData<PathState>(walker);
            var points = new List<float2> { Middle(pair.From) };
            foreach (var waypoint in Sim.EntityManager.GetBuffer<PathWaypoint>(walker, true))
            {
                points.Add(waypoint.Position - Origin);
            }

            return new FieldWay(pair, points.ToArray(), !path.PathFailed && !path.IsPartial && points.Count > 1);
        }

        /// <summary>The character of this number, in the field on this cell as if it had just come; hired at its first use.</summary>
        public Entity CharacterAt(int index, int2 cell)
        {
            while (_characters.Count <= index)
            {
                Sim.ActiveCharacterLimit = _characters.Count + 1;
                var hired = Sim.Hire($"hero{_characters.Count}", Warrior);
                Assert.That(hired, Is.Not.EqualTo(Entity.Null), "precondition: hired");
                Sim.SendGroup(Sim.CreateGroup(hired), FieldKey);
                _characters.Add(hired);
            }

            PutAnew(_characters[index], cell);
            Sim.EntityManager.SetComponentData(_characters[index], default(DroppedTarget));
            return _characters[index];
        }

        /// <summary>On its cell, on no way, after nobody and with every skill ready.</summary>
        private void PutAnew(Entity unit, int2 cell)
        {
            Sim.Teleport(unit, Middle(cell));
            Sim.EntityManager.SetComponentData(unit, default(PhysicsVelocity));
            Sim.EntityManager.SetComponentData(unit, default(ChasedTarget));
            Sim.EntityManager.SetComponentData(unit, default(ChosenStand));
            Sim.EntityManager.SetComponentData(unit, default(PathState));
            Sim.EntityManager.GetBuffer<PathWaypoint>(unit).Clear();
            Sim.EntityManager.GetBuffer<SkillCooldown>(unit).Clear();
            Sim.EntityManager.SetComponentEnabled<MoveIntent>(unit, false);
            Sim.EntityManager.SetComponentEnabled<ActionIntent>(unit, false);
            Sim.EntityManager.SetComponentEnabled<Swing>(unit, false);
        }

        private void SetSearchDistance(Entity[] characters, float distance)
        {
            foreach (var character in characters)
            {
                Sim.EntityManager.SetComponentData(character, new SearchRadius { Value = distance });
            }
        }

        /// <summary>Gone, and its arrows too, which would hit the next one's target.</summary>
        public void Remove(params Entity[] enemies)
        {
            foreach (var enemy in enemies)
            {
                Sim.EntityManager.DestroyEntity(enemy);
            }

            while (Sim.CountEntitiesWith<Projectile>() > 0)
            {
                Sim.Tick();
            }
        }

        private float EdgeDistance(Entity a, Entity b)
        {
            return math.distance(Sim.LocalPosition(a), Sim.LocalPosition(b)) - Sim.EntityManager.GetComponentData<BodyRadius>(a).Value - Sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
        }

        private float2 Middle(int2 cell) => (float2)cell + 0.5f;
    }
}
