using Pit.Presentation.Units;
using Unity.Profiling;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// Moves the shield of each unit whose shield took a part of a hit in this frame's <see cref="CombatEvents"/>, and the two
    /// swords of each that parried one (<see cref="UnitAnimator.Block"/>, which says who stands free for it and has the
    /// clip). The word is <see cref="HitNumbers"/>', the sparks are <see cref="HitEffects"/>'.
    /// </summary>
    public sealed class BlockMoves
    {
        private readonly CombatEvents _events;
        private readonly UnitViews _units;
        private readonly UnitAnimator _animator;
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.BlockMoves.Sync");

        public BlockMoves(CombatEvents events, UnitViews units, UnitAnimator animator)
        {
            _events = events;
            _units = units;
            _animator = animator;
        }

        /// <summary>
        /// Call after <see cref="UnitViews.Sync"/> of the same frame, so that a swing or a step of the same tick wins, and before
        /// <see cref="HitEffects.Sync"/>, whose sparks fly from where the shield or the swords are drawn. On scaled time.
        /// </summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                // The living alone: one that fell in the same tick just falls.
                if ((hit.IsBlocked || hit.IsParried) && _units.TryGetView(hit.Target, out var view))
                {
                    _animator.Block(view, now);
                }
            }
        }
    }
}
