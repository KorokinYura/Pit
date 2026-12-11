using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>What the pointer drags, over everything on the canvas: an icon or a name. It takes no pointer.</summary>
    public sealed class DragIcon : MonoBehaviour
    {
        public Image Icon = null!;
        [Tooltip("The name's box, beside the pointer.")]
        public GameObject Label = null!;
        public TMP_Text Name = null!;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            Name.color = config.TextColor;
            Hide();
        }

        /// <param name="icon">Null: nothing to see.</param>
        public void Show(Sprite? icon)
        {
            Icon.sprite = icon;
            Icon.enabled = icon != null;
            Label.SetActive(false);
            Raise();
        }

        public void Show(string name)
        {
            Icon.enabled = false;
            Name.SetText(name);
            Label.SetActive(true);
            Raise();
        }

        /// <summary>Goes to a point of the screen.</summary>
        public void MoveTo(Vector2 point)
        {
            // An overlay canvas's world units are screen pixels.
            transform.position = point;
            Raise();
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }

        /// <summary>Something may have come over it since.</summary>
        private void Raise()
        {
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
        }
    }
}
