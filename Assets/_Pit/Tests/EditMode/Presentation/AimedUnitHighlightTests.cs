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
    /// The outline and the name on the body a click would raise while a slot that raises is aimed: three heroes in the arena, the
    /// selected one in its middle on manual control with a resurrection (within 5 tiles) and its scroll (within 2) on its bar.
    /// </summary>
    public sealed class AimedUnitHighlightTests
    {
        private const int RaiseSlot = AimingStage.RaiseSlot;
        private const int ScrollSlot = AimingStage.ScrollSlot;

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
            _stage = new AimingStage(content => new ReviveContent().Add(content), heroes: 3);
            _stage.ArmToRaise();
            var bar = _stage.Bar;
            var factory = new UnitViewFactory(Rig.Scene, Rig.Config, bar.Projection, Rig.SortedSpriteMaterial);
            _events = new CombatEvents(Sim.World, bar.Watched, bar.Clock);
            _flashes = new FlashMaterials(Rig.Config, Rig.Destroyer);
            _reactions = new HitReactions(_events, bar.Units, new HitWays(bar.Units, bar.Projection), factory, _flashes, Rig.Scene, Rig.Config);
            _labels = new FieldLabelFactory(Rig.Scene, Rig.Config, new PixelTextFactory(Rig.Config), Rig.Destroyer);
            _outline = new UnitOutline(Rig.Scene, Rig.Config, Rig.Destroyer);
            _highlight = new AimedUnitHighlight(Sim.World, bar.AimedUnits, bar.Bodies, new SpriteFigures(), _outline, _labels, Rig.Scene, Rig.Config, Rig.NameColors, Rig.Destroyer);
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

            _stage.Orders.CancelAim();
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

        /// <summary>Only the aimed slot's reach counts, with both on the bar.</summary>
        [Test]
        public void BetweenTheReaches_ShownForTheSkill_NotForTheScroll()
        {
            _stage.Fall((Member, _far));

            _stage.Press(RaiseSlot);
            HoverBody(Member);
            AssertShown(Member);

            _stage.Press(ScrollSlot);
            Draw();
            AssertNobody("the scroll reaches 2 tiles");

            _stage.Press(RaiseSlot);
            Draw();
            AssertShown(Member);
        }

        /// <summary>
        /// The highlight's rule against the simulation's own: just inside the slot's reach the shown one is raised by the click,
        /// though another lies nearer; just outside nobody is shown, neither the click nor the slot's second press there sends
        /// anything, and the second press over the ground raises that other one.
        /// </summary>
        [Test]
        public void EdgeOfTheReach_ShownExactlyWhenTheClickRaisesIt([Values(RaiseSlot, ScrollSlot)] int slot, [Values] bool isInside)
        {
            float reach = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value + (slot == RaiseSlot ? ReviveContent.Range : ReviveContent.ScrollRange);
            float distance = reach + (isInside ? -0.05f : 0.05f);
            _stage.Fall((Member, _stage.Center + distance * math.normalize(new float2(-1f, 1f))), (Other, _stage.Center + new float2(0.9f, -0.9f)));
            var place = Sim.EntityManager.GetComponentData<LocalTransform>(BodyOf(Member)).Position.xy;
            var from = Sim.EntityManager.GetComponentData<LocalTransform>(_stage.Hero).Position.xy;
            Assert.That(math.distance(place, from), Is.EqualTo(distance).Within(0.02f), "precondition: it lies where it was put");

            _stage.Press(slot);
            HoverBody(Member);
            if (isInside)
            {
                AssertShown(Member);
            }
            else
            {
                AssertNobody("out of the slot's reach");
            }

            _stage.Orders.Click(_stage.FallenOnScreen(Member));
            Assert.That(_stage.Bar.Orders.Sent, Has.Count.EqualTo(isInside ? 1 : 0), "the click's use");
            if (!isInside)
            {
                _stage.Press(slot);
                Assert.That(_stage.Bar.Orders.Sent, Is.Empty, "the second press on it");
                _stage.PointAt(_stage.Center + new float2(3f, -3f));
                _stage.Press(slot);
            }

            Assert.That(RaisedBySent(), Is.EqualTo(isInside ? Member : Other));
        }

        /// <summary>Waiting doesn't cure a wrong weapon: the resurrection isn't aimed, or no longer; the scroll needs none.</summary>
        [Test]
        public void WrongWeapon_OnlyTheScrollShows()
        {
            ShowMember();

            HoldSword();
            Draw();
            AssertNobody("the resurrection needs a wand");

            _stage.Press(RaiseSlot);
            Draw();
            AssertNobody("nor is it aimed again");

            _stage.Press(ScrollSlot);
            Draw();
            AssertShown(Member);
        }

        /// <summary>
        /// The use is judged from where the simulation has the character, and what is drawn trails it by up to a tick: the
        /// highlight goes by the first.
        /// </summary>
        [Test]
        public void UserSteppedIntoReach_ShownBeforeItIsDrawnThere()
        {
            var place = new float2(1f, 9f);
            _stage.Fall((Member, place));
            _stage.Press(RaiseSlot);
            HoverBody(Member);
            AssertNobody("out of reach");

            Sim.Teleport(_stage.Hero, new float2(4.8f, 6.2f));
            Sim.Tick();
            Draw(0f);

            Assert.That(_stage.Bar.Units.TryGetViewPosition(_stage.Hero, out var feet), Is.True, "precondition: drawn");
            float radius = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value;
            Assert.That(math.distance(_stage.Bar.Projection.ToLocal(feet), place) - radius, Is.GreaterThan(ReviveContent.Range), "precondition: still drawn out of reach");
            Assert.That(math.distance(Sim.LocalPosition(_stage.Hero), place) - radius, Is.LessThan(ReviveContent.Range), "precondition: in reach");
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
        /// Whom the one use sent raises: it goes through real ticks until a body begins to get up; none when no cast could still
        /// land.
        /// </summary>
        private Entity RaisedBySent()
        {
            var sent = _stage.Bar.Orders.Sent.Single();
            Sim.EnableSystem<CharacterDecisionSystem>();
            Sim.Queue(new UseSkillBarSlotRequest { Character = sent.Character, Slot = sent.Slot, SkillId = sent.SkillId, ItemId = sent.ItemId, Aim = sent.Aim });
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

        private void HoverBody(Entity member)
        {
            _stage.Orders.Hover(_stage.FallenOnScreen(member));
            Draw();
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
