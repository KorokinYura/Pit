using System;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;

namespace Pit.Tests.Content
{
    public sealed class DrawnSlotsTests
    {
        /// <summary>The content build refuses a villager's piece on a slot that isn't drawn; the views decide what is. Neither assembly may ask the other.</summary>
        [Test]
        public void DrawnSlots_AuthoringMatchesPresentation()
        {
            using var rig = new PresentationRig();
            var converter = new ContentAssetConverter(new MapReader());
            var kinds = (EquipmentSlotKind[])Enum.GetValues(typeof(EquipmentSlotKind));

            var drawn = kinds.Where(kind => rig.Layers.TryGetLayer(kind, out _)).ToArray();

            Assert.That(drawn, Is.Not.Empty);
            Assert.That(kinds.Where(converter.IsDrawnSlot), Is.EqualTo(drawn));
        }
    }
}
