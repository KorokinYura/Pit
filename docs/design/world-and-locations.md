# World and locations

## Locations

- Locations are separate places, not an open world. Several locations are "alive" at the same time. **[Yura]**
- Each location exists in a single instance: two groups in the same location see the same world and the same enemies. **[builder]**
- Every location is simulated by the same rules whether or not the player watches it; only the watched one is drawn. The result of combat never depends on which group is watched. **[Yura]**
- Each location has a fixed difficulty. A harder location gives better drops and more experience. There are no difficulty tiers inside a location and no enemy scaling to the player; endless progress comes from the depth of item upgrades and from new locations over time. **[Yura]**
- Movement is free, not cell-based: characters and enemies move continuously, bump into each other and walk around obstacles. **[Yura, 2026-12-01]** One unit of distance is one map tile; walls are whole tiles.
- Attack, aggro and pickup ranges are measured edge to edge between bodies, and ignore walls (a melee hit lands across a one-tile wall). **[builder]**

Content: `Assets/_Pit/Content/Locations/` (size, blocked cells, spawn points, entry point; `IsHub` marks the hub). Shipped: `hub`, `field`, `cellar`. Maps are filled by hand in the location asset for now; painting them with an isometric Tilemap comes with the presentation plan.

## Enemies and spawning

- Enemies stand at spawn points and respawn endlessly on the point's timer after they die, so endless farming is possible. **[builder]**
- A kill gives experience, gold, resources and items. **[Yura]** Every enemy type has its own loot table, so one enemy's drops are tuned without touching another's. **[Yura, 2026-12-03]**
- Only strong enemies have debuffs. **[Yura]**
- Planned: only humanoid enemies drop gold (see economy). **[Yura, 2026-12-05]**

Content: `Assets/_Pit/Content/Enemies/` (stats, body radius, skills, experience, gold range, loot table, aggro range), `LootTables/`.

### Planned: spawn spread, packs and patrols **[Yura, 2026-12-05]**

- An enemy spawns at a random spot within a small radius around its spawn point (`SpawnRadius` on the point), not exactly on it. **[builder]** The simulation's seeded random picks the spot, so a run stays reproducible; a blocked or unreachable spot is rolled again, falling back to the point itself.
- One spawn point may hold a **pack** of several enemies, for example one stronger enemy and a few weak ones (a list of enemy types and counts on the point). **[builder]** The pack respawns together on the point's timer once all its members are dead.
- An enemy without a target patrols near its spawn point: from time to time (a random interval between `PatrolIntervalMin` and `PatrolIntervalMax` of its enemy type) it walks to a random reachable spot within `PatrolRadius` of the point. **[builder]** Pack members patrol each on their own; patrolling stops as soon as the enemy has a target, and starts again once it is back at its point.
- How enemies pick fights (aggressive, passive, social): see combat.

## Groups in locations

- A group is sent from the hub into a location and arrives instantly at the location's entry point, in formation, with full health. **[builder]**
- A group farms until the player recalls it or its last living member dies. Recalling is instant and works from anywhere. Fallen members come back with Rejoin, at the entry point like a sent group (see characters). **[builder; death and Rejoin: Yura, 2026-12-05]**
- Different groups can be in different locations at the same time, and several groups may share one location. **[Yura]**

## The hub

- The hub is a separate isometric location without combat. **[Yura]** It has the shared stash, the shop, the quest board, the tavern (hiring) and crafting from stash resources. **[Yura]**
- The player clicks buildings and NPCs to interact with them (take quests, craft, hire). A click opens the building's or NPC's window right away; no character has to walk there. **[Yura]**
- Characters that are not in a location are "in the hub": in the pool, in a group that waits there, or fallen (dead, waiting for its group to rejoin or return; see characters).
