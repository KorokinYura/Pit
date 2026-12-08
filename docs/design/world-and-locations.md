# World and locations

## Locations

- Locations are separate places, not an open world. Several locations are "alive" at the same time. **[Yura]**
- Each location exists in a single instance: two groups in the same location see the same world and the same enemies. **[builder]** Planned exception: boss locations, where every entry makes the group its own instance (see below). **[Yura, 2026-12-07]**
- Every location is simulated by the same rules whether or not the player watches it; only the watched one is drawn. The result of combat never depends on which group is watched. **[Yura]**
- A location's difficulty is set by the enemies of its spawn zones: one location may hold easy and hard zones (rats by the entry, wolves farther), and a harder zone gives better drops and more experience through its enemy types. There is no difficulty number of a location or a zone and no enemy scaling to the player; endless progress comes from the depth of item upgrades and from new locations over time. **[Yura; by zone: Yura, 2026-12-07 and 2026-12-08]**
- Movement is free, not cell-based: characters and enemies move continuously, bump into each other and walk around obstacles. **[Yura, 2026-12-01]** One unit of distance is one map tile; walls are whole tiles.
- One path search looks at no more than `MaxSearchNodes` (config) map cells. A farther goal is reached in legs: the unit walks to the searched cell nearest the goal, then searches again from there. **[builder]** On very large maps, a unit can stop in front of an obstacle when the way around it is longer than that budget (a search that gets no nearer the goal than where the unit stands). A player's move order then ends as if there were no path: it is cancelled. Autobattle keeps the target, since its reach check is only whether the unit and the target are connected on the map: the character stands at the obstacle and tries again every `RepathIntervalTicks` (config), until the target dies or moves away. (Pending Yura.) A goal that is not connected to the unit's cell at all (walled off) ends the search at once, with no path and no budget spent.
- Attack, aggro and pickup ranges are measured edge to edge between bodies, and ignore walls (a melee hit lands across a one-tile wall). **[builder]**

- Maps are painted: each location has a map prefab (`Content/Locations/Maps/`), an isometric Tilemap with a ground layer, a wall layer, a decor layer and a zones layer. A cell is walkable when it has a ground tile and no wall tile; the map's size is set by its ground tiles. The map is the only source of a location's walkable cells. **[Yura, 2026-12-07]**
- Spawn zones are painted on the zones layer: each zone of a location has its own zone tile (numbered, from the `Zones` palette), and the location asset lists its zones, each naming its tile, its enemy type, `Count` and `RespawnTicks`. A zone is every walkable cell painted with its tile: a zone tile under a wall is ignored, not an error, so a zone can be painted over a grove in one stroke. The zones layer shows while the map is painted and is never drawn in play. **[builder]**
- The decor layer (bushes, grass tufts, small details) is only drawn and never blocks, so units walk through it. Anything that blocks (walls, trees, rocks, fences) is painted on the wall layer and takes a whole cell; a prop larger than a cell is split into one blocking tile per cell. **[Yura, 2026-12-07]** No see-through props for now: a nearer prop hides a unit behind it. **[Yura, 2026-12-07]** Out of scope for now (not decided): obstacles smaller than a cell, thin fences between two cells.
- The entry point and every cell of every spawn zone are walkable; content that breaks this fails the bake. **[builder]** The shipped field's entry has a cell of a rat zone within `DefaultSearchRadius` (see combat, autobattle), so a group sent there finds a rat without walking off on its own (a test checks it).
- Grass lies under every tree and fence. **[Yura, 2026-12-07]** Each map tile belongs to one layer: floor tiles (grass, road, stone floor) to the ground layer, blockers (wall, tree, fence) to the wall layer, decor (bush) to the decor layer, zone tiles to the zones layer; every wall, decor and zone tile stands on a ground tile, and a tile painted on another layer's tilemap fails the bake. **[builder]**
- A painted map fails the bake, naming its location, when the location has no map, one of its layers is unset, it has no ground tiles, a tile sits at a negative cell, a tile is not a map tile or is painted on another layer than its own (naming the cell, the tile and the layer), a wall, decor or zone tile has no ground under it, or the entry is not on a walkable cell. Its zones fail the bake, naming the location (and the cell and the tile where there is one), when a zone entry has no tile or no enemy, two entries name the same tile, a zone tile is painted that no entry names, or a zone has no walkable cell. **[builder]**

Content: `Assets/_Pit/Content/Locations/` (the map prefab in `Map`, the spawn zones in `SpawnZones`, entry point; `IsHub` marks the hub). Shipped: `hub`, `field`, `cellar`. The field's rats are one zone painted on the cells of its former spawn points, a cell per rat; the cellar's rat king is a one-cell zone.

## Enemies and spawning

- Enemies live in **spawn zones**: areas of a location's map, each holding `Count` enemies of one type at once (content, per zone, with its enemy type and `RespawnTicks`). **[Yura, 2026-12-07]** **[builder]** Each enemy of a zone has its own slot. A free slot spawns its enemy at the center of a random cell of the zone (the simulation's seeded random), and that cell's center is the enemy's **home**. The roll is uniform over the zone's **free** cells, those no living enemy of the zone has as its home; only when no cell is free does it roll over all the zone's cells. A roll with a single candidate (the last free cell, or a one-cell zone) draws nothing. When the enemy dies, its slot waits the zone's `RespawnTicks` and rolls its cell again, so enemies respawn endlessly and endless farming is possible. On a location's first tick every slot spawns, so a zone with at least as many cells as enemies starts with every enemy on its own cell. A single boss is a one-cell zone of one enemy.
- **[builder]** A zone with more enemies than cells is allowed, but its extra enemies share home cells: physics pushes them apart, and since each wants to stand on its home's center they keep nudging each other (and walking back) while idle. Content should give a zone at least as many cells as enemies.
- **[builder]** Spawning is deterministic: zones in content order, a zone's slots side by side, the candidate cells in the zone's baked cell order (sorted by y, then x, without repeats).
- **[builder]** A zone fails the bake, naming its location and its index, when it has no cells, a cell is not walkable ground inside the map, its `Count` is below 1 or above `MaxZoneEnemies` (`ContentBlobBuilder`; a code limit against content typos, not a balance value), its `RespawnTicks` is below 1, its enemy is unknown, or it is in the hub.
- A kill gives experience, gold, resources and items. **[Yura]** Every enemy type has its own loot table, so one enemy's drops are tuned without touching another's. **[Yura, 2026-12-03]**
- Only strong enemies have debuffs. **[Yura]**
- Planned: only humanoid enemies drop gold (see economy). **[Yura, 2026-12-05]**

Content: `Assets/_Pit/Content/Enemies/` (stats, body radius, skills, experience, gold range, loot table, aggro range), `LootTables/`. Shipped: `rat` (the field) and the boss `rat_king` (the cellar), and `wolf` and `bandit` for the zones of the big field, each with its own basic attack and loot table. **[builder]** From rat to wolf to bandit, hit points (`MaxHp`), `Attack`, experience (`XpReward`) and the gold range (`GoldMin` and `GoldMax`) strictly rise (a test checks the order, not the numbers); item drops are not ordered. The wolf drops its pelt (`wolf_pelt`, a sellable resource) and now and then a starting-rank item, the bandit health potions and now and then starting-rank or next-rank equipment. Until gold comes only from humanoids, the wolf drops gold too. Each enemy's `BodyRadius` stays under half a cell, so two enemies of a zone on neighboring cells don't touch (see Enemies and spawning).

### Planned: spawn spread, packs and patrols **[Yura, 2026-12-05]**

- An enemy spawns at a random spot within a small radius of its rolled cell's center (`SpawnRadius` on the zone), not exactly on it. **[builder]** The simulation's seeded random picks the spot, so a run stays reproducible; a blocked or unreachable spot is rolled again, falling back to the cell's center. The enemy's home stays the rolled cell's center.
- One zone may hold a **pack** of several enemies of different types, for example one stronger enemy and a few weak ones (a list of enemy types and counts on the zone). **[builder]** The pack respawns together on the zone's timer once all its members are dead.
- An enemy without a target patrols near its home: from time to time (a random interval between `PatrolIntervalMin` and `PatrolIntervalMax` of its enemy type) it walks to a random reachable spot within `PatrolRadius` of its home. **[builder]** Pack members patrol each on their own; patrolling stops as soon as the enemy has a target, and starts again once it is back home.
- How enemies pick fights (aggressive, passive, social): see combat.

### Large maps with spawn zones **[Yura, 2026-12-07]**

- A combat location's map can be large (Yura named about 200×200 cells; the size lives in the map, not in a rule), and holds several **spawn zones** with different enemies. **[Yura]** **[builder]** This pulls forward the zone part of the final version's spots (below). A zone is an area of the map, for example a clearing with rats by the entry and wolves past a crossroads, far enough apart that a character on autobattle does not wander over to the next zone by itself; zones differ in size and in how many enemies they hold. **[Yura, 2026-12-08]** Zones differ in difficulty through the enemies they hold (in the field: rats by the entry, wolves farther, bandits farthest), with no difficulty number of their own and no scaling to the player. **[builder]** Spawning in zones is the rule above (Enemies and spawning); zones replace spawn points and are painted on the map's zones layer (Locations). Planned in the same plan: the shipped field is repainted at 200×200.

## Groups in locations

- A group is sent from the hub into a location and arrives instantly at the location's entry point, in formation, with full health. **[builder]**
- A group farms until the player recalls it or its last living member dies. Recalling is instant and works from anywhere. Fallen members come back with Rejoin, at the entry point like a sent group (see characters). **[builder; death and Rejoin: Yura, 2026-12-05]**
- Different groups can be in different locations at the same time, and several groups may share one location. **[Yura]**
- Planned: a fallen character no longer goes back to the hub; its body stays in the location until Rejoin (see characters, Death). **[Yura, 2026-12-07]**

## The hub

- The hub is a separate isometric location without combat. **[Yura]** It has the shared stash, the shop, the quest board, the tavern (hiring) and crafting from stash resources. **[Yura]**
- The player clicks buildings and NPCs to interact with them (take quests, craft, hire). A click opens the building's or NPC's window right away; no character has to walk there. **[Yura]**
- Characters that are not in a location are "in the hub": in the pool, in a group that waits there, or fallen (dead, waiting for its group to rejoin or return; see characters).
- Planned: hub buildings can be upgraded (see below). **[Yura, 2026-12-07]**

## Planned: the world of the final version **[Yura, 2026-12-07]**

Ideas for the final version of the game. None of this is built; the order is in `docs/plans/roadmap.md`.

### Large locations, spots and NPCs

- Combat locations become large, with several **spots**: areas of spawn zones whose enemies differ in difficulty. Difficulty is set per spot, not per location. **[Yura]** **[builder]** A spot is content of the location asset: a group of its spawn zones and a name for the map and the group report. Its difficulty, drops and experience come from the enemy types its zones spawn (each with its own loot table); the "no scaling to the player" rule stays. Large maps with spawn zones (above) built the zone part of this.
- Locations may have **friendly NPCs**, for example in a small allied camp. **[Yura]** To talk to an NPC in a location, a character walks up to it: a click on the NPC walks the selected character there, and the NPC's window opens when it arrives (within an interaction range). **[Yura]** **[builder]** Only a character of the watched group under manual control can be sent; the NPC's window gives quests and dialog (see quests). Enemies never attack NPCs, and NPCs never fight. This differs from the hub on purpose: in the hub a click opens a window right away.
- **Rare spawns:** instead of its usual enemy (or pack), a spawn zone may with a small chance (`RareSpawnChance` on the zone, content) spawn a rare **elite** enemy with better loot (its own enemy type, so it has its own loot table). **[Yura]** **[builder]** The chance is rolled at each respawn by the simulation's seeded random.

### Opening locations

- Only a few locations are open at the start of a new game. **[Yura]**
- A location opens through a quest reward, or when a character finds a **passage** to it in an already open location. **[Yura]** **[builder]** A passage is a point in a location (content: position and target location). A character of any group that comes within its range opens the target for good. The player sends a group through an open passage with an order to the watched group: the whole group moves together to the target location's entry point, dead members' bodies too (they stay dead), so a group is never split between locations. Opened locations and found passages are saved.
- Sending a group from the hub works for every open location; the tutorial's **teleport** is taken to be this. **[builder]**
- **World map:** a window with the open locations and the found passages between them; the player sends a group from it. **[Yura]** **[builder]** Locations not yet open are hidden, or shown as unknown when a found passage leads to them.

### Boss locations

- A **boss location** is run once per entry: entering it uses up one **boss key** (Yura's word: a pass). **[Yura]** Keys come from quest rewards, crafting and enemy drops. **[Yura]** **[builder]** A key is a stackable item kind tied to one boss location; it is taken from the shared stash.
- Every entry creates the group's **own instance** of the boss location: two groups never share a boss, and the same group entering again gets a new instance. **[Yura]**
- **Entering:** in the send window the player picks the location, then the group, then sees the key requirement (how many keys the stash has) with an **auto re-entry** checkbox. **[Yura]** With auto re-entry on, when a run ends and the stash still has a key, the group enters a new instance by itself, so collected keys are used up without the player. **[Yura]** **[builder]** Auto re-entry stops when the keys run out, when the group is wiped out (so a group that can't beat the boss doesn't burn every key overnight), or when the player recalls the group.
- **[builder]** A run ends when the boss is dead and `BossRunLootTicks` (config) have passed for picking up loot, when the group is wiped out, or when the player recalls the group; the instance is then removed. A key is spent on entry and never refunded. Rejoin works inside the instance like in any location. The boss is not spawned again in the same instance.
- **[builder]** A boss location may also be reached through a passage in a normal location. Going through such a passage is an entry like the send window: it needs a key from the stash and makes the group's instance (with no key the order is refused). A run entered through a passage ends back in the passage's location, at its entry point; a run entered from the send window ends in the hub. A wiped-out group goes back to the hub as usual.
- **[builder]** A boss run is not saved: after a load, a group that was in a boss instance is back in the hub, and its key stays spent.

### Freezing empty locations

- A combat location with no group in it is frozen: it is not simulated (its enemies, timers and ground loot wait where they are) until a group enters it again. **[Yura]** **[builder]** This keeps the tick cost tied to the locations being farmed, not to the size of the world (the stress tests, `StressTests.ManyLocations_500Units_TickUnderCeiling`, already show how the cost grows with units). It does not break "combat never depends on which group is watched": a location is frozen only when no group at all is there, watched or not. Ground loot despawn timers and spawn timers pause with it.

### Hub building upgrades

- Hub buildings are upgraded with resources, one level at a time; each level gives a bonus, for example the tavern raises the active character limit and the crafting building unlocks recipes. **[Yura]** **[builder]** A level may cost gold too. Levels, costs and bonuses are content of each building; building levels are saved.
