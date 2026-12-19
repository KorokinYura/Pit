using System;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pit.Analyzers
{
    /// <summary>PIT0004: no type of Pit's is named after a vague word.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class VagueTypeNameAnalyzer : DiagnosticAnalyzer
    {
        private static readonly ImmutableArray<string> VagueEndings = ImmutableArray.Create("Manager", "Helper", "Util", "Utils", "Data");

        /// <summary>The full name as C# writes it, the reason in a comment beside it.</summary>
        private static readonly ImmutableHashSet<string> Allowed = ImmutableHashSet.Create(
            // The bridge between a snapshot and its view, by the name CLAUDE.md (rule 8) and the guidelines give it.
            "Pit.Presentation.ObservableData<T>");

        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "PIT0004",
            "Vague type name",
            "'{0}' ends in the vague word '{1}': name the type after what it does or holds",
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
                if (start.Compilation.AssemblyName?.StartsWith("Pit.", StringComparison.Ordinal) == true)
                {
                    start.RegisterSyntaxNodeAction(
                        Check,
                        SyntaxKind.ClassDeclaration,
                        SyntaxKind.StructDeclaration,
                        SyntaxKind.InterfaceDeclaration,
                        SyntaxKind.RecordDeclaration,
                        SyntaxKind.RecordStructDeclaration,
                        SyntaxKind.EnumDeclaration,
                        SyntaxKind.DelegateDeclaration);
                }
            });
        }

        private static void Check(SyntaxNodeAnalysisContext context)
        {
            var identifier = context.Node is DelegateDeclarationSyntax function
                ? function.Identifier
                : ((BaseTypeDeclarationSyntax)context.Node).Identifier;
            string? ending = VagueEndings.FirstOrDefault(word => identifier.ValueText.EndsWith(word, StringComparison.Ordinal));
            if (ending == null)
            {
                return;
            }

            var type = context.SemanticModel.GetDeclaredSymbol(context.Node, context.CancellationToken);
            if (type != null && !Allowed.Contains(type.ToDisplayString()))
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, identifier.GetLocation(), type.Name, ending));
            }
        }
    }
}
