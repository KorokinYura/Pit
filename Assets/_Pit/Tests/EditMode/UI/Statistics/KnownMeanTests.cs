using NUnit.Framework;
using Pit.UI.Statistics;

namespace Pit.Tests.UI.Statistics
{
    public sealed class KnownMeanTests
    {
        /// <summary>A frame the card's time was not got of (0) doesn't pull the mean down.</summary>
        [Test]
        public void Zeros_AreNoReadings_TakeStartsAnew()
        {
            var mean = default(KnownMean);
            mean.Add(4.0);
            mean.Add(0.0);
            mean.Add(8.0);

            Assert.That(mean.Take(), Is.EqualTo(6.0));
            Assert.That(mean.Take(), Is.Zero, "nothing since");
            mean.Add(0.0);
            Assert.That(mean.Take(), Is.Zero, "nothing known");
        }
    }
}
