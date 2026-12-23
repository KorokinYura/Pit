using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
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
    /// The light and the name on the body a press would raise: three heroes in the arena, the selected one in its middle on
    /// manual control with a resurrection (within 5 tiles) and its scroll (within 2) on its bar.
    /// </summary>
    public sealed class RaiseHighlightTests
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
        private RaiseHighlight _highlight = null!;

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
            _highlight = new RaiseHighlight(Sim.World, _stage.Aiming, bar.Selection, new RaiseReach(Sim.World, bar.CharacterOrders), bar.Bodies, new SpriteFigures(), factory, _labels, Rig.Scene, Rig.Config, Rig.NameColors, Rig.Destroyer);
        }

        [TearDown]
        public void DisposeStage()
        {
            // In reverse, and only what SetUp got to build before a throw.
            _highlight?.Dispose();
            _labels?.Dispose();
            _flashes?.Dispose();
            _stage?.Dispose();
            _highlight = null!;
            _labels = null!;
            _flashes = null!;
            _stage = null!;
        }

        [TestCase(RaiseSlot)]
        [TestCase(ScrollSlot)]
        public void CursorOnBody_LitAndNamed(int onlySlot)
        {
            Clear(onlySlot == RaiseSlot ? ScrollSlot : RaiseSlot);
            _stage.Fall((Member, _near));

            Draw();
            AssertDark("the cursor is elsewhere");
            HoverBody(Member);

            AssertLit(Member);
            var material = _stage.FallenView(Member).Material;
            var color = material.GetColor("_FlashColor");
            Assert.That(Vector4.Distance(color, Rig.Config.RaiseHighlightColor), Is.LessThan(1e-3f), "the config's color");
            Assert.That(material.GetFloat("_FlashShare"), Is.EqualTo(Rig.Config.RaiseHighlightShare).Within(1e-4f));
            Assert.That(Names().Single().color, Is.EqualTo(Rig.NameColors.NameColorOf(ItemRarity.Common)));
        }

        /// <summary>The label stands over the lying figure, not over its frame, which is as high as a standing one.</summary>
        [Test]
        public void Name_StandsOverTheFigure()
        {
            _stage.Fall((Member, _near));

            HoverBody(Member);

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
            LightUp();

            var name = Names().Single();
            var plate = name.transform.parent.GetComponentInChildren<SpriteRenderer>();
            Assert.That((plate.sortingLayerName, name.renderer.sortingLayerName), Is.EqualTo((Rig.Config.OverlayLayer, Rig.Config.OverlayLayer)));
            Assert.That(new[] { Rig.Config.LootLabelOrder + 1, plate.sortingOrder, name.renderer.sortingOrder, Rig.Config.NumberOrder }, Is.Ordered.Ascending.And.Unique, "the loot's names, plate, name, damage numbers");
        }

        /// <summary>Two side by side: whichever the cursor is on is lit, and the same one goes with the key.</summary>
        [Test]
        public void TwoBodies_ShownIsWhomThePressNames()
        {
            _stage.Fall((Member, new float2(5f, 6.2f)), (Other, new float2(4.2f, 5.4f)));

            foreach (var member in new[] { Member, Other, Member })
            {
                HoverBody(member);

                AssertLit(member);
                var slot = Sim.EntityManager.GetBuffer<SkillBarSlot>(_stage.Hero, true)[RaiseSlot];
                Assert.That(_stage.Aiming.AimAtUnit(slot).Unit, Is.EqualTo(member), "whom the key names");
                var dark = _stage.FallenView(member == Member ? Other : Member);
                Assert.That(dark.Material, Is.SameAs(dark.OwnMaterial), "only one is lit");
            }
        }

        [Test]
        public void OnAutobattle_Dark()
        {
            LightUp();

            Sim.SetControlMode(_stage.Hero, ControlMode.Auto);
            Draw();

            AssertDark("it takes no orders");
        }

        [Test]
        public void CursorOverUi_Dark()
        {
            LightUp();

            _stage.Bar.OverUi.IsOver = true;
            HoverBody(Member);

            AssertDark("the cursor is on the interface");
        }

        [Test]
        public void NoSlotRaises_Dark()
        {
            LightUp();

            Clear(RaiseSlot);
            Clear(ScrollSlot);
            Draw();

            Assert.That(Sim.CountOf(_stage.Hero, ReviveContent.Scroll), Is.EqualTo(1), "precondition: the scroll is still in the bag");
            AssertDark("no slot raises");
        }

        [Test]
        public void LastScrollUsed_Dark()
        {
            Clear(RaiseSlot);
            LightUp();

            var bag = Sim.EntityManager.GetBuffer<InventorySlot>(_stage.Hero);
            for (int i = 0; i < bag.Length; i++)
            {
                bag[i] = bag[i].ItemId == new ContentId(ReviveContent.Scroll) ? default : bag[i];
            }

            Draw();

            AssertDark("the slot has nothing to use");
        }

        /// <summary>The reach is the longest on the bar: here only the resurrection's reaches the body.</summary>
        [Test]
        public void OutOfEverySlotsReach_Dark()
        {
            _stage.Fall((Member, _far));
            HoverBody(Member);
            AssertLit(Member);

            Clear(RaiseSlot);
            Draw();

            AssertDark("the scroll reaches 2 tiles");
        }

        /// <summary>
        /// With both on the bar the longer reach decides, so on a body between the two the light is the resurrection's: the
        /// scroll's key raises the nearest in its own reach.
        /// </summary>
        [Test]
        public void BetweenTheReaches_Lit_TheScrollRaisesTheNearest()
        {
            _stage.Fall((Member, _far), (Other, _near));

            HoverBody(Member);

            AssertLit(Member);
            Assert.That(RaisedBy(ScrollSlot), Is.EqualTo(Other));
        }

        /// <summary>
        /// The light's rule against the simulation's own: just inside the slot's reach the lit one is raised, though another lies
        /// nearer; just outside nobody is lit, and the key raises that other one.
        /// </summary>
        [Test]
        public void EdgeOfTheReach_LitExactlyWhenTheKeyRaisesIt([Values(RaiseSlot, ScrollSlot)] int slot, [Values] bool isInside)
        {
            Clear(slot == RaiseSlot ? ScrollSlot : RaiseSlot);
            float reach = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value + (slot == RaiseSlot ? ReviveContent.Range : ReviveContent.ScrollRange);
            float distance = reach + (isInside ? -0.05f : 0.05f);
            _stage.Fall((Member, _stage.Center + distance * math.normalize(new float2(-1f, 1f))), (Other, _stage.Center + new float2(0.9f, -0.9f)));
            var place = Sim.EntityManager.GetComponentData<LocalTransform>(BodyOf(Member)).Position.xy;
            var from = Sim.EntityManager.GetComponentData<LocalTransform>(_stage.Hero).Position.xy;
            Assert.That(math.distance(place, from), Is.EqualTo(distance).Within(0.02f), "precondition: it lies where it was put");

            HoverBody(Member);

            if (isInside)
            {
                AssertLit(Member);
            }
            else
            {
                AssertDark("out of the slot's reach");
            }

            Assert.That(RaisedBy(slot), Is.EqualTo(isInside ? Member : Other), "whom the key raises");
        }

        /// <summary>Waiting doesn't cure a wrong weapon and the key refuses, so the resurrection lights nobody.</summary>
        [Test]
        public void WrongWeapon_Dark()
        {
            Clear(ScrollSlot);
            LightUp();

            HoldSword();
            Draw();

            AssertDark("the resurrection needs a wand");
            Assert.That(RaisedBy(RaiseSlot), Is.EqualTo(Entity.Null), "and its key raises nobody");
        }

        /// <summary>The scroll needs no weapon: its own reach alone decides then.</summary>
        [Test]
        public void WrongWeapon_OnlyTheScrollsReachIsLit()
        {
            HoldSword();
            _stage.Fall((Member, _far), (Other, _near));

            HoverBody(Member);
            AssertDark("in the resurrection's reach only");

            HoverBody(Other);
            AssertLit(Other);
        }

        /// <summary>
        /// The key is judged from where the simulation has the character, and what is drawn trails it by up to a tick: the light
        /// goes by the first.
        /// </summary>
        [Test]
        public void UserSteppedIntoReach_LitBeforeItIsDrawnThere()
        {
            var place = new float2(1f, 9f);
            _stage.Fall((Member, place));
            HoverBody(Member);
            AssertDark("out of reach");

            Sim.Teleport(_stage.Hero, new float2(4.8f, 6.2f));
            Sim.Tick();
            Draw(0f);

            Assert.That(_stage.Bar.Units.TryGetViewPosition(_stage.Hero, out var feet), Is.True, "precondition: drawn");
            float radius = Sim.EntityManager.GetComponentData<BodyRadius>(_stage.Hero).Value;
            Assert.That(math.distance(_stage.Bar.Projection.ToLocal(feet), place) - radius, Is.GreaterThan(ReviveContent.Range), "precondition: still drawn out of reach");
            Assert.That(math.distance(Sim.LocalPosition(_stage.Hero), place) - radius, Is.LessThan(ReviveContent.Range), "precondition: in reach");
            AssertLit(Member);
        }

        [Test]
        public void SkillOnCooldown_Lit()
        {
            Clear(ScrollSlot);
            _stage.Cool(RaiseSlot, 1000);

            LightUp();
        }

        [Test]
        public void NoMana_Lit()
        {
            Clear(ScrollSlot);
            Sim.SetMana(_stage.Hero, 0);

            LightUp();

            Assert.That(Sim.EntityManager.GetComponentData<Mana>(_stage.Hero).Current, Is.LessThan(ReviveContent.ManaCost), "precondition: still too little");
        }

        [Test]
        public void GettingUp_Dark()
        {
            LightUp();
            var view = _stage.FallenView(Member);

            Sim.Queue(new ReviveRequest { Character = Member, Percent = 30 });
            Sim.Tick();
            Draw();

            Assert.That(_stage.FallenView(Member), Is.SameAs(view), "precondition: its body still lies");
            AssertDark("nothing can raise it any more");
            Assert.That(view.Material, Is.SameAs(view.OwnMaterial));
        }

        [Test]
        public void CursorLeaves_OwnMaterialBack()
        {
            LightUp();
            var view = _stage.FallenView(Member);

            _stage.PointAt(_stage.Center + new float2(3f, -3f));
            Draw();

            AssertDark("the cursor left");
            Assert.That(view.Renderers.Select(renderer => renderer.sharedMaterial), Is.All.SameAs(view.OwnMaterial));
        }

        [Test]
        public void BodyGone_OwnMaterialBack()
        {
            LightUp();
            var view = _stage.FallenView(Member);

            Sim.Rejoin(Sim.EntityManager.GetComponentData<GroupMember>(Member).Group);
            Draw();

            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition: no body lies");
            AssertDark("the body is gone");
            Assert.That(view.Material, Is.SameAs(view.OwnMaterial), "in the pool");
        }

        [Test]
        public void AnotherGroupWatched_OwnMaterialBack()
        {
            LightUp();
            var view = _stage.FallenView(Member);
            var strangers = Sim.CreateGroup(Sim.Hire("stranger", "warrior"));
            Sim.SendGroup(strangers, "cellar");

            Sim.Observe(strangers);
            Draw();

            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition: the body lies in another location");
            AssertDark("nobody watches it");
            Assert.That(view.Material, Is.SameAs(view.OwnMaterial), "in the pool");
        }

        /// <summary>It fell under the cursor in this very tick: the blow's flash first, then the light.</summary>
        [Test]
        public void Flash_Wins_ThenTheLightIsBack()
        {
            var view = FallUnderCursor();
            Assert.That(view.Flash, Is.EqualTo(FlashKind.Character), "precondition: it flashes");

            Draw(0.01f);

            Assert.That(_highlight.Shown, Is.EqualTo(Member), "named already");
            Assert.That(view.Material, Is.SameAs(_flashes.Of(FlashKind.Character, 0)), "the flash wins");

            Draw();
            Assert.That(view.Flash, Is.Null, "precondition: the flash is over");
            AssertLit(Member);
        }

        [Test]
        public void Sync_BodyLit_NoAllocation()
        {
            LightUp();

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());

            AssertLit(Member);
        }

        [Test]
        public void Sync_CursorOnNoBody_NoAllocation()
        {
            LightUp();
            _stage.PointAt(_stage.Center + new float2(3f, -3f));
            Draw();
            Assert.That(_stage.Bar.Bodies.Count, Is.EqualTo(1), "precondition: a body is drawn");

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());

            AssertDark("the cursor is elsewhere");
        }

        [Test]
        public void Sync_NoBodies_NoAllocation()
        {
            Assert.That(_stage.Bar.Bodies.Count, Is.Zero, "precondition");

            Assert.That(() => _highlight.Sync(), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The member lies near under the cursor, lit.</summary>
        private void LightUp()
        {
            _stage.Fall((Member, _near));
            HoverBody(Member);
            AssertLit(Member);
        }

        /// <summary>The member falls near and a frame is drawn, the first of its fall; the cursor is on it from the next one on.</summary>
        private UnitView FallUnderCursor()
        {
            Sim.Teleport(Member, _near);
            Sim.RequestDamage(Member, 100000);
            Sim.Tick();
            Draw();
            var view = _stage.FallenView(Member);
            // 20 pixels up of the frame: on the figure while it still stands and once it lies.
            _stage.Orders.Hover(Rig.ToScreen(view.Position + new Vector3(0f, 20f / 128f, 0f)));
            return view;
        }

        private void HoldSword()
        {
            Sim.Equip(_stage.Hero, "iron_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
        }

        /// <summary>
        /// Whom a press of the slot's key raises, the cursor where it is: what the key sends goes through real ticks until a body
        /// begins to get up; none when no cast could still land.
        /// </summary>
        private Entity RaisedBy(int slot)
        {
            var seen = Sim.EntityManager.GetBuffer<SkillBarSlot>(_stage.Hero, true)[slot];
            Sim.EnableSystem<CharacterDecisionSystem>();
            Sim.Queue(new UseSkillBarSlotRequest { Character = _stage.Hero, Slot = slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = _stage.Aiming.AimAtUnit(seen) });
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

        private void AssertLit(Entity member)
        {
            Assert.That(_highlight.Shown, Is.EqualTo(member), "lit");
            var view = _stage.FallenView(member);
            Assert.That(view.Material, Is.Not.SameAs(view.OwnMaterial), "in the light's material");
            Assert.That(view.Renderers.Select(renderer => renderer.sharedMaterial), Is.All.SameAs(view.Material), "with its gear");
            string name = Sim.EntityManager.GetComponentData<CharacterName>(member).Value.ToString();
            Assert.That(Names().Select(text => text.text), Is.EqualTo(new[] { name }));
        }

        private void AssertDark(string why)
        {
            Assert.That(_highlight.Shown, Is.EqualTo(Entity.Null), why);
            Assert.That(Names(), Is.Empty, "no name");
        }

        /// <summary>The names on the field; nothing else in the stage writes text there.</summary>
        private TextMeshPro[] Names()
        {
            return Rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>();
        }
    }
}
