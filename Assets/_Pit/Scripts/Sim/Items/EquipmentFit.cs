using Pit.Sim.Content;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Rules that tie equipment types to slots. <c>default(EquipmentFit)</c> is enough to call them.
    /// </summary>
    public struct EquipmentFit
    {
        /// <summary>
        /// Main slots are the ones drawn on the character: weapons, shields and armor pieces. Only they have ranks
        /// and scroll enhancement; jewelry only adds stats.
        /// </summary>
        public bool IsMain(EquipmentType type)
        {
            switch (type)
            {
                case EquipmentType.OneHandedWeapon:
                case EquipmentType.TwoHandedWeapon:
                case EquipmentType.Shield:
                case EquipmentType.Helmet:
                case EquipmentType.Armor:
                case EquipmentType.Gloves:
                case EquipmentType.Boots:
                    return true;
                default:
                    return false;
            }
        }
    }
}
