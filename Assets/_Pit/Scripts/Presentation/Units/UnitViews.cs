using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Pit.ContentAssets;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Combat;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using Unity.Transforms;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Draws the living units of the watched location as pooled views, each drawn between its two newest tick positions,
    /// with its class's or enemy's look, facing where it moves and playing idle or walk, a clip per swing in the motion its
    /// skill names (<see cref="SkillAsset.Motion"/>; facing its target), a shadow at its feet and, when
    /// <see cref="GameSettings.HealthBars"/> (with <see cref="FieldDetails.IsShown"/>) asks for it, a health bar, and the sign and
    /// the tint of an effect it holds (<see cref="UnitMarks"/>, <see cref="EffectAsset.HolderTint"/>), the spell it casts
    /// (<see cref="UnitCasts"/>) and the shots that wait over its head (<see cref="OverheadShots"/>). A stunned unit's body
    /// stands still, and so does that of one a knockback carries (<see cref="UnitAnimator.Freeze"/>); a charging one faces its
    /// target and runs (<see cref="UnitAnimator.Charge"/>).
    /// A unit gets a view when it appears and loses it when it leaves the query (dead, destroyed, moved away, or the watched
    /// location changed); views are keyed by <see cref="Entity"/>, so a reused entity index is a new view. A unit whose death a
    /// frame sees keeps its view as a corpse (<see cref="Corpses"/>); a character that leaves a body is drawn by
    /// <see cref="Bodies"/> instead, in views of their own.
    /// A character is drawn with its appearance (body, skin tone, hair, beard) and its equipment over its body
    /// (<see cref="UnitStyler"/>), re-read only for a view just taken or when its chunk's equipment or appearance may have
    /// changed since the last sync, or when the helmet setting changed (<see cref="UnitStyler.ShowsHelmets"/>).
    /// Reads the world only: one read-only query (each character's group, GroupMember, for picking, its class,
    /// Character, or enemy definition, EnemyUnit, for its look, its Appearance, its EquipmentSlot buffer, its ActiveEffect
    /// buffer, its Swing, whether it is Stunned and whether it goes somewhere, MoveIntent, read from the same chunks, its Push
    /// and Charge too while anyone has one) and,
    /// at a swing's start and in each tick of a charge, the target's position, a dead member's body's.
    /// </summary>
    public sealed class UnitViews : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly WatchedLocation _watched;
        private readonly IsoProjection _projection;
        private readonly TickClock _clock;
        private readonly UnitViewFactory _factory;
        private readonly UnitStyler _styler;
        private readonly UnitLooks _looks;
        private readonly UnitAnimator _animator;
        private readonly UnitMarks _marks;
        private readonly UnitCasts _casts;
        private readonly OverheadShots _overheadShots;
        private readonly ContentAssetIndex _assets;
        private readonly Corpses _corpses;
        private readonly Bodies _bodies;
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        private readonly FieldDetails _details;
        private readonly EntityQuery _query;
        // Whether anyone, in any location, is pushed or charges.
        private readonly EntityQuery _pushedQuery;
        private readonly EntityQuery _chargingQuery;
        private readonly EntityViewSet<UnitView> _views;
        private readonly List<VisibleUnit> _visible = new List<VisibleUnit>();
        private readonly List<EffectLanding> _landings = new List<EffectLanding>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.UnitViews.Sync");
        // The world's system version at the last walk: a chunk whose equipment or appearance changed after it has a newer one.
        private uint _lastSyncVersion;
        // The helmet setting the characters were styled under.
        private bool _showsHelmets;

        public UnitViews(World world, WatchedLocation watched, IsoProjection projection, TickClock clock, UnitViewFactory factory, UnitStyler styler, UnitLooks looks, UnitAnimator animator, UnitMarks marks, UnitCasts casts, OverheadShots overheadShots, ContentAssetIndex assets, Corpses corpses, Bodies bodies, PresentationConfig config, GameSettings settings, FieldDetails details, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _watched = watched;
            _projection = projection;
            _clock = clock;
            _factory = factory;
            _styler = styler;
            _looks = looks;
            _animator = animator;
            _marks = marks;
            _casts = casts;
            _overheadShots = overheadShots;
            _assets = assets;
            _corpses = corpses;
            _bodies = bodies;
            _config = config;
            _settings = settings;
            _details = details;
            // Owned by the world and disposed with it. Dead is enableable: a living unit has it disabled, which None matches.
            // Team, Dead and LocationId are the living-unit definition (LivingUnits); the rest is what a view reads.
            _query = _entityManager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[]
                {
                    ComponentType.ReadOnly<LocalTransform>(),
                    ComponentType.ReadOnly<Team>(),
                    ComponentType.ReadOnly<Health>(),
                    ComponentType.ReadOnly<FinalStats>(),
                    ComponentType.ReadOnly<LocationId>(),
                },
                None = new[] { ComponentType.ReadOnly<Dead>() },
            });
            _pushedQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Push>());
            _chargingQuery = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<Charge>());
            _views = new EntityViewSet<UnitView>(_query, _factory.Create, destroyer, _factory.ResetReaction);
        }

        /// <summary>The watched location's living units as of the newest tick; empty in the hub view.</summary>
        public IReadOnlyList<VisibleUnit> Visible => _visible;

        /// <summary>
        /// What landed on the drawn units in the tick this frame first sees, as <see cref="Hits.CombatEvents"/> tells of its
        /// hits; empty on any other frame. An effect refused on a unit isn't among them, nor one on a unit that died in that tick.
        /// </summary>
        public IReadOnlyList<EffectLanding> Landings => _landings;

        /// <summary>The fallen units' views still drawn.</summary>
        public int CorpseCount => _corpses.Count;

        /// <inheritdoc cref="CorpseCount"/>
        public IReadOnlyList<UnitView> Corpses => _corpses.Views;

        /// <summary>The fallen characters' bodies drawn now.</summary>
        public int BodyCount => _bodies.Count;

        /// <summary>Where a unit's view is drawn this frame, in the view root's space (as <see cref="IsoProjection.ToView"/>).</summary>
        public bool TryGetViewPosition(Entity unit, out Vector3 viewPosition)
        {
            if (_views.TryGet(unit, out var view))
            {
                viewPosition = view.Root.transform.localPosition;
                return true;
            }

            viewPosition = default;
            return false;
        }

        /// <summary>
        /// Where a group's first member, in the group's order, whose body is drawn lies, in the view root's space (as
        /// <see cref="TryGetViewPosition"/>); false when no body of the group is drawn.
        /// </summary>
        public bool TryGetBodyPosition(Entity group, out Vector3 viewPosition)
        {
            if (_bodies.TryGetFirstOf(group, out var view))
            {
                viewPosition = view.Root.transform.localPosition;
                return true;
            }

            viewPosition = default;
            return false;
        }

        /// <summary>Where the drawn body of a character that lies dead is, in the view root's space (as <see cref="TryGetViewPosition"/>).</summary>
        public bool TryGetLyingPosition(Entity character, out Vector3 viewPosition)
        {
            if (_bodies.TryGetViewOf(character, out var view))
            {
                viewPosition = view.Root.transform.localPosition;
                return true;
            }

            viewPosition = default;
            return false;
        }

        /// <summary>
        /// The dead member of the watched group whose drawn figure holds a point of the view root's space
        /// (<see cref="Bodies.TryPick"/>).
        /// </summary>
        public bool TryPickBody(Vector2 viewPoint, out Entity character)
        {
            return _bodies.TryPick(viewPoint, out character);
        }

        /// <summary>Whether this character's body could be found by <see cref="TryPickBody"/> (<see cref="Bodies.HasBodyOf"/>).</summary>
        public bool HasBodyOf(Entity character)
        {
            return _bodies.HasBodyOf(character);
        }

        /// <summary>Whether a dead member of the watched group lies here that can still be raised.</summary>
        public bool HasBodyToRaise()
        {
            return _bodies.HasOneToRaise();
        }

        /// <summary>The view drawn for a unit this frame, if it has one.</summary>
        public bool TryGetView(Entity unit, [MaybeNullWhen(false)] out UnitView view)
        {
            return _views.TryGet(unit, out view);
        }

        /// <summary>
        /// The view a unit is drawn in this frame, also when it died in the tick this frame first sees: then the corpse or
        /// the body that fell.
        /// </summary>
        public bool TryGetDrawn(Entity unit, [MaybeNullWhen(false)] out UnitView view)
        {
            return _views.TryGet(unit, out view) || _corpses.TryGetFallen(unit, out view) || _bodies.TryGetFallen(unit, out view);
        }

        /// <summary>Call after <see cref="WatchedLocation.Refresh"/> and <see cref="TickClock.Observe"/> of the same frame.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            _visible.Clear();
            _landings.Clear();
            _views.BeginFrame();
            if (_watched.IsLocation)
            {
                Draw(now, _clock.Alpha(now));
            }

            // Before the frame ends, while the views of units gone this tick are still in the set: a body falls facing as
            // its unit's view faced.
            _bodies.Sync(_views, now);
            _corpses.Sync(_views, now);
            _views.EndFrame();
        }

        /// <summary>Destroys every unit view, corpses included; the container calls it when the scope goes (bodies: their own).</summary>
        public void Dispose()
        {
            _corpses.Forget();
            _views.Dispose();
        }

        /// <summary>
        /// Reads each chunk of the watched location's living units once (Dead is enableable, so a chunk can hold dead units
        /// too, skipped here as the query's None skips them) and writes to a view only the values that changed.
        /// </summary>
        private void Draw(float now, float alpha)
        {
            _views.SelectLocation(_watched.Index);

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _query.CompleteDependency();
            _entityManager.CompleteDependencyBeforeRO<GroupMember>();
            _entityManager.CompleteDependencyBeforeRO<Dead>();
            _entityManager.CompleteDependencyBeforeRO<Character>();
            _entityManager.CompleteDependencyBeforeRO<EnemyUnit>();
            _entityManager.CompleteDependencyBeforeRO<Swing>();
            _entityManager.CompleteDependencyBeforeRO<EquipmentSlot>();
            _entityManager.CompleteDependencyBeforeRO<Appearance>();
            _entityManager.CompleteDependencyBeforeRO<ActiveEffect>();
            _entityManager.CompleteDependencyBeforeRO<AwayShot>();
            _entityManager.CompleteDependencyBeforeRO<Stunned>();
            _entityManager.CompleteDependencyBeforeRO<Push>();
            _entityManager.CompleteDependencyBeforeRO<Charge>();
            _entityManager.CompleteDependencyBeforeRO<MoveIntent>();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var transformHandle = _entityManager.GetComponentTypeHandle<LocalTransform>(true);
            var teamHandle = _entityManager.GetComponentTypeHandle<Team>(true);
            var healthHandle = _entityManager.GetComponentTypeHandle<Health>(true);
            var statsHandle = _entityManager.GetComponentTypeHandle<FinalStats>(true);
            var groupHandle = _entityManager.GetComponentTypeHandle<GroupMember>(true);
            var deadHandle = _entityManager.GetComponentTypeHandle<Dead>(true);
            var characterHandle = _entityManager.GetComponentTypeHandle<Character>(true);
            var enemyHandle = _entityManager.GetComponentTypeHandle<EnemyUnit>(true);
            var swingHandle = _entityManager.GetComponentTypeHandle<Swing>(true);
            var equipmentHandle = _entityManager.GetBufferTypeHandle<EquipmentSlot>(true);
            var appearanceHandle = _entityManager.GetComponentTypeHandle<Appearance>(true);
            var effectHandle = _entityManager.GetBufferTypeHandle<ActiveEffect>(true);
            var awayHandle = _entityManager.GetBufferTypeHandle<AwayShot>(true);
            var stunnedHandle = _entityManager.GetComponentTypeHandle<Stunned>(true);
            var pushHandle = _entityManager.GetComponentTypeHandle<Push>(true);
            var chargeHandle = _entityManager.GetComponentTypeHandle<Charge>(true);
            var intentHandle = _entityManager.GetComponentTypeHandle<MoveIntent>(true);
            // Asked once per frame: in most of them nobody is, and no unit is asked.
            bool isAnyPushed = !_pushedQuery.IsEmpty;
            bool isAnyCharging = !_chargingQuery.IsEmpty;
            uint lastSyncVersion = _lastSyncVersion;
            _lastSyncVersion = _entityManager.GlobalSystemVersion;
            bool isHelmetSwitched = _showsHelmets != _styler.ShowsHelmets;
            _showsHelmets = _styler.ShowsHelmets;
            // Read once per frame: every view's place and move per tick are mapped through them instead of asking the grid.
            var axes = _projection.Axes();
            bool isEveryBarShown = _settings.HealthBars == HealthBarDisplay.Always || (_settings.HealthBars == HealthBarDisplay.KeyOnly && _details.IsShown);
            bool isWoundedBarShown = _settings.HealthBars == HealthBarDisplay.Wounded;
            using var chunks = _query.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                var entities = chunk.GetNativeArray(entityHandle);
                var transforms = chunk.GetNativeArray(ref transformHandle);
                var teams = chunk.GetNativeArray(ref teamHandle);
                var healths = chunk.GetNativeArray(ref healthHandle);
                var stats = chunk.GetNativeArray(ref statsHandle);
                bool isCharacter = chunk.Has(ref characterHandle);
                var characters = isCharacter ? chunk.GetNativeArray(ref characterHandle) : default;
                bool isEnemy = chunk.Has(ref enemyHandle);
                var enemies = isEnemy ? chunk.GetNativeArray(ref enemyHandle) : default;
                bool hasGroup = chunk.Has(ref groupHandle);
                var groups = hasGroup ? chunk.GetNativeArray(ref groupHandle) : default;
                bool hasSwing = chunk.Has(ref swingHandle);
                var swings = hasSwing ? chunk.GetNativeArray(ref swingHandle) : default;
                bool hasEquipment = isCharacter && chunk.Has(ref equipmentHandle);
                // Whole-chunk granularity: true when any system wrote (or could write) a buffer of the chunk since the last walk.
                bool isEquipmentChanged = hasEquipment && chunk.DidChange(ref equipmentHandle, lastSyncVersion);
                var equipment = hasEquipment ? chunk.GetBufferAccessorRO(ref equipmentHandle) : default;
                bool hasAppearance = isCharacter && chunk.Has(ref appearanceHandle);
                // Whole-chunk granularity too: a look changed anywhere in the chunk restyles its views (only what changed is written).
                bool isAppearanceChanged = hasAppearance && chunk.DidChange(ref appearanceHandle, lastSyncVersion);
                var appearances = hasAppearance ? chunk.GetNativeArray(ref appearanceHandle) : default;
                bool hasEffects = chunk.Has(ref effectHandle);
                var effects = hasEffects ? chunk.GetBufferAccessorRO(ref effectHandle) : default;
                bool hasAwayShots = chunk.Has(ref awayHandle);
                var awayShots = hasAwayShots ? chunk.GetBufferAccessorRO(ref awayHandle) : default;
                bool hasCharge = isAnyCharging && chunk.Has(ref chargeHandle);
                var charges = hasCharge ? chunk.GetNativeArray(ref chargeHandle) : default;
                bool isLookChanged = isEquipmentChanged || isAppearanceChanged || (isCharacter && isHelmetSwitched);
                for (int i = 0; i < chunk.Count; i++)
                {
                    // False also in a chunk without Dead.
                    if (chunk.IsComponentEnabled(ref deadHandle, i))
                    {
                        continue;
                    }

                    var entity = entities[i];
                    var position = transforms[i].Position.xy - _watched.Origin;
                    var view = _views.Get(entity, out bool isNew);
                    // Facing and clip change only on a new tick (or for a new view); the Swing is read only then.
                    bool isTick = isNew || view.Tick != _clock.Tick;
                    bool isSwinging = isTick && hasSwing && chunk.IsComponentEnabled(ref swingHandle, i);
                    // A view just taken may have shown another unit's look and layers. Before the clip plays, which reads the look.
                    if (isNew || isLookChanged)
                    {
                        if (isCharacter)
                        {
                            _styler.StyleCharacter(view, characters[i].ClassId, hasAppearance ? appearances[i] : null, hasEquipment ? equipment[i] : default);
                        }
                        else if (isEnemy)
                        {
                            _styler.StyleEnemy(view, enemies[i].DefinitionId, entity.Index);
                        }
                        else
                        {
                            _styler.StyleFallback(view);
                        }
                    }

                    // Changes only in ticks, as the swing; false also in a chunk without Stunned.
                    bool isStunned = isTick && chunk.IsComponentEnabled(ref stunnedHandle, i);
                    bool isPushed = isTick && isAnyPushed && chunk.IsComponentEnabled(ref pushHandle, i);
                    // One broken off runs no more.
                    bool isCharging = isTick && hasCharge && chunk.IsComponentEnabled(ref chargeHandle, i) && !charges[i].IsCancelled;
                    if (isNew)
                    {
                        Start(view, entity, position, now);
                        _animator.Freeze(view, isStunned || isPushed, now);
                        view.IsPushed = isPushed;
                    }
                    else if (isTick)
                    {
                        bool isSwingGone = !isSwinging && view.Clip == UnitClip.Swing;
                        // A push doesn't say when it came, so one first drawn after the blow was due holds the blow's clip.
                        bool isGoneBeforeImpact = isSwingGone && _clock.Tick < view.SwingImpact;
                        if ((isGoneBeforeImpact && isPushed) || (isSwingGone && isStunned && hasEffects && IsBroken(view, effects[i])))
                        {
                            _animator.Break(view, now);
                        }
                        else if (isGoneBeforeImpact)
                        {
                            // An order broke it off.
                            _animator.Cancel(view, now);
                        }

                        // The step of the tick a push is over in is still its own, unless the unit already does something else.
                        bool isLastPushed = view.IsPushed && !isSwinging && !isCharging;
                        // Before the move, which a frozen unit's clip ignores.
                        _animator.Freeze(view, isStunned || isPushed || isLastPushed, now);
                        view.IsPushed = isPushed;
                        var step = Follow(view, position, axes);
                        if (!isCharging)
                        {
                            // One that stands is moved by others: no step of its own, however slow it is.
                            float pace = chunk.IsComponentEnabled(ref intentHandle, i) ? PaceOf(stats[i]) : 1f;
                            _animator.Move(view, step, axes.ScreenTile, now, pace);
                        }
                    }

                    if (isCharging)
                    {
                        _animator.Charge(view, WayTo(charges[i].Target, position, axes), now);
                    }

                    // After the move, so the target's direction wins over the last step's.
                    if (isSwinging && view.SwingStart != swings[i].StartTick)
                    {
                        StartAttack(view, swings[i], position, now, axes);
                    }
                    else if (isTick && !isSwinging)
                    {
                        _casts.Hide(view);
                    }

                    _casts.Play(view, now);

                    _animator.Animate(view, now);
                    var viewPosition = axes.PlaceOf(math.lerp(view.Previous, view.Current, alpha));
                    if (isNew || !viewPosition.Equals(view.Position))
                    {
                        view.Root.transform.localPosition = viewPosition;
                        view.Position = viewPosition;
                    }

                    float healthFraction = CalculateHealthFraction(healths[i], stats[i]);
                    if (isNew || healthFraction != view.HealthFraction)
                    {
                        view.HealthFill.localScale = new Vector3(healthFraction, 1f, 1f);
                        view.HealthFraction = healthFraction;
                    }

                    // Also for a view just taken, which may still show the bar of the unit before.
                    _factory.ShowHealthBar(view, isEveryBarShown || (isWoundedBarShown && healthFraction < 1f));

                    // Effects change only in ticks. A view just taken may still show the sign of the unit before.
                    if (isTick)
                    {
                        var held = hasEffects ? effects[i] : default;
                        _marks.Show(view, held);
                        _factory.ShowHolderTint(view, HolderTintOf(held));
                        _overheadShots.Show(view, held, hasAwayShots ? awayShots[i] : default, now);
                        if (_clock.IsNewTick)
                        {
                            NoteLandings(view, held);
                        }
                    }

                    _marks.Play(view, now);
                    _overheadShots.Play(view, now);

                    var group = hasGroup ? groups[i].Group : Entity.Null;
                    _visible.Add(new VisibleUnit(entity, position, teams[i].Value, isCharacter, group, viewPosition, _looks.PickAreaOf(view, viewPosition)));
                }
            }
        }

        /// <summary>
        /// The tint of the first effect in the buffer's order that has one, the oldest; unlike a sign
        /// (<see cref="UnitMarks"/>) a stun's has no precedence. White without one.
        /// </summary>
        /// <param name="effects">Not created for a unit that can hold none.</param>
        private Color HolderTintOf(DynamicBuffer<ActiveEffect> effects)
        {
            int count = effects.IsCreated ? effects.Length : 0;
            for (int i = 0; i < count; i++)
            {
                var tint = _assets.HolderTint(effects[i].EffectId);
                if (tint != Color.white)
                {
                    return tint;
                }
            }

            return Color.white;
        }

        /// <summary>
        /// Takes down the effects that landed on the unit in the newest tick. Of several ticks in one frame the last one's alone,
        /// as of the events.
        /// </summary>
        /// <param name="effects">Not created for a unit that can hold none.</param>
        private void NoteLandings(UnitView view, DynamicBuffer<ActiveEffect> effects)
        {
            int count = effects.IsCreated ? effects.Length : 0;
            for (int i = 0; i < count; i++)
            {
                var effect = effects[i];
                if (effect.AppliedTick == _clock.Tick)
                {
                    _landings.Add(new EffectLanding(view, effect.EffectId));
                }
            }
        }

        /// <summary>
        /// Whether the stun that holds the unit ended the swing the view draws before its blow, however many ticks ago: a blow lands
        /// before the stuns of its tick, and the unit's own Swing may already hold the use's next hit. A stun applied again after
        /// that blow's tick, all of it between two frames, counts by its last time.
        /// </summary>
        private bool IsBroken(UnitView view, DynamicBuffer<ActiveEffect> effects)
        {
            for (int i = 0; i < effects.Length; i++)
            {
                if (_assets.IsStun(effects[i].EffectId))
                {
                    return effects[i].AppliedTick < view.SwingImpact;
                }
            }

            return false;
        }

        /// <summary>
        /// A view just taken for a unit (styled): standing at the newest position, facing right, or as its body did when it
        /// just got up from it, idle (its loop phase from the entity index).
        /// </summary>
        private void Start(UnitView view, Entity unit, float2 position, float now)
        {
            view.Previous = position;
            view.Current = position;
            view.Tick = _clock.Tick;
            var facing = _bodies.TryGetStanding(unit, out var body) ? body.Facing : Facing.Right;
            _animator.Begin(view, unit.Index, facing, now);
        }

        /// <summary>
        /// On a new tick the newest position becomes Current and the old Current becomes Previous, unless the unit jumped
        /// farther than the snap distance (sent in, respawned), which puts both at the newest position. Returns the drawn move
        /// per tick between the two, by which the unit walks and turns (<see cref="UnitAnimator.Move"/>). Measured across
        /// ticks, not frames, so the interpolation within a tick never flickers walk and idle.
        /// </summary>
        private Vector2 Follow(UnitView view, float2 position, in ViewAxes axes)
        {
            uint tick = _clock.Tick;
            uint ticks = math.max(tick - view.Tick, 1u);
            bool isJump = math.distance(view.Current, position) > _config.SnapDistance;
            view.Previous = isJump ? position : view.Current;
            view.Current = position;
            view.Tick = tick;
            view.StepTicks = ticks;
            return axes.ToView((view.Current - view.Previous) / ticks);
        }

        /// <summary>A slow unit's share of the ordinary speed; 1 for one as fast or faster, whose steps are long enough to be seen.</summary>
        private float PaceOf(in FinalStats stats) => math.min(stats.Value.MoveSpeed / 100f, 1f);

        /// <summary>
        /// A swing seen for the first time: the clip of its skill's motion from the swing's start (seconds of ticks already past), facing
        /// the target's newest position, a dead member's body for a skill that raises it (none for a swing without a target, or
        /// with one gone: the facing is kept), or along the swing's direction (a cone's, wherever its target went between two
        /// hits, or toward the place it was aimed at).
        /// </summary>
        private void StartAttack(UnitView view, in Swing swing, float2 position, float now, ViewAxes axes)
        {
            var toTarget = swing.Direction.Equals(float2.zero) ? WayTo(swing.Target, position, axes) : axes.ToView(swing.Direction);
            float secondsToImpact = _clock.SecondsOf(swing.ImpactTick - swing.StartTick);
            float elapsed = _clock.SecondsOf(_clock.Tick - swing.StartTick);
            _animator.Swing(view, swing.StartTick, swing.ImpactTick, toTarget, secondsToImpact, elapsed, now, _assets.Motion(swing.SkillId), swing.HitIndex);
            _casts.Start(view, swing, secondsToImpact, elapsed, now);
        }

        /// <summary>The screen move from a unit's newest position to its target's, a fallen character's body's; zero for a target that is gone.</summary>
        private Vector2 WayTo(Entity target, float2 position, in ViewAxes axes)
        {
            var placed = PlacedAs(target);
            if (!_entityManager.Exists(placed) || !_entityManager.HasComponent<LocalTransform>(placed))
            {
                return Vector2.zero;
            }

            // Local to the watched location: the simulation starts swings and charges only on targets in the user's location.
            var targetPosition = _entityManager.GetComponentData<LocalTransform>(placed).Position.xy - _watched.Origin;
            return axes.ToView(targetPosition - position);
        }

        /// <summary>The entity that stands or lies where the target is: a fallen character's body, else the target itself.</summary>
        private Entity PlacedAs(Entity target)
        {
            bool isFallen = _entityManager.HasComponent<Fallen>(target) && _entityManager.IsComponentEnabled<Fallen>(target);
            return isFallen ? _entityManager.GetComponentData<Fallen>(target).Body : target;
        }

        private float CalculateHealthFraction(Health health, FinalStats stats)
        {
            int maxHp = stats.Value.MaxHp;
            return maxHp > 0 ? math.saturate((float)health.Current / maxHp) : 0f;
        }
    }
}
