# Economy

## Intent **[Yura]**

- No fast inflation: income grows with level, skills and gear, and there is always something to spend gold on and save up for (hiring, shop items, scrolls, skills, books).
- The game starts with `StartingGold` (config). Gold is shared by the whole roster (one wallet).

## Gold in and out

- **In:** enemy kills (a random amount from the enemy's gold range), selling items, quest rewards.
- **Planned (Yura, 2026-12-05): only humanoid enemies drop gold.** A non-humanoid enemy (a beast, for example) drops no gold, but has a chance to drop **trophies**: items that can only be sold to the shop, such as rat tails. **[builder]** An enemy type gets a creature kind in its content (humanoid, beast, …), and the content build rejects a gold range on a non-humanoid; a trophy is its own item kind, stackable and sellable, with no other use. Trophies stack much higher than resources (`MaxStack`) and each is worth relatively little (`Price`) **[Yura, 2026-12-05]** (`rat_tail` and `wolf_pelt` ship today as resources and become trophies). This also changes the shipped rats and wolves, which drop gold today, so the balance report is run again when it is built.
- **Out:** hiring (`HireCost`; the first `FreeHires` characters are free), buying in the shop, learning skills that cost gold, buying back sales. Planned: hub building upgrades, which cost resources **[Yura, 2026-12-07]** and may cost gold **[builder]** (see world).

## Prices and selling **[Yura]**

- Every item has a base price, also items the shop doesn't sell; starting-rank items' base prices spread widely, from cheap to very expensive (`Price`, set per item asset).
- Selling pays `SellPricePercent` of the base price. Some items can't be sold at all (`IsSellable`).
- Items are sold only from the shared stash, never from a character's inventory or equipment. **[Yura, 2026-12-02]**
- An enhanced item sells for its base price: enhancement is not refunded.
- Normal enhancement scrolls are relatively expensive, stable ones much more expensive.
- Selling crystals pays the same share as selling the item they came from, so dismantling is no gold loop. **[builder]** The content build checks it: the config's `Crystal` item must be in the content, a resource, with `Price` equal to `CrystalValue`.

## The shop

- One shop in the first version, in the hub. It sells the items listed in its asset (`Assets/_Pit/Content/Shops/`): every starting-rank item (rank belongs to main-slot items; jewelry has none, see items and enhancement), the weakest next-rank items, scrolls, consumables, skill books. **[Yura]** The shipped `general_store` sells the starting-rank `rusty_sword`, `wooden_shield`, `leather_cap`, the hood `cloth_hood` and cloth set (`cloth_armor`, `cloth_gloves`, `cloth_boots` and the cloak `cloth_cloak`), the jewelry `copper_ring` **[builder]**, the next-rank `iron_sword` and `iron_helmet`, the consumables `heal_potion`, `rage_potion` and `bandage`, the enhancement scrolls and a skill book.
- Bought items go into the stash or into the inventory of a character in the hub; buying without enough gold or room is refused and nothing changes. A buy costs `EconomyRules.CalculateBuyPrice` (the item's `Price` times the count). **[builder]** In the shop window (see interface-and-graphics, the shop window) a buy goes to the stash unless its "Into" line names the character selected in the village; the goods are shown by rank for the main-slot gear, from the lowest, then the rest (jewelry, scrolls, consumables, books), as slots without headers, each item's rank in its tooltip; which shop the hub's building opens is the hub location asset's `Shop`.

- **A shop list is one deal [Yura, 2026-12-13].** If the gold or the room is short for the whole buy list, nothing is bought; buying back costs gold, so it follows the same rule. **[builder]** Selling follows it too, for one rule on every tab: a confirmed list is one deal, all its lines or none, refused with one reason, the first that fails. Buy: an empty list, a good the shop doesn't sell, a count below 1, a target that is not a living character's or the stash's inventory in the hub, the gold short, the room short (every line is tried, and the target is put back as it was when one doesn't fit). **[builder]** Two lines of one good in a deal are allowed (the shop window merges them into one), each checked and added in turn. Sell: an empty list, a stash slot listed twice, a slot that no longer holds the listed item (the same upgraded one, for an upgraded item) or is locked, an item that can't be sold, a count below 1 or above the slot's. Buyback: an empty list, a sale listed twice, a sale no longer in the buyback list, the gold short, a sale that can't be put back (the stash is put back as it was). A list's total is the sum of its lines, each priced as one buy or sale of that count is (`EconomyRules.CalculateBuyPrice`, `CalculateSellPrice`, a sale's own price), so a deal costs or pays exactly what its lines would one by one. **[builder]** Two deals in one tick are applied in an order that depends only on their content (for Buy the target and shop, then their lines; for Sell and Buyback their lines), the later one seeing what the earlier took: of two sales from one stash slot the second goes only if enough is left, of two buybacks of one sale the second is refused, of two buys the second pays only if the gold is still there. A refused deal says its reason like any refused command, and the shop window learns each deal's outcome from the simulation. Nothing new is saved.
- **The lists [Yura, 2026-12-13].** Buying, selling and buying back go through a list (see interface-and-graphics, the shop window): items are put into a buy, sell or buyback list first, and nothing changes (gold, items) until the list is confirmed as one deal.

- **Planned: settlement traders [Yura, 2026-12-08].** A settlement (see world) may have a trader, a shop in an NPC window whose goods open with reputation. **[builder]** It works like the hub's shop: it sells to the stash or to the character at the NPC (a character walks up to it, as to any NPC in a location), and buys from the stash only, with the same buyback list.

## Buyback **[Yura, 2026-12-02]**

- The shop remembers the last `BuybackCapacity` sales (config). Any of them can be bought back into the stash for exactly the gold the sale paid, so a mistaken sale costs nothing and earns nothing.
- An enhanced item comes back with its level. A sale older than the list is gone for good. The list is saved.
- **[builder]** Each line of a confirmed sell list is one sale, so one buyback entry, in the list's order; the entries beyond `BuybackCapacity` drop out after all the tick's sales, oldest first.
- **[Yura, 2026-12-13]** A sell list could hold more lines than `BuybackCapacity` keeps, which would push its own first lines out of the buyback list at once, so the shop window holds the Sell list at most at `BuybackCapacity` lines (fewer when the list has fewer slots); `BuybackCapacity` is not raised to the list's capacity: the Sell list stays the shorter one. **[builder]** Its list's slots when `BuybackCapacity` is 0, buyback off (see interface-and-graphics, the shop window).
