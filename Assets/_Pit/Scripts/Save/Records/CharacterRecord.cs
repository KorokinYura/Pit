using System.Collections.Generic;
using Pit.Sim.Roster;

namespace Pit.Save.Records
{
    /// <summary>A hired character. Its stats are not saved: they follow from the class, the level and the equipment.</summary>
    public sealed class CharacterRecord
    {
        public ulong Id;
        public string Name = string.Empty;
        public int ClassId;
        public int Level;
        public long Xp;
        public ControlMode Control;
        /// <summary>
        /// The look (Appearance). A save written before it was kept reads as the male body and ids 0, which load as the first
        /// hairstyle and skin tone and no beard.
        /// </summary>
        public BodyType Body;
        public int Hair;
        /// <summary>0 for no beard.</summary>
        public int Beard;
        public int Skin;
        public int HealThresholdPercent;
        /// <summary>Null in a save written before it was kept (0 is a value of its own): it loads as the default.</summary>
        public int? ManaThresholdPercent;
        /// <summary>Autobattle search distance; a save written before it was kept reads as 0 and loads as the default.</summary>
        public float SearchRadius;
        /// <summary>
        /// Only read, from a save of the time autobattle had a setting of its own: whether it held the basic attack back. It
        /// decides AutoAttack over <see cref="AutoAttacks"/>. Null in every other save, and never written.
        /// </summary>
        public bool? HoldsBackBasicAttack;
        /// <summary>AutoAttack; null in a save written before it was kept: it loads as the class's value.</summary>
        public bool? AutoAttacks;
        /// <summary>AutoLoot; null in a save written before it was kept: it loads as on.</summary>
        public bool? AutoLoots;
        /// <summary>Fallen in its group's location (Fallen); a save written before this was kept reads as false.</summary>
        public bool IsFallen;
        /// <summary>How many ticks before the saved Tick the character fell; 0 when it is not fallen.</summary>
        public uint FallenTicks;
        /// <summary>
        /// Known skills that are not the class's own skills; those come back from the class itself. A skill later removed
        /// from the class's skills is therefore saved as learned and stays known.
        /// </summary>
        public List<int> LearnedSkills = new List<int>();
        /// <summary>
        /// The levels of known skills above level 1, class skills and learned ones, in the order the character knows them. A
        /// save written before skill levels has no such field: every skill loads at level 1.
        /// </summary>
        public List<SkillLevelRecord> SkillLevels = new List<SkillLevelRecord>();
        /// <summary>
        /// The toggle skills the player switched on, in the order they were; whether one sleeps is not saved. A save written
        /// before toggles has no such field: every one loads off.
        /// </summary>
        public List<int> Toggles = new List<int>();
        /// <summary>Only the slots that hold an item.</summary>
        public List<ItemSlotRecord> Inventory = new List<ItemSlotRecord>();
        /// <summary>Only the slots that hold an item.</summary>
        public List<EquipmentSlotRecord> Equipment = new List<EquipmentSlotRecord>();
        /// <summary>Only the slots that hold a skill or an item.</summary>
        public List<SkillBarSlotRecord> SkillBar = new List<SkillBarSlotRecord>();
        /// <summary>
        /// Only the skills not ready yet at the saved Tick (consumables count by their use skill), ordered by skill id. A
        /// save written before cooldowns were kept has no such field: every skill loads ready.
        /// </summary>
        public List<SkillCooldownRecord> Cooldowns = new List<SkillCooldownRecord>();
    }
}
