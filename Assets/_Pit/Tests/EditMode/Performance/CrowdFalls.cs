using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The deaths of a <see cref="CrowdRun"/> whose fighters raise each other: every one has the resurrection and its scroll on
    /// the bar, and a member of a group dies whenever fewer bodies lie there than the group keeps. In the near locations it dies
    /// where it stands, among the fight; in the far ones (every second) the rats keep to the last corridor, out of everyone's
    /// sight, and a member dies behind the first wall, 6 to 11 tiles from its leader, so the raisers walk. Counts tick by tick
    /// what came of it, near and far apart.
    /// </summary>
    public sealed class CrowdFalls
    {
        /// <summary>The two uses' cooldowns, instead of the shipped minute.</summary>
        private const int ResurrectionCooldownTicks = 40;
        private const int ScrollCooldownTicks = 20;
        /// <summary>More than a fighter reads in a whole run.</summary>
        private const int Scrolls = 60;
        /// <summary>The game's default search distance (tiles), nearer than the far rats.</summary>
        private const float FarSearchRadius = 12f;
        private const int FarRatRow = 25;
        private const int FarRatsPerRow = 13;
        /// <summary>CrowdedContent's first wall row, and the middles of the corridors before and behind it.</summary>
        private const float FirstWall = 6f;
        private const float FirstCorridor = 3f;
        private const float SecondCorridor = 9f;
        private const float NearestFall = 7.5f;
        private const float FarthestFall = 10f;
        /// <summary>More than any fighter's health.</summary>
        private const int DeadlyDamage = 10_000_000;

        private readonly int _bodiesPerGroup;
        private readonly bool _isLooped;
        private readonly List<FallingGroup> _groups = new List<FallingGroup>();
        private readonly ContentId _resurrection = new ContentId(ReviveContent.Resurrection);

        /// <param name="bodiesPerGroup">How many bodies a group keeps lying, at most a quarter of its members (rounded down).</param>
        /// <param name="isLooped">False: the slots that raise are filled but not looped, so the dead stay dead.</param>
        public CrowdFalls(int bodiesPerGroup, bool isLooped)
        {
            _bodiesPerGroup = bodiesPerGroup;
            _isLooped = isLooped;
        }

        /// <summary>The members that began to rise in each tick, in the near locations.</summary>
        public List<int> NearRises { get; } = new List<int>();

        public List<int> FarRises { get; } = new List<int>();

        /// <summary>The bodies that lay after each tick, those already getting up left out.</summary>
        public List<int> Lying { get; } = new List<int>();

        /// <summary>The groups with a lying body after each tick.</summary>
        public List<int> GroupsWithBodies { get; } = new List<int>();

        /// <summary>The members with the skill ready and a body in range, when every such body is being raised by another.</summary>
        public List<int> Waiting { get; } = new List<int>();

        /// <summary>The members on their way to a lying body, in the near locations.</summary>
        public List<int> NearWalkers { get; } = new List<int>();

        public List<int> FarWalkers { get; } = new List<int>();

        /// <summary>The heals that landed in each tick, regeneration left out.</summary>
        public List<int> Heals { get; } = new List<int>();

        /// <summary>The fewest living members any group had after any counted tick.</summary>
        public int FewestLiving { get; private set; } = int.MaxValue;

        /// <summary>Whether a location's rats keep away and its members die behind the wall.</summary>
        public bool IsFar(int location) => location % 2 == 1;

        /// <summary>The skill, the wand and the scroll with the test's cooldowns, and the far locations' rats out of the way.</summary>
        public void AddContent(ContentDefinitions content, int locationCount)
        {
            new ReviveContent().Add(content);
            content.Skills.Find(skill => skill.Key == ReviveContent.Resurrection).CooldownTicks = ResurrectionCooldownTicks;
            content.Skills.Find(skill => skill.Key == ReviveContent.ReadScroll).CooldownTicks = ScrollCooldownTicks;
            for (int l = 0; l < locationCount; l++)
            {
                if (!IsFar(l))
                {
                    continue;
                }

                var zones = content.Locations.Find(location => location.Key == $"crowd{l}").SpawnZones;
                for (int zone = 0; zone < zones.Count; zone++)
                {
                    zones[zone].Cells = new List<int2> { new int2(2 + 2 * (zone % FarRatsPerRow), FarRatRow + 2 * (zone / FarRatsPerRow)) };
                }
            }
        }

        /// <summary>Puts both ways of raising into two slots from this one on, the skill first, with scrolls for a whole run.</summary>
        public void PutOnBar(SimTestWorld sim, Entity fighter, int slot)
        {
            sim.SetKnownLevel(fighter, ReviveContent.Resurrection, 1);
            sim.PutOnBar(fighter, slot, ReviveContent.Resurrection, isLooped: _isLooped);
            sim.Give(fighter, ReviveContent.Scroll, Scrolls);
            sim.PutOnBar(fighter, slot + 1, itemKey: ReviveContent.Scroll, isLooped: _isLooped);
        }

        /// <summary>From now on this group's members die by schedule.</summary>
        public void Follow(SimTestWorld sim, Entity[] members, int location)
        {
            _groups.Add(new FallingGroup(members, IsFar(location), math.min(_bodiesPerGroup, members.Length / 4)));
            if (!IsFar(location))
            {
                return;
            }

            foreach (var member in members)
            {
                sim.EntityManager.SetComponentData(member, new SearchRadius { Value = FarSearchRadius });
            }
        }

        /// <summary>
        /// Before a tick: in every group that has fewer bodies lying than it keeps, one member dies in that tick, in the
        /// members' order; never more than half of a group is dead.
        /// </summary>
        public void Kill(SimTestWorld sim)
        {
            foreach (var group in _groups)
            {
                var living = group.Members.Where(member => IsLiving(sim, member)).ToArray();
                if (living.Length <= group.Members.Length / 2 || LyingBodies(sim, group).Count >= group.Bodies)
                {
                    continue;
                }

                var victim = group.NextOf(living);
                if (group.IsFar)
                {
                    sim.Teleport(victim, BehindFirstWall(sim.LocalPosition(living.First(member => member != victim)), group.Falls));
                }

                sim.RequestDamage(victim, DeadlyDamage);
            }
        }

        /// <summary>Call it after every counted tick.</summary>
        public void Look(SimTestWorld sim)
        {
            var risen = Events<RiseEvent>(sim).Select(rise => rise.Character).ToHashSet();
            int nearRises = 0, farRises = 0, lying = 0, withBodies = 0, waiting = 0, nearWalkers = 0, farWalkers = 0;
            foreach (var group in _groups)
            {
                int rises = group.Members.Count(risen.Contains);
                var living = group.Members.Where(member => IsLiving(sim, member)).ToArray();
                var bodies = LyingBodies(sim, group);
                int walkers = living.Count(member => IsWalkingToBody(sim, member, bodies));
                FewestLiving = math.min(FewestLiving, living.Length);
                lying += bodies.Count;
                withBodies += bodies.Count > 0 ? 1 : 0;
                waiting += CountWaiting(sim, living, bodies);
                nearRises += group.IsFar ? 0 : rises;
                farRises += group.IsFar ? rises : 0;
                nearWalkers += group.IsFar ? 0 : walkers;
                farWalkers += group.IsFar ? walkers : 0;
            }

            NearRises.Add(nearRises);
            FarRises.Add(farRises);
            Lying.Add(lying);
            GroupsWithBodies.Add(withBodies);
            Waiting.Add(waiting);
            NearWalkers.Add(nearWalkers);
            FarWalkers.Add(farWalkers);
            Heals.Add(Events<HealEvent>(sim).Count(heal => !heal.IsRegeneration));
        }

        public string Describe()
        {
            return $"{_groups.Count} groups, the fewest living in one {FewestLiving}; members that began to rise {NearRises.Sum()} near and {FarRises.Sum()} far; " +
                $"bodies lying {Lying.Average():F2} (most {Lying.Max()}), groups with one {GroupsWithBodies.Average():F2} (fewest {GroupsWithBodies.Min()}); " +
                $"raisers waiting because another raises {Waiting.Average():F2} (most {Waiting.Max()}); " +
                $"walking to a body {NearWalkers.Average():F2} near (most {NearWalkers.Max()}) and {FarWalkers.Average():F2} far (most {FarWalkers.Max()}); heals {Heals.Sum()}";
        }

        public string DescribeTick(int tick)
        {
            return $"{Lying[tick]} bodies, {Waiting[tick]} waiting, {NearWalkers[tick] + FarWalkers[tick]} walking, {NearRises[tick] + FarRises[tick]} began to rise";
        }

        /// <summary>
        /// A place in the other one of the first two corridors, 7.5 and 10 tiles from <paramref name="from"/> in turns, to its
        /// right and left in turns while the location has room there.
        /// </summary>
        private float2 BehindFirstWall(float2 from, int fall)
        {
            float row = from.y < FirstWall ? SecondCorridor : FirstCorridor;
            float distance = fall % 2 == 0 ? NearestFall : FarthestFall;
            float along = math.sqrt(math.max(0f, distance * distance - (row - from.y) * (row - from.y)));
            float right = from.x + along;
            float left = from.x - along;
            bool goesRight = left < 1.5f || (right < 27.5f && fall / 2 % 2 == 0);
            return new float2(goesRight ? right : left, row);
        }

        private bool IsLiving(SimTestWorld sim, Entity member)
        {
            return sim.EntityManager.HasComponent<LocalTransform>(member) && !sim.EntityManager.IsComponentEnabled<Dead>(member);
        }

        /// <summary>The group's bodies that lie and don't get up yet, each with its character and place.</summary>
        private List<(Entity Character, float2 Place)> LyingBodies(SimTestWorld sim, FallingGroup group)
        {
            var bodies = new List<(Entity, float2)>();
            foreach (var member in group.Members)
            {
                if (!sim.EntityManager.IsComponentEnabled<Fallen>(member))
                {
                    continue;
                }

                var body = sim.EntityManager.GetComponentData<Fallen>(member).Body;
                if (!sim.EntityManager.GetComponentData<FallenBody>(body).IsRising)
                {
                    bodies.Add((member, sim.EntityManager.GetComponentData<LocalTransform>(body).Position.xy));
                }
            }

            return bodies;
        }

        private bool IsWalkingToBody(SimTestWorld sim, Entity member, List<(Entity Character, float2 Place)> bodies)
        {
            if (!sim.EntityManager.IsComponentEnabled<MoveIntent>(member))
            {
                return false;
            }

            var goal = sim.EntityManager.GetComponentData<MoveIntent>(member).TargetPosition;
            return bodies.Any(body => body.Place.Equals(goal));
        }

        private int CountWaiting(SimTestWorld sim, Entity[] living, List<(Entity Character, float2 Place)> bodies)
        {
            var beingRaised = living.Where(member => IsCasting(sim, member)).Select(member => sim.EntityManager.GetComponentData<Swing>(member).Target).ToHashSet();
            int waiting = 0;
            foreach (var member in living)
            {
                if (sim.EntityManager.IsComponentEnabled<Swing>(member) || !IsReady(sim, member))
                {
                    continue;
                }

                var place = sim.EntityManager.GetComponentData<LocalTransform>(member).Position.xy;
                float radius = sim.EntityManager.GetComponentData<BodyRadius>(member).Value;
                var inRange = bodies.Where(body => math.distance(place, body.Place) - radius <= ReviveContent.Range).ToArray();
                waiting += inRange.Length > 0 && inRange.All(body => beingRaised.Contains(body.Character)) ? 1 : 0;
            }

            return waiting;
        }

        /// <summary>It swings with the resurrection; the scroll raises at once.</summary>
        private bool IsCasting(SimTestWorld sim, Entity member)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(member) && sim.EntityManager.GetComponentData<Swing>(member).SkillId == _resurrection;
        }

        private bool IsReady(SimTestWorld sim, Entity member)
        {
            return new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(member, true)).IsReady(_resurrection, sim.CurrentTick);
        }

        private T[] Events<T>(SimTestWorld sim) where T : unmanaged, IComponentData
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }

        private sealed class FallingGroup
        {
            private int _next;

            public FallingGroup(Entity[] members, bool isFar, int bodies)
            {
                Members = members;
                IsFar = isFar;
                Bodies = bodies;
            }

            public Entity[] Members { get; }

            public bool IsFar { get; }

            /// <summary>How many it keeps lying.</summary>
            public int Bodies { get; }

            /// <summary>How many members were sent to die so far.</summary>
            public int Falls { get; private set; }

            /// <summary>The first living member after the last one that died, in the members' order.</summary>
            public Entity NextOf(Entity[] living)
            {
                Falls++;
                while (Array.IndexOf(living, Members[_next % Members.Length]) < 0)
                {
                    _next++;
                }

                return Members[_next++ % Members.Length];
            }
        }
    }
}
