using System.Globalization;
using NUnit.Framework;
using Pit.UI.Wiki;

namespace Pit.Tests.UI.Wiki
{
    public sealed class ChanceTextTests
    {
        [TestCase(1.0, "100%")]
        [TestCase(0.4, "40%")]
        [TestCase(0.125, "12.5%")]
        [TestCase(0.005, "0.5%")]
        [TestCase(0.001, "0.1%")]
        [TestCase(0.001 / 24, "0.0042%")]
        [TestCase(0.01, "1%")]
        [TestCase(0.0125, "1.3%", Description = "a half goes up")]
        [TestCase(0.00994, "0.99%")]
        [TestCase(0.00996, "1%", Description = "rounded up to 1%")]
        [TestCase(0.000996, "0.1%", Description = "rounded up to the next place")]
        [TestCase(0.99949, "99.9%")]
        [TestCase(0.9999, "99.9%", Description = "only a sure drop says 100%")]
        [TestCase(0.0, "0%")]
        public void ChanceText_Of(double chance, string text)
        {
            Assert.That(new ChanceText().Of(chance), Is.EqualTo(text));
        }

        [Test]
        public void ChanceText_OfAPcWithDecimalCommas_KeepsThePoint()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                Assert.That(new ChanceText().Of(0.125), Is.EqualTo("12.5%"));
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }
    }
}
