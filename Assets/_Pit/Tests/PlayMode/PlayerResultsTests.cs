using System.Xml;
using NUnit.Framework;
using NUnit.Framework.Internal;

namespace Pit.Tests.PlayMode
{
    public sealed class PlayerResultsTests
    {
        [Test]
        public void OnlyTheFlagNamesAFile()
        {
            var results = new PlayerResults();

            Assert.That(results.ChooseFile(new[] { "Pit.exe", PlayerResults.FileFlag, "X:/player.xml" }), Is.EqualTo("X:/player.xml"));
            Assert.That(results.ChooseFile(new[] { "Pit.exe" }), Is.Null);
            Assert.That(results.ChooseFile(new[] { "Pit.exe", PlayerResults.FileFlag }), Is.Null);
            Assert.That(results.ChooseFile(new[] { "Pit.exe", PlayerResults.FileFlag, " " }), Is.Null);
        }

        [Test]
        public void TheReport_HasTheCountsTheOutputAndWhatDrew()
        {
            var test = new TestSuite("Some<Tests>");
            var result = test.MakeTestResult();
            result.OutWriter.Write("[Perf] 5 ms");
            result.SetResult(NUnit.Framework.Interfaces.ResultState.Success);

            var document = new XmlDocument();
            document.LoadXml(new PlayerResults().Report(result));

            var run = document.DocumentElement!;
            Assert.That(run.Name, Is.EqualTo("test-run"));
            Assert.That((run.GetAttribute("total"), run.GetAttribute("passed"), run.GetAttribute("failed"), run.GetAttribute("skipped"), run.GetAttribute("inconclusive")), Is.EqualTo(("0", "0", "0", "0", "0")));
            Assert.That(run.SelectSingleNode("test-suite/output")!.InnerText, Is.EqualTo("[Perf] 5 ms"));
            var environment = (XmlElement)run.SelectSingleNode("environment")!;
            Assert.That(environment.GetAttribute("graphics-api"), Is.EqualTo(UnityEngine.SystemInfo.graphicsDeviceType.ToString()));
            Assert.That(environment.GetAttribute("threading-mode"), Is.EqualTo(UnityEngine.SystemInfo.renderingThreadingMode.ToString()));
            Assert.That(environment.GetAttribute("scripting-backend"), Is.Not.Empty);
        }
    }
}
