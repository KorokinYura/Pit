using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Sim.Combat;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The fallen units of the watched location that leave no body (enemies, and a wiped group's last death), drawn on in
    /// their views after the units are gone. A character that leaves a body (<see cref="Fallen"/> enabled) is drawn by
    /// <see cref="Bodies"/> instead, and its unit view is released as any gone entity's, so nothing is drawn twice.
    /// A unit whose death a frame sees (a <see cref="UnitDiedEvent"/> of the newest tick) keeps its view, taken out of
    /// the unit views' set: no longer a unit's view (not in <see cref="UnitViews.Visible"/>, so it can't be picked), it
    /// plays die where the unit fell, its health bar hidden, lies <see cref="PresentationConfig.CorpseSeconds"/>, fades over
    /// <see cref="PresentationConfig.CorpseFadeSeconds"/> with all its gear and goes back to the pool whole (its tint and
    /// health bar back, no gear shown).
    /// A corpse reads nothing from the world; a death in a tick no frame saw leaves none, and a change of the watched
    /// location releases every corpse. Reads the world only: the death events, through a read-only query, and each
    /// victim's <see cref="Fallen"/>.
    /// </summary>
    public sealed class Corpses
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly UnitViewFactory _factory;
        private readonly TickClock _clock;
        private readonly UnitAnimator _animator;
        private readonly UnitLayers _layers;
        private readonly PresentationConfig _config;
        private readonly EntityQuery _deathQuery;
        private readonly List<UnitView> _views = new List<UnitView>();

        public Corpses(World world, WatchedLocation watched, UnitViewFactory factory, TickClock clock, UnitAnimator animator, UnitLayers layers, PresentationConfig config)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _factory = factory;
            _clock = clock;
            _animator = animator;
            _layers = layers;
            _config = config;
            // Owned by the world and disposed with it.
            _deathQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
        }

        /// <summary>The corpses drawn now.</summary>
        public int Count => _views.Count;

        /// <summary>
        /// Call from <see cref="UnitViews.Sync"/> after the living units are drawn and before
        /// <see cref="EntityViewSet{TView}.EndFrame"/>, while the views of units gone this tick are still in
        /// <paramref name="unitViews"/>: releases every corpse on a change of the watched location, turns the views of
        /// the newest tick's dead into corpses, and plays, fades and releases the corpses.
        /// </summary>
        public void Sync(EntityViewSet<UnitView> unitViews, float now)
        {
            if (_watched.Changed)
            {
                ReleaseAll(unitViews);
            }

            // Most ticks have no death: then nothing is copied.
            if (_watched.IsLocation && _clock.IsNewTick && !_deathQuery.IsEmptyIgnoreFilter)
            {
                Bury(unitViews, now);
            }

            Animate(unitViews, now);
        }

        /// <summary>Forgets every corpse without releasing it: the unit views' set destroys their views when it is disposed.</summary>
        public void Forget()
        {
            _views.Clear();
        }

        /// <summary>
        /// Every unit of the watched location that died in the newest tick, left no body and still has a view becomes a
        /// corpse where it fell (the event's position), its health bar and off hand hidden, playing die.
        /// </summary>
        private void Bury(EntityViewSet<UnitView> unitViews, float now)
        {
            _entityManager.CompleteDependencyBeforeRO<Fallen>();
            using var deaths = _deathQuery.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            foreach (var death in deaths)
            {
                if (death.LocationIndex != _watched.Index || HasBody(death.Victim) || !unitViews.TryTake(death.Victim, out var view))
                {
                    continue;
                }

                _factory.PlaceStill(view, death.Position - _watched.Origin);
                view.HealthBar.gameObject.SetActive(false);
                _layers.HideOffHand(view);
                _animator.Fall(view, now);
                _views.Add(view);
            }
        }

        /// <summary>
        /// Plays each corpse's die clip, fades it (from its look's tint alpha) once it has lain
        /// <see cref="PresentationConfig.CorpseSeconds"/> after the clip, and releases it when the fade is over.
        /// </summary>
        private void Animate(EntityViewSet<UnitView> unitViews, float now)
        {
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                var view = _views[i];
                float fading = now - view.ClipStart - _animator.DieSeconds(view) - _config.CorpseSeconds;
                if (fading >= _config.CorpseFadeSeconds)
                {
                    ReleaseAt(unitViews, i);
                    continue;
                }

                _animator.Animate(view, now);
                if (fading > 0f)
                {
                    float share = 1f - fading / _config.CorpseFadeSeconds;
                    var color = view.Look!.Tint;
                    color.a *= share;
                    view.Body.color = color;
                    _layers.Fade(view, share);
                }
            }
        }

        /// <summary>A character that fell in its group (an enemy is destroyed, a wiped group's members are raised).</summary>
        private bool HasBody(Entity victim)
        {
            return _entityManager.HasComponent<Fallen>(victim) && _entityManager.IsComponentEnabled<Fallen>(victim);
        }

        private void ReleaseAll(EntityViewSet<UnitView> unitViews)
        {
            for (int i = _views.Count - 1; i >= 0; i--)
            {
                ReleaseAt(unitViews, i);
            }
        }

        /// <summary>
        /// Gives a corpse's view back whole (its tint and health bar back, its gear hidden), so the unit that takes it next
        /// is drawn as any; the last corpse takes its place (order doesn't matter).
        /// </summary>
        private void ReleaseAt(EntityViewSet<UnitView> unitViews, int index)
        {
            var view = _views[index];
            view.Body.color = view.Look!.Tint;
            _layers.Clear(view);
            view.HealthBar.gameObject.SetActive(true);
            unitViews.Release(view);
            int last = _views.Count - 1;
            _views[index] = _views[last];
            _views.RemoveAt(last);
        }
    }
}
