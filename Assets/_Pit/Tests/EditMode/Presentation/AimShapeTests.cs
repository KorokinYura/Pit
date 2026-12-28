using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The aimed skill's shape on the ground of the field (<see cref="AimingStage"/>), read back from its mesh.</summary>
    public sealed class AimShapeTests
    {
        private const float Tolerance = 0.01f;

        private AimingStage? _made;

        private AimingStage Stage => _made ??= new AimingStage();

        private int Segments => Stage.Rig.Config.AimSegments;

        [TearDown]
        public void DisposeStage()
        {
            _made?.Dispose();
            _made = null;
        }

        [Test]
        public void NothingAimed_Hidden()
        {
            Assert.That(Stage.Shape.IsShown, Is.False, "never aimed");

            Stage.Aim(AimingStage.Circle, Stage.Center);
            Assert.That(Stage.Shape.IsShown, Is.True);
            Stage.Aiming.TryCancel();
            Stage.Draw();

            Assert.That(Stage.Shape.IsShown, Is.False);
        }

        [Test]
        public void CircleAtPlace()
        {
            var place = Stage.Center + new float2(1.5f, -1f);

            Stage.Aim(AimingStage.Circle, place);

            AssertCircle(Outline(), place, AreaContent.BlastRadius);
            AssertCircle(Ring(), Stage.Center, AreaContent.BlastRange);
            var config = Stage.Rig.Config;
            Assert.That(Colors(0, 2 * Segments), Is.All.EqualTo((Color32)config.AimRangeColor));
            Assert.That(Colors(2 * Segments, Segments + 1), Is.All.EqualTo((Color32)config.AimFillColor));
            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)config.AimEdgeColor));
            var renderer = Stage.Rig.Scene.ViewRoot.GetComponentsInChildren<MeshRenderer>().Single();
            Assert.That((renderer.sortingLayerName, renderer.sortingOrder), Is.EqualTo((config.GroundLayer, config.AimOrder)), "under the units");
            Assert.That(renderer.sharedMaterials, Is.EqualTo(new[] { config.MarkLineMaterial, config.AimFillMaterial }), "the first is seen in tall grass");
            var lines = Stage.Shape.Mesh!.GetIndices(0);
            Assert.That(lines.Any(vertex => vertex >= 2 * Segments && vertex < EdgeStart), Is.False, "but not what it is filled with, which would leave a hole there");
            Assert.That(lines.Distinct().Count(), Is.EqualTo(4 * Segments), "both of its lines");
        }

        /// <summary>Where the hero will strike once it has walked there: the ring goes on showing how far it reaches from here.</summary>
        [Test]
        public void PastRange_AtTheCursor()
        {
            var far = Stage.Center + new float2(0f, 4.4f);

            Stage.Aim(AimingStage.Circle, far);

            AssertCircle(Outline(), far, AreaContent.BlastRadius);
            AssertCircle(Ring(), Stage.Center, AreaContent.BlastRange);
        }

        /// <summary>A place off the map is one like any other here: that nobody can walk there the simulation says, once the aiming is over.</summary>
        [Test]
        public void OffTheMap_DrawnThere_ClickStrikes()
        {
            var off = Stage.Center + new float2(0f, 8f);
            Stage.Aim(AimingStage.Circle, off);
            AssertCircle(Outline(), off, AreaContent.BlastRadius);

            Stage.Orders.Click(Stage.OnScreen(off));

            var sent = Stage.Bar.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Character, sent.Slot, sent.Aim.Kind), Is.EqualTo((SentCommandKind.UseSlot, Stage.Hero, AimingStage.Circle, AimKind.Place)));
            Assert.That(math.distance(sent.Aim.Place, Stage.Bar.Watched.Origin + off), Is.LessThan(0.01f));
            Assert.That(Stage.Aiming.IsOn, Is.False);
        }

        /// <summary>The drawn cone is the ground the simulation hits: its arc and sides lie on that cone's border, its inner edge inside.</summary>
        [Test]
        public void ConeTurnsToCursor()
        {
            foreach (var way in new[] { new float2(1f, 0f), math.normalize(new float2(-1f, 2f)), new float2(0f, -1f) })
            {
                Stage.Press(AimingStage.Cone);
                Stage.PointAt(Stage.Center + (1.7f * way));
                Stage.Draw();

                float reach = Stage.Sim.EntityManager.GetComponentData<BodyRadius>(Stage.Hero).Value + AreaContent.SweepRange;
                float half = math.radians(0.5f * AreaContent.SweepAngle);
                var outline = Outline();
                Assert.That(math.distance(outline[0], Stage.Center), Is.LessThan(Tolerance), "the tip on the hero");
                Assert.That(outline.Skip(1).Select(point => math.distance(point, Stage.Center)), Is.All.EqualTo(reach).Within(Tolerance), "the arc");
                Assert.That(AngleBetween(way, outline[1] - Stage.Center), Is.EqualTo(half).Within(Tolerance), "one side");
                Assert.That(AngleBetween(way, outline[^1] - Stage.Center), Is.EqualTo(half).Within(Tolerance), "the other");
                Assert.That(AngleBetween(outline[1] - Stage.Center, outline[^1] - Stage.Center), Is.EqualTo(2f * half).Within(Tolerance), "on both sides of the way");
                var cone = new ConeArea(Stage.Center, way, reach + Tolerance, half + Tolerance);
                Assert.That(Local(EdgeStart, 2 * Segments).All(point => cone.Overlaps(new UnitBody(point, Tolerance))), Is.True, "nothing drawn outside");
                AssertCircle(Ring(), Stage.Center, reach);
                Stage.Aiming.TryCancel();
            }
        }

        [Test]
        public void Blocked_Red()
        {
            _made = new AimingStage(hasWall: true);
            var config = Stage.Rig.Config;

            Stage.Aim(AimingStage.Shot, Stage.Center + new float2(3f, 0f));
            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)config.AimBlockedColor), "behind the wall");
            Assert.That(Colors(2 * Segments, 1)[0].a, Is.EqualTo(((Color32)config.AimFillColor).a), "the inside as clear as ever");

            Stage.PointAt(Stage.Center + new float2(0f, 3f));
            Stage.Draw();
            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)config.AimEdgeColor), "an open way");
        }

        /// <summary>Past the ring the wall doesn't matter yet: the hero walks up to where the line is clear.</summary>
        [TestCase(AimingStage.ShotRange - 0.05f, true)]
        [TestCase(AimingStage.ShotRange + 0.05f, false)]
        [TestCase(AimingStage.ShotRange + 0.4f, false)]
        public void BehindWall_RedOnlyWithinTheRing(float distance, bool isRed)
        {
            _made = new AimingStage(hasWall: true);
            var config = Stage.Rig.Config;

            Stage.Aim(AimingStage.Shot, Stage.Center + new float2(distance, 0f));

            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)(isRed ? config.AimBlockedColor : config.AimEdgeColor)));
        }

        /// <summary>A circle that doesn't fly but asks for a clear line is red as a shot's.</summary>
        [Test]
        public void NeedsClearLine_BehindWall_Red()
        {
            _made = new AimingStage(content => content.Skills.Find(skill => skill.Key == AreaContent.Blast).NeedsClearLine = true, hasWall: true);
            var config = Stage.Rig.Config;

            Stage.Aim(AimingStage.Circle, Stage.Center + new float2(2.9f, 0f));
            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)config.AimBlockedColor), "behind the wall");

            Stage.PointAt(Stage.Center + new float2(0f, 2.9f));
            Stage.Draw();
            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)config.AimEdgeColor), "an open way");
        }

        /// <summary>A wall before a place doesn't matter to a skill that asks for no line.</summary>
        [Test]
        public void NoShot_BehindWall_NotRed()
        {
            _made = new AimingStage(hasWall: true);

            Stage.Aim(AimingStage.Circle, Stage.Center + new float2(3f, 0f));

            Assert.That(Colors(EdgeStart, 2 * Segments), Is.All.EqualTo((Color32)Stage.Rig.Config.AimEdgeColor));
        }

        [Test]
        public void Steady_NoRebuild_NoAllocation([Values(AimingStage.Cone, AimingStage.Circle, AimingStage.Shot, AimingStage.Arrow)] int slot)
        {
            // At a unit the ring stays where it is wherever the cursor goes.
            int followed = slot == AimingStage.Arrow ? 0 : 1;
            var near = Stage.OnScreen(Stage.Center + new float2(1f, 1f));
            var far = Stage.OnScreen(Stage.Center + new float2(2f, 1f));
            Stage.Aim(slot, Stage.Center);
            Stage.Draw();
            Assert.That(Stage.Shape.IsShown, Is.True, "precondition");
            // Warm up: the mesh, and each lookup twice.
            Stage.Orders.Hover(far);
            Stage.Shape.Sync();
            Stage.Orders.Hover(near);
            Stage.Shape.Sync();
            Stage.Shape.Sync();
            int rebuilds = Stage.Shape.Rebuilds;

            Assert.That(() => Stage.Shape.Sync(), Is.Not.AllocatingGCMemory(), "a frame that keeps it");
            Assert.That(Stage.Shape.Rebuilds, Is.EqualTo(rebuilds));

            Stage.Aiming.Point(far, isOverUi: false);
            Assert.That(() => Stage.Shape.Sync(), Is.Not.AllocatingGCMemory(), "a frame that lays it again");
            Assert.That(Stage.Shape.Rebuilds, Is.EqualTo(rebuilds + followed));
        }

        [Test]
        public void UpgradedRadius_Drawn()
        {
            const string Upgrade = "wide_blast";
            const float Extra = 0.5f;
            _made = new AimingStage(content => content.Skills.Add(new SkillDefinition { Key = Upgrade, IsPassive = true, UpgradedSkill = AreaContent.Blast, ExtraAreaRadius = Extra }));
            Stage.Sim.SetKnownLevel(Stage.Hero, Upgrade, 1);

            Stage.Aim(AimingStage.Circle, Stage.Center);

            AssertCircle(Outline(), Stage.Center, AreaContent.BlastRadius + Extra);
        }

        /// <summary>A skill aimed at a unit hits no ground: only how far it reaches is drawn, from its user's edge.</summary>
        [Test]
        public void AimedAtAUnit_OnlyTheRing([Values(AimingStage.RaiseSlot, AimingStage.ScrollSlot, AimingStage.Plain, AimingStage.Arrow, AimingStage.Mend)] int slot)
        {
            _made = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            Stage.ArmToRaise();
            Stage.Fall((Stage.Bar.Heroes[1], new float2(4.3f, 5.5f)));

            Stage.Aim(slot, Stage.Center + new float2(1f, 1f));
            Stage.Draw();

            Assert.That(Stage.Shape.IsShown, Is.True);
            float radius = Stage.Sim.EntityManager.GetComponentData<BodyRadius>(Stage.Hero).Value;
            AssertCircle(Ring(), Stage.Center, radius + RangeOf(slot));
            Assert.That(Outline().Select(point => math.distance(point, Stage.Center)), Is.All.LessThan(Tolerance), "no area");
            int rebuilds = Stage.Shape.Rebuilds;
            Stage.PointAt(Stage.Center + new float2(-1f, 1f));
            Stage.Shape.Sync();
            Assert.That(Stage.Shape.Rebuilds, Is.EqualTo(rebuilds), "it doesn't follow the cursor");
        }

        /// <summary>
        /// The ring, or a place's shape, is there the first time the shape is drawn after the press, also in place of another
        /// aiming's. For a click on the slot (in Update) that is the same frame, for its key (UiLoop, after PresentationLoop) the next.
        /// </summary>
        [Test]
        public void ShownAtOnce([Values(AimingStage.Circle, AimingStage.RaiseSlot, AimingStage.ScrollSlot, AimingStage.Plain, AimingStage.Arrow, AimingStage.Mend)] int slot, [Values] bool isAfterAnother)
        {
            _made = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            Stage.ArmToRaise();
            Stage.Fall((Stage.Bar.Heroes[1], new float2(4.3f, 5.5f)));
            if (isAfterAnother)
            {
                Stage.Press(AimingStage.Cone);
                Stage.Draw(0f);
            }

            Stage.Press(slot);
            Stage.Draw(0f);

            Assert.That(Stage.Shape.IsShown, Is.True);
        }

        /// <summary>The ring and a cone are as far as the skill reaches at the level the character knows (Plan 06 M8).</summary>
        [Test]
        public void ReachOfTheKnownLevel([Values(1, 2)] int level)
        {
            const float farther = 4.5f;
            _made = new AimingStage(content =>
            {
                foreach (string key in new[] { "arrow", AreaContent.Sweep })
                {
                    var skill = content.Skills.Find(candidate => candidate.Key == key);
                    skill.Raises.Add(new SkillLevelDefinition { Range = farther, CooldownTicks = skill.CooldownTicks, DamagePercent = skill.DamagePercent });
                }
            });
            Stage.Sim.SetKnownLevel(Stage.Hero, "arrow", level);
            Stage.Sim.SetKnownLevel(Stage.Hero, AreaContent.Sweep, level);
            float radius = Stage.Sim.EntityManager.GetComponentData<BodyRadius>(Stage.Hero).Value;

            Stage.Press(AimingStage.Arrow);
            Stage.Draw();
            AssertCircle(Ring(), Stage.Center, radius + (level == 2 ? farther : AimingStage.ShotRange));

            Stage.Aim(AimingStage.Cone, Stage.Center + new float2(1f, 0f));
            float reach = Outline().Max(point => math.distance(point, Stage.Center));
            Assert.That(reach, Is.EqualTo(radius + (level == 2 ? farther : AreaContent.SweepRange)).Within(0.01f));
        }

        private float RangeOf(int slot)
        {
            return slot switch
            {
                AimingStage.RaiseSlot => ReviveContent.Range,
                AimingStage.ScrollSlot => ReviveContent.ScrollRange,
                AimingStage.Plain => AimingStage.PlainRange,
                AimingStage.Arrow => AimingStage.ShotRange,
                _ => AimingStage.MendRange,
            };
        }

        private int EdgeStart => (3 * Segments) + 1;

        private void AssertCircle(float2[] points, float2 center, float radius)
        {
            Assert.That(points.Select(point => math.distance(point, center)), Is.All.EqualTo(radius).Within(Tolerance));
            var middle = points.Aggregate((a, b) => a + b) / points.Length;
            Assert.That(math.distance(middle, center), Is.LessThan(Tolerance), "all the way round");
        }

        /// <summary>The range ring's outer points, local to the location.</summary>
        private float2[] Ring()
        {
            return Outer(Local(0, 2 * Segments));
        }

        /// <summary>The outer points of the shape's edge, local to the location.</summary>
        private float2[] Outline()
        {
            return Outer(Local(EdgeStart, 2 * Segments));
        }

        private float2[] Outer(float2[] pairs)
        {
            return pairs.Where((_, i) => i % 2 == 0).ToArray();
        }

        private float2[] Local(int first, int count)
        {
            return Stage.Shape.Mesh!.vertices.Skip(first).Take(count).Select(vertex => Stage.Bar.Projection.ToLocal(vertex)).ToArray();
        }

        private Color32[] Colors(int first, int count)
        {
            return Stage.Shape.Mesh!.colors32.Skip(first).Take(count).ToArray();
        }

        private float AngleBetween(float2 a, float2 b)
        {
            return math.acos(math.clamp(math.dot(math.normalize(a), math.normalize(b)), -1f, 1f));
        }
    }
}
