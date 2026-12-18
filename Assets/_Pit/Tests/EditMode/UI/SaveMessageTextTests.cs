using System;
using NUnit.Framework;
using Pit.Commands;
using Pit.Tests.Support;
using Pit.UI;

namespace Pit.Tests.UI
{
    /// <summary>Decision 68: every kind of save notice has its own words; a kind without them is a bug, not a silent fallback.</summary>
    public sealed class SaveMessageTextTests
    {
        [Test]
        public void EveryKind_HasItsOwnText()
        {
            var text = new SaveMessageText(TestSettings.Make());
            var kinds = (SaveNoticeKind[])Enum.GetValues(typeof(SaveNoticeKind));
            foreach (var kind in kinds)
            {
                Assert.That(text.TextOf(new SaveNotice(kind, "saves", new[] { "save.json.broken" })), Is.Not.Empty, kind.ToString());
            }

            Assert.That(text.TextOf(new SaveNotice(SaveNoticeKind.NotSaving, "saves")), Is.EqualTo("The save could not be read and is left as it is. This game will not be saved."));
        }

        [Test]
        public void UnknownKind_Throws()
        {
            var text = new SaveMessageText(TestSettings.Make());

            Assert.Throws<ArgumentOutOfRangeException>(() => text.TextOf(new SaveNotice((SaveNoticeKind)99, "saves")));
        }
    }
}
