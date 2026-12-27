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
    /// Equipment and appearance drawn on characters: the unit views of a test world drawn with a catalog of the shipped
    /// warrior and rat, generated gear looks for the test content's items, and an appearance asset whose male body is the
    /// warrior's look and whose female body, hairstyles (two per body) and beard are generated, every one of them for each of
    /// <see cref="_sets"/> (all as long as the warrior's clips unless a test says otherwise). Every character is hired with a set look (male, hair_short, no beard,
    /// skin_light unless a test says otherwise).
    /// </summary>
    public sealed class UnitLayersTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        private readonly EquipmentLayout _layout = default;
        // The sets the test content is held in; in the others a body stands as OneHanded.
        private readonly WeaponSet[] _sets = { WeaponSet.OneHanded, WeaponSet.Dual, WeaponSet.TwoHanded };
        private readonly Color _poisonTint = new Color(0.5f, 0.75f, 1f);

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
        private SwingClip _strike = null!;
        private BodyLook _female = null!;
        private AppearanceAsset _appearance = null!;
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
            _strike = _warrior.SwingOf(SwingMotion.Strike)!;
            _catalog = Track(ScriptableObject.CreateInstance<ContentCatalog>());
            _catalog.Assets.Add(warrior);
            _catalog.Assets.Add(rat!);
            AddItem("rusty_sword", EquipmentType.OneHandedWeapon, withOffHand: true, WeaponType.OneHandedSword);
            AddItem("iron_sword", EquipmentType.OneHandedWeapon, withOffHand: true, WeaponType.OneHandedSword);
            AddItem("great_axe", EquipmentType.TwoHandedWeapon, weapon: WeaponType.TwoHandedAxe);
            AddItem("wooden_shield", EquipmentType.Shield, weapon: WeaponType.Shield);
            AddItem("leather_cap", EquipmentType.Helmet);
            AddItem("cloth_armor", EquipmentType.Armor);
            AddItem("cloth_cloak", EquipmentType.Cloak).Look.Over = CreateSets();
            // Without a look.
            var bare = Track(ScriptableObject.CreateInstance<ItemAsset>());
            bare.name = "iron_helmet";
            bare.Equipment = EquipmentType.Helmet;
            _catalog.Assets.Add(bare);
            // A walk one frame shorter than the warrior's.
            var shortWalk = AddItem("long_sword", EquipmentType.OneHandedWeapon, weapon: WeaponType.OneHandedSword);
            Worn(shortWalk).Walk = _rig.CreateClip(_warrior.Walk.Frames.Length - 1);
            AddAppearance();
            var poison = Track(ScriptableObject.CreateInstance<EffectAsset>());
            poison.name = "poison";
            poison.HolderTint = _poisonTint;
            _catalog.Assets.Add(poison);

            var assets = new ContentAssetIndex(_catalog);
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _layers = new UnitLayers(assets, _rig.Config, _rig.Settings);
            var animator = new UnitAnimator(_rig.Config, _layers);
            var looks = new UnitLooks(assets, _rig.Config);
            _views = _rig.CreateUnitViews(_sim, _watched, _clock, _projection, out _bodies, looks, _layers, animator, assets);

            _hero = Hire("hero");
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

            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("great_axe"), WeaponSet.TwoHanded).Idle);
            AssertShows(_hero, UnitLayer.OffHand, Worn(Item("wooden_shield"), WeaponSet.TwoHanded).Idle);
            AssertShows(_hero, UnitLayer.Helmet, Worn(Item("leather_cap"), WeaponSet.TwoHanded).Idle);
            Assert.That(Renderer(_hero, UnitLayer.MainHand).color, Is.EqualTo(Item("great_axe").Look.Tint));
            Assert.That(Renderer(_hero, UnitLayer.MainHand).sortingLayerName, Is.EqualTo(_rig.Config.UnitLayer));
            Assert.That(Renderer(_hero, UnitLayer.MainHand).transform.parent, Is.SameAs(ViewFor(_hero).Layers), "mirrored with the body");
        }

        [Test]
        public void Choose_IsWhatIsApplied_CountsNoApply()
        {
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "cloth_cloak", _layout.SlotOf(EquipmentSlotKind.Cloak));
            DrawAtAlpha(1f);
            var view = ViewFor(_hero);
            int applied = _layers.AppliedCount;

            var chosen = _layers.Choose(new DrawnBody(view.Look!, WeaponSet.TwoHanded), _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true).AsNativeArray().AsReadOnlySpan(), view.Appearance);

            Assert.That(chosen[(int)UnitLayer.CloakOver].Clips, Is.Not.Null, "precondition: something is chosen");
            foreach (var layer in _rig.Config.LayerOrder)
            {
                Assert.That(view.LayerClips[(int)layer], Is.SameAs(chosen[(int)layer].Clips), layer.ToString());
            }

            Assert.That(_layers.AppliedCount, Is.EqualTo(applied));
        }

        [Test]
        public void EmptySlot_LayerHidden()
        {
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));

            DrawAtAlpha(1f);

            foreach (var layer in new[] { UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Cloak, UnitLayer.CloakOver })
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
            // Local -y goes right and down the screen: facing right, unmirrored.
            StepHero(new float2(0f, -0.25f), 1);
            var view = ViewFor(_hero);
            var sword = Worn(Item("rusty_sword"));
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Walk), "precondition: walking");
            float start = view.ClipStart;
            for (int i = 0; i < _warrior.Walk.Frames.Length; i++)
            {
                _views.Sync(start + (i + 0.5f) / _warrior.Walk.FramesPerSecond);
                Assert.That(view.Body.sprite, Is.SameAs(_warrior.Walk.Frames[i]), $"precondition: body walk frame {i}");
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sprite, Is.SameAs(sword.Walk.Frames[i]), $"walk frame {i}");
            }

            // A swing at a rat up the local y: facing left, mirrored, the same frames.
            var rat = _sim.SpawnEnemy("rat", "field", _sim.LocalPosition(_hero) + new float2(0f, 2f));
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("slash"), Target = rat, StartTick = tick, ImpactTick = tick + 4 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            float swingStart = _now + 1f;
            DrawAt(swingStart);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing), "precondition: attacking");
            Assert.That(view.Facing, Is.EqualTo(Facing.Left), "precondition: facing the rat");
            var seen = new HashSet<int>();
            for (float time = swingStart; view.Clip == UnitClip.Swing; time += 0.01f)
            {
                _views.Sync(time);
                if (view.Clip != UnitClip.Swing)
                {
                    break;
                }

                int frame = view.Frame;
                seen.Add(frame);
                Assert.That(view.Body.sprite, Is.SameAs(_strike.Clip.Frames[frame]), "precondition: the body's attack frame");
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sprite, Is.SameAs(sword.SwingOf(SwingMotion.Strike)!.Frames[frame]), $"attack frame {frame}");
            }

            Assert.That(seen, Has.Count.EqualTo(_strike.Clip.Frames.Length), "every attack frame was checked");
        }

        /// <summary>
        /// The shipped order (Yura, 2026-12-08): units are drawn from the front only, so the shield is drawn in front of
        /// the body and every armor piece, under the main hand, whichever way the character walks; a turn only mirrors.
        /// </summary>
        [Test]
        public void Layers_OneOrder_ShieldAlwaysInFront()
        {
            DrawArmedWithShippedOrder();
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Right), "precondition: a new view faces right");
            AssertOrder(_rig.Config.LayerOrder);
            AssertShieldInFront("facing right");
            int written = _layers.SortingWrites;

            // Local +y goes left and up the screen.
            StepHero(new float2(0f, 0.25f), 2);
            Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left), "precondition: turned left");

            Assert.That(_layers.SortingWrites, Is.EqualTo(written), "a turn writes no sorting");
            AssertOrder(_rig.Config.LayerOrder);
            AssertShieldInFront("walking left and up the screen");
        }

        /// <summary>
        /// The cloak (Yura, 2026-12-08) hangs behind the back: its worn clips on the cloak layer under every other layer,
        /// its over clips on the second cloak layer over the body and the armor, under the helmet and the weapons
        /// [builder]; both with the cloak's tint, by the shipped order.
        /// </summary>
        [Test]
        public void CloakLayers_BehindBodyAndOverArmor()
        {
            _sim.Equip(_hero, "cloth_cloak", _layout.SlotOf(EquipmentSlotKind.Cloak));
            _sim.Equip(_hero, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));
            DrawArmedWithShippedOrder();

            var cloak = Item("cloth_cloak");
            AssertShows(_hero, UnitLayer.Cloak, Worn(cloak).Idle);
            AssertShows(_hero, UnitLayer.CloakOver, Over(cloak).Idle);
            Assert.That(Renderer(_hero, UnitLayer.Cloak).color, Is.EqualTo(cloak.Look.Tint));
            Assert.That(Renderer(_hero, UnitLayer.CloakOver).color, Is.EqualTo(cloak.Look.Tint));
            int behind = Renderer(_hero, UnitLayer.Cloak).sortingOrder;
            int over = Renderer(_hero, UnitLayer.CloakOver).sortingOrder;
            foreach (UnitLayer layer in System.Enum.GetValues(typeof(UnitLayer)))
            {
                if (layer != UnitLayer.Cloak)
                {
                    Assert.That(behind, Is.LessThan(Renderer(_hero, layer).sortingOrder), $"the cloak under {layer}");
                }
            }

            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Boots, UnitLayer.Armor, UnitLayer.Gloves })
            {
                Assert.That(over, Is.GreaterThan(Renderer(_hero, layer).sortingOrder), $"the cloak's shoulders over {layer}");
            }

            foreach (var layer in new[] { UnitLayer.Helmet, UnitLayer.OffHand, UnitLayer.MainHand })
            {
                Assert.That(over, Is.LessThan(Renderer(_hero, layer).sortingOrder), $"the cloak's shoulders under {layer}");
            }
        }

        /// <summary>
        /// Only a cloak draws over clips, on the second cloak layer: a cloak without them shows its worn clips alone, and
        /// another item's over clips are never drawn.
        /// </summary>
        [Test]
        public void ItemWithoutOver_CloakOverHidden()
        {
            Item("cloth_cloak").Look.Over = new GearSets();
            Item("cloth_armor").Look.Over = CreateSets();
            _sim.Equip(_hero, "cloth_cloak", _layout.SlotOf(EquipmentSlotKind.Cloak));
            _sim.Equip(_hero, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));

            DrawAtAlpha(1f);

            AssertShows(_hero, UnitLayer.Cloak, Worn(Item("cloth_cloak")).Idle);
            AssertShows(_hero, UnitLayer.Armor, Worn(Item("cloth_armor")).Idle);
            Assert.That(Renderer(_hero, UnitLayer.CloakOver).enabled, Is.False, "no over clips on the cloak, none drawn for the armor");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OrderNamingAnUnknownLayer_LogsAnError_SkipsIt()
        {
            var order = (UnitLayer[])_rig.Config.LayerOrder.Clone();
            order[^1] = (UnitLayer)99;
            _rig.Config.LayerOrder = order;
            LogAssert.Expect(LogType.Error, new Regex("LayerOrder"));
            var layers = new UnitLayers(_rig.Assets, _rig.Config, _rig.Settings);
            var factory = _rig.CreateUnitViewFactory(_projection);
            // Under the rig's view root, destroyed with it.
            var view = factory.Create();

            Assert.DoesNotThrow(() => layers.Order(view));

            Assert.That(view.Renderers[(int)order[1]].sortingOrder, Is.EqualTo(1), "the known layers are still sorted");
            LogAssert.NoUnexpectedReceived();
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

            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("rusty_sword")).Idle);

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

            var third = Hire("third");
            _sim.Equip(third, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(third), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(third).Root, Is.SameAs(heroObject), "precondition: the hero's pooled view was taken");
            Assert.That(Renderer(third, UnitLayer.MainHand).enabled, Is.False, "no stale axe");
            AssertShows(third, UnitLayer.Helmet, Worn(Item("leather_cap")).Idle);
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
            foreach (var layer in new[] { UnitLayer.MainHand, UnitLayer.OffHand, UnitLayer.Helmet, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Cloak, UnitLayer.CloakOver, UnitLayer.Hair, UnitLayer.Beard })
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
            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("rusty_sword")).Idle);
        }

        [Test]
        public void OffHandWeapon_UsesOffHandLook()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.OffHand));

            DrawAtAlpha(1f);

            var ironSword = Item("iron_sword");
            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("rusty_sword"), WeaponSet.Dual).Idle);
            AssertShows(_hero, UnitLayer.OffHand, OffHand(ironSword, WeaponSet.Dual).Idle);
            Assert.That(Worn(ironSword, WeaponSet.Dual).Idle.Frames, Has.No.Member(Renderer(_hero, UnitLayer.OffHand).sprite));
        }

        [Test]
        public void GearWithFewerFrames_LayerHidden()
        {
            var other = Hire("other");
            _sim.Equip(_hero, "long_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(other, "long_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            LogAssert.Expect(LogType.Warning, new Regex("long_sword.*Walk"));

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.MainHand).enabled, Is.False);
            Assert.That(Renderer(other, UnitLayer.MainHand).enabled, Is.False);
            AssertShows(_hero, UnitLayer.Helmet, Worn(Item("leather_cap")).Idle);
            // Logged once, though two characters wear it.
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A motion's clip of another length than the body's: the piece isn't drawn at all. None at all is no mistake.</summary>
        [Test]
        public void WrongCastLength_NotDrawn_NoneAllowed()
        {
            var cast = _warrior.SwingOf(SwingMotion.Cast);
            Assert.That(cast, Is.Not.Null, "precondition: the body casts");
            Worn(Item("long_sword")).Walk = _rig.CreateClip(_warrior.Walk.Frames.Length);
            Worn(Item("long_sword")).Swings.Add(_rig.CreateSwing(SwingMotion.Cast, cast!.Clip.Frames.Length - 1));
            Assert.That(Worn(Item("leather_cap")).SwingOf(SwingMotion.Cast), Is.Null, "precondition: the cap has no clip");
            _sim.Equip(_hero, "long_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            LogAssert.Expect(LogType.Warning, new Regex("long_sword.*Cast"));

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.MainHand).enabled, Is.False);
            AssertShows(_hero, UnitLayer.Helmet, Worn(Item("leather_cap")).Idle);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The hands choose the clips of the body and of everything on it; a change of weapon in the field shows on the next frame.</summary>
        [Test]
        public void HeldWeapons_ChooseTheSetOfTheWholeFigure()
        {
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            DrawAtAlpha(1f);
            AssertStandsAs(WeaponSet.OneHanded);

            // What the test writes counts as a change only after a tick since the last frame.
            _sim.Tick();
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            DrawAtAlpha(1f);
            AssertStandsAs(WeaponSet.TwoHanded);
            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("great_axe"), WeaponSet.TwoHanded).Idle);

            _sim.Tick();
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.OffHand));
            DrawAtAlpha(1f);
            AssertStandsAs(WeaponSet.Dual);
            AssertShows(_hero, UnitLayer.OffHand, OffHand(Item("iron_sword"), WeaponSet.Dual).Idle);

            void AssertStandsAs(WeaponSet set)
            {
                Assert.That(ViewFor(_hero).Look, Is.SameAs(_appearance.MaleBody.Of(set)), set.ToString());
                AssertShows(_hero, UnitLayer.Helmet, Worn(Item("leather_cap"), set).Idle);
            }
        }

        /// <summary>
        /// The weapon changed in the middle of a swing: from the next frame on every layer shows the new set, at the same moment of the
        /// swing, and the hit frame shows at the impact.
        /// </summary>
        [Test]
        public void WeaponChangedInSwing_WholeFigureOfTheNewSet()
        {
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            DrawAtAlpha(1f);
            var rat = _sim.SpawnEnemy("rat", "field", _sim.LocalPosition(_hero) + new float2(0f, 2f));
            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(_hero, new Swing { SkillId = new ContentId("slash"), Target = rat, StartTick = tick, ImpactTick = tick + 4 });
            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, true);
            float start = _now + 1f;
            DrawAt(start);
            var view = ViewFor(_hero);
            Assert.That(view.Clip, Is.EqualTo(UnitClip.Swing), "precondition: it swings");

            _sim.Tick();
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            DrawAt(start + TickSeconds);

            Assert.That(view.Look, Is.SameAs(_appearance.MaleBody.Of(WeaponSet.TwoHanded)), "precondition: restyled");
            Assert.That((view.Clip, view.ClipStart), Is.EqualTo((UnitClip.Swing, start)), "the same moment of the swing");
            foreach (float seconds in new[] { TickSeconds, (4f * TickSeconds) - 0.01f, (4f * TickSeconds) + 0.001f })
            {
                _views.Sync(start + seconds);
                Assert.That(view.Frame, seconds < 4f * TickSeconds ? Is.LessThan(_strike.HitFrames[0]) : Is.EqualTo(_strike.HitFrames[0]), $"{seconds} s");
                Assert.That(view.Body.sprite, Is.SameAs(view.Look!.SwingOf(SwingMotion.Strike)!.Clip.Frames[view.Frame]), "the body");
                Assert.That(Renderer(_hero, UnitLayer.MainHand).sprite, Is.SameAs(Worn(Item("great_axe"), WeaponSet.TwoHanded).SwingOf(SwingMotion.Strike)!.Frames[view.Frame]), "the axe");
                Assert.That(Renderer(_hero, UnitLayer.Helmet).sprite, Is.SameAs(Worn(Item("leather_cap"), WeaponSet.TwoHanded).SwingOf(SwingMotion.Strike)!.Frames[view.Frame]), "the cap");
            }
        }

        /// <summary>A body that isn't drawn with the held set stands and strikes as with a one-handed weapon, all its gear on it.</summary>
        [Test]
        public void BodyWithoutTheHeldSet_StandsOneHanded_WithAllItsGear_WarnsOnce()
        {
            _appearance.MaleBody.Sets.RemoveAll(body => body.Set == WeaponSet.TwoHanded);
            var other = Hire("other");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            foreach (var character in new[] { _hero, other })
            {
                _sim.Equip(character, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
                _sim.Equip(character, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            }

            LogAssert.Expect(LogType.Warning, new Regex("MaleBody.*TwoHanded.*OneHanded"));
            DrawAtAlpha(1f);

            foreach (var character in new[] { _hero, other })
            {
                Assert.That(ViewFor(character).Look, Is.SameAs(_warrior));
                AssertShows(character, UnitLayer.MainHand, Worn(Item("great_axe")).Idle);
                AssertShows(character, UnitLayer.Helmet, Worn(Item("leather_cap")).Idle);
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>An item that isn't drawn for the held set is alone hidden: the figure moves on in that set.</summary>
        [Test]
        public void ItemWithoutTheHeldSet_AloneHidden_WarnsOnce()
        {
            Item("leather_cap").Look.Worn.Sets.RemoveAll(gear => gear.Set == WeaponSet.TwoHanded);
            var other = Hire("other");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            foreach (var character in new[] { _hero, other })
            {
                _sim.Equip(character, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
                _sim.Equip(character, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
                _sim.Equip(character, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));
            }

            LogAssert.Expect(LogType.Warning, new Regex("leather_cap.*TwoHanded"));
            DrawAtAlpha(1f);

            foreach (var character in new[] { _hero, other })
            {
                Assert.That(ViewFor(character).Look, Is.SameAs(_appearance.MaleBody.Of(WeaponSet.TwoHanded)));
                Assert.That(Renderer(character, UnitLayer.Helmet).enabled, Is.False);
                AssertShows(character, UnitLayer.MainHand, Worn(Item("great_axe"), WeaponSet.TwoHanded).Idle);
                AssertShows(character, UnitLayer.Armor, Worn(Item("cloth_armor"), WeaponSet.TwoHanded).Idle);
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A villager only stands and walks: its pieces need no other clip, but those two are checked as gear's are.</summary>
        [Test]
        public void VillagersPiece_NeedsOnlyIdleAndWalk()
        {
            var piece = new GearClips { Idle = _rig.CreateClip(_warrior.Idle.Frames.Length), Walk = _rig.CreateClip(_warrior.Walk.Frames.Length) };
            var broken = new GearClips { Idle = _rig.CreateClip(_warrior.Idle.Frames.Length), Walk = _rig.CreateClip(_warrior.Walk.Frames.Length - 1) };
            var villager = Track(ScriptableObject.CreateInstance<VillagerAsset>());
            villager.name = "farmer";
            villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Armor, Look = new GearLook { Worn = OneSet(piece) } });
            villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Boots, Look = new GearLook { Worn = OneSet(broken) } });
            LogAssert.Expect(LogType.Warning, new Regex("farmer.*Boots.*Walk"));

            var chosen = _layers.Choose(_warrior, villager, null);

            Assert.That(chosen[(int)UnitLayer.Armor].Clips, Is.SameAs(piece));
            Assert.That(chosen[(int)UnitLayer.Boots].Clips, Is.Null);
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
            var other = Hire("other");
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
            Assert.That(Worn(Item("great_axe"), WeaponSet.TwoHanded).Die.Frames, Has.Member(axe.sprite), "the axe falls with the body");

            float dieSeconds = _warrior.Die.Frames.Length / _warrior.Die.FramesPerSecond;
            _views.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 1f);
            Assert.That(axe.enabled, Is.True, "still lying with the body");
            Assert.That(axe.color, Is.EqualTo(tint), "no fade");

            _sim.Rejoin(_group);
            DrawAtAlpha(1f);
            Assert.That(body.Root.activeSelf, Is.False, "precondition: back in the pool");
            Assert.That(axe.enabled, Is.False, "the pool's view shows no gear");
            Assert.That(axe.color, Is.EqualTo(Color.white), "and its color is whole again");
        }

        /// <summary>What the off hand holds falls with the body and lies with it, whichever way it faces.</summary>
        [TestCase(false, "wooden_shield")]
        [TestCase(true, "wooden_shield")]
        [TestCase(false, "iron_sword")]
        [TestCase(true, "iron_sword")]
        public void Body_OffHandFallsWithIt(bool isMirrored, string offHand)
        {
            var other = Hire("other");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            _sim.Equip(_hero, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, offHand, _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Teleport(_hero, new float2(6.5f, 4.5f));
            _sim.Tick();
            DrawAtAlpha(0.5f);
            if (isMirrored)
            {
                // Local -x goes left and down the screen.
                StepHero(new float2(-0.25f, 0f), 2);
                Assert.That(ViewFor(_hero).Facing, Is.EqualTo(Facing.Left), "precondition: facing left");
            }

            Assert.That(Renderer(_hero, UnitLayer.OffHand).enabled, Is.True, $"precondition: the {offHand} is drawn");

            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            float diedAt = _now + 1f;
            DrawAt(diedAt);
            var body = BodyViewOf(_hero);
            if (isMirrored)
            {
                Assert.That(body.Facing, Is.EqualTo(Facing.Left), "falls facing left, as the hero faced");
            }

            bool isShield = offHand == "wooden_shield";
            var die = (isShield ? Worn(Item(offHand)) : OffHand(Item(offHand), WeaponSet.Dual)).Die.Frames;
            Assert.That(body.Renderers[(int)UnitLayer.OffHand].sprite, Is.SameAs(die[body.Frame]), $"{offHand} falls with the body");
            Assert.That(body.Renderers[(int)UnitLayer.MainHand].enabled, Is.True, "as the rest of the gear");

            float dieSeconds = _warrior.Die.Frames.Length / _warrior.Die.FramesPerSecond;
            _views.Sync(diedAt + dieSeconds + _rig.Config.CorpseSeconds + _rig.Config.CorpseFadeSeconds + 1f);
            Assert.That(body.Renderers[(int)UnitLayer.OffHand].sprite, Is.SameAs(die[^1]), "and lies with it");
        }

        /// <summary>The dying hero's unit view goes back to the pool whole (its body has a view of its own): the next unit to take it shows its off hand.</summary>
        [Test]
        public void PooledView_AfterBody_ShowsOffHand()
        {
            var other = Hire("other");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            DrawAtAlpha(1f);
            var heroObject = ViewFor(_hero).Root;
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            DrawAt(_now + 1f);
            Assert.That(heroObject.activeSelf, Is.False, "precondition: the hero's unit view is back in the pool");

            var third = Hire("third");
            _sim.Equip(third, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.SendGroup(_sim.CreateGroup(third), "field");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(third).Root, Is.SameAs(heroObject), "precondition: the hero's unit view was taken");
            AssertShows(third, UnitLayer.OffHand, Worn(Item("wooden_shield")).Idle);
            Assert.That(Renderer(third, UnitLayer.OffHand).color, Is.EqualTo(Item("wooden_shield").Look.Tint));
        }

        /// <summary>
        /// A woman is drawn with the female body (Yura, 2026-12-08); both bodies share one rig, so her gear is the same
        /// item clips as a man's, on the same frame as her body.
        /// </summary>
        [Test]
        public void Female_DrawsFemaleBody_SameGearSprites()
        {
            var heroine = Hire("heroine", BodyType.Female, "hair_long", null, "skin_dark");
            _sim.Equip(_hero, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(heroine, "great_axe", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.SendGroup(_sim.CreateGroup(heroine), "field");

            DrawAtAlpha(1f);

            var axe = Worn(Item("great_axe"), WeaponSet.TwoHanded);
            var female = ViewFor(heroine);
            var body = _appearance.FemaleBody.Of(WeaponSet.TwoHanded)!;
            Assert.That(female.Look, Is.SameAs(body), "the female body");
            Assert.That(body.Idle.Frames, Has.Member(female.Body.sprite));
            Assert.That(ViewFor(_hero).Look, Is.SameAs(_appearance.MaleBody.Of(WeaponSet.TwoHanded)), "the male body");
            Assert.That(female.LayerClips[(int)UnitLayer.MainHand], Is.SameAs(axe), "the same gear clips on her");
            Assert.That(ViewFor(_hero).LayerClips[(int)UnitLayer.MainHand], Is.SameAs(axe), "as on him");
            Assert.That(Renderer(heroine, UnitLayer.MainHand).sprite, Is.SameAs(axe.Idle.Frames[female.Frame]), "on her body's frame");
            AssertShows(heroine, UnitLayer.Hair, Option("hair_long", WeaponSet.TwoHanded).Idle);
            Assert.That(Renderer(heroine, UnitLayer.Hair).sprite, Is.SameAs(Option("hair_long", WeaponSet.TwoHanded).Idle.Frames[female.Frame]));
        }

        /// <summary>A helmet or a hood hides the hair; the beard stays (Yura, 2026-12-08). A helmet without a look hides nothing.</summary>
        [Test]
        public void Helmet_HidesHair_BeardStays()
        {
            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_light");
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            var bare = Hire("bare");
            _sim.Equip(bare, "iron_helmet", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.SendGroup(_sim.CreateGroup(bare), "field");

            DrawAtAlpha(1f);

            AssertShows(_hero, UnitLayer.Helmet, Worn(Item("leather_cap")).Idle);
            Assert.That(Renderer(_hero, UnitLayer.Hair).enabled, Is.False, "the cap hides the hair");
            AssertShows(_hero, UnitLayer.Beard, Option("beard_full").Idle);
            Assert.That(Renderer(bare, UnitLayer.Helmet).enabled, Is.False, "precondition: a helmet without a look is not drawn");
            AssertShows(bare, UnitLayer.Hair, Option("hair_short").Idle);

            // The cap taken off in the field: the hair shows again on the next frame.
            var inventory = _sim.InventoryOf(_hero);
            _sim.MoveItem(_sim.EquipmentOf(_hero), _layout.SlotOf(EquipmentSlotKind.Helmet), inventory, 0);
            Assert.That(_sim.SeenItem(inventory, 0), Is.EqualTo(new ContentId("leather_cap")), "precondition: the cap is off");
            DrawAtAlpha(1f);

            // The newcomers arrive by the hero and may jostle it into its walk: the layers play the body's clip.
            AssertPlays(_hero, UnitLayer.Hair, Option("hair_short"));
            AssertPlays(_hero, UnitLayer.Beard, Option("beard_full"));
            Assert.That(Renderer(_hero, UnitLayer.Helmet).enabled, Is.False);
        }

        /// <summary>With the helmets off a character is drawn as it is without one: its hair shows, the helmet doesn't.</summary>
        [Test]
        public void HelmetsOff_HairShown_HelmetNot()
        {
            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_light");
            _sim.Equip(_hero, "leather_cap", _layout.SlotOf(EquipmentSlotKind.Helmet));
            _sim.Equip(_hero, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));
            _sim.Equip(_hero, "cloth_cloak", _layout.SlotOf(EquipmentSlotKind.Cloak));
            _rig.Settings.ShowHelmets = false;

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.Helmet).enabled, Is.False);
            AssertShows(_hero, UnitLayer.Hair, Option("hair_short").Idle);
            AssertShows(_hero, UnitLayer.Beard, Option("beard_full").Idle);

            var worn = _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true).AsNativeArray().ToArray();
            var view = ViewFor(_hero);
            var chosen = _layers.Choose(new DrawnBody(view.Look!, WeaponSet.OneHanded), worn, view.Appearance).ToArray();
            int helmet = _layout.SlotOf(EquipmentSlotKind.Helmet);
            worn[helmet] = new EquipmentSlot { Kind = EquipmentSlotKind.Helmet };
            _rig.Settings.ShowHelmets = true;
            var bare = _layers.Choose(new DrawnBody(view.Look!, WeaponSet.OneHanded), worn, view.Appearance);
            foreach (var layer in _rig.Config.LayerOrder)
            {
                Assert.That(chosen[(int)layer].Clips, Is.SameAs(bare[(int)layer].Clips), $"{layer}: as without a helmet");
                Assert.That(chosen[(int)layer].Tint, Is.EqualTo(bare[(int)layer].Tint), layer.ToString());
            }
        }

        [Test]
        public void HelmetsOff_VillagerKeepsHeadwear()
        {
            var headwear = Item("leather_cap").Look;
            var villager = Track(ScriptableObject.CreateInstance<VillagerAsset>());
            villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Helmet, Look = headwear });
            _rig.Settings.ShowHelmets = false;

            var chosen = _layers.Choose(_warrior, villager, Look(BodyType.Male, "hair_short", "beard_full", "skin_light"));

            Assert.That(chosen[(int)UnitLayer.Helmet].Clips, Is.SameAs(headwear.Worn.Of(WeaponSet.OneHanded)));
            Assert.That(chosen[(int)UnitLayer.Hair].Clips, Is.Null, "it hides the hair");
        }

        /// <summary>The skin tone tints the bare body only (Yura, 2026-12-08); hair and beard keep their own colors, gear its tint.</summary>
        [Test]
        public void SkinTone_TintsBodyLayerOnly()
        {
            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_dark");
            _sim.Equip(_hero, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));

            DrawAtAlpha(1f);

            var skin = Skin("skin_dark");
            Assert.That(skin, Is.Not.EqualTo(Color.white), "precondition: a visible tone");
            Assert.That(Renderer(_hero, UnitLayer.Body).color, Is.EqualTo(_warrior.Tint * skin));
            Assert.That(Renderer(_hero, UnitLayer.Hair).color, Is.EqualTo(Color.white), "hair in its own colors");
            Assert.That(Renderer(_hero, UnitLayer.Beard).color, Is.EqualTo(Color.white), "the beard in its own colors");
            Assert.That(Renderer(_hero, UnitLayer.Armor).color, Is.EqualTo(Item("cloth_armor").Look.Tint), "gear in its tint");
        }

        /// <summary>A look changed anywhere (here in the field) shows on the next frame: body, skin, hair and beard.</summary>
        [Test]
        public void AppearanceChange_ShowsNextFrame()
        {
            DrawAtAlpha(1f);
            var view = ViewFor(_hero);
            Assert.That(view.Look, Is.SameAs(_warrior), "precondition: male");

            SetLook(_hero, BodyType.Female, "hair_long", null, "skin_dark");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(_hero), Is.SameAs(view), "the same view");
            Assert.That(view.Look, Is.SameAs(_female));
            Assert.That(_female.Idle.Frames, Has.Member(view.Body.sprite));
            Assert.That(view.Body.color, Is.EqualTo(_female.Tint * Skin("skin_dark")));
            AssertShows(_hero, UnitLayer.Hair, Option("hair_long").Idle);
            Assert.That(Renderer(_hero, UnitLayer.Beard).enabled, Is.False);

            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_light");
            DrawAtAlpha(1f);

            Assert.That(view.Look, Is.SameAs(_warrior));
            Assert.That(_warrior.Idle.Frames, Has.Member(view.Body.sprite));
            Assert.That(view.Body.color, Is.EqualTo(_warrior.Tint * Skin("skin_light")));
            AssertShows(_hero, UnitLayer.Hair, Option("hair_short").Idle);
            AssertShows(_hero, UnitLayer.Beard, Option("beard_full").Idle);
        }

        /// <summary>A look changed under an effect that tints: the new skin, the new hair and the gear are all in the effect's color.</summary>
        [Test]
        public void AppearanceChangedUnderATint_KeepsIt()
        {
            _sim.Equip(_hero, "cloth_armor", _layout.SlotOf(EquipmentSlotKind.Armor));
            _sim.LandEffect(_hero, "poison");
            DrawAtAlpha(1f);
            var view = ViewFor(_hero);
            Assert.That(view.HolderTint, Is.EqualTo(_poisonTint), "precondition: tinted");

            SetLook(_hero, BodyType.Male, "hair_cropped", "beard_full", "skin_dark");
            DrawAtAlpha(1f);

            Assert.That(ViewFor(_hero), Is.SameAs(view), "the same view");
            Assert.That(view.Body.color, Is.EqualTo(_warrior.Tint * Skin("skin_dark") * _poisonTint));
            AssertShows(_hero, UnitLayer.Hair, Option("hair_cropped").Idle);
            Assert.That(Renderer(_hero, UnitLayer.Hair).color, Is.EqualTo(_poisonTint));
            Assert.That(Renderer(_hero, UnitLayer.Beard).color, Is.EqualTo(_poisonTint));
            Assert.That(Renderer(_hero, UnitLayer.Armor).color, Is.EqualTo(Item("cloth_armor").Look.Tint * _poisonTint));
        }

        /// <summary>Gear whose clips don't have a body's frame counts is not drawn on that body, logged once (it fits the other body).</summary>
        [Test]
        public void GearWithoutBodyClips_Hidden_WarnsOnce()
        {
            // A female body whose walk is one frame longer: the sword (and every hairstyle) fits the male body only.
            _female.Walk = _rig.CreateClip(_warrior.Walk.Frames.Length + 1);
            var first = Hire("first", BodyType.Female, "hair_long", null, "skin_light");
            var second = Hire("second", BodyType.Female, "hair_long", null, "skin_light");
            foreach (var character in new[] { _hero, first, second })
            {
                _sim.Equip(character, "rusty_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            }

            _sim.SendGroup(_sim.CreateGroup(first, second), "field");
            LogAssert.Expect(LogType.Warning, new Regex("rusty_sword.*Walk"));
            LogAssert.Expect(LogType.Warning, new Regex("hair_long.*Walk"));

            DrawAtAlpha(1f);

            Assert.That(Renderer(first, UnitLayer.MainHand).enabled, Is.False);
            Assert.That(Renderer(second, UnitLayer.MainHand).enabled, Is.False);
            AssertShows(_hero, UnitLayer.MainHand, Worn(Item("rusty_sword")).Idle);
            // Logged once per item and body, though two women wear it.
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A hairstyle whose clips don't have the body's frame counts is not drawn, logged once; others are.</summary>
        [Test]
        public void HairWithoutBodyClips_Hidden_WarnsOnce()
        {
            Option("hair_cropped").Walk = _rig.CreateClip(_warrior.Walk.Frames.Length - 1);
            SetLook(_hero, BodyType.Male, "hair_cropped", null, "skin_light");
            var other = Hire("other", BodyType.Male, "hair_cropped", null, "skin_light");
            var third = Hire("third");
            _sim.SendGroup(_sim.CreateGroup(other, third), "field");
            LogAssert.Expect(LogType.Warning, new Regex("hair_cropped.*Walk"));

            DrawAtAlpha(1f);

            Assert.That(Renderer(_hero, UnitLayer.Hair).enabled, Is.False);
            Assert.That(Renderer(other, UnitLayer.Hair).enabled, Is.False);
            AssertShows(third, UnitLayer.Hair, Option("hair_short").Idle);
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A hairstyle or beard id the appearance asset doesn't list is not drawn, logged once per id.</summary>
        [Test]
        public void UnknownHairAndBeard_Hidden_WarnsOnce()
        {
            // The simulation takes only looks its content lists: written directly, as content the presentation's
            // catalog disagrees with would give.
            var other = Hire("other");
            _sim.SendGroup(_sim.CreateGroup(other), "field");
            var unknown = new Appearance { Body = BodyType.Male, Hair = new ContentId("no_such_hair"), Beard = new ContentId("no_such_beard"), Skin = new ContentId("skin_light") };
            _sim.EntityManager.SetComponentData(_hero, unknown);
            _sim.EntityManager.SetComponentData(other, unknown);
            LogAssert.Expect(LogType.Warning, new Regex("No hairstyle with content id"));
            LogAssert.Expect(LogType.Warning, new Regex("No beard with content id"));

            DrawAtAlpha(1f);

            foreach (var unit in new[] { _hero, other })
            {
                Assert.That(Renderer(unit, UnitLayer.Hair).enabled, Is.False);
                Assert.That(Renderer(unit, UnitLayer.Beard).enabled, Is.False);
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>An enemy has no appearance: its own look and tint, no hair or beard, even in a view a character had.</summary>
        [Test]
        public void Enemy_NoAppearance_ClassicLook()
        {
            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_dark");
            var heroObject = ParkHeroView();

            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            DrawAtAlpha(1f);

            var ratLook = _rig.Looks.ForEnemy(new ContentId("rat"), rat.Index);
            Assert.That(ViewFor(rat).Root, Is.SameAs(heroObject), "precondition: the hero's pooled view was taken");
            Assert.That(ViewFor(rat).Look, Is.SameAs(ratLook));
            Assert.That(Renderer(rat, UnitLayer.Body).color, Is.EqualTo(ratLook.Tint), "no skin tone");
            Assert.That(Renderer(rat, UnitLayer.Hair).enabled, Is.False);
            Assert.That(Renderer(rat, UnitLayer.Beard).enabled, Is.False);
        }

        [Test]
        public void UnchangedAppearance_NotReapplied()
        {
            SetLook(_hero, BodyType.Male, "hair_short", "beard_full", "skin_light");
            DrawAtAlpha(1f);
            int applied = _layers.AppliedCount;
            Assert.That(applied, Is.EqualTo(1), "precondition: applied once for the new view");

            _sim.Tick(3);
            DrawAtAlpha(1f);
            DrawAtAlpha(0.5f);

            Assert.That(_layers.AppliedCount, Is.EqualTo(applied));
            AssertShows(_hero, UnitLayer.Hair, Option("hair_short").Idle);
            AssertShows(_hero, UnitLayer.Beard, Option("beard_full").Idle);
        }

        /// <summary>
        /// A dead woman lies with her body, hair and skin tone (the dead keep their look); her look changed while she lies
        /// shows on the body too.
        /// </summary>
        [Test]
        public void Body_DrawsAppearance()
        {
            var other = Hire("other");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            _sim.Observe(otherGroup);
            SetLook(_hero, BodyType.Female, "hair_long", null, "skin_dark");
            DrawAtAlpha(1f);

            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            DrawAt(_now + 1f);

            var body = BodyViewOf(_hero);
            var hair = body.Renderers[(int)UnitLayer.Hair];
            Assert.That(body.Look, Is.SameAs(_female));
            Assert.That(_female.Die.Frames, Has.Member(body.Body.sprite));
            Assert.That(body.Body.color, Is.EqualTo(_female.Tint * Skin("skin_dark")));
            Assert.That(hair.enabled, Is.True);
            Assert.That(Option("hair_long").Die.Frames, Has.Member(hair.sprite), "the hair falls with the body");

            // Lying on the last frame, her look changed: the body shows it.
            float dieSeconds = _warrior.Die.Frames.Length / _warrior.Die.FramesPerSecond;
            DrawAt(_now + dieSeconds + 1f);
            SetLook(_hero, BodyType.Female, "hair_tail", null, "skin_light");
            DrawAtAlpha(1f);

            Assert.That(BodyViewOf(_hero), Is.SameAs(body), "the same body view");
            var lastDie = Option("hair_tail").Die.Frames;
            Assert.That(hair.sprite, Is.SameAs(lastDie[lastDie.Length - 1]), "the new hair, lying");
            Assert.That(body.Body.color, Is.EqualTo(_female.Tint * Skin("skin_light")));
        }

        /// <summary>
        /// The test rig takes the shipped config's layer order, the hero holds a sword and a shield, and it is drawn
        /// standing (facing right).
        /// </summary>
        private void DrawArmedWithShippedOrder()
        {
            var shipped = new ShippedPresentation().LoadConfig();
            Assert.That(shipped, Is.Not.Null, "the shipped presentation config");
            _rig.Config.LayerOrder = (UnitLayer[])shipped.LayerOrder.Clone();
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
            var watcher = Hire("watcher");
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

        /// <summary>
        /// The test appearance: the warrior's look as the male body, a generated female body, hairstyles and a beard of the
        /// test content's keys (with the warrior's frame counts) and two skin tones.
        /// </summary>
        private void AddAppearance()
        {
            _appearance = Track(ScriptableObject.CreateInstance<AppearanceAsset>());
            _appearance.name = "appearance";
            _female = CreateBody();
            foreach (var set in _sets)
            {
                bool isOneHanded = set == WeaponSet.OneHanded;
                _appearance.MaleBody.Sets.Add(new BodySet { Set = set, Look = isOneHanded ? _warrior : CreateBody() });
                _appearance.FemaleBody.Sets.Add(new BodySet { Set = set, Look = isOneHanded ? _female : CreateBody() });
            }

            _appearance.MaleHairstyles.Add(new AppearanceOption { Key = "hair_short", Look = CreateSets() });
            _appearance.MaleHairstyles.Add(new AppearanceOption { Key = "hair_cropped", Look = CreateSets() });
            _appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "hair_long", Look = CreateSets() });
            _appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "hair_tail", Look = CreateSets() });
            _appearance.Beards.Add(new AppearanceOption { Key = "beard_full", Look = CreateSets() });
            _appearance.SkinTones.Add(new SkinTone { Key = "skin_light", Color = new Color(0.9f, 0.8f, 0.7f) });
            _appearance.SkinTones.Add(new SkinTone { Key = "skin_dark", Color = new Color(0.5f, 0.4f, 0.3f) });
            _catalog.Assets.Add(_appearance);
        }

        /// <summary>Hires a warrior with a set look (by default male, hair_short, no beard, skin_light).</summary>
        private Entity Hire(string name, BodyType body = BodyType.Male, string hair = "hair_short", string? beard = null, string skin = "skin_light")
        {
            var character = _sim.Hire(name, "warrior", Look(body, hair, beard, skin));
            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(character), Is.EqualTo(Look(body, hair, beard, skin)), "precondition: hired with the look");
            return character;
        }

        /// <summary>
        /// Changes a character's look, anywhere: through the simulation (a request, one tick) for its own body; another body
        /// (which no request changes after the hire, decision 55) written directly after the tick, as a load would set it
        /// (after the tick, so its change version is newer than the frame the views last read).
        /// </summary>
        private void SetLook(Entity character, BodyType body, string hair, string? beard, string skin)
        {
            var look = Look(body, hair, beard, skin);
            if (_sim.EntityManager.GetComponentData<Appearance>(character).Body == body)
            {
                _sim.Queue(new SetAppearanceRequest { Character = character, Value = look });
                _sim.Tick();
            }
            else
            {
                _sim.Tick();
                _sim.EntityManager.SetComponentData(character, look);
            }

            Assert.That(_sim.EntityManager.GetComponentData<Appearance>(character), Is.EqualTo(look), "precondition: the look is set");
        }

        private Appearance Look(BodyType body, string hair, string? beard, string skin)
        {
            return new Appearance
            {
                Body = body,
                Hair = new ContentId(hair),
                Beard = beard != null ? new ContentId(beard) : default,
                Skin = new ContentId(skin),
            };
        }

        private GearClips Option(string key, WeaponSet set = WeaponSet.OneHanded)
        {
            var option = _appearance.MaleHairstyles.Find(hair => hair.Key == key)
                ?? _appearance.FemaleHairstyles.Find(hair => hair.Key == key)
                ?? _appearance.Beards.Find(beard => beard.Key == key);
            Assert.That(option, Is.Not.Null, key);
            return option!.Look.Of(set)!;
        }

        private Color Skin(string key)
        {
            return _appearance.SkinTones.Find(tone => tone.Key == key).Color;
        }

        private ItemAsset AddItem(string key, EquipmentType type, bool withOffHand = false, WeaponType weapon = WeaponType.None)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemAsset>());
            item.name = key;
            item.Kind = ItemKind.Equipment;
            item.Equipment = type;
            item.Weapon = weapon;
            item.Look.Worn = CreateSets();
            if (withOffHand)
            {
                item.Look.OffHand = CreateSets();
            }

            item.Look.Tint = new Color(0.9f, 0.8f, 0.7f, 0.9f);
            _catalog.Assets.Add(item);
            return item;
        }

        /// <summary>A generated body as long as the warrior's clips, which only strikes.</summary>
        private BodyLook CreateBody()
        {
            var body = _rig.CreateLookLike(_warrior);
            body.Swings.RemoveAll(swing => swing.Motion != SwingMotion.Strike);
            body.Tint = new Color(0.95f, 0.9f, 0.9f);
            return body;
        }

        /// <summary>Generated gear clips as long as the warrior's, for each set of the test content.</summary>
        private GearSets CreateSets()
        {
            var sets = new GearSets();
            foreach (var set in _sets)
            {
                var clips = _rig.CreateGearFor(_warrior);
                clips.Swings.RemoveAll(swing => swing.Motion != SwingMotion.Strike);
                sets.Sets.Add(new GearSet { Set = set, Clips = clips });
            }

            return sets;
        }

        private GearSets OneSet(GearClips clips) => new GearSets { Sets = { new GearSet { Set = WeaponSet.OneHanded, Clips = clips } } };

        private GearClips Worn(ItemAsset item, WeaponSet set = WeaponSet.OneHanded) => item.Look.Worn.Of(set)!;

        private GearClips OffHand(ItemAsset item, WeaponSet set) => item.Look.OffHand.Of(set)!;

        private GearClips Over(ItemAsset item) => item.Look.Over.Of(WeaponSet.OneHanded)!;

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
            Assert.That(clip.Frames, Has.Member(renderer.sprite), $"{layer} plays the clip");
        }

        /// <summary>The layer is shown, playing the clips' clip of the body's (the view's) clip.</summary>
        private void AssertPlays(Entity unit, UnitLayer layer, GearClips clips)
        {
            var clip = ViewFor(unit).Clip switch
            {
                UnitClip.Ready => clips.Ready,
                UnitClip.Walk => clips.Walk,
                UnitClip.Swing => clips.SwingOf(ViewFor(unit).Motion)!,
                UnitClip.Die => clips.Die,
                _ => clips.Idle,
            };
            AssertShows(unit, layer, clip);
        }

        /// <summary>The shield over the body and every armor piece, the main hand over the shield.</summary>
        private void AssertShieldInFront(string label)
        {
            int shield = Renderer(_hero, UnitLayer.OffHand).sortingOrder;
            foreach (var layer in new[] { UnitLayer.Body, UnitLayer.Armor, UnitLayer.Gloves, UnitLayer.Boots, UnitLayer.Helmet })
            {
                Assert.That(shield, Is.GreaterThan(Renderer(_hero, layer).sortingOrder), $"{label}: the shield over {layer}");
            }

            Assert.That(Renderer(_hero, UnitLayer.MainHand).sortingOrder, Is.GreaterThan(shield), $"{label}: the main hand on top");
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
