using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Training
{
    /// <summary>A control's row of the quest plate: a key's cap with its name, or a mouse button's picture, and what it does.</summary>
    public sealed class ControlRowView : MonoBehaviour
    {
        [Tooltip("As wide as its name and the padding.")]
        public RectTransform Cap = null!;
        public TMP_Text Key = null!;
        public Image Mouse = null!;
        public TMP_Text Words = null!;
    }
}
