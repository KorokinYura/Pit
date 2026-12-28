using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Skills
{
    /// <summary>
    /// What learning a skill and raising its level both take, the one place of that rule: the character's level, the
    /// player's gold and, when the needs name one, a skill book, the character's own first, else the stash's while the
    /// character is in the hub (a locked stack too). It checks through read-only containers, so a refusal moves no change
    /// version (requests.md), and pays through read-write ones. A system makes it in OnUpdate from its lookups.
    /// </summary>
    public struct SkillPurchase
    {
        /// <summary>How many skill books needs that name one take.</summary>
        public const int BooksNeeded = 1;

        private ItemContainers _seen;
        private ItemContainers _containers;
        private readonly ItemContainerRef _stash;
        private readonly BlobAssetReference<ContentBlob> _content;

        /// <param name="seen">Over read-only inventory lookups: what the checks read.</param>
        /// <param name="containers">Over read-write inventory lookups: what the payment takes the book from.</param>
        /// <param name="stash">The shared stash's inventory.</param>
        public SkillPurchase(ItemContainers seen, ItemContainers containers, ItemContainerRef stash, BlobAssetReference<ContentBlob> content)
        {
            _seen = seen;
            _containers = containers;
            _stash = stash;
            _content = content;
        }

        /// <summary>
        /// Whether the character can pay for the needs now; false with the refusal's words, checked in this order: the
        /// character's level, the gold, the book.
        /// </summary>
        public bool CanPay(Entity character, int characterLevel, long gold, in SkillNeedsBlob needs, out FixedString128Bytes refusal)
        {
            refusal = default;
            if (characterLevel < needs.Level)
            {
                refusal = "The character's level is too low.";
                return false;
            }

            if (gold < needs.GoldCost)
            {
                refusal = "Not enough gold.";
                return false;
            }

            if (!needs.BookItemId.IsNone && !TryFindBook(character, needs.BookItemId, out _))
            {
                refusal = "The skill book is missing.";
                return false;
            }

            return true;
        }

        /// <summary>Pays needs that <see cref="CanPay"/> found met: the gold from the wallet and one book.</summary>
        public void Pay(Entity character, in SkillNeedsBlob needs, ref PlayerWallet wallet)
        {
            wallet.Gold -= needs.GoldCost;
            if (!needs.BookItemId.IsNone && TryFindBook(character, needs.BookItemId, out var source))
            {
                _containers.GetInventory(source, _content).TryRemove(needs.BookItemId, BooksNeeded);
            }
        }

        /// <summary>Where the book is taken from: the character's inventory, else the stash it can reach.</summary>
        private bool TryFindBook(Entity character, ContentId book, out ItemContainerRef source)
        {
            source = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
            if (_seen.GetInventory(source, _content).CountOf(book) >= BooksNeeded)
            {
                return true;
            }

            source = _stash;
            return _seen.IsReachable(_stash, character) && _seen.GetInventory(_stash, _content).CountOf(book) >= BooksNeeded;
        }
    }
}
