using System.Text;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Forge
{
    /// <summary>
    /// One ingredient's box of the forge (manifest forge.craft.boxes): its slot (tooltip and card), its name cut with an
    /// ellipsis, and "xneed (have)" under it, in the success color when the stash has enough and the warning color when it
    /// is short; an unused box shows an empty slot and no texts. It writes only what changed.
    /// </summary>
    public sealed class IngredientBoxView : MonoBehaviour
    {
        public ItemSlotView Slot = null!;
        public TMP_Text Name = null!;
        [Tooltip("'xneed (have)': never cut.")]
        public TMP_Text Amounts = null!;

        private readonly StringBuilder _text = new StringBuilder(24);
        private UiConfig _config = null!;
        private string _name = "";
        private long _need = -1;
        private long _have = -1;

        /// <summary>The item it shows; none for an unused box.</summary>
        public ContentId Item { get; private set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            _config = config;
            Slot.AttachShown(config, looks, tooltip, itemTooltip, null);
            Name.color = config.TextColor;
            Forget();
        }

        /// <param name="name">A kept string: compared by reference.</param>
        public void Show(ContentId item, string name, long need, long have)
        {
            Item = item;
            Slot.Show(new SlotItem(item, 1, Entity.Null, 0, false));
            if (!ReferenceEquals(name, _name))
            {
                _name = name;
                Name.SetText(name);
            }

            if (need == _need && have == _have)
            {
                return;
            }

            bool wasShort = _have < _need;
            bool isFirst = _need < 0;
            _need = need;
            _have = have;
            var number = default(NumberText);
            _text.Clear().Append('x');
            number.AppendAmount(_text, need).Append(" (");
            number.AppendAmount(_text, have).Append(')');
            Amounts.SetText(_text);
            bool isShort = have < need;
            if (isFirst || isShort != wasShort)
            {
                Amounts.color = isShort ? _config.WarningColor : _config.SuccessColor;
            }
        }

        /// <summary>An unused box: an empty slot, no texts.</summary>
        public void ShowNone()
        {
            if (Item.IsNone && _need < 0)
            {
                return;
            }

            Forget();
        }

        /// <summary>Nothing drawn: the next show writes everything.</summary>
        public void Forget()
        {
            Item = default;
            Slot.Show(default);
            _name = "";
            Name.SetText("");
            _need = -1;
            _have = -1;
            Amounts.SetText("");
        }
    }
}
