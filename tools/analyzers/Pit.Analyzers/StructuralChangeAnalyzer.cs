using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Pit.Analyzers
{
    /// <summary>
    /// PIT0003: in the simulation entities are created, destroyed and restructured through an <c>EntityCommandBuffer</c>,
    /// never directly on <c>EntityManager</c>. Only a system's <c>OnCreate</c> and <c>OnDestroy</c>, and the private
    /// methods and local functions that nothing but they call, may do it directly: they run outside the tick. What they
    /// hand out as a delegate (a lambda, a method taken by name) may run in any later update, so it is reported.
    /// </summary>
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public sealed class StructuralChangeAnalyzer : DiagnosticAnalyzer
    {
        private static readonly DiagnosticDescriptor Rule = new DiagnosticDescriptor(
            "PIT0003",
            "Direct structural change in the simulation",
            "EntityManager.{0} is a structural change: record it in an EntityCommandBuffer played back at the end of OnUpdate",
            "Pit",
            DiagnosticSeverity.Warning,
            isEnabledByDefault: true,
            customTags: WellKnownDiagnosticTags.CompilationEnd);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => ImmutableArray.Create(Rule, MissingTypeRule.Descriptor);

        public override void Initialize(AnalysisContext context)
        {
            context.EnableConcurrentExecution();
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.RegisterCompilationStartAction(start =>
            {
                if (start.Compilation.AssemblyName != "Pit.Sim")
                {
                    return;
                }

                var entities = new EntitiesApi(start.Compilation);
                var changes = new ConcurrentBag<(ISymbol? Caller, Diagnostic Report)>();
                var calls = new ConcurrentBag<(ISymbol? Caller, IMethodSymbol Method)>();
                start.RegisterOperationAction(
                    operation => Collect(operation, entities, changes, calls),
                    OperationKind.Invocation,
                    OperationKind.MethodReference);
                start.RegisterCompilationEndAction(end => Report(end, entities, changes, calls));
                start.RegisterCompilationEndAction(
                    new MissingTypeRule(Rule.Id, EntitiesApi.EntityManager, EntitiesApi.SystemInterface, EntitiesApi.SystemClass).Check);
            });
        }

        private static void Collect(
            OperationAnalysisContext context,
            EntitiesApi entities,
            ConcurrentBag<(ISymbol? Caller, Diagnostic Report)> changes,
            ConcurrentBag<(ISymbol? Caller, IMethodSymbol Method)> calls)
        {
            var method = entities.MethodOf(context.Operation);
            if (method == null)
            {
                return;
            }

            var caller = CallerOf(context);
            if (entities.IsStructuralChange(method))
            {
                changes.Add((caller, Diagnostic.Create(Rule, context.Operation.Syntax.GetLocation(), method.Name)));
            }
            else if (SymbolEqualityComparer.Default.Equals(method.ContainingAssembly, context.Compilation.Assembly))
            {
                calls.Add((caller, WholeOf(method)));
            }
        }

        /// <summary>The method or local function that runs the operation; null when a delegate may run it at any time.</summary>
        private static ISymbol? CallerOf(OperationAnalysisContext context)
        {
            if (context.Operation is IMethodReferenceOperation)
            {
                return null;
            }

            for (var parent = context.Operation.Parent; parent != null; parent = parent.Parent)
            {
                switch (parent)
                {
                    case IAnonymousFunctionOperation:
                        return null;
                    case ILocalFunctionOperation function:
                        return function.Symbol;
                }
            }

            return context.ContainingSymbol is IMethodSymbol method ? WholeOf(method) : context.ContainingSymbol;
        }

        /// <summary>One symbol for a method, whatever its type arguments and whichever half of a partial method it is.</summary>
        private static IMethodSymbol WholeOf(IMethodSymbol method)
        {
            var declared = method.OriginalDefinition;
            return declared.PartialDefinitionPart ?? declared;
        }

        private static void Report(
            CompilationAnalysisContext context,
            EntitiesApi entities,
            ConcurrentBag<(ISymbol? Caller, Diagnostic Report)> changes,
            ConcurrentBag<(ISymbol? Caller, IMethodSymbol Method)> calls)
        {
            if (changes.IsEmpty)
            {
                return;
            }

            var called = new HashSet<ISymbol>(calls.Select(call => call.Method), SymbolEqualityComparer.Default);

            // The methods an update may reach. Starts empty and takes in what a caller outside OnCreate and OnDestroy calls,
            // until a pass adds nothing.
            var reachable = new HashSet<ISymbol>(SymbolEqualityComparer.Default);
            bool IsLifetime(ISymbol? caller) => caller is IMethodSymbol method
                && !reachable.Contains(method)
                && (entities.IsSystemLifetime(method) || (called.Contains(method) && AreCallersInSight(method)));
            List<IMethodSymbol> found;
            do
            {
                found = calls
                    .Where(call => !reachable.Contains(call.Method) && !IsLifetime(call.Caller))
                    .Select(call => call.Method)
                    .ToList();
                reachable.UnionWith(found);
            }
            while (found.Count > 0);

            foreach (var (caller, report) in changes)
            {
                if (!IsLifetime(caller))
                {
                    context.ReportDiagnostic(report);
                }
            }
        }

        /// <summary>
        /// Nothing outside the type can call the method. An interface's explicit implementation is private too, but it is
        /// called through the interface, never by its own symbol, so no call of it is ever seen.
        /// </summary>
        private static bool AreCallersInSight(IMethodSymbol method)
        {
            return method.MethodKind == MethodKind.LocalFunction || method.DeclaredAccessibility == Accessibility.Private;
        }
    }
}
