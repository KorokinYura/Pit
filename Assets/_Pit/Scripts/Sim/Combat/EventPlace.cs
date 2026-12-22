using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Sim.Combat
{
    /// <summary>
    /// Where a combat event (HitEvent, HealEvent, ManaEvent) happened: its target's location and position, copied into the
    /// event because the target may be gone by the time presentation reads it.
    /// </summary>
    internal readonly struct EventPlace
    {
        /// <summary>The location index of an event whose target is in no location, like the hub view's: nothing draws it.</summary>
        private const int NoLocation = -1;

        public readonly int LocationIndex;
        public readonly float2 Position;

        public EventPlace(Entity target, EntityManager entities, in ComponentLookup<LocalTransform> transforms)
        {
            LocationIndex = entities.HasComponent<LocationId>(target) ? entities.GetSharedComponent<LocationId>(target).Index : NoLocation;
            Position = transforms.TryGetComponent(target, out var transform) ? transform.Position.xy : float2.zero;
        }
    }
}
