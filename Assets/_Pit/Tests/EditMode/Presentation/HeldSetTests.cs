using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>The table of weapon-motions.md, "Motions by weapon": what is in the hands tells the set.</summary>
    public sealed class HeldSetTests
    {
        private const WeaponType Nothing = WeaponType.None;
        private readonly EquipmentLayout _layout = default;
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();

        [TearDown]
        public void DestroyAssets()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [TestCase(WeaponType.OneHandedSword, Nothing, WeaponSet.OneHanded)]
        [TestCase(WeaponType.OneHandedAxe, WeaponType.Shield, WeaponSet.OneHanded)]
        [TestCase(WeaponType.OneHandedStaff, Nothing, WeaponSet.OneHanded)]
        [TestCase(WeaponType.OneHandedStaff, WeaponType.Shield, WeaponSet.OneHanded)]
        [TestCase(WeaponType.OneHandedSword, WeaponType.OneHandedAxe, WeaponSet.Dual)]
        [TestCase(WeaponType.OneHandedStaff, WeaponType.OneHandedSword, WeaponSet.Dual)]
        [TestCase(WeaponType.TwoHandedSword, Nothing, WeaponSet.TwoHanded)]
        [TestCase(WeaponType.TwoHandedAxe, Nothing, WeaponSet.TwoHanded)]
        [TestCase(WeaponType.Spear, Nothing, WeaponSet.Spear)]
        [TestCase(WeaponType.Spear, WeaponType.Shield, WeaponSet.SpearShield)]
        [TestCase(WeaponType.PhysicalBow, Nothing, WeaponSet.Bow)]
        [TestCase(WeaponType.MagicBow, Nothing, WeaponSet.Bow)]
        [TestCase(WeaponType.TwoHandedStaff, Nothing, WeaponSet.Staff)]
        [TestCase(Nothing, Nothing, WeaponSet.OneHanded)]
        [TestCase(Nothing, WeaponType.OneHandedSword, WeaponSet.OneHanded)]
        [TestCase(Nothing, WeaponType.Shield, WeaponSet.OneHanded)]
        public void Of_TheHands(WeaponType mainHand, WeaponType offHand, WeaponSet set)
        {
            var equipment = new EquipmentSlot[_layout.Count];
            var held = new HeldSet(CreateAssets(equipment, mainHand, offHand));

            Assert.That(held.Of(equipment), Is.EqualTo(set));
        }

        [Test]
        public void Of_AnItemWithoutAnAsset_OrNoSlots_OneHanded()
        {
            var equipment = new EquipmentSlot[_layout.Count];
            var held = new HeldSet(CreateAssets(equipment, WeaponType.TwoHandedAxe, Nothing));
            equipment[_layout.SlotOf(EquipmentSlotKind.MainHand)].ItemId = new ContentId("no_such_item");

            Assert.That(held.Of(equipment), Is.EqualTo(WeaponSet.OneHanded));
            Assert.That(held.Of(default), Is.EqualTo(WeaponSet.OneHanded));
        }

        private ContentAssetIndex CreateAssets(EquipmentSlot[] equipment, WeaponType mainHand, WeaponType offHand)
        {
            var catalog = Create<ContentCatalog>("catalog");
            foreach (var (kind, weapon) in new[] { (EquipmentSlotKind.MainHand, mainHand), (EquipmentSlotKind.OffHand, offHand) })
            {
                if (weapon != Nothing)
                {
                    var item = Create<ItemAsset>(kind.ToString());
                    item.Weapon = weapon;
                    catalog.Assets.Add(item);
                    equipment[_layout.SlotOf(kind)] = new EquipmentSlot { Kind = kind, ItemId = new ContentId(item.name) };
                }
            }

            return new ContentAssetIndex(catalog);
        }

        private T Create<T>(string name)
            where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = name;
            _created.Add(asset);
            return asset;
        }
    }
}
