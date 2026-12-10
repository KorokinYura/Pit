using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>Two skill-bar slots of a hired character, the first with a looped skill and the other, far from it, with an item.</summary>
    public sealed class SwapSkillBarSlotsTests
    {
        private const int First = 2;
        private const int Second = 25;
        private const int Other = 7;

        private readonly SkillBarSlot _skill = new SkillBarSlot { SkillId = new ContentId("battle_cry"), IsLooped = true };
        private readonly SkillBarSlot _item = new SkillBarSlot { ItemId = new ContentId("rage_potion") };

        private SimTestWorld _sim = null!;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _hero = _sim.Hire("hero", "warrior");
            var bar = Bar();
            bar.AsNativeArray().AsSpan().Clear();
            bar[First] = _skill;
            bar[Second] = _item;
        }

        [TearDown]
        public void DisposeWorld()
        {
            _sim.Dispose();
        }

        [Test]
        public void Swap_ExchangesEverythingTheSlotsHold()
        {
            _sim.SwapSkillBarSlots(_hero, First, Second);

            AssertBar(_item, _skill);
            Assert.That(Rejections(), Is.Empty);

            _sim.SwapSkillBarSlots(_hero, First, Second);
            AssertBar(_skill, _item);
        }

        [Test]
        public void Swap_EitherSlotChangedSinceSeen_RefusedWhole([Values] bool isFirst, [Values] bool isCleared)
        {
            var request = Seen();
            var changed = isCleared ? default : new SkillBarSlot { SkillId = new ContentId("whirlwind") };
            var bar = Bar();
            bar[isFirst ? First : Second] = changed;

            _sim.Queue(request);
            _sim.Tick();

            Assert.That(Rejections(), Is.EqualTo(new[] { "The skill bar changed." }));
            AssertBar(isFirst ? changed : _skill, isFirst ? _item : changed);
        }

        /// <summary>Looping changes nothing the player dragged: the slots go with the flags they have now.</summary>
        [Test]
        public void Swap_LoopedSinceSeen_SwapsAsItIs()
        {
            var request = Seen();
            var bar = Bar();
            bar[Second] = new SkillBarSlot { ItemId = _item.ItemId, IsLooped = true };

            _sim.Queue(request);
            _sim.Tick();

            AssertBar(new SkillBarSlot { ItemId = _item.ItemId, IsLooped = true }, _skill);
        }

        [TestCase(-1, Second)]
        [TestCase(First, -1)]
        [TestCase(30, Second)]
        [TestCase(First, 30)]
        public void Swap_NoSuchSlot_Refused(int from, int to)
        {
            var request = Seen();
            request.From = from;
            request.To = to;

            _sim.Queue(request);
            _sim.Tick();

            Assert.That(Rejections(), Is.EqualTo(new[] { "No such skill bar slot." }));
            AssertBar(_skill, _item);
        }

        [Test]
        public void Swap_NotACharacter_Refused()
        {
            var request = Seen();
            request.Character = _sim.Stash;

            _sim.Queue(request);
            _sim.Tick();

            Assert.That(Rejections(), Is.EqualTo(new[] { "Only a character has a skill bar." }));
        }

        /// <summary>The second one no longer finds what the player saw.</summary>
        [Test]
        public void Swap_TwiceInOneTick_OnlyOnce()
        {
            _sim.Queue(Seen());
            _sim.Queue(Seen());
            _sim.Tick();

            AssertBar(_item, _skill);
            Assert.That(Rejections(), Is.EqualTo(new[] { "The skill bar changed." }));
        }

        /// <summary>Of two swaps of one slot, the one with the lower other slot goes first, whichever was asked first.</summary>
        [Test]
        public void Swap_TwoOfOneSlot_SameBarInEitherOrder([Values] bool isReversed)
        {
            var other = new SkillBarSlot { SkillId = new ContentId("whirlwind") };
            var bar = Bar();
            bar[Other] = other;
            var far = Seen();
            var near = new SwapSkillBarSlotsRequest { Character = _hero, From = First, FromSkillId = _skill.SkillId, To = Other, ToSkillId = other.SkillId };

            _sim.Queue(isReversed ? near : far);
            _sim.Queue(isReversed ? far : near);
            _sim.Tick();

            AssertBar(other, _item);
            Assert.That(Parts(Bar()[Other]), Is.EqualTo(Parts(_skill)));
            Assert.That(Rejections(), Is.EqualTo(new[] { "The skill bar changed." }));
        }

        /// <summary>The slot is filled anew first, and the swap takes it as it is then.</summary>
        [Test]
        public void Swap_AndUnloopedInTheSameTick_SwapsItUnlooped()
        {
            _sim.Queue(Seen());
            _sim.Queue(new SetSkillBarSlotRequest { Character = _hero, Slot = First, SkillId = _skill.SkillId });
            _sim.Tick();

            Assert.That(Rejections(), Is.Empty);
            AssertBar(_item, new SkillBarSlot { SkillId = _skill.SkillId });
        }

        private SwapSkillBarSlotsRequest Seen()
        {
            return new SwapSkillBarSlotsRequest { Character = _hero, From = First, FromSkillId = _skill.SkillId, To = Second, ToItemId = _item.ItemId };
        }

        private DynamicBuffer<SkillBarSlot> Bar()
        {
            return _sim.EntityManager.GetBuffer<SkillBarSlot>(_hero);
        }

        private void AssertBar(SkillBarSlot first, SkillBarSlot second)
        {
            var bar = Bar();
            Assert.That(Parts(bar[First]), Is.EqualTo(Parts(first)));
            Assert.That(Parts(bar[Second]), Is.EqualTo(Parts(second)));
        }

        private (ContentId, ContentId, bool) Parts(SkillBarSlot slot)
        {
            return (slot.SkillId, slot.ItemId, slot.IsLooped);
        }

        /// <summary>The reasons of the newest tick's refusals.</summary>
        private string[] Rejections()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
