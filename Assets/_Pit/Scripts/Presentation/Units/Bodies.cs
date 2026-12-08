using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The bodies of the fallen characters (<see cref="FallenBody"/>) of the watched location, each a pooled unit view of
    /// its own set and pool (never mixed with the living units' views), drawn until the body is gone (Rejoin, Recall, the
    /// group's return to the hub). A body's view shows its character's class look and gear (the off hand not drawn,
    /// <see cref="UnitLayers.HideOffHand"/>), plays die from its first frame when its character's death is in the newest
    /// tick, facing as the unit's view faced, and otherwise lies on the die clip's last frame at once; it has no health
    /// bar, is never in <see cref="UnitViews.Visible"/> (so it can't be picked) and doesn't fade. A body gone gives its
    /// view back whole (its health bar back, no gear shown). Walks the bodies only on a new tick or a change of the
    /// watched location, and not at all while no body lies anywhere and none is drawn.
    /// Reads the world only: one read-only query of the bodies, the newest tick's death events, and for a view just
    /// taken its character's <see cref="Character"/> and <see cref="EquipmentSlot"/> buffer.
    /// </summary>
    public sealed class Bodies : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly UnitViewFactory _factory;
        private readonly UnitLooks _looks;
        private readonly UnitLayers _layers;
        private readonly UnitAnimator _animator;
        private readonly EntityQuery _query;
        private readonly EntityQuery _deathQuery;
        private readonly EntityViewSet<UnitView> _views;
        // The bodies whose die clip still plays: animated every frame until it holds its last frame.
        private readonly List<UnitView> _falling = new List<UnitView>();
        // The characters that died in the newest tick, filled for a walk of a tick with deaths.
        private readonly HashSet<Entity> _victims = new HashSet<Entity>();

        public Bodies(World world, WatchedLocation watched, TickClock clock, UnitViewFactory factory, UnitLooks looks, UnitLayers layers, UnitAnimator animator, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _clock = clock;
            _factory = factory;
            _looks = looks;
            _layers = layers;
            _animator = animator;
            // Owned by the world and disposed with it.
            _query = _entityManager.CreateEntityQuery(
                ComponentType.ReadOnly<FallenBody>(),
                ComponentType.ReadOnly<LocalTransform>(),
                ComponentType.ReadOnly<LocationId>());
            _deathQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            _views = new EntityViewSet<UnitView>(_query, factory.Create, destroyer, Restore);
        }

        /// <summary>The bodies drawn now.</summary>
        public int Count => _views.Count;

        /// <summary>The bodies whose die clip still plays, animated every frame (for tests).</summary>
        public int FallingCount => _falling.Count;

        /// <summary>How many syncs walked the bodies; one with no body anywhere and none drawn walks nothing (for tests).</summary>
        public int Walks { get; private set; }

        /// <summary>The view drawn for a body (a <see cref="FallenBody"/> entity), if it has one.</summary>
        public bool TryGetView(Entity body, [MaybeNullWhen(false)] out UnitView view)
        {
            return _views.TryGet(body, out view);
        }

        /// <summary>
        /// Call from <see cref="UnitViews.Sync"/> after the living units are drawn and before <see cref="Corpses"/> and
        /// <see cref="EntityViewSet{TView}.EndFrame"/>, while the views of units gone this tick are still in
        /// <paramref name="unitViews"/> (read, never taken): a body falls facing as its unit's view faced.
        /// </summary>
        public void Sync(EntityViewSet<UnitView> unitViews, float now)
        {
            if (_clock.IsNewTick || _watched.Changed)
            {
                Walk(unitViews, now);
            }

            Animate(now);
        }

        /// <summary>Destroys the drawn bodies' views and the pooled ones; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _falling.Clear();
            _views.Dispose();
        }

        private void Walk(EntityViewSet<UnitView> unitViews, float now)
        {
            // Most of the game no body lies anywhere: nothing to draw and nothing to release.
            if (_views.Count == 0 && _query.IsEmptyIgnoreFilter)
            {
                return;
            }

            Walks++;
            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw(unitViews, now);
            }

            _views.EndFrame();
        }

        /// <summary>Marks every body of the watched location as drawn; a body seen for the first time is laid down.</summary>
        private void Draw(EntityViewSet<UnitView> unitViews, float now)
        {
            _views.SelectLocation(_watched.Index);
            FindVictims();

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<Character>();
            _entityManager.CompleteDependencyBeforeRO<EquipmentSlot>();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var bodyHandle = _entityManager.GetComponentTypeHandle<FallenBody>(true);
            var transformHandle = _entityManager.GetComponentTypeHandle<LocalTransform>(true);
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var bodies = chunk.GetNativeArray(ref bodyHandle);
                var transforms = chunk.GetNativeArray(ref transformHandle);
                for (int i = 0; i < chunk.Count; i++)
                {
                    var view = _views.Get(entities[i], out bool isNew);
                    // A body never moves: a view is placed and styled once.
                    if (isNew)
                    {
                        Lay(view, bodies[i].Character, transforms[i].Position.xy - _watched.Origin, unitViews, now);
                    }
                }
            }
        }

        /// <summary>The characters whose death is in the newest tick (none on a frame without a new tick).</summary>
        private void FindVictims()
        {
            _victims.Clear();
            // Most ticks have no death: then nothing is copied.
            if (!_clock.IsNewTick || _deathQuery.IsEmptyIgnoreFilter)
            {
                return;
            }

            using var deaths = _deathQuery.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            foreach (var death in deaths)
            {
                _victims.Add(death.Victim);
            }
        }

        /// <summary>
        /// A view just taken for a body: styled for its character's class look and gear (no off hand), placed where it
        /// lies, its health bar hidden; it falls from the die clip's first frame, facing as the unit's view faced, when the
        /// character died in the newest tick and its unit's view is still there, else it lies on the last frame.
        /// </summary>
        private void Lay(UnitView view, Entity character, float2 position, EntityViewSet<UnitView> unitViews, float now)
        {
            var look = _entityManager.HasComponent<Character>(character)
                ? _looks.ForClass(_entityManager.GetComponentData<Character>(character).ClassId)
                : _looks.Fallback;
            _factory.Apply(view, look);
            _factory.PlaceStill(view, position);
            view.HealthBar.gameObject.SetActive(false);
            if (_entityManager.HasBuffer<EquipmentSlot>(character))
            {
                _layers.Apply(view, _entityManager.GetBuffer<EquipmentSlot>(character, isReadOnly: true));
            }
            else
            {
                _layers.Clear(view);
            }

            _layers.HideOffHand(view);
            var facing = Facing.FrontRight;
            bool isFalling = false;
            if (_victims.Contains(character) && unitViews.TryGet(character, out var unitView))
            {
                facing = unitView.Facing;
                isFalling = true;
            }

            _animator.Lie(view, facing, isFalling, now);
            _animator.Animate(view, now);
            if (isFalling)
            {
                _falling.Add(view);
            }
        }

        /// <summary>Plays the falling bodies' die clips; a body that reached the last frame lies still from then on.</summary>
        private void Animate(float now)
        {
            for (int i = _falling.Count - 1; i >= 0; i--)
            {
                var view = _falling[i];
                _animator.Animate(view, now);
                if (now - view.ClipStart >= _animator.DieSeconds(view))
                {
                    RemoveFallingAt(i);
                }
            }
        }

        /// <summary>
        /// A body's view going back to the pool (the body gone, or the watched location changed): whole again, its health
        /// bar back and no gear shown. Its tint is never changed (a body doesn't fade).
        /// </summary>
        private void Restore(UnitView view)
        {
            view.HealthBar.gameObject.SetActive(true);
            _layers.Clear(view);
            int falling = _falling.IndexOf(view);
            if (falling >= 0)
            {
                RemoveFallingAt(falling);
            }
        }

        /// <summary>The last falling body takes its place (order doesn't matter).</summary>
        private void RemoveFallingAt(int index)
        {
            int last = _falling.Count - 1;
            _falling[index] = _falling[last];
            _falling.RemoveAt(last);
        }
    }
}
