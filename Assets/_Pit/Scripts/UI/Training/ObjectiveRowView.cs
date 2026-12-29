using TMPro;
using UnityEngine;

namespace Pit.UI.Training
{
    /// <summary>An objective's row of the quest plate: its words, and its counter at the right.</summary>
    public sealed class ObjectiveRowView : MonoBehaviour
    {
        public TMP_Text Words = null!;
        public TMP_Text Counter = null!;
    }
}
