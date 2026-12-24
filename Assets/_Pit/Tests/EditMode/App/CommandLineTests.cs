using NUnit.Framework;
using Pit.App;

namespace Pit.Tests.App
{
    public sealed class CommandLineTests
    {
        private const string Flag = "-pitFlag";

        [Test]
        public void ValueAfter_TheArgumentBehindTheFirstFlag()
        {
            Assert.That(new CommandLine(new[] { "Pit.exe", Flag, "X:/a", Flag, "X:/b" }).ValueAfter(Flag), Is.EqualTo("X:/a"));
        }

        [Test]
        public void ValueAfter_NoFlagOrNoValue_Null()
        {
            Assert.That(new CommandLine(new[] { "Pit.exe" }).ValueAfter(Flag), Is.Null);
            Assert.That(new CommandLine(new[] { "Pit.exe", Flag }).ValueAfter(Flag), Is.Null);
            Assert.That(new CommandLine(new[] { "Pit.exe", Flag, " " }).ValueAfter(Flag), Is.Null);
            Assert.That(new CommandLine(new[] { "Pit.exe", "-PITFLAG", "X:/a" }).ValueAfter(Flag), Is.Null, "flags are case-sensitive");
        }
    }
}
