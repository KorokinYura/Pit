using System.Text;

namespace Pit.UI.Common
{
    /// <summary>A grid's own lines under an item's stats in its tooltip (the shop's prices and right-click lines), by the slot's view index.</summary>
    public interface IItemTipLines
    {
        void Write(int view, StringBuilder text);
    }
}
