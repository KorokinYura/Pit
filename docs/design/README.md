# Pit: game design

The living design of Pit, split by system. It says what the game's rules **are now** and what Yura has already decided for later. It is not a plan: how and when things get built is in `docs/plans/` (the order of the plans is in `docs/plans/roadmap.md`); how code is written is in `docs/architecture/dots-guidelines.md`.

**How to keep it alive (rule in `CLAUDE.md`):** a pull request that changes a game rule updates the matching file here in the same PR. A decision Yura makes in a discussion goes here, not only into a plan, since plans are not reread once they are done.

**Numbers are not copied here.** Balance values live in content assets (`Assets/_Pit/Content/`) and in the simulation config (`SimConfigAuthoring` on the config object in `Assets/_Pit/Scenes/SubScenes/Simulation.unity`). This document names the field or the asset instead, so it never goes stale when a value is tuned.

**Who decided:** **[Yura]** — Yura said or chose it (with the date when known). **[builder]** — the builder decided and Yura can change it. Untagged rules were proposed in the design discussion and accepted. **Planned** marks a decided rule that is not built yet.

Moved here from the project's shared folder (`docs/specs/2026-11-30-iso-rpg-design.md`) on 2026-12-03 and brought up to date with every decision recorded in Plans 01 and 02.

## Systems

| File | What it covers |
|---|---|
| [world-and-locations.md](world-and-locations.md) | The hub, combat locations, painted maps and spawn zones, spawning in spawn zones, large maps, groups in locations, travel; planned spawn spread, packs, patrols, large locations with spots, NPCs, rare spawns, opening locations, passages, the world map, boss locations and keys, settlements and reputation, generated dungeons, freezing empty locations, hub building upgrades |
| [characters-and-progression.md](characters-and-progression.md) | Roster, hiring, classes, stats, levels and experience, groups, death (the dead stay in their group's location, their bodies lying there until Rejoin or Recall, a wiped group too), control modes, member order and the group's leader (also after Rejoin), each character's appearance (body, hair, beard, skin tone); planned backgrounds |
| [combat.md](combat.md) | Damage, critical hits, hit timing (swings), heals, buffs and debuffs, enemies, autobattle with each character's search distance, the group's leader and the target modes (defend, focus, spread), damage spread; planned enemy temperament and leash, control effects and more damage over time, block, parry and counter, life steal, damage types, tiers, bows |
| [skills.md](skills.md) | Active and passive skills, learning, skill books, the skill bar; planned mana, toggles, exclusive buffs, ice spikes, charge, weapon skills, skill upgrades |
| [items-and-enhancement.md](items-and-enhancement.md) | Item model, equipment slots and hands, ranks, inventory, stash, loot, enhancement, dismantling, crafting, the cloak slot and the hood; planned boss keys, loot filter, full inventory indicator, alchemy and cooking |
| [economy.md](economy.md) | Gold, hiring cost, the shop, prices, selling, buyback, crystals; planned gold only from humanoids, trophies, settlement traders |
| [quests.md](quests.md) | Objectives, chains, rewards, claiming; planned NPC quest givers and dialog, location, key and reputation rewards |
| [interface-and-graphics.md](interface-and-graphics.md) | Camera, controls, damage and heal numbers, settings, windows, character graphics in the new look (one drawn side, bare body with hair and beard layers, cloak, the redrawn enemies, bodies lying until Rejoin or Recall), map graphics (ground blends, see-through props); planned weather and night, path display, world map, NPC windows |
| [new-game-and-tutorial.md](new-game-and-tutorial.md) | Planned: the start of a new game and the tutorial chain |
| [tracking.md](tracking.md) | Planned: the group report and the bestiary |

## 1. Concept

A 2D isometric party RPG for Windows. The player controls not one hero but a roster of hired characters. Characters are split freely into groups (one big group, several small ones, solo characters, any combination) and sent to different locations at the same time. **[Yura]**

The game is effectively endless, measured and unhurried. The core feeling is steady, gradual progress. It is a game about growing your own squad, not about finishing a story. Combat matters first of all as a source of progress: experience, gold, resources, items. **[Yura]**

Core loop: take a quest in the hub → send a group to a location → the group fights (manually or on autobattle) → loot and experience → back in the hub: turn in quests, put the loot into the shared stash, buy, enhance and craft gear → send groups to harder locations.

Pit is Yura's personal game, made for Yura alone; there is no deadline or market. The design grows gradually: rules are expected to change after they are built and played. **[Yura, 2026-12-03]**

## 2. Goals, non-goals, anti-goals

**Goals**
- Both playstyles are viable: one or a few characters with every resource poured into them, or a big evenly geared roster. **[Yura]**
- Several groups really act at the same time in different locations.
- Progress is felt constantly, in small steps.
- Gear is visible on the character.

**Non-goals**
- An open world. **[Yura]**
- Progress while the game is closed (offline progress): when the game is closed, nothing happens. **[Yura]**
- Multiplayer, a story campaign.

**Anti-goals (a failure even if everything "works")**
- A fast, fussy pace.
- More characters always being better, so playing with one hero is a guaranteed loss.
- Combat results depending on which group the camera watches.

## 3. Constraints

- Platform: Windows (x64). Engine: Unity. **[Yura]**
- Fully 2D sprite graphics; a character is assembled from body sprites with the sprites of equipped items layered on top. **[Yura]**
- Code foundation: Unity DOTS (Entities, Burst, Collections, Mathematics, Transforms, Physics); anything DOTS provides is taken from DOTS. **[Yura, 2026-12-01]** Logic is separate from visuals: every location is simulated by the same rules on a fixed tick, only the watched one is rendered. Rules for code: `CLAUDE.md` and `docs/architecture/dots-guidelines.md`.
- Code and documents are in English only. **[Yura, 2026-12-01]**
- Code is written mostly by AI, so as much logic as possible is covered by automated tests. **[Yura]**
- No hardcoded balance: every number or list a designer may want to change lives in content assets or the config. Code holds only rules (formulas, the hand rules, the equipment slot layout). **[Yura]**

## 4. First version (agreed 2026-11-30)

- The hub as an isometric location with clickable buildings: stash, tavern with hiring and a simple character editor, quest board, one shop.
- 2 classes, 2 combat locations of different difficulty, 3–4 active characters.
- Inventory with slots and stacks, automatic loot pickup, items disappearing from the ground.
- Buffs and debuffs: each class has at least one buff skill, at least one strong enemy has a debuff, the shop sells at least one buff consumable. **[builder]**
- Manual control, autobattle, the skill bar with looping.
- Drag & drop inventory, the equipment slots (see items), enhancement, crafting.
- Placeholder sprites.

**Second layer:** item sets, gem sockets and other upgrades, special items with their own progression, more equipment slots.

**Final version (Yura, 2026-12-07, planned):** large locations with spots of different difficulty, friendly NPCs and rare elite spawns; few locations open at the start, more opened by quests and found passages; one-run boss locations entered with boss keys, with auto re-entry; empty locations frozen; a new game that starts in an allied camp with a tutorial chain; a resurrection skill for some classes that raises a dead ally where its body lies; the mage's ice spikes and the warrior's charge; path display; a group report, a bestiary, a loot filter and a full inventory indicator; hub building upgrades; a world map. Details are in the system files, the order in `docs/plans/roadmap.md`.

**Wider game (Yura, 2026-12-08, planned):** ideas to make the game wider, most taken from Stoneshard: weapon skills (each weapon type its own skills), control effects (stun, knockback) and more damage over time (bleeding, poison, burning), block, parry and counter, backgrounds for new characters, alchemy and cooking from ingredients, settlements with reputation; and Yura's own: generated dungeons next to the painted locations, weather and night, only as the look. Yura picked these from a wider list; the rest is not taken for now: durability with repair, arrows as ammunition and enemy morale (fleeing) were left out by Yura, and hunger, thirst, sleep, sanity, intoxication, stealth, traps, random item stats and permanent death were judged a poor fit by the builder (they need care for characters nobody watches, or clash with decided rules).

**State on 2026-12-09:** the simulation of everything above except the hub's visuals and the UI is built and tested (Plans 01 and 02): one class (warrior) and three locations (hub, field, cellar) ship as content. The playable slice (Plan 03) is done: drawing, input, selection, the debug panel and Rejoin (M1, M2), the stress tests and the headless balance report (M3). Plan 04 (presentation) has its first milestone: attacks and skills swing and land at their impact (hit timing, cast speed), damage and heal numbers show over the units, and the debug panel switches them off. Its second milestone paints maps: each location's map is a painted Tilemap prefab (ground, walls, decor) that is both the nav grid and what is drawn, painted with a placeholder tile palette. Its third milestone draws the characters: every unit is an animated sprite (idle, walk, an attack whose hit frame meets the damage number, a death and a fading corpse), and a character's weapon, shield, helmet, armor, gloves and boots are drawn on it from its equipment, with placeholder looks for every shipped class, enemy and main-slot item. Plan 04 is done (its whole-`main` review skipped, Yura 2026-12-08). The large maps and spawn zones plan has its first milestone: every hit's damage varies by `DamageSpreadPercent`; each character has its own autobattle search distance; each group has a leader (its first living member) and a target mode (defend, the default, focus or spread) that decides whom its members attack and whether idle members walk back to the leader; a click picks a unit by its drawn body; and pathfinding reuses its memory and stops at `MaxSearchNodes`, walking a partial path toward far goals. Its second milestone builds the big field: spawn zones are painted on each map's `Zones` tilemap and the location asset says which enemy each zone holds, how many and how fast they respawn; wolves and bandits join the rats; the field is about 200×200 cells with rat zones near the entry, wolves deeper and a bandit camp farthest, drawn with more placeholder tiles and a brush that mixes the grass shades. The field art pass redraws the field in the reference style Yura chose: roads, dirt and the darker and drier grass blend softly into the grass, the ground has varied detail and fences have broken variants, and a nearer tree or wall drawn over a living unit turns see-through. The fixes after the 2026-12-08 review changed three things: autobattle drops an enemy it cannot reach for `UnreachableRetryTicks`, path searches break ties toward the goal, and long walks search again at the middle of each leg and when the unit is stuck. The death and new look plan has its first milestone: a character that dies stays dead in its group's location, its body lying where it died, drawn with its gear and not fading, until Rejoin or Recall; a wiped-out group lies there too, its location still watched and simulated, until Recall (or a Rejoin, the first one back leading). The dead are not in the hub, take no hub actions and no item orders (only Unload moves their items); a member back from Rejoin walks from the entry to its group while the next living member leads; after a load the dead lie at the entry in the group's formation, a wiped group included. Enemies' corpses still fade. Its second milestone gives characters the new look: every unit has one drawn side, facing right or mirrored to the left (characters and the bandit from the front, the beasts side-on, Yura 2026-12-09); each character has its own appearance (a male or female bare body, a hairstyle, a beard on a male body or none, a skin tone), rolled at hire, saved, and changed from the debug panel; both bodies share one rig, so every piece of gear and every hairstyle is drawn once, a helmet or hood hides the hair and the beard stays; a twelfth equipment slot holds a cloak drawn behind the body with a part over the armor, and the general store sells a cloth cloak and a cloth hood; characters and their gear are drawn in the new art. Its third milestone redraws the enemies: the rat, the rat king, the wolf and the bandit (one fixed look on the male body with its own hood, beard, outfit and club) are drawn in the new art; only the `FallbackLook` keeps a placeholder sheet. The new look is measured: a screen crowded with fully geared characters and bandits stays within the rendered frame ceilings, and the new look's rules are merged into the current character graphics rules.

## 5. Saving

- The whole player state is saved to a JSON file: characters, groups, equipment, inventories, the stash, item upgrades, wallet, quest log, buyback list, active character limit. **[Yura]**
- Skill cooldowns are saved too: a skill cooling down at the save waits out the rest after a load. **[Yura, 2026-12-06]** A swing in progress is not: its cooldown stays spent and its hit is lost (see combat, hit timing). **[builder]**
- The game loads its save right after start; commands given before that (a click in the first moment) wait for the load and are carried out right after it. **[builder]**
- The game saves on exit; saving in the hub and on pause comes with the UI. Every save keeps the one it replaces as a backup.
- A save that can't be loaded (broken or from a newer version) is never overwritten: it is moved aside as `save.json.broken`, its backup is loaded instead (or a new game starts), and the game then saves as usual. **[Yura, 2026-12-03]** A save the load had to repair is copied before it is overwritten. **[builder]** Telling the player in the UI is planned (UI plan); until then it is logged.
- Loading restores the player state only. Living members of a group that was out in a location are put back at that location's entry point at full health (planned exceptions: boss runs and generated dungeons go back to the hub, see world); effects, enemies, ground loot and positions are not saved and start fresh. **[builder]** Dead members stay dead: each lies at the entry point, in the same formation as the living, with the time it has waited for Rejoin kept (see characters, Death). **[builder]** A group saved with every member dead loads in its location too, its bodies at the entry, since a wiped group lies there until Recall. **[builder]** A group saved while going into the hub (or into a location that no longer exists) loads in the hub with its members alive, even those saved as fallen; the load logs this as a repair, one warning for the group. **[builder]**
- Settings (the damage and heal number switches, see interface) are a separate file, `settings.json`, next to the save and never inside it: a new game or a broken save leaves them as they are, and a missing or unreadable settings file means the defaults. **[builder]**
- Planned with the final version: opened locations and found passages, hub building levels, the bestiary and each group's loot filter and auto re-entry are saved too; the path display setting is saved with the settings, apart from the game save. **[builder]** Planned with the wider game (2026-12-08): each character's background and the reputation with each settlement are saved too, and the weather switch with the settings; the weather and the time of day are not saved. **[builder]**
- Saved state that names content that no longer exists (a removed class or item) is skipped with a warning; everything else loads. Shipped content is therefore never renamed. **[builder]**

## 6. Open questions

Only the questions that are asked and not yet answered. Undecided things are not described anywhere else in this document.

- Weapon skills: can every class learn every weapon type's skills, or does each class have its own list of weapon types? Decided when new classes are added. **[Yura, 2026-12-08]** (See skills.)
- Do crafting, learning a skill and turning in a quest take ingredients, books and brought items from **locked** stash stacks? Today they do; a lock guards only selling, dismantling and unloading. **[builder]**, waiting for Yura.
- Bows: the arrow's speed, whether it follows its target, what a miss means (the target died, left the location or moved away), and what is checked again when the arrow hits. (See combat.)
- Monster tiers: does a tier raise an enemy's damage a little, or not at all? The grade steps of damage-type vulnerabilities and resistances. (See combat.)
