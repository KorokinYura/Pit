using System;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>A hired warrior with the shipped looks: a dark-skinned woman with long hair, a sword, a shield and a cloak.</summary>
    public sealed class CharacterPortraitTests
    {
        // A pixel of the sheets people were first drawn on, 128 to a unit, was one canvas unit.
        private const float UnitsPerWorldUnit = 128f;
        private readonly EquipmentLayout _layout = default;
        private readonly ContentId _warrior = new ContentId("warrior");
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private UiStage _ui = null!;
        private UnitStyler _styler = null!;
        private UnitViewFactory _factory = null!;
        private CharacterPortrait _portrait = null!;
        private PortraitLook _look = null!;
        private Entity _hero;
        private bool _isDead;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(decisions: false);
            _rig = new PresentationRig();
            _ui = new UiStage();
            _factory = _rig.CreateUnitViewFactory();
            _styler = new UnitStyler(_rig.Assets, _factory, _rig.Looks, _rig.Layers, new HeldSet(_rig.Assets));
            _portrait = CreatePortrait();
            _look = new PortraitLook(_styler, _rig.Config, _ui.Config, _portrait);
            _isDead = false;
            _hero = _sim.Hire("hero", "warrior");
            SetAppearance(BodyType.Female, "hair_long", "skin_dark");
            Equip("iron_sword", EquipmentSlotKind.MainHand);
            Equip("wooden_shield", EquipmentSlotKind.OffHand);
            Equip("cloth_cloak", EquipmentSlotKind.Cloak);
        }

        [TearDown]
        public void TearDown()
        {
            _ui.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void Layers_SameChoiceAsWorldView()
        {
            Show();
            AssertAsWorldView();

            Equip("iron_helmet", EquipmentSlotKind.Helmet);
            Show();
            AssertAsWorldView();

            SetAppearance(BodyType.Male, "hair_short", "skin_light");
            Show();
            AssertAsWorldView();
        }

        /// <summary>
        /// As many canvas units to a world unit whatever the sheet's pixels per unit are, so a character is as big as when its sheets
        /// had 128 of them, and each of its pixels a whole number of units.
        /// </summary>
        [Test]
        public void Portrait_LayersAtOneScale_WholeUnits()
        {
            Show();

            var frame = ((RectTransform)_portrait.transform).rect;
            foreach (var image in _portrait.Layers.ToArray().Where(layer => layer.enabled))
            {
                var rect = image.rectTransform;
                float unitsPerPixel = UnitsPerWorldUnit / image.sprite.pixelsPerUnit;
                Assert.That(unitsPerPixel, Is.EqualTo(Mathf.Round(unitsPerPixel)), image.name);
                Assert.That(rect.sizeDelta, Is.EqualTo(image.sprite.rect.size * unitsPerPixel), image.name);
                Assert.That(Vector2.Distance(rect.pivot * rect.sizeDelta, image.sprite.pivot * unitsPerPixel), Is.LessThan(1e-2f), image.name);
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), $"{image.name}: its pivot at the feet");
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one), image.name);
                var corner = (Vector2)_portrait.transform.InverseTransformPoint(rect.TransformPoint(rect.rect.min)) - frame.min;
                Assert.That(Vector2.Distance(corner, new Vector2(Mathf.Round(corner.x), Mathf.Round(corner.y))), Is.LessThan(1e-2f), image.name);
                Assert.That(image.raycastTarget, Is.False, image.name);
            }
        }

        [Test]
        public void Portrait_TemplateOfTheSheetsSize_PivotAtTheFeet()
        {
            var sprite = _rig.ShippedBodyOf(_sim, _hero).Idle.Frames[0];
            _portrait = CreatePortrait();
            _portrait.Template.rectTransform.sizeDelta = sprite.rect.size * UnitsPerWorldUnit / sprite.pixelsPerUnit;
            _look = new PortraitLook(_styler, _rig.Config, _ui.Config, _portrait);

            Show();

            var rect = Layer(UnitLayer.Body).rectTransform;
            Assert.That(Vector2.Distance(rect.pivot * rect.sizeDelta, sprite.pivot * UnitsPerWorldUnit / sprite.pixelsPerUnit), Is.LessThan(1e-2f));
        }

        /// <summary>Another weapon in the hands: the idle of its set, the gear's too.</summary>
        [Test]
        public void WeaponChanged_TheNewSetsIdle()
        {
            Show();
            Assert.That(Layer(UnitLayer.Body).sprite, Is.SameAs(_rig.ShippedBodyOf(_sim, _hero).Idle.Frames[0]), "precondition");

            Equip("great_axe", EquipmentSlotKind.MainHand);
            var equipment = _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero);
            equipment[_layout.SlotOf(EquipmentSlotKind.OffHand)] = new EquipmentSlot { Kind = EquipmentSlotKind.OffHand };
            Show();

            Assert.That(Layer(UnitLayer.Body).sprite, Is.SameAs(_rig.ShippedBodyOf(_sim, _hero, WeaponSet.TwoHanded).Idle.Frames[0]));
            Assert.That(_rig.Assets.TryGetItem(new ContentId("cloth_cloak"), out var cloak), Is.True);
            Assert.That(Layer(UnitLayer.Cloak).sprite, Is.SameAs(cloak!.Look.Worn.Of(WeaponSet.TwoHanded)!.Idle.Frames[0]));
            AssertAsWorldView();
        }

        [Test]
        public void Portrait_SiblingOrderFollowsLayerOrder()
        {
            var order = _rig.Config.LayerOrder.Select(layer => Layer(layer).transform.GetSiblingIndex());

            Assert.That(order, Is.Ordered);
            var mark = _portrait.DeadMark.transform;
            Assert.That(mark.GetSiblingIndex(), Is.EqualTo(mark.parent.childCount - 1), "the mark is over them");
        }

        [Test]
        public void Portrait_BodyTintedBySkinTone_HelmetHidesHair()
        {
            Show();
            Assert.That(Layer(UnitLayer.Body).color, Is.EqualTo(_rig.SkinTintOf(_sim, _hero)));
            Assert.That(Layer(UnitLayer.Hair).enabled, Is.True);

            Equip("iron_helmet", EquipmentSlotKind.Helmet);
            Show();

            Assert.That(Layer(UnitLayer.Hair).enabled, Is.False);
            Assert.That(Layer(UnitLayer.Helmet).enabled, Is.True);
        }

        /// <summary>The helmet switch with nothing else changed, the idle's frame neither.</summary>
        [Test]
        public void HelmetsSwitched_RedrawnNextFrame()
        {
            Equip("iron_helmet", EquipmentSlotKind.Helmet);
            Show();
            Assert.That(Layer(UnitLayer.Helmet).enabled, Is.True, "precondition: the helmet is drawn");

            _rig.Settings.ShowHelmets = false;
            Show();
            Assert.That(Layer(UnitLayer.Helmet).enabled, Is.False);
            Assert.That(Layer(UnitLayer.Hair).enabled, Is.True);
            AssertAsWorldView();

            _rig.Settings.ShowHelmets = true;
            Show();
            Assert.That(Layer(UnitLayer.Helmet).enabled, Is.True);
            Assert.That(Layer(UnitLayer.Hair).enabled, Is.False);
        }

        [Test]
        public void Dead_DimmedWithMark()
        {
            Show();
            var alive = Layer(UnitLayer.Body).color;
            var sword = Layer(UnitLayer.MainHand).color;
            Assert.That(_portrait.DeadMark.enabled, Is.False);

            _isDead = true;
            Show();
            float light = 1f - _ui.Config.DimColor.a;
            var dead = Layer(UnitLayer.Body).color;
            Assert.That(_portrait.DeadMark.enabled, Is.True);
            Assert.That(dead.r, Is.EqualTo(alive.r * light).Within(1e-4f));
            Assert.That(dead.a, Is.EqualTo(alive.a));
            Assert.That(Layer(UnitLayer.MainHand).color.r, Is.EqualTo(sword.r * light).Within(1e-4f));

            _isDead = false;
            Show();
            Assert.That(Layer(UnitLayer.Body).color, Is.EqualTo(alive));
            Assert.That(_portrait.DeadMark.enabled, Is.False);
        }

        [Test]
        public void Idle_AdvancesByUnscaledTime_WritesOnlyOnFrameChange()
        {
            var idle = _rig.ShippedBodyOf(_sim, _hero).Idle;
            float frame = 1f / idle.FramesPerSecond;
            Assert.That(idle.Frames, Has.Length.GreaterThan(1), "precondition");
            for (int i = 0; i <= idle.Frames.Length; i++)
            {
                Show((i + 0.5f) * frame);
                Assert.That(Layer(UnitLayer.Body).sprite, Is.SameAs(idle.Frames[i % idle.Frames.Length]), $"frame {i}");
            }

            // Another write would put its own color back.
            Show(0.1f * frame);
            Layer(UnitLayer.Body).color = Color.magenta;
            Show(0.9f * frame);
            Assert.That(Layer(UnitLayer.Body).color, Is.EqualTo(Color.magenta), "the same frame");
            Show(1.1f * frame);
            Assert.That(Layer(UnitLayer.Body).color, Is.Not.EqualTo(Color.magenta));
        }

        [Test]
        public void Portrait_NoAllocationSteadyState()
        {
            ShowFrames();

            Assert.That(() => ShowFrames(), Is.Not.AllocatingGCMemory());
        }

        private void ShowFrames()
        {
            for (int i = 0; i < 100; i++)
            {
                Show(i * 0.1f);
            }
        }

        /// <summary>A frame, read from the world as a window does.</summary>
        private void Show(float time = 0f)
        {
            var equipment = _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true).AsNativeArray().AsReadOnlySpan();
            _look.Show(_warrior, _sim.EntityManager.GetComponentData<Appearance>(_hero), equipment, _isDead, time);
        }

        private void AssertAsWorldView()
        {
            var view = _factory.Create();
            _styler.StyleCharacter(view, _warrior, _sim.EntityManager.GetComponentData<Appearance>(_hero), _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true));
            Assert.That(Layer(UnitLayer.Body).sprite, Is.SameAs(view.Look!.Idle.Frames[0]));
            Assert.That(Layer(UnitLayer.Body).color, Is.EqualTo(view.BodyTint));
            foreach (var layer in _rig.Config.LayerOrder.Where(layer => layer != UnitLayer.Body))
            {
                var clips = view.LayerClips[(int)layer];
                Assert.That(Layer(layer).enabled, Is.EqualTo(clips != null), layer.ToString());
                if (clips != null)
                {
                    Assert.That(Layer(layer).sprite, Is.SameAs(clips.Idle.Frames[0]), layer.ToString());
                    Assert.That(Layer(layer).color, Is.EqualTo(view.LayerTints[(int)layer]), layer.ToString());
                }
            }
        }

        private void SetAppearance(BodyType body, string hair, string skin)
        {
            _sim.EntityManager.SetComponentData(_hero, new Appearance { Body = body, Hair = new ContentId(hair), Skin = new ContentId(skin) });
        }

        private void Equip(string item, EquipmentSlotKind kind)
        {
            _sim.Equip(_hero, item, _layout.SlotOf(kind));
        }

        private Image Layer(UnitLayer layer)
        {
            return _portrait.Layers[(int)layer];
        }

        /// <summary>The size of the art's portrait, its template at the feet.</summary>
        private CharacterPortrait CreatePortrait()
        {
            var root = CreatePart("Portrait", _ui.Canvas.transform);
            root.sizeDelta = new Vector2(82f, 116f);
            var portrait = root.gameObject.AddComponent<CharacterPortrait>();
            portrait.Template = CreateImage("Template", root);
            portrait.DeadMark = CreateImage("Dead", root);
            return portrait;
        }

        private Image CreateImage(string name, Transform parent)
        {
            var rect = CreatePart(name, parent);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = Vector2.zero;
            var image = rect.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private RectTransform CreatePart(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
