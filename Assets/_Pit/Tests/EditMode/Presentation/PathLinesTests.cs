using System;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Follow;
using Pit.Presentation.Roster;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    public sealed class PathLinesTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        // The field of the test content is open from its entry along the bottom row.
        private static readonly float2 HeroGoal = new float2(15.5f, 1.5f);
        private static readonly float2 MemberGoal = new float2(15.5f, 4.5f);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Selection _selection = null!;
        private GameSettings _settings = null!;
        private PathLines _lines = null!;
        private Entity _hero;
        private Entity _member;
        private Entity _group;
        private float _now = 100f;
        // When the last frame drew the views.
        private float _drawnAt;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _selection = new Selection(_sim.World, _frame.Watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            _settings = TestSettings.Make();
            _lines = new PathLines(_sim.World, _frame.Watched, _frame.Units, _selection, _settings, _frame.Projection, _rig.Scene, _rig.Config, _rig.Destroyer);
            _hero = _sim.Hire("hero", "warrior");
            _member = _sim.Hire("member", "warrior");
            _group = _sim.CreateGroup(_hero, _member);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _lines?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
        }

        [Test]
        public void Selected_DrawsOnlySelected_All_EveryLivingInLocation_Off_None()
        {
            WalkBoth();

            Draw(1f);
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            Assert.That(_lines.Count, Is.EqualTo(1), "Selected: one line");
            Assert.That(_lines.TryGet(_hero, out var heroLine) && heroLine.VertexCount > 0, Is.True, "the hero's");

            _settings.Paths = PathDisplay.All;
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(2), "All: both walkers");
            Assert.That(_lines.TryGet(_member, out var memberLine) && memberLine.VertexCount > 0, Is.True, "the member's too");

            _settings.Paths = PathDisplay.Off;
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(0), "Off: none");
            Assert.That(ShownRenderers(), Is.Empty, "nothing left on screen");
        }

        [Test]
        public void DeadOneSelected_NoLine_OthersStayWithAll()
        {
            WalkBoth();
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            Draw(1f);
            Assert.That(_selection.TrySelect(_hero), Is.True, "precondition");

            Draw(1f);
            Assert.That(_lines.Count, Is.Zero, "Selected: it walks nowhere");

            _settings.Paths = PathDisplay.All;
            Draw(1f);
            Assert.That((_lines.Count, _lines.TryGet(_member, out _)), Is.EqualTo((1, true)));
        }

        [Test]
        public void HubView_NoLines()
        {
            _settings.Paths = PathDisplay.All;
            WalkBoth();
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(2), "precondition: drawn in the field");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(1f);

            Assert.That(_frame.Watched.IsLocation, Is.False, "precondition: the hub view");
            Assert.That(_lines.Count, Is.EqualTo(0));
            Assert.That(ShownRenderers(), Is.Empty);
        }

        [Test]
        public void Standing_NoLine()
        {
            _settings.Paths = PathDisplay.All;
            _sim.Tick();
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(0), "nobody walks");

            _sim.OrderMove(_hero, _sim.LocalPosition(_hero) + new float2(1f, 0f));
            for (int i = 0; i < 30 && _sim.EntityManager.IsComponentEnabled<MoveIntent>(_hero); i++)
            {
                _sim.Tick();
            }

            Assert.That(_sim.EntityManager.IsComponentEnabled<MoveIntent>(_hero), Is.False, "precondition: the hero arrived");
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(0), "the hero arrived");
            Assert.That(ShownRenderers(), Is.Empty);
        }

        [Test]
        public void Standing_OnlyGoalWithinReach_NoLine()
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.Tick();
            float reach = _sim.GetSingleton<MovementRules>().WaypointReachDistance;
            var waypoints = _sim.EntityManager.GetBuffer<PathWaypoint>(_hero);
            waypoints.Clear();
            var position = _sim.LocalPosition(_hero) + _sim.ToWorld("field", float2.zero);
            waypoints.Add(new PathWaypoint { Position = position + new float2(reach * 0.5f, 0f) });

            Draw(1f);

            Assert.That(_lines.Count, Is.EqualTo(0));
        }

        /// <summary>
        /// A character held by a stun, a push or a swing keeps its path for after it, but one whose order ended meanwhile (its
        /// decision disables the MoveIntent) goes nowhere: no line and no ring to where it was going.
        /// </summary>
        [Test]
        public void Held_OrderEnded_NoLineNoRing([Values(typeof(Stunned), typeof(Push), typeof(Swing))] Type hold)
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.Tick(2);
            if (hold == typeof(Push))
            {
                _sim.EntityManager.SetComponentData(_hero, new Push { EndTick = _sim.CurrentTick + 10 });
                _sim.EntityManager.SetComponentEnabled<Push>(_hero, true);
            }
            else if (hold == typeof(Swing))
            {
                _sim.EntityManager.SetComponentData(_hero, new Swing { StartTick = _sim.CurrentTick, ImpactTick = _sim.CurrentTick + 100 });
                _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            }
            else
            {
                _sim.EntityManager.SetComponentEnabled<Stunned>(_hero, true);
            }

            _sim.Tick();
            Draw(1f);
            Assert.That(_lines.TryGet(_hero, out var line) && line.Ring.enabled, Is.True, "held, its order goes on: it will walk there");

            _sim.EntityManager.SetComponentEnabled<MoveIntent>(_hero, false);
            _sim.Tick();
            Draw(1f);

            Assert.That(_sim.EntityManager.GetBuffer<PathWaypoint>(_hero).Length, Is.GreaterThan(0), "precondition: still held, its path kept");
            Assert.That(_lines.Count, Is.EqualTo(0));
            Assert.That(ShownRenderers(), Is.Empty);
        }

        /// <summary>
        /// What the lines rely on: after a tick only a unit held from its way (PathState.IsHeld) has a path with its MoveIntent
        /// disabled, so a walking one never loses its line. A fight on autobattle, then a manual order.
        /// </summary>
        [Test]
        public void MoveIntent_EnabledOnEveryUnitWithAPath_UnlessHeld()
        {
            using var sim = new SimTestWorld();
            var members = Enumerable.Range(0, 3).Select(i => sim.Hire($"walker{i}", "warrior")).ToArray();
            var group = sim.CreateGroup(members);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            using var units = sim.EntityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<PathWaypoint>(), ComponentType.ReadOnly<PathState>() },
                Present = new[] { ComponentType.ReadOnly<MoveIntent>() },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            int walks = 0;
            bool hasOrderedPath = false;
            for (int tick = 0; tick < 600; tick++)
            {
                if (tick == 300)
                {
                    sim.SetControlMode(members[0], ControlMode.Manual);
                    sim.OrderManualMove(members[0], HeroGoal);
                }

                sim.Tick();
                using var entities = units.ToEntityArray(Allocator.Temp);
                foreach (var unit in entities)
                {
                    if (sim.EntityManager.GetBuffer<PathWaypoint>(unit, true).Length == 0)
                    {
                        continue;
                    }

                    walks++;
                    bool isHeld = sim.EntityManager.GetComponentData<PathState>(unit).IsHeld;
                    Assert.That(isHeld || sim.EntityManager.IsComponentEnabled<MoveIntent>(unit), Is.True, $"tick {tick}, {unit}");
                    hasOrderedPath |= tick >= 300 && unit == members[0] && !isHeld;
                }
            }

            Assert.That(walks, Is.GreaterThan(100), "precondition: units walked");
            Assert.That(hasOrderedPath, Is.True, "precondition: the ordered one walked too");
        }

        /// <summary>
        /// Ordered elsewhere while a cast holds it on its way, a character still has the path to the old place: that isn't where it
        /// goes, so no line shows until it sets out for the new one. The old order's line stays while it is the order.
        /// </summary>
        [Test]
        public void Held_OrderedElsewhere_NoLineToTheOldPlace()
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.Tick(3);
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("battle_cry"), Level = 1, StartTick = _sim.CurrentTick, ImpactTick = _sim.CurrentTick + 5 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            _sim.Tick();
            Draw(1f);
            Assert.That(_lines.Count, Is.EqualTo(1), "precondition: the way it was on");

            var goal = _sim.LocalPosition(_hero) + new float2(0f, 4f);
            _sim.OrderMove(_hero, goal);
            _sim.Tick();
            Draw(1f);
            Assert.That(_lines.Count, Is.Zero);

            _sim.Tick(5);
            Draw(1f);
            Assert.That(_lines.TryGet(_hero, out var line), Is.True, "it walks there");
            Assert.That(math.distance(line!.Goal, _sim.ToWorld("field", goal)), Is.LessThan(0.01f));
        }

        [Test]
        public void Dashes_StayPut_WhileUnitWalks()
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.Tick(2);
            Assert.That(_sim.EntityManager.GetBuffer<PathWaypoint>(_hero).Length, Is.EqualTo(1), "precondition: a straight walk");
            Draw(1f);
            var before = Vertices(_hero);

            _sim.Tick(5);
            Draw(0.5f);
            var after = Vertices(_hero);

            Assert.That(after.Length, Is.LessThan(before.Length), "the line got shorter");
            // Every quad but the last one (the dash nearest the feet, which the feet clip) is where it was.
            int kept = after.Length - 8;
            Assert.That(kept, Is.GreaterThan(0), "precondition: dashes to compare");
            Assert.That(after.Take(kept), Is.EqualTo(before.Take(kept)), "the dashes stand still");
        }

        [Test]
        public void GoalRing_AtLastWaypoint_NoneOnPartialLeg_SelectedColorOnlyInAll()
        {
            WalkBoth();
            Draw(1f);
            Assert.That(_lines.TryGet(_hero, out var hero), Is.True);
            Assert.That(hero!.Ring.enabled, Is.True, "a ring at the walk's end");
            var goal = (Vector2)_frame.Projection.ToView(HeroGoal);
            Assert.That(Vector2.Distance(hero.Ring.transform.localPosition, goal), Is.LessThan(1f / 64f), "on the goal");
            Assert.That(hero.Ring.color, Is.EqualTo(_rig.Config.PathColor), "Selected: the line's own color");
            Assert.That(LastColor(hero), Is.EqualTo((Color32)_rig.Config.PathColor), "the dashes too");
            Assert.That(hero.Ring.sortingLayerName, Is.EqualTo(_rig.Config.GroundLayer));
            Assert.That(hero.Ring.sortingOrder, Is.EqualTo(_rig.Config.PathOrder));
            Assert.That(hero.Renderer.sortingOrder, Is.EqualTo(_rig.Config.PathOrder));
            Assert.That(hero.Renderer.sharedMaterial, Is.SameAs(_rig.Config.MarkLineMaterial), "seen in tall grass");
            Assert.That(hero.Ring.sharedMaterial, Is.SameAs(_rig.Config.MarkMaterial), "the ring too");

            _settings.Paths = PathDisplay.All;
            Draw(1f);
            Assert.That(_lines.TryGet(_member, out var member), Is.True);
            Assert.That(hero.Ring.color, Is.EqualTo(_rig.Config.PathSelectedColor), "All: the selected one stands out");
            Assert.That(LastColor(hero), Is.EqualTo((Color32)_rig.Config.PathSelectedColor));
            Assert.That(member!.Ring.color, Is.EqualTo(_rig.Config.PathColor), "the others don't");

            _sim.SetSearchBudget(5);
            _sim.OrderMove(_member, new float2(18.5f, 18.5f));
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetComponentData<PathState>(_member).IsPartial, Is.True, "precondition: a partial leg");
            Draw(1f);
            Assert.That(_lines.TryGet(_member, out member) && member.VertexCount > 0, Is.True, "the leg is drawn");
            Assert.That(member!.Ring.enabled, Is.False, "without a ring at the leg's end");
        }

        [Test]
        public void GoalRing_NoneWhileChasing()
        {
            _sim.OrderMove(_hero, _sim.LocalPosition(_member) + new float2(8f, 0f), stopDistance: 1f);
            _sim.Tick();
            Draw(1f);

            Assert.That(_lines.TryGet(_hero, out var hero) && hero.VertexCount > 0, Is.True, "the chase is drawn");
            Assert.That(hero!.Ring.enabled, Is.False);
        }

        [Test]
        public void OtherLocation_NoLines()
        {
            _settings.Paths = PathDisplay.All;
            var stranger = _sim.Hire("stranger", "warrior");
            var strangers = _sim.CreateGroup(stranger);
            _sim.SendGroup(strangers, "cellar");
            _sim.OrderMove(stranger, new float2(8.5f, 1.5f));
            _sim.Tick();
            Assert.That(_sim.EntityManager.GetBuffer<PathWaypoint>(stranger).Length, Is.GreaterThan(0), "precondition: the stranger walks");

            Draw(1f);

            Assert.That(_lines.TryGet(stranger, out _), Is.False);
            Assert.That(_lines.Count, Is.EqualTo(0));
        }

        [Test]
        public void Rebuilt_OnlyWhenFeetOrWaypointsChanged()
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.Tick();
            Draw(0.5f);
            int rebuilds = _lines.Rebuilds;

            Redraw();
            Redraw();
            Assert.That(_lines.Rebuilds, Is.EqualTo(rebuilds), "same feet, same path: kept");

            _sim.Tick();
            Draw(0.5f);
            Assert.That(_lines.Rebuilds, Is.EqualTo(rebuilds + 1), "the feet moved");

            // The goal moves less than a pixel's worth of feet: only the waypoints changed.
            var waypoints = _sim.EntityManager.GetBuffer<PathWaypoint>(_hero);
            waypoints[waypoints.Length - 1] = new PathWaypoint { Position = waypoints[waypoints.Length - 1].Position + new float2(0f, 1f) };
            Redraw();
            Assert.That(_lines.Rebuilds, Is.EqualTo(rebuilds + 2), "the goal moved");
        }

        [Test]
        public void Repath_SameCountAndGoal_Rebuilt()
        {
            GiveTurningPath(searchTick: 1, firstWaypoint: new float2(9.5f, 1.5f));
            _sim.Tick();
            Draw(1f);
            var before = Vertices(_hero);
            int rebuilds = _lines.Rebuilds;

            // A new search: the same count and goal, another way there.
            SetPath(searchTick: 2, firstWaypoint: new float2(5.5f, 4.5f));
            Redraw();

            Assert.That(_lines.Rebuilds, Is.EqualTo(rebuilds + 1), "rebuilt");
            Assert.That(Vertices(_hero), Is.Not.EqualTo(before), "along the new way");
        }

        [Test]
        public void FeetMoved_LaysOnlyTheirSegment_AsAWholeBuildWould()
        {
            GiveTurningPath(searchTick: 1, firstWaypoint: new float2(9.5f, 1.5f));
            _sim.Tick();
            Draw(1f);
            int fullRebuilds = _lines.FullRebuilds;
            int rebuilds = _lines.Rebuilds;

            _sim.Teleport(_hero, new float2(3.5f, 1.5f));
            _sim.Tick();
            Draw(1f);
            var tail = Vertices(_hero);
            Assert.That(_lines.Rebuilds, Is.EqualTo(rebuilds + 1), "precondition: the feet moved");
            Assert.That(_lines.FullRebuilds, Is.EqualTo(fullRebuilds), "only the segment from the feet was laid");

            // The same path from a new search: laid whole at the same feet.
            var state = _sim.EntityManager.GetComponentData<PathState>(_hero);
            state.SearchTick = 2;
            _sim.EntityManager.SetComponentData(_hero, state);
            Redraw();
            Assert.That(_lines.FullRebuilds, Is.EqualTo(fullRebuilds + 1), "precondition: laid whole");
            Assert.That(Vertices(_hero), Is.EqualTo(tail), "the same dashes");
        }

        [Test]
        public void PathLines_Steady_NoAllocation()
        {
            _settings.Paths = PathDisplay.All;
            WalkBoth();
            // Warm up: the pool and the arrays grow to the most they need.
            Draw(0.2f);
            Draw(0.6f);

            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                _now += 1f;
                _frame.Observe(_now);
                _frame.Sync(_now + 0.5f * TickSeconds);
                _selection.Sync();
                int rebuilds = _lines.Rebuilds;
                Assert.That(() => _lines.Sync(), Is.Not.AllocatingGCMemory(), "a frame that rebuilds");
                Assert.That(_lines.Rebuilds, Is.GreaterThan(rebuilds), "precondition: it rebuilt");
                Assert.That(() => _lines.Sync(), Is.Not.AllocatingGCMemory(), "a frame that keeps");
            }

            Assert.That(_lines.Count, Is.EqualTo(2));
        }

        private void WalkBoth()
        {
            _sim.OrderMove(_hero, HeroGoal);
            _sim.OrderMove(_member, MemberGoal);
            _sim.Tick();
        }

        /// <summary>A frame of a new observation, the views drawn at <paramref name="alpha"/> of the tick.</summary>
        private void Draw(float alpha)
        {
            _now += 1f;
            _frame.Observe(_now);
            _drawnAt = _now + alpha * TickSeconds;
            _frame.Sync(_drawnAt);
            _selection.Sync();
            _lines.Sync();
        }

        /// <summary>Another frame drawn at the last one's time: nothing moved.</summary>
        private void Redraw()
        {
            _frame.Observe(_now);
            _frame.Sync(_drawnAt);
            _selection.Sync();
            _lines.Sync();
        }

        private Vector3[] Vertices(Entity character)
        {
            Assert.That(_lines.TryGet(character, out var line), Is.True, "a line is drawn");
            return line!.Mesh.vertices.Take(line.VertexCount).ToArray();
        }

        /// <summary>The color of the last drawn vertex, the dash nearest the feet (the mesh's buffers hold spare room).</summary>
        private Color32 LastColor(PathLine line)
        {
            return line.Mesh.colors32[line.VertexCount - 1];
        }

        /// <summary>
        /// Stops the simulation's movement and gives the hero, on a move, a path of three waypoints with a turn, from a search of
        /// <paramref name="searchTick"/>, so the test moves the hero and rewrites the path itself.
        /// </summary>
        private void GiveTurningPath(uint searchTick, float2 firstWaypoint)
        {
            _sim.DisableSystem<UnitMovementSystem>();
            _sim.Teleport(_hero, new float2(1.5f, 1.5f));
            _sim.OrderMove(_hero, new float2(14.5f, 6.5f));
            SetPath(searchTick, firstWaypoint);
        }

        private void SetPath(uint searchTick, float2 firstWaypoint)
        {
            var origin = _sim.ToWorld("field", float2.zero);
            var waypoints = _sim.EntityManager.GetBuffer<PathWaypoint>(_hero);
            waypoints.Clear();
            waypoints.Add(new PathWaypoint { Position = origin + firstWaypoint });
            waypoints.Add(new PathWaypoint { Position = origin + new float2(9.5f, 6.5f) });
            waypoints.Add(new PathWaypoint { Position = origin + new float2(14.5f, 6.5f) });
            var state = _sim.EntityManager.GetComponentData<PathState>(_hero);
            state.SearchTick = searchTick;
            _sim.EntityManager.SetComponentData(_hero, state);
        }

        private Renderer[] ShownRenderers()
        {
            return _rig.Scene.ViewRoot.GetComponentsInChildren<Renderer>()
                .Where(renderer => renderer is MeshRenderer || renderer.name == "Ring")
                .ToArray();
        }
    }
}
