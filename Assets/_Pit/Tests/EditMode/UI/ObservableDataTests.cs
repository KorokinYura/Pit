using NUnit.Framework;
using Pit.Presentation;

namespace Pit.Tests.UI
{
    public sealed class ObservableDataTests
    {
        /// <summary>A view starts at version 0, so it draws the first value, and again only after a <c>Set</c>.</summary>
        [Test]
        public void Version_ChangesWithEverySet()
        {
            const uint NeverDrawn = 0;
            var data = new ObservableData<int>(3);
            uint first = data.Version;
            Assert.That(first, Is.Not.EqualTo(NeverDrawn));

            data.Set(5);

            Assert.That(data.Value, Is.EqualTo(5));
            Assert.That(data.Version, Is.Not.EqualTo(first));
        }
    }
}
