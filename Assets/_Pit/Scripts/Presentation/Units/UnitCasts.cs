using Pit.ContentAssets;
using Pit.Sim.Combat;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// The spell that is born and grows in front of its caster (<see cref="SkillAsset.CastClip"/>), from the start of the swing
    /// until it leaves, its frame by the share of the cast that has passed. <see cref="UnitViews"/> starts it with the swing and
    /// hides it in the first tick without one, whatever ended it; a target that is gone ends nothing.
    /// </summary>
    public sealed class UnitCasts
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;
        private readonly ClipPlayer _player = default;

        public UnitCasts(ContentAssetIndex assets, UnitViewFactory factory)
        {
            _assets = assets;
            _factory = factory;
        }

        /// <summary>
        /// The spell of a swing first seen now, in place of the one before; none for a skill without a clip, and for a later hit of
        /// one use, whose spell left with the first.
        /// </summary>
        /// <param name="secondsToImpact">From the swing's start until the spell leaves.</param>
        /// <param name="elapsed">How much of it has passed, in seconds.</param>
        public void Start(UnitView view, in Swing swing, float secondsToImpact, float elapsed, float now)
        {
            var clip = swing.HitIndex == 0 && secondsToImpact > 0f ? _assets.CastClip(swing.SkillId) : null;
            view.CastClip = clip;
            view.CastStart = now - elapsed;
            view.CastSeconds = secondsToImpact;
            if (clip == null)
            {
                Hide(view);
            }
        }

        /// <summary>Every frame: the spell at <paramref name="now"/> (scaled seconds, so it stands in a pause), written only when its frame changed.</summary>
        public void Play(UnitView view, float now)
        {
            if (view.CastClip is { } clip)
            {
                _factory.ShowCast(view, clip[_player.ShareFrame(clip.Length, (now - view.CastStart) / view.CastSeconds)]);
            }
        }

        public void Hide(UnitView view)
        {
            _factory.HideCast(view);
        }
    }
}
