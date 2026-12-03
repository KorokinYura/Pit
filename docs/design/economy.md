# Economy

## Intent **[Yura]**

- No fast inflation: income grows with level, skills and gear, and there is always something to spend gold on and save up for (hiring, shop items, scrolls, skills, books).
- The game starts with `StartingGold` (config; 0 today). Gold is shared by the whole roster (one wallet).

## Gold in and out

- **In:** enemy kills (a random amount from the enemy's gold range), selling items, quest rewards.
- **Out:** hiring (`HireCost`; the first `FreeHires` characters are free), buying in the shop, learning skills that cost gold, buying back sales.

## Prices and selling **[Yura]**

- Every item has a base price, also items the shop doesn't sell; starting-rank items range from tens to tens of thousands of gold.
- Selling pays `SellPricePercent` of the base price. Some items can't be sold at all (`IsSellable`).
- Items are sold only from the shared stash, never from a character's inventory or equipment. **[Yura, 2026-12-02]**
- An enhanced item sells for its base price: enhancement is not refunded.
- Normal enhancement scrolls are relatively expensive, stable ones much more expensive.
- Selling crystals pays the same share as selling the item they came from, so dismantling is no gold loop.

## The shop

- One shop in the first version, in the hub. It sells the items listed in its asset (`Assets/_Pit/Content/Shops/`): every starting-rank item, the weakest next-rank items, scrolls, consumables, skill books. **[Yura]**
- Bought items go into the stash or into the inventory of a character in the hub; buying without enough gold or room is refused and nothing changes.

## Buyback **[Yura, 2026-12-02]**

- The shop remembers the last `BuybackCapacity` sales (config). Any of them can be bought back into the stash for exactly the gold the sale paid, so a mistaken sale costs nothing and earns nothing.
- An enhanced item comes back with its level. A sale older than the list is gone for good. The list is saved.
