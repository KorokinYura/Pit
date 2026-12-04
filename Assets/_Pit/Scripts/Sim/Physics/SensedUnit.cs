using System;
using Unity.Entities;

namespace Pit.Sim.Physics
{
    /// <summary>A unit a <see cref="UnitSensor"/> found, ordered by edge distance, then PersistentId.</summary>
    public struct SensedUnit : IComparable<SensedUnit>
    {
        public Entity Unit;
        public float Distance;
        public ulong Id;

        public int CompareTo(SensedUnit other)
        {
            int order = Distance.CompareTo(other.Distance);
            return order != 0 ? order : Id.CompareTo(other.Id);
        }
    }
}
