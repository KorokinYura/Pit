using Pit.Sim.Units;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Chooses the sign over a unit's head (<see cref="Pit.ContentAssets.EffectAsset.Mark"/>): the one of the first effect
    /// it holds, in its buffer's order, that has one. <see cref="UnitViews"/> asks once a tick; a unit without effects costs a look at its empty
    /// buffer.
    /// </summary>
    public sealed class UnitMarks
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;

        public UnitMarks(ContentAssetIndex assets, UnitViewFactory factory)
        {
            _assets = assets;
            _factory = factory;
        }

        /// <param name="effects">The unit's; not created for a unit that can hold none.</param>
        public void Show(UnitView view, DynamicBuffer<ActiveEffect> effects)
        {
            _factory.ShowMark(view, effects.IsCreated ? MarkOf(effects) : null);
        }

        /// <summary>
        /// The first in the buffer's order (<see cref="ActiveEffect"/>): the oldest, or the one that took an older rival's place.
        /// </summary>
        private Sprite? MarkOf(DynamicBuffer<ActiveEffect> effects)
        {
            for (int i = 0; i < effects.Length; i++)
            {
                var mark = _assets.EffectMark(effects[i].EffectId);
                if (mark != null)
                {
                    return mark;
                }
            }

            return null;
        }
    }
}
