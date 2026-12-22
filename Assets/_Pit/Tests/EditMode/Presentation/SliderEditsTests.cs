using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Presentation
{
    public sealed class SliderEditsTests
    {
        private readonly Entity _hero = new Entity { Index = 1, Version = 1 };
        private readonly Entity _mate = new Entity { Index = 2, Version = 1 };
        private RecordingCharacterSender _sent = null!;
        private SearchRadiusEdits _search = null!;

        [SetUp]
        public void SetUp()
        {
            _sent = new RecordingCharacterSender();
            _search = new SearchRadiusEdits(_sent);
        }

        /// <summary>The simulation keeps the larger of two requests in one tick; only the last value is sent.</summary>
        [Test]
        public void TwoChangesBeforeASend_LastWins()
        {
            _search.Want(_hero, 12f);
            _search.Want(_hero, 5f);
            _search.Send(10);
            _search.Send(11);

            Assert.That(_sent.SearchRadii, Is.EqualTo(new[] { (_hero, 5f) }));
        }

        [Test]
        public void ChangeAfterASendInTheSameTick_WaitsForTheNextTick()
        {
            _search.Want(_hero, 12f);
            _search.Send(10);

            _search.Want(_hero, 5f);
            _search.Send(10);
            Assert.That(_sent.SearchRadii, Is.EqualTo(new[] { (_hero, 12f) }), "one request per tick");

            _search.Send(11);
            Assert.That(_sent.SearchRadii, Is.EqualTo(new[] { (_hero, 12f), (_hero, 5f) }));
        }

        [Test]
        public void EditingUntilTheWorldHasApplied()
        {
            Assert.That(_search.IsEditing(_hero, 10), Is.False, "nothing wanted");

            _search.Want(_hero, 7f);
            Assert.That(_search.IsEditing(_hero, 10), Is.True, "unsent");
            _search.Send(10);
            Assert.That(_search.IsEditing(_hero, 10), Is.True, "sent, the world of tick 10 has not applied it");
            Assert.That(_search.IsEditing(_hero, 11), Is.False, "applied in tick 11");

            // Nobody asks of it: its window is closed.
            _search.Send(11);
            Assert.That(_search.IsEditing(_hero, 10), Is.False, "the finished edit is dropped");
        }

        [Test]
        public void Settings_IndependentPerCharacter()
        {
            var heal = new HealThresholdEdits(_sent);
            var mana = new ManaThresholdEdits(_sent);
            mana.Want(_hero, 25);
            heal.Want(_hero, 40);
            heal.Want(_mate, 60);
            _search.Want(_hero, 7f);
            Assert.That(_search.IsEditing(_mate, 10), Is.False);

            heal.Send(10);
            Assert.That(_sent.HealThresholds, Is.EqualTo(new[] { (_hero, 40), (_mate, 60) }));
            Assert.That(_sent.SearchRadii, Is.Empty, "each setting is sent on its own");
            Assert.That(_sent.ManaThresholds, Is.Empty);
            mana.Send(10);
            Assert.That(_sent.ManaThresholds, Is.EqualTo(new[] { (_hero, 25) }));
            Assert.That(_sent.HealThresholds, Has.Count.EqualTo(2));

            heal.Want(_hero, 45);
            Assert.That(heal.IsEditing(_mate, 11), Is.False, "applied");
            Assert.That(heal.IsEditing(_hero, 11), Is.True, "wanted anew");
            Assert.That(_search.IsEditing(_hero, 11), Is.True, "unsent");
        }
    }
}
