using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Loot;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The outline of whom a click would use the aimed slot on, an enemy, an ally or a dead member's body, which has its name too:
    /// three heroes in the arena, the selected one in its middle on manual control with a resurrection (within 5 tiles) and its
    /// scroll (within 2) on its bar beside <see cref="AimingStage"/>'s skills.
    /// </summary>
    public sealed class AimedUnitHighlightTests
    {
        private const int RaiseSlot = AimingStage.RaiseSlot;
        private const int ScrollSlot = AimingStage.ScrollSlot;
        private const int Plain = AimingStage.Plain;
        private const int Arrow = AimingStage.Arrow;
        private const int Mend = AimingStage.Mend;

        // In the scroll's reach, and only in the resurrection's.
        private readonly float2 _near = new float2(4.3f, 5.5f);
        private readonly float2 _far = new float2(2.5f, 5.5f);

        private AimingStage _stage = null!;
        private CombatEvents _events = null!;
        private FlashMaterials _flashes = null!;
        private HitReactions _reactions = null!;
        private FieldLabelFactory _labels = null!;
        private UnitOutline _outline = null!;
        private AimedUnitHighlight _highlight = null!;

        private SimTestWorld Sim => _stage.Sim;

        private PresentationRig Rig => _stage.Rig;

        private Entity Member => _stage.Bar.Heroes[1];

        private Entity Other => _stage.Bar.Heroes[2];

        [SetUp]
        public void CreateStage()
        {
            CreateStage(hasWall: false);
        }

        private void CreateStage(bool hasWall)
        {
            _stage = new AimingStage(content => new ManaTransferContent().Add(new ReviveContent().Add(content)), hasWall, heroes: 3);
            _stage.ArmToRaise();
            var bar = _stage.Bar;
            var factory = Rig.CreateUnitViewFactory(bar.Projection);
            _events = new CombatEvents(Sim.World, bar.Watched, bar.Clock);
            _flashes = new FlashMaterials(Rig.Config, Rig.Destroyer);
            _reactions = new HitReactions(_events, bar.Units, new HitWays(bar.Units, bar.Projection), factory, _flashes, Rig.Scene, Rig.Config);
            _labels = new FieldLabelFactory(Rig.Scene, Rig.Config, new PixelTextFactory(Rig.Config), Rig.Destroyer);
            _outline = new UnitOutline(Rig.Scene, Rig.Config, Rig.Destroyer);
            _highlight = new AimedUnitHighlight(Sim.World, bar.AimedUnits, bar.Units, bar.Bodies, new SpriteFigures(), _outline, _labels, Rig.Scene, Rig.Config, Rig.NameColors, Rig.Destroyer);
        }

        [TearDown]
        public void DisposeStage()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _highlight?.Dispose();
            _outline?.Dispose();
            _labels?.Dispose();
            _flashes?.Dispose();
            _stage?.Dispose();
            _highlight = null!;
            _outline = null!;
            _labels = null!;
            _flashes = null!;
            _stage = null!;
        }

        [Test]
        public void AimedOnBody_OutlinedAndNamed([Values(RaiseSlot, ScrollSlot)] int slot)
        {
            _stage.Fall((Member, _near));
            HoverBody(Member);
            AssertNobody("nothing is aimed");

            _stage.Press(slot);
            Draw();

            AssertShown(Member);
            Assert.That(Names().Single().color, Is.EqualTo(Rig.NameColors.NameColorOf(ItemRarity.Common)));
        }

        [Test]
        public void AimedAtAPlace_NobodyShown()
        {
            _stage.Fall((Member, _near));

            _stage.Press(AimingStage.Circle);
            HoverBody(Member);

            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");
            AssertNobody("the skill goes to the ground");
        }

        /// <summary>The label stands over the lying figure, not over its frame, which is as high as a standing one.</summary>
        [Test]
        public void Name_StandsOverTheFigure()
        {
            ShowMember();

            var view = _stage.FallenView(Member);
            float top = view.Body.sprite.vertices.Max(vertex => vertex.y);
            var expected = new Vector2(view.Position.x, view.Position.y + top + Rig.Config.RaiseNameOffset * Rig.Scene.Grid.cellSize.x);
            Vector2 label = Rig.Scene.ViewRoot.InverseTransformPoint(Names().Single().transform.parent.position);
            // Settled on whole screen pixels.
            Assert.That(Vector2.Distance(label, expected), Is.LessThan(0.02f));
        }

        /// <summary>Only a strip of the body is on the screen, at its left, right, upper or lower edge.</summary>
        [TestCase(-1, 0)]
        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(0, -1)]
        public void Name_OfABodyAtTheEdge_WhollyOnTheScreen(int right, int up)
        {
            Sim.EntityManager.SetComponentData(Member, new CharacterName { Value = "A fairly long name" });
            ShowMember();
            PutAtTheEdge(Member, new Vector2(right, up), 0.05f);

            _stage.Aiming.PointAtMember(Member);
            Draw();

            AssertShown(Member);
            var camera = Rig.Scene.Camera;
            var plate = Names().Single().transform.parent.GetComponentInChildren<SpriteRenderer>().bounds;
            var min = camera.WorldToViewportPoint(plate.min);
            var max = camera.WorldToViewportPoint(plate.max);
            Assert.That(new[] { min.x, min.y, max.x, max.y }, Is.All.InRange(0f, 1f));
        }

        /// <summary>Wholly past an edge, by little: its entry on the group panel, which the cursor is on, says the name already.</summary>
        [TestCase(-1, 0)]
        [TestCase(1, 0)]
        [TestCase(0, 1)]
        [TestCase(0, -1)]
        public void BodyPastTheEdge_OutlinedWithoutAName(int right, int up)
        {
            ShowMember();
            PutAtTheEdge(Member, new Vector2(right, up), -0.05f);

            _stage.Aiming.PointAtMember(Member);
            Draw();

            Assert.That(_highlight.Shown, Is.EqualTo(Member));
            Assert.That(IsOutlined(_stage.FallenView(Member)), Is.True);
            Assert.That(Names(), Is.Empty, "no name");
        }

        /// <summary>The name keeps its place while the body falls: over the figure as it will lie.</summary>
        [Test]
        public void Name_WhileTheBodyFalls_WhereItStaysOnceItLies()
        {
            var view = FallUnderCursor();
            Draw(0.01f);
            Assert.That(_highlight.Shown, Is.EqualTo(Member), "precondition: named");
            var falling = view.Body.sprite;
            var place = Names().Single().transform.parent.localPosition;

            Draw();

            Assert.That(view.Body.sprite, Is.Not.SameAs(falling), "precondition: it fell on");
            Assert.That(_highlight.Shown, Is.EqualTo(Member), "precondition: still named");
            Assert.That(Names().Single().transform.parent.localPosition, Is.EqualTo(place));
        }

        [Test]
        public void Name_OverTheLootNames_UnderTheNumbers()
        {
            ShowMember();

            var name = Names().Single();
            var plate = name.transform.parent.GetComponentInChildren<SpriteRenderer>();
            Assert.That((plate.sortingLayerName, name.renderer.sortingLayerName), Is.EqualTo((Rig.Config.OverlayLayer, Rig.Config.OverlayLayer)));
            Assert.That(new[] { Rig.Config.LootLabelOrder + 1, plate.sortingOrder, name.renderer.sortingOrder, Rig.Config.NumberOrder }, Is.Ordered.Ascending.And.Unique, "the loot's names, plate, name, damage numbers");
        }

        /// <summary>Two side by side: whichever the cursor is on is outlined, and the same one goes with the click.</summary>
        [Test]
        public void TwoBodies_ShownIsWhomTheClickNames()
        {
            _stage.Fall((Member, new float2(5f, 6.2f)), (Other, new float2(4.2f, 5.4f)));

            foreach (var member in new[] { Member, Other, Member })
            {
                _stage.Press(RaiseSlot);
                HoverBody(member);

                AssertShown(member);
                Assert.That(IsOutlined(_stage.FallenView(member == Member ? Other : Member)), Is.False, "only one is outlined");
                _stage.Orders.Click(_stage.FallenOnScreen(member));
                Assert.That(_stage.Bar.Orders.Sent.Last().Aim.Unit, Is.EqualTo(member), "whom the click names");
            }
        }

        [Test]
        public void OnAutobattle_NobodyShown()
        {
            ShowMember();

            Sim.SetControlMode(_stage.Hero, ControlMode.Auto);
            Draw();

            AssertNobody("it takes no orders");
        }

        [Test]
        public void CursorOverUi_NobodyShown()
        {
            ShowMember();

            _stage.Bar.OverUi.IsOver = true;
            HoverBody(Member);

            AssertNobody("the cursor is on the interface");
        }

        /// <summary>The scroll is still on the bar, but it isn't aimed.</summary>
        [Test]
        public void SlotCleared_NobodyShown()
        {
            ShowMember();

            Clear(RaiseSlot);
            Draw();

            AssertNobody("the aimed slot holds nothing");
        }

        [Test]
        public void LastScrollUsed_NobodyShown()
        {
            ShowMember(ScrollSlot);

            _stage.TakeScrolls();
            Draw();

            AssertNobody("the slot has nothing to use");
        }

        [Test]
        public void AimingCalledOff_NobodyShown()
        {
            ShowMember();
            var view = _stage.FallenView(Member);

            _stage.Orders.Order(_stage.FallenOnScreen(Member));
            Draw();

            AssertNobody("nothing is aimed any more");
            Assert.That(IsOutlined(view), Is.False);
        }

        [Test]
        public void Clicked_NobodyShown()
        {
            ShowMember();

            _stage.Orders.Click(_stage.FallenOnScreen(Member));
            Draw();

            AssertNobody("the click ended the aiming");
        }

        /// <summary>In the resurrection's reach and out of the scroll's: the one who reads the scroll walks there.</summary>
        [Test]
        public void BetweenTheReaches_ShownForTheSkill_AndForTheScroll()
        {
            _stage.Fall((Member, _far));

            foreach (int slot in new[] { RaiseSlot, ScrollSlot, RaiseSlot })
            {
                _stage.Press(slot);
                HoverBody(Member);
                AssertShown(Member);
            }
        }

        /// <summary>
        /// On both sides of the reach's edge the shown one is raised by the click, though another lies nearer; in the simulation the
        /// character walks first only from outside.
        /// </summary>
        [Test]
        public void EdgeOfTheReach_ShownAndRaisedByTheClick_OnBothSides([Values(RaiseSlot, ScrollSlot)] int slot, [Values] bool isInside)
        {
            float reach = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value + (slot == RaiseSlot ? ReviveContent.Range : ReviveContent.ScrollRange);
            float distance = reach + (isInside ? -0.05f : 0.05f);
            _stage.Fall((Member, _stage.Center + distance * math.normalize(new float2(-1f, 1f))), (Other, _stage.Center + new float2(0.9f, -0.9f)));
            var place = Sim.EntityManager.GetComponentData<LocalTransform>(BodyOf(Member)).Position.xy;
            var from = Sim.EntityManager.GetComponentData<LocalTransform>(_stage.Hero).Position.xy;
            Assert.That(math.distance(place, from), Is.EqualTo(distance).Within(0.02f), "precondition: it lies where it was put");

            _stage.Press(slot);
            HoverBody(Member);
            AssertShown(Member);

            _stage.Orders.Click(_stage.FallenOnScreen(Member));
            Assert.That(_stage.Bar.Orders.Sent.Select(sent => sent.Aim.Unit), Is.EqualTo(new[] { Member }), "the click");
            Draw(0.01f);
            Assert.That(_stage.Reason, Is.Null);
            Assert.That(RaisedByUse(slot, Member), Is.EqualTo(Member), "the simulation");
            float walked = math.distance(Sim.EntityManager.GetComponentData<LocalTransform>(_stage.Hero).Position.xy, from);
            Assert.That(walked, isInside ? Is.LessThan(0.001f) : Is.GreaterThan(0.01f), "it walks only from outside the reach");
        }

        /// <summary>Waiting doesn't cure a wrong weapon: the resurrection isn't aimed, or no longer; the scroll needs none.</summary>
        [Test]
        public void WrongWeapon_OnlyTheScrollShows()
        {
            ShowMember();

            HoldSword();
            Draw();
            AssertNobody("the resurrection needs a staff");

            _stage.Press(RaiseSlot);
            Draw();
            AssertNobody("nor is it aimed again");

            _stage.Press(ScrollSlot);
            Draw();
            AssertShown(Member);
        }

        [Test]
        public void NotReadyAnyMore_NobodyShown([Values] bool isCooling)
        {
            ShowMember();

            if (isCooling)
            {
                _stage.Cool(RaiseSlot, 1000);
            }
            else
            {
                Sim.SetMana(_stage.Hero, 0);
            }

            Draw();

            AssertNobody("the slot can't be used");
        }

        [Test]
        public void GettingUp_NobodyShown()
        {
            ShowMember();
            var view = _stage.FallenView(Member);

            Sim.Queue(new ReviveRequest { Character = Member, Percent = 30 });
            Sim.Tick();
            Draw();

            Assert.That(_stage.FallenView(Member), Is.SameAs(view), "precondition: its body still lies");
            AssertNobody("nothing can raise it any more");
            Assert.That(IsOutlined(view), Is.False);
        }

        [Test]
        public void CursorLeaves_OutlineGone()
        {
            ShowMember();
            var view = _stage.FallenView(Member);

            _stage.PointAt(_stage.Center + new float2(3f, -3f));
            Draw();

            AssertNobody("the cursor left");
            Assert.That(IsOutlined(view), Is.False);
        }

        [Test]
        public void BodyGone_OutlineGone()
        {
            ShowMember();
            var view = _stage.FallenView(Member);

            Sim.Rejoin(Sim.EntityManager.GetComponentData<GroupMember>(Member).Group);
            // The views alone: the outline goes with the view, before the highlight hears of it.
            _stage.Draw();

            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition: no body lies");
            Assert.That(IsOutlined(view), Is.False, "in the pool");
            _highlight.Sync();
            AssertNobody("the body is gone");
        }

        [Test]
        public void AnotherGroupWatched_OutlineGone()
        {
            ShowMember();
            var view = _stage.FallenView(Member);
            var strangers = Sim.CreateGroup(Sim.Hire("stranger", "warrior"));
            Sim.SendGroup(strangers, "cellar");

            Sim.Observe(strangers);
            // The views alone: the outline goes with the view, before the highlight hears of it.
            _stage.Draw();

            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition: the body lies in another location");
            Assert.That(IsOutlined(view), Is.False, "in the pool");
            _highlight.Sync();
            AssertNobody("nobody watches it");
        }

        /// <summary>It fell under the cursor in this very tick: the blow's flash and the outline don't touch each other.</summary>
        [Test]
        public void Flash_PlaysInsideTheOutline()
        {
            var view = FallUnderCursor();
            Assert.That(view.Flash, Is.EqualTo(FlashKind.Character), "precondition: it flashes");

            Draw(0.01f);

            Assert.That(_highlight.Shown, Is.EqualTo(Member), "named already");
            Assert.That(view.Renderers.Select(renderer => renderer.sharedMaterial), Is.All.SameAs(_flashes.Of(FlashKind.Character, 0)), "it flashes");
            Assert.That(IsOutlined(view), Is.True);

            Draw();
            Assert.That(view.Flash, Is.Null, "precondition: the flash is over");
            AssertShown(Member);
        }

        /// <summary>The figure stands and is known, so it has no name.</summary>
        [Test]
        public void AimedOnTarget_OutlinedWithoutAName([Values(Plain, Arrow, Mend)] int slot)
        {
            var target = AddTarget(slot, _stage.Center + new float2(-0.9f, 0f));
            HoverUnit(target);
            AssertNobody("nothing is aimed");

            _stage.Press(slot);
            Draw(0.01f);

            AssertShownStanding(target);
        }

        /// <summary>Whom a skill is not for, though a click with nothing aimed would find that one.</summary>
        [Test]
        public void AimedOnTheOtherKind_NobodyShown([Values(Plain, Arrow, Mend)] int slot)
        {
            var other = AddTarget(slot == Mend ? Plain : Mend, _stage.Center + new float2(-0.9f, 0f));

            _stage.Press(slot);
            HoverUnit(other);

            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition");
            AssertNobody("the skill isn't for that one");
        }

        /// <summary>Mana goes to nobody who knows the skill: no outline, and a click on the figure says why.</summary>
        [Test]
        public void ManaOnOneWhoKnowsTheSkill_NobodyShown([Values] bool isOneself)
        {
            _stage.ArmToGive(Member);
            _stage.Move(Member, _stage.Center + new float2(-0.9f, 0f));
            _stage.Move(Other, _stage.Center + new float2(1.5f, 0f));
            var knower = isOneself ? _stage.Hero : Member;
            _stage.Press(AimingStage.GiveSlot);

            HoverUnit(knower);
            AssertNobody("it knows the skill");
            _stage.Orders.Click(_stage.BodyOnScreen(knower));
            Draw(0.01f);
            Assert.That((_stage.Reason, _stage.Aiming.IsOn), Is.EqualTo(("Not on one who knows this skill.", true)));
            Assert.That(_stage.Bar.Orders.Sent, Is.Empty);

            HoverUnit(Other);
            AssertShownStanding(Other);
        }

        [Test]
        public void HealOnOneself_Shown()
        {
            _stage.Press(Mend);

            HoverUnit(_stage.Hero);

            AssertShownStanding(_stage.Hero);
        }

        /// <summary>
        /// A shot past the wall, on both sides of its shadow: the outline and the click take the one there, and the simulation shoots,
        /// or walks to a clear line.
        /// </summary>
        [Test]
        public void ShotPastAWall_ShownClearOrNot([Values] bool isClear)
        {
            DisposeStage();
            CreateStage(hasWall: true);
            // The wall is the cell from (7, 5) to (8, 6): the line to the first grazes over it.
            var rat = _stage.AddRat(_stage.Center + (isClear ? new float2(2.6f, 1f) : new float2(2.6f, 0.3f)));

            _stage.Press(Arrow);
            HoverUnit(rat);

            AssertShownAndTaken(Arrow, rat, isWalkedTo: !isClear);
        }

        /// <summary>
        /// At both sides of the reach's edge the shown one is whom the use goes to, though another is nearer or more wounded; only
        /// from outside the character walks up to it first.
        /// </summary>
        [Test]
        public void EdgeOfTheReach_ShownAndTakenByTheClick_OnBothSides([Values(Plain, Arrow, Mend)] int slot, [Values] bool isInside)
        {
            float range = slot switch
            {
                Plain => AimingStage.PlainRange,
                Arrow => AimingStage.ShotRange,
                _ => AimingStage.MendRange,
            };
            var way = math.normalize(new float2(-1f, 1f));
            var near = AddTarget(slot, _stage.Center + new float2(0.7f, -0.7f), index: 2);
            var target = AddTarget(slot, _stage.Center + 1.5f * way);
            float radii = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value + Sim.EntityManager.GetComponentData<BodyRadius>(target).Value;
            float distance = radii + range + (isInside ? -0.02f : 0.02f);
            _stage.Move(target, _stage.Center + distance * way);
            Assert.That(math.distance(Sim.LocalPosition(target), Sim.LocalPosition(_stage.Hero)), Is.EqualTo(distance).Within(0.01f), "precondition: it stands where it was put");
            if (slot == Mend)
            {
                Sim.EntityManager.SetHealth(near, 1);
            }

            _stage.Press(slot);
            HoverUnit(target);

            AssertShownAndTaken(slot, target, isWalkedTo: !isInside);
        }

        [Test]
        public void WalkingTarget_OutlineFollows_OutOfReachToo()
        {
            var rat = _stage.AddRat(_stage.Center + new float2(-3f, 0f));
            _stage.Press(Arrow);
            HoverUnit(rat);
            var view = ViewOf(rat);

            // The second place is out of the shot's reach.
            foreach (var offset in new[] { new float2(-3f, 1f), new float2(-3f, 4.4f) })
            {
                _stage.Move(rat, _stage.Center + offset);
                HoverUnit(rat);

                Assert.That(ViewOf(rat), Is.SameAs(view), "precondition");
                AssertShownStanding(rat);
            }
        }

        [Test]
        public void TargetDies_OutlineGone()
        {
            var rat = _stage.AddRat(_stage.Center + new float2(-3f, 0f));
            _stage.Press(Arrow);
            HoverUnit(rat);
            AssertShownStanding(rat);
            var view = ViewOf(rat);

            Sim.RequestDamage(rat, 100000);
            Sim.Tick();
            Draw(0.01f);

            Assert.That(_stage.Aiming.IsOn, Is.True, "precondition: aimed on");
            AssertNobody("it is dead");
            Assert.That(IsOutlined(view), Is.False);
        }

        /// <summary>The name goes with the body's outline and doesn't stay for a unit's, and comes back.</summary>
        [Test]
        public void FromABodyToAUnit_NameGone_AndBack()
        {
            _stage.Move(Other, _stage.Center + new float2(0f, -0.9f));
            ShowMember();

            _stage.Press(Mend);
            HoverUnit(Other);
            AssertShownStanding(Other);
            Assert.That(IsOutlined(_stage.FallenView(Member)), Is.False);

            _stage.Press(RaiseSlot);
            HoverBody(Member);
            AssertShown(Member);
        }

        [Test]
        public void Sync_UnitShown_NoAllocation([Values(Plain, Arrow, Mend)] int slot)
        {
            var target = AddTarget(slot, _stage.Center + new float2(-0.9f, 0f));
            _stage.Press(slot);
            HoverUnit(target);
            Draw();
            AssertShownStanding(target);

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());

            AssertShownStanding(target);
        }

        [Test]
        public void Sync_BodyShown_NoAllocation()
        {
            ShowMember();

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());

            AssertShown(Member);
        }

        [Test]
        public void Sync_CursorOnNoBody_NoAllocation()
        {
            ShowMember();
            _stage.PointAt(_stage.Center + new float2(3f, -3f));
            Draw();
            Assert.That(_stage.Bar.Bodies.Count, Is.EqualTo(1), "precondition: a body is drawn");

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());

            AssertNobody("the cursor is elsewhere");
        }

        [Test]
        public void Sync_NoBodies_NoAllocation()
        {
            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition");

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The member lies near under the cursor, outlined and named while the slot is aimed.</summary>
        private void ShowMember(int slot = RaiseSlot)
        {
            _stage.Fall((Member, _near));
            _stage.Press(slot);
            HoverBody(Member);
            AssertShown(Member);
        }

        /// <summary>
        /// The member falls near and a frame is drawn, the first of its fall; the resurrection is aimed and the cursor on it from
        /// the next one on.
        /// </summary>
        private UnitView FallUnderCursor()
        {
            Sim.Teleport(Member, _near);
            Sim.RequestDamage(Member, 100000);
            Sim.Tick();
            Draw();
            var view = _stage.FallenView(Member);
            _stage.Press(RaiseSlot);
            // 20 pixels up of the frame: on the figure while it still stands and once it lies.
            _stage.Orders.Hover(Rig.ToScreen(view.Position + new Vector3(0f, 20f / 128f, 0f)));
            return view;
        }

        private void HoldSword()
        {
            Sim.Equip(_stage.Hero, "iron_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        /// <summary>
        /// Whom a use of the slot on this member raises: it goes through real ticks until a body begins to get up; none when no cast
        /// could still land.
        /// </summary>
        private Entity RaisedByUse(int slot, Entity named)
        {
            var seen = Sim.EntityManager.GetBuffer<SkillBarSlot>(_stage.Hero, true)[slot];
            Sim.EnableSystem<CharacterDecisionSystem>();
            Sim.Queue(new UseSkillBarSlotRequest { Character = _stage.Hero, Slot = slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = new SkillAim { Kind = AimKind.Unit, Unit = named } });
            for (int i = 0; i < ReviveContent.ImpactTicks + 5; i++)
            {
                Sim.Tick();
                foreach (var member in new[] { Member, Other })
                {
                    var body = BodyOf(member);
                    if (body != Entity.Null && Sim.EntityManager.GetComponentData<FallenBody>(body).IsRising)
                    {
                        return member;
                    }
                }
            }

            return Entity.Null;
        }

        /// <summary>The dead member's body; Entity.Null for one that lives.</summary>
        private Entity BodyOf(Entity member)
        {
            return Sim.EntityManager.GetComponentData<Fallen>(member).Body;
        }

        /// <summary>
        /// Moves the camera so that the lying figure is at this edge of the screen, with a strip as wide as <paramref name="inside"/>
        /// on it; a negative one is the gap it lies past the edge by.
        /// </summary>
        private void PutAtTheEdge(Entity member, Vector2 way, float inside)
        {
            var view = _stage.FallenView(member);
            var vertices = view.Body.sprite.vertices;
            var figure = new Vector2(vertices.Max(vertex => vertex.x) - vertices.Min(vertex => vertex.x), vertices.Max(vertex => vertex.y) - vertices.Min(vertex => vertex.y));
            var toCenter = ((Rig.Scene.ScreenRect().size + figure) / 2f) - new Vector2(inside, inside);
            Vector3 center = Rig.FigureMiddle(view) - Vector2.Scale(way, toCenter);
            Rig.Scene.Camera.transform.position = Rig.Scene.ViewRoot.TransformPoint(center) + new Vector3(0f, 0f, -10f);
        }

        private void HoverBody(Entity member)
        {
            _stage.Orders.Hover(_stage.FallenOnScreen(member));
            Draw();
        }

        private void HoverUnit(Entity unit)
        {
            _stage.Orders.Hover(_stage.BodyOnScreen(unit));
            Draw();
        }

        /// <summary>One the slot's skill is for, at this place: a new rat, or for the heal the group's member of this index.</summary>
        private Entity AddTarget(int slot, float2 place, int index = 1)
        {
            if (slot != Mend)
            {
                return _stage.AddRat(place);
            }

            _stage.Move(_stage.Bar.Heroes[index], place);
            return _stage.Bar.Heroes[index];
        }

        /// <summary>
        /// The slot is aimed and the cursor on the target: it is outlined, the click names it, and a real use of the simulation takes
        /// it, at once or after a walk.
        /// </summary>
        private void AssertShownAndTaken(int slot, Entity target, bool isWalkedTo)
        {
            AssertShownStanding(target);
            _stage.Orders.Click(_stage.BodyOnScreen(target));
            Assert.That(_stage.Bar.Orders.Sent.Select(sent => sent.Aim.Unit), Is.EqualTo(new[] { target }), "the click");
            Draw(0.01f);
            Assert.That(_stage.Reason, Is.Null);

            var seen = Sim.EntityManager.GetBuffer<SkillBarSlot>(_stage.Hero, true)[slot];
            Sim.EnableSystem<CharacterDecisionSystem>();
            Sim.Queue(new UseSkillBarSlotRequest { Character = _stage.Hero, Slot = slot, SkillId = seen.SkillId, Aim = new SkillAim { Kind = AimKind.Unit, Unit = target } });
            Sim.Tick();
            var swing = Sim.EntityManager.GetComponentData<Swing>(_stage.Hero);
            Assert.That(Sim.RejectionReasons(), Is.Empty, "the simulation");
            Assert.That(Sim.EntityManager.GetComponentData<ManualOrder>(_stage.Hero).IsWalkingToUse, Is.EqualTo(isWalkedTo), "it walks there first");
            Assert.That(swing.SkillId == seen.SkillId ? swing.Target : Entity.Null, Is.EqualTo(isWalkedTo ? Entity.Null : target), "whom it takes");
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_stage.Bar.Units.TryGetView(unit, out var view), Is.True, "it is drawn");
            return view!;
        }

        private void AssertShownStanding(Entity unit)
        {
            Assert.That(_highlight.Shown, Is.EqualTo(unit), "shown");
            Assert.That(IsOutlined(ViewOf(unit)), Is.True);
            Assert.That(Names(), Is.Empty, "no name");
        }

        private void Clear(int slot)
        {
            _stage.Bar.SetSlot(_stage.Hero, slot);
        }

        /// <summary>A frame, by default a second after the last one, in the loop's order.</summary>
        private void Draw(float seconds = 1f)
        {
            _stage.Draw(seconds);
            _events.Sync();
            _reactions.Sync(_stage.Now);
            _highlight.Sync();
        }

        private void AssertShown(Entity member)
        {
            Assert.That(_highlight.Shown, Is.EqualTo(member), "shown");
            var view = _stage.FallenView(member);
            Assert.That(IsOutlined(view), Is.True);
            Assert.That(view.Renderers.Select(renderer => renderer.sharedMaterial), Is.All.SameAs(view.OwnMaterial), "in its own colors");
            string name = Sim.EntityManager.GetComponentData<CharacterName>(member).Value.ToString();
            Assert.That(Names().Select(text => text.text), Is.EqualTo(new[] { name }));
        }

        private void AssertNobody(string why)
        {
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), why);
            Assert.That(Names(), Is.Empty, "no name");
        }

        /// <summary>Whether the view has the outline's copies among its layers; how they look: <see cref="UnitOutlineTests"/>.</summary>
        private bool IsOutlined(UnitView view)
        {
            // Hidden layers are disabled renderers of active objects, so they count on both sides.
            return view.Layers.GetComponentsInChildren<SpriteRenderer>(true).Length > view.Renderers.Length;
        }

        /// <summary>The names on the field; nothing else in the stage writes text there.</summary>
        private TextMeshPro[] Names()
        {
            return Rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>();
        }
    }
}
