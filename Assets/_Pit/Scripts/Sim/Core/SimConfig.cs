using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Singleton with global simulation settings, baked from authoring (tests use TestConfig).</summary>
    public struct SimConfig : IComponentData
    {
        public int TicksPerSecond;
        public int GroundItemDespawnTicks;
        public int InventorySlotCount;
        public int SkillBarSlotCount;
        public int MaxActiveCharacters;
        public float LootSafeRadius;
        public float PickupRadius;
        public float LocationSpacing;
    }
}
