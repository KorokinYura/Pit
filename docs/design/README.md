# Pit: game design

The living design of Pit, split by system. It says what the game's rules **are now** and what Yura has already decided for later. It is not a plan: how and when things get built is in `docs/plans/` (the order of the plans is in `docs/plans/roadmap.md`); how code is written is in `docs/architecture/dots-guidelines.md`.

**How to keep it alive (rule in `CLAUDE.md`):** a pull request that changes a game rule updates the matching file here in the same PR. A decision Yura makes in a discussion goes here, not only into a plan, since plans are not reread once they are done.

**Numbers are not copied here.** Balance values live in content assets (`Assets/_Pit/Content/`) and in the simulation config (`SimConfigAuthoring` on the config object in `Assets/_Pit/Scenes/SubScenes/Simulation.unity`). This document names the field or the asset instead, so it never goes stale when a value is tuned.

**Who decided:** **[Yura]** — Yura decided it, and only Yura changes it. After a bullet's bold lead it covers the whole bullet, after a sentence only that sentence. **No mark** — an agent decided it, and an agent may change it. The files not shortened yet still carry **[builder]**, which means the same as no mark. **Planned** marks a decided rule that is not built yet.

Moved here from the project's shared folder (`docs/specs/2026-11-30-iso-rpg-design.md`) on 2026-12-03 and brought up to date with every decision recorded in Plans 01 and 02.

## Systems

| File | What it covers |
|---|---|
| [world-and-locations.md](world-and-locations.md) | The hub (the village with its buildings and walkers), combat locations, painted maps and spawn zones, spawning in spawn zones, large maps, meadows and wheat, water (ponds, the stream with its bridge and fords, the jetty, splashes in the shallows), groups in locations, travel, map edges (the forest past the field and the village, the cellar's walls, how far the free camera goes); planned spawn spread, packs, patrols, large locations with spots, NPCs, rare spawns, opening locations, passages, the world map, boss locations and keys, settlements and reputation, generated dungeons, freezing empty locations, hub building upgrades, the shore and the mountains as map edges |
| [characters-and-progression.md](characters-and-progression.md) | Roster, hiring, classes, stats, levels and experience, groups, death (the dead stay in their group's location, their bodies lying there until Rejoin, Recall or a resurrection, a wiped group too), control modes, member order and the group's leader (also after Rejoin), each character's appearance (body, hair, beard, skin tone); planned backgrounds |
| [classes.md](classes.md) | The eight classes, their weapons, armor and skills, and the rules they share: the archer and the arcane archer, built; planned the full sets of the other six |
| [combat.md](combat.md) | Damage (a physical and a magic part, against physical and magic defense), magic attack and magic defense, critical hits, hit timing (swings), heals, buffs and debuffs, enemies, autobattle with each character's search distance and basic attack setting, using a skill from this side of water or a fence, going round something after a target (enemies too in both), the group's leader and the target modes (defend, focus, spread), damage spread, bows and ranged attacks, hits on an area (around, a cone, a burst), several hits in one use, skills used by hand at a place or on a picked unit, taunt, stun, knockback and the resistance; bleeding; planned enemy temperament and leash, burning, block, parry and counter, life steal, damage types, tiers |
| [skills.md](skills.md) | Active and passive skills, learning, skill books, the skill bar, skills tied to weapon and armor types, skill levels, exclusive buffs, mana, toggles, skill upgrades (passives that add hits or area to one skill, may rename it and give a small bonus to stats), the area and several-hit skills, the elemental mage's skills with the force wave, taunt, the healer's skills and the resurrection scroll, the warrior's charge; planned ice spikes, weapon skill sets |
| [items-and-enhancement.md](items-and-enhancement.md) | Item model, equipment slots and hands, weapon and armor types, armor sets with their partial and full bonuses, ranks, inventory, stash, loot, enhancement, dismantling, crafting, the cloak slot and the hood; planned boss keys, loot filter, full inventory indicator, alchemy and cooking |
| [economy.md](economy.md) | Gold, hiring cost, the shop, prices, selling, buyback, crystals, trophies; planned gold only from humanoids, settlement traders |
| [quests.md](quests.md) | Objectives, chains, rewards, claiming; planned NPC quest givers and dialog, location, key and reputation rewards |
| [interface-and-graphics.md](interface-and-graphics.md) | Camera, the fade between two places, controls (with aiming skills by the mouse, at a place, an enemy, an ally or a body), the pixel-art look, the two kinds of windows and the global windows, the hub's windows, hit reactions (flash and recoil) and effects (trails, blood, dust, a heal's light, the areas of skills), health bars and loot on the field and Alt, damage and heal numbers, the crit's shake, the wind in the plants, settings; the tall grass and the wheat that give way under feet; the water (ponds, a stream with a bridge and fords, a jetty, splashes in the shallows); planned weather and night, world map, NPC windows. Its index names the interface files below |
| [interface-bars-and-panels.md](interface-bars-and-panels.md) | The bottom bar, the top bar, the group panel, the groups window |
| [interface-character-windows.md](interface-character-windows.md) | The inventory, skills, stats and enhancement windows |
| [interface-village-windows.md](interface-village-windows.md) | The stash, shop, quests, forge and tavern windows (the character editor: Hire and Appearance) |
| [interface-settings-and-debug.md](interface-settings-and-debug.md) | The settings window (top bar gear or `Esc`), the statistics in the corner, the save message, the path line (Off, Selected or All), the debug panel |
| [character-graphics.md](character-graphics.md) | Character graphics in the new look (one drawn side, bare body with hair and beard layers, cloak, the redrawn enemies, bodies lying until Rejoin, Recall or a resurrection), map graphics (ground blends, see-through props) |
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

**Final version (Yura, 2026-12-07, planned):** large locations with spots of different difficulty, friendly NPCs and rare elite spawns; few locations open at the start, more opened by quests and found passages; one-run boss locations entered with boss keys, with auto re-entry; empty locations frozen; a new game that starts in an allied camp with a tutorial chain; a resurrection skill for some classes that raises a dead ally where its body lies (built, Plan 06 M7, for the healer); the mage's ice spikes, and the warrior's charge (built, Plan 06 M8); a group report, a bestiary, a loot filter and a full inventory indicator; hub building upgrades; a world map. Details are in the system files, the order in `docs/plans/roadmap.md`.

**Wider game (Yura, 2026-12-08, planned):** ideas to make the game wider, most taken from Stoneshard: weapon skills (each weapon type its own skills), control effects (stun, knockback; built, Plan 06 M8) and more damage over time (bleeding, poison, burning; poison and bleeding are built), block, parry and counter, backgrounds for new characters, alchemy and cooking from ingredients, settlements with reputation; and Yura's own: generated dungeons next to the painted locations, weather and night, only as the look. Yura picked these from a wider list; the rest is not taken for now: durability with repair, arrows as ammunition and enemy morale (fleeing) were left out by Yura, and hunger, thirst, sleep, sanity, intoxication, stealth, traps, random item stats and permanent death were judged a poor fit by the builder (they need care for characters nobody watches, or clash with decided rules).

**Eight classes (Plan 07, planned; Yura, 2026-12-24):** [classes.md](classes.md); the archer and the arcane archer are built (its M1); the other six come with M2 to M4, each detailed with Yura first.

**State on 2026-12-25:** every plan up to Plan 06 and the first milestone of Plan 07 are built, with picking the body to raise after the skill is pressed, with its outline, aiming at enemies and allies the same way, walking up to a target or a place out of reach, enemies and characters on autobattle that keep their target while they go round something, and everybody using a skill from its own side of water or a fence where it reaches from there, and shots that fly over whatever is low, a fence as deep water; each system file describes what is built and marks what is planned. Content: five classes (the warrior; the archer and the arcane archer, with their sets from Plan 07 M1; the elemental mage and the healer, first versions from Plan 06 M6 and M7), three locations (the hub village, the field with spawn zones, the cellar), five enemies (rat, rat king, wolf, bandit, bandit archer). Built, by plan (details in each plan's file and `docs/plans/roadmap-history.md`):

- Plans 01 and 02: the simulation of the first version (characters, groups, combat, autobattle, items, enhancement, crafting, the stash, the shop, quests, saving).
- Plan 03, the playable slice: drawing, input, selection, Rejoin, the stress tests and the headless balance report.
- Plan 04, presentation: swings that land at their impact, damage and heal numbers, painted Tilemap maps that are also the nav grid, animated units with their gear drawn.
- Large maps and spawn zones: damage spread, each character's search distance, group leaders and target modes, bounded pathfinding, the big field with rats, wolves and bandits; the field art pass in the reference style.
- Death and the new look: the dead stay in their group's location until Rejoin, Recall or a resurrection; each character's appearance; the cloak slot; every unit redrawn from one side; `MaxLayeredCharactersOnScreen` (see character graphics).
- Plan 05, UI and hub: the bottom and top bars, the group panel and groups window, the character windows, the village with its walkers and its stash, shop, quests, forge and tavern windows, the settings window, the path line, autosave with its messages, the debug panel as a game window; the stash capped at `StashCapacity`.
- Plan 06, combat mechanics: weapon and armor types, magic attack and defense, armor sets; skill levels, upgrades and exclusive buffs; mana, regeneration and toggles; projectiles and bows; area and several-hit skills, aimed with the mouse; taunt and resurrection; stun, resistance, knockback and the warrior's charge.
- Plan 07 M1, the archers: the archer's full set and the arcane archer; damage over time from its source's attack, bleeding; Enchanted arrows; the motions of shooting and casting, a slowed unit's tint and a bleeding one's drips.

Agent tooling (no game rules) is built, its CI on every pull request to `main` too (PR #57).

**Next (Yura, 2026-12-19; beside it the drawing speed work, Yura, 2026-12-24, done the same day, `docs/plans/2026-12-24-drawing-speed.md`):** content for several hours of dense play (5 to 10 classes, several locations of different difficulty, a main quest line, many new weapons and armor with their sources) before any full balance pass. **[Yura, 2026-12-20]** It is built by layers, as four plans: 06 combat mechanics, 07 the classes, 08 items and crafting, 09 the start of the game and the world; each is detailed with Yura only when its turn comes. Plan 06 (combat mechanics) is done (2026-12-24); what its milestones built is in [the roadmap](../plans/roadmap.md). The decided rules are marked planned in the system files (characters, planned classes; quests, the main chain; world; new game); the plans are in `docs/plans/roadmap.md`. Beside Plan 06, a visual pass **[Yura, 2026-12-21]** (`docs/plans/2026-12-21-visual-pass.md`), done on 2026-12-23: its first milestone (2026-12-22) built unit shadows, worn ground that blends into the grass, health bars over the wounded with all of them (since 2026-12-25 only with the setting On Alt) and the loot names on Alt, loot drawn as its own icon, and a setting that hides helmets; its second (2026-12-22) built hits that show: flashes and recoil, weapon trails, blood and dust, a heal's light, a cloud on a poison tick and a screen shake setting, off by default. Its third (2026-12-23) built map edges: the forest past the field and the village that fades into darkness, their rounded and uneven borders, the cellar's stone walls and floor, and the free camera that stays over the map; the shore and the mountains as edges are planned. After it comes the living world **[Yura, 2026-12-22]** (`docs/plans/2026-12-22-living-world.md`): its first milestone (merged 2026-12-23) built the wind: trees, bushes, flowers and grass that sway in travelling gusts on the field and in the village, short tufts of grass on the flat ground, and a stronger wind that comes by itself or by a setting in the test tab Weather; its second (2026-12-24, PR #84) built meadows of tall grass on the field and in the village and a wheat field, which bend under whoever walks or lies in them. The drawing speed work's first milestone (2026-12-24, PR #93) measured the built game and took away the long frame of a session's first hits; its other two (2026-12-24) made path searches rarer and measured what glowing gear, trails, particles, weather and night would cost: they fit into the frame, and none of them is built yet. The living world's third and last milestone (2026-12-24, PR #94) built the water: its rules (see world, Water) and how it looks (interface and graphics, Water), the waters of the field and the village, and the rings and splashes of who wades.

## 5. Saving

- The whole player state is saved to a JSON file: characters, groups, equipment, inventories, the stash, item upgrades, wallet, quest log, buyback list, active character limit. **[Yura]**
- Skill cooldowns are saved too: a skill cooling down at the save waits out the rest after a load. **[Yura, 2026-12-06]** A swing in progress is not: its cooldown stays spent and its hit is lost (see combat, hit timing). **[builder]** A saved cooldown longer than its skill can have (a basic attack's, the class's or a bow's, at the slowest attack speed, `MinSpeedPercent`; any other skill's longest `CooldownTicks` on the levels up to the one the character knows, since a cooldown may have started before a raise) is cut to that length on load, with a warning, like the other repairs. **[builder]**
- A character's skill levels are saved (only those above level 1, a starting skill's too), and a save from before skill levels loads every known skill at level 1, silently. **[builder, Yura agreed 2026-12-20]** On load, a saved level above the skill's maximum (content that lost levels) is cut to that maximum, a level below 1 loads as 1, a repeated level keeps the first one, and a level of a skill the character doesn't know is dropped, each with a warning (a learned skill gone from content is warned about once, with its level). **[builder, Plan 06 M3]** A learned skill that content has since made a basic attack (a class's, an enemy's or a bow's) is forgotten too, with one warning. **[builder, Plan 06 M5]**
- A character's mana threshold is saved, as its heal threshold is, and a save from before mana loads the default one, silently; a saved one outside 0…100 is cut to it, with a warning. **[builder, Plan 06 M4]**
- Whether a character uses its basic attack between its skills is saved (see combat, autobattle), and a save from before that setting loads its class's value, silently. **[builder, Plan 06 M6]**
- The toggles a character has switched on are saved **[Yura, 2026-12-22]**, **[builder, Plan 06 M4]** not whether one sleeps (the living have full mana after a load; a dead member's sleeping one is awake after it too, see skills, Toggles); a save from before toggles loads every one off, silently. On load, a switched-on skill that is gone from content, that the character doesn't know, that is no toggle any more, that repeats or that is on no slot of its skill bar is dropped, and so is the second one of a group, each with a warning; a toggle saved looped on the skill bar loads unlooped, with a warning.
- The game loads its save right after start; commands given before that (a click in the first moment) wait for the load and are carried out right after it. **[builder]**
- The game saves on exit, and on a timer, every few minutes of play **[Yura, 2026-12-18: only on a timer; not on the hub view, a pause or a lost focus]**; the interval is a setting **[Yura, 2026-12-18]** (**[builder]** one of `GameSettings.AutosaveChoices`, which come from `SaveSettings`, or Off; `SaveSettings.DefaultAutosaveMinutes` at first), counted in real time from the load and from each save (a changed interval starts it again), so a crash loses little. A save never runs twice without the simulation having ticked between them (the quit right after an autosave, or Save and quit's save then the quit's, writes once). **[builder]** A due autosave waits for a frame without a simulation tick, at most one frame, so the save's hitch and a tick don't add up in one frame. Every save keeps the one it replaces as a backup.
- A save that can't be loaded (broken or from a newer version) is never overwritten: it is moved aside as `save.json.broken`, its backup is loaded instead (or a new game starts), and the game then saves as usual. **[Yura, 2026-12-03]** A save the load had to repair is copied before it is overwritten. **[builder]** The player is told in a message (see interface-settings-and-debug, The save message), and so is a save that could not be written (once while the game runs) and a save the load could neither read nor set aside, which this game then never saves. **[Yura, 2026-12-18]**
- Loading restores the player state only. Living members of a group that was out in a location are put back at that location's entry point at full health and mana (planned exceptions: boss runs and generated dungeons go back to the hub, see world); health, mana, effects, orders, enemies, ground loot and positions are not saved and start fresh. **[builder]** Dead members stay dead: each lies at the entry point, in the same formation as the living, with the time it has waited for Rejoin kept (see characters, Death). **[builder]** A group saved with every member dead loads in its location too, its bodies at the entry, since a wiped group lies there until Recall. **[builder]** A group saved while going into the hub (or into a location that no longer exists) loads in the hub with its members alive, even those saved as fallen; the load logs this as a repair, one warning for the group. **[builder]**
- Settings (the damage, heal and regeneration number switches, the path display, the health bars, the helmets, the screen shake, the wind, the window mode and the autosave interval; see interface) are a separate file, `settings.json`, next to the save and never inside it: a new game or a broken save leaves them as they are, and a missing or unreadable settings file means the defaults, and so does a setting missing from it (a file of an older version) or holding a value the game doesn't know. **[builder]**
- Play in the Unity editor keeps its own save and settings apart from a build's save; the trade-off: the editor and a build never share a save. **[Yura, 2026-12-14]** The folder is `EditorSave/` in the project root (outside `Library/`, so a Library wipe keeps it; not in git), and a run started with `-pitSaveDir <dir>` (the test and report scripts) keeps them in `<dir>` instead, in the editor and in a build. **[builder]**
- Planned with the final version: opened locations and found passages, hub building levels, the bestiary and each group's loot filter and auto re-entry are saved too. **[builder]** Planned with the wider game (2026-12-08): each character's background and the reputation with each settlement are saved too, and the weather switch with the settings; the weather and the time of day are not saved. **[builder]**
- Saved state that names content that no longer exists (a removed class or item) is skipped with a warning; everything else loads. Shipped content is therefore never renamed. **[builder]**
- Worn gear that no longer fits its slot after a load goes to the stash with a warning (not the bag, which may be full): an item whose slot is gone or changed, the off hand next to a weapon that is now two-handed, and a weapon in the off hand of a character that knows no Dual wield skill (saves from before that rule, see items, Equipment slots). **[builder]**

## 6. Open questions

Only the questions that Yura has not answered yet. Undecided things are not described anywhere else in this document.

- Monster tiers: does a tier raise an enemy's damage a little, or not at all? The grade steps of damage-type vulnerabilities and resistances. (See combat.)
- The stash window's own sort order: the orders it offers and the first one are built as a **[builder]** default, not confirmed by Yura. The order is only the window's, the stash's slots don't move. (See interface-village-windows, The stash window.)
- The windows' 60 fps run on a quieter PC and whether the reopening frames call for a canvas per window (the windows' p99 ceilings were set with Yura's OK on 2026-12-19, `docs/architecture/measurements.md`). (See interface and graphics.)
- A click on a village walker is lost where a prop's sprite rectangle (not its drawn pixels) is in front of it. (See world and locations.)
- Deferred by Yura until there is more content (2026-12-19): a source for `great_axe` and a source for coal and iron ore (so the long sword and what needs them can be crafted). (See items.) They go into Plan 08 (`docs/plans/roadmap.md`). **[builder]** So does a use for `treated_leather`: it can be crafted, but nothing takes it.
- The charge's raises change only its `Range`: is that enough for a level? (See [skills.md](skills.md), Charge.)
- The force wave's `ManaCost` stays on every level while its `CooldownTicks` falls: should the cost change too? (See [skills.md](skills.md), Force wave.)
- A stunned character can still change its gear and hand items over, learn, raise and enhance: should a stun stop these? (See [combat.md](combat.md), Stun.)
- The tooltip's words for a stun, "Can't do anything" and "Duration 1.5 s" under it: are they right? (See [interface-bars-and-panels.md](interface-bars-and-panels.md), What a skill, an effect or a consumable gives.)
- The shop's Buyback list holds and counts up to `BuybackCapacity` lines, above `ShopListCapacity` too, unlike Buy and Sell: keep it so? (See [interface-village-windows.md](interface-village-windows.md), The shop window.)
- Whether the wind's choice in the settings stays once there is weather. (See [interface-and-graphics.md](interface-and-graphics.md), The wind.)
- Whether the crit's shake stays: it is off by default, and Yura is not sure of it. (See [interface-and-graphics.md](interface-and-graphics.md), The crit's shake.)
- Whether a taunt overrides the leash, to ask when the leash is planned. (See [combat.md](combat.md), Planned: temperament.)
- To ask when passive enemies are planned: does a push that deals no damage count as an attack on a passive enemy, and does autobattle's force wave skip passive ones? Does one that goes round something after its attacker finish that chase before it calms down (**[builder]** proposed: yes)? (See [combat.md](combat.md), Planned: temperament.)
- A leader on autobattle may cross the stream after an enemy, and its group stays there: keep it so? **[builder]** Proposed: yes, and settle it with the leash plan. (See [combat.md](combat.md), Autobattle.)
- An archer stays on its bank while the warrior goes round and fights alone, perhaps out of the healer's reach: keep it so? **[builder]** Proposed: yes for now, and look at it in play. (See [combat.md](combat.md), Autobattle.)
- Archers who find no room on their bank go round instead of waiting for a place: keep it so? **[builder]** Proposed: yes. (See [combat.md](combat.md), Autobattle.)
- An enemy with a bow that sees its target only over the water or a fence gives it up sooner when it walks off out of sight, which weakens "it remembers its target" of 2026-12-24 for archers: keep it so? **[builder]** Proposed: yes, as on open ground. (See [combat.md](combat.md), Autobattle.)
- A body behind a fence is raised from outside it, since raising needs no clear line; before, the raiser walked in: keep it so? **[builder]** Proposed: yes. (See [combat.md](combat.md), Autobattle.)
- No limit on the way a character walks round something, at worst about 19 seconds round a pond: keep it so? **[builder]** Proposed: yes. (See [world-and-locations.md](world-and-locations.md), The big field.)
- Boulders are tall, since they reach a person's chest, so they stop shots, and fences, stumps and logs don't: is that what "low" means to Yura? **[builder]** Proposed: yes, so that the field keeps some cover. (See [world-and-locations.md](world-and-locations.md), Locations, Low obstacles.)
- An enemy that was shot comes on past `RetaliationTicks` while it goes round anything, not only water: keep it so? **[builder]** Proposed: yes. (See [combat.md](combat.md), Autobattle.)
- An enemy between two targets behind walls can turn back and forth for good (rare): should it finish its long way to the first one, though the other is nearer? **[builder]** Proposed: yes, in a later plan. (See [the roadmap](../plans/roadmap.md), Tech debt from the Living world M3.)
