using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    public sealed class VagueTypeNameAnalyzerTests
    {
        private const string Source = @"
public class UnitManager { } // hit
public struct PathHelper { } // hit
public interface IMathUtil { } // hit
public static class TextUtils { } // hit
public enum SlotData { None } // hit
public delegate void SendData(); // hit
public record SaveData; // hit
public class CacheData<T> { } // hit
public class Outer
{
    private struct RowData { } // hit
    private int _rowData;
    private int ReadData() => _rowData;
}

public class ManagerList { }
public class Metadata { }
public class Utility { }
public class Database { }";

        [TestCase("Pit.Sim")]
        [TestCase("Pit.UI")]
        [TestCase("Pit.Tests.EditMode")]
        [TestCase("Pit.NewAssembly")]
        public void VagueName_InAnyPitAssembly_IsReported(string assembly)
        {
            new AnalyzedCode(new VagueTypeNameAnalyzer(), assembly, Source).AssertHits("PIT0004");
        }

        [TestCase("Unity.Collections")]
        [TestCase("Pitch")]
        public void VagueName_OutsidePit_IsAllowed(string assembly)
        {
            new AnalyzedCode(new VagueTypeNameAnalyzer(), assembly, Source).AssertNoHits();
        }

        [Test]
        public void VagueName_InGeneratedCode_IsAllowed()
        {
            new AnalyzedCode(new VagueTypeNameAnalyzer(), "Pit.Sim", Source, "Source.g.cs").AssertNoHits();
        }

        [Test]
        public void ObservableData_IsTheOnlyTypeOfThatNameAllowed()
        {
            const string Exception = @"
namespace Pit.Presentation
{
    public class ObservableData<T> { }
    public class ObservableData { } // hit
}

namespace Pit.UI
{
    public class ObservableData<T> { } // hit
}";

            new AnalyzedCode(new VagueTypeNameAnalyzer(), "Pit.Presentation", Exception).AssertHits("PIT0004");
        }
    }
}
