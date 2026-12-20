# Plan 06 — combat mechanics: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-20, plan PR #61, with M6 and M8). M1 done (2026-12-20, PR #62); next: M2, detailed with Yura first. M2 to M8 are outlines, each detailed with Yura before it starts (Yura, 2026-12-20). M6's skill upgrades and M8 (stun, knockback, charge) come from the roadmap's candidate list, not from this thread's answers: Yura's approval of the plan confirms them.

**Goal:** The combat mechanics the classes of Plan 07 need, each tried in play on first versions of classes or the existing content: weapon and armor types with the skills tied to them, magic attack and magic defense, armor sets, skill levels, exclusive buffs, mana with regeneration and toggles, projectiles and bows, area and multi-hit attacks with skill upgrades, taunt, resurrection, and stun, knockback and charge.

**Architecture:** Every mechanic extends what exists instead of adding a parallel path: stats are new `StatType` values summed by the existing modifier rule; types, sets, levels and costs are content fields baked into the `ContentBlob`; whether a unit may use a skill now (cooldown, item, and later binding, mana and stun) is one shared check (`SkillUsability`, M1 Task 3) that the swing start (`SkillExecutionSystem`), autobattle and manual use all call, so each later milestone adds its condition in one place; projectiles are entities moved by velocity like units; area hits widen `SkillHits`' target list. The two largest files, `CharacterDecisionSystem` (1032 lines) and `SaveLoader` (1008 lines), are split first, since nearly every milestone adds to them.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics 6.6, Burst, Collections, URP 2D, VContainer 1.19, uGUI, Unity Test Framework (EditMode; PlayMode smoke, screenshot tour and rendered performance tests through `tools/run-editmode-tests.ps1`); art (projectiles, icons): Python 3 + Pillow in the cloud (`/mnt/project-files/art/`, skill `pit-pixel-art`).

**Spec:** `docs/design/` — combat.md (hits and damage, planned magic attack and magic defense, bows, taunt, control effects), skills.md (planned mana and toggles, exclusive buffs, skill levels, weapon skills, skill upgrades, two attacks, new skills), characters-and-progression.md (planned classes, first versions of classes, Death's resurrection), items-and-enhancement.md (planned weapon and armor types, armor sets). Rules: `CLAUDE.md`, `docs/architecture/dots-guidelines.md` and its topic files. Roadmap: `docs/plans/roadmap.md`, "Plan 06".

**Decisions taken for this plan (Yura, 2026-12-20, in the plan thread):**

1. Milestone order: left to the builder, by what the code needs first (the order below).
2. Weapon types: one-handed sword, two-handed sword, one-handed axe, two-handed axe, spear, shield, physical bow, magic bow, one-handed staff, two-handed staff, the healer's one-handed wand; no dagger or mace yet; the type decides one or two hands.
3. Armor type: helmet, armor, gloves and boots carry one; the body armor decides the skills; cloak, jewelry and shield carry none. **Armor sets** with bonuses for the full set and for part of it, so sets can be combined (named sets in content, Yura chose them over "any full set of one type").
4. Armor gives physical defense, jewelry magic defense.
5. A magic bow's basic shot is physical; magic bows carry more magic attack than physical bows.
6. First versions of the archer, the elemental mage and the healer, hired in the tavern (Yura first agreed to debug-panel-only stubs, then asked for them in the tavern at once), under the planned classes' keys so Plan 07 reworks them in place; mechanics also go onto existing content (a bow the warrior can wear, a resurrection scroll, a bandit archer).
7. Art in this plan is minimal: projectiles and icons. Weapon and armor looks on the character come with the classes (Plan 07).
8. Every class has mana; the basic attack is free; enemies have no mana.
9. HP and mana regenerate always, in combat too (Yura's example: 1% of max every 5 s).
10. Skills have levels and are raised (Yura: they must be upgradable); the exclusive buffs' priority is the skill level.
11. Levels are raised like learning: per-level needs (character level, gold, sometimes a book) and per-level values in the skill asset.
12. The tank holds enemies with a taunt (not a threat table).
13. Resurrection: a skill and a scroll on a dead group member's body in the same location; it rises there with part of its HP; autobattle uses it when looped; Rejoin unchanged.

**Out of this plan:** the eight real classes and their skills (Plan 07); gear across ranks, recipe unlocks, ore and coal sources (Plan 08); block, parry and counter (with the tank in Plan 07, or later); damage types and monster tiers, accuracy and dodge, life steal, temperament and leash (stay planned); weapon and armor looks on characters (Plan 07). No balancing: the numbers of new content are placeholders (Yura, 2026-12-20), and no balance report runs (Yura, 2026-12-07).

**Where it runs:** code tasks on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session, which only coordinates (`docs/process.md`): per task a fresh implementer subagent, the reviewers of the task's `**Reviewers:**` line, fixes, one commit, a short report in Russian with `Скиллы: …`, `Ревьюеры: …` and the Warsaw time; Yura's go once per milestone, before its PR merges. Art (projectile sprites, icons) is drawn in the cloud and imported by the PC session (the art flow, `docs/process.md`).

**Milestones (one branch and PR to `main` each; each PR's last change updates this plan's Status line, `docs/plans/roadmap.md` and the design README's state paragraph):**

| Milestone | What Yura sees |
|---|---|
| M1 — preparation | Nothing changes in play; all tests green. `CharacterDecisionSystem` and `SaveLoader` split into parts; one skill usability check |
| M2 — weapon and armor types, magic attack, sets | Items show their weapon or armor type; a warrior skill tied to swords is greyed out and not used with an axe; the stats window shows magic attack and magic defense; jewelry gives magic defense; wearing two pieces of a set shows its partial bonus, four the full one |
| M3 — skill levels and exclusive buffs | The skills window raises a skill's level for gold and a level (a book for some); the warrior's skills hit harder by level; a stronger buff replaces a weaker one of its group, a weaker one is refused |
| M4 — mana | A mana bar under the HP bar; skills cost mana; HP and mana come back over time; a mana potion; a warrior toggle stance that drains mana and switches off when it runs out |
| M5 — projectiles and bows | A bow any character can wear: its basic attack shoots arrows; the archer's first version (tavern) with one bow skill; a bandit archer among the enemies; a magic bow with a magic skill on the archer's first version |
| M6 — area and multi-hit attacks | Whirlwind hits every enemy around the warrior; a skill that hits twice; a passive that upgrades one skill (more hits or a wider area); an area spell or the ice spikes on the elemental mage's first version |
| M7 — taunt and resurrection | A warrior taunt that turns nearby enemies on it; the healer's first version and a resurrection scroll that raise a dead member where it lies; autobattle using both |
| M8 — stun, knockback and charge | A skill that stuns, one that knocks back, the warrior's charge between its minimum and maximum range; a boss that can't be stunned forever |

## Global Constraints

- Everything in the Global Constraints of the earlier plans still holds: English only, DI, `static` only when required, naming, SOLID, determinism through `SimRandom` only, presentation and UI never write components, structural changes through an ECB, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor unless he says it is free, asset changes through a throwaway batchmode `-executeMethod` script with the editor closed (deleted afterwards).
- **Every new number is content or config,** never code: weapon and armor types, set bonuses, skill levels and their needs, mana costs, regeneration (`CombatRules`), projectile speeds, area radii, taunt, stun and knockback durations, `StunImmunityTicks`. Numbers of new content are placeholders; no balancing, no balance report.
- **Old saves stay valid:** a save from before a milestone loads with its new fields at their defaults (skills at level 1, full mana, no toggles on), with no warning where the default is the natural one. Shipped content is never renamed; the equipment layout only grows by appending.
- **Every mechanic ships with real content that uses it** (Yura, 2026-12-20): a skill, an item or an enemy that can be tried in play, on the existing content or a class's first version (hired in the tavern, not a starter class yet).
- **Free movement:** projectiles, knockback and charge set velocities, never positions (`CLAUDE.md` rule 6); ranges are edge distances.
- **Performance ceilings stay:** the simulation tick under its ceiling in the stress tests and the rendered ceilings in `docs/architecture/measurements.md`; M5 and M6 add a stress case with projectiles and area hits in a crowd.
- **One place per rule:** whether a skill may be used now is decided only by `SkillUsability` (from M1 Task 3); its damage only by `SkillHits` and the damage formula's rules singleton.

## Review Focus

1. **A refactor that changes behavior (M1):** a decision or a load that differs from `main` in any case the tests don't name. → every existing test passes unchanged in Tasks 1–3 (moved, never edited, except namespaces), and Task 3 adds `Usability_SameRefusals_AsBefore` over each `SkillUseResult`.
2. **A skill that autobattle loops but the swing start refuses** (wrong weapon, no mana, a stunned unit, a level not learned): the character must not stand still trying it every decision. → from M2 on, each milestone's tests include `Autobattle_SkipsUnusableLoopedSkill_UsesNext` for its new refusal.
3. **An old save** (no skill levels, no mana, no toggles, items without types): it loads with defaults and no lost items. → each milestone that adds a saved field adds its `OldSave_…` test.
4. **A target that dies, leaves or is raised mid-flight or mid-effect** (an arrow in the air, a taunt's source dying, a body raised by two healers in the same tick): no hit on the dead, no stuck enemy, one rise. → named in M5, M7 and M8 when they are detailed.
5. **Stacking with existing rules:** a set bonus with enhancement, an exclusive buff with the refresh rule, a toggle with death and Recall, a stun with a swing in progress. → named in M2, M3, M4 and M8 when they are detailed.

---

## M1 — preparation (detailed)

Pure refactors: no rule, content or save format changes; every existing test passes unchanged. They make room for the milestones that follow.

### Task 1: split `SaveLoader` into restorers over one load context

**Reviewers:** architecture
**Read:** design README section 5 (Saving); guidelines saving, structure, items, locations-and-groups, testing

**Files:**
- Create: `Assets/_Pit/Scripts/Save/Load/LoadContext.cs` — the shared state and helpers now in `LoadPass`: the `EntityManager`, the ECB, the warnings, the instance and id maps (`_instances`, `_usedInstances`, `_loadedIds`, `_characters`, `_toStash`; the groups' map stays private to `GroupRestorer`, its only user), `TryReadStack`, `ResolveInstance`, `MoveToStash`, `TryMarkLoaded`, `Warn`, the singleton getters.
- Create: `Assets/_Pit/Scripts/Save/Load/CharacterRestorer.cs` (character, appearance, learned skills, inventory, equipment, skill bar, cooldowns), `StashRestorer.cs` (stash, buyback), `QuestRestorer.cs`, `GroupRestorer.cs` (groups, names, fallen members, the observed group).
- Modify: `Assets/_Pit/Scripts/Save/SaveLoader.cs` — keeps `Load(World, SaveGame)` and the order of `Run` (player, instances, characters, stash, buyback, quests, groups, ids), now calling the restorers.
- Test: `Assets/_Pit/Tests/EditMode/Save/SaveLoaderTests.cs` unchanged.

- [ ] **Step 1:** Run `SaveLoaderTests` and the save round-trip tests on `main`; note the count (all green).
- [ ] **Step 2:** Move the code into the files above. Each restorer is a `sealed class` constructed with the `LoadContext` (no statics); `SaveLoader` builds them per load. Methods move as they are; only their access to shared state goes through the context.
- [ ] **Step 3:** Run the same tests: the same count, all green, none edited. Run `tools/format.ps1`; `console get` shows no new warnings (PIT0001–PIT0005 included).
- [ ] **Step 4:** Update `guidelines/saving.md` where it names `SaveLoader`'s structure (one line: where a new saved field's restore goes). Commit `refactor: split SaveLoader into restorers over one load context`.

### Task 2: split `CharacterDecisionSystem` into its parts

**Reviewers:** architecture, performance (no design: a pure refactor changes no rule)
**Read:** design combat.md (Autobattle), skills.md (The skill bar); guidelines movement, systems, tick, locations-and-groups, requests, testing

**Files:**
- Create in `Assets/_Pit/Scripts/Sim/AI/`: `DecisionContext.cs` (the nested `DecisionContext` struct, now `internal`), `AutobattleTargets.cs` (`FindReachableTarget`, `CollectCandidates`, `IsDropped`, `DropUnreachable`, `Remember`), `LoopedSkills.cs` (`TryUseLoopedSkill`, `TryUseConsumable`, `TryChooseSkillTarget`, `IsWanted`, `IsWantedByGroup`, `TryFindAllyInNeed`), `ManualOrders.cs` (`ReserveManualTarget`, `FollowManualOrder`, `TryHandUse`, `FollowMoveOrder`).
- Modify: `CharacterDecisionSystem.cs` — keeps `OnCreate`, `OnUpdate`, `Decide`, `KeepToLeader`, `ReachableLeader`, `TryFindLoot`, `IsWalkHeld`. `Engage`, which manual orders call too, is a method of `DecisionContext`; `IsLivingEnemyHere`, which only they call, goes into `ManualOrders.cs`.
- Test: the AI and integration tests unchanged.

- [ ] **Step 1:** Run the `AI`, `Combat` and `Integration` EditMode tests and `StressTests` on `main`; note the counts and the stress tick times.
- [ ] **Step 2:** Move the methods into Burst-compatible `struct`s (no managed fields), called with `ref DecisionContext` as today; the system holds them as fields built in `OnCreate`. No logic changes, no new allocations, no change of system order.
- [ ] **Step 3:** Run the same tests: the same counts, green, none edited; the stress tick time within its run-to-run noise (`measurements.md`). Format, `console get` clean.
- [ ] **Step 4:** Commit `refactor: split CharacterDecisionSystem into targets, looped skills and manual orders`.

### Task 3: one skill usability check

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Hit timing), skills.md (The skill bar); guidelines systems, tick, testing

**Interfaces:**
- Produces: `Pit.Sim.Combat.SkillUsability` (`struct`, built with `ref SystemState`, `Update(ref SystemState)`; it holds the lookups it reads, the inventories and cooldowns), method `SkillUseResult Check(Entity user, ref SkillBlob skill, ContentId itemId, BlobAssetReference<ContentBlob> content, uint tick)` returning `SkillUseResult.None` when nothing refuses the use, or today's refusal (`OnCooldown`, `InvalidTarget` for an item whose use skill is another, `NoItem`). Later milestones add their refusals here (wrong weapon or armor, not enough mana, stunned).
- As built: the item's part of `Check` is also public, `CheckItem`, since hand use asks for the item before the cooldown ("None left." wins over "Not ready yet."); `HandUseRefusal` turns the refusals into the player's words, at the click and at use.
- Consumes: `SkillCooldownEditor`, `InventorySlot`, `ContentBlob.FindItem`.

- [ ] **Step 1: Write the failing test** `SkillUsabilityTests.Usability_SameRefusals_AsBefore`: for a ready skill, a skill on cooldown, an item whose use skill is another and an item the user lacks, `Check` returns `None`, `OnCooldown`, `InvalidTarget`, `NoItem` — the same results `SkillExecutionSystem` gives today for the same cases.
- [ ] **Step 2:** Run it: it fails (no `SkillUsability`).
- [ ] **Step 3:** Implement `SkillUsability` in `Assets/_Pit/Scripts/Sim/Combat/SkillUsability.cs` from the checks now inline in `SkillExecutionSystem.Use`; `SkillExecutionSystem`, `LoopedSkills` (the autobattle's "ready" test), `ManualOrders` (hand use and the basic attack's readiness), `DecisionContext.Engage`, `ManualCommandSystem` (its `IsReady` check of hand-use requests, "Not ready yet.") and `EnemyDecisionSystem` call it instead of their own cooldown and item checks. The order of the checks stays: swinging, unknown skill, cooldown, item, then the target (`SkillHits`).
- [ ] **Step 4:** Run the new test and every test of Step 1 of Task 2: green, none edited. Format, `console get` clean.
- [ ] **Step 5:** Add one line to `guidelines/systems.md`: a new condition on using a skill goes into `SkillUsability`, never into a caller. Commit `refactor: one skill usability check for swings, autobattle and manual use`.

---

## M2 to M8 — outlines

Each is detailed with Yura before it starts (Yura, 2026-12-20): the questions below are asked then, the answers recorded in `docs/design/`, and the milestone's tasks written into this file. The task lists are a first cut.

### M2 — weapon and armor types, magic attack and magic defense, armor sets

- Tasks (first cut): (1) `WeaponType` and `ArmorType` on item content, today's `EquipmentType` (one- or two-handed weapon, shield) derived from the weapon type so `EquipmentFit` and old saves keep working, bake checks; the shipped items get their types. (2) Skill content ties a skill to weapon types and an armor type; `SkillUsability` refuses it otherwise; the skills window and the bar dim it with a reason; autobattle skips it. (3) `MagicAttack` and `MagicDefense` stats, damage from two attack percents with each part cut by its own defense (`SkillHits`/damage rules), the stats window rows, jewelry's magic defense. (4) `SetAsset` with piece-count bonuses as equipment modifiers, the item tooltip lists the set and its reached steps; an iron set from the shipped iron and leather pieces (or a new one).
- Real content: the warrior's skills tied to its weapon types (Whirlwind to swords and axes, say); a set; jewelry with magic defense.
- To ask: whether armor scrolls still enhance the shield (now a weapon type); which shipped items get which types (cloth = robe?, leather = light, iron = heavy); the warrior's weapon and armor lists now (Plan 07 reworks it); whether a two-handed axe is `great_axe`; how a bound skill shows when unusable (dimmed with a tooltip reason, proposed); the set's look in the tooltip; whether the shield's absence also blocks a skill (the tank's, later); which words win on a slot whose weapon is wrong and which also cools down (proposed: the weapon, as "None left." does, since waiting doesn't help).
- From M1: the UI can't build `SkillUsability`, so the weapon and armor condition is a readonly rule struct over the values it needs that `SkillUsability.Check`, the bar and the skills window all call (`guidelines/systems.md`); a stress case with full looped skill bars, some of them consumables, since `Check` runs once per looped slot and the stress tanks have two skills each.

### M3 — skill levels and exclusive buffs

- Tasks (first cut): (1) per-level values and needs in skill content, `SkillLevel` on known skills, saved; level 1 on learning and for old saves; damage, cooldown, effect and heal read the level's values. (2) A raise-level request and its rules (the same places and refusals as learning: dead, gold, book, level); the skills window's raise button and the next level's needs in the tooltip. (3) Exclusive buff groups: `ExclusiveGroup` on effect content, priority from the skill's level (a consumable's from its item), replace or refuse; autobattle doesn't loop a buff that would be refused.
- Real content: the warrior's skills with 3–5 levels each (placeholder numbers); Battle cry and the rage potion in one exclusive group.
- To ask: the maximum level and whether it differs per skill; whether passives raise their modifiers per level; whether a raised skill needs the class's `Learnable` list again; what a weaker buff's refusal shows (a message, a dimmed slot); the priority of an enemy's buff.

### M4 — mana, regeneration and toggles

- Tasks (first cut): (1) `MaxMana`, `Mana`, `HpRegen`, `ManaRegen` stats; regeneration on the tick clock from `CombatRules` plus stats; full mana on arrival, after Rejoin and after a load. (2) Mana costs per skill level; `SkillUsability` refuses without mana; the mana bar on the group panel and over the unit; a mana potion. (3) Toggle skills: on and off by hand (never by the AI), mana per second, mutually exclusive groups, off on death, Recall, no mana and in the hub (drains nothing there), saved or not (to ask).
- Real content: mana costs on the warrior's skills; a mana potion in the shop; a warrior toggle stance (or two exclusive stances).
- To ask: the bar's colors and where it shows; whether regeneration runs in the hub too and at the same rate; whether toggles survive a save; the first stances' effects.
- From M1: switching a toggle off must not go through `SkillUsability`'s mana refusal.

### M5 — projectiles and bows

- Tasks (first cut): (1) a projectile entity (velocity, target, owner, skill), launched at the impact, hit checked on arrival; the open bow questions of the design README answered first. (2) A bow overrides its holder's basic attack with a shot (a bow skill on the weapon item); the AI stays in shot range. (3) The projectile view (sprite, rotation) and its pool; a stress case with many arrows. (4) The archer's first version (class asset `archer`, in the tavern, not a starter), a bow skill, the magic bow and a magic skill; the bandit archer enemy with its own loot table.
- To ask (design README section 6, Bows): the arrow's speed, whether it follows its target, what a miss means, what is checked again on arrival; whether enemies' arrows can be dodged by walking (no, if it follows); the bandit archer's look (an art task) and where it spawns.

### M6 — area and multi-hit attacks, skill upgrades

- Tasks (first cut): (1) area targets in `SkillHits`: around the user or around the target, with a radius and an optional cap on targets, walls blocking as for group skills. (2) Multi-hit: a hit count with an interval, each hit rolled on its own. (3) Upgrade passives: a passive that names an active skill and adds hits, radius or damage percent to it. (4) The elemental mage's first version (in the tavern) with an area spell, or the ice spikes on projectiles.
- Real content: Whirlwind made an area attack around the warrior (its description already promises it); a two-hit skill; one upgrade passive.
- To ask: the area shapes needed (circle around the user, around the target; a cone?), whether area hits can crit and show one number each, whether the ice spikes come here or with the mage in Plan 07.

### M7 — taunt and resurrection

- Tasks (first cut): (1) the taunt effect (combat, planned taunt): the enemy's target is the source while it lasts and the source is alive there; a taunt skill on the warrior (the tank comes in Plan 07). (2) Resurrection: a skill and a scroll that target a body (`FallenBody`) in range; the member rises in place with the skill's HP share, as a living group member; autobattle uses it when looped (which body first). (3) The healer's first version (class `healer`, in the tavern) with a heal and the resurrection.
- To ask: taunt's range, duration, whether it always lands; what a taunted enemy does when the taunter is out of its aggro range or can't be reached (proposed: the usual nearest-target rule until the taunt ends); whether a taunt wakes a passive enemy once temperament exists; who autobattle raises first; whether a raised member keeps its Rejoin wait; whether enemies can attack a character during the rise; the scroll's price and source.

### M8 — stun, knockback and charge

- Tasks (first cut): (1) the stun state (combat, planned control effects) with `StunImmunityTicks`; `SkillUsability` refuses while stunned, a swing in progress is wasted. (2) Knockback as a velocity state for a short time. (3) Charge: `MinRange`, a rush speed field, the hit on arrival; autobattle uses it in its distance band. (4) Bleeding, poison and burning effects as plain damage over time on one skill or weapon each (optional, to ask).
- Real content: the warrior's charge with a stun chance; a knockback skill; a strong enemy (the rat king) that stuns.
- To ask: whether stun and knockback show on the unit (an icon, a sound later); the immunity's length; whether the damage-over-time effects come here or with the classes; which words win for a stunned character with none of the item left.
- From M1: enemies go through the same `SkillUsability.Check`.
