using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.UI.Common
{
    /// <summary>
    /// The selected character's set pieces, which the card and the tooltip of an item of no one's (a stash's, a shop's)
    /// count (Plan 06 M2 Task 6). Read once a frame, before anything draws an item's text, from the equipment read-only; with
    /// no one selected, or one without equipment, it is read from no one and counts nothing. While the baked content is
    /// missing it keeps what it has.
    /// </summary>
    public sealed class SelectedSets
    {
        private readonly EntityManager _entityManager;
        private readonly Selection _selection;
        private readonly EntityQuery _content;

        public SelectedSets(World world, Selection selection)
        {
            _entityManager = world.EntityManager;
            _selection = selection;
            // Owned by the world and disposed with it.
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        /// <summary>The selected character's set pieces; its version rises only when they change.</summary>
        public ObservableData<WornSets> Sets { get; } = new ObservableData<WornSets>(default);

        public void Read()
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated)
            {
                return;
            }

            var selected = _selection.Selected;
            var sets = _entityManager.Exists(selected) && _entityManager.HasBuffer<EquipmentSlot>(selected)
                ? new WornSets(_entityManager.GetBuffer<EquipmentSlot>(selected, true), ref content.Blob.Value)
                : default;
            if (!sets.Equals(Sets.Value))
            {
                Sets.Set(sets);
            }
        }
    }
}
