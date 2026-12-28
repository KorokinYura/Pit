using Pit.ContentAssets;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The shots an effect launches as they wait over its holder's head (<see cref="EffectAsset.WaitingShots"/>). They grow as the
    /// effect lands; one that left (<see cref="AwayShot"/>) is gone at once and has grown again by the tick it is back in, so that in
    /// a fight, where it leaves in that very tick, it is seen at all. <see cref="UnitViews"/> asks once a tick
    /// (<see cref="Show"/>) and shows a frame every frame (<see cref="Play"/>); a unit without effects costs a look at its empty buffer.
    /// </summary>
    public sealed class OverheadShots
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;
        private readonly TickClock _clock;
        private readonly ClipPlayer _player = default;

        public OverheadShots(ContentAssetIndex assets, UnitViewFactory factory, TickClock clock)
        {
            _assets = assets;
            _factory = factory;
            _clock = clock;
        }

        /// <param name="effects">The unit's; not created for a unit that can hold none.</param>
        /// <param name="away">The unit's; not created for a unit that launches none.</param>
        public void Show(UnitView view, DynamicBuffer<ActiveEffect> effects, DynamicBuffer<AwayShot> away, float now)
        {
            var (shots, effect) = effects.IsCreated && away.IsCreated ? ShotsOf(effects) : default;
            if (!ReferenceEquals(view.WaitingShots, shots))
            {
                _factory.HideOverheadShots(view);
                view.WaitingShots = shots;
                for (int i = 0; shots != null && i < shots.Length; i++)
                {
                    var shot = _factory.OverheadShotOf(view, i, shots[i].Offset);
                    shot.GrowsAt = TimeOf(effect.AppliedTick, now);
                    shot.BackTick = 0;
                }
            }

            for (int i = 0; shots != null && i < away.Length; i++)
            {
                int place = away[i].Place;
                if (away[i].EffectId != effect.EffectId || place >= shots.Length || view.OverheadShots[place].BackTick == away[i].BackTick)
                {
                    continue;
                }

                var clip = shots[place].Clip;
                view.OverheadShots[place].BackTick = away[i].BackTick;
                view.OverheadShots[place].GrowsAt = TimeOf(away[i].BackTick, now) - clip.Frames.Length / clip.FramesPerSecond;
            }
        }

        /// <summary>Every frame, after <see cref="Show"/>: each shot at <paramref name="now"/> (scaled seconds, so it stands in a pause), written only when it changed.</summary>
        public void Play(UnitView view, float now)
        {
            if (view.WaitingShots is not { } shots)
            {
                return;
            }

            for (int i = 0; i < shots.Length; i++)
            {
                var shot = view.OverheadShots[i];
                var clip = shots[i].Clip;
                _factory.ShowOverheadShot(shot, now < shot.GrowsAt ? null : clip.Frames[_player.OnceFrame(clip.Frames.Length, clip.FramesPerSecond, now - shot.GrowsAt)]);
            }
        }

        /// <summary>Those of the first effect the unit holds that has any, and that effect.</summary>
        private (WaitingShot[]? Shots, ActiveEffect Effect) ShotsOf(DynamicBuffer<ActiveEffect> effects)
        {
            for (int i = 0; i < effects.Length; i++)
            {
                if (_assets.WaitingShots(effects[i].EffectId) is { } shots)
                {
                    return (shots, effects[i]);
                }
            }

            return default;
        }

        /// <summary>When a tick was or will be, at <paramref name="now"/>; the world may be ahead of the clock by a tick.</summary>
        private float TimeOf(uint tick, float now)
        {
            return tick > _clock.Tick ? now + _clock.SecondsOf(tick - _clock.Tick) : now - _clock.SecondsOf(_clock.Tick - tick);
        }
    }
}
