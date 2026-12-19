using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pit.Analyzers
{
    /// <summary>
    /// PIT0005: the rules know Unity's types by name. One that a package update moved or renamed, or that two references
    /// declare, would switch a rule off without a word; this says so.
    /// </summary>
    internal sealed class MissingTypeRule
    {
        public static readonly DiagnosticDescriptor Descriptor = new DiagnosticDescriptor(
            "PIT0005",
            "A rule of Pit's analyzers can't find its types",
            "{0} can't check {1} in full: {2} not found, or found twice",
            "Pit",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        private readonly string _rule;
        private readonly string[] _types;

        /// <param name="rule">The id of the rule that needs the types.</param>
        /// <param name="types">Their metadata names.</param>
        public MissingTypeRule(string rule, params string[] types)
        {
            _rule = rule;
            _types = types;
        }

        public void Check(CompilationAnalysisContext context)
        {
            var compilation = context.Compilation;
            if (compilation.ReferencedAssemblyNames.All(assembly => assembly.Name != "Unity.Entities"))
            {
                return;
            }

            string missing = string.Join(", ", _types.Where(type => compilation.GetTypeByMetadataName(type) == null));
            if (missing.Length > 0)
            {
                context.ReportDiagnostic(Diagnostic.Create(Descriptor, Location.None, _rule, compilation.AssemblyName, missing));
            }
        }
    }
}
