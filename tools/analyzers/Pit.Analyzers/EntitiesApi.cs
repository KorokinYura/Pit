using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Operations;

namespace Pit.Analyzers
{
    /// <summary>
    /// What a call on <c>EntityManager</c> or a command buffer does to the world, by symbol, never by the method's name
    /// alone. The lists name what is harmless (Entities 6.6.0), so a method a later version adds is reported until it is
    /// listed here.
    /// </summary>
    internal sealed class EntitiesApi
    {
        public const string EntityManager = "Unity.Entities.EntityManager";
        public const string CommandBuffer = "Unity.Entities.EntityCommandBuffer";
        public const string ParallelWriter = "Unity.Entities.EntityCommandBuffer+ParallelWriter";
        public const string SystemInterface = "Unity.Entities.ISystem";
        public const string SystemClass = "Unity.Entities.ComponentSystemBase";

        private static readonly ImmutableHashSet<string> Reads = ImmutableHashSet.Create(
            "Exists",
            "HasComponent",
            "HasBuffer",
            "HasChunkComponent",
            "IsEnabled",
            "GetEnabled",
            "IsComponentEnabled",
            "IsQueryValid",
            "GetName",
            "GetComponentData",
            "GetChunkComponentData",
            "GetComponentObject",
            "TryGetComponentObject",
            "GetCompanion",
            "GetSharedComponent",
            "GetSharedComponentManaged",
            "GetSharedComponentData",
            "GetSharedComponentDataBoxed",
            "GetSharedComponentIndex",
            "GetSharedComponentIndexManaged",
            "GetSharedComponentDataIndex",
            "GetSharedComponentCount",
            "GetSharedComponentOrderVersion",
            "GetSharedComponentOrderVersionManaged",
            "GetUnmanagedSharedComponentData",
            "GetUnmanagedSharedComponentDataIndex",
            "GetAllUniqueSharedComponents",
            "GetAllUniqueSharedComponentsManaged",
            "GetAllUniqueSharedComponentData",
            "GetComponentOrderVersion",
            "GetComponentCount",
            "GetComponentTypes",
            "GetAssignableComponentTypes",
            "GetStorageInfo",
            "GetChunk",
            "GetAllChunks",
            "GetAllChunksAndMetaChunks",
            "GetAllArchetypes",
            "GetAllEntities",
            "GetCreatedAndDestroyedEntities",
            "GetCreatedAndDestroyedEntitiesAsync",
            "GetEntityTypeHandle",
            "GetSharedComponentTypeHandle",
            "GetDynamicSharedComponentTypeHandle",
            "GetEntityQueryMask",
            "CreateEntityQuery",
            "CreateEntityRemapArray",
            "CanBeginExclusiveEntityTransaction",
            "CompleteAllJobs",
            "CompleteAllTrackedJobs",
            "CompleteDependencyBeforeRO",
            "CompleteDependencyBeforeRW",
            "Equals",
            "GetHashCode");

        /// <summary>A read only when its <c>isReadOnly</c> argument is the constant true; else it hands out write access.</summary>
        private static readonly ImmutableHashSet<string> ReadsWhenReadOnly = ImmutableHashSet.Create(
            "GetBuffer",
            "GetComponentTypeHandle",
            "GetBufferTypeHandle");

        /// <summary>Writes that move no entity to another chunk and create or destroy none.</summary>
        private static readonly ImmutableHashSet<string> WritesInPlace = ImmutableHashSet.Create(
            "SetComponentData",
            "SetChunkComponentData",
            "SetComponentEnabled",
            "SwapComponents",
            "SetName",
            "GetComponentDataRW",
            "GetDynamicComponentTypeHandle",
            "CreateArchetype");

        private readonly INamedTypeSymbol? _entityManager;
        private readonly INamedTypeSymbol? _commandBuffer;
        private readonly INamedTypeSymbol? _parallelWriter;
        private readonly INamedTypeSymbol? _systemInterface;
        private readonly INamedTypeSymbol? _systemClass;

        public EntitiesApi(Compilation compilation)
        {
            _entityManager = compilation.GetTypeByMetadataName(EntityManager);
            _commandBuffer = compilation.GetTypeByMetadataName(CommandBuffer);
            _parallelWriter = compilation.GetTypeByMetadataName(ParallelWriter);
            _systemInterface = compilation.GetTypeByMetadataName(SystemInterface);
            _systemClass = compilation.GetTypeByMetadataName(SystemClass);
        }

        /// <summary>
        /// The write a call, a <c>new</c> or a method taken as a delegate makes, as a message names it; null for anything
        /// else. Getting a command buffer counts too: what it is then handed to records the writes out of sight.
        /// </summary>
        public string? WriteOf(IOperation operation)
        {
            if (operation is IObjectCreationOperation creation)
            {
                return IsCommandBuffer(creation.Type) ? $"new {creation.Type!.Name}" : null;
            }

            var method = MethodOf(operation);
            if (method == null)
            {
                return null;
            }

            var target = TargetOf(method);
            string name = $"{(target ?? method.ContainingType).Name}.{method.Name}";
            if (IsEntityManager(target))
            {
                if (ReadsWhenReadOnly.Contains(method.Name))
                {
                    return IsReadOnly(operation) ? null : $"{name} without isReadOnly: true";
                }

                return Reads.Contains(method.Name) ? null : name;
            }

            bool isRecording = IsCommandBuffer(target) && method.Name != "Dispose";
            return isRecording || IsCommandBuffer(method.ReturnType) ? name : null;
        }

        /// <summary>The method creates or destroys entities, or moves them between chunks, at once.</summary>
        public bool IsStructuralChange(IMethodSymbol method)
        {
            return IsEntityManager(TargetOf(method))
                && !Reads.Contains(method.Name)
                && !ReadsWhenReadOnly.Contains(method.Name)
                && !WritesInPlace.Contains(method.Name);
        }

        /// <summary>
        /// The <c>OnCreate</c> or <c>OnDestroy</c> that Entities itself calls on a system, outside the tick; not another
        /// method of that name.
        /// </summary>
        public bool IsSystemLifetime(IMethodSymbol method)
        {
            if (method.IsOverride)
            {
                return method.Name is "OnCreate" or "OnDestroy" && method.Parameters.IsEmpty && IsSystemClass(method.ContainingType);
            }

            return _systemInterface != null
                && _systemInterface.GetMembers("OnCreate").Concat(_systemInterface.GetMembers("OnDestroy")).Any(
                    member => SymbolEqualityComparer.Default.Equals(method.ContainingType.FindImplementationForInterfaceMember(member), method));
        }

        /// <summary>The method a call runs or a delegate is made of; null for any other operation.</summary>
        public IMethodSymbol? MethodOf(IOperation operation)
        {
            return operation switch
            {
                IInvocationOperation call => call.TargetMethod,
                IMethodReferenceOperation reference => reference.Method,
                _ => null,
            };
        }

        private static bool IsReadOnly(IOperation operation)
        {
            return operation is IInvocationOperation call
                && call.Arguments.Any(argument => argument.Parameter?.Name == "isReadOnly" && argument.Value.ConstantValue is { HasValue: true, Value: true });
        }

        /// <summary>The type the method is called on: for an extension method the type it extends.</summary>
        private static ITypeSymbol? TargetOf(IMethodSymbol method)
        {
            var declared = method.ReducedFrom ?? method;
            return declared.IsExtensionMethod ? declared.Parameters[0].Type : declared.ContainingType;
        }

        private bool IsEntityManager(ITypeSymbol? type)
        {
            return type != null && SymbolEqualityComparer.Default.Equals(type, _entityManager);
        }

        private bool IsCommandBuffer(ITypeSymbol? type)
        {
            return type != null
                && (SymbolEqualityComparer.Default.Equals(type, _commandBuffer) || SymbolEqualityComparer.Default.Equals(type, _parallelWriter));
        }

        private bool IsSystemClass(INamedTypeSymbol type)
        {
            for (var parent = type.BaseType; parent != null; parent = parent.BaseType)
            {
                if (SymbolEqualityComparer.Default.Equals(parent, _systemClass))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
