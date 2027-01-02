# Plan 08 M5, part 1 — the mine and the swamp: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`.

**Status:** prepared; the code starts once PR #190 (the armor of rank 0) is merged. Part 2, the weapons of rank 1, is a milestone and a PR of its own.

**Goal:** The pack leader's death opens the mine, a group fights the foreman for a key, and whoever explores the old forest finds the swamp and its jewelry.

**Architecture, constraints:** [the demo's plan](2026-12-26-08-demo.md). Almost all of it is content on what is built: a boss location, a passage found by walking, a called pack, shots with magic damage. New rules are two small ones (Task 1).

**Spec:** [demo.md](../design/demo.md) (The abandoned mine, The swamp, Bosses, Items), [demo-story.md](../design/demo-story.md) (the chain, the dead in the mine, Wen, Sedge), [demo-texts.md](../design/demo-texts.md), [boss-locations.md](../design/boss-locations.md).

**Where:** code on Yura's PC, branch `demo-m5-mine-swamp`. The art comes from the cloud on `demo-m5-mine-swamp-art`, the maps' layouts on `demo-m5-maps` (`maps-layouts/`, never merged), the whole set only after Yura has accepted the samples.

**All tasks:** tests are EditMode and written first. Each task moves its rules in the design docs from "planned" to built, and a quest's texts from `demo-texts.md` to its asset.

## The numbers (content, placeholders)

One second is 10 ticks. What Yura said or agreed to is marked Y, the rest is the builder's. Not listed: as the `looter` has it today; no clan means `AssistRange` 0.

| Enemy | MaxHp, Attack | Defense, magic | MoveSpeed | XP | How it is |
|---|---|---|---|---|---|
| `zombie_miner` | 200, 13 | 140, 90 | 70 | 160 | humanoid without gold (Y), aggressive, clan `miners`, `AssistRange` 5 (Y), three looks |
| `bat` | 80, 12 | 90, 100 | 130 | 120 | beast, aggressive, no clan (Y), `BodyRadius` 0.3 |
| `drowned` | 220, 14 | 120, 120 | 80 | 170 | humanoid without gold, aggressive, clan `drowned`, `AssistRange` 5 (Y), `drowned_grip`, two looks |
| `toad` | 180, 8, `MagicAttack` 14 | 110, 130 | 90 | 150 | beast, passive, no clan (Y), `toad_spit`, `BodyRadius` 0.45 |
| `foreman` | 20000 (Y), 20 | 160, 130 | 80 | 2000 | humanoid without gold, aggressive, clan `miners`, `AssistRange` 20, `AggroRange` 8, `LeashRange` 30, `BodyRadius` 0.49, `IsControlImmune`, `DebuffResist` 43 |

| Skill | Target, range | Impact, cooldown | What it does |
|---|---|---|---|
| `drowned_grip` | one enemy, 0.5 | 6, 80 | 130% and `hobbled` (Y: slows) |
| `toad_spit` | one enemy, 5 | 5, 40 | `MagicDamagePercent` 100, `ProjectileSpeed` 12, `poison` (Y) |
| `foreman_hammer`, basic | one enemy, 0.6 | 7, 16 | 110%, physical (Y) |
| `foreman_rockfall` | one enemy, 2.5, `AreaRadius` 2 (together no farther than `MinSearchRadius`) | 20, 120 | 160% to everyone there, with a `CastCircle` and a `FallClip` (Y) |
| `shift_bell_call` | self, `Shout` | 10, 0 | at 80, 60, 40 and 20% of health calls 3 `zombie_miner` (Y); `SummonMinDistance` 5, `SummonMaxDistance` 9 |

| Loot table | Entries | Roll, 1 in 1000 |
|---|---|---|
| `zombie_miner_loot` | `iron_ore` 600‰ and `coal` 600‰, 1 to 3; `miners_tag` 400‰; `shift_bell` 5‰; `crystal` 10‰ (Y) | the looter's |
| `bat_loot` | `bat_wing` 1000‰ | the looter's |
| `drowned_loot` | `black_moss` 400‰; `crystal` 10‰ (Y) | the looter's |
| `toad_loot` | `toad_skin` 1000‰ | the looter's |
| `foreman_loot` | `foremans_hammerhead` 1000‰; `crystal` 1000‰, 3 (Y); `coal` 1000‰, 5 to 8 | none |

- **New items:** `shift_bell` "Shift bell", the key; `foremans_hammerhead` "Foreman's hammerhead", a part, not for sale, used from part 2 on; trophies `miners_tag` (Price 100), `bat_wing` (60), `toad_skin` (80); `black_moss`, a resource for 15.
- **Jewelry:** `moss_ring` "Black moss ring": `Attack` and `MagicAttack` +15%, `MagicDefense` 30. `moss_necklace` "Black moss necklace": `MagicDefense` 60, `HpRegen` 4. Price 2000 each. Each recipe: 15 `black_moss` and 2 `iron_ingot`, without crystals as all of rank 0, learned from `recipe_moss_ring` and `recipe_moss_necklace`, which only Sedge gives.

The main quests require one another in the order of the table, `no_word_from_the_mine` the pack leader's; Wen's require `no_word_from_the_mine`, so that the first talk comes first; Sedge's require none.

| Quest | Giver, level | Objective | Reward |
|---|---|---|---|
| `the_pack_leader` | as built | as built | also opens `abandoned_mine` |
| `no_word_from_the_mine` | board, 10 | talk to Wen | 300 gold |
| `the_shift_goes_on` | board, 11 | 40 `zombie_miner`, 60 `iron_ore` | 800 gold, 1 `shift_bell` (Y), opens `foremans_hall` |
| `the_foreman` | board, none | 1 `foreman` | 2500 gold; opens the bandit road in M6 |
| `another_cart` | board, repeatable, after `the_shift_goes_on` | 40 `iron_ore` | 400 gold, 1 `shift_bell` (Y) |
| `lights_out` | Wen, 10 | 25 `bat` | 400 gold, 3 `heal_potion` |
| `paid_in_full` | Wen, 11 | 20 `miners_tag` | 600 gold, 1 `crystal` |
| `the_drowned` | Sedge, 10 | 30 `drowned` | 400 gold, `recipe_moss_necklace` (Y) |
| `toad_skins` | Sedge, 10 | 15 `toad_skin` | 500 gold, 2 `resurrection_scroll` |
| `black_moss` | Sedge, 10 | 15 `black_moss` | 400 gold, `recipe_moss_ring` (Y) |
| `off_the_path` | board, repeatable, after `the_drowned` | 30 `toad` | 350 gold |

## Review Focus

1. An old save that has completed `the_pack_leader` loads with the mine open. → Task 3.
2. A game that never found the swamp: no list and no window names Sedge, her quests or `off_the_path`, and the wiki shows no black moss before the player meets it. → Tasks 1 and 5.
3. The foreman falls from above 40% to below 20% in one blow, or dies while he rings: two bells one after the other, or none. The run ends though called miners still stand. → Task 4.
4. A character dies or leaves while the rocks are falling on it: they land where it last stood or are lost, without an error, and hit whoever is there. → Task 4.
5. A group on autobattle in the settlement or at the old forest's far spiders for a night: it neither goes into the hall nor through the passage by itself. → Tasks 3 and 5.

## Task 1: two rules

**Files:** `QuestTakeRule`, `QuestTake`, `QuestRefusals` and the rule's seven callers; `EconomyRules`, `SimConfigAuthoring`, `ItemContentBuilder`, the recipe of `long_sword`; tests: `QuestTakeRuleTests`, `EconomyRulesTests`, `EconomyContentTests`, the quests window's and the dismantling's.

- **A quest of a closed place is not listed.** `QuestTake.GiverUnknown` = 42, checked after `NeedsQuest`: the giver stands in a location outside the village that isn't in `OpenedLocations`. The rule gets an `OpenedLocationLookup`. `QuestsReader` leaves such a quest out and reads again when the opened locations change. A quest already taken is untouched.
- **Dismantling gives a share of the price (Y).** `EconomyRules.DismantlePercent` (config, 1 to 100, shipped 5). `CalculateCrystalYield(int price)` returns `price * DismantlePercent / 100 / CrystalValue`, computed as `long`, for dismantling and for an item that breaks while being enhanced. The bake's check against crystal loops and the forge's sum follow it by themselves; the recipe of `long_sword` takes 10 crystals.
- Tests: a passage's target closed, then opened, with the window's rows before and after; a quest taken before its giver's place is closed in the content; prices 65000, 100000, 150000 and 200000 give 6, 10, 15 and 20; the largest `int` price doesn't overflow; a recipe with one crystal too few fails the bake.

**Reviewers:** architecture, design. **Read:** design quests.md, items-and-enhancement.md (Dismantling, Crafting), economy.md; guidelines systems, content, presentation-rules, testing.

## Task 2: the militia's copper

**Files:** the art of the militia's weapons, shield, armor and cloak, of `ash_staff`, `tall_ash_staff` and `hunting_bow`, and their icons from the art branch; the descriptions of the items that say "bronze"; `items-and-enhancement.md`, `demo.md`.

- Every bronze part of rank 0 becomes copper (Y): redder and darker than the bronze that rank 1 gets. Names, keys, numbers, canvas sizes and pivots stay, so no asset but the texts changes.
- Tests: `ItemContentTests`: no item of rank 0 says "bronze"; the import tests as they are.

**Reviewers:** design. **Read:** design items-and-enhancement.md (Ranks), demo.md (Items); art-pipeline.md.

## Task 3: the abandoned mine

**Files:** the import of the mine's art; content: `abandoned_mine` with its map, edges and zones, `zombie_miner`, `bat`, their loot tables and items, `wen`, the quests from `no_word_from_the_mine` to `paid_in_full` but for `the_foreman` and `another_cart`; new `Content/ShippedMineTests`; `ShippedQuestTests`, `ShippedLocationsTests` (speed), the tour.

- **The map**, about 96 by 76 cells, painted from `abandoned_mine.json`. The settlement with the entry and the weigh house takes its near left third, outdoors; the rock with its mouth stands across the rest, and past the mouth lie galleries and five halls. The rock is drawn as the den's cave is, near walls cut low, so it never covers a unit.
- Miners: five halls of 5. Bats: three zones of 4, each bat on its own in the galleries. `RespawnTicks` 400. Zones of different enemies are at least 17 cells apart, measured through the rock too, since aggro ignores walls; none reaches the settlement, Wen or the way into the foreman's hall.
- No way is narrower than two cells. The first hall lies where a group on autobattle finds it from the mouth, not from the entry: Yura wants the settlement calm.
- Wen stands before the barred door of the weigh house, across the settlement from the entry.
- `shift_bell` waits for Task 4: a key that opens no boss location fails the bake. Until then the miners don't drop it, and `the_shift_goes_on` gives neither it nor the hall.
- Tests: as `ShippedForestTests` for the rules above; Review Focus 1; Review Focus 5's settlement, 6000 ticks; the chain up to `the_shift_goes_on`, each quest claimed; what a kill is worth rises from looter to miner.

**Reviewers:** design, architecture, performance. **Read:** design demo.md, demo-story.md, demo-texts.md, quests.md, world-and-locations.md (Enemies and spawning); guidelines content, views-and-maps, testing; maps.md, art-pipeline.md.

## Task 4: the foreman

**Files:** content: `foremans_hall` with its map and `shift_bell` as its key, the passage in `abandoned_mine`, `foreman` with its skills and loot, `the_foreman`, `another_cart`, the key among the miners' loot and in the reward of `the_shift_goes_on`, which opens the hall; new `Integration/ForemanTests`; `ShippedQuestTests`, `ShippedMineTests`, the tour.

- **The hall:** about 28 by 26 cells, a worked-out cavern with the shift's bell, a winch and carts. The foreman stands 9 to 11 cells from the entry, as the pack leader does. Its passage lies at the mine's far end, opened by `the_shift_goes_on` and not found by walking.
- The rockfall's circle and its falling rocks are drawn for `AreaRadius` 2, by the rules of Meteor's.
- Tests: a group of a Guardian, a Cleric, an archer and a mage of level 12 in rank 0 gear on autobattle enters, fights and the run ends, whoever wins; four bells on the way down; the rocks hit two who stand together and not one 3 tiles away; a blocked `foreman_hammer`; Review Focus 3 and 4; the same seed gives the same state.

**Reviewers:** design, architecture. **Read:** design boss-locations.md, demo.md (Bosses), combat.md (hits on an area), block-and-parry.md; guidelines content, locations-and-groups, testing; maps.md.

## Task 5: the swamp

**Files:** the import of the swamp's art; content: `swamp` with its map, edges, water and zones, the passage in `old_forest`, `drowned`, `toad`, their skills, loot tables and items, the jewelry with its recipes, `sedge` and her quests, `off_the_path`, Hask's hint; new `Content/ShippedSwampTests`; `ShippedForestTests`, `ShippedQuestTests`, `ShippedLocationsTests` (speed), the tour.

- **The passage** stands at the old forest's right edge beyond the far spiders (zone x 80 to 92, y 6 to 18), `IsFoundByWalking`, drawn as a gap in the trees with the first dead trunks and wet ground. It is farther from the spiders' zone than `DefaultSearchRadius`, so a fight there doesn't open it.
- **The map**, about 90 by 72 cells, painted from `swamp.json`: a path of islets and fords between deep pools with the `marsh` look. Deep water is never the only way anywhere. Drowned: four zones of 5 in the shallows; toads: three zones of 4 on the islets. `RespawnTicks` 400. Distances as in Task 3.
- Sedge stands before her hut on stilts, on an islet a ford leads to.
- **Hask's hint (Y)** is a new last line in the `DoneLines` of `webs_in_the_crowns`: "Past the far nests the ground goes soft. We don't cut there."
- The swamp's texts don't assume the mine was seen, nor the other way round.
- Tests: as `ShippedForestTests`; Review Focus 2; Review Focus 5's passage; walking up to the passage opens the swamp and lists Sedge's quests; a toad nobody touched is calm, struck it spits from afar, and a character with twice the magic defense takes half; both recipes are learned and crafted.

**Reviewers:** design, architecture, performance. **Read:** design demo.md, demo-story.md, demo-texts.md, world-and-locations.md (Water, Opening locations), items-and-enhancement.md (Crafting); guidelines content, views-and-maps, testing; maps.md, art-pipeline.md.

## The milestone's end

As `docs/process.md` says. Yura plays it from the claim of `the_pack_leader` on. The speed runs to look at: the mine and the swamp with all their enemies awake.
