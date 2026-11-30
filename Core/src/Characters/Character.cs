using Pit.Core.Items;
using Pit.Core.Units;

namespace Pit.Core.Characters
{
    public sealed class Character
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public string ClassId { get; init; } = "";
        public int Level { get; set; } = 1;
        public long Xp { get; set; }
        public Container Inventory { get; } = new Container(Leveling.InventorySlots);
        public SkillBar SkillBar { get; } = new SkillBar();
        public ControlMode Mode { get; set; } = ControlMode.Auto;
    }
}
