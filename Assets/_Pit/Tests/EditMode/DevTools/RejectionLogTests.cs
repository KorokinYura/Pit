using System.Linq;
using NUnit.Framework;
using Pit.DevTools;
using Pit.Presentation.Input;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    /// <summary>Decision 79: the newest refusals, kept from the presentation's shared read.</summary>
    public sealed class RejectionLogTests
    {
        private SimTestWorld _sim = null!;
        private TickClock _clock = null!;
        private Rejections _rejections = null!;
        private DevToolsConfig _config = null!;
        private RejectionLog _log = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(decisions: false, ticks: 1);
            _clock = new TickClock(_sim.World);
            _rejections = new Rejections(_sim.World, _clock);
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.RejectionCount = 3;
            _log = new RejectionLog(_rejections, _config);
        }

        [TearDown]
        public void DisposeWorld()
        {
            Object.DestroyImmediate(_config);
            _sim.Dispose();
        }

        [Test]
        public void Collect_NewestFirst_AtMostCount()
        {
            foreach (string reason in new[] { "one", "two", "three", "four" })
            {
                Refuse(reason);
                _log.Collect();
            }

            Assert.That(_log.Lines, Is.EqualTo(new[] { "four", "three", "two" }));
        }

        /// <summary>A read is taken once, however many frames it stays the newest; the version tells a view when to draw.</summary>
        [Test]
        public void Collect_TheSameReadAgain_AddsNothing()
        {
            Refuse("one");
            _log.Collect();
            uint version = _log.Version;

            _log.Collect();
            _clock.Observe(0f);
            _rejections.Sync();
            _log.Collect();

            Assert.That(_log.Lines, Is.EqualTo(new[] { "one" }));
            Assert.That(_log.Version, Is.EqualTo(version));
            Refuse("one");
            _log.Collect();
            Assert.That(_log.Lines, Is.EqualTo(new[] { "one", "one" }), "the same words refused again are another line");
            Assert.That(_log.Version, Is.Not.EqualTo(version));
        }

        /// <summary>A tick that refuses several commands gives a line for each.</summary>
        [Test]
        public void Collect_SeveralOfOneTick_AllKept()
        {
            Refuse("one", "two");
            _log.Collect();

            Assert.That(_log.Lines, Is.EqualTo(_rejections.Reasons.Reverse()), "the read's last is the newest");
            Assert.That(_log.Lines, Is.EquivalentTo(new[] { "one", "two" }));
        }

        /// <summary>The list is of refused commands: what the UI says of an action it never sent is not one, alone or beside a tick's.</summary>
        [Test]
        public void Collect_SaidByTheUi_NotListed()
        {
            _rejections.Say("said");
            Refuse("one");
            Assert.That(_rejections.Reasons, Is.EqualTo(new[] { "one", "said" }), "precondition: read together");
            _log.Collect();
            Assert.That(_log.Lines, Is.EqualTo(new[] { "one" }));
            uint version = _log.Version;

            _rejections.Say("said again");
            _clock.Observe(0f);
            _rejections.Sync();
            _log.Collect();

            Assert.That(_log.Lines, Is.EqualTo(new[] { "one" }));
            Assert.That(_log.Version, Is.EqualTo(version), "nothing to draw again");
        }

        private void Refuse(params string[] reasons)
        {
            _sim.TickRefusing(reasons);
            _clock.Observe(0f);
            _rejections.Sync();
        }
    }
}
