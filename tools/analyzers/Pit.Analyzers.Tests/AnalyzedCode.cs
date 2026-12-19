using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    /// <summary>
    /// Runs one analyzer over C# source compiled as a given assembly, against stand-ins for the Unity types the rules know
    /// (<see cref="UnityStubs"/>).
    /// </summary>
    public sealed class AnalyzedCode
    {
        /// <summary>A source line that ends with this comment is expected to be reported, every other line is not.</summary>
        private const string HitMark = "// hit";

        private static readonly CSharpCompilationOptions Library = new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true);

        private static readonly CSharpParseOptions UnityLanguage = new(LanguageVersion.CSharp9);

        private static readonly ImmutableArray<MetadataReference> Framework =
            ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) == "netstandard.dll")
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToImmutableArray();

        private static readonly MetadataReference Engine = Compile("UnityEngine", Framework, ("Engine.cs", UnityStubs.Engine)).ToMetadataReference();

        private readonly ImmutableArray<Diagnostic> _reported;
        private readonly string _source;

        /// <param name="entities">The source of the referenced Unity.Entities; null for no such reference.</param>
        /// <param name="other">The source of one more referenced assembly.</param>
        public AnalyzedCode(
            DiagnosticAnalyzer analyzer,
            string assembly,
            string source,
            string fileName = "Source.cs",
            string generated = "",
            string? entities = UnityStubs.Entities,
            string other = "")
        {
            _source = source;
            var references = Framework.Add(Engine).Add(Compile("Other", Framework, ("Other.cs", other)).ToMetadataReference());
            if (entities != null)
            {
                references = references.Add(Compile("Unity.Entities", Framework, ("Entities.cs", entities)).ToMetadataReference());
            }

            var compilation = Compile(assembly, references, (fileName, source), ("Extra.g.cs", generated));
            _reported = compilation.WithAnalyzers(ImmutableArray.Create(analyzer)).GetAnalyzerDiagnosticsAsync().Result;
        }

        public IEnumerable<string> Reports => _reported.Select(diagnostic => $"{diagnostic.Severity} {diagnostic.Id}: {diagnostic.GetMessage()}");

        public IEnumerable<string> Messages => _reported.Select(diagnostic => diagnostic.GetMessage());

        /// <summary>The rule reported every marked line once and nothing else.</summary>
        public void AssertHits(string rule)
        {
            string[] lines = _source.Split('\n');
            var expected = Enumerable.Range(1, lines.Length).Where(line => lines[line - 1].TrimEnd().EndsWith(HitMark, StringComparison.Ordinal));
            var actual = _reported.OrderBy(diagnostic => diagnostic.Location.SourceSpan.Start);

            Assert.That(
                actual.Select(diagnostic => $"{diagnostic.Severity} {diagnostic.Id} line {diagnostic.Location.GetLineSpan().StartLinePosition.Line + 1}"),
                Is.EqualTo(expected.Select(line => $"Warning {rule} line {line}")));
        }

        public void AssertNoHits()
        {
            Assert.That(_reported, Is.Empty);
        }

        private static CSharpCompilation Compile(string assembly, ImmutableArray<MetadataReference> references, params (string FileName, string Source)[] files)
        {
            var trees = files.Select(file => CSharpSyntaxTree.ParseText(file.Source, UnityLanguage, file.FileName));
            var compilation = CSharpCompilation.Create(assembly, trees, references, Library);

            // A typo in a test's source must not pass for "nothing reported".
            Assert.That(compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error), Is.Empty);
            return compilation;
        }
    }
}
