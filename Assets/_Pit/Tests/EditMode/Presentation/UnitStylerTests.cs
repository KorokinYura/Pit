using System;
using NUnit.Framework;
using Pit.ContentAssets;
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
            _factory = _rig.CreateUnitViewFactory();
            _styler = new UnitStyler(_rig.Assets, _factory, _rig.Looks, _rig.Layers, new HeldSet(_rig.Assets));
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
        public void StyleVillager_BodyHairBeardSkinOutfit()
        {
            var armor = ItemLook("cloth_armor");
            var helmet = ItemLook("leather_cap");
            var villager = UnityEngine.ScriptableObject.CreateInstance<VillagerAsset>();
            try
            {
                villager.Body = BodyType.Male;
                villager.Hair = "hair_short";
                villager.Beard = "beard_full";
                villager.Skin = "skin_tan";
                var tint = new UnityEngine.Color(0.6f, 0.4f, 0.3f, 1f);
                villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Armor, Look = new GearLook { Worn = armor.Worn, Tint = tint } });
                var view = _factory.Create();
                // As a pooled view may come from a fighter.
                view.Trail = SwingTrail.Blade;

                _styler.StyleVillager(view, villager);

                var body = _rig.Assets.Appearance!.MaleBody.Of(WeaponSet.OneHanded);
                Assert.That(view.Look, Is.SameAs(body), "the male body");
                Assert.That(_rig.Assets.TryGetSkinTone(new ContentId("skin_tan"), out var skin), Is.True);
                Assert.That(view.BodyTint, Is.EqualTo(body!.Tint * skin!.Color), "tinted with its skin tone");
                Assert.That(view.LayerClips[(int)UnitLayer.Armor], Is.SameAs(armor.Worn.Of(WeaponSet.OneHanded)), "the outfit's piece on its slot's layer");
                Assert.That(view.LayerTints[(int)UnitLayer.Armor], Is.EqualTo(tint), "in its own tint");
                Assert.That(view.Renderers[(int)UnitLayer.Armor].enabled, Is.True);
                Assert.That(_rig.Assets.TryGetHairstyle(new ContentId("hair_short"), out var hair), Is.True);
                Assert.That(view.LayerClips[(int)UnitLayer.Hair], Is.SameAs(hair!.Look.Of(WeaponSet.OneHanded)), "its hair");
                Assert.That(_rig.Assets.TryGetBeard(new ContentId("beard_full"), out var beard), Is.True);
                Assert.That(view.LayerClips[(int)UnitLayer.Beard], Is.SameAs(beard!.Look.Of(WeaponSet.OneHanded)), "its beard");
                Assert.That(view.LayerClips[(int)UnitLayer.MainHand], Is.Null, "nothing else");
                Assert.That(view.Trail, Is.EqualTo(SwingTrail.None), "a villager swings nothing");

                // A headwear hides the hair as a helmet does; no beard key is no beard.
                villager.Beard = "";
                villager.Outfit.Add(new VillagerGear { Slot = EquipmentSlotKind.Helmet, Look = new GearLook { Worn = helmet.Worn } });
                _styler.StyleVillager(view, villager);

                Assert.That(view.LayerClips[(int)UnitLayer.Helmet], Is.SameAs(helmet.Worn.Of(WeaponSet.OneHanded)));
                Assert.That(view.LayerClips[(int)UnitLayer.Hair], Is.Null, "the headwear hides the hair");
                Assert.That(view.LayerClips[(int)UnitLayer.Beard], Is.Null, "no beard");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(villager);
            }
        }

        [Test]
        public void ChooseCharacter_CountsNoApply()
        {
            int applied = _rig.Layers.AppliedCount;

            _styler.ChooseCharacter(_warrior, null, _sim.EntityManager.GetBuffer<EquipmentSlot>(_hero, true).AsNativeArray().AsReadOnlySpan());

            Assert.That(_rig.Layers.AppliedCount, Is.EqualTo(applied));
        }

        private GearLook ItemLook(string key)
        {
            Assert.That(_rig.Assets.TryGetItem(new ContentId(key), out var item), Is.True, key);
            Assert.That(item!.Look, Is.Not.Null, key);
            return item.Look!;
        }
    }
}
