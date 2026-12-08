using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// Equipment drawn on characters: the unit views of a test world drawn with a catalog of the shipped warrior and rat
    /// and generated gear looks for the test content's items (as long as the warrior's clips unless a test says otherwise).
    /// </summary>
    public sealed class UnitLayersTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        private readonly EquipmentLayout _layout = default;

        private readonly List<Object> _created = new List<Object>();
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private ContentCatalog _catalog = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitLayers _layers = null!;
        private Bodies _bodies = null!;
        private UnitViews _views = null!;
        private BodyLook _warrior = null!;
        private Entity _hero;
        private Entity _group;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            Assert.That(_rig.Assets.TryGetClass(new ContentId("warrior"), out var warrior), Is.True);
            Assert.That(_rig.Assets.TryGetEnemy(new ContentId("rat"), out var rat), Is.True);
            _warrior = warrior!.Look;
            _catalog = Track(ScriptableObject.CreateInstance<ContentCatalog>());
            _catalog.Assets.Add(warrior);
            _catalog.Assets.Add(rat!);
            AddItem("rusty_sword", EquipmentType.OneHandedWeapon, withOffHand: true);
            AddItem("iron_sword", EquipmentType.OneHandedWeapon, withOffHand: true);
            AddItem("great_axe", EquipmentType.TwoHandedWeapon);
            AddItem("wooden_shield", EquipmentType.Shield);
            AddItem("leather_cap", EquipmentType.Helmet);
            // Without a look.
            var bare = Track(ScriptableObject.CreateInstance<ItemAsset>());
            bare.name = "iron_helmet";
            bare.Equipment = EquipmentType.Helmet;
            _catalog.Assets.Add(bare);
            // A walk one frame shorter than the warrior's.
            var shortWalk = AddItem("long_sword", EquipmentType.OneHandedWeapon);
            shortWalk.Look.Worn.Walk = _rig.CreateClip(_warrior.Walk.Front.Length - 1);

            var assets = new ContentAssetIndex(_catalog);
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _layers = new UnitLayers(assets, _rig.Config);
            var animator = new UnitAnimator(_rig.Config, _layers);
            var factory = new UnitViewFactory(_rig.Scene, _rig.Config, _projection);
            var corpses = new Corpses(_sim.World, _watched, factory, _clock, animator, _layers, _rig.Config);
            var looks = new UnitLooks(assets, _rig.Config);
            _bodies = new Bodies(_sim.World, _watched, _clock, factory, looks, _layers, animator, _rig.Destroyer);
            _views = new UnitViews(_sim.World, _watched, _projection, _clock, factory, looks, _layers, animator, corpses, _bodies, _rig.Config, _rig.Destroyer);

            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _views?.Dispose();
            _bodies?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
            _views = null!;
            _bodies = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void EquippedItems_DrawnOnTheirLayers()
        {
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));

            DrawAtAlpha(1f);

            AssertShows(_hero, UnitLayer.MainHand, Item("great_axe").Look.Worn.Idle);
            AssertShows(_hero, UnitLayer.OffHand, Item("wooden_shield").Look.Worn.Idle);
            AssertShows(_hero, UnitLayer.Helmet, Item("leather_cap").Look.Worn.Idle);
            Assert.That(Renderer(_hero, UnitLayer.MainHand).color, Is.EqualTo(Item("great_axe").Look.Tint));
            Assert.That(Renderer(_hero, UnitLayer.MainHand).sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));
            Assert.That(Renderer(_hero, UnitLayer.MainHand).transform.parent, Is.SameAs(ViewFor(_hero).Layers), "mirrored with the body");
        }

        [Test]
        public void EmptySlot_LayerHidden()
        {
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));

            DrawAtAlpha(1f);

            foreach (var layer in new[] { UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots })
            {
                Assert.That(Renderer(_hero, layer).enabled, Is.False, layer.ToString());
            }

            Assert.That(Renderer(_hero, UnitLayer.Helmet).enabled, Is.True);
            Assert.That(Renderer(_hero, UnitLayer.Body).enabled, Is.True);
        }

        [Test]
        public void ItemWithoutLook_LayerHidden()
        {
            _sim.Equip(_hero, "iron_helmet", _layout.SlotOf(EquipmentSlotKind.Helmet));

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.Helmet).enabled, Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Layers_PlayTheBodysFrame()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            // Local -y goes right and down the screen: front right, unmirrored.
            StepHero(new float2(0f, -0.25f), 1);
            var view = ViewFor(_hero);
            var sword = Item("rusty_sword").Look.Worn;
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: walking");
            float start = view.ClipStart;
            for (int i = 0; i < _warrior.Walk.Front.Length; i++)
            {
                _views.Sync(start + (i + 0.5f) / _warrior.Walk.FramesPerSecond);
                Assert.That(view.Body.sprite, Is.SameAs(_warrior.Walk.Front[i]), $"precondition: body walk frame {i}");
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sprite, Is.SameAs(sword.Walk.Front[i]), $"walk frame {i}");
            }

            // A swing at a rat up the local y: back left, the attack clip's back frames.
            var rat = _sim.SpawnEnemy("rat", "field", _sim.LocalPosition(_hero) + new float2(0f, 2f));
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("slash"), Target = rat, StartTick = tick, ImpactTick = tick + 4 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            float swingStart = _now + 1f;
            DrawAt(swingStart);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Attack), "precondition: attacking");
            Assert.That(view.Facing, Is.EqualTo(Facing.BackLeft), "precondition: facing the rat");
            var seen = new HashSet<int>();
            for (float time = swingStart; view.Clip == UnitClip.Attack; time += 0.01f)
            {
                _views.Sync(time);
                if (view.Clip != UnitClip.Attack)
                {
                    break;
                }

                int frame = view.Frame;
                seen.Add(frame);
                Assert.That(view.Body.sprite, Is.SameAs(_warrior.Attack.Back[frame]), "precondition: the body's attack frame");
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sprite, Is.SameAs(sword.Attack.Back[frame]), $"attack frame {frame}");
            }

            Assert.That(seen, Has.Count.EqualTo(_warrior.Attack.Front.Length), "every attack frame was checked");
        }

        [Test]
        public void FacingBack_UsesBackLayerOrder()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            AssertOrder(_rig.Config.FrontLayerOrder);
            Assert.That(Renderer(_hero, UnitLayer.OffHand).sortingOrder, Is.GreaterThan(Renderer(_hero, UnitLayer.Body).sortingOrder), "the shield in front of a body facing the viewer");

            // Local +x goes right and up the screen.
            StepHero(new float2(0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.BackRight), "precondition: facing away");

            AssertOrder(_rig.Config.BackLayerOrder);
            Assert.That(Renderer(_hero, UnitLayer.OffHand).sortingOrder, Is.LessThan(Renderer(_hero, UnitLayer.Body).sortingOrder), "the shield behind a body facing away");
            Assert.That(Item("wooden_shield").Look.Worn.Walk.Back, Has.Member(Renderer(_hero, UnitLayer.OffHand).sprite));
        }

        /// <summary>
        /// The shipped orders (Yura, 2026-12-08): facing the viewer, the shield is drawn in front of the body and every
        /// armor piece, under the main hand.
        /// </summary>
        [Test]
        public void FacingFront_ShieldOverBody()
        {
            DrawArmedWithShippedOrders();
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.FrontRight), "precondition: facing the viewer");

            int shield = Renderer(_hero, UnitLayer.OffHand).sortingOrder;
            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Helmet })
            {
                Assert.That(shield, Is.GreaterThan(Renderer(_hero, layer).sortingOrder), $"the shield over {layer}");
            }

            Assert.That(Renderer(_hero, UnitLayer.MainHand).sortingOrder, Is.GreaterThan(shield), "the main hand on top");
        }

        /// <summary>The shipped orders: facing away, the shield is drawn behind the body, the main hand still on top.</summary>
        [Test]
        public void FacingBack_ShieldUnderBody()
        {
            DrawArmedWithShippedOrders();

            // Local +x goes right and up the screen.
            StepHero(new float2(0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.BackRight), "precondition: facing away");

            int shield = Renderer(_hero, UnitLayer.OffHand).sortingOrder;
            Assert.That(shield, Is.LessThan(Renderer(_hero, UnitLayer.Body).sortingOrder), "the shield under the body");
            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Helmet })
            {
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sortingOrder, Is.GreaterThan(Renderer(_hero, layer).sortingOrder), $"the main hand over {layer}");
            }
        }

        [Test]
        public void OrderNamingAnUnknownLayer_LogsAnError_SkipsIt()
        {
            var order = (UnitLayer[])_rig.Config.FrontLayerOrder.Clone();
            order[^1] = (UnitLayer)99;
            _rig.Config.FrontLayerOrder = order;
            LogAssert.Expect(LogType.Error, new Regex("FrontLayerOrder"));
            var layers = new UnitLayers(_rig.Assets, _rig.Config);
            var factory = new UnitViewFactory(_rig.Scene, _rig.Config, _projection);
            // Under the rig's view root, destroyed with it.
            var view = factory.Create();

            Assert.DoesNotThrow(() => layers.Order(view, Facing.FrontRight));

            Assert.That(view.Renderers[(int)order[1]].sortingOrder, Is.EqualTo(1), "the known layers are still sorted");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void SameOrderBothFacings_TurnWritesNoSorting()
        {
            // One order for both facings.
            _rig.Config.BackLayerOrder = (UnitLayer[])_rig.Config.FrontLayerOrder.Clone();
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            int written = _layers.SortingWrites;
            Assert.That(written, Is.GreaterThan(0), "precondition: a new view's layers were sorted");

            StepHero(new float2(0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.BackRight), "precondition: turned to facing away");

            Assert.That(_layers.SortingWrites, Is.EqualTo(written), "no layer's sorting changed, so none was written");
            AssertOrder(_rig.Config.BackLayerOrder);
            Assert.That(Item("rusty_sword").Look.Worn.Walk.Back, Has.Member(Renderer(_hero, UnitLayer.MainHand).sprite), "the back frames are still drawn");
        }

        [Test]
        public void OtherOrderFacingBack_WritesTheChangedSortings()
        {
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            int written = _layers.SortingWrites;
            var front = _rig.Config.FrontLayerOrder;
            var back = _rig.Config.BackLayerOrder;
            int changed = 0;
            for (int i = 0; i < front.Length; i++)
            {
                changed += System.Array.IndexOf(back, front[i]) != i ? 1 : 0;
            }

            Assert.That(changed, Is.GreaterThan(0), "precondition: the test orders differ");

            StepHero(new float2(0.25f, 0f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.BackRight), "precondition: turned to facing away");

            Assert.That(_layers.SortingWrites - written, Is.EqualTo(changed), "only the layers whose place changed");
            AssertOrder(back);
        }

        [Test]
        public void FieldEquip_RedrawsLayer()
        {
            DrawAtAlpha(1f);
            Assert.That(Renderer(_hero, UnitLayer.MainHand).enabled, Is.False, "precondition: nothing in hand");
            _sim.Give(_hero, "rusty_sword", 1);
            var inventory = _sim.InventoryOf(_hero);
            int slot = InventorySlotOf(inventory, "rusty_sword");

            // Moves inside one character work in a location; the move runs one tick.
            _sim.MoveItem(inventory, slot, _sim.EquipmentOf(_hero), _layout.SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(_sim.SeenItem(_sim.EquipmentOf(_hero), _layout.SlotOf(EquipmentSlotKind.MainHand)), Is.EqualTo(new ContentId("rusty_sword")), "precondition: equipped");
            DrawAtAlpha(1f);

            AssertShows(_hero, UnitLayer.MainHand, Item("rusty_sword").Look.Worn.Idle);

            // And off again: the layer hides.
            _sim.MoveItem(_sim.EquipmentOf(_hero), _layout.SlotOf(EquipmentSlotKind.MainHand), inventory, slot);
            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.MainHand).enabled, Is.False);
        }

        [Test]
        public void PooledView_OtherCharacter_ShowsItsGear()
        {
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            var heroObject = ParkHeroView();

            var third = _sim.Hire("third", "warrior");
            _sim.Equip(third, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(third), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(third).Root, Is.SameAs(heroObject), "precondition: the hero's pooled view was taken");
            Assert.That(Renderer(third, UnitLayer.MainHand).enabled, Is.False, "no stale axe");
            AssertShows(third, UnitLayer.Helmet, Item("leather_cap").Look.Worn.Idle);
        }

        [Test]
        public void Enemy_NoGearLayers()
        {
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            var heroObject = ParkHeroView();

            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            Assert.That(ViewFor(rat).Root, Is.SameAs(heroObject), "precondition: the hero's pooled view was taken");
            foreach (var layer in new[] { UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Helmet, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots })
            {
                Assert.That(Renderer(rat, layer).enabled, Is.False, layer.ToString());
            }
        }

        [Test]
        public void UnchangedEquipment_NotReread()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            DrawAtAlpha(1f);
            int applied = _layers.AppliedCount;
            Assert.That(applied, Is.EqualTo(1), "precondition: applied once for the new view");

            _sim.Tick(3);
            DrawAtAlpha(1f);
            DrawAtAlpha(0.5f);

            Assert.That(_layers.AppliedCount, Is.EqualTo(applied));
            AssertShows(_hero, UnitLayer.MainHand, Item("rusty_sword").Look.Worn.Idle);
        }

        [Test]
        public void OffHandWeapon_UsesOffHandLook()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.OffHand));

            DrawAtAlpha(1f);

            var ironSword = Item("iron_sword").Look;
            AssertShows(_hero, UnitLayer.MainHand, Item("rusty_sword").Look.Worn.Idle);
            AssertShows(_hero, UnitLayer.OffHand, ironSword.OffHand.Idle);
            Assert.That(ironSword.Worn.Idle.Front, Has.No.Member(Renderer(_hero, UnitLayer.OffHand).sprite));
        }

        [Test]
        public void GearWithFewerFrames_LayerHidden()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.Equip(_hero, "long_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(other, "long_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            LogAssert.Expect(LogType.Warning, new Regex("long_sword.*Walk"));

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.MainHand).enabled, Is.False);
            Assert.That(Renderer(other, UnitLayer.MainHand).enabled, Is.False);
            AssertShows(_hero, UnitLayer.Helmet, Item("leather_cap").Look.Worn.Idle);
            // Logged once, though two characters wear it.
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>
        /// The hero's solo group is wiped out, so the hero lies as a body until Rejoin (Yura, 2026-12-08), its gear with
        /// it and nothing fading; Rejoin gives the body's view back to the pool whole.
        /// </summary>
        [Test]
        public void Body_LiesWithItsGear_NoFade_ViewRestoredInThePool()
        {
            // Another group watched in the field, as a player would watch it while the hero lies there.
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            DrawAtAlpha(1f);
            var tint = Item("great_axe").Look.Tint;

            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            float diedAt = _now + 1f;
            DrawAt(diedAt);
            Assert.That(_views.CorpseCount, Is.EqualTo(0), "precondition: no corpse");
            var body = BodyViewOf(_hero);
            var axe = body.Renderers[(int)UnitLayer.MainHand];
            Assert.That(Item("great_axe").Look.Worn.Die.Front, Has.Member(axe.sprite), "the axe falls with the body");

            float dieSeconds = _warrior.Die.Front.Length / _warrior.Die.FramesPerSecond;
            _views.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 1f);
            Assert.That(axe.enabled, Is.True, "still lying with the body");
            Assert.That(axe.color, Is.EqualTo(tint), "no fade");

            _sim.Rejoin(_group);
            DrawAtAlpha(1f);
            Assert.That(body.Root.activeSelf, Is.False, "precondition: back in the pool");
            Assert.That(axe.enabled, Is.False, "the pool's view shows no gear");
            Assert.That(axe.color, Is.EqualTo(Color.white), "and its color is whole again");
        }

        /// <summary>A body draws no off hand (a shield or an off-hand weapon would stand upright over it), facing either way, while it falls and lies.</summary>
        [TestCase(false, "wooden_shield")]
        [TestCase(true, "wooden_shield")]
        [TestCase(false, "iron_sword")]
        [TestCase(true, "iron_sword")]
        public void Body_OffHandLayerHidden(bool isBackFacing, string offHand)
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, offHand, _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            if (isBackFacing)
            {
                StepHero(new float2(0.25f, 0f), 2);
                Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.BackRight), "precondition: facing away");
            }

            Assert.That(Renderer(_hero, UnitLayer.OffHand).enabled, Is.True, $"precondition: the {offHand} is drawn");

            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            float diedAt = _now + 1f;
            DrawAt(diedAt);
            var body = BodyViewOf(_hero);
            if (isBackFacing)
            {
                Assert.That(body.Facing, Is.EqualTo(Facing.BackRight), "falls facing away, as the hero faced");
            }

            Assert.That(body.Renderers[(int)UnitLayer.OffHand].enabled, Is.False, $"{offHand} hidden on the body");
            Assert.That(body.Renderers[(int)UnitLayer.MainHand].enabled, Is.True, "the rest of the gear stays");

            float dieSeconds = _warrior.Die.Front.Length / _warrior.Die.FramesPerSecond;
            _views.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 1f);
            Assert.That(body.Renderers[(int)UnitLayer.OffHand].enabled, Is.False, "still hidden while it lies");
        }

        /// <summary>The dying hero's unit view goes back to the pool whole (its body has a view of its own): the next unit to take it shows its off hand.</summary>
        [Test]
        public void PooledView_AfterBody_ShowsOffHand()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            DrawAtAlpha(1f);
            var heroObject = ViewFor(_hero).Root;
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            DrawAt(_now + 1f);
            Assert.That(BodyViewOf(_hero).Renderers[(int)UnitLayer.OffHand].enabled, Is.False, "precondition: the body draws no off hand");
            Assert.That(heroObject.activeSelf, Is.False, "precondition: the hero's unit view is back in the pool");

            var third = _sim.Hire("third", "warrior");
            _sim.Equip(third, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.SendGroup(_sim.CreateGroup(third), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(third).Root, Is.SameAs(heroObject), "precondition: the hero's unit view was taken");
            AssertShows(third, UnitLayer.OffHand, Item("wooden_shield").Look.Worn.Idle);
            Assert.That(Renderer(third, UnitLayer.OffHand).color, Is.EqualTo(Item("wooden_shield").Look.Tint));
        }

        /// <summary>
        /// The test rig takes the shipped config's layer orders, the hero holds a sword and a shield, and it is drawn
        /// standing (facing the viewer).
        /// </summary>
        private void DrawArmedWithShippedOrders()
        {
            var shipped = new ShippedPresentation().LoadConfig();
            Assert.That(shipped, Is.Not.Null, "the shipped presentation config");
            _rig.Config.FrontLayerOrder = (UnitLayer[])shipped.FrontLayerOrder.Clone();
            _rig.Config.BackLayerOrder = (UnitLayer[])shipped.BackLayerOrder.Clone();
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
        }

        /// <summary>
        /// A second group (the watched one) in the field, then the hero's group recalled: the hero's view goes back to the
        /// pool while the watched location stays; the hero's view object.
        /// </summary>
        private GameObject ParkHeroView()
        {
            var watcher = _sim.Hire("watcher", "warrior");
            var watcherGroup = _sim.CreateGroup(watcher);
            _sim.SendGroup(watcherGroup, "field");
            _sim.Observe(watcherGroup);
            DrawAtAlpha(1f);
            var heroObject = ViewFor(_hero).Root;

            _sim.Recall(_group);
            DrawAtAlpha(1f);
            Assert.That(heroObject.activeSelf, Is.False, "precondition: the hero's view is in the pool");
            return heroObject;
        }

        private ItemAsset AddItem(string key, EquipmentType type, bool withOffHand = false)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemAsset>());
            item.name = key;
            item.Kind = ItemKind.Equipment;
            item.Equipment = type;
            item.Look.Worn = CreateClips();
            if (withOffHand)
            {
                item.Look.OffHand = CreateClips();
            }

            item.Look.Tint = new Color(0.9f, 0.8f, 0.7f, 0.9f);
            _catalog.Assets.Add(item);
            return item;
        }

        /// <summary>Generated gear clips as long as the warrior's.</summary>
        private GearClips CreateClips()
        {
            return new GearClips
            {
                Idle = _rig.CreateClip(_warrior.Idle.Front.Length),
                Walk = _rig.CreateClip(_warrior.Walk.Front.Length),
                Attack = _rig.CreateClip(_warrior.Attack.Front.Length),
                Die = _rig.CreateClip(_warrior.Die.Front.Length),
            };
        }

        private ItemAsset Item(string key)
        {
            foreach (var asset in _catalog.Assets)
            {
                if (asset.name == key)
                {
                    return (ItemAsset)asset;
                }
            }

            throw new AssertionException($"No item '{key}'.");
        }

        private int InventorySlotOf(Pit.Sim.Items.ItemContainerRef inventory, string itemKey)
        {
            for (int slot = 0; slot < 100; slot++)
            {
                if (_sim.SeenItem(inventory, slot) == new ContentId(itemKey))
                {
                    return slot;
                }
            }

            throw new AssertionException($"No '{itemKey}' in the inventory.");
        }

        private void AssertShows(Entity unit, UnitLayer layer, SpriteClip clip)
        {
            var renderer = Renderer(unit, layer);
            Assert.That(renderer.enabled, Is.True, $"{layer} shown");
            Assert.That(clip.Front, Has.Member(renderer.sprite), $"{layer} plays the clip");
        }

        private void AssertOrder(UnitLayer[] order)
        {
            for (int i = 0; i < order.Length; i++)
            {
                Assert.That(Renderer(_hero, order[i]).sortingOrder, Is.EqualTo(i), order[i].ToString());
            }
        }

        private SpriteRenderer Renderer(Entity unit, UnitLayer layer)
        {
            var renderer = ViewFor(unit).Layers.Find(layer.ToString()).GetComponent<SpriteRenderer>();
            Assert.That(renderer, Is.SameAs(ViewFor(unit).Renderers[(int)layer]));
            return renderer;
        }

        /// <summary>The view of the character's body, drawn by the bodies.</summary>
        private UnitView BodyViewOf(Entity character)
        {
            var body = _sim.EntityManager.GetComponentData<Fallen>(character).Body;
            Assert.That(_bodies.TryGetView(body, out var view), Is.True, $"{character} lies as a body with a view");
            return view!;
        }

        private UnitView ViewFor(Entity unit)
        {
            Assert.That(_views.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        /// <summary>Moves the hero by a step per tick (teleported: the AI is off), drawing each tick halfway in.</summary>
        private void StepHero(float2 step, int ticks)
        {
            for (int i = 0; i < ticks; i++)
            {
                _sim.Teleport(_hero, _sim.LocalPosition(_hero) + step);
                _sim.Tick();
                DrawAtAlpha(0.5f);
            }
        }

        private void DrawAt(float time)
        {
            _now = time;
            _watched.Refresh();
            _clock.Observe(time);
            _views.Sync(time);
        }

        private void DrawAtAlpha(float alpha)
        {
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _views.Sync(_now + alpha * TickSeconds);
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
