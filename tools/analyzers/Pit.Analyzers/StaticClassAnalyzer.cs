using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pit.Analyzers
{
    /// <summary>PIT0001: the simulation has no static class; formulas are methods on rules singletons.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class StaticClassAnalyzer : DiagnosticAnalyzer
    {
        /// <summary>
        /// Classes a framework requires to be static: the full name as C# writes it, the reason in a comment beside it.
        /// None so far.
        /// </summary>
        private static readonly ImmutableHashSet<string> Allowed = ImmutableHashSet<string>.Empty;

        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "PIT0001",
            "Static class in the simulation",
            "'{0}' is a static class: put formulas on a rules singleton and other logic into a system or a small struct",
            "Pit",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterCompilationStartAction(start =>
            {
                if (start.Compilation.AssemblyName == "Pit.Sim")
                {
                    start.RegisterSyntaxNodeAction(Check, SyntaxKind.ClassDeclaration);
                }
            });
        }

        private static void Check(SyntaxNodeAnalysisContext context)
        {
            var declaration = (ClassDeclarationSyntax)context.Node;
            var type = context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken);
            if (type is { IsStatic: true } && !Allowed.Contains(type.ToDisplayString()))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, declaration.Identifier.GetLocation(), type.Name));
            }
        }
    }
}
