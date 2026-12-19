using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Pit.Analyzers
{
    /// <summary>PIT0002: presentation, the UI and the debug tools only read the world; their actions are commands.</summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class WorldWriteAnalyzer : DiagnosticAnalyzer
    {
        private static readonly ImmutableHashSet<string> ReadingAssemblies = ImmutableHashSet.Create("Pit.UI", "Pit.Presentation", "Pit.DevTools");

        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "PIT0002",
            "World write outside the simulation",
            "{0} is not a read: this assembly only reads the world, so send the action through a command sender",
            "Pit",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule, MissingTypeRule.Descriptor);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterCompilationStartAction(start =>
            {
                if (!ReadingAssemblies.Contains(start.Compilation.AssemblyName ?? string.Empty))
                {
                    return;
                }

                var entities = new EntitiesApi(start.Compilation);
                start.RegisterOperationAction(
                    operation => Check(operation, entities),
                    OperationKind.Invocation,
                    OperationKind.MethodReference,
                    OperationKind.ObjectCreation);
                start.RegisterCompilationEndAction(
                    new MissingTypeRule(Rule.Id, EntitiesApi.EntityManager, EntitiesApi.CommandBuffer, EntitiesApi.ParallelWriter).Check);
            });
        }

        private static void Check(OperationAnalysisContext context, EntitiesApi entities)
        {
            string? write = entities.WriteOf(context.Operation);
            if (write != null)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), write));
            }
        }
    }
}
