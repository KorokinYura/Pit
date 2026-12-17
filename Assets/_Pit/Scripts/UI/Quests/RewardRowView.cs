using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Quests
{
    /// <summary>
    /// One reward row of the quests window's details, on its prefab (manifest quests.details.rewardRow): the bag's slot
    /// showing the item, with its tooltip and card, or an empty slot under the gold's or the character slots' picture; the
    /// reward's name and its amount right of it.
    /// </summary>
    public sealed class RewardRowView : MonoBehaviour
    {
        public ItemSlotView Slot = null!;
        [Tooltip("Over the slot's back: the gold's or the character slots' picture; decoration.")]
        public Image Mark = null!;
        public TMP_Text Name = null!;
        public TMP_Text Amount = null!;
    }
}
