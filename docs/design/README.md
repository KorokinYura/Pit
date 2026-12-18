# Pit: game design

The living design of Pit, split by system. It says what the game's rules **are now** and what Yura has already decided for later. It is not a plan: how and when things get built is in `docs/plans/` (the order of the plans is in `docs/plans/roadmap.md`); how code is written is in `docs/architecture/dots-guidelines.md`.

**How to keep it alive (rule in `CLAUDE.md`):** a pull request that changes a game rule updates the matching file here in the same PR. A decision Yura makes in a discussion goes here, not only into a plan, since plans are not reread once they are done.

**Numbers are not copied here.** Balance values live in content assets (`Assets/_Pit/Content/`) and in the simulation config (`SimConfigAuthoring` on the config object in `Assets/_Pit/Scenes/SubScenes/Simulation.unity`). This document names the field or the asset instead, so it never goes stale when a value is tuned.

**Who decided:** **[Yura]** — Yura said or chose it (with the date when known). **[builder]** — the builder decided and Yura can change it. Untagged rules were proposed in the design discussion and accepted. **Planned** marks a decided rule that is not built yet.

Moved here from the project's shared folder (`docs/specs/2026-11-30-iso-rpg-design.md`) on 2026-12-03 and brought up to date with every decision recorded in Plans 01 and 02.

## Systems

| File | What it covers |
|---|---|
| [world-and-locations.md](world-and-locations.md) | The hub (the village with its buildings and walkers), combat locations, painted maps and spawn zones, spawning in spawn zones, large maps, groups in locations, travel; planned spawn spread, packs, patrols, large locations with spots, NPCs, rare spawns, opening locations, passages, the world map, boss locations and keys, settlements and reputation, generated dungeons, freezing empty locations, hub building upgrades |
| [characters-and-progression.md](characters-and-progression.md) | Roster, hiring, classes, stats, levels and experience, groups, death (the dead stay in their group's location, their bodies lying there until Rejoin or Recall, a wiped group too), control modes, member order and the group's leader (also after Rejoin), each character's appearance (body, hair, beard, skin tone); planned backgrounds |
| [combat.md](combat.md) | Damage, critical hits, hit timing (swings), heals, buffs and debuffs, enemies, autobattle with each character's search distance, the group's leader and the target modes (defend, focus, spread), damage spread; planned enemy temperament and leash, control effects and more damage over time, block, parry and counter, life steal, damage types, tiers, bows |
| [skills.md](skills.md) | Active and passive skills, learning, skill books, the skill bar; planned mana, toggles, exclusive buffs, ice spikes, charge, weapon skills, skill upgrades |
| [items-and-enhancement.md](items-and-enhancement.md) | Item model, equipment slots and hands, ranks, inventory, stash, loot, enhancement, dismantling, crafting, the cloak slot and the hood; planned boss keys, loot filter, full inventory indicator, alchemy and cooking |
| [economy.md](economy.md) | Gold, hiring cost, the shop, prices, selling, buyback, crystals, trophies; planned gold only from humanoids, settlement traders |
| [quests.md](quests.md) | Objectives, chains, rewards, claiming; planned NPC quest givers and dialog, location, key and reputation rewards |
| [interface-and-graphics.md](interface-and-graphics.md) | Camera, controls, the pixel-art look, the bottom bar, the group panel and the groups window, the character windows (inventory, skills, stats, enhancement), the stash, shop, quests, forge and tavern windows (the character editor: Hire and Appearance), the settings window (top bar gear or `Esc`), the path line (Off, Selected or All), the planned rest of the Plan 05 interface (the save message), damage and heal numbers, settings, character graphics in the new look (one drawn side, bare body with hair and beard layers, cloak, the redrawn enemies, bodies lying until Rejoin or Recall), map graphics (ground blends, see-through props); planned weather and night, world map, NPC windows |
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

**Final version (Yura, 2026-12-07, planned):** large locations with spots of different difficulty, friendly NPCs and rare elite spawns; few locations open at the start, more opened by quests and found passages; one-run boss locations entered with boss keys, with auto re-entry; empty locations frozen; a new game that starts in an allied camp with a tutorial chain; a resurrection skill for some classes that raises a dead ally where its body lies; the mage's ice spikes and the warrior's charge; a group report, a bestiary, a loot filter and a full inventory indicator; hub building upgrades; a world map. Details are in the system files, the order in `docs/plans/roadmap.md`.

**Wider game (Yura, 2026-12-08, planned):** ideas to make the game wider, most taken from Stoneshard: weapon skills (each weapon type its own skills), control effects (stun, knockback) and more damage over time (bleeding, poison, burning), block, parry and counter, backgrounds for new characters, alchemy and cooking from ingredients, settlements with reputation; and Yura's own: generated dungeons next to the painted locations, weather and night, only as the look. Yura picked these from a wider list; the rest is not taken for now: durability with repair, arrows as ammunition and enemy morale (fleeing) were left out by Yura, and hunger, thirst, sleep, sanity, intoxication, stealth, traps, random item stats and permanent death were judged a poor fit by the builder (they need care for characters nobody watches, or clash with decided rules).

**State on 2026-12-18:** Plans 01 and 02 are done: the simulation of everything above except most of the UI is built and tested, with one class (warrior) and three locations (hub, field, cellar) as content. Plan 03 (the playable slice) is done: drawing, input, selection, the debug panel and Rejoin, the stress tests and the headless balance report. Plan 04 (presentation) is done: attacks swing and land at their impact, damage and heal numbers show over the units, each location's map is a painted Tilemap prefab that is both the nav grid and what is drawn, and every unit is an animated sprite with its equipment drawn on it (its whole-`main` review was skipped, Yura 2026-12-08). The large maps and spawn zones plan is done: damage varies by `DamageSpreadPercent`, each character has its own autobattle search distance, each group has a leader and a target mode, pathfinding reuses its memory and walks a partial path toward far goals, and the big field has painted spawn zones with rats, wolves and bandits. The field art pass is done: the field is redrawn in the reference style Yura chose, with soft ground blends and see-through trees and walls over a living unit. The death and new look plan is done: a character that dies stays dead in its group's location, its body lying where it died until Rejoin or Recall, a wiped group lies there too until Recall, and the dead take no hub actions and no item orders; each character has its own appearance (body, hairstyle, beard, skin tone) rolled at hire, saved and changed from the debug panel, a twelfth slot holds a cloak, every unit is drawn from one side (characters and the bandit from the front, the beasts side-on, Yura 2026-12-09), and the rat, the rat king, the wolf and the bandit are redrawn. Yura limits the characters drawn with layers on one screen (the test constant `MaxLayeredCharactersOnScreen`, see interface and graphics), and the new look is measured against it. The main review fixes plan is done (PR #34). Plan 05 (UI and hub) is in progress: the bottom bar is built (the selected character's health, pages of skills and items used by hand or looped, and the autobattle switch), and so are groups (names, reordering and moving members, the group panel, the groups window that creates a group, changes, sends and recalls it, and selecting a character in the hub), and so are the character windows (the inventory with drag and drop, the item card with the lock, the skills, stats and enhancement windows; skills learned and items enhanced anywhere; since Yura's notes of 2026-12-12 also the keys `I`/`Tab`, `K` and `T`, a short item tooltip with the rest on the card, items handed over between two living characters close to each other in a location, and group skills that reach only the members within their range; since Yura's second notes of 2026-12-12 also a top bar with the gold and the characters (active of the limit), keys and what a skill, an effect or a consumable gives in the tooltips, a skills window with Active, Passive and Learn tabs grouped by category, a second weapon only with the Dual wield passive (a two-handed weapon shown darker in the off hand), and a broken item's crystals going to its owner's bag first), with the debug panel cut down to what the interface doesn't have yet and test gives of items and gold; and the hub is a painted village (Plan 05 M4): its five buildings with a window light up and show their name under the pointer, villagers and the player's own characters walk between spots, and a click on one of the player's walkers selects it; the storehouse opens the stash window (its items sorted and searched, locked, dragged to and from the bags, Shift+clicked to the selected hub character's bag, and its scrolls used in its own enhancement window) and the shop opens the shop window (Plan 05 M4b), since M4c a grid and a list on each tab, Buy, Sell from the stash and Buyback: a right click puts an item in the list, a left click shows its card, and the list is confirmed as one deal, whole or not at all, a refused list kept, with Reset emptying it; since M4d Buy and Sell filter their left grid by category (All, Weapons, Armor, Jewelry, Consumables, "Scrolls, books", Materials, Other) and by a search, and the trophies (the rat tail and the wolf's new tail) sell under Other; since M4e the list on each tab scrolls, Buy's and Sell's up to `UiConfig.ShopListCapacity` lines and Buyback's up to `BuybackCapacity`; since M5 the quest board, `J` or the group panel's Quests button open the quests window anywhere (Taken with live progress, Claim and Abandon, Available with Take, Completed; the button marked while a quest is ready), and the forge opens the forge window (Craft: recipes by category and search, ingredients from the stash, a count, Max and Make; Dismantle: the stash's dismantlable items listed and broken into crystals as one deal); since M5b the tavern opens the tavern window (Hire: a class, a name drawn from the content's lists or typed, the body, hairstyle, beard and skin tone, the price or the free hires left; Appearance: a hub character's hairstyle, beard and skin tone changed for free, the body fixed at the hire), and a new game with no character opens it on Hire by itself; since M5b2 each hairstyle belongs to one body, each body with its own hairstyles (five each, in `AppearanceAsset.MaleHairstyles` and `FemaleHairstyles`), and the editor, the roll and the debug panel offer only the body's own; since M5c the settings window (Display, Screen and Game; the top bar's gear or `Esc` with nothing open) sets the number switches, the path display, the window mode and the autosave interval, and Save and quit leaves the game, and a dashed line on the map shows the path the selected character (or every character in the watched location) walks; the save message and the debug panel on uGUI come next.

## 5. Saving

- The whole player state is saved to a JSON file: characters, groups, equipment, inventories, the stash, item upgrades, wallet, quest log, buyback list, active character limit. **[Yura]**
- Skill cooldowns are saved too: a skill cooling down at the save waits out the rest after a load. **[Yura, 2026-12-06]** A swing in progress is not: its cooldown stays spent and its hit is lost (see combat, hit timing). **[builder]** A saved cooldown longer than its skill can have (the basic attack's at the slowest attack speed, `MinSpeedPercent`; any other skill's own `CooldownTicks`) is cut to that length on load, with a warning, like the other repairs. **[builder]**
- The game loads its save right after start; commands given before that (a click in the first moment) wait for the load and are carried out right after it. **[builder]**
- The game saves on exit. Every save keeps the one it replaces as a backup. **Planned (Plan 05):** it also saves on a timer, every few minutes of play **[Yura, 2026-12-18: only on a timer; not on the hub view, a pause or a lost focus]**; the interval is a setting **[Yura, 2026-12-18]** (**[builder]** the save session's `SaveSettings.AutosaveChoices` or Off, `SaveSettings.DefaultAutosaveMinutes` at first), counted in real time from the load and from each save, so a crash loses little. A save never runs twice without the simulation having ticked between them.
- A save that can't be loaded (broken or from a newer version) is never overwritten: it is moved aside as `save.json.broken`, its backup is loaded instead (or a new game starts), and the game then saves as usual. **[Yura, 2026-12-03]** A save the load had to repair is copied before it is overwritten. **[builder]** Telling the player in the UI is planned (Plan 05, see interface, The save message); until then it is logged.
- Loading restores the player state only. Living members of a group that was out in a location are put back at that location's entry point at full health (planned exceptions: boss runs and generated dungeons go back to the hub, see world); effects, enemies, ground loot and positions are not saved and start fresh. **[builder]** Dead members stay dead: each lies at the entry point, in the same formation as the living, with the time it has waited for Rejoin kept (see characters, Death). **[builder]** A group saved with every member dead loads in its location too, its bodies at the entry, since a wiped group lies there until Recall. **[builder]** A group saved while going into the hub (or into a location that no longer exists) loads in the hub with its members alive, even those saved as fallen; the load logs this as a repair, one warning for the group. **[builder]**
- Settings (the damage and heal number switches, the path display, the window mode and the autosave interval; see interface) are a separate file, `settings.json`, next to the save and never inside it: a new game or a broken save leaves them as they are, and a missing or unreadable settings file means the defaults, and so does a setting missing from it (a file of an older version) or holding a value the game doesn't know. **[builder]**
- Play in the Unity editor keeps its own save and settings apart from a build's save; the trade-off: the editor and a build never share a save. **[Yura, 2026-12-14]** The folder is `EditorSave/` in the project root (outside `Library/`, so a Library wipe keeps it; not in git), and a run started with `-pitSaveDir <dir>` (the test and report scripts) keeps them in `<dir>` instead, in the editor and in a build. **[builder]**
- Planned with the final version: opened locations and found passages, hub building levels, the bestiary and each group's loot filter and auto re-entry are saved too. **[builder]** Planned with the wider game (2026-12-08): each character's background and the reputation with each settlement are saved too, and the weather switch with the settings; the weather and the time of day are not saved. **[builder]**
- Saved state that names content that no longer exists (a removed class or item) is skipped with a warning; everything else loads. Shipped content is therefore never renamed. **[builder]**
- Worn gear that no longer fits its slot after a load goes to the stash with a warning (not the bag, which may be full): an item whose slot is gone or changed, the off hand next to a weapon that is now two-handed, and a weapon in the off hand of a character that knows no Dual wield skill (saves from before that rule, see items, Equipment slots). **[builder]**

## 6. Open questions

Only the questions that are asked and not yet answered. Undecided things are not described anywhere else in this document.

- Weapon skills: can every class learn every weapon type's skills, or does each class have its own list of weapon types? Decided when new classes are added. **[Yura, 2026-12-08]** (See skills.)
- Bows: the arrow's speed, whether it follows its target, what a miss means (the target died, left the location or moved away), and what is checked again when the arrow hits. (See combat.)
- Monster tiers: does a tier raise an enemy's damage a little, or not at all? The grade steps of damage-type vulnerabilities and resistances. (See combat.)
