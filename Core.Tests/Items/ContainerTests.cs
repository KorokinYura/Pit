using NUnit.Framework;
using Pit.Core.Content;
using Pit.Core.Items;

namespace Pit.Core.Tests.Items
{
    public class ContainerTests
    {
        static readonly ItemDef Tail = new() { Id = "rat_tail", Kind = ItemKind.Resource, MaxStack = 99 };
        static readonly ItemDef Sword = new() { Id = "rusty_sword", Kind = ItemKind.Equipment, MaxStack = 1 };

        [Test] public void Resources_StackInOneSlot() { var c = new Container(3); c.TryAdd(Tail, 5); c.TryAdd(Tail, 7);
            Assert.That(c[0]!.Count, Is.EqualTo(12)); Assert.That(c[1], Is.Null); }
        [Test] public void Equipment_OnePerSlot() { var c = new Container(3); Assert.That(c.TryAdd(Sword, 2), Is.EqualTo(2)); Assert.That(c[1]!.ItemId, Is.EqualTo("rusty_sword")); }
        [Test] public void Full_ReturnsPartial() { var c = new Container(1); Assert.That(c.TryAdd(Sword, 2), Is.EqualTo(1)); }
        [Test] public void Full_ButExistingStack_StillAccepts() { var c = new Container(1); c.TryAdd(Tail, 1);
            Assert.That(c.CanAcceptAny(Tail), Is.True); Assert.That(c.CanAcceptAny(Sword), Is.False); Assert.That(c.TryAdd(Tail, 3), Is.EqualTo(3)); }
        [Test] public void StackOverflow_SpillsToNextSlot() { var c = new Container(2); c.TryAdd(Tail, 98); c.TryAdd(Tail, 5);
            Assert.That(c[0]!.Count, Is.EqualTo(99)); Assert.That(c[1]!.Count, Is.EqualTo(4)); }
        [Test] public void CountOf_SumsAcrossSlots() { var c = new Container(2); c.TryAdd(Tail, 103);
            Assert.That(c.CountOf("rat_tail"), Is.EqualTo(103)); Assert.That(c.CountOf("x"), Is.EqualTo(0)); }
    }
}
