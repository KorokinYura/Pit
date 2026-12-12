using System;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    /// <summary>The choice of how a character is drawn, with the shipped content.</summary>
    public sealed class UnitStylerTests
    {
        private readonly EquipmentLayout _layout = default;
        private readonly ContentId _warrior = new ContentId("warrior");
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private UnitStyler _styler = null!;
        private UnitViewFactory _factory = null!;
        private Entity _hero;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(decisions: false);
            _rig = new PresentationRig();
            _factory = new UnitViewFactory(_rig.Scene, _rig.Config, new IsoProjection(_rig.Scene));
            _styler = new UnitStyler(_rig.Assets, _factory, _rig.Looks, _rig.Layers);
            _hero = _sim.Hire("hero", "warrior");
            _sim.EntityManager.SetComponentData(_hero, new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_dark") });
            _sim.Equip(_hero, "iron_sword", _layout.SlotOf(EquipmentSlotKind.MainHand));
            _sim.Equip(_hero, "wooden_shield", _layout.SlotOf(EquipmentSlotKind.OffHand));
            _sim.Equip(_hero, "cloth_cloak", _layout.SlotOf(EquipmentSlotKind.Cloak));
        }

        [TearDown]
        public void TearDown()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void StyleCharacter_AppliesTheChoice([Values] bool hasAppearance)
        {
            var view = _factory.Create();
            var appearance = hasAppearance ? _sim.EntityManager.GetComponentData<Appearance>(_hero) : (Appearance?)null;
            var equipment = _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true);

            _styler.StyleCharacter(view, _warrior, appearance, equipment);
            var choice = _styler.ChooseCharacter(_warrior, appearance, equipment.AsNativeArray().AsReadOnlySpan());

            Assert.That(view.Look, Is.SameAs(choice.Body));
            Assert.That(view.BodyTint, Is.EqualTo(choice.Tint));
            Assert.That(choice.Gear.Length, Is.EqualTo(Enum.GetValues(typeof(UnitLayer)).Length));
            int shown = 0;
            for (int i = 0; i < choice.Gear.Length; i++)
            {
                if (i != (int)UnitLayer.Body)
                {
                    Assert.That(view.LayerClips[i], Is.SameAs(choice.Gear[i].Clips), ((UnitLayer)i).ToString());
                    Assert.That(view.LayerTints[i], Is.EqualTo(choice.Gear[i].Tint), ((UnitLayer)i).ToString());
                    shown += choice.Gear[i].Clips != null ? 1 : 0;
                }
            }

            Assert.That(shown, Is.GreaterThanOrEqualTo(hasAppearance ? 4 : 3), "a sword, a shield, a cloak and hair");
        }

        [Test]
        public void ChooseCharacter_BodyAndSkinByAppearance()
        {
            var appearance = _sim.EntityManager.GetComponentData<Appearance>(_hero);

            var choice = _styler.ChooseCharacter(_warrior, appearance, default);

            Assert.That(choice.Body, Is.SameAs(_rig.ShippedBodyOf(_sim, _hero)));
            Assert.That(choice.Tint, Is.EqualTo(_rig.SkinTintOf(_sim, _hero)));
        }

        [Test]
        public void ChooseCharacter_CountsNoApply()
        {
            int applied = _rig.Layers.AppliedCount;

            _styler.ChooseCharacter(_warrior, null, _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true).AsNativeArray().AsReadOnlySpan());

            Assert.That(_rig.Layers.AppliedCount, Is.EqualTo(applied));
        }
    }
}
