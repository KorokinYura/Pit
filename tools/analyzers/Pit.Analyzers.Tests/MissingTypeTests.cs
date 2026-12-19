using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    /// <summary>PIT0005: a rule that can't find a type it knows by name says so instead of falling silent.</summary>
    public sealed class MissingTypeTests
    {
        private const string EmptyEntities = "namespace Unity.Entities { public struct Entity { } }";

        private const string Source = "public sealed class Window { }";

        [TestCase("Pit.UI")]
        [TestCase("Pit.Presentation")]
        [TestCase("Pit.DevTools")]
        public void WorldWriteRule_WithoutItsTypes_SaysSoOnce(string assembly)
        {
            var code = new AnalyzedCode(new WorldWriteAnalyzer(), assembly, Source, entities: EmptyEntities);

            Assert.That(code.Reports, Is.EqualTo(new[]
            {
                $"Warning PIT0005: PIT0002 can't check {assembly} in full: Unity.Entities.EntityManager, Unity.Entities.EntityCommandBuffer, Unity.Entities.EntityCommandBuffer+ParallelWriter not found, or found twice",
            }));
        }

        [Test]
        public void StructuralChangeRule_WithoutItsTypes_SaysSoOnce()
        {
            var code = new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Source, entities: EmptyEntities);

            Assert.That(code.Reports, Is.EqualTo(new[]
            {
                "Warning PIT0005: PIT0003 can't check Pit.Sim in full: Unity.Entities.EntityManager, Unity.Entities.ISystem, Unity.Entities.ComponentSystemBase not found, or found twice",
            }));
        }

        [Test]
        public void AmbiguousType_IsMissing()
        {
            const string SameName = "namespace Unity.Entities { public struct EntityCommandBuffer { } }";

            var code = new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.UI", Source, other: SameName);

            Assert.That(code.Reports, Has.Exactly(1).Contains("in full: Unity.Entities.EntityCommandBuffer, Unity.Entities.EntityCommandBuffer+ParallelWriter not found"));
        }

        [Test]
        public void AssemblyWithoutEntities_OrOutsideTheRules_IsLeftAlone()
        {
            new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.UI", Source, entities: null).AssertNoHits();
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Source, entities: null).AssertNoHits();
            new AnalyzedCode(new WorldWriteAnalyzer(), "Pit.Save", Source, entities: EmptyEntities).AssertNoHits();
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Unity.Physics", Source, entities: EmptyEntities).AssertNoHits();
        }
    }
}
