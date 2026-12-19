using NUnit.Framework;

namespace Pit.Analyzers.Tests
{
    public sealed class StructuralChangeAnalyzerTests
    {
        private const string Header = @"
using System;
using Unity.Entities;

public struct Health : IComponentData { public int Current; }
public sealed class Portrait { }
";

        private const string Changes = Header + @"
public partial struct SpawnSystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        var entity = state.EntityManager.CreateEntity(); // hit
        state.EntityManager.AddComponentData(entity, new Health()); // hit
        state.EntityManager.AddComponentData(entity, new Portrait()); // hit
        state.EntityManager.RemoveComponent<Health>(entity); // hit
        state.EntityManager.AddBuffer<Health>(entity); // hit
        state.EntityManager.SetSharedComponent(entity, new Health()); // hit
        state.EntityManager.SetEnabled(entity, false); // hit
        state.EntityManager.Instantiate(entity); // hit
        state.EntityManager.FutureWrite(entity); // hit
        Action<Entity> destroy = state.EntityManager.DestroyEntity; // hit
        Clear(ref state, entity);
    }

    private void Clear(ref SystemState state, Entity entity)
    {
        state.EntityManager.DestroyEntity(entity); // hit
    }
}

public partial class ManagedSystem : SystemBase
{
    protected override void OnUpdate()
    {
        EntityManager.CreateEntity(); // hit
    }
}";

        private const string Allowed = Header + @"
public partial struct SpawnSystem : ISystem
{
    private EntityArchetype _archetype;

    public void OnUpdate(ref SystemState state)
    {
        using var commands = new EntityCommandBuffer(2);
        var entity = commands.CreateEntity();
        commands.AddComponent(entity, new Health());
        commands.AsParallelWriter().DestroyEntity(0, entity);
        commands.Playback(state.EntityManager);

        state.EntityManager.SetComponentData(entity, new Health());
        state.EntityManager.SetComponentEnabled<Health>(entity, true);
        state.EntityManager.SetName(entity, string.Empty);
        state.EntityManager.GetBuffer<Health>(entity);
        state.EntityManager.GetComponentTypeHandle<Health>(false);
        state.EntityManager.GetComponentData<Health>(entity);
        state.EntityManager.Exists(entity);
        state.EntityManager.CreateEntityQuery();
        _archetype = state.EntityManager.CreateArchetype();
    }
}";

        private const string Lifetime = Header + @"
public partial struct LibrarySystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        var library = state.EntityManager.CreateEntity();
        Fill(state.EntityManager, library);
        Share(state.EntityManager, library);
        void Name(EntityManager entities) => entities.AddComponent<Health>(library);
        Name(state.EntityManager);
    }

    public void OnDestroy(ref SystemState state)
    {
        state.EntityManager.DestroyEntity(default);
    }

    public void OnUpdate(ref SystemState state)
    {
        Share(state.EntityManager, default);
    }

    private void Fill(EntityManager entities, Entity library)
    {
        FillMore(entities, library);
    }

    private void FillMore(EntityManager entities, Entity library)
    {
        entities.AddBuffer<Health>(library);
    }

    private void Share(EntityManager entities, Entity library)
    {
        ShareMore(entities, library);
    }

    private void ShareMore(EntityManager entities, Entity library)
    {
        entities.AddBuffer<Health>(library); // hit
    }
}

public partial class ManagedSystem : SystemBase
{
    protected override void OnCreate()
    {
        EntityManager.CreateEntity();
    }

    protected override void OnUpdate()
    {
    }
}";

        private const string ExplicitLifetime = Header + @"
public partial struct LibrarySystem : ISystem
{
    void ISystem.OnCreate(ref SystemState state) => state.EntityManager.CreateEntity();

    void ISystem.OnDestroy(ref SystemState state) => state.EntityManager.DestroyEntity(default);
}";

        private const string PartialMethod = Header + @"
public partial struct LibrarySystem : ISystem
{
    public void OnCreate(ref SystemState state) => Fill(state.EntityManager);

    partial void Fill(EntityManager entities);

    partial void Fill(EntityManager entities)
    {
        entities.CreateEntity();
        FillMore(entities);
    }

    private void FillMore(EntityManager entities) => entities.CreateEntity();
}";

        private const string LifetimeNames = Header + @"
public partial struct LibrarySystem : ISystem
{
    public void OnUpdate(ref SystemState state)
    {
        OnCreate(state.EntityManager);
        OnDestroy();
    }

    private void OnCreate(EntityManager entities) => entities.CreateEntity(); // hit

    private void OnDestroy() => default(SystemState).EntityManager.CreateEntity(); // hit
}

public partial class ManagedSystem : SystemBase
{
    protected override void OnUpdate() => OnCreate(1);

    private void OnCreate(int count) => EntityManager.CreateEntity(); // hit
}";

        private const string LifetimeCalledByTheUpdate = Header + @"
public partial struct LibrarySystem : ISystem
{
    public void OnCreate(ref SystemState state) => state.EntityManager.CreateEntity(); // hit

    public void OnUpdate(ref SystemState state) => OnCreate(ref state);
}";

        private const string Stored = Header + @"
public partial class LibrarySystem : SystemBase
{
    private Action _byMethod;
    private Action _byLambda;
    private Action _byLocal;
    private Action<Entity> _byEntityManager;

    protected override void OnCreate()
    {
        _byMethod = Fill;
        Fill();
        _byLambda = () => EntityManager.CreateEntity(); // hit
        _byLocal = Local;
        Local();
        _byEntityManager = EntityManager.DestroyEntity; // hit
        Action viaLambda = () => FromLambda();
        Direct();

        void Local() => EntityManager.CreateEntity(); // hit
        void Direct()
        {
            EntityManager.CreateEntity();
            FromLocal();
        }
    }

    protected override void OnUpdate()
    {
        _byMethod();
        _byLambda();
        _byLocal();
    }

    private void Fill() => EntityManager.CreateEntity(); // hit

    private void FromLambda() => EntityManager.CreateEntity(); // hit

    private void FromLocal() => EntityManager.CreateEntity();
}";

        private const string NotPrivate = Header + @"
public interface IFill { void Fill(EntityManager entities); }

public partial struct LibrarySystem : ISystem, IFill
{
    public void OnCreate(ref SystemState state)
    {
        Open(state.EntityManager);
        ((IFill)this).Fill(state.EntityManager);
    }

    public void Open(EntityManager entities) => entities.CreateEntity(); // hit

    void IFill.Fill(EntityManager entities) => entities.CreateEntity(); // hit
}";

        private const string OutsideASystem = Header + @"
public struct UnitEditor
{
    public EntityManager Entities;

    public void Remove(Entity unit) => Entities.DestroyEntity(unit); // hit

    public void OnCreate(Entity unit) => Entities.DestroyEntity(unit); // hit
}";

        [Test]
        public void StructuralChange_InAnUpdateOrAMethodItCalls_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Changes).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_ThatOnlyOnCreateOrOnDestroyReaches_IsAllowed()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Lifetime).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InExplicitOnCreateAndOnDestroy_IsAllowed()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", ExplicitLifetime).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InAPartialMethodOnlyOnCreateCalls_IsAllowed()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", PartialMethod).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InAnOverloadNamedLikeALifetimeMethod_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", LifetimeNames).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InOnCreateThatAnUpdateCalls_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", LifetimeCalledByTheUpdate).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_StoredByOnCreateAsADelegate_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Stored).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InAMethodOthersCanCall_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", NotPrivate).AssertHits("PIT0003");
        }

        [Test]
        public void StructuralChange_InAStructASystemUses_IsReported()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", OutsideASystem).AssertHits("PIT0003");
        }

        [Test]
        public void CommandBuffersReadsAndWritesInPlace_AreAllowed()
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Allowed).AssertNoHits();
        }

        [TestCase("Pit.Save")]
        [TestCase("Pit.App")]
        [TestCase("Pit.Tests.EditMode")]
        [TestCase("Unity.Physics")]
        public void StructuralChange_OutsideSim_IsAllowed(string assembly)
        {
            new AnalyzedCode(new StructuralChangeAnalyzer(), assembly, Changes).AssertNoHits();
        }

        [Test]
        public void StructuralChange_InTheGeneratedPartOfASystem_IsAllowed()
        {
            const string Generated = @"
public partial struct SpawnSystem
{
    public void __codegen__OnUpdate(ref Unity.Entities.SystemState state)
    {
        state.EntityManager.CreateEntity();
    }
}";

            new AnalyzedCode(new StructuralChangeAnalyzer(), "Pit.Sim", Changes, generated: Generated).AssertHits("PIT0003");
        }
    }
}
