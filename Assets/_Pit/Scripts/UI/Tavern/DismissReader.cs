using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// What the simulation would answer a dismissal now, as DismissCharacterSystem asks <see cref="DismissRule"/>; read-only,
    /// its queries owned by the world and disposed with it.
    /// </summary>
    public sealed class DismissReader
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _content;
        private readonly EntityQuery _stash;
        private readonly EntityQuery _opened;

        public DismissReader(World world)
        {
            _entityManager = world.EntityManager;
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _stash = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>());
            _opened = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
        }

        /// <param name="characterCount">Every character there is.</param>
        public DismissCheck Check(Entity character, int characterCount)
        {
            if (!_entityManager.Exists(character) || !_entityManager.HasComponent<Character>(character)
                || !_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_stash.TryGetSingletonEntity<SharedStash>(out var stashEntity)
                || !_opened.TryGetSingletonBuffer<OpenedLocation>(out var opened, true))
            {
                return DismissCheck.Gone;
            }

            var group = _entityManager.GetComponentData<GroupMember>(character).Group;
            var facts = new DismissFacts
            {
                IsCharacter = true,
                IsAway = group != Entity.Null && _entityManager.GetComponentData<Group>(group).Location != Entity.Null,
                IsReentering = group != Entity.Null && _entityManager.HasComponent<ReenterLocation>(group),
                IsDead = _entityManager.IsComponentEnabled<Fallen>(character),
            };
            var items = new CarriedItems(_entityManager.GetBuffer<InventorySlot>(character, true), _entityManager.GetBuffer<EquipmentSlot>(character, true), content.Blob);
            var stash = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(stashEntity, true), content.Blob, _entityManager.GetComponentData<SharedStash>(stashEntity).Capacity);
            return new DismissRule().Check(facts, new OpenedLocationLookup(opened).IsHubOpen(ref content.Blob.Value), characterCount, items, stash);
        }
    }
}
