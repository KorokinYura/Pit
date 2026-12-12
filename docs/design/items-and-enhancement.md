# Items and enhancement

## Item model

- Items are fixed templates: no random stats. Variety comes from upgrades: almost any item can be upgraded in different ways (enhancement now; gem sockets and others later). **[Yura]** An item is a template plus the upgrade state of one specific piece.
- Every item has a **rarity** (common … legendary) that the UI colors it by; it changes no rules. Skill books use it today.
- Kinds: equipment, resource, part (of a specific item, for example a long sword blade), consumable, scroll, skill book. Planned: trophy, an item only sold to the shop (see economy). **[Yura, 2026-12-05]** Planned: boss key, a stackable item that lets a group enter one boss location (see world). **[Yura, 2026-12-07]**
- Every item has a base price, also the ones no shop sells (see economy).
- Content: `Assets/_Pit/Content/Items/`. Shipped main-slot gear: weapons `rusty_sword`, `iron_sword`, `long_sword` (one-handed) and `great_axe` (two-handed), the shield `wooden_shield`, the helmets `leather_cap`, `iron_helmet` and the starting-rank hood `cloth_hood`, the placeholder cloth set `cloth_armor`, `cloth_gloves`, `cloth_boots` and the cloak `cloth_cloak` (starting rank; small `Defense` bonuses, the armor also `MaxHp`). Each has a look (see interface and graphics). **[Yura, 2026-12-07]** The cloth set ships as placeholders, so every drawn slot has an item; its numbers are for Yura to tune. **[builder]** The cloak and the hood join it the same way: each has a `Defense` bonus and a `Price` set like the gloves' **[Yura, 2026-12-09]**, and the hood has no `MaxHp`, so it is weaker and cheaper than the leather cap.

## Equipment slots **[Yura, 2026-12-02]**

- 12 slots: main hand, off hand, helmet, armor, gloves, boots, 2 rings, 2 earrings, a necklace, a cloak.
- The **main slots** are the seven drawn on the character: main hand, off hand, helmet, armor, gloves, boots, cloak. Rings, earrings and the necklace give stats only. **[Yura]**
- **The cloak [Yura, 2026-12-08].** The twelfth slot, drawn on the character: it hangs behind the back (see interface, Character graphics). It has no hood: a **hood** is headgear and goes in the helmet slot, so it replaces a cap or helmet. **[builder]** The cloak is main-slot equipment like the other drawn slots (ranks, enhancement with armor scrolls); only a cloak fits its slot. Its slot is appended after the necklace, so old saves stay valid: a save from before it loads with the cloak slot empty. The general store sells a starting-rank cloth cloak and a cloth hood (see the shipped items above).
- More slots come later (for example a belt), each with its own upgrade method. Slots are only ever added at the end, so old saves stay valid; the slot table is fixed in code on purpose. **[builder]**
- **Hands:** a one-handed weapon fits the main hand, and the off hand only for a character that knows the passive skill **Dual wield** (two of them = dual wield) **[Yura, 2026-12-12]**; a shield fits only the off hand; a two-handed weapon goes to the main hand and needs the off hand empty. **[Yura]** **[builder]** Without the skill, putting a one-handed weapon into the off hand (a drag, also with the main hand empty) is refused with "A weapon in the off hand needs the Dual wield skill.", and a right click never picks the off hand for it: it takes the main hand, and what was there goes back to the inventory. Dual wield is a skill field (`AllowsDualWield`, see skills), so another passive may allow it too. No class starts with it, so a class's starting gear never puts a weapon into the off hand (refused when content is baked). A one-handed weapon equipped without choosing a slot (a right click) while a two-handed one is held goes into the main hand, and the two-handed one goes back to the inventory. **[Yura, 2026-12-11]**
- **The two-handed weapon in the off hand [Yura, 2026-12-12]:** while the main hand holds a two-handed weapon, the inventory window draws it, darker, in the empty off-hand slot too, so it is plain that it takes both hands. **[builder]** It is no item of that slot: it doesn't drag, a right click on it does nothing, its hover shows the weapon's short tooltip, and a drop on the slot is a drop on an empty off hand.
- Gear is equipped by right click or drag & drop, and taken off the same ways. **[Yura]**

## Ranks **[Yura]**

- Main-slot equipment has a rank (0 = the starting rank). Each rank has several items of each type, from weaker to stronger; that grading is only content (stats and price).
- The shop sells every item of the starting rank and the weakest items of the next rank; better items come from rare drops and crafting.
- Jewelry has no rank and no enhancement; future slots get their own upgrade methods.

## Inventory, stash and loot

- A character's inventory is limited by slot count, no weight. Resources of one kind stack in one slot; each piece of gear takes its own slot. **[Yura]** Size: `InventorySlotCount` (config), plus passive skills that add slots.
- The **shared stash** in the hub is unlimited: it grows, so nothing is ever refused for lack of stash room. **[Yura]**
- Loot is picked up automatically. A full inventory still tops up stacks it already has, but stops picking up items that have nowhere to go. **[builder]** Items left on the ground disappear after `GroundItemDespawnTicks` (config). **[Yura]**
- Equipment, inventory and picked-up loot survive death.
- **Planned: loot filter [Yura, 2026-12-07].** Its own system with its own window: a filter of what the characters don't pick up (for example junk, low ranks). **[Yura]** **[builder]** Each group has its own filter. It lists rules by item kind, rarity and rank, plus single items; skipped items stay on the ground and despawn as usual. A filter is saved with its group.
- **Planned: full inventory indicator [Yura, 2026-12-07].** A group whose characters have no room left shows an icon in the UI (group panel). There is no automatic return to the hub. **[Yura]** **[builder]** The icon shows when no living member can pick up a new item that takes a slot.
- The player should see what the characters farmed overnight without inventories choking, yet still check them from time to time; hence unloading from anywhere and the inventory-expanding passive. **[Yura]**

## Moving items **[Yura, 2026-12-02]**

- Anything may go into the stash from anywhere, also from a character fighting in a location (**unloading**). A dead character's items reach the stash only by unloading (see characters, Death).
- An item may go to a character from another owner (the stash, another character, the shop) while that character is in the hub (from a living character wherever it is). Moves inside one character (inventory ↔ equipment) work anywhere while the character is alive.
- **Handing items over in a location [Yura, 2026-12-12].** Out in a location an item may go from one character into another character's **inventory** when both are alive in the same location and stand close: their bodies' edges at most `HandOverDistance` apart (`SimConfig`). Any two characters, also of different groups. **[Yura, 2026-12-12]** The giver's item may be in its inventory or worn: a worn item dropped on the other's bag is taken off into it, as in the hub. Never into another's equipment. Nothing goes from the stash to a character in a location. Refused: too far apart ("The characters are too far apart."); another location, the stash or a giver in the hub ("Items reach a character out in a location only from a character close to it there."); a dead giver or taker as everywhere ("A dead character takes no item orders.", see characters, Death). The distance is checked in the tick the move is applied, so characters that walked apart since the drag are refused. The inventory window lights the other's bag only while the rule allows it now; a drop on a bag that doesn't light is still sent, and the refusal shows on the line above the bottom bar.
- A character equips only from its own inventory. Between different containers an item only ever goes into an inventory: dropped onto another container's item it goes into that inventory's free room (merging with the same stackable item), never swaps; an equipped item dropped onto an inventory item is simply unequipped.
- A move that can't be completed is refused and nothing changes. Stackable items move as many as fit, and the rest stays in its slot; a move between containers where nothing fits is refused with nothing changed, and inside one container a drop onto a full stack of the same item changes nothing. **[Yura, 2026-12-06]**
- **Quick unload:** one button sends all of a character's unlocked inventory slots to the stash, from anywhere. Equipment stays.
- **Locks:** an item in an inventory slot or worn can be locked (the padlock on the item's card; a locked slot shows a lock). Unloading skips locked slots. A locked item can't be sold or dismantled **[builder]**, but can be enhanced **[Yura]**. A lock guards only selling, dismantling and unloading: crafting, learning a skill, turning in a quest and enhancing take ingredients, books, brought items and scrolls from locked stacks and slots, of the stash or of a character's own inventory. **[Yura, 2026-12-12]** The lock moves with its stack inside inventories. **[Yura, 2026-12-12]** It moves with the item into equipment and out of it (equipping, taking off, swapping, handing over, a saved item the loader moves to the stash), and a worn item can be locked and unlocked. A lock and a move of the same item in one tick: the move is applied first, so a lock on a slot the move emptied is refused ("Only a filled slot can be locked or unlocked.").

## Enhancement **[Yura]**

- Only main-slot items above the starting rank with a maximum enhancement level above 0 can be enhanced. Each level adds the item's enhancement modifiers once more.
- One attempt costs one scroll, bought in the shop. A scroll has a rank and a category: weapon scrolls enhance weapons, armor scrolls enhance shields and armor pieces **[builder]**; the scroll's rank must equal the item's rank. The item and the scroll are in one place: both one character's own (its inventory or equipment, so an equipped sword takes a scroll from its bag), anywhere, or both in the stash, only in the hub (**[builder]** the stash belongs to no character, so enhancing there is never refused for where anyone is; only the stash window opens it, and that window is in the hub: Planned, Plan 05 Task 18). An item of one character and a scroll of another, or a stash scroll on a character's item, are refused, in the hub too. **[Yura, 2026-12-11]** It works in a location too, and a dead character enhances nothing (see characters, Death). **[Yura, 2026-12-09]** Enhancing is done from the character's inventory, in its own window that shows the chance and the bonuses, opened by a right click on a scroll (see interface, the enhancement window). **[Yura, 2026-12-09]** **[builder]** A scroll in a locked slot is used too. **[Yura, 2026-12-12]** A normal scroll's failure that destroys a character's item (in its inventory or worn) puts the item's crystals into that character's inventory, stacking as any item added there, in a location too; only what doesn't fit goes to the stash. A stash item's crystals go to the stash.
- The success chance depends only on the current level, the same for both scroll types: the first levels are safe, the last ones are rare. Values: `EnhanceSuccessChancePermille` (config, one entry per current level).
- A **normal** scroll is relatively expensive; on failure the item is destroyed and its crystals go to its character's inventory, what doesn't fit to the stash (a stash item's to the stash) **[Yura, 2026-12-12]**. A **stable** scroll is much more expensive still; on failure the item and its level stay untouched. Prices: see [economy](economy.md#prices-and-selling-yura).
- An enhanced item keeps its level when moved, sold and bought back.

## Dismantling and crystals **[Yura]**

- Crystals are a required, but not the only, crafting ingredient. One crystal is worth `CrystalValue` gold (config).
- Only equipment above the starting rank (the items that can be enhanced) can be dismantled, and only from the stash, at the village's forge (the blacksmith) **[Yura, 2026-12-12]** (**Planned (Plan 05, Task 22)**: no window dismantles yet). It yields its base price / `CrystalValue` crystals, rounded down. An item broken by a normal scroll yields the same, into its character's inventory first and the rest into the stash (see Enhancement) **[Yura, 2026-12-12]**.
- **[builder]** Enhancement levels add no crystals; otherwise safe enhancement followed by dismantling would turn scrolls into cheap crystals.

## Crafting **[Yura]**

- A recipe takes resources (for example iron ore, coal, leather), parts of a specific item and crystals from the stash, and puts the result into the stash. Refining resources into better ones (5 leather → treated leather) is the same mechanism.
- Crafting works only with the stash, so it works anytime. Content: `Assets/_Pit/Content/Recipes/`.
- **No crystal loop [Yura, 2026-12-06]:** a recipe takes at least as many crystals as its result dismantles into (`ResultCount` × the result's `Price` / `CrystalValue`, rounded down per item, for a result that can be dismantled), so crafting and dismantling never make crystals. The content build rejects a recipe that breaks it. **[builder]**

## Planned: alchemy and cooking **[Yura, 2026-12-08]**

- Potions and food are crafted from **ingredients** that enemies drop and that grow on the maps (herbs). **[Yura]** (Idea taken from Stoneshard.)
- **[builder]** Both use the crafting mechanism above: a recipe whose result is a consumable, made from the stash. Ingredients are resources, never trophies (trophies stay sell-only, see economy), so a beast may drop both a trophy and an ingredient (a wolf pelt and wolf meat). A potion heals or gives a short buff, as potions do today. A meal gives a long buff, and meals share one exclusive buff group (see skills, planned exclusive buffs), so a character has one meal at a time; a meal's priority is a field of its effect, and a meal weaker than the one the character has is refused and not used up (autobattle doesn't eat it). Herbs grow in **herb zones**, painted on a map's zones layer like spawn zones: a herb zone is a second kind of zone entry on the location asset, naming its tile, its herb item, `Count` and `RespawnTicks` (the bake checks it like an enemy zone, see world), and each herb lies as ground loot on a random free cell of the zone, rolled by the simulation's seeded random. It is picked up by the same rules as any loot and grows again `RespawnTicks` after it was picked; unlike other ground loot it does not despawn (an exception to `GroundItemDespawnTicks`, above). Recipes may be unlocked by hub building upgrades (see world).

## Second layer (planned)

- Item sets and set bonuses. **[Yura]**
- Gem sockets and other upgrade kinds; recipe unlocks. **[Yura]**
- Special items with their own unique upgrade systems; which ones is not defined. **[Yura]**
- New equipment slots with their own upgrade or synthesis methods.
