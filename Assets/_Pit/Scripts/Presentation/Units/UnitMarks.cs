using Pit.ContentAssets;
using Pit.Sim.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Chooses the sign over a unit's head, a still one (<see cref="EffectAsset.Mark"/>) or a loop
    /// (<see cref="EffectAsset.MarkClip"/>): a stun's before all others, else the one of the first effect it holds, in its buffer's
    /// order, that has one. <see cref="UnitViews"/> asks once a tick; a unit without effects costs a look at its empty buffer.
    /// A loop's frame is shown every frame (<see cref="Play"/>).
    /// </summary>
    public sealed class UnitMarks
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;
        private readonly ClipPlayer _player = default;

        public UnitMarks(ContentAssetIndex assets, UnitViewFactory factory)
        {
            _assets = assets;
            _factory = factory;
        }

        /// <param name="effects">The unit's; not created for a unit that can hold none.</param>
        public void Show(UnitView view, DynamicBuffer<ActiveEffect> effects)
        {
            var (mark, clip) = effects.IsCreated ? SignOf(effects) : default;
            view.MarkClip = clip;
            if (clip == null)
            {
                _factory.ShowMark(view, mark);
            }
        }

        /// <summary>
        /// Every frame, after <see cref="Show"/>: the loop's frame at <paramref name="now"/> (scaled seconds, so it stands in a
        /// pause), written only when it changed. All loops of one clip run in step.
        /// </summary>
        public void Play(UnitView view, float now)
        {
            if (view.MarkClip is { } clip)
            {
                _factory.ShowMark(view, clip.Frames[_player.LoopFrame(clip.Frames.Length, clip.FramesPerSecond, now)]);
            }
        }

        /// <summary>
        /// The stun's, else the first in the buffer's order (<see cref="ActiveEffect"/>): the oldest, or the one that took an older
        /// rival's place. An effect has a still one or a loop.
        /// </summary>
        private (Sprite? Mark, SpriteClip? Clip) SignOf(DynamicBuffer<ActiveEffect> effects)
        {
            (Sprite? Mark, SpriteClip? Clip) oldest = default;
            bool isFound = false;
            for (int i = 0; i < effects.Length; i++)
            {
                var id = effects[i].EffectId;
                bool isStun = _assets.IsStun(id);
                if (isFound && !isStun)
                {
                    continue;
                }

                var mark = _assets.EffectMark(id);
                var clip = _assets.EffectMarkClip(id);
                if (mark == null && clip == null)
                {
                    continue;
                }

                if (isStun)
                {
                    return (mark, clip);
                }

                oldest = (mark, clip);
                isFound = true;
            }

            return oldest;
        }
    }
}
