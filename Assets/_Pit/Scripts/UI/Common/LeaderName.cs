using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>A character's name that makes room for the crown of its group's leader. It decides nothing.</summary>
    public sealed class LeaderName : MonoBehaviour
    {
        [Tooltip("Disabled: nobody leads at first.")]
        public Image Crown = null!;
        public RectTransform Name = null!;
        [Tooltip("How far the crown pushes the name's left end.")]
        public float Shift;

        public void Show(bool isLeader)
        {
            if (isLeader != Crown.enabled)
            {
                Crown.enabled = isLeader;
                Name.offsetMin += new Vector2(isLeader ? Shift : -Shift, 0f);
            }
        }
    }
}
