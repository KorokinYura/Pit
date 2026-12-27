using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;

namespace Pit.Tests.Roster
{
    public sealed class StartingGearTests
    {
        [Test]
        public void Wear_EverySlotOfTheLayout_TheClassesGearInIts()
        {
            var definitions = new TestContent().Create();
            definitions.Classes.Find(entry => entry.Key == "warrior").StartingGear.AddRange(new[] { "rusty_sword", "leather_cap" });
            using var sim = new SimTestWorld(definitions, decisions: false);
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            var layout = default(EquipmentLayout);
            using var equipment = new NativeArray<EquipmentSlot>(layout.Count, Allocator.Temp);
            var kinds = Enumerable.Range(0, layout.Count).Select(layout.KindAt).ToArray();
            var worn = equipment;
            worn[layout.Count - 1] = new EquipmentSlot { ItemId = new ContentId("cloth_cloak"), IsLocked = true };

            default(StartingGear).Wear(ref content.Value.Classes[content.Value.FindClass(new ContentId("warrior"))], equipment);

            Assert.That(equipment.Select(slot => slot.Kind), Is.EqualTo(kinds));
            Assert.That(equipment.Where(slot => !slot.IsEmpty).Select(slot => (slot.Kind, slot.ItemId)), Is.EquivalentTo(new[]
            {
                (EquipmentSlotKind.MainHand, new ContentId("rusty_sword")),
                (EquipmentSlotKind.Helmet, new ContentId("leather_cap")),
            }));
            Assert.That(equipment.Any(slot => slot.IsLocked), Is.False, "nothing is left of what it held");

            default(StartingGear).Empty(equipment);

            Assert.That(equipment.Select(slot => slot.Kind), Is.EqualTo(kinds));
            Assert.That(equipment.All(slot => slot.IsEmpty), Is.True);
        }
    }
}
