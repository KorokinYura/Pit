# Boss locations

Lairs: how a group gets into one, what ends a run, the keys. Which bosses the demo has and how they fight: [demo.md](demo.md#bosses).

## A run

- A boss lives in a **boss location**, a small location of its own, never among a location's ordinary enemies, so it can't attack anyone by surprise. Exceptions: the rat king ([new game](new-game-and-tutorial.md#the-training)) and the siege ([demo](demo.md#the-siege)). **[Yura]**
- It is run once per entry, and an entry uses up one **boss key**. A new key means a new boss, so there is no respawn timer. **[Yura]**
- Every entry creates the group's **own instance**: two groups never share a boss, and the same group entering again gets a new instance. **[Yura]**
- A run ends when every enemy of the lair's spawn zones is dead, the boss among them, and `BossRunLootTicks` (config) have passed for picking up loot, `BossRunWipeTicks` (config) after the group was wiped out, or when the player recalls the group; the soonest holds. Enemies the boss called don't keep it open. What lies on the ground is then gone. The boss never spawns again in the same instance.
- Nobody is wiped out while a raised member is still getting up.
- **Rejoin doesn't work inside:** only a resurrection skill or a scroll raises the dead there. **[Yura]** Nobody can join the group there.
- A boss run is not saved: after a load the group is back in the hub with its members alive, and its key stays spent; one whose send was still waiting at the save keeps its key.

## Keys

- A key is a stackable item tied to one boss location. Keys come from quest rewards, crafting and, rarely, from the enemies of the location the boss belongs to. **[Yura]**
- It is taken from the bags of the group's living members, in the group's order, then from the shared stash, locked or not, so a key that has just dropped opens the lair at once. It has a base price, as every item, but can't be sold, bought, used or made into anything.
- It is spent on entry and never refunded, and the game saves right at the entry, so a reload brings back neither the key nor the boss. **[Yura]**
- The save at the entry is made with the autosave off too. One that fails is told like a failed autosave and not tried again: until the next save that succeeds, a crash gives the key back.
- The pack leader's comes from `timber`, from each `wolves_again` and from 1 in 200 wolves. **[Yura]** In the demo no key is crafted.

## Entering

- **From the village:** in the send window the player picks the location, then the group, then sees the key requirement (how many keys the stash has) with an **auto re-entry** checkbox. **[Yura]** The bags' keys are counted with it. That order comes with the [world map](world-and-locations.md#opening-locations); today the group is picked first, then the location from a list, where a boss location's row shows its keys ([the groups window](interface-bars-and-panels.md#the-groups-window)).
- **By a passage** in a normal location: going through it is an entry like the send window, and without a key the order is refused. **[Yura, 2026-12-09]** The pack leader's den lies deep in the old forest. **[Yura]** Autobattle never goes through one.
- The way back brings the dead too, still dead. When another group has spent the last key before the group arrives at the passage in, it stays where it is and the player is told.
- A run entered through a passage ends back in the passage's location, at its entry point; a run entered from the send window ends in the hub. A wiped-out group comes back to the hub from either with its members alive, as by Recall. **[Yura, 2026-12-09]**
- **Auto re-entry** comes only after the demo. **[Yura]** With it on, when a run ends and the stash still has a key, the group enters a new instance by itself, so collected keys are used up without the player. **[Yura]** It stops when the keys run out, when the group is wiped out (so it doesn't burn every key overnight), or when the player recalls the group.
