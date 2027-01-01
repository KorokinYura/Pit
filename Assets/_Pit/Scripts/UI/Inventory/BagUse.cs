using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.UI.BottomBar;
using Unity.Entities;

namespace Pit.UI.Inventory
{
    /// <summary>
    /// The right click on a consumable in a character's bag: that character uses one, whoever is selected, by the rules of a skill bar's
    /// slot. What can't be used now is sent all the same, for the simulation to say why.
    /// </summary>
    public sealed class BagUse
    {
        private readonly BottomBarReader _reader;
        private readonly Selection _selection;
        private readonly Aiming _aiming;
        private readonly CharacterOrders _orders;

        public BagUse(BottomBarReader reader, Selection selection, Aiming aiming, CharacterOrders orders)
        {
            _reader = reader;
            _selection = selection;
            _aiming = aiming;
            _orders = orders;
        }

        /// <summary>
        /// One that raises the dead is aimed first, as from its slot, and clicked again it does nothing more. Only the selected character
        /// aims, so its owner is selected with it, and the camera follows it as anyone newly selected.
        /// </summary>
        public void Use(Entity character, ContentId itemId)
        {
            if (_aiming.IsFromBag(character, itemId))
            {
                return;
            }

            if (CanAim(character, itemId) && (_selection.Selected == character || _selection.TrySelect(character)))
            {
                _aiming.BeginFromBag(character, itemId);
            }
            else
            {
                _orders.UseBagItem(character, itemId, default);
            }
        }

        /// <summary>Whether it is used by pointing, and would be used at once.</summary>
        private bool CanAim(Entity character, ContentId itemId)
        {
            return _orders.TakesOrders(character)
                && _reader.TryReadItem(character, itemId, out var item)
                && item.IsReady
                && _aiming.IsAimed(item.Content);
        }
    }
}
