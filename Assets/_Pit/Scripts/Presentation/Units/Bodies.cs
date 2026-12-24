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
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The bodies of the fallen characters (<see cref="FallenBody"/>) of the watched location, each a pooled unit view of
    /// its own set and pool (never mixed with the living units' views), drawn until the body is gone (Rejoin, Recall, a raise, the
    /// group's return to the hub). A body's view shows its character's appearance (body, skin tone, hair, beard; its class
    /// look without one) and gear (the off hand not drawn, <see cref="UnitLayers.HideOffHand"/>), styled again when the
    /// character's look or the helmet setting (<see cref="UnitStyler.ShowsHelmets"/>) changes while it lies, plays die
    /// from its first frame when its character's death is in the newest tick, facing as the unit's view faced, and
    /// otherwise lies on the die clip's last frame at once. One that gets up (<see cref="FallenBody.IsRising"/>) plays die
    /// backward so that it is upright in the tick its unit appears, which takes its facing
    /// (<see cref="TryGetStanding"/>). A body has no health bar and no shadow, is never in
    /// <see cref="UnitViews.Visible"/> (so it can't be picked; only what raises finds it, <see cref="TryPick"/>) and
    /// doesn't fade. A body gone gives its view back whole (its shadow back, no gear shown). Walks the bodies only on a new
    /// tick, a change of the watched location or of the helmet setting (the game may be paused then), and not at all while
    /// no body lies anywhere and none is drawn.
    /// Reads the world only: one read-only query of the bodies, the newest tick's death events, each drawn body's
    /// character's <see cref="Appearance"/> on a walk, and for a view just taken (or restyled) its character's
    /// <see cref="Character"/> and <see cref="EquipmentSlot"/> buffer; when asked for a group's body or for the one at a
    /// point, the members' <see cref="Fallen"/>.
    /// </summary>
    public sealed class Bodies : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly UnitViewFactory _factory;
        private readonly UnitStyler _styler;
        private readonly UnitLayers _layers;
        private readonly UnitAnimator _animator;
        private readonly SpriteFigures _figures;
        private readonly EntityQuery _query;
        private readonly EntityQuery _deathQuery;
        private readonly EntityViewSet<UnitView> _views;
        // The bodies whose die clip still plays: animated every frame until it holds its last frame.
        private readonly List<UnitView> _falling = new List<UnitView>();
        // The bodies that get up, with the tick their characters stand in: animated every frame until they are gone.
        private readonly List<(Entity Character, uint StandsIn, UnitView View)> _rising = new List<(Entity, uint, UnitView)>();
        // The characters that died in the newest tick, filled for a walk of a tick with deaths.
        private readonly HashSet<Entity> _victims = new HashSet<Entity>();
        // The views of the characters that fell in the tick this frame first sees.
        private readonly Dictionary<Entity, UnitView> _fallen = new Dictionary<Entity, UnitView>();
        // The helmet setting the bodies were styled under.
        private bool _showsHelmets;

        public Bodies(World world, WatchedLocation watched, TickClock clock, UnitViewFactory factory, UnitStyler styler, UnitLayers layers, UnitAnimator animator, SpriteFigures figures, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _clock = clock;
            _factory = factory;
            _styler = styler;
            _layers = layers;
            _animator = animator;
            _figures = figures;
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

        /// <summary>The bodies that get up, animated every frame (for tests).</summary>
        public int RisingCount => _rising.Count;

        /// <summary>How many syncs walked the bodies; one with no body anywhere and none drawn walks nothing (for tests).</summary>
        public int Walks { get; private set; }

        /// <summary>The drawn bodies (<see cref="FallenBody"/> entities) with their views, for a foreach that allocates nothing.</summary>
        public Dictionary<Entity, UnitView>.Enumerator GetEnumerator()
        {
            return _views.GetEnumerator();
        }

        /// <summary>The view drawn for a body (a <see cref="FallenBody"/> entity), if it has one.</summary>
        public bool TryGetView(Entity body, [MaybeNullWhen(false)] out UnitView view)
        {
            return _views.TryGet(body, out view);
        }

        /// <summary>The view of the body of a character (not of a <see cref="FallenBody"/> entity) that died in the tick this frame first sees.</summary>
        public bool TryGetFallen(Entity character, [MaybeNullWhen(false)] out UnitView view)
        {
            return _fallen.TryGetValue(character, out view);
        }

        /// <summary>
        /// The view of the body a character got up from, in the frame that first sees its unit: ask before <see cref="Sync"/>,
        /// which gives that view back. None for one whose rise something else ended (Rejoin).
        /// </summary>
        public bool TryGetStanding(Entity character, [MaybeNullWhen(false)] out UnitView view)
        {
            foreach (var rising in _rising)
            {
                if (rising.Character == character && rising.StandsIn <= _clock.Tick)
                {
                    view = rising.View;
                    return true;
                }
            }

            view = null;
            return false;
        }

        /// <summary>
        /// The dead member of the watched group whose drawn figure holds a point of the view root's space, the one drawn in
        /// front of several (the lower feet, then the smaller entity index of the body). The figure is the body layer's
        /// (<see cref="SpriteFigures"/>), as it is drawn now, and gear doesn't count: a lying one fills about the lower third of its
        /// frame. One that already gets up is found only where none lies: nothing can raise it. Asked every frame
        /// while a skill that raises is aimed (<see cref="Input.AimedUnitReader"/>).
        /// </summary>
        public bool TryPick(Vector2 viewPoint, out Entity character)
        {
            character = Entity.Null;
            if (_views.Count == 0 || !_entityManager.HasBuffer<GroupMemberEntry>(_watched.Group))
            {
                return false;
            }

            var front = Entity.Null;
            float frontFeet = float.MaxValue;
            bool isFrontRising = false;
            foreach (var member in _entityManager.GetBuffer<GroupMemberEntry>(_watched.Group, isReadOnly: true))
            {
                if (!TryGetBodyOf(member.Character, out var body, out var view) || !IsOnFigure(view, viewPoint))
                {
                    continue;
                }

                bool isRising = view.StandsAt.HasValue;
                float feet = view.Position.y;
                bool isInFront = feet < frontFeet || (feet == frontFeet && body.Index < front.Index);
                if (front == Entity.Null || (isRising == isFrontRising ? isInFront : isFrontRising))
                {
                    character = member.Character;
                    front = body;
                    frontFeet = feet;
                    isFrontRising = isRising;
                }
            }

            return character != Entity.Null;
        }

        /// <summary>
        /// Whether this character is a dead member of the watched group whose body is drawn, on the screen or off it: whom
        /// <see cref="TryPick"/> would find with the point on its figure, one that already gets up too.
        /// </summary>
        public bool HasBodyOf(Entity character)
        {
            return _entityManager.HasComponent<GroupMember>(character)
                && _entityManager.GetComponentData<GroupMember>(character).Group == _watched.Group
                && TryGetBodyOf(character, out _, out _);
        }

        /// <summary>Whether a body of the watched group is drawn that can still be raised: one that doesn't get up yet.</summary>
        public bool HasOneToRaise()
        {
            if (_views.Count == 0 || !_entityManager.HasBuffer<GroupMemberEntry>(_watched.Group))
            {
                return false;
            }

            foreach (var member in _entityManager.GetBuffer<GroupMemberEntry>(_watched.Group, isReadOnly: true))
            {
                if (TryGetBodyOf(member.Character, out _, out var view) && !view.StandsAt.HasValue)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The view of the body of a character that lies dead, if it is drawn.</summary>
        public bool TryGetViewOf(Entity character, [MaybeNullWhen(false)] out UnitView view)
        {
            return TryGetBodyOf(character, out _, out view);
        }

        /// <summary>The view of the body of a group's first member, in the group's order, whose body is drawn (none in the hub view).</summary>
        public bool TryGetFirstOf(Entity group, [MaybeNullWhen(false)] out UnitView view)
        {
            view = null;
            if (!_entityManager.HasBuffer<GroupMemberEntry>(group))
            {
                return false;
            }

            foreach (var member in _entityManager.GetBuffer<GroupMemberEntry>(group, isReadOnly: true))
            {
                if (TryGetBodyOf(member.Character, out _, out view))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Call from <see cref="UnitViews.Sync"/> after the living units are drawn and before <see cref="Corpses"/> and
        /// <see cref="EntityViewSet{TView}.EndFrame"/>, while the views of units gone this tick are still in
        /// <paramref name="unitViews"/> (read, never taken): a body falls facing as its unit's view faced.
        /// </summary>
        public void Sync(EntityViewSet<UnitView> unitViews, float now)
        {
            _fallen.Clear();
            bool isHelmetSwitched = _showsHelmets != _styler.ShowsHelmets;
            _showsHelmets = _styler.ShowsHelmets;
            if (_clock.IsNewTick || _watched.Changed || isHelmetSwitched)
            {
                Walk(unitViews, isHelmetSwitched, now);
            }

            Animate(now);
        }

        /// <summary>Destroys the drawn bodies' views and the pooled ones; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _falling.Clear();
            _rising.Clear();
            _fallen.Clear();
            _views.Dispose();
        }

        /// <summary>A group member's body and its view, while it is fallen and its body is drawn.</summary>
        private bool TryGetBodyOf(Entity member, out Entity body, [MaybeNullWhen(false)] out UnitView view)
        {
            // Entity.Null for one that lives.
            body = _entityManager.HasComponent<Fallen>(member) ? _entityManager.GetComponentData<Fallen>(member).Body : Entity.Null;
            return _views.TryGet(body, out view);
        }

        private void Walk(EntityViewSet<UnitView> unitViews, bool isHelmetSwitched, float now)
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
                Draw(unitViews, isHelmetSwitched, now);
            }

            _views.EndFrame();
        }

        /// <summary>Marks every body of the watched location as drawn; a body seen for the first time is laid down.</summary>
        private void Draw(EntityViewSet<UnitView> unitViews, bool isHelmetSwitched, float now)
        {
            _views.SelectLocation(_watched.Index);
            FindVictims();

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<Character>();
            _entityManager.CompleteDependencyBeforeRO<EquipmentSlot>();
            _entityManager.CompleteDependencyBeforeRO<Appearance>();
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
                    var character = bodies[i].Character;
                    // A body never moves: a view is placed once, and styled again only when its character's look or the
                    // helmet setting changed.
                    if (isNew)
                    {
                        Lay(view, character, transforms[i].Position.xy - _watched.Origin, unitViews, now);
                    }
                    else if (isHelmetSwitched || IsLookChanged(view, character))
                    {
                        Style(view, character);
                        _animator.Animate(view, now);
                    }

                    if (bodies[i].IsRising && !view.StandsAt.HasValue)
                    {
                        Raise(view, character, bodies[i].RiseTick, now);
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
        /// A view just taken for a body: styled as its character (no off hand), placed where it
        /// lies, its health bar and shadow hidden; it falls from the die clip's first frame, facing as the unit's view
        /// faced, when the character died in the newest tick and its unit's view is still there, else it lies on the last
        /// frame.
        /// </summary>
        private void Lay(UnitView view, Entity character, float2 position, EntityViewSet<UnitView> unitViews, float now)
        {
            Style(view, character);
            _factory.PlaceStill(view, position);
            _factory.ShowStanding(view, false);
            var facing = Facing.Right;
            bool isFalling = false;
            if (_victims.Contains(character))
            {
                _fallen[character] = view;
                if (unitViews.TryGet(character, out var unitView))
                {
                    facing = unitView.Facing;
                    isFalling = true;
                }
            }

            _animator.Lie(view, facing, isFalling, now);
            _animator.Animate(view, now);
            if (isFalling)
            {
                _falling.Add(view);
            }
        }

        /// <summary>
        /// A body first seen getting up, its character standing in <paramref name="standsIn"/>: it takes the time left from now,
        /// which is less than the ticks left when the newest one was seen a while ago (the watched location just changed).
        /// </summary>
        private void Raise(UnitView view, Entity character, uint standsIn, float now)
        {
            uint ticks = standsIn > _clock.Tick ? standsIn - _clock.Tick : 0u;
            _animator.Rise(view, now + _clock.SecondsOf(ticks) - _clock.Alpha(now) * _clock.SecondsOf(1u));
            _rising.Add((character, standsIn, view));
        }

        /// <summary>Whether a point of the view root's space is on the body's figure, mirrored as it is drawn; its bounds first, which are cheaper.</summary>
        private bool IsOnFigure(UnitView view, Vector2 viewPoint)
        {
            var sprite = view.Body.sprite;
            var offset = viewPoint - (Vector2)view.Position;
            // The layers' x scale is 1 or, mirrored, -1.
            var point = new Vector2(offset.x * view.Layers.localScale.x, offset.y);
            var bounds = sprite.bounds;
            return point.x >= bounds.min.x && point.x <= bounds.max.x
                && point.y >= bounds.min.y && point.y <= bounds.max.y
                && _figures.Contains(sprite, point);
        }

        /// <summary>Styled as its character (no off hand): see <see cref="UnitStyler"/>.</summary>
        private void Style(UnitView view, Entity character)
        {
            if (_entityManager.HasComponent<Character>(character))
            {
                var equipment = _entityManager.HasBuffer<EquipmentSlot>(character) ? _entityManager.GetBuffer<EquipmentSlot>(character, isReadOnly: true) : default;
                Appearance? appearance = _entityManager.HasComponent<Appearance>(character) ? _entityManager.GetComponentData<Appearance>(character) : null;
                _styler.StyleCharacter(view, _entityManager.GetComponentData<Character>(character).ClassId, appearance, equipment);
            }
            else
            {
                _styler.StyleFallback(view);
            }

            _layers.HideOffHand(view);
        }

        /// <summary>The character's look (changed anywhere, a fallen character's too) differs from the one its body was styled with.</summary>
        private bool IsLookChanged(UnitView view, Entity character)
        {
            if (!_entityManager.HasComponent<Appearance>(character))
            {
                return false;
            }

            var look = _entityManager.GetComponentData<Appearance>(character);
            if (view.Appearance is not { } drawn)
            {
                return true;
            }

            return !drawn.Equals(look);
        }

        /// <summary>
        /// Plays the die clips of the bodies that fall, one that reached the last frame lying still from then on, and of those that
        /// get up.
        /// </summary>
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

            foreach (var rising in _rising)
            {
                _animator.Animate(rising.View, now);
            }
        }

        /// <summary>
        /// A body's view going back to the pool (the body gone, or the watched location changed): whole again, its
        /// shadow and material back and no gear shown. Its tint is never changed (a body doesn't fade).
        /// </summary>
        private void Restore(UnitView view)
        {
            _factory.ResetReaction(view);
            _factory.ShowStanding(view, true);
            _layers.Clear(view);
            int falling = _falling.IndexOf(view);
            if (falling >= 0)
            {
                RemoveFallingAt(falling);
            }

            for (int i = _rising.Count - 1; i >= 0; i--)
            {
                if (_rising[i].View == view)
                {
                    _rising.RemoveAt(i);
                }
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
