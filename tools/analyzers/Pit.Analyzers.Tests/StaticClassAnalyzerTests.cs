using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    public sealed class StaticClassAnalyzerTests
    {
        private const string Source = @"
public static class Formulas // hit
{
    public const int One = 1;
}

public sealed class Outer
{
    private static class Nested // hit
    {
    }
}

public struct Rules
{
    public static int Cap() => 1;
}

public sealed class Refusals
{
    public const string None = """";
}";

        [Test]
        public void StaticClass_InSim_IsReported()
        {
            new AnalyzedCode(new StaticClassAnalyzer(), "Pit.Sim", Source).AssertHits("PIT0001");
        }

        [TestCase("Pit.UI")]
        [TestCase("Pit.Sim.Extra")]
        [TestCase("Unity.Entities.Hybrid")]
        public void StaticClass_OutsideSim_IsAllowed(string assembly)
        {
            new AnalyzedCode(new StaticClassAnalyzer(), assembly, Source).AssertNoHits();
        }

        [Test]
        public void StaticClass_InGeneratedCode_IsAllowed()
        {
            new AnalyzedCode(new StaticClassAnalyzer(), "Pit.Sim", Source, "Source.g.cs").AssertNoHits();
        }
    }
}
