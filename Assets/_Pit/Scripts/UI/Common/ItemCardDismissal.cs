using VContainer.Unity;

namespace Pit.UI.Common
{
    /// <summary>A press of the pointer off the item card closes it, before what was pressed acts.</summary>
    public sealed class ItemCardDismissal : ITickable
    {
        private readonly PointerPress _press;
        private readonly ItemCard _card;

        public ItemCardDismissal(PointerPress press, ItemCard card)
        {
            _press = press;
            _card = card;
        }

        public void Tick()
        {
            if (_card.IsOpen && _press.TryFind(out var pressed))
            {
                _card.OnPressed(pressed);
            }
        }
    }
}
