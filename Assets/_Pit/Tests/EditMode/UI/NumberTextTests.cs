using System.Globalization;
using System.Text;
using NUnit.Framework;
using Pit.UI.Common;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory.
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class NumberTextTests
    {
        private readonly StringBuilder _text = new StringBuilder();

        [TestCase(0L)]
        [TestCase(7L)]
        [TestCase(999L)]
        [TestCase(1000L)]
        [TestCase(1005L)]
        [TestCase(1234567L)]
        [TestCase(100000000L)]
        [TestCase(-1234L)]
        [TestCase(long.MaxValue)]
        [TestCase(long.MinValue)]
        public void AppendGrouped_AsN0(long value)
        {
            Assert.That(default(NumberText).AppendGrouped(_text.Clear(), value).ToString(), Is.EqualTo(value.ToString("N0", CultureInfo.InvariantCulture)));
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(125)]
        [TestCase(500)]
        [TestCase(1000)]
        [TestCase(999)]
        public void AppendPermilleAsPercent_AsOneDecimal(int permille)
        {
            string expected = (permille / 10f).ToString("0.#", CultureInfo.InvariantCulture) + "%";
            Assert.That(default(NumberText).AppendPermilleAsPercent(_text.Clear(), permille).ToString(), Is.EqualTo(expected));
        }

        [TestCase(0L)]
        [TestCase(5L)]
        [TestCase(50L)]
        [TestCase(125L)]
        [TestCase(200L)]
        [TestCase(12340L)]
        [TestCase(-75L)]
        public void AppendHundredths_AsTwoDecimals(long hundredths)
        {
            string expected = (hundredths / 100m).ToString("0.##", CultureInfo.InvariantCulture);
            Assert.That(default(NumberText).AppendHundredths(_text.Clear(), hundredths).ToString(), Is.EqualTo(expected));
        }

        [TestCase(0L)]
        [TestCase(5L)]
        [TestCase(30L)]
        [TestCase(125L)]
        [TestCase(-75L)]
        public void AppendOneDecimal_DecimalAlways(long tenths)
        {
            string expected = (tenths / 10m).ToString("0.0", CultureInfo.InvariantCulture);
            Assert.That(default(NumberText).AppendOneDecimal(_text.Clear(), tenths).ToString(), Is.EqualTo(expected));
        }

        [TestCase(0L)]
        [TestCase(1234567L)]
        [TestCase(-1234L)]
        [TestCase(long.MinValue)]
        public void AppendWhole_AsD(long value)
        {
            Assert.That(default(NumberText).AppendWhole(_text.Clear(), value).ToString(), Is.EqualTo(value.ToString(CultureInfo.InvariantCulture)));
        }

        [Test]
        public void Appending_AfterAWarmUp_AllocatesNothing()
        {
            var number = default(NumberText);
            // The builder's own buffer grows once, in the warm-up.
            Write(number);

            Assert.That(() => Write(number), Is.Not.AllocatingGCMemory(), "every method, extreme values");
            Assert.That(() => { number.AppendPermilleAsPercent(_text.Clear(), 125); }, Is.Not.AllocatingGCMemory(), "percent");
            Assert.That(() => { number.AppendWhole(_text.Clear(), 42); }, Is.Not.AllocatingGCMemory(), "whole");
        }

        private void Write(NumberText number)
        {
            number.AppendGrouped(_text.Clear(), long.MinValue);
            number.AppendGrouped(_text.Clear(), 1234567);
            number.AppendPermilleAsPercent(_text.Clear(), 125);
            number.AppendHundredths(_text.Clear(), long.MinValue);
            number.AppendWhole(_text.Clear(), long.MinValue);
        }
    }
}
