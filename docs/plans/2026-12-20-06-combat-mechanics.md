# Plan 06 — combat mechanics: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-20, plan PR #61, with M6 and M8). M1 done (2026-12-20, PR #62). M2 detailed with Yura (2026-12-20) and done (2026-12-21, PR #63). M3 detailed with Yura (2026-12-21) and done (2026-12-22, PR #66). M4 detailed with Yura and done (2026-12-22, PR #68). M5 detailed with Yura (2026-12-22) and done (2026-12-23, PR #75). M6 detailed with Yura and done (2026-12-23, PR #76). M7 detailed with Yura and done (2026-12-23, PR #82). M8 detailed with Yura and done (2026-12-24, PR #91). All milestones done; the whole-`main` review is next. M6's skill upgrades and M8 (stun, knockback, charge) come from the roadmap's candidate list, not from this thread's answers: Yura's approval of the plan confirms them.

**Goal:** The combat mechanics the classes of Plan 07 need, each tried in play on first versions of classes or the existing content: weapon and armor types with the skills tied to them, magic attack and magic defense, armor sets, skill levels, exclusive buffs, mana with regeneration and toggles, projectiles and bows, area and multi-hit attacks with skill upgrades, taunt, resurrection, and stun, knockback and charge.

**Architecture:** Every mechanic extends what exists instead of adding a parallel path: stats are new `StatType` values summed by the existing modifier rule; types, sets, levels and costs are content fields baked into the `ContentBlob`; whether a unit may use a skill now (cooldown, item, and later binding, mana and stun) is one shared check (`SkillUsability`, M1 Task 3) that the swing start (`SkillExecutionSystem`), autobattle and manual use all call, so each later milestone adds its condition in one place; projectiles are entities moved by velocity like units; area hits widen `SkillHits`' target list. The two largest files, `CharacterDecisionSystem` (1032 lines) and `SaveLoader` (1008 lines), are split first, since nearly every milestone adds to them.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics 6.6, Burst, Collections, URP 2D, VContainer 1.19, uGUI, Unity Test Framework (EditMode; PlayMode smoke, screenshot tour and rendered performance tests through `tools/run-editmode-tests.ps1`); art (projectiles, icons): Python 3 + Pillow in the cloud (`art/`, `docs/architecture/art-pipeline.md`, skill `pit-pixel-art`).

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
| M2 — weapon and armor types, magic attack, sets | Items show their weapon or armor type; a warrior skill tied to swords and axes (Whirlwind) is greyed out and not used with no weapon or a shield alone; Toughness gives nothing without heavy body armor (the new `iron_armor`); the stats window shows magic attack and magic defense; jewelry gives magic defense; wearing two pieces of a set shows its partial bonus, four the full one |
| M3 — skill levels and exclusive buffs | The skills window raises a skill's level for gold and a level (a book for some); the warrior's skills hit harder by level; a stronger buff replaces a weaker one of its group, a weaker one is refused |
| M4 — mana | Mana bars on the bottom bar and the group panel; skills cost mana; HP and mana come back over time; a mana potion; two warrior stances (toggles) that drain mana, fall asleep without it and wake by themselves |
| M5 — projectiles and bows | A bow any character can wear: its basic attack shoots arrows; the archer's first version (tavern) with one bow skill; a bandit archer among the enemies; a magic bow with a magic skill on the archer's first version; an enemy that is hit goes for its attacker from any distance |
| M6 — area and multi-hit attacks | New warrior skills that hit everyone around and everyone in front; a skill that hits twice; passives that upgrade one skill (more hits, a wider area); the elemental mage's first version with a Fireball that bursts; area skills aimed with the mouse |
| M7 — taunt and resurrection | A warrior taunt that turns nearby enemies on it; the healer's first version and a resurrection scroll that raise a dead member where it lies; autobattle using both |
| M8 — stun, knockback and charge | A skill that stuns, one that knocks back, the warrior's charge between its minimum and maximum range; a boss that can't be stunned |

## Global Constraints

- Everything in the Global Constraints of the earlier plans still holds: English only, DI, `static` only when required, naming, SOLID, determinism through `SimRandom` only, presentation and UI never write components, structural changes through an ECB, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor unless he says it is free, asset changes through a throwaway batchmode `-executeMethod` script with the editor closed (deleted afterwards).
- **Every new number is content or config,** never code: weapon and armor types, set bonuses, skill levels and their needs, mana costs, regeneration (`StatRules`, `RegenRules`), projectile speeds, area radii, taunt and stun durations, knockback distances. Numbers of new content are placeholders; no balancing, no balance report.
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

## M2 — weapon and armor types, magic attack and magic defense, armor sets (detailed)

Branch `plan06-m2-types-magic-sets`. Yura's answers (2026-12-20, M2 thread), recorded in `docs/design/` by the task that builds each:

1. Shipped types: `rusty_sword`, `iron_sword`, `long_sword` one-handed sword; `great_axe` two-handed axe; `wooden_shield` shield; `cloth_hood`, `cloth_armor`, `cloth_gloves`, `cloth_boots` robe; `leather_cap` light; `iron_helmet` heavy; `cloth_cloak` none.
2. A new light body armor `leather_armor` (rank 0, general store), drawn for now as the cloth armor's look tinted (`GearLook.Tint`); its own sprite later. The warrior's starting armor becomes it (characters in a save keep their gear).
3. Armor scrolls still enhance the shield (`EquipmentFit.ScrollCategoryOf` unchanged).
4. A skill may need one of several weapon types; the skill's tooltip says what it needs. **Active skills need only a weapon type** (Yura, 2026-12-21), never an armor type.
5. Passives are bound too, to weapon types and/or armor types (Yura, 2026-12-21): Toughness needs heavy armor (its description says so).
6. An unusable skill says only "Requirements not met." (at a hand use). **A skill that can't be used now for any reason** (a requirement, no item left; later no mana or stunned; the cooldown keeps its own sweep) is dimmed on the bar and in the skills window, its icon darkened like Yura's reference (2026-12-21).
7. Magic damage is tried with a new, mechanically simple skill: a melee strike scaled by magic attack and timed by cast speed (**[builder]** the rat king's `spark_strike`, so worn magic defense matters in play), and a necklace with magic defense.
8. The stats window says "Physical attack", "Physical defense", "Magic attack", "Magic defense".
9. The first set is the cloth set of the four cloth pieces, with a 2-piece and a 4-piece step. Set bonuses exist only on armor pieces: helmet, armor, gloves, boots (Yura, 2026-12-21).
10. The item card and tooltip follow Yura's reference (a Lineage 2 style card): the set's pieces listed (worn ones bright), its steps ("2 pieces: …", reached ones bright); the name and the type lines restyled.

**[builder]** calls: the spear takes two hands (no spear ships yet); a skill's requirement is "any of its weapon types" and "any of its armor types", not "a sword and a shield" (added when a skill needs it); the basic attack, consumables' use skills, enemies' skills and passives that change slots (`AllowsDualWield`, `InventorySlotBonus`) take no requirement (bake refuses it); the check order is requirements, cooldown, item; no saved field changes (types, sets and stats are content or derived), so no `OldSave_…` test.

### Task 1: weapon and armor types on items

**Reviewers:** architecture, design
**Read:** design items-and-enhancement.md (Item model, Equipment slots), characters-and-progression.md (Planned classes); guidelines content, items, testing

**Files:**
- Create: `Assets/_Pit/Scripts/Sim/Content/WeaponType.cs`, `ArmorType.cs`.
- Modify: `ContentAssets/ItemAsset.cs`, `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs` (`ItemBlob.Weapon`, `ItemBlob.Armor`), `ContentBlobBuilder.cs` (checks), `Authoring/ContentAssetConverter.cs`, `Sim/Items/EquipmentFit.cs`.
- Content: the shipped items' types (answer 1), `leather_armor.asset` (light, `Defense` and `MaxHp` a bit over `cloth_armor`'s, price likewise, the cloth armor's `Look` with a leather-brown `Tint`, the cloth armor's icon until Task 7 (done in Task 7)), the general store sells it, `warrior.asset` `StartingGear` = `leather_armor`.
- Test: `Tests/EditMode/Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `Tests/EditMode/Items/EquipmentTests.cs`.

**Interfaces:**
- Produces: `[Flags] enum WeaponType { None = 0, OneHandedSword = 1, TwoHandedSword = 2, OneHandedAxe = 4, TwoHandedAxe = 8, Spear = 16, Shield = 32, PhysicalBow = 64, MagicBow = 128, OneHandedStaff = 256, TwoHandedStaff = 512, Wand = 1024 }` and `[Flags] enum ArmorType { None = 0, Robe = 1, Light = 2, Heavy = 4 }` in `Pit.Sim.Content` (values saved in assets: never renumbered; an item holds one bit, a skill in Task 2 any combination). `EquipmentFit.EquipmentTypeOf(WeaponType weapon)` → `OneHandedWeapon` (one-handed sword, one-handed axe, one-handed staff, wand), `TwoHandedWeapon` (two-handed sword, two-handed axe, spear, both bows, two-handed staff), `Shield`, `None` for none or several bits. `ItemBlob.Weapon`, `ItemBlob.Armor`.

- [ ] **Step 1: Write the failing tests:** `EquipmentTests.EquipmentTypeOf_EachWeaponType_TakesItsHands` (all eleven, plus None and two bits → None); `ContentBlobTests.Build_WeaponItem_EquipmentDisagreesWithType_Throws` (a `OneHandedWeapon` item of type `TwoHandedAxe`), `Build_WeaponOrShieldWithoutWeaponType_Throws`, `Build_WeaponTypeOnNonWeapon_Throws`, `Build_ArmorTypeOutsideHelmetArmorGlovesBoots_Throws` (a cloak, a ring, a shield), `Build_TypeWithSeveralBits_Throws`, `Build_ItemTypes_Baked`; `ItemContentTests` asserts every shipped weapon, shield, helmet, armor, gloves and boots has its type and the warrior starts in `leather_armor`.
- [ ] **Step 2:** Run them: they fail (no types).
- [ ] **Step 3:** Implement: the fields, the converter, the bake checks (the item's `Equipment` stays authored; a weapon's must equal `EquipmentTypeOf(Weapon)`), the content above. `EquipmentType` and the slot rules are untouched.
- [ ] **Step 4:** Run the new tests and the `Content`, `Items`, `Save` and `Roster` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/items-and-enhancement.md`: the planned weapon and armor types become built (the shipped items' types, the spear's hands as a builder call, the shield and armor scrolls, `leather_armor`); `characters-and-progression.md`: the warrior's starting armor. Commit `feat: weapon and armor types on items`.

### Task 2: skills tied to weapon and armor types

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Planned: weapon skills, The skill bar), combat.md (Autobattle), characters-and-progression.md (Planned classes); guidelines systems, content, tick, testing, performance-tests

**Files:**
- Create: `Assets/_Pit/Scripts/Sim/Skills/SkillRequirements.cs`.
- Modify: `SkillAsset.cs`, `ContentDefinitions.cs`, `ContentBlob.cs` (`SkillBlob.Weapons`, `SkillBlob.Armors`), `ContentBlobBuilder.cs`, `ContentAssetConverter.cs`, `Sim/Units/UnitComponents.cs` (`SkillUseResult.RequirementsNotMet = 70`), `Sim/Combat/SkillUsability.cs`, `Sim/AI/HandUseRefusal.cs`, `Sim/Items/ApplyPermanentStatsSystem.cs`.
- Content: `whirlwind` → one- and two-handed swords and axes; `toughness` → heavy armor, its description "Passively raises maximum health while heavy armor is worn."
- Test: `Tests/EditMode/Skills/SkillRequirementsTests.cs` (new), `Combat/SkillUsabilityTests.cs`, `Items/EquipmentTests.cs` (the stats rebuild), the `AI/` autobattle tests, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `Performance/StressTests.cs`.

**Interfaces:**
- Consumes: Task 1's `WeaponType`, `ArmorType`, `ItemBlob.Weapon`, `ItemBlob.Armor`.
- Produces: `struct GearTypes { public WeaponType Held; public ArmorType Worn; }` (both hands' weapon types or'ed; the body armor's type) and `struct SkillRequirements` (`default(SkillRequirements)` is enough) with `GearTypes GearOf(DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content)` (slots by `EquipmentLayout`) and `bool AreMet(ref SkillBlob skill, GearTypes gear)` (no weapon bits, or one held; no armor bits, or the worn one among them). The UI (Task 3) calls the same two methods. `SkillUsability.Check` returns `RequirementsNotMet` before `OnCooldown`; a unit without equipment (an enemy) has empty gear.

- [ ] **Step 1: Write the failing tests:** `SkillRequirementsTests`: `AreMet_NoRequirement_True`, `AreMet_WeaponInEitherHand_True` (a sword in the off hand), `AreMet_OtherWeapon_False`, `AreMet_ArmorCountsBodyPieceOnly` (heavy helmet, robe armor → heavy unmet); `SkillUsabilityTests.Check_RequirementsNotMet_BeforeCooldown`; `EquipmentTests.BoundPassive_GivesNothingWithoutItsArmor` and `BoundPassive_ReturnsWhenArmorPutOn`; `Autobattle_SkipsUnusableLoopedSkill_UsesNext` (Whirlwind looped first on a warrior holding no weapon: the next looped skill is used, and the warrior never stands trying Whirlwind); `HandUse_RequirementsNotMet_SaysSo` ("Requirements not met."); bake: `Build_RequirementOnBasicAttack_Throws`, `…OnConsumableUseSkill_Throws`, `…OnEnemySkill_Throws`, `…OnDualWieldOrSlotPassive_Throws`, `Build_ArmorRequirementOnActiveSkill_Throws`, `Build_SkillRequirements_Baked`; `ItemContentTests` asserts the two skills' requirements.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement: the fields (`[Flags]` fields show as a multi-choice in the inspector), the bake checks, `SkillRequirements`, `SkillUsability` (a read-only `BufferLookup<EquipmentSlot>`), `HandUseRefusal`'s words, and `ApplyPermanentStatsSystem` adding a known passive's modifiers only when `AreMet` (its gear computed once per character; equipment changes already raise `PermanentStatsChanged`). The content above.
- [ ] **Step 4:** Add `StressTests.BigField_FullLoopedBars_TickUnderCeiling`: the big field's four groups with every character's bar full of looped skills (two of them consumables, one with an unmet requirement), under the existing tick ceiling. Run the new tests and the `AI`, `Combat`, `Skills`, `Items`, `Integration` tests and `StressTests` (through `tools/run-editmode-tests.ps1` if the editor is closed, else listed as pending): green, the tick within its noise. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/skills.md` (weapon skills built: any of the listed types, either hand, body armor, passives bound, what takes no requirement, "Requirements not met.", the check order) and `guidelines/systems.md` (the requirement is `SkillRequirements`, called by `SkillUsability`, the stats rebuild and the UI). Commit `feat: skills tied to weapon and armor types`.

### Task 3: unusable skills dimmed, requirements in the skill tooltip

**Reviewers:** architecture, ui, design
**Read:** design interface-bars-and-panels.md (The bottom bar), interface-character-windows.md (Skills), skills.md (Planned: weapon skills); guidelines structure, testing; architecture presentation-ui-framework.md, presentation-character-windows.md

**Files:**
- Modify: `UI/BottomBar/BottomBarReader.cs` (`CanBeUsed` also asks `SkillRequirements`), `UI/Skills/SkillsReader.cs`, `SkillsSnapshot.cs`, the skills window's icon view (a known skill that can't be used now, for the same reasons the bar dims a slot, has its icon darkened; one shared art look for a dimmed skill icon on the bar and in the window, per Yura's reference), `UI/Common/SkillTooltip.cs` and `ContentFacts.cs` (the requirement lines), (unmet lines in the existing `UiConfig.WarningColor`).
- Test: `Tests/EditMode/UI/BottomBarReaderTests.cs`, `SkillsControllerTests.cs` or `SkillsViewTests.cs`, `ContentFactsTests.cs`.

**Interfaces:**
- Consumes: Task 2's `SkillRequirements.GearOf`, `AreMet`, `SkillBlob.Weapons`, `SkillBlob.Armors`.
- Produces: a skill tooltip with a line `Weapon: sword, axe` and/or `Armor: light, heavy` under its description: a weapon family is named once when both its one- and two-handed types are listed (sword, axe, staff), else by the type's full name ("one-handed sword", "spear", "shield", "physical bow", "magic bow", "wand"); a line the selected character does not meet now is in `UiConfig.WarningColor`.
- As built: the skill tooltip's order is the description, then what the skill gives, then the requirement lines (Yura, 2026-12-21).

- Note from Task 2's review: `BottomBarController` sends a cooling slot to the simulation only when it can't be used, so once `CanBeUsed` asks the requirements a cooling slot whose requirements are unmet shows no cooldown message, like a consumable with none left; `interface-bars-and-panels.md` says so next to the consumable case.
- [ ] **Step 1: Write the failing tests:** `BottomBarReaderTests.Slot_RequirementsNotMet_Dimmed` (and lit again when a sword is put on); `SkillsControllerTests.KnownSkill_RequirementsNotMet_Dimmed` (an active one, and a passive whose armor is not worn), `KnownConsumableSkill_NoItem_Dimmed` if the window lists such a skill; `ContentFactsTests.Requirements_FamiliesNamedOnce` (Whirlwind → "Weapon: sword, axe"), `Requirements_ArmorLine` (Toughness → "Armor: heavy"), `Requirements_Unmet_InWarningColor`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above; the readers read the equipment buffer read-only, allocate nothing once warm, and walk only when they walk today (the roster's walk marks an equipment change).
- [ ] **Step 4:** Run the `UI` tests: green. Format, `console get` clean. The screenshot tour shows the skills window (pending if the editor is open).
- [ ] **Step 5:** `docs/design/interface-bars-and-panels.md` and `interface-character-windows.md`: a skill whose requirements are unmet is dimmed on the bar and in the skills window; its tooltip's requirement lines. Commit `feat: unusable skills dimmed, requirements in the skill tooltip`.

### Task 4: magic attack and magic defense

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Hits and damage, planned magic attack and magic defense, Critical hits), skills.md (Planned: skill damage from two attacks), items-and-enhancement.md (Base defense); guidelines systems, content, testing

**Files:**
- Modify: `Sim/Stats/StatType.cs` (`MagicAttack = 130`, `MagicDefense = 140`), `StatBlock.cs` (two fields appended, `Get`, `Set`, `Equals`, `GetHashCode`), `StatRules.cs`, `LevelingRules.cs`, `Sim/Combat/CombatRules.cs`, `SkillHits.cs`, `SkillAsset.cs`, `ContentDefinitions.cs`, `ContentBlob.cs` (`SkillBlob.MagicDamagePercent`), `ContentBlobBuilder.cs`, `ContentAssetConverter.cs`, the UI config's `StatLines` (renamed rows and the two new ones, with tooltips), the debug panel's stat list if it lists stats.
- Content: `spark_strike.asset` (enemy skill: `Kind` Magic, `DamagePercent` 0, `MagicDamagePercent` 100, `Range` and `ImpactTicks` as `bite`'s, a cooldown of 6 s); the rat king knows it and gets a `MagicAttack` equal to its `Attack`; `amber_necklace.asset` (`Necklace`, `MagicDefense` +3, price as `copper_ring`'s, the copper ring's icon until Task 7 (done in Task 7)), sold by the general store.
- Test: `Tests/EditMode/Combat/CombatRulesTests.cs`, `DamageAndDeathTests.cs`, `Stats/StatRulesTests.cs`, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Produces: `CombatRules.CalculateDamage(int attack, int damagePercent, int defense, int magicAttack, int magicPercent, int magicDefense)`: each part is its attack × its percent / 100 minus its defense, floored at 0; the sum is floored at `MinDamage` when either percent is above 0, else 0 (the old three-argument form is removed, its callers moved). `SkillBlob.DamagePercent` stays the physical percent (its tooltip says so).

- [ ] **Step 1: Write the failing tests:** `CombatRulesTests.Damage_TwoParts_EachCutByItsDefense` (attack 20 × 100% − defense 5 = 15, magic 10 × 50% − magic defense 2 = 3 → 18), `Damage_PartBelowItsDefense_AddsZero`, `Damage_OnlyMagic_FlooredAtMinDamage`, `Damage_NoPercents_Zero`; `DamageAndDeathTests.MagicSkill_UsesMagicAttackAndMagicDefense`; `StatRulesTests.MagicStats_SumModifiers`; `ContentBlobTests.Build_NegativeMagicDamagePercent_Throws`, `Build_MagicDamageOnFriendlySkill_Throws`; `ItemContentTests`: the rat king knows `spark_strike`, the necklace gives `MagicDefense`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above; the crit, the spread and the block stay after the sum as today (one number per hit).
- [ ] **Step 4:** Run the `Combat`, `Stats`, `Content`, `Effects`, `AI`, `Integration`, `UI` tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/combat.md` and `skills.md`: magic attack and defense built (the formula, the rat king's spark strike); `items-and-enhancement.md`: the necklace; `interface-character-windows.md`: the stats rows' names. Commit `feat: magic attack and magic defense`.

### Task 5: armor sets

**Reviewers:** architecture, design
**Read:** design items-and-enhancement.md (Planned: armor sets, Enhancement); guidelines content, items, systems, testing

**Files:**
- Create: `ContentAssets/SetAsset.cs` (`Items`, `Steps`: a list of `{ int Pieces; List<StatModifierEntry> Modifiers; }`), `Content/Sets/cloth_set.asset`.
- Modify: `ContentCatalog.cs` (the sets' list), `ContentDefinitions.cs`, `ContentBlob.cs` (`ContentBlob.Sets`, `SetBlob`, `ItemBlob.SetId`), `ContentBlobBuilder.cs`, `ContentAssetConverter.cs`, `Sim/Stats/StatModifier.cs` (`SourceSetId`), `StatModifierEditor.RemovePermanentModifiers` (also by set), `ApplyPermanentStatsSystem.cs`.
- Content: `cloth_set`: `cloth_hood`, `cloth_armor`, `cloth_gloves`, `cloth_boots`; 2 pieces: `Defense` +1; 4 pieces: `MagicDefense` +1 and `MaxHp` +10 (placeholders).
- Test: `Items/EquipmentTests.cs` (or a new `Items/SetTests.cs`), `Content/ContentBlobTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Rule: a set's items are armor pieces only (helmet, armor, gloves, boots; Yura, 2026-12-21).
- Produces: `SetBlob { ContentId Id; FixedString64Bytes Key; BlobArray<ContentId> ItemIds; BlobArray<SetStepBlob> Steps; }`, `SetStepBlob { int Pieces; BlobArray<StatModifier> Modifiers; }` (tagged `SourceSetId`), `ItemBlob.SetId` (none outside a set), `ContentBlob.FindSet(ContentId)`. The worn count is the number of distinct set items worn; every step whose `Pieces` ≤ that count adds its modifiers; an enhanced piece counts as its template.

- [ ] **Step 1: Write the failing tests:** `EquipmentTests.Set_TwoOfFour_GivesFirstStepOnly`, `Set_Full_GivesEveryStep`, `Set_EnhancedPieceCountsAsTemplate`, `Set_PieceTakenOff_StepGone`, `Set_TwoSetsCombined_EachCounts` (a test-built second set); `ContentBlobTests.Build_ItemInTwoSets_Throws`, `Build_SetStepPiecesOutOfRange_Throws` (0, more than its items, steps not ascending), `Build_Set_Baked`; `Build_SetWithNonArmorPiece_Throws` (a weapon, a cloak, a ring); `ItemContentTests`: the cloth set and its four items.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above.
- [ ] **Step 4:** Run the `Items`, `Stats`, `Content`, `Save`, `Integration` tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/items-and-enhancement.md`: armor sets built (the cloth set; partial and full steps; enhancement). Commit `feat: armor sets with partial and full bonuses`.

### Task 6: the item card and tooltip restyled, with types and sets

**Reviewers:** architecture, ui, design
**Read:** design interface-character-windows.md (Inventory: the tooltip and the card), items-and-enhancement.md (weapon and armor types, armor sets); guidelines structure, testing; architecture presentation-ui-framework.md, presentation-character-windows.md

**Files:**
- Modify: `UI/Common/ItemText.cs` (split as it grows: the set block in `ItemSetText.cs`), `ItemCard.cs`, `ItemTooltip.cs`, `UI/UiConfig.cs` (the set's lit and dim colors), the card's and the tooltip's prefabs only if the layout needs a second text (the type at the right of the name).
- Test: `Tests/EditMode/UI/ItemTooltipTests.cs`, `ItemCardTests.cs`.

**Interfaces:**
- Consumes: Task 1's `ItemBlob.Weapon`/`Armor` (through the item asset), Task 5's sets (through `SetAsset` and the reader of the selected character's worn items).

The card, after Yura's reference (layout only; our colors and font):

```
+3 Long sword                        Sword
One-handed weapon · Rank 1
Physical attack 14 (8 +6)
```

An armor piece of a set (only armor pieces have sets):

```
Cloth armor                           Robe
Armor · Rank 0
Physical defense 1
Max HP +5
Cloth set (2/4)
  Cloth hood          (worn: bright, else dim)
  Cloth armor
  Cloth gloves
  Cloth boots
2 pieces: Physical defense +1         (reached: bright, else dim)
4 pieces: Magic defense +1, Max HP +10
<description, dimmer>
Locked                                (when locked)
Price 30
Right click: equip
```

The type at the right: the armor type ("Robe", "Light", "Heavy") for an armor piece, the weapon family ("Sword", "Axe", "Spear", "Shield", "Bow", "Staff", "Wand") for a weapon; nothing for others. The `+N` moves before the name everywhere the name shows (lists too). A stat changed by enhancement shows its base and the enhancement in brackets. The short tooltip: the name line with its type, the stats, and one line "Cloth set (2/4)". The worn count is the hovered item's owner's (a stash or shop item: the selected character's).

- As built (Yura, 2026-12-21): the card's name line has no type at its right and its kind line names the type in one phrase ("One-handed sword · Rank 1", "Light helmet · Rank 0", "Robe armor · Rank 0"); the mock-ups above show the first version. The hover tooltip keeps its short type.
- As built: the stat totals keep their sign ("Physical attack +14 (8 +6)"), as the stats' lines everywhere do; the stats come in the order of `UiConfig.StatLines`; a stat only the enhancement gives has no brackets ("Max health +6", not "(0 +6)").

- [ ] **Step 1: Write the failing tests:** `ItemCardTests.Name_EnhancedPrefix` ("+3 Long sword"), `Card_TypeAtRight_ArmorAndWeapon`, `Card_EnhancedStat_ShowsBaseAndEnhancement`, `Card_SetBlock_WornPiecesAndReachedSteps`, `Tooltip_SetLine_Count`, `Card_NoSet_NoSetBlock`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement; no allocation per frame in a list row (the name stays written through `AppendName`).
- [ ] **Step 4:** Run the `UI` tests: green. Format, `console get` clean. The screenshot tour (pending if the editor is open) with a card of a set item and of an enhanced weapon; the UI reviewer gets the pictures.
- [ ] **Step 5:** `docs/design/interface-character-windows.md`: the card's and the tooltip's new layout (Yura, 2026-12-20, reference). Commit `feat: item card and tooltip with types and sets`.

### Task 7: icons of the leather armor, the iron armor and the amber necklace

**Reviewers:** design
**Read:** design items-and-enhancement.md; the art flow (`docs/process.md`); skill `pit-pixel-art`

- [ ] **Step 1:** A cloud session draws `leather_armor.png`, `iron_armor.png` and `amber_necklace.png` (32×32, the icons' style) and pushes them on `plan06-m2-types-magic-sets-art` (art flow).
- [ ] **Step 2:** The PC session merges that branch, imports them as the other item icons are imported, and points the three items' `Icon` at them (the shipped-content tests drop their temporary icon exceptions); the content tests stay green.
- [ ] **Step 3:** Commit `art: leather armor, iron armor and amber necklace icons` (the art commit and the merge, as the art flow allows).

### M2 end

The whole-PR review (architecture, design, performance, ui) on the milestone diff, its fixes as `fix: milestone review findings`; the screenshot tour attached to the PR; the Status line, `roadmap.md` and the design README's state paragraph updated last; Yura's go before merge.

---

## M3 — skill levels and exclusive buffs (detailed)

Branch `plan06-m3-skill-levels`. Yura's answers (2026-12-21, M3 thread: "по всем ок", to the builder's nine proposals), recorded in `docs/design/skills.md` with this plan and refined by the task that builds each:

1. The maximum level is per skill: the length of its level list. The warrior: Whirlwind and Battle cry 5 levels, Second wind and Toughness 3; the basic attack (Slash), Dual wield and Pack mule keep one level.
2. A level changes an attack's damage percents, a heal's percent and amount, a buff's effect strength (a percent of its effect asset's modifiers and damage per second, so one effect asset per buff; Battle cry 20/25/30/35/40% attack), a passive's modifiers (Toughness 10/15/20% max HP) and the cooldown (the same on every level for now). The duration does not change by level.
3. Learning's needs stay on the class's `Learnable` list (level 1); the needs of level 2 and up are in the skill asset. Any known skill with a next level can be raised, the starting Battle cry too; it need not be on `Learnable`.
4. The skills window: the Learn tab also lists the next level of each known skill ("Whirlwind → level 3", its needs, a Raise button); the icons of the Active and Passive tabs show the level in a corner; the tooltip says "Level 2/5", this level's values, and the next level's values and needs. A raised passive works at once; a buff already on a unit keeps its strength until it is applied again.
5. Exclusive groups hold buffs only (no debuffs). The first group: Battle cry and the rage potion; the potion counts as level 3 (its +30% attack equals Battle cry's level 3).
6. A refused weaker buff: the slot is not dimmed (dimming means requirements); used by hand, the message "A stronger effect of this kind is active.", no cooldown spent, no potion used; a group buff is used when at least one member it reaches would take it, the others keep their stronger one; autobattle skips a buff nobody would take.
7. Enemies' skills count as level 1 (enemy and character buffs never land on one unit).
8. The needs of the warrior's levels are placeholders, for example Whirlwind's levels 2–5: character level 7/9/11/13, 400/800/1500/3000 gold, a Rare spellbook for level 5.
9. M3 starts by splitting `ContentBlobBuilder` (1504 lines), a refactor.

The builder's balance note (Yura saw it, kept answer 5): Battle cry from level 4 up is stronger than the rage potion, which is then refused while the cry is on; raising the potion's level (5) or its strength keeps it useful.

**[builder]** calls: the asset keeps its fields as level 1 and adds `Raises`, the levels from 2 up, so shipped content stays valid; in the blob every level-dependent value lives only in `SkillBlob.Levels` (one place), level 1 included. Every level of a skill has the same shape as level 1 (it damages, heals or applies its effect on every level or on none; a passive's modifiers name the same stats), checked when content is baked. A passive that adds slots or allows dual wield has one level (bake). The level a use counts at is fixed when the swing starts (`Swing.Level`), so a raise mid-swing changes nothing until the next swing. A consumable's buff counts at its item's `EffectPriority` (default 1); its use skill's values are its level 1. An effect is always exclusive with itself, grouped or not: the refresh rule becomes "a new application replaces the one on the unit if its level is equal or higher" (a weaker one is refused), so a level 1 Battle cry never weakens a level 5 one. A replaced effect's modifiers go with it. Levels are saved per known skill (only those above 1); an old save loads every skill at level 1; a saved level above the skill's maximum is cut to it with a warning. Active effects are not saved (as today), so their level and strength need no save.

### Task 1: split `ContentBlobBuilder` by content area

**Reviewers:** architecture
**Read:** guidelines content, structure, testing

A pure refactor: no check, message or blob changes; every existing test passes unchanged.

**Files:**
- Modify: `Assets/_Pit/Scripts/Sim/Content/ContentBlobBuilder.cs` (keeps `Build`, its signature and the order of its steps, and the cross-area checks).
- Create, in `Sim/Content/`: one builder class per area, each a `sealed class` created by `ContentBlobBuilder` (no `static`): the classes and the look options; skills and effects (with the requirement, chance and reach checks); items, sets, shops and recipes (with the crystal checks); enemies and loot tables; locations, maps and spawn zones (the region and tight-space checks); quests. The shared key and id helpers (`KnownIds`, `CollectIds`, `SortById`, `Resolve*`, `ToFixedKey`, `RejectLongKey`, `BuildSkillIds`) move to one class of their own. Names by what they build (for example `SkillContentBuilder`, `LocationContentBuilder`, `ContentKeys`), no `Helper`/`Util`. No file over about 400 lines.
- Test: none new; `Tests/EditMode/Content/` unchanged.

- [ ] **Step 1:** Move the code area by area; `ContentBlobBuilder.Build` calls the area builders in today's order.
- [ ] **Step 2:** Run the `Content` EditMode tests and the shipped-content tests (`ItemContentTests`, the location tests): green, none edited. Format, `console get` clean (no new PIT warnings).
- [ ] **Step 3:** `guidelines/content.md` names the area builders where it names `ContentBlobBuilder`. Commit `refactor: split ContentBlobBuilder by content area`.

### Task 2: per-level values in skill content

**Reviewers:** architecture, design
**Read:** design skills.md (Kinds, Planned: skill levels), combat.md (Hits and damage); guidelines content, systems, testing

Nothing changes in play: every reader takes level 1, whose values are today's fields.

**Files:**
- Create: `ContentAssets/SkillLevelEntry.cs`.
- Modify: `ContentAssets/SkillAsset.cs` (`List<SkillLevelEntry> Raises`), `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs`, the skill builder of Task 1, `Authoring/ContentAssetConverter.cs`, and every reader of the moved fields: `SkillExecutionSystem`, `SkillHits`, `ApplyPermanentStatsSystem`, `LearnSkillSystem`, `Save/Load/CharacterRestorer.cs`, `UI/BottomBar/BottomBarReader.cs`, `UI/Common/ContentFacts.cs`.
- Test: `Tests/EditMode/Content/ContentBlobTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Produces: `SkillLevelEntry` (`[Serializable]`): `int Level` (the character's level it needs, min 1), `int GoldCost`, `ItemAsset? Book`, `int CooldownTicks`, `int DamagePercent`, `int MagicDamagePercent`, `int HealPercent`, `int HealAmount`, `int EffectPowerPercent = 100`, `List<StatModifierEntry> PassiveModifiers`.
- Produces: `struct SkillLevelBlob { int CooldownTicks; int DamagePercent; int MagicDamagePercent; int HealPercent; int HealAmount; int EffectPowerPercent; BlobArray<StatModifier> PassiveModifiers; SkillNeedsBlob Needs; bool Heals; bool Damages; }` and `struct SkillNeedsBlob { int Level; int GoldCost; ContentId BookItemId; }` (level 1's needs are empty: learning's are on the class). `SkillBlob` loses `CooldownTicks`, `DamagePercent`, `MagicDamagePercent`, `HealPercent`, `HealAmount`, `PassiveModifiers` and gains `BlobArray<SkillLevelBlob> Levels` (index 0 = level 1, built from the asset's own fields with `EffectPowerPercent` 100), `int MaxLevel => Levels.Length`, `ref SkillLevelBlob AtLevel(int level)` (clamped to 1…MaxLevel); `Heals` and `Damages` stay on `SkillBlob`, read from level 1. `LearnableSkillBlob` keeps its fields (no need to share the type).

- [ ] **Step 1: Write the failing tests:** `ContentBlobTests.Build_SkillWithoutRaises_OneLevelFromItsFields`, `Build_SkillRaises_LevelsInOrder` (values and needs of levels 2 and 3), `Build_RaiseChangesShape_Throws` (damage on level 1 and none on level 2; a heal added; an effect power of 0 on a skill with an effect; a passive modifier on another stat), `Build_RaiseNegativeValue_Throws`, `Build_RaiseNeedsLevelBelowPrevious_Throws` (needs never go down: level 3 needs a character level ≥ level 2's), `Build_RaiseBookNotABook_Throws`, `Build_RaisesOnSlotOrDualWieldPassive_Throws`, `Build_RaisesOnBasicAttackOrEnemyOrConsumableSkill_Throws`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement the asset, definition, converter and bake; move every reader to `AtLevel(1)` (no behavior change).
- [ ] **Step 4:** Run the `Content`, `Combat`, `Skills`, `Items`, `Save`, `AI` and `UI` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/skills.md`: the skill asset's levels (`Raises`) and their bake rules. Commit `feat: per-level values in skill content`.

### Task 3: a known skill's level in play

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Planned: skill levels, The skill bar), combat.md (Hits and damage, Hit timing, Buffs and debuffs), README.md (Saving); guidelines systems, tick, requests, save, testing

**Files:**
- Create: `Sim/Skills/SkillLevels.cs`, `Save/Records/SkillLevelRecord.cs`.
- Modify: `Sim/Skills/KnownSkill.cs` (`int Level`), every place that adds a `KnownSkill` (hire, learning, load, the test world builders), `Sim/Combat/CombatComponents.cs` (`Swing.Level`), `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `SkillHits.cs`, `Sim/Effects/EffectComponents.cs` (`ApplyEffectRequest.Level`, `PowerPercent`), `Sim/Units/UnitComponents.cs` (`ActiveEffect.Level`, `PowerPercent`), `ApplyEffectSystem.cs`, `EffectTickSystem.cs` (damage per second scaled), `ApplyPermanentStatsSystem.cs`, `Save/SaveWriter.cs`, `Save/Records/CharacterRecord.cs` (`SkillLevels`), `Save/Load/CharacterRestorer.cs` (levels; the saved cooldown cut by the known level's cooldown), `UI/BottomBar/BottomBarReader.cs` (the cooldown length at the known level).
- Test: `Tests/EditMode/Skills/SkillLevelsTests.cs` (new), `Combat/` (damage, heal, cooldown by level), `Effects/` (power), `Items/EquipmentTests.cs` (passive by level), `Save/` (round trip, old save), `AI/` (autobattle at a level).

**Interfaces:**
- Consumes: Task 2's `SkillBlob.Levels`, `AtLevel`.
- Produces: `KnownSkill { ContentId SkillId; int Level; }` (1 on learning and hire; 0 never written, read as 1). `struct SkillLevels` (created in `OnCreate`, updated each `OnUpdate`, like `SkillUsability`) with `int LevelOf(Entity unit, ContentId skillId)` → the known skill's level, 1 for a unit without `KnownSkill` (an enemy), for the basic attack and for a skill it does not know. `Swing.Level` is the level the swing counts at: `LevelOf` for a skill, the item's `EffectPriority` is Task 5's (here: 1 for a consumable). `SkillHits.Request(…, ref SkillLevelBlob level, int levelNumber, …)` reads damage and heal from the level and sends `ApplyEffectRequest { …, Level, PowerPercent = level.EffectPowerPercent }`. `ActiveEffect { ContentId EffectId; Entity Source; int RemainingTicks; int Level; int PowerPercent; }`; an effect's modifiers on the unit are its asset's scaled by `PowerPercent` (flat and percent each × power / 100, rounded toward zero), its damage per second likewise. Refresh in this task: as today (Task 5 adds the level rule), but a refresh at another power replaces the effect's modifiers. `CharacterRecord.SkillLevels`: `List<SkillLevelRecord { int Skill; int Level; }>` for known skills above level 1.

- [ ] **Step 1: Write the failing tests:** `SkillLevelsTests.LevelOf_KnownSkill_ItsLevel`, `LevelOf_Enemy_One`, `LevelOf_Unknown_One`; `Skill_Level3_DamageFromLevel3` (a test skill 100/150/200%), `Skill_Level2_HealFromLevel2`, `Skill_Level2_CooldownFromLevel2`, `Swing_RaisedMidSwing_LandsAtStartLevel`; `Buff_Level3_ModifiersScaledByPower` (20% × 150 → 30%), `Debuff_PowerScalesDamagePerSecond`, `Refresh_OtherPower_ReplacesModifiers` (no doubled modifiers); `EquipmentTests.Passive_Level2_GivesLevel2Modifiers`; `SaveTests.SkillLevels_RoundTrip` (a starting skill and a learned one), `OldSave_NoSkillLevels_AllAtLevelOne` (no warning), `Save_LevelAboveMax_CutWithWarning`, `Save_CooldownCutByKnownLevel`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. `SkillLevels` reads the `KnownSkill` buffer read-only; the swing start asks it once per swing.
- [ ] **Step 4:** Run the `Combat`, `Effects`, `Skills`, `Items`, `Save`, `AI`, `Integration`, `UI` EditMode tests: green; `StressTests` through `tools/run-editmode-tests.ps1` (pending if the editor is open): the tick within its noise. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/skills.md` (levels in play: the swing's level, effect strength, passives at once, a buff on a unit keeps its strength) and `README.md` (Saving: skill levels, old saves, the cut); `guidelines/systems.md` (`SkillLevels` is the one reader of a use's level). Commit `feat: a known skill's level in play`.

### Task 4: raising a skill's level, and the warrior's levels

**Reviewers:** architecture, design, ui
**Read:** design skills.md (Learning, Planned: skill levels), interface-character-windows.md (Skills), interface-bars-and-panels.md (What a skill, an effect or a consumable gives); guidelines systems, requests, content, testing; architecture presentation-ui-framework.md, presentation-character-windows.md

**Files:**
- Create: `Sim/Skills/RaiseSkillLevelRequest.cs`, `RaiseSkillLevelSystem.cs`, `SkillPurchase.cs` (the needs check and the payment learning and raising share: level, gold, book from the character's inventory first, else the stash in the hub, a locked stack too).
- Modify: `LearnSkillSystem.cs` (uses `SkillPurchase`; its refusals' words unchanged), `Commands/ICharacterCommandSender.cs`, `CharacterCommandSender.cs` (`RaiseSkill`), `UI/Skills/SkillRow.cs`, `SkillsReader.cs`, `SkillsSnapshot.cs`, `SkillRowView.cs`, `SkillGridView.cs` (the level in the icon's corner), `SkillsController.cs`, `UI/Common/ContentFacts.cs`, `SkillTooltip.cs` (level-aware text).
- Content: `whirlwind` (5 levels: 150/175/200/225/250%; needs level 7/9/11/13, 400/800/1500/3000 gold, a Rare spellbook on level 5), `battle_cry` (5 levels: effect power 100/125/150/175/200; needs level 4/6/8/10, 300/600/1200/2400 gold), `second_wind` (3 levels: 30/40/50%; needs level 6/9, 500/1500 gold), `toughness` (3 levels: 10/15/20% max HP; needs level 5/8, 400/1200 gold), their descriptions without numbers as now. All placeholders.
- Test: `Tests/EditMode/Skills/RaiseSkillLevelTests.cs` (new), `LearnSkillTests` (unchanged, green), `UI/SkillsControllerTests.cs` / `SkillsReaderTests.cs`, `ContentFactsTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Consumes: Task 2's `SkillLevelBlob.Needs`, Task 3's `KnownSkill.Level`.
- Produces: `RaiseSkillLevelRequest { Entity Character; ContentId SkillId; }`; the system refuses, in order, with these words: not a character ("Only a character can learn skills."), dead ("A dead character can't learn skills."), not known ("The skill is not known."), at its maximum ("The skill is at its maximum level."), then `SkillPurchase`'s ("The character's level is too low.", "Not enough gold.", "The skill book is missing."); otherwise pays and adds 1 to `KnownSkill.Level`, and a passive flags `PermanentStatsChanged`. Requests in the order learning uses (character id, then skill id; two raises of one skill in a tick raise it twice if both are paid). `SkillRow` gains the raise row: `bool IsRaisable` (known, below its maximum) with the next level's needs in the existing `Level`/`Gold`/`Book`/`Has*` fields, and `int SkillLevel`, `int MaxLevel` on every known row. `ContentFacts.Skill(ContentId skill, int level)`.

The Learn tab, after the learnable rows (sketch; the existing row layout):

```
[icon] Whirlwind → level 3               [Raise]
       Strikes one nearby enemy with a powerful blow.
       Level 9, 800 gold
```

The tooltip of a known skill: its name, "Level 2/5", the description, what this level gives, then "Next level:" with what it gives and its needs (unmet in `UiConfig.WarningColor`); at the maximum, "Maximum level". The icon's corner shows the level ("2") on skills with more than one level (art: the corner and the font as the item's `+N`).

- [ ] **Step 1: Write the failing tests:** `RaiseSkillLevelTests.Raise_PaysAndRaises`, `Raise_StartingSkill_NotOnLearnable_Raises` (Battle cry), `Raise_AtMax_Refused`, `Raise_Unknown_Refused`, `Raise_Dead_Refused`, `Raise_LevelTooLow_Refused`, `Raise_NoGold_Refused`, `Raise_BookFromStashInHubOnly`, `Raise_Refused_MovesNoChangeVersion`, `Raise_Passive_StatsAtOnce`; the reader: `Learn_ListsNextLevelOfKnownSkills`, `KnownRow_HasLevelAndMax`; `ContentFactsTests.Skill_Tooltip_LevelAndNextLevel`, `Skill_Tooltip_AtMax`; `ItemContentTests.WarriorSkillLevels` (the counts above, needs never go down).
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above; the content through a throwaway batchmode `-executeMethod` script with the editor closed (deleted afterwards), or by editing the assets' YAML where that is plain.
- [ ] **Step 4:** Run the `Skills`, `UI`, `Content`, `Save` EditMode tests: green. Format, `console get` clean. The screenshot tour (pending if the editor is open) shows the Learn tab with a raise row and a levelled icon.
- [ ] **Step 5:** `docs/design/skills.md` (raising built, the warrior's levels), `interface-character-windows.md` (the raise rows, the level on icons, the tooltip). Commit `feat: raise a skill's level in the skills window`.

### Task 5: exclusive buffs

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Planned: exclusive buffs, The skill bar), combat.md (Buffs and debuffs, Autobattle); guidelines systems, requests, content, testing

**Files:**
- Modify: `ContentAssets/EffectAsset.cs` (`string ExclusiveGroup`: empty for none), `ItemAsset.cs` (`int EffectPriority = 1`, min 1: the level its use skill's buff counts at), `ContentDefinitions.cs`, `ContentBlob.cs` (`EffectBlob.GroupId`, `ItemBlob.EffectPriority`), the effect and item builders, `ContentAssetConverter.cs`, `Sim/Effects/ApplyEffectSystem.cs`, a new `Sim/Effects/ExclusiveEffects.cs`, `SkillExecutionSystem.cs` (the refusal), `Sim/Units/UnitComponents.cs` (`SkillUseResult.StrongerEffectActive = 80`), `Sim/AI/LoopedSkills.cs`, `DecisionContext.cs`, the hand-use message (where the swing start's refusals are worded for the player).
- Content: `battle_cry_fx` and `rage_fx` in the group `attack`; `rage_potion` `EffectPriority` 3.
- Test: `Tests/EditMode/Effects/ExclusiveEffectsTests.cs` (new), `Combat/` (the swing refusal), `AI/` (autobattle), `Content/ContentBlobTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Consumes: Task 3's `ActiveEffect.Level`, `ApplyEffectRequest.Level`, `Swing.Level`.
- Produces: `struct ExclusiveEffects` with `bool WouldTake(DynamicBuffer<ActiveEffect> effects, ContentId effectId, int level, ref ContentBlob content)`: false when the unit has the same effect, or an effect of the same group, at a higher level. `ApplyEffectSystem`: a request the target would not take is dropped (no roll is drawn for it); otherwise it removes the same effect or the group's effect from the unit with its modifiers, then adds the new one. The swing start, after `CollectTargets`: a use that is just a buff (its effect not a debuff, its level neither damaging nor healing) none of whose targets would take it returns `StrongerEffectActive` before the cooldown or the item is spent; an attack or a heal with an effect is used anyway, and its effect is dropped on a unit that would not take it (built: `SkillHits.CollectStartTargets`, `ExclusiveEffects.IsBuffOnly`). `Swing.Level` for a consumable = its item's `EffectPriority`. Autobattle wants a looped buff on a unit only when it `WouldTake` it and the unit has no effect of the same group (or the same effect) at an equal level: so it never loops a buff that would be refused, and never re-casts an equal one before it ends.
- Bake: a group on a debuff is refused; `EffectPriority` above 1 on an item without a use skill with an effect is refused.

- [ ] **Step 1: Write the failing tests:** `ExclusiveEffectsTests.Stronger_ReplacesWeaker_SameGroup` (modifiers of the old one gone), `Equal_Replaces`, `Weaker_Refused_KeepsStronger`, `SameEffect_LowerLevel_Refused` (a level 1 Battle cry on a level 5), `OtherGroup_Stacks`, `Ungrouped_SameRuleWithItself`; `Swing_NoTargetWouldTake_RefusedNoCooldownNoItem` (the rage potion on a unit with a level 5 Battle cry: refused, the potion kept, no cooldown), `GroupBuff_OneMemberTakes_Used_OthersKeepStronger`; `HandUse_StrongerEffect_SaysSo` ("A stronger effect of this kind is active."); `Autobattle_SkipsUnusableLoopedSkill_UsesNext` for a buff nobody would take (the next looped skill is used); `Autobattle_WeakerOnUnit_CastsStronger`; bake: `Build_GroupOnDebuff_Throws`, `Build_PriorityWithoutBuff_Throws`, `Build_EffectGroups_Baked`; `ItemContentTests`: Battle cry and Rage in group `attack`, the potion at 3.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above; `WouldTake` walks the unit's few active effects, no allocation.
- [ ] **Step 4:** Run the `Effects`, `Combat`, `AI`, `Content`, `Items`, `Integration`, `UI` EditMode tests and `StressTests` (pending if the editor is open): green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/skills.md` (exclusive buffs built: the groups, the refusal, autobattle, the potion's priority; no longer planned) and `combat.md` (the refresh rule with levels). Commit `feat: exclusive buff groups`.

### M3 end

The whole-PR review (architecture, design, performance, ui) on the milestone diff, its fixes as `fix: milestone review findings`; the screenshot tour attached to the PR; the Status line, `roadmap.md` and the design README's state paragraph updated last; Yura's go before merge.

---

## M4 — mana, regeneration and toggles (detailed)

Branch `plan06-m4-mana`. Yura's answers (2026-12-22, M4 thread, to the builder's eleven proposals), recorded in `docs/design/` with this plan and refined by the task that builds each:

1. Mana comes back as slowly as health: 1% of its maximum every 5 seconds, both. The builder proposed five times that for mana (a looped Whirlwind alone empties a warrior's mana in about 3 minutes); Yura refused: mana is scarce **on purpose**, so the player makes more characters and uses consumables; later gear may make up for it.
2. A toggle's switch is the player's and is remembered. Without mana the toggle **falls asleep**, and it wakes by itself at 30% of max mana. The switch survives death and Rejoin, Recall and a load (replaces "switches off when mana runs out" and "on death", 2026-12-03). The AI still never switches one. A toggle that works is shown among the buffs.
3. The warrior has 100 mana and 5 more per level. Mana is full on arrival, after Rejoin and after a load, as health is. (Numbers are balanced later.)
4. Mana is spent when the swing starts and is not given back when the swing is wasted. The cost is a value of each skill level.
5. Without enough mana the slot is dimmed, a use by hand says "Not enough mana." and autobattle takes the next looped skill.
6. Enemies don't regenerate. Regeneration can show its numbers over a character: a setting, off at first.
7. Gear and effects give max mana and regeneration as a number ("+2 mana per 5 s") or a percent. To try: a ring for mana, a necklace for health, in the shop.
8. A mana potion: 40% of max mana, 40 gold, its own 3 s cooldown. Autobattle drinks a looped one below the character's **mana threshold**, 30% at first, with a slider next to the heal threshold's.
9. Two warrior toggles that exclude each other, three levels each, learned for gold: Berserker stance (+25% attack, −20% defense) and Guard stance (+30% defense, −15% attack). Each drains 0.5 mana a second and adds up with Battle cry.
10. A toggle switches at once, without a swing, by a click or its key, also on autobattle, in an unwatched group and in the hub. It can't be looped. Its slot glows while it works, faintly while it sleeps.
11. The mana bar is on the bottom bar and under the health bar on the group panel (their places and art exist), not over the units.

**[builder]** calls: mana and regeneration are whole points with a remainder in hundredths, so 1% of 105 is not lost. Regeneration lands once per interval, on the ticks divisible by `RegenIntervalTicks`, for everyone at once, so its number appears once in 5 s and no other tick does any work. A character in the hub is no unit and has no `Mana`, as it has no `Health`: it shows as full. A toggle has no cost, cooldown or cast of its own, only the drain. Its effect is an ordinary active effect without an end; it is never in an exclusive buff group, since toggles have their own (`ToggleGroup`: the newest switch wins, whatever the levels). A raise of a working toggle counts at once. A toggle whose weapon requirement is no longer met sleeps too. Mana itself is not saved; the switches are.

What the balance looks like, for the report and not to be tuned: 100 mana, 0.2 back per second; a toggle alone drains it in about 5.5 minutes, then sleeps until 30%, which takes 2.5 minutes with nothing else looped and never comes while looped skills spend every point.

**Review Focus for M4:**

1. A stance asleep on a character whose looped skills spend all mana, then a mana potion. → `ToggleTests.Asleep_PotionOverWakeShare_Wakes`.
2. A max mana that drops below the current mana (the ring taken off). → `ManaTests.MaxManaDrops_ManaCut`.
3. Death, Recall or a disband with a toggle working: no modifiers left behind, the switch kept. → `ToggleTests.Recall_EffectGone_SwitchKept`, `Death_…`.
4. A loaded skill bar or save from before M4: a toggle never comes looped, thresholds and switches at their defaults, no warning. → `SaveTests.OldSave_NoManaFields_Defaults`.
5. A hand use that waits for a swing and lacks mana when its turn comes. → `HandUseTests.WaitingUse_ManaSpentMeanwhile_RefusedWithWords`.

### Task 1: mana, max mana and regeneration in the simulation

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Mana), characters-and-progression.md (Classes and stats, Groups), combat.md (Heals), README.md (Saving); guidelines systems, tick, content, locations-and-groups, testing

**Files:**
- Create: `Sim/Stats/Mana.cs`, `Sim/Combat/RegenRules.cs`, `Sim/Combat/RegenerationSystem.cs`.
- Modify: `Sim/Stats/StatType.cs`, `StatBlock.cs`, `StatRules.cs`, `RecalculateStatsSystem.cs`, `Sim/Units/UnitFactory.cs`, `Sim/Roster/EntryFormation.cs`, `HealGroupSystem.cs`, `Sim/Combat/CombatComponents.cs` (`HealEvent.IsRegeneration`), `Authoring/SimConfigAuthoring.cs`, the leveling and unit content checks that list the stats, `Tests/EditMode/Support/` (`TestConfig`, `SimStateHasher`), `UI/Common/StatFormat.cs` and `StatLine.cs`, `UiConfig`'s `StatLines`, the stats window's prefab and `ui.manifest.json` `stats` (three more lines, 36 px).
- Content: `warrior` `MaxMana` 100, growth 5; the config object: `HpRegenPermille` 10, `ManaRegenPermille` 10, `RegenIntervalTicks` 50.
- Test: `Tests/EditMode/Combat/RegenerationTests.cs`, `Stats/ManaTests.cs` (new), `Stats/StatRulesTests.cs`, `Units/UnitFactoryTests.cs`, `UI/StatsViewTests.cs`.

**Interfaces:**
- Produces: `StatType.MaxMana = 150`, `HpRegen = 160`, `ManaRegen = 170`, with the same three fields on `StatBlock`. `FinalStats` holds a regeneration in **hundredths of a point per interval**; a modifier's `Flat` on it is in whole points. `StatRules` gains `HpRegenPermille`, `ManaRegenPermille` and computes `HpRegen = (finalMaxHp * HpRegenPermille / 10 + flat * 100) * (100 + percent) / 100`, `ManaRegen` likewise from the final `MaxMana` (in `long`, never below 0; a base regeneration on a class or an enemy is refused when content is baked). `MaxMana` never below 0.
- Produces: `struct Mana : IComponentData { int Current; int Fraction; }` (`Fraction` 0…99 hundredths) and `struct HealthRegen : IComponentData { int Fraction; }`, both added with the unit set of a **player's** unit only and gone with it; `AddUnitComponents(…, int maxHp, int maxMana)`. `struct RegenRules : IComponentData { int IntervalTicks; int ToggleWakePercent; }` (the latter used from Task 5, baked now: 30) with `bool IsRegenTick(uint tick)` and `Mana Change(Mana mana, int hundredths, int maxMana)` (clamped to 0…max; at either end `Fraction` is 0).
- Produces: `RegenerationSystem` (`SimActionGroup`, after `EffectTickSystem`): on a regen tick every living unit with `Mana` gets its `ManaRegen` and its `HpRegen`; at full health the fraction is dropped. A gain of 1 HP or more makes a `HealEvent` with `IsRegeneration`. It writes only what changes.
- `RecalculateStatsSystem` cuts `Mana` to a lower `MaxMana`, as `Health`.
- As built: `RegenRules` comes from `ISimSettings.CreateRegenRules` (the config and `TestConfig`), and a second `Change` overload does the same for health's points and fraction; the growth per level is refused a regeneration as the base is; an enemy with any `MaxMana` and a class with a negative one are refused too; a stat line gets the step's words (`ContentFacts.PerInterval`, " / 5 s") from its caller, so no view reads the config.
- `SimConfigAuthoring` refuses, as it does its other values: `RegenIntervalTicks` below 1, a regeneration share below 0, `ToggleWakePercent` outside 0…100.

- [ ] **Step 1: Write the failing tests:** `StatRulesTests.Regen_OnePercentOfMax_InHundredths` (max 105 → 105), `Regen_FlatAndPercent` (max 100, +2, +50% → 450); `RegenerationTests.Tick50_ManaAndHealthRise`, `BetweenRegenTicks_NothingChanges`, `Fraction_Carried` (105 hundredths: 21 points after 20 intervals), `NeverAboveMax_FractionDropped`, `InCombat_StillRegenerates`, `Dead_No`, `Enemy_No`, `HealEvent_IsRegeneration`; `ManaTests.Arrival_Full`, `Rejoin_Full`, `HealGroup_Full`, `MaxManaDrops_ManaCut`, `MaxManaRises_ManaStays`, `Leaves_NoMana`; `UnitFactoryTests.Enemy_HasNoMana`; the config refusals, beside the existing ones; the stats view shows "Max mana 100" and "Mana regeneration 1.0 / 5 s".
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. A `StatFormat.PerInterval` writes a final regeneration as points with one decimal and " / 5 s", the seconds from the config; a modifier's flat as "+2 / 5 s". Tests whose config leaves the shares at 0 see no regeneration, so the existing ones keep their numbers.
- [ ] **Step 4:** Run the whole EditMode suite (every unit's archetype changes): green; `StressTests` through `tools/run-editmode-tests.ps1` (pending if the editor is open). Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (skills.md Mana: regeneration built; characters: the three stats; README: mana not saved), `guidelines/tick.md` (the system's place). Commit `feat: mana and regeneration`.

### Task 2: the mana bars and the regeneration numbers

**Reviewers:** architecture, ui, design
**Read:** design interface-bars-and-panels.md (The bottom bar, The group panel), interface-and-graphics.md (Damage and heal numbers), interface-settings-and-debug.md (The settings window); architecture presentation-ui-framework.md, presentation-input-and-settings.md, presentation-units-and-world.md

**Files:**
- Create: `Presentation/Roster/CharacterMana.cs`.
- Modify: `UI/BottomBar/BottomBarSnapshot.cs`, `BottomBarReader.cs`, `BottomBarView.cs`, `Presentation/Roster/RosterCharacter.cs`, `RosterReader.cs`, `UI/GroupPanel/MemberEntryView.cs`, `Presentation/Hits/HitNumbers.cs`, `NumberKind.cs`, `Presentation/PresentationConfig.cs`, `Presentation/Settings/GameSettings.cs`, `App/SettingsStore.cs`, `UI/Settings/` (the Display category's combat text section), the bar's and the member's prefabs.
- Test: `UI/BottomBarReaderTests.cs`, `BottomBarViewTests.cs`, `GroupPanelViewTests.cs`, `Presentation/HitNumbersTests.cs`, `NumberSwitchTests.cs`, `UI/Settings/SettingsControllerTests.cs`.

**Interfaces:**
- Consumes: Task 1's `Mana`, `FinalStats.MaxMana`, `HealEvent.IsRegeneration`.
- Produces: `CharacterMana.Read(Entity character) → (int Current, int Max)`: the unit's, full in the hub, 0 for a fallen one; `BottomBarSnapshot.Mana`, `MaxMana`; `RosterCharacter.Mana`, `MaxMana`, `ManaShare`; `GameSettings.ShowRegenNumbers`, false at first and in a settings file without it.

The bottom bar's mana bar shows `40 / 100` as the health bar does; the member's thin bar (`bar_mana_small`) has no text, its tooltip gains the line "Mana: 40/100" under the health's (a dead one's still says only "Dead"). The member's health bar takes the thin art too (`bar_health_small` in `bar_back_small`, as the manifest says). The setting's line, under the heal numbers': "Regeneration numbers", tooltip "Numbers over a unit for the health and mana that come back by themselves." (the heal numbers': "Numbers over a unit for the health and mana that skills and potions give back.") A regeneration number is a heal number (green, `HealColor`) and follows only its own switch.

Note from Task 1: `HealGroupSystem` fills mana too and refuses only a group that lacks neither health nor mana, while the debug panel's Heal group button (`DebugController.IsWhole`) still asks health alone, since the roster has no mana yet: once `RosterCharacter` has it, `IsWhole` asks both.

- [ ] **Step 1: Write the failing tests:** `Read_Mana_FromUnit`, `Read_Hub_FullMana`, `Draw_ManaBar_ShareAndText`, `NoCharacter_ManaBarEmpty`; `Member_ManaBar_Share`, `Member_Dead_ManaEmpty`, `Member_Tooltip_HasMana`; `Regeneration_SwitchOff_NoNumber`, `Regeneration_SwitchOn_Number`, `Heal_IgnoresRegenSwitch`; `RegenNumbers_OffByDefault`, `OldSettingsFile_RegenNumbersOff`, `Reset_RegenNumbersOff`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above.
- [ ] **Step 4:** Run the `UI`, `Presentation` and `App` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (interface-bars-and-panels: both bars; interface-and-graphics and interface-settings: the numbers and their switch). Commit `feat: mana bars and regeneration numbers`.

### Task 3: skills cost mana

**Reviewers:** architecture, design, performance, ui
**Read:** design skills.md (Mana, The skill bar, Skill levels), interface-bars-and-panels.md (Dimming, What a skill … gives), interface-and-graphics.md (Using a skill bar slot by hand); guidelines systems, content, requests, testing

**Files:**
- Modify: `ContentAssets/SkillAsset.cs`, `SkillLevelEntry.cs` (`int ManaCost`, min 0), `ContentDefinitions.cs`, `ContentBlob.cs` (`SkillLevelBlob.ManaCost`), `SkillContentBuilder.cs`, `ContentAssetConverter.cs`, `Sim/Combat/SkillUsability.cs`, `SkillExecutionSystem.cs`, `Sim/Units/UnitComponents.cs` (`SkillUseResult.NoMana = 90`), `Sim/AI/HandUseRefusal.cs`, `Sim/Combat/RegenRules.cs` (`Spend`, a cost through the one rule of `Change`), `UI/Common/SkillUseCheck.cs`, `SkillAvailability.cs`, `BottomBarSlot.cs`, `BottomBarReader.cs`, `BottomBarController.cs`, `UI/Skills/SkillsReader.cs`, `ContentFacts.cs`.
- Content: `whirlwind` 8/9/10/11/12, `battle_cry` 12/13/14/15/16, `second_wind` 20/22/24. Placeholders.
- Test: `Combat/SkillUsabilityTests.cs`, `SkillExecutionTests.cs`, `AI/CharacterAITests.cs`, `HandUseTests.cs`, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `UI/BottomBarReaderTests.cs`, `BottomBarControllerTests.cs` (the clicks), `SkillsReaderTests.cs`, `ContentFactsTests.cs`, `Performance/StressTests.cs` (`BigField_FullLoopedBars` spends and regains mana).

**Interfaces:**
- Produces: `SkillUsability.Check` refuses with `NoMana` after `OnCooldown` and before the item, when the user has `Mana` and its `Current` is below the cost at the level it knows the skill at (`KnownLevels`); a use of a consumable costs nothing, and a unit without `Mana` (an enemy) is never refused. The swing start spends the cost with the cooldown. `SkillUseCheck.Check` takes the skill's level and the character's mana (`CharacterMana`) and compares with the same `SkillLevelBlob.ManaCost`.
- Bake: a cost below 0, or above 0 on a passive, a basic attack, an enemy's skill or a consumable's use skill, is refused. The cost may differ by level in any way and does not count as the change a raise must bring.
- `SkillUseCheck.Check` answers with one `SkillAvailability` (`Blocked`, `LacksMana`: the only thing missing is mana, `Usable`), kept in `BottomBarSlot.Availability`. `BottomBarController.UseSlot` treats a slot that lacks only mana as usable while it cools down, so a click says how many seconds are left (Yura, 2026-12-10), not "Not ready yet.".
- Words: "Not enough mana."; the tooltip's line "Costs 8 mana", before the cooldown, in the warning color while the mana is short (`SkillAvailability.LacksMana`); the next level's values name its cost too.

- [ ] **Step 1: Write the failing tests:** `Check_ManaBelowCost_NoMana`, `Check_ManaEqualsCost_None`, `Check_Order_RequirementsCooldownManaItem`, `Check_Enemy_NeverNoMana`, `Check_Consumable_CostsNothing`, `Check_CostAtKnownLevel`; `Swing_SpendsManaAtStart`, `Swing_Wasted_ManaStaysSpent`, `Swing_Refused_SpendsNothing`, `BasicAttack_Free`; `Autobattle_SkipsUnusableLoopedSkill_UsesNext` (no mana), `Autobattle_NoManaAtAll_BasicAttacks`; `HandUse_NoMana_SaysSo`, `WaitingUse_ManaSpentMeanwhile_RefusedWithWords`; the bake refusals; `Slot_NoMana_Dimmed`, `Slot_NoMana_ClickSendsUse` (ready: the simulation refuses with "Not enough mana."), `Slot_NoManaCoolingDown_ClickSaysSeconds`, `Slot_RequirementUnmetCoolingDown_ClickSendsUse` (as today), `SkillsWindow_NoMana_Dimmed`, `Skill_Tooltip_ManaCost`; `ItemContentTests.WarriorManaCosts`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. `Mana` is written only for a cost above 0.
- [ ] **Step 4:** Run the `Combat`, `AI`, `Content`, `Skills`, `UI`, `Integration` EditMode tests: green; `StressTests` (pending if the editor is open). Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (skills.md: costs; interface files: the dimming reason and the refusal), `guidelines/systems.md` (`SkillUsability`'s order). Commit `feat: skills cost mana`.

### Task 4: the mana potion, the mana threshold, the ring and the necklace

**Reviewers:** architecture, design, ui
**Read:** design skills.md (Mana, The skill bar), items-and-enhancement.md (Consumables, Jewelry), interface-character-windows.md (Stats), README.md (Saving); guidelines requests, content, items, saving, testing

**Files:**
- Create: `Sim/Skills/ManaThreshold.cs`, `Sim/Combat/RestoreManaRequest.cs`, `RestoreManaSystem.cs`, `EventPlace.cs` (an event's location and position, shared with `ApplyDamageSystem`), `Presentation/Input/ManaThresholdEdits.cs`; `Sim/Skills/ThresholdKind.cs`.
- Modify: `SetHealThresholdSystem.cs` renamed `SetThresholdSystem.cs`, its request `SetThresholdRequest { Entity Character; ThresholdKind Kind; int Percent; }` (`Heal`, `Mana`), `ICharacterCommandSender` (`SetManaThreshold`), `ConsumableTrigger.LowMana = 20`, `Sim/Content/ItemContentBuilder.cs` (its use-skill check), `Presentation/Hits/HitNumbers.cs`, `NumberKind.cs`, `Presentation/PresentationConfig.cs`, `Authoring/SimConfigAuthoring.cs`, `SkillAsset`/`SkillLevelEntry` … `SkillLevelBlob.ManaPercent`, `SkillHits.cs`, `ExclusiveEffects.IsBuffOnly`, `LoopedSkills.cs`, `DecisionContext.cs`, `CharacterFactory.cs`, `SimConfig` (`DefaultManaThresholdPercent` 30), `CharacterRecord.cs`, `SaveWriter.cs`, `CharacterRestorer.cs`, `StatsReader.cs`, `UI/Stats/`, `ContentFacts.cs`, the stats window's prefab and manifest (a third slider, 30 px).
- Content: `drink_mana` (self, `ManaPercent` 40, cooldown 30 ticks), `mana_potion` (as `heal_potion`: stack 20, 40 gold, `UseTrigger` LowMana), `sapphire_ring` (ring, 800 gold, +20 max mana, +2 mana regeneration), `jade_necklace` (necklace, 800 gold, +3 health regeneration); all three in `general_store`. Icons from the art branch.
- Test: `Combat/RestoreManaTests.cs` (new), `Items/ConsumableTests.cs`, `AI/CharacterAITests.cs`, `Skills/` (thresholds), `Save/`, `UI/StatsControllerTests.cs`, `ItemContentTests.cs`.

**Interfaces:**
- Produces: a skill level with `ManaPercent` above 0 restores that share of each target's max mana at the impact through `RestoreManaRequest { Entity Target; int Amount; }`, applied by `RestoreManaSystem` (`SimResolveGroup`, after `RecalculateStatsSystem`, before `ApplyDamageSystem`) over `RegenRules.Restore`; allowed on an active self, ally or group skill only; above 0 on every level or on none (the values may differ), checked with the level shapes in `SkillContentBuilder`; it is no buff and is not refused at full mana by hand. `ManaEvent { Entity Target; int Amount; int LocationIndex; float2 Position; }` shows "+40" in `PresentationConfig.ManaColor` (blue) with the heal numbers' switch. It has `IsRegeneration` too: `RegenerationSystem` writes one for each whole gain of mana, shown by the regeneration numbers' switch only. A mana number starts at a height of its own (`PresentationConfig.ManaNumberStartHeight`), as health and mana regenerate on one tick.
- `ItemContentBuilder`: `LowMana` needs a Self or Group use skill with `ManaPercent` above 0; the refusal's words name it. `SimConfigAuthoring` refuses a `DefaultManaThresholdPercent` outside 0…100.
- `ManaThreshold { int Percent; }` per character; autobattle wants a mana restore on a unit below its own. `CharacterRecord.ManaThresholdPercent` is `int?`: absent in an old save, which loads the default silently; out of 0…100 as the heal threshold's.
- Stats window: "Drink mana at" 30%, the slider under the heal threshold's, moving by the same step (`UiConfig.HealThresholdStep` renamed `ThresholdStep`). The window grows by 30 px and still opens above the bottom bar at 1080p: a first place is moved up from the bar while there is room (`WindowDrag.KeepWhole`).

- [ ] **Step 1: Write the failing tests:** `Potion_RestoresShareOfMaxMana`, `Potion_NeverAboveMax`, `Restore_DeadTarget_Nothing`, `Restore_ManaEvent`; `Autobattle_BelowManaThreshold_DrinksLoopedPotion`, `Autobattle_AtThreshold_KeepsPotion`, `Autobattle_ManaAndHealthLow_SlotOrder`; `SetThreshold_Mana_LeavesHeal`, `SetThreshold_OutOfRange_Refused`; `SaveTests.ManaThreshold_RoundTrip` (0 too), `OldSave_NoManaFields_Defaults`; `Slider_SendsManaThreshold`; `Ring_RaisesMaxManaAndRegen`, `Necklace_RaisesHealthRegen`; `HitNumbersTests.ManaRestore_BlueNumber`, `ManaRegeneration_OnlyWithItsSwitch`; bake: a mana restore on an enemy-targeted skill or on some levels only, `LowMana` on a skill without one, the threshold out of range.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above; the old heal threshold tests pass with only the request's name changed.
- [ ] **Step 4:** Run the `Combat`, `Items`, `AI`, `Skills`, `Save`, `Content`, `Presentation`, `UI` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (skills, items, economy, combat's autobattle order, interface-character-windows, interface-and-graphics' numbers and colors, README saving). Commit `feat: mana potion, mana threshold and regeneration gear`.

### Task 5: toggles in the simulation

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Toggles, Exclusive buffs, Skill levels), combat.md (Buffs and debuffs), characters-and-progression.md (Death), README.md (Saving); guidelines systems, requests, tick, content, saving, testing

**Files:**
- Create: `Sim/Skills/ActiveToggle.cs`, `SwitchToggleRequest.cs`, `SwitchToggleSystem.cs`, `ActiveToggleEditor.cs`, `Sim/Effects/ToggleUpkeepSystem.cs`, `HeldEffects.cs` (ends an effect before its time).
- Modify: `SkillAsset.cs` (`bool IsToggle`, `string ToggleGroup`, `int ManaDrain`), `SkillLevelEntry.cs` (`ManaDrain`), definitions, blob, `SkillContentBuilder.cs`, converter, `EffectAsset.cs` (`DurationTicks` 0: endless), `ActiveEffect` (`const int Endless = int.MaxValue`), `ApplyEffectSystem.cs`, `EffectTickSystem.cs`, `CharacterFactory.cs`, `SetSkillBarSlotSystem.cs`, `SkillBarFit.cs` (`CanLoop`), `SkillUsability.cs` (refuses a toggle with `SkillUseResult.IsToggle`, so autobattle and slot uses need no change of their own in `LoopedSkills.cs` and `ManualCommandSystem.cs`), `CharacterDeathSystem.cs` and `RecallGroupSystem.cs` (clear `IsAsleep`), `RosterReader.cs` (no overflow on `Endless`), `ICharacterCommandSender` (`SwitchToggle`), `CharacterRecord.cs` (`List<int> Toggles`), `SaveWriter.cs`, `CharacterRestorer.cs`, `SimStateHasher`.
- Content: `berserker_stance` (learned at level 3 for 500 gold) and `guard_stance` (level 4, 500 gold), group `stance`, category Toggle, drain 50 on every level; `Raises` to levels 2 and 3: character level 6 and 9, 600 and 1500 gold, effect power 120 and 140; effects `berserker_stance_fx` (Attack +25%, Defense −20%) and `guard_stance_fx` (Defense +30%, Attack −15%). The power scales both sides, so a stronger stance also takes more away (at level 3 Berserker is +35% attack, −28% defense). Placeholders.
- Test: `Tests/EditMode/Skills/ToggleTests.cs` (new), `Effects/EffectTests.cs`, `Content/ContentBlobTests.cs`, `Save/`, `ItemContentTests.cs`.

**Interfaces:**
- Produces: `ActiveToggle : IBufferElementData { ContentId SkillId; bool IsAsleep; }` on every character from the hire on, also in the hub and dead: the toggles the player switched on. `SwitchToggleRequest { Entity Character; ContentId SkillId; bool IsOn; ulong PressNumber; }`; `SwitchToggleSystem` (`SimCommandGroup`, after `RaiseSkillLevelSystem`) refuses a non-character, a dead one ("Character is dead."), a skill it doesn't know ("The skill is not known."), one that is no toggle ("This skill can't be switched on."), and only for switching on one that is on no slot of its bar ("The skill is not on the skill bar.") and unmet requirements ("Requirements not met."); never for mana (one without a drain's worth goes on asleep, see the upkeep) or cooldown. Switching on removes the character's other toggles of the group; both ways remove a switched-off toggle's effect with its modifiers in the same tick. Requests go by character id, then `PressNumber` (the sender's count, so the last press of a tick wins; milestone review, 2026-12-22); a repeat changes nothing. A switched-on toggle that left the bar is switched off by `SetSkillBarSlotSystem` after the tick's bar requests; a move or a swap keeps it on (milestone review).
- `ToggleUpkeepSystem` (`SimActionGroup`, after `SkillImpactSystem`, before `EffectTickSystem`), for living units with `Mana` and a toggle, in buffer order.
  - **Every tick:** an awake toggle whose requirements are not met falls asleep; an asleep one wakes when `Current * 100 >= MaxMana * ToggleWakePercent` and its requirements are met; an awake one whose effect is missing (arrival, waking) or at another level (a raise) requests it at its known level and power. One whose effect is not held (switched on, arriving, waking) starts only when the mana covers one drain of its level on top of the next drains of the earlier toggles that work (milestone review), else it is asleep; that mana is not taken for the start itself, only on the second tick (at once when the start falls on one), and a working one is not asked between two drains (review, 2026-12-22).
  - **On `EffectTickSystem`'s second tick only:** each awake toggle takes its level's `ManaDrain` (hundredths of a point) through `RegenRules.Change`; one that can't be paid whole takes nothing and falls asleep.
  - Falling asleep removes the effect with its modifiers in the same tick.
- Death and leaving a location clear `IsAsleep` (mana is full at the next arrival), so in the hub a switched-on toggle reads as on. It has no buff there, as no effect exists in the hub.
- An effect with `DurationTicks` 0 is endless (`RemainingTicks` = `Endless`): required on a toggle's effect, refused on any other when content is baked. It has no countdown in `EffectTickSystem`; it ends only by its toggle, death or leaving. The basic attack, enemies' and consumables' skills are never toggles. Bake: a toggle is active, on itself, with a buff effect no other skill uses and without an `ExclusiveGroup`, no damage, heal, mana restore, cost, cooldown or impact ticks, a drain of 0 or more; a `ToggleGroup` or a drain on a skill that is none is refused.
- A toggle is never looped: `SetSkillBarSlotSystem` refuses it ("A toggle can't be looped."), a new hire's starting toggle comes unlooped, a saved looped one loads unlooped with a warning; a slot use of one is refused as `Unusable`.
- Save: the switched-on skills, not asleep or awake; on load one unknown, not known, no toggle any more or on no slot of the bar is dropped, and the second of one group too, each with a warning.

- [ ] **Step 1: Write the failing tests:** `ToggleTests.SwitchOn_EffectSameTick`, `SwitchOff_EffectAndModifiersGone`, `SwitchOn_OtherOfGroupOff` (one effect left, also at a lower level), `Drain_HalfPointPerSecond` (10 s: 5 points), `ManaOut_FallsAsleep_SwitchKept`, `Asleep_WakesAtShare`, `Asleep_PotionOverWakeShare_Wakes`, `Asleep_SwitchOff_StaysOff`, `NoMana_SwitchOff_Works`, `NoMana_SwitchOn_OnAsleep`, `NoMana_StancesInTurn_NoneWorks`, `ManaForOneDrain_SwitchOn_WorksForItsSecond`, `Recall_EffectGone_SwitchKept`, `Send_EffectBackFirstTick`, `Death_EffectGone_Rejoin_Back`, `Hub_SwitchOn_NoDrain`, `Autobattle_NeverSwitches`, `OnAutobattle_Unwatched_Switches`, `StacksWithBattleCry`, `Raise_WorkingToggle_StrongerAtOnce`, `WeaponGone_Sleeps`, every refusal; `Recall_WhileAsleep_ReadsAsOnInHub`; `Endless_NeverRunsOut`; the bake refusals; `SaveTests.Toggles_RoundTrip`, `Toggles_UnknownDropped`, `Toggles_TwoOfGroup_FirstKept`, `LoopedToggle_LoadsUnlooped`; `ItemContentTests.WarriorStances`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. `ToggleUpkeepSystem` queries living units with `Mana` and `ActiveToggle` and skips an empty buffer.
- [ ] **Step 4:** Run the whole EditMode suite: green; `StressTests` with every character in a stance (pending if the editor is open). Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (skills.md: toggles built; README saving), `guidelines/tick.md`, `systems.md`. Commit `feat: toggle skills and the warrior's stances`.

### Task 6: toggles in the interface

**Reviewers:** architecture, ui, design
**Read:** design skills.md (Toggles), interface-bars-and-panels.md (The bottom bar, A member's active effects), interface-character-windows.md (Skills); architecture presentation-ui-framework.md, presentation-character-windows.md

**Files:**
- Create: `UI/BottomBar/ToggleState.cs`.
- Modify: `BottomBarSlot.cs`, `BottomBarReader.cs`, `BottomBarController.cs`, `BottomBarView.cs` and its prefab, `SlotView.cs` (words only: the ring is drawn in the light's image), `Presentation/Roster/RosterEffect.cs`, `RosterReader.cs`, `UI/GroupPanel/EffectIconView.cs`, `ContentFacts.cs`, `SkillTooltip.cs`, `NumberText.cs` (hundredths), `SkillBarFit.cs` (the refusal's words, shared with `SetSkillBarSlotSystem`), `Tests/PlayMode/ScreenshotTour.cs`. `UI/Skills/SkillsReader.cs` needed no change: the category comes from the content.
- Art, from the art branch: `slot_toggle_on`, `slot_toggle_asleep` (36×36 overlays), the icons `berserker_stance`, `guard_stance` and their 10×10 effect icons.
- Test: `UI/BottomBarControllerTests.cs`, `BottomBarReaderTests.cs`, `BottomBarViewTests.cs`, `GroupPanelViewTests.cs`, `ContentFactsTests.cs`, `NumberTextTests.cs`, `SkillsViewTests.cs` (the headers are the view's), `Presentation/RosterReaderTests.cs`, `Skills/ToggleTests.cs`.

**Interfaces:**
- Consumes: Task 5's `ActiveToggle`, `ICharacterCommandSender.SwitchToggle`, `ActiveEffect.Endless`.
- Produces: `ToggleState { None, Off, On, Asleep }` on `BottomBarSlot`. A left click or the key on a toggle sends `SwitchToggle(character, skill, isOn: state is Off)` in either control mode, in the hub and for an unwatched group; a click is held until a simulation tick has run, as Learn is, so a double click is sent once and a refused one doesn't block the slot. A right click sends nothing and says "A toggle can't be looped." over the bar. The slot shows `slot_toggle_on` or `slot_toggle_asleep` over its frame, steady, never the loop's running light; low mana doesn't dim a toggle, unmet requirements do.
- `RosterEffect.IsEndless` (its `SecondsLeft` is 0): the effect icon's tooltip says "While switched on" instead of the seconds. A sleeping toggle has no icon there.
- Skill tooltip lines: "Stays on until switched off", "Drains 0.5 mana per second"; on the bar also "Asleep: wakes at 30% mana" while it sleeps (the share from `RegenRules`), unless its weapon requirement is not met, whose own line says it.

- [ ] **Step 1: Write the failing tests:** `Click_ToggleOff_SwitchesOn`, `Click_ToggleAsleep_SwitchesOff`, `Key_Toggle_OnAutobattle_Switches`, `Click_Toggle_InHub_Switches`, `RightClick_Toggle_SaysCantLoop`, `DoubleClick_Toggle_SentOnce`; `Slot_ToggleStates`, `Slot_Toggle_NoMana_NotDimmed`; `View_On_ShowsGlow_NoRunningLight`; `ToggleRings_AreTheManifests`, `Toggle_Asleep_TooltipSaysWhenItWakes`, `Toggle_AsleepWithoutItsWeapon_TooltipSaysNoMana`; `EffectTip_Endless_NoSeconds`; `RosterReader_EndlessEffect_NoSeconds`; `Toggle_Tooltip_Lines`, `AsleepToggle_ShareOfRegenRules`; `SkillsWindow_StancesUnderToggles`; from Task 5's review `ToggleTests.ManaForOneDrain_SwitchOnAtTheDrain_PaysAtOnce`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. The screenshot tour gains the bar with a working stance and part of the mana gone, and with a sleeping one, without the pointer and with its tooltip (the slot's hover frame is gold too, so it would hide the sleeping ring).
- [ ] **Step 4:** Run the `UI` and `Presentation` EditMode tests: green; the tour (pending if the editor is open). Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (the interface files). Commit `feat: toggles on the skill bar`.

### Task 7: the art (cloud)

**Reviewers:** none of its own; the imports are reviewed with Tasks 4 and 6.

Drawn in the cloud (`art/ui/icons_p06m4.py` and `kit_p06m4.py`), pushed as PNGs with their manifest entries on `plan06-m4-mana-art`, merged by the PC session before Task 4. Icons 32×32: `mana_potion` (a tall blue vial), `sapphire_ring`, `jade_necklace`, `berserker_stance`, `guard_stance`; effect icons 10×10: `berserker_stance_fx`, `guard_stance_fx`; `slot_toggle_on`, `slot_toggle_asleep` (steady rings, gold and thin blue, so neither is taken for the loop's running green light).

### M4 end

The whole-PR review (architecture, design, performance, ui) on the milestone diff, its fixes as `fix: milestone review findings`; the screenshot tour attached to the PR; the Status line, `roadmap.md` and the design README's state paragraph updated last; Yura's go before merge. The visual pass (`docs/plans/2026-12-21-visual-pass.md`) changes the settings window, `HitNumbers`' surroundings and `PresentationConfig` at the same time: merge `origin/main` before the review and again before the merge.

---

## M5 — projectiles and bows (detailed)

Branch `plan06-m5-bows`. Yura's answers (2026-12-22, M5 thread, to the builder's eleven proposals), recorded in `docs/design/` with this plan and refined by the task that builds each:

1. A shot is possible only when the straight line to the target crosses no wall, tree, rock or fence. Otherwise the shooter walks until the line opens. Melee does not change.
2. An enemy that was hit goes for its attacker from any distance, and walks home when nobody has hit it for 5 seconds. **For now** (Yura): it may change with the leash (combat, planned temperament).
3. The search distance's minimum rises from 3 to 5 tiles, and the bandit archer shoots from 5, so nothing hits a character from outside its search distance. A saved distance below 5 becomes 5.
4. An arrow flies after its target at 12 tiles a second and hits only it. Neither side can walk out of its way.
5. When the target dies or leaves the location, the arrow vanishes and nobody is hurt.
6. The shooter's attack is fixed at the release; the target's defense, the damage spread and the crit are taken at the arrival. The arrow of a shooter that died meanwhile still hurts, but its kill gives no experience or gold, as with poison.
7. A bow is two-handed, its range 6 tiles; the archer does not run from enemies. A shot hits harder than a melee blow and comes less often: **250% of attack every 3 seconds** (Yura's second answer, instead of the builder's 130% every 1.5 s). Attack speed speeds it up. Passives may raise the range.
8. The shop sells the Short bow (rank 0, 300 gold) and the magic Rune bow (rank 1, 1500 gold, more magic attack). Any class may hold them.
9. The class Archer is hired in the tavern, but not as the first character. It starts with the Short bow and the leather armor, knows Power shot (a physical bow only) and learns Arcane arrow (a magic bow only) for gold. Both cost 10 mana, cool down for 8 seconds and have 3 levels.
10. The bandit archer: 100 health against the bandit's 140, a little less damage (as built only against a target with little defense; the numbers stay and are balanced later, Yura, 2026-12-22), its own loot table with a rare Short bow. Two stand in each of the three bandit zones in place of two bandits; the field's total stays.
11. Art: an arrow, a magic arrow (Arcane arrow's only; every other shot flies the plain one), icons, and a bandit archer with a real shooting animation. On the player's characters the bow is seen in the hands, with the attack motion they have. A real shooting stance is proposed for Plan 07.

**[builder]** calls: with a basic shot of 250%, the proposed 200% Power shot and 150% Arcane arrow would be weaker than the shot they replace, so they are 400% and 300% (told to Yura, 2026-12-22). Every archer number is a placeholder. The target's line is asked for only when the swing starts: a target that steps behind a tree during the swing or the flight is still hit (answer 4). At the release the usual checks of hit timing hold (alive, there, in range). An enemy with a character in its aggro range attacks the nearest one as before; it goes for its attacker only when there is none, so a warrior in front still protects the archer. Damage over time counts as a hit while its source is alive there. The basic attacks of all weapons share one cooldown, so swapping weapons never gives an extra blow. The archer without a bow strikes with the warrior's `slash`. Arrows in flight are not saved. The shot range is a stat (`ShotRange`, 0 at first, in tenths of a tile) added to the range of every skill that flies. To try it: the archer's passive Eagle eye, +1 tile.

What the balance looks like, for the report and not to be tuned: against no defense the bow makes 83% of attack a second and the sword 100%; defense is taken from each hit, so against a bandit (defense 5) with 15 attack the sword makes 10 a second and the bow 10.8.

**Review Focus for M5:**

1. A target that dies, is recalled or changes location with arrows in the air; two arrows that arrive in one tick when the first kills. → `ProjectileTests.TargetDies_ProjectileGone_NoHit`, `TargetRecalled_…`, `TwoArriveSameTick_FirstKills_SecondNoHit`.
2. A shooter that never finds a line: an enemy behind a fence it can't walk around, or one seen across a wall. It must not stand still forever or shoot through. → `ShotTests.BlockedLine_WalksUntilClear`, `BlockedLine_Unreachable_PicksAnother`.
3. An enemy shot from beyond its aggro range whose attacker dies, leaves or can't be reached. → `RetaliationTests.AttackerDead_GoesHome`, `AttackerRecalled_…`, `AttackerUnreachable_Ignored`.
4. A weapon taken off or swapped during a swing, a cooldown or a flight. → `WeaponAttackTests.BowTakenOffMidSwing_ShotStillLeaves`, `SwapWeapon_CooldownKept`, `SwapWeapon_ArrowKeepsItsDamage`.
5. A looped bow skill with a sword in hand, or with the line blocked: autobattle goes on. → `CharacterAITests.Autobattle_SkipsUnusableLoopedSkill_UsesNext` (a bow skill), `Autobattle_LoopedShot_BlockedLine_Walks`.

### Task 1: projectiles in the simulation

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Hits and damage, Hit timing, Bows and ranged attacks), characters-and-progression.md (Levels and experience: credit); guidelines systems, tick, movement, content, testing

**Files:**
- Create: `Sim/Combat/Projectile.cs`, `Sim/Combat/ProjectileFlightSystem.cs`.
- Modify: `ContentAssets/SkillAsset.cs` (`float ProjectileSpeed`, tiles a second, 0: none), `ContentDefinitions.cs`, `ContentAssetConverter.cs`, `ContentBlob.cs` (`SkillBlob.ProjectileSpeed`, `bool IsShot => ProjectileSpeed > 0f`), `SkillContentBuilder.cs`, `SkillImpactSystem.cs`, `SkillHits.cs`, `Tests/EditMode/Support/SimStateHasher.cs`.
- Test: `Tests/EditMode/Combat/ProjectileTests.cs` (new), `Content/ContentBlobTests.cs`.

**Interfaces:**
- Produces: `struct Projectile : IComponentData { Entity Target; Entity Source; ContentId SkillId; int Level; StatBlock SourceStats; int2 Crit; uint LaunchTick; ulong SourceId; bool LastStep; }` on an entity with `LocalTransform`, `PhysicsVelocity`, `PhysicsWorldIndex` and the shooter's `LocationId`; no collider, no mass, no gravity, so nothing touches it and physics only moves it by its velocity (checked in the 6.6.0 package: `PhysicsWorldBuilder` takes a body with `PhysicsVelocity` and without `PhysicsMass` as kinematic, gravity factor 0). It is no unit: no `PersistentId`, `Team` or `Health`.
- `SkillImpactSystem.Land`: for a skill with `IsShot` each collected target gets a projectile at the shooter's position instead of `SkillHits.Request`; `SourceStats` and `Crit` (`CombatRules.CritOf`) are the shooter's now.
- `ProjectileFlightSystem` (`SimActionGroup`, after `SkillImpactSystem`, before `EffectTickSystem`), in the order of `LaunchTick`, then `SourceId`, then the target's `PersistentId`: a projectile whose target is not alive in its location (or fell since the launch) is destroyed; one whose position is within the target's body radius of its center arrives: `SkillHits.Request` with the projectile's stats, crit and level, then it is destroyed; any other gets the velocity toward the target's center of `ProjectileSpeed`, at most what brings it there in one step; that step is its last (`LastStep`), and at the next look it arrives wherever its target has walked meanwhile, so no speed outruns it. A shot at a touching target may arrive in the tick it left.
- Credit: the `DamageRequest.Source` is the shooter while it is alive in the target's location, else `Entity.Null` (`LivingUnits`, as `EffectTickSystem` has it); an effect keeps the shooter as its source, as effects do.
- Bake: `ProjectileSpeed` below 0 or not finite is refused, and one above 0 on a skill that is passive, a toggle or does not target an enemy.

- [ ] **Step 1: Write the failing tests:** `Impact_LaunchesProjectile_NoDamageYet`, `Arrives_AfterDistanceOverSpeed` (6 tiles at 12/s: tick 5 or 6 after the release), `PointBlank_HitsAtOnce`, `TargetWalksAway_StillHit`, `HitsOnlyItsTarget` (an enemy in between is unhurt), `TargetDies_ProjectileGone_NoHit`, `TargetRecalled_ProjectileGone_NoHit`, `TwoArriveSameTick_FirstKills_SecondNoHit` ("first" by `ApplyDamageSystem`'s order, the lower source id: it gets the kill; the second does no damage and its effect lands on nobody), `AttackFixedAtRelease` (a buff that ends in flight), `DefenseAtArrival`, `ShooterDied_StillHurts_NoReward`, `ShooterRecalled_NoReward`, `EffectLandsAtArrival`, `EnemyShot_HitsCharacter`, `SameSeed_SameResult` (state hash); the bake refusals.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. Projectiles are created and destroyed through one Temp ECB per system.
- [ ] **Step 4:** Run the `Combat`, `Effects`, `Content`, `Integration` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/combat.md` (the flight built), `guidelines/tick.md`, `systems.md` (a projectile is a body without a collider). Commit `feat: projectiles`.

### Task 2: a clear line and the shot range

**Reviewers:** architecture, design, performance, ui
**Read:** design combat.md (Enemies, Hit timing, Autobattle, Bows and ranged attacks), world-and-locations.md (Locations: ranges), interface-character-windows.md (Stats); guidelines movement, systems, requests, testing

**Files:**
- Create: `Sim/Combat/ShotLine.cs`, `Sim/Combat/SkillReach.cs`.
- Modify: `SkillHits.cs`, `Sim/Units/UnitComponents.cs` (`SkillUseResult.NoClearLine = 110`), `Sim/Stats/StatType.cs` (`ShotRange = 180`), `StatBlock.cs`, `StatRules.cs`, `Sim/Combat/CombatRules.cs`, `Sim/AI/DecisionContext.cs`, `CharacterDecisionSystem.cs`, `AutobattleTargets.cs`, `TargetPick.cs` (`TargetReach`), `LoopedSkills.cs`, `ManualOrders.cs`, `HandUseTarget.cs`, `HandUseRefusal.cs`, `EnemyDecisionSystem.cs`, `UI/Common/StatFormat.cs`, `UiConfig`'s `StatLines`, the stats window's prefab and manifest (one more line).
- Test: `Tests/EditMode/Combat/ShotTests.cs` (new), `AI/CharacterAITests.cs`, `AI/EnemyTests.cs`, `AI/HandUseTests.cs`, `Stats/StatRulesTests.cs`, `UI/StatsViewTests.cs`.

**Interfaces:**
- Consumes: Task 1's `SkillBlob.IsShot`.
- Produces: `struct ShotLine { ShotLine(in CollisionWorld world); bool IsClear(float2 from, float2 to); }`: a `CastRay` between the two centers against `CollisionLayers.ForQuery(CollisionLayers.Wall)`; units never block. `struct SkillReach { float Range; bool NeedsLine; bool Covers(in UnitBody user, in UnitBody target, in ShotLine line); }`, the distance checked first, the line only for a shot in range; `CombatRules.ReachOf(ref SkillBlob skill, in StatBlock userStats)` gives it: `Range`, plus `ShotRange / 10` for a shot. **Every** range check of an enemy- or ally-targeted skill goes through it, in the AI and at the swing start; a skill that does not fly behaves as before.
- `StatType.ShotRange`: an int in tenths of a tile, never below 0, final base 0; a base or growth on a class or an enemy is refused when content is baked (enemy reach is checked on `Range`). The stats window's line "Shot range" shows it as "+1 tile" ("+0" without any).
- `SkillHits`: at the swing start a shot whose line is blocked is refused with `NoClearLine`, after `OutOfRange`; at the impact the range is checked again through the same `ReachOf`, the line is not asked. By hand: "No clear shot."
- AI: `Engage` attacks when the reach covers the target; in range with the line blocked it walks on toward the target (`StopDistance` 0 plus its radius) until the line opens, or stands when it may not walk. `TargetReach.CanReach`: connected cells first, the reach only when they are not. An enemy (candidate) the character can attack from where it stands is always a candidate, a dropped one too, as in melee today. An enemy picks a skill only when its reach covers the target, and walks on when only the line is missing. `HandUseTarget.PickEnemy` and an idle manual character's strike take the nearest enemy the reach covers.

- [ ] **Step 1: Write the failing tests:** `ShotTests.Line_WallTreeFence_Blocked`, `Line_UnitsBetween_Clear`, `SwingStart_BlockedLine_NoClearLine`, `Melee_AcrossWall_StillHits`, `TargetBehindTreeMidSwing_StillShot`, `BlockedLine_WalksUntilClear`, `BlockedLine_Unreachable_PicksAnother`, `InRange_ClearLine_Stands`, `ShotRange_AddsToShots_NotToMelee`, `ShotRange_AtImpact_NotWasted`; `Autobattle_LoopedShot_BlockedLine_Walks`; `Enemy_Shoots_FromItsRange`, `Enemy_BlockedLine_Approaches`; `HandUse_NoClearLine_SaysSo`, `HandUse_PicksNearestWithClearLine`, `ManualIdle_ShootsInReach`; `StatRulesTests.ShotRange_FlatAdds`; the bake refusal; `StatsViewTests.ShotRange_Tiles`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above.
- [ ] **Step 4:** Run the whole EditMode suite: green; `StressTests` through `tools/run-editmode-tests.ps1` (pending if the editor is open): the melee cases must not get slower, since a melee reach never casts a ray. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (combat.md, world-and-locations.md's ranges, interface-character-windows.md), `guidelines/movement.md` (Ranges: the exception for shots). Commit `feat: shots need a clear line`.

### Task 3: enemies answer their attacker, and the search minimum

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Enemies, Autobattle: search distance), README.md (Saving); guidelines systems, saving, testing

**Files:**
- Create: `Sim/Combat/LastAttacker.cs`.
- Modify: `ApplyDamageSystem.cs`, `Sim/Units/UnitFactory.cs` (enemies only), `EnemyDecisionSystem.cs`, `Sim/AI/DecisionRules.cs`, `Authoring/SimConfigAuthoring.cs`, `Save/Load/CharacterRestorer.cs`, `Tests/EditMode/Support/` (`TestConfig`, `SimStateHasher`).
- Content: the config object in `Simulation.unity` and the authoring defaults: `MinSearchRadius` 5, `RetaliationTicks` 50. `TestConfig` keeps its minimum of 3 (tests of the search distance and the focus modes set 3); `SimConfigAuthoringTests` expects the game's 5.
- Test: `Tests/EditMode/AI/RetaliationTests.cs` (new), `Save/SaveLoaderTests.cs`, `Authoring/SimConfigAuthoringTests.cs`.

**Interfaces:**
- Produces: `struct LastAttacker : IComponentData { Entity Unit; uint Tick; }` on enemies, written by `ApplyDamageSystem` for each applied hit **with** a source (a hit without one leaves it). `DecisionRules.RetaliationTicks` (config, at least 1).
- `EnemyDecisionSystem.TryFindTarget`: the characters in aggro range as before; with none it can reach, its `LastAttacker.Unit` while that is alive in its location, `tick - Tick < RetaliationTicks`, and it can walk to it or hit it from where it stands. It is the enemy's `EnemyTarget` like any other, so Defend counts it. Later the enemy walks home as today.
- `SearchRadiusOf`: a saved distance above 0 and below the minimum loads as the minimum, **silently** (the minimum was raised); a negative one or one above the maximum still warns.

- [ ] **Step 1: Write the failing tests:** `RetaliationTests.HitFromAfar_GoesForAttacker`, `NotHitForRetaliationTicks_GoesHome`, `HitAgain_KeepsChasing`, `CharacterInAggroRange_ComesFirst`, `AttackerDead_GoesHome`, `AttackerRecalled_GoesHome`, `AttackerUnreachable_Ignored`, `PoisonOfLivingSource_Counts`, `SourcelessHit_KeepsAttacker`, `Neighbors_NotPulled`; `SaveLoaderTests.SearchRadius_BelowRaisedMinimum_SilentlyRaised`, `SearchRadius_AboveMaximum_ClampedWithWarning`; the config refusal.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. The attacker is looked at only when the sensor found nobody.
- [ ] **Step 4:** Run the `AI`, `Combat`, `Save`, `Authoring`, `Integration`, `Content` EditMode tests: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/combat.md` (Enemies; the Search distance bullet's clamp; planned bows). Commit `feat: enemies answer their attacker`.

### Task 4: bows

**Reviewers:** architecture, design, performance, ui
**Read:** design combat.md (Bows and ranged attacks), items-and-enhancement.md (Item model, Equipment slots, Ranks), interface-character-windows.md (Inventory: the item card), character-graphics.md; guidelines content, items, systems, saving, testing; architecture art-pipeline.md

**Files:**
- Create: `Sim/Combat/WeaponAttack.cs`.
- Modify: `ContentAssets/ItemAsset.cs` (`SkillAsset? BasicAttack`), definitions, converter, `ContentBlob.cs` (`ItemBlob.BasicAttackSkillId`, `SkillBlob.IsBasicAttack`), `ItemContentBuilder.cs`, `SkillContentBuilder.cs`, `SkillHits.cs`, `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `SkillUsability.cs`, `CharacterDecisionSystem.cs`, `CharacterRestorer.cs` (cooldowns), `UI/Common/ItemText.cs`.
- Content: skill `bow_shot` (enemy, range 6, 250% physical, cooldown 30 ticks, impact 4, physical, projectile speed 12); items `short_bow` (physical bow, rank 0, 300 gold, +3 attack) and `rune_bow` (magic bow, rank 1, 1500 gold, +4 attack, +8 magic attack, enhanced to 10 by +1 attack and +1 magic attack a level), both two-handed with `bow_shot`; both in `general_store`. Looks and icons from the art branch, whose PNGs (all of them, Tasks 5 to 7's too) are imported here with their right settings.
- Test: `Tests/EditMode/Combat/WeaponAttackTests.cs` (new), `Content/ContentBlobTests.cs`, `Content/ItemContentTests.cs`, `Save/SaveLoaderTests.cs`, `UI/` (the item card).

**Interfaces:**
- Consumes: Task 1's `ProjectileSpeed`, Task 2's `SkillReach`.
- Produces: `WeaponAttack.Of(ContentId classId, DynamicBuffer<EquipmentSlot> equipment, ref ContentBlob content) → ContentId`: the main hand's item's `BasicAttackSkillId`, else the class's; the one answer for the AI and any reader. `SkillBlob.IsBasicAttack`, baked true for every skill a class, an enemy or an item names as its basic attack, replaces `SkillHits.IsBasicAttack` (deleted).
- `SkillUsability.Check`: a basic attack is on cooldown while **any** basic attack of the unit is. `CharacterRestorer` cuts a saved cooldown of any basic attack at its own longest, as the class's today.
- Bake: a physical or magic bow without `BasicAttack` is refused, and one on any other item; a basic attack of an item obeys the basic attack's rules (`RejectBadFixedSkills`) and is a shot at an enemy; a skill that is a basic attack somewhere may not be an ordinary skill of a class or an enemy.
- The item card of a bow: "Shoots arrows: 250% of physical attack, range 6, every 3 s", from the content.

- [ ] **Step 1: Write the failing tests:** `WeaponAttackTests.Bow_AnyClass_Shoots`, `NoBow_ClassAttack`, `Shot_UsesBasicCrit`, `AttackSpeed_ShortensShot`, `MagicBow_BasicShotPhysical`, `SwapWeapon_CooldownKept`, `BowTakenOffMidSwing_ShotStillLeaves`, `SwapWeapon_ArrowKeepsItsDamage`, `Autobattle_WithBow_StaysAtRange`, `WarriorWithBow_WhirlwindSkipped`; the bake refusals; `ItemContentTests.ShippedBows`, `Store_SellsBows`; `SaveLoaderTests.BowCooldown_RoundTrip`; the card's line.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above.
- [ ] **Step 4:** Run the whole EditMode suite: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (combat.md, items-and-enhancement.md, interface-character-windows.md, character-graphics.md), `guidelines/content.md`. Commit `feat: bows`.

### Task 5: arrows on the screen

**Reviewers:** architecture, performance
**Read:** design character-graphics.md, combat.md (Bows and ranged attacks); architecture presentation-units-and-world.md, performance-tests.md, measurements.md; guidelines testing

**Files:**
- Create: `Presentation/Projectiles/ProjectileView.cs`, `ProjectileViews.cs`.
- Modify: `ContentAssets/SkillAsset.cs` (`Sprite? ProjectileSprite`, required with a `ProjectileSpeed`), `Presentation/PresentationConfig.cs` (`ProjectileHeight`), `PresentationLoop.cs` (after the units, before the numbers), the presentation's container registration, `Tests/PlayMode/ScreenshotTour.cs`.
- Content: `bow_shot` gets `arrow`.
- Test: `Tests/EditMode/Presentation/ProjectileViewsTests.cs` (new), `Performance/StressTests.cs`, the rendered performance test's scene.

**Interfaces:**
- Consumes: Task 1's `Projectile`.
- Produces: `ProjectileViews.Sync(float now)` over an `EntityViewSet<ProjectileView>` of the watched location: the sprite of the projectile's skill, `ProjectileHeight` above the ground, turned along its way on the screen, gliding between the last two ticks as the units do, sorted with them. It is drawn at its target when the hit's number appears (`ProjectileFlightSystem` arrives a tick after the body was reached). A new location or a vanished target releases it. No allocation per frame once the pool is warm.
- `StressTests`: `BigField_Archers_TickUnderCeiling` (`BigField_FullLoopedBars`'s case with a bow in every hand and arrows in the air), a 528-unit crowd case with bows in the walled locations (`CrowdRun`, walled: lines open and close there, which restarts paths), which prints the path requests and closed cells and asserts how many arrows fly and how many enemies chase an attacker beyond their aggro range (a low `AggroRange` in the case, so many do), and `ProjectileViews_100Flying_SyncUnderCeiling`; the ceilings are those of the sibling tests, the numbers go to `measurements.md`.

- [ ] **Step 1: Write the failing tests:** `Launch_ViewAppears`, `Flight_ViewGlidesBetweenTicks`, `View_TurnedAlongItsWay`, `Arrival_ViewReleasedWithTheNumber`, `OtherLocation_NotDrawn`, `WatchedChanges_Released`, `SkillSprite_Used`; the two stress cases; the converter refuses a shot without a sprite.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above. The tour gains a picture with arrows in the air.
- [ ] **Step 4:** Run the `Presentation` EditMode tests: green; the performance tests and the tour (pending if the editor is open). Format, `console get` clean.
- [ ] **Step 5:** `docs/design/character-graphics.md`, `presentation-units-and-world.md`, `measurements.md`. Commit `feat: arrows on the screen`.

### Task 6: the archer

**Reviewers:** architecture, design, ui
**Read:** design characters-and-progression.md (Classes, First versions of classes), skills.md (Skill levels, Weapon skills), interface-village-windows.md (The tavern window), interface-bars-and-panels.md (What a skill … gives); guidelines content, testing

**Files:**
- Content: class `archer` (not a starter; 80 health +8, 12 attack +2, 8 magic attack +1, 3 defense +1, 100 mana +5, the warrior's crits, body and look; basic attack `slash`; `StartingGear` `short_bow`, `leather_armor`). Skills: `power_shot` (from the start; range 6, 400/440/480% physical, 10 mana, cooldown 80, impact 4, physical, speed 12, sprite `arrow`, `Weapons` physical bow); `arcane_arrow` (learned at level 2 for 500 gold; 300/330/360% magic, kind magic, sprite `arcane_arrow`, `Weapons` magic bow, the rest the same); their levels 2 and 3 at character level 4 and 7 for 400 and 1000 gold; `eagle_eye` (a passive learned at level 3 for 500 gold, one level, `ShotRange` +10). Icons from the art branch. The catalog lists them.
- Modify: `UI/Common/ContentFacts.cs`.
- Test: `Tests/EditMode/Content/ItemContentTests.cs`, `AI/CharacterAITests.cs`, `UI/ContentFactsTests.cs`, `UI/Tavern/TavernControllerTests.cs`, `Tests/EditMode/Integration/` (a hired archer farms).

**Interfaces:**
- A shot's tooltip: "Shoots an arrow", and the range with the character's `ShotRange` in it where the tooltip knows the character ("Range 7"), the content's elsewhere.

- [ ] **Step 1: Write the failing tests:** `ArcherContent` (gear, skills, needs), `Archer_NotAStarter_RefusedFirst`, `Hire_Archer_WearsBow_PowerShotLooped`, `Autobattle_Archer_PowerShotThenShots`, `Autobattle_SkipsUnusableLoopedSkill_UsesNext` (Arcane arrow with the Short bow), `EagleEye_ShootsFromSeven`, `Shot_Tooltip_RangeWithBonus`, `Tavern_ListsArcher`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Implement as above.
- [ ] **Step 4:** Run the whole EditMode suite: green. Format, `console get` clean.
- [ ] **Step 5:** `docs/design/` (characters: the first version built; skills.md; the interface files). Commit `feat: the archer's first version`.

### Task 7: the bandit archer

**Reviewers:** design, performance
**Read:** design world-and-locations.md (Enemies and spawning, The big field), combat.md (Enemies); guidelines content, testing; architecture maps.md, art-pipeline.md

**Files:**
- Content: skill `bandit_shot` (as `bow_shot`, range 5); enemy `bandit_archer` (100 health, 13 attack, 4 defense, radius 0.3, aggro 6, 100 experience, 6–14 gold, `bandit_shot` as its basic attack, its own look); loot `bandit_archer_loot` (the bandit's entries, and `short_bow` at 20 permille). `field`: three zones of two archers each (`zone_13` to `zone_15`), each on some of the cells of one bandit zone, `RespawnTicks` 300; the bandits' counts 8, 7, 8 become 6, 5, 6. A throwaway batchmode script repaints the cells (`maps.md`).
- Test: `Content/ShippedFieldTests.cs`: a bandit camp's own enemies may stand together (`bandit` and `bandit_archer`; every other pair keeps its distance), the archers' zones lie inside the camp, the order by distance counts them as bandits, and the total is unchanged; `AI/EnemyTests.cs`.

- [ ] **Step 1: Write the failing tests:** `ShippedField_TwoArchersInEachBanditZone`, `ShippedField_TotalUnchanged` (dropped by the review: the class keeps the total in a range), `BanditArcher_WeakerThanBandit` (as built `BanditArcher_LessHealthThanBandit_LessDamageOverTimeWhenUnprotected`), `BanditArcher_OutsideAggro_AnswersShot`.
- [ ] **Step 2:** Run them: they fail.
- [ ] **Step 3:** Paint and add the content.
- [ ] **Step 4:** Run the `Content`, `AI`, `Integration` EditMode tests: green; `StressTests`' big field (pending if the editor is open). `console get` clean.
- [ ] **Step 5:** `docs/design/world-and-locations.md`. Commit `feat: bandit archers`.

### Task 8: the art (cloud)

**Reviewers:** none of its own; the imports are reviewed with Tasks 4 to 7.

Runs first, beside Tasks 1 to 3: drawn in the cloud with the repo's scripts and the skill `pit-pixel-art`, pushed as PNGs with their manifest entries on `plan06-m5-bows-art`, merged by the PC session before Task 4. Projectiles, pointing right, the pivot in the middle: `arrow`, `arcane_arrow` (glowing, blue-violet). Gear sheets for the hands on the shared rig, all clips, as `great_axe` has them: `short_bow`, `rune_bow`. Icons 32×32: `short_bow`, `rune_bow`, `power_shot`, `arcane_arrow`, `eagle_eye`, and the class icon `archer` as the warrior's. The unit `bandit_archer`: the bandit's rig and clips, lighter clothes and a hood, a bow in hand, and an attack clip that draws the string and releases on the hit frame (2 of 5).

### M5 end

The whole-PR review (architecture, design, performance, ui) on the milestone diff, its fixes as `fix: milestone review findings`; the screenshot tour attached to the PR; the Status line, `roadmap.md` and the design README's state paragraph updated last; Yura's go before merge. The visual pass runs beside it: merge `origin/main` before the review and again before the merge.

---

## M6 — area and multi-hit skills, skill upgrades, the elemental mage, aiming (detailed)

Branch `plan06-m6-area`. **[Yura, 2026-12-23]** the code is written in `E:\MyProjects\Pit` after M5's PR #75 merges (this branch then merges `main`); until then only this plan and the art are made, in the cloud. Yura's answers on 2026-12-23 (M6 thread):

1. Shapes: a circle around the user, a circle around the target and a cone in front of the user.
2. Every enemy hit has its own damage, crit, effect chance and number.
3. New area skills with their own scaling ("a test variant for now"); no shipped skill turns into one.
4. An area skill can be aimed with the mouse when it is used by hand.
5. Several hits: mana and cooldown are spent once, each hit rolls its own damage and crit, the rest is lost when the target is dead or gone. New warrior skill: Double strike.
6. Two upgrade passives, a second spin for the warrior's circle and a Power shot that hurts the enemies near its target. Several upgrades of one skill add up.
7. The elemental mage's first version (tavern, not a starter): a one-handed staff, cloth armor, Fireball, which flies to the target and bursts; with the target gone it flies on to where the target last was and bursts there.
8. The staff doesn't shoot (the rule of 2026-12-20 stands: only bows do). The mage gets a separate skill with a short cooldown instead.
9. Ice spikes stay with the mage in Plan 07.

**[Yura, 2026-12-23]** agreed to the rest (his second answer):

- a. Walls don't stop an area, as they don't stop a melee hit or a group skill. Trees and rocks are walls to a ray too, so a burst in a wood would often hurt nobody.
- b. Whirlwind stays a blow at one enemy. New: **Blade storm** (the circle, 80%) and **Cleave** (the cone, 90 degrees, 2 tiles, 100%). The second spin belongs to Blade storm.
- c. Aiming: the key or a click on the slot starts it, the shape on the ground follows the cursor, a left click strikes, a right click or `Esc` calls it off; past the range the skill lands on the range's edge.
- d. Fireball and Cleave are aimed; Blade storm goes at once; any other skill used on an enemy takes the one under the cursor, else its usual target. *(The last part replaced by `2026-12-23-target-aiming.md`.)*
- e. **Spark**: one enemy, 1.5 s, 70% of magic attack, no mana (the mage has about 120 and gets back about 1 in 5 s).
- f. Autobattle: a per-character setting, whether the character uses its basic attack while its looped attack skills cool down (Yura's own idea, instead of a rule that waits for a shot).

**[builder]** calls: an area never hurts the user's own side; a skill may cap its targets, without a cap it hits all; hits come nearest first (ties by id), so a cap keeps the nearest. Autobattle uses an area skill on one enemy too. Enemies may have area skills by the rules, no shipped one does. A cone points where it did when the swing began. An upgrade works only while its passive's own requirements are met, counts from the swing's start like the skill's level, and has one level; the outline's third kind of upgrade, a damage percent, waits for a class that needs it; a wider circle around the user and a wider cone are refused, since their size is the skill's range. A basic attack has one hit and no area. The basic attack setting is on for every class but the elemental mage, whose characters arrive with it off (told to Yura); switched off, it still attacks when no looped attack skill could strike once ready (no mana, gear missing, nothing looped). In aiming, a second press of the same slot strikes at the cursor *(replaced: it does nothing, Yura, 2026-12-23, Task 4 of `2026-12-23-target-aiming.md`)*; a throw at a place behind a wall is refused ("No clear shot.") and its shape is red.

**Size:** ten code tasks, more than a milestone's usual three to six. Tasks 9 and 10 (aiming) depend on nothing after them, so they come last and can become their own PR if Yura wants the rest sooner.

**Review Focus for M6:**

1. A target that dies, is recalled or falls between two hits of a swing, or while a bursting shot flies. → `MultiHitTests.TargetDiesAfterFirst_RestLost`, `BurstTests.TargetDies_BurstsWhereItLastWas`, `TargetRecalled_BurstsWhereItLastWas`.
2. A shooter dead or gone when its shot bursts: the burst must still know whose side it is on. → `BurstTests.ShooterDead_StillHurtsEnemiesOnly_NoReward`.
3. A character that loops an area skill or holds back its basic attack with no skill that could strike: it must not stand for ever. → `CharacterAITests.Autobattle_AreaSkill_NobodyInRadius_WalksOn`, `BasicAttackOff_NoMana_Attacks`, `BasicAttackOff_LineBlocked_WalksOn`.
4. Aiming left open while the character dies, is recalled, goes to autobattle, its gear comes off, another character is selected, or a window or a popup opens. → `AimingTests.*_Ends`.
5. A long multi-hit swing and orders: a move order or Recall between the hits. → `MultiHitTests.MoveOrderBetweenHits_CancelsRest`, `RecallBetweenHits_NoHit`.

Every code task's Step 3 is the same: the affected EditMode tests green in the open editor, the compile checks (PIT0001 to PIT0004) and `tools/format.ps1` clean.

### Task 1: area hits in the simulation, and Blade storm

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Hits and damage, Hit timing, Autobattle), skills.md; guidelines systems, tick, movement, content, testing

**Files:**
- Create: `Sim/Combat/AreaHitEvent.cs`; `Tests/EditMode/Support/AreaContent.cs`, `Tests/EditMode/Combat/AreaHitTests.cs`.
- Modify: `Sim/Content/SkillTarget.cs` (`EnemiesAround = 40`), `ContentAssets/SkillAsset.cs`, `ContentDefinitions.cs`, `ContentAssetConverter.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `Sim/Combat/SkillHits.cs`, `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `Sim/AI/LoopedSkills.cs`, `EnemyDecisionSystem.cs`, `HandUseTarget.cs`, `Sim/AI/ManualOrders.cs`, `Sim/Physics/CollisionLayers.cs` (`OpponentsOf`), `UI/Common/ContentFacts.cs`, `SlotLooks.cs`, every other place that asks `Target == Enemy`.
- Content: skill `blade_storm`: physical, `EnemiesAround`, `Range` 1, 80% (levels 2 and 3: 95%, 110%), impact 4, cooldown 80, 12 mana, the weapons of `whirlwind`; learned at level 5 for 800 gold, levels 2 and 3 at character level 8 and 11 for 1000 and 2000 gold; description "Spins and strikes every enemy around."; the warrior's `Learnable`; the catalog. Its icon, and every icon and clip below, is the art of Task 11.
- Test: also `Content/ContentBlobTests.cs`, `AI/CharacterAITests.cs`, `AI/EnemyTests.cs`, `AI/HandUseTests.cs`, `UI/ContentFactsTests.cs`.

**Interfaces:**
- Produces: `SkillTarget.EnemiesAround`: every living enemy of the user whose edge is within `Range` of the user's edge. `SkillAsset.AreaRadius` (float, tiles from the point of the hit to a body's edge, 0: no area) on a skill used on an `Enemy`: the hit lands on every enemy of the user around its target, the target included. `SkillAsset.MaxTargets` (int, 0: no cap) for both. Same names on `SkillDefinition` and `SkillBlob`; `SkillBlob.IsUsedOnEnemies` replaces the comparisons with `Enemy` that mean "an attack".
- `SkillHits.CollectTargets` and `CollectStartTargets` take the `UnitSensor` (`Pit.Sim.Physics`); `SkillHits.CollectArea(float2 center, TeamKind userTeam, float radius, int maxTargets, UnitSensor sensor, ref NativeList<Entity> targets)`, nearest first. `EnemiesAround` with nobody in range gives `OutOfRange` at the start (nothing spent) and a wasted swing at the impact. The intent still names the target the AI or the hand picked: the view turns to it, the hit doesn't ask for it.
- `AreaHitEvent : IComponentData { Entity Source; ContentId SkillId; int LocationIndex; float2 Position; float2 Direction; }` with `SimEvent`: one for each area that lands, also when it hurts nobody; `Direction` is zero but for a cone.
- AI and hand use treat `EnemiesAround` as `Enemy`: the target is covered when it is within `Range`. `RejectLongEnemyReach` asks for `Range`, and with an `AreaRadius` for `Range + MaxNarrowBodyRadius + AreaRadius` (the target's body lies between the two).
- Bake: `AreaRadius` finite and ≥ 0, above 0 only on an active `Enemy` skill that is no toggle and nobody's basic attack; `MaxTargets` ≥ 0, above 0 only on a skill with an area; `EnemiesAround` needs `Range` > 0, no `ProjectileSpeed`, no heal and no mana restore, and may deal damage. As built: it is also refused on a passive and as anybody's basic attack (a basic attack has no area).
- Tooltip: "Hits every enemy around" and "Radius 1" for `EnemiesAround`; "Hits every enemy within 1.5 of the target" for an area; "Up to 5 targets" with a cap.

- [ ] **Step 1: Write the failing tests:** `AreaHitTests.Around_HitsEveryEnemyInRadius` (three in, one out), `Around_ReachIsEdgeToEdge`, `Around_NeverOwnSide`, `Around_AcrossWall_Hits`, `Around_OtherChosenTarget_StillHitsAll`, `NobodyInRadius_Refused_NothingSpent`, `NobodyLeftAtImpact_Wasted`, `AroundTarget_HitsTargetAndNeighbours`, `AroundTarget_FarFromUser_StillHit`, `EachTarget_RollsOwnDamageAndCrit`, `EachTarget_RollsOwnEffect`, `MaxTargets_KeepsNearest`, `Kills_AllCredited`, `AreaEvent_OncePerArea`, `EnemyAreaSkill_HitsCharacters`, `SameSeed_SameResult`; `Autobattle_AreaSkill_NobodyInRadius_WalksOn`, `Autobattle_BladeStorm_OneEnemy_Used`; `HandUse_AreaSkill_NobodyNear_SaysSo`; `Warrior_LearnsBladeStorm`; the bake refusals; the tooltip lines.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md` (a new section, Area hits), `skills.md`, `interface-bars-and-panels.md`; `guidelines/content.md`, `systems.md`. Commit `feat: area hits and Blade storm`.

### Task 2: the cone, and Cleave

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Area hits); guidelines systems, content, testing

**Files:**
- Create: `Sim/Combat/ConeArea.cs`; `Tests/EditMode/Combat/ConeTests.cs`, `AreaHitFixture.cs` (what it shares with `AreaHitTests`).
- Modify: `SkillTarget.cs` (`EnemiesInCone = 50`), the content chain of Task 1 (`ConeAngle`), `SkillHits.cs`, `CombatComponents.cs` (`Swing.Direction`), `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `LoopedSkills.cs`, `HandUseTarget.cs`, `ContentFacts.cs`, `SlotLooks.cs`, `SimStateHasher.cs` (`EnemyDecisionSystem.cs` asks `IsUsedOnEnemies`, so it needs no change).
- Content: skill `cleave`: physical, `EnemiesInCone`, `ConeAngle` 90, `Range` 2, 100% (levels 2 and 3: 115%, 130%), impact 5, cooldown 60, 10 mana, the weapons of `whirlwind`; learned at level 3 for 400 gold, levels 2 and 3 at character level 6 and 9 for 700 and 1400 gold; the warrior's `Learnable`; the catalog.

**Interfaces:**
- Consumes: Task 1's `CollectArea`, `MaxTargets`, `AreaHitEvent.Direction`, `IsUsedOnEnemies`.
- Produces: `SkillAsset.ConeAngle` (whole degrees, the full opening). `struct ConeArea { float2 Apex; float2 Direction; float Reach; bool Overlaps(UnitBody body); }`, made with its half angle, of which it keeps the side vector: the apex is the user's center, `Reach` = the user's radius + `Range`; a body counts when its circle touches the sector (its center inside, or its edge over one of the two sides or the arc). `SkillHits.CollectCone(in ConeArea cone, …)` = the sensor's circle filtered by `Overlaps`, same order and cap.
- `Swing.Direction` (unit `float2`): from the user's center to the intent's target at the swing's start; the two on one spot give (1, 0); zero for a skill that is no cone. The cone keeps it, wherever the target goes. A cone that covers nobody at the impact is wasted.
- AI and hand use: covered as `Enemy` is. As built, the swing start needs a living enemy to point at (else `InvalidTarget`) and is `OutOfRange` when the cone toward it covers nobody.
- Bake: `ConeAngle` 10…180 on `EnemiesInCone`, 0 on anything else; the rest as for `EnemiesAround`.
- Tooltip: "Hits every enemy in front", "Range 2, 90 degrees wide".

- [ ] **Step 1: Write the failing tests:** `ConeTests.HitsInFront_NotBehind`, `BodyEdgeOverSide_Hit`, `BodyJustOutsideSide_Missed`, `BodyOverApex_Hit`, `ArcIsEdgeToEdge`, `HalfCircle_180`, `TargetWalksBehind_ConeStays`, `TargetDies_OthersStillHit`, `SameSpot_NoNaN`, `NobodyLeft_Wasted`, `NeverOwnSide`, `AcrossWall_Hits`, `Cap_KeepsNearest`, `SameSeed_SameResult`; `Autobattle_Cleave_Used`; `Warrior_LearnsCleave`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md`, `skills.md`; `guidelines/content.md`. Commit `feat: cone skills and Cleave`.

### Task 3: shots that burst

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Bows and ranged attacks, Area hits); guidelines systems, tick, testing

**Files:**
- Modify: `Sim/Combat/Projectile.cs`, `SkillImpactSystem.cs`, `ProjectileFlightSystem.cs`, `SkillHits.cs` (`CollectArea` takes the target to hit first; `RaiseArea`), `Tests/EditMode/Support/SimStateHasher.cs`. `SkillContentBuilder.cs` needs nothing: Task 1's checks already allow a shot with an area.
- Test: `Tests/EditMode/Combat/BurstTests.cs` (new).

**Interfaces:**
- Consumes: Task 1's `CollectArea`, `AreaHitEvent`.
- Produces: `Projectile.SourceTeam` (`TeamKind`), `AreaRadius` (float, fixed at the launch) and `TargetPlace` (`float2`, world: the target's center at the last look). A projectile with an area whose target is lost (dead, gone, fallen since) flies on to `TargetPlace` and bursts there, and never turns back to the target (`Target` is `Entity.Null` from then on); one without an area is destroyed as before. A burst is centered on the target (or the place) and hits by `CollectArea`; each hit's `ShotWay` points away from the center, the target's own along the flight.
- The order of handling stays launch tick, shooter, target; a lost target has no id any more, so `Projectile.TargetId` (its `PersistentId`, taken at the launch) replaces the lookup.
- The burst's damage is credited per target as a shot's is; an effect keeps the shooter as its source.

- [ ] **Step 1: Write the failing tests:** `BurstTests.HitsEveryoneAroundTarget`, `NothingBeforeArrival`, `TargetDies_BurstsWhereItLastWas`, `TargetRecalled_BurstsWhereItLastWas`, `TargetRaisedSince_NotFollowed`, `LostTarget_NobodyThere_NoHit_EventStill`, `NoArea_TargetDies_StillGone`, `ShooterDead_StillHurtsEnemiesOnly_NoReward`, `TwoBurstsSameTick_Deterministic`, `ShotWay_AwayFromCenter`, `AreaOutsideShooterRange_StillHit`.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md`; `guidelines/tick.md` if the order's words change. Commit `feat: shots that burst`.

### Task 4: several hits in one use, and Double strike

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Hit timing), skills.md (Skill levels), character-graphics.md (the attack clip); guidelines systems, content, testing

**Files:**
- Modify: `SkillAsset.cs`, `ContentDefinitions.cs`, `ContentAssetConverter.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `CombatComponents.cs` (`Swing.HitsLeft`), `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `CombatRules.cs` (`CalculateHitInterval`), `UnitViews.cs` (a cone's later hits face its way), `UnitAnimator.cs`, `ClipPlayer.cs`, `UnitView.cs`, `PresentationConfig` (the hit frame held between hits), `UI/Common/ContentFacts.cs`, `SimStateHasher.cs`.
- Content: skill `double_strike`; `blade_storm`'s `HitIntervalTicks` 3 (for Task 5); the warrior's `Learnable`; the catalog.
- Test: `Tests/EditMode/Combat/MultiHitTests.cs` (new), `Content/ContentBlobTests.cs`, `Presentation/` (each hit's frame at its landing), `UI/ContentFactsTests.cs`.

**Interfaces:**
- Produces: `SkillAsset.HitCount` (int, 1 by default, at most `ContentBlobBuilder.MaxHitCount` = 10) and `HitIntervalTicks` (ticks between two hits at a speed of 100, scaled as `ImpactTicks` is, never below 1 tick). `Swing.HitsLeft`: the hits after the next one. `SkillImpactSystem` lands a hit, and with hits left the swing goes on: `StartTick` = this tick, `ImpactTick` = this tick + the scaled interval, `HitsLeft` − 1, so the unit stands on; its attack clip first holds the hit frame of the blow that landed (`PresentationConfig.HitHoldSeconds`, at most the interval), then winds up again so that the next hit's frame falls on its landing; a hit that reaches nobody ends the swing. Each hit uses the user's stats of its own tick, the level of the start; a cone keeps the start's direction. A shot with several hits launches one projectile a hit, each in its own tick, so the order key stays unique.
- Bake: `HitCount` 1…`MaxHitCount`, above 1 only on an active skill used on enemies that is nobody's basic attack; `HitIntervalTicks` 0…`MaxImpactTicks`, at least 1 with a `HitCount` above 1.
- `double_strike`: physical, `Enemy`, range 0.5, 2 hits of 100% (levels 2 and 3: 120%, 140%), interval 3, impact 4, cooldown 60, 8 mana, one- and two-handed swords and axes; learned at level 4 for 600 gold; levels 2 and 3 at character level 7 and 10 for 800 and 1600 gold. Placeholders.
- Tooltip: "2 hits, each:" before the damage line's text, on one line: "2 hits, each 100% of physical attack".

- [ ] **Step 1: Write the failing tests:** `MultiHitTests.TwoHits_IntervalApart`, `ManaAndCooldown_SpentOnce`, `EachHit_RollsOwn`, `TargetDiesAfterFirst_RestLost`, `TargetWalksOut_RestLost`, `MoveOrderBetweenHits_CancelsRest`, `RecallBetweenHits_NoHit`, `UserDiesBetweenHits_NoHit`, `Interval_ShortenedByAttackSpeed_AtLeastOneTick`, `AreaSkill_SecondHit_CollectsAgain`, `Cone_SecondHit_SameDirection`, `Shot_LaunchesOnePerHit`, `Unit_StandsAndStartsNothing_UntilLastHit`, `RaiseMidSwing_KeepsLevel`, `SameSeed_SameResult`; `UnitViewsTests.SecondHit_PlaysAttackAgain` (the views read the swing), `ConeSwing_FacesItsDirection`; `ItemContentTests` or a class test: `Warrior_LearnsDoubleStrike`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md` (Hit timing), `skills.md`; `guidelines/content.md`. Commit `feat: skills with several hits`.

### Task 5: upgrade passives

**Reviewers:** architecture, design, performance, ui
**Read:** design skills.md (Kinds, Weapon skills, Planned: skill upgrades), interface-bars-and-panels.md (What a skill … gives), interface-character-windows.md (Skills); guidelines systems, content, presentation-rules, testing

**Files:**
- Create: `Sim/Skills/SkillUpgrades.cs`, `Sim/Skills/SkillBonus.cs`, `Sim/Skills/KnownUpgrades.cs` (the rule over the `KnownSkill` buffer, which the UI asks too, as `KnownLevels`), `UI/Common/UpgradedSkill.cs`.
- Modify: `SkillAsset.cs`, `ContentDefinitions.cs`, `ContentAssetConverter.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `CombatComponents.cs` (`Swing.ExtraAreaRadius`), `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `SkillHits.cs` (`CollectTargets` takes the extra area), `ContentBlobBuilder.cs`, `UI/Common/ContentFacts.cs`, `SkillTooltip.cs`, `SkillUser.cs`, `SkillUseCheck.cs`.
- Content: passives `second_spin` (warrior; Blade storm +1 hit; level 8, 1500 gold) and `bursting_shot` (archer; Power shot +1 tile of area; level 6, 1000 gold), category Class; the catalog. `power_shot` gets no area of its own.
- Test: `Tests/EditMode/Skills/SkillUpgradeTests.cs` (new), `Content/ContentBlobTests.cs`, `Content/ItemContentTests.cs`, `Authoring/ContentAssetConverterTests.cs`, `UI/ContentFactsTests.cs`, `UI/SkillsWindowRequirementsTests.cs`, `UI/BottomBarRequirementsTests.cs`.

**Interfaces:**
- Consumes: Task 1's `AreaRadius`, Task 3's `Projectile.AreaRadius`, Task 4's `HitCount`, `Swing.HitsLeft`.
- Produces: `SkillAsset.UpgradedSkill` (a `SkillAsset`), `ExtraHits` (int), `ExtraAreaRadius` (float), a passive only; on `SkillBlob` `UpgradedSkillId`, `ExtraHits`, `ExtraAreaRadius`. `struct SkillBonus { int Hits; float AreaRadius; }`. `struct SkillUpgrades` (lookups in `OnCreate`, `Update` like `SkillLevels`): `SkillBonus Of(Entity user, ref SkillBlob skill, BlobAssetReference<ContentBlob> content)`, the sum over the user's `KnownSkill`s that upgrade the skill and whose `SkillRequirements` are met; an enemy has none. `SkillExecutionSystem` asks it once, when the swing starts: `Swing.HitsLeft` = `HitCount` + `Hits` − 1, `Swing.ExtraAreaRadius`.
- Bake: an upgrade names a known active skill that is used on enemies, nobody's basic attack and no toggle; it gives extra hits, extra area or both, never below 0; at most `MaxHitCount` in all with every upgrade of the skill added; extra hits need the skill's `HitIntervalTicks` ≥ 1; extra area only on an `Enemy` skill. An upgrade passive has no `Raises`.
- Tooltips: the passive's, "Blade storm: 1 more hit", "Power shot: also hits enemies within 1 of the target" ("its area reaches 0.5 farther" for a skill with an area of its own). The upgraded skill's own lines count the character's working upgrades where the tooltip knows the character (`SkillUser`), as a shot's range does; the content's values elsewhere.

- [ ] **Step 1: Write the failing tests:** `SkillUpgradeTests.ExtraHit_BladeStormTwice`, `ExtraArea_PowerShotBursts`, `ExtraArea_TargetDies_FliesOn`, `TwoUpgrades_AddUp`, `RequirementUnmet_NoBonus`, `LearnedMidSwing_CountsFromNext`, `NotKnown_NoBonus`, `OtherSkill_Unchanged`, `Enemy_NoBonus`; `ShippedUpgrades` (content); the bake refusals; `ContentFactsTests.Upgrade_NamesItsSkill`, `UpgradedSkill_ShowsWorkingUpgrades`, `UpgradedSkill_GearOff_ShowsOwn`.
- [ ] **Step 2:** Implement as above. The name in the passive's line is the skill's display name, from `ContentAssetIndex`, as the windows have it.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/skills.md` (the planned section becomes built), the interface files; `guidelines/content.md`. Commit `feat: skill upgrades`.

### Task 6: areas on the screen

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md (effects), character-graphics.md; architecture presentation-units-and-world.md, art-pipeline.md; guidelines presentation-rules, performance-tests, testing

**Files:**
- Modify: `SkillAsset.cs` (`SpriteClip AreaClip`; `SpriteClip[] ConeClips`, nine; presentation only), `Presentation/ContentAssetIndex.cs`, `Hits/CombatEvents.cs` (`Areas`), `Hits/HitEffects.cs`, `Hits/HitWays.cs` if the burst's way needs it, `Performance/StressTests.cs`, `Tests/PlayMode/ScreenshotTour.cs`.
- Content: `blade_storm` and `power_shot` get their `AreaClip`, `cleave` its `ConeClips`, from the art of Task 11 (its PNGs imported here).
- Test: `Presentation/HitEffectsTests.cs`, `Content/HitArtImportTests.cs`.

**Interfaces:**
- Consumes: Task 1's `AreaHitEvent`.
- Produces: `HitEffects` plays the skill's `AreaClip` once at each area event's place, not lifted, over the units on the overlay layer, in the trails' order below the stars (the art leaves out the strip where the user's body stands). A cone's clip is picked by its direction on the screen out of 16: nine are drawn, from straight up to straight down on the right side, the left ones mirrored. All are counted under `HitEffectMax`; an attacker whose swing landed an area with a clip this tick has no weapon trail (the ring is its trail); a shot that bursts takes nothing from its shooter's blow. A skill without a clip shows none. No allocation once warm.
- `StressTests`: `WalledLocations_500Units_AreaSkills_TickUnderCeiling` (the crowd with Blade storm and Cleave looped on every tank, each tank knowing `second_spin`; the test asserts that second hits landed) and `WalledLocations_500Units_BurstingShots_TickUnderCeiling` (the crowd with a bow in every tank's hand, Power shot looped and `bursting_shot` known; the test asserts that shots burst), both under `TickCeilingMs`, `HitEffects_50Areas_SyncUnderCeiling` under `ViewSyncCeilingMs`. Run on the PC at the milestone's end.

- [ ] **Step 1: Write the failing tests:** `Area_ClipAtItsPlace`, `Area_NobodyHit_StillShown`, `AreaAttacker_NoTrail`, `Area_NoClip_TrailStays`, `Area_OtherLocation_NotShown`, `Cone_SixteenWays_RightClipAndMirror`, `EveryAreaSkill_HasAClip` (shipped content, skills an upgrade gives an area included); the three stress cases.
- [ ] **Step 2:** Implement as above; the tour gains `56-blade-storm`, `57-cleave` and `58-burst` (47 to 55 are the maps' edges).
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `presentation-units-and-world.md`, `guidelines/testing.md`. Commit `feat: area effects on the screen`.

### Task 7: the basic attack setting

**Reviewers:** architecture, design, performance, ui
**Read:** design combat.md (Autobattle), interface-character-windows.md (Stats), README.md (saves); guidelines systems, content, saving, presentation-rules, testing

**Files:**
- Create: `Sim/Skills/BasicAttackUse.cs`, `Sim/Skills/SetBasicAttackUseSystem.cs`; `Tests/EditMode/AI/BasicAttackUseTests.cs`. Move: `UI/Settings/SettingsSwitch.cs` to `UI/Common/CheckBox.cs`, the settings' check box, now the stats window's too.
- Modify: `RosterRequests.cs`, `ICharacterCommandSender.cs`, `CharacterCommandSender.cs`, `CharacterFactory.cs`, `ContentAssets/ClassAsset.cs` and its bake, `LoopedSkills.cs`, `CharacterDecisionSystem.cs`, `DecisionContext.cs`, `SkillUsability.cs`, `Save/Records/CharacterRecord.cs`, `SaveWriter.cs`, `CharacterRestorer.cs`, `Presentation/Stats/StatsReader.cs`, `StatsSnapshot.cs`, `UI/Stats/StatsWindowFactory.cs`, `StatsController.cs`, `StatsView.cs`, `StatsWindow.prefab` and the art manifest's `stats` block (16 px taller), `SetGroupTacticsSystem.cs` (its place in the chain), `AutobattleTargets.cs` and `TargetPick.cs` (names: the attack reach), `SimStateHasher.cs`.

**Interfaces:**
- Produces: `BasicAttackUse : IComponentData { bool IsHeldBack; }` on every character; `SetBasicAttackUseRequest { Entity Character; bool IsHeldBack; }`; `ClassAsset.HoldsBackBasicAttack` (false on every shipped class so far), what a new character starts with. `CharacterRecord.HoldsBackBasicAttack` (`bool?`): a save without it loads the class's value, silently.
- Autobattle only, and only when held back: `LoopedSkills.TryFindAttackReach(Entity character, ref DecisionContext context, out SkillReach reach)`: the shortest range among the looped slots' skills used on enemies that nothing refuses but their cooldown (`SkillUsability.CheckBesidesCooldown`), needing a clear line when any of them does, so each of them can strike from there. With one: the character walks as `Engage` walks, by that reach, stands once it covers the target, and never starts its basic attack, an enemy beside it included; the target search asks for the same reach. With none: as when it is not held back.
- A character under manual control is not touched: an attack order is a basic attack.
- The stats window: a check box under the sliders, "Basic attack between skills", checked when not held back; tooltip "On autobattle, attacks with the weapon while looped attack skills cool down. Off: waits for them at their range. Attacks anyway when none of them can be used."

- [ ] **Step 1: Write the failing tests:** `BasicAttackUseTests.On_AttacksWhileCoolingDown`, `BasicAttackOff_StandsAtShortestReach`, `BasicAttackOff_BothLoopedSkillsUsed`, `BasicAttackOff_EnemyAdjacent_NoBasicAttack`, `BasicAttackOff_NoMana_Attacks`, `BasicAttackOff_GearMissing_Attacks`, `BasicAttackOff_NothingLooped_Attacks`, `BasicAttackOff_OnlyBuffsLooped_Attacks`, `BasicAttackOff_LineBlocked_WalksOn`, `BasicAttackOff_ManualOrder_Attacks`, `Request_Sets`, `Request_NotACharacter_Refused`, `NewCharacter_TakesItsClassValue`; the save round trip and `OldSave_TakesItsClassValue`; `StatsControllerTests.BasicAttackBox_ShowsAndSends`.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md`, `interface-character-windows.md`, `README.md` (saves). Commit `feat: a setting for the basic attack between skills`.

### Task 8: the elemental mage's first version

**Reviewers:** architecture, design, ui
**Read:** design characters-and-progression.md (Classes, First versions of classes), combat.md (Bows and ranged attacks, Autobattle), items-and-enhancement.md, interface-village-windows.md (The tavern window), interface-bars-and-panels.md; guidelines systems, content, testing

**Files:**
- Modify: `SkillAsset.cs` (`string ShotText`, presentation only, required with a `ProjectileSpeed`), `ContentAssetConverter.cs` (refuses a shot without it, as without a sprite), `ContentAssetIndex.cs`, `ContentFacts.cs`.
- Content: class `elemental_mage` (not a starter; 70 health +7, 8 attack +1, 16 magic attack +2, 2 defense +1, 2 magic defense +1, 120 mana +6, the warrior's crits, body and look; basic attack `slash`, `HoldsBackBasicAttack`; `StartingGear` `wooden_staff`, `cloth_armor`). Skills, both known from the start and for both staff types: `fireball` (range 6, 200/230/260% magic, speed 9, area 1.5, 15 mana, cooldown 80, impact 5; levels 2 and 3 at character level 4 and 7 for 400 and 1000 gold) and `spark` (range 5, 70/80/90% magic, no area, no mana, cooldown 15, impact 3, speed 10; levels 2 and 3 at character level 3 and 6 for 200 and 600 gold). Item `wooden_staff` (one-handed staff, rank 0, 300 gold, +4 magic attack, no `BasicAttack`), in `general_store`. The bows' and shots' `ShotText`. The catalog.
- Test: `Integration/MageTests.cs` (new), `Support/FarmRun.cs` and `FarmResult.cs` (new: the farm run that `ArcherTests` and `MageTests` share), `Support/ShippedContent.cs` (`Create`, moved from `ArcherContent`), `Content/ItemContentTests.cs`, `Content/ContentUiFieldsTests.cs` (the shots' words are no part of the blob, so not `ContentBlobTests.cs`), `Authoring/ContentAssetConverterTests.cs`, `Presentation/ContentAssetIndexTests.cs`, `UI/ContentFactsTests.cs`, `UI/ItemCardTests.cs`, `UI/Tavern/TavernControllerTests.cs`.

**Interfaces:**
- Consumes: Tasks 1, 3, 6, 7.
- `ShotText`: "Shoots an arrow", "Throws a ball of fire", "Shoots a spark": the first line of a shot's tooltip and the start of the weapon card's line, instead of the arrow words in `ContentFacts` (so the card's "Shoots arrows: 250%…" is "Shoots an arrow: 250%…").
- The staff's basic attack stays the class's melee `slash`, physical.
- A character's row in the groups window and on the tavern's Appearance tab says "Level N, <class>" (`RosterCharacter.DescribeLevelFirst`), whole in a tooltip: "Elemental mage, level N" doesn't fit them, and the cut took the level.

- [ ] **Step 1: Write the failing tests:** `MageContent` (gear, skills, needs), `Mage_NotAStarter`, `Hire_Mage_BothSkillsLooped`, `Autobattle_Mage_FireballThenSparks_KeepsDistance`, `Fireball_BurstsOnAPack`, `Fireball_WithoutStaff_Skipped`, `EveryShot_HasItsWords`, `Tavern_ListsMage`, `Mage_Farms` (integration), `Hire_Mage_HoldsBackBasicAttack`, `Mage_OutOfStaff_AttacksByHand`.
- [ ] **Step 2:** Implement as above; the tour gains `59-mage-fireball`.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/` (characters, items, skills, character-graphics). Commit `feat: the elemental mage's first version`.

### Task 9: a skill used by hand at a place or an enemy, in the simulation

**Reviewers:** architecture, design, performance
**Read:** design interface-and-graphics.md (Controls), combat.md (Area hits); guidelines systems, tick, testing

**Files:**
- Create: `Sim/Combat/SkillAim.cs`; `Tests/EditMode/AI/AimedUseTests.cs`.
- Modify: `RosterRequests.cs` (`UseSkillBarSlotRequest.Aim`), `CharacterComponents.cs` (`ManualOrder.UseAim`), `ManualCommandSystem.cs`, `ManualOrders.cs`, `DecisionContext.cs`, `HandUseTarget.cs`, `UnitComponents.cs` (`ActionIntent.Aim`), `CombatComponents.cs` (`Swing.Aim`), `SkillExecutionSystem.cs`, `SkillImpactSystem.cs`, `SkillHits.cs`, `ContentBlob.cs`, `HandUseRefusal.cs` (the words "Nothing to aim at."), `ISimCommandSender.cs`, `SimCommandSender.cs`, `SimStateHasher.cs`; in `ShotLine.cs`, `Projectile.cs`, `AreaHitEvent.cs` and `UnitViews.cs` only comments.

**Interfaces:**
- Produces: `enum AimKind : byte { None = 0, Unit = 1, Place = 2 }`, `struct SkillAim { AimKind Kind; Entity Unit; float2 Place; }` (`Place` in world coordinates). `ISimCommandSender.UseSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, in SkillAim aim)`. `SkillBlob.IsAimed`: a cone, or an `Enemy` skill with an area of its own (an upgrade's area doesn't make Power shot an aimed skill). `SkillAim.Clamped(float2 user, float reach)`: the place, no farther than the reach from the user's center.
- `Place` on an aimed skill: a cone's `Swing.Direction` points at it; an `Enemy` skill with an area lands around the clamped place, thrown there when it is a shot (`TargetPlace`, no target); its `Swing.Direction` is the way there, so the view turns to it. A later hit of several goes to the same place. It needs no enemy: mana and cooldown are spent on empty ground too. The clamp is taken when the use is handled, from where the user stands then. A shot's line to the place blocked: refused, "No clear shot.". `Place` on any other skill counts as `None`.
- `Unit`: the living enemy it names while the skill's reach covers it, else as `None`; on an aimed skill used without the mouse (tests, a later gamepad) as `None`.
- A non-finite place is refused ("Nothing to aim at."). Two uses in one tick that differ only by the aim: the first in the order stays, the aim is part of the key.

- [ ] **Step 1: Write the failing tests:** `AimedUseTests.Cone_AtPlace_TurnsThere`, `Cone_EmptyGround_Spent`, `Cone_PlaceOnUser_NoNaN`, `Fireball_AtPlace_BurstsThere`, `Fireball_PastRange_BurstsAtEdge`, `Fireball_BehindWall_Refused_NothingSpent`, `Fireball_NoEnemyNear_Thrown`, `Fireball_WaitsForSwing_ClampedFromNewSpot`, `Unit_InReach_TakesIt_OverAttackOrder`, `Unit_OutOfReach_UsualTarget`, `Unit_DiedMeanwhile_UsualTarget`, `Unit_Ally_Ignored`, `Place_OnPlainSkill_UsualTarget`, `BladeStorm_AimIgnored`, `NotFinite_Refused`, `TwoAims_SameTick_Deterministic`, `ModeChange_DropsAim`. *(Replaced by Task 5 of `2026-12-23-skill-walk-to-target.md`: a place past the reach is walked up to, not cut to it, so `SkillAim.Clamped` is gone; `Fireball_PastRange_BurstsAtEdge` became `Fireball_PastRange_WalksUpAndBurstsThere`, `Fireball_WaitsForSwing_ClampedFromNewSpot` became `Fireball_WaitsForSwing_MeasuredFromNewSpot`, and `Fireball_BehindWall_Refused_NothingSpent` became `Fireball_BehindWall_WalksToClearLine`.)*
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `combat.md`. Commit `feat: skills used by hand at a place`.

### Task 10: aiming with the mouse

**Reviewers:** architecture, design, ui, performance
**Read:** design interface-and-graphics.md (Controls), interface-bars-and-panels.md (Hotkeys, slots); architecture presentation.md; guidelines presentation-rules, testing

**Files:**
- Create: `Presentation/Input/Aiming.cs`, `Presentation/Input/AimedPlace.cs`, `AimedPlaceReader.cs`, `Presentation/Units/AimShape.cs`; `Tests/EditMode/Presentation/AimingTests.cs`, `AimShapeTests.cs`.
- Modify: `PlayerOrders.cs`, `CharacterOrders.cs`, `WorldInput.cs`, the input actions (World `CancelAim`, the right button), `PresentationLoop.cs`, `PresentationInstaller.cs`, `PresentationConfig.cs` (the shape's fill, edge, blocked and range colors), `UI/BottomBar/BottomBarController.cs`, `UI/UiLoop.cs`, `ScreenshotTour.cs`, `StressTests.cs` if the shape allocates or costs.

**Interfaces:**
- Consumes: Task 9's `SkillAim`, `IsAimed`, `Clamped`.
- `Aiming`: `Begin(Entity character, int slot, in SkillBarSlot seen)`, `bool IsOn`, `bool TryCancel()`, `bool TryStrike(Vector2 screenPosition)`, `Sync()`. A slot's click or key: an aimed skill that nothing refuses now begins it (a refused one says why, as today, and begins nothing); the same slot again strikes at the cursor (over the UI it does nothing and aiming goes on; *replaced: it does nothing anywhere, Task 4 of `2026-12-23-target-aiming.md`*), another slot switches to it. A left click in the world strikes and orders nothing else; over the UI it does what the UI does and aiming goes on. Right click or `Esc` ends it: a right click on a bar slot too, looping nothing, over the rest of the UI it is the UI's; `Esc` after the save message, a drag, a question and a typed-in field, before the card and the windows. A strike sends one request and ends the aiming.
- It ends by itself when the character no longer takes orders (`CharacterOrders.TakesOrders`), another one is selected, the slot holds something else, the skill can't be used any more (gear, mana), or a modal popup opens.
- Any other skill used on enemies sends `Unit` with the enemy under the cursor at the key's press, by `WorldPointer`'s own pick; from a click on the slot the cursor is on the bar, so `None`.
- `AimShape`: one mesh in the ground plane through `IsoProjection`, under the units: the range's thin ring, and the circle (`AreaRadius`, with the character's upgrades) at the clamped place or the cone toward the cursor; red when the line to the place is blocked (`ShotLine`, read-only, the simulation's own rule). Rebuilt only when the place, the character's feet or the color changed; no allocation once warm.

- [ ] **Step 1: Write the failing tests:** `AimingTests.Key_BeginsAiming_SendsNothing`, `Click_Strikes_OneRequest_NoMove`, `SecondPress_StrikesAtCursor`, `OtherSlot_Switches`, `RightClick_Ends`, `Esc_Ends_WindowsStay`, `Click_OverUi_KeepsAiming`, `NotReady_SaysSo_NotBegun`, `BladeStorm_GoesAtOnce`, `PlainSkill_TakesEnemyUnderCursor`, `CharacterDies_Ends`, `Recalled_Ends`, `Autobattle_Ends`, `OtherSelected_Ends`, `SlotChanged_Ends`, `GearOff_Ends`, `ModalOpens_Ends`; `AimShapeTests.CircleAtPlace`, `PastRange_AtEdge`, `ConeTurnsToCursor`, `Blocked_Red`, `Steady_NoRebuild_NoAllocation`, `UpgradedRadius_Drawn`.
- [ ] **Step 2:** Implement as above; the tour gains `60-aim-cone` and `61-aim-circle` (01 to 59 are taken).
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `interface-bars-and-panels.md`; architecture `presentation.md`. Commit `feat: aiming skills with the mouse`.

### Task 11: the art (cloud)

**Reviewers:** none of its own; the imports are reviewed with Tasks 1 to 8.

Runs first, on `plan06-m6-area-art`, by the repo's scripts and the skill `pit-pixel-art`. Projectiles (pivot in the middle, pointing right): `fireball`, `spark`. Effects, sheets of frames like `hits`, each on the isometric ground: `blade_storm_ring` (a flat ring around the feet, for a radius of 1.3 tiles from the center), `arrow_burst` (1 tile), `fire_burst` (1.5 tiles), `cleave_0` to `cleave_8` (a 90 degree sweep reaching 2.3 tiles from the center, nine ways on the screen from straight up over right to straight down). Gear sheet: `wooden_staff`, all clips. Icons 32×32: `wooden_staff`, `blade_storm`, `cleave`, `double_strike`, `second_spin`, `bursting_shot`, `fireball`, `spark`, and the class icon `elemental_mage`. The aiming shapes are meshes and need no art.

### M6 end

As M5's: the whole-PR review (architecture, design, performance, ui), its fixes as `fix: milestone review findings`; on the PC, once: the speed tests, the full PlayMode suite, the tour (the full EditMode suite runs on GitHub with each push); the Status line, `roadmap.md` and the design README last; Yura's go before merge.

---

## M7 — taunt, resurrection, the healer (detailed)

Branch `plan06-m7-taunt-resurrection`, its art on `plan06-m7-taunt-resurrection-art`. The code is written in `E:\MyProjects\Pit` once M6's follow-ups (`plan06-m6-follow-ups`) are merged and the PC is free; this branch then merges `main`. Yura's answers on 2026-12-23 (M7 thread):

1. A heal may grow with the healer's magic attack (150% on level 1 of the healer's heal); potions and Second wind stay a share of max health.
2. Autobattle heals the most wounded ally, not the first in the group's order.
3. The healer has a weak ranged spell without a mana cost, and its new characters hold their basic attack back, as the mage's do.
4. Taunt: every enemy within 4 tiles attacks only the taunter for 6 s; no damage; cooldown 15 s, 10 mana. **While it lasts the damage those enemies deal is halved** (Yura's addition).
5. It lands by the debuff rule (chance, debuff resist). **The boss gets a base resistance of 30%** (Yura's addition).
6. Taunted enemies follow the taunter wherever it goes; one that can't get at it picks its target as usual; with the taunter dead the taunt ends at once.
7. **Autobattle uses it as any attack skill, also alone** (Yura refused the builder's "only when an enemy attacks another member").
8. Learned by the warrior at level 3 for 500 gold, with any weapon; three levels, each with a shorter cooldown: 15, 13, 11 s.
9. On the screen: a wave on the ground, and a red sign over a taunted enemy's head.
10. A raised member has 30% of its health and the same share of its mana; the skill's levels: 30, 45, 60%; the scroll always 30%.
11. The skill: from 5 tiles, a 2 s cast, cooldown 60 s, 40 mana. The scroll: at once, as every consumable, from 2 tiles, a cooldown of its own of 60 s; sold in the general store for 200 gold (drops come with Plan 08).
12. The member takes 1 s to get up and can't be hit meanwhile; no protection after that.
13. Autobattle raises by the group's order, the leader's place first; two never raise the same one.
14. A body in range is raised in a fight too; autobattle walks to a farther one only while no enemy is near, as to loot. By hand: the body under the cursor, else the nearest.
15. The healer's first version, in the tavern: a wooden wand and the cloth armor; from the hire it knows the heal, the resurrection and the spell, on its bar in this order.

Rejoin stays free, at once and at full health (Yura, 2026-12-20). **[builder]** An objection Yura saw: near the entry that makes a resurrection nearly worthless; it pays off far from it and on autobattle, and a Rejoin delay (`RejoinDelayTicks`) would be the balance pass's answer.

**[builder]** calls:

- **Halved damage** is a new stat, `DamageDealt` (percent points added to every hit's final damage; 0 without modifiers), not a cut of the attack stats: at half its attack a bandit would lose far more than half its damage against a level 5 warrior (15 attack, 8 defense: 7 damage; at half attack 1). Damage over time isn't changed by it (told to Yura).
- **30% resistance** is a debuff resist of 43 on the rat king: 100 / 143, so a sure debuff lands 7 times of 10. A resist of 30 would let 77% through (`EffectRules.CalculateLandChancePermille`). It counts for every debuff.
- A taunt is an ordinary debuff, exclusive with itself: a later one of the same or a higher level takes the enemy over, one of a lower level is refused. It makes no `LastAttacker`. A swing begun before it lands where it was aimed.
- A looped taunt is no attack to wait for: a character that holds its basic attack back waits only for skills that deal damage.
- A resurrection targets a fallen member of the user's own group; its range is measured from the user's edge to the body's place, walls don't matter. A cast whose target got up, rejoined or was recalled meanwhile is wasted, as any swing; Rejoin and Recall end a rise that has begun.
- A raised member doesn't lead before it is near its group, by Rejoin's rule (`Rejoining`); standing near, it leads in the same tick. Enemies it had hit before its fall have forgotten it. A stance that was working at its fall works at once if the mana pays for one drain; one that slept wakes by its usual rule (`ToggleWakePercent`).
- The heal, the resurrection and the spell need a wand. A heal shows no crit and no spread, as before.
- The rise is not saved: a member saved while it gets up loads as dead.

**Size:** six code tasks and the art.

**Review Focus for M7:**

1. The taunter dies, is recalled, or falls and is up again within the taunt's 6 s: no enemy stays on it, or halved. → `TauntTests.TaunterDies_TauntEnds`, `TaunterRecalled_TauntEnds`, `TaunterRejoinedAtOnce_TauntEnds`.
2. Two raisers and one body, in one tick or one after the other. → `ReviveTests.TwoCasts_SameTick_OneRise_SecondWasted`, `Autobattle_TwoHealers_OneBody_OnlyOneCasts`.
3. Rejoin, Recall or a wipe during the cast or the rise: no double unit, no body left behind. → `ReviveTests.RejoinDuringCast_Wasted`, `RejoinDuringRise_ArrivesAtEntryOnce`, `RecallDuringRise_NothingLeft`, `RaiserDiesDuringRise_StillRises`.
4. A body under living units, or right beside a wall. → `ReviveTests.UnitsOnBody_PushedApart_NobodyInWall`.
5. A healer or a scroll carrier on autobattle that can't do anything with a body: it must not stand by it for ever. → `Autobattle_BodyUnreachable_FightsOn`, `Autobattle_SkillCoolingDown_DoesNotWalk`, `Autobattle_NoScrollLeft_SlotSkipped`.

Every code task's Step 3 is the same: the affected EditMode tests green in the open editor, the compile checks (PIT0001 to PIT0004) and `tools/format.ps1` clean.

### Task 1: taunt in the simulation

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Enemies, Buffs and debuffs, Autobattle), skills.md; guidelines systems, tick, content, testing

**Files:**
- Create: `Sim/Effects/TauntRule.cs`; `Tests/EditMode/Combat/TauntTests.cs`.
- Import from Task 7: `taunt_wave`, the icons `taunt` and `taunted`.
- Modify: `Sim/Stats/StatType.cs` (`DamageDealt = 190`), `StatBlock.cs`, `StatRules.cs`, `Sim/Combat/CombatRules.cs`, `SkillHits.cs`, `Sim/Content/UnitContentChecks.cs`, `ClassContentBuilder.cs`, `EnemyContentBuilder.cs`, `SkillContentBuilder.cs`, `ContentDefinitions.cs`, `ContentBlob.cs`, `ContentAssets/EffectAsset.cs`, `Authoring/ContentAssetConverter.cs`, `Sim/Effects/EffectTickSystem.cs`, `Sim/AI/EnemyDecisionSystem.cs`, `LoopedSkills.cs` (`TryFindAttackReach`), `UI/Common/ContentFacts.cs`, `StatLine.cs`, `UI/Stats/StatsView.cs`, `StatRowView.cs`, `Presentation/UiConfig.asset`, the tooltips of `ClassAsset`, `EnemyAsset` and `StatModifierEntry`.
- Content: effect `taunted` (debuff, `IsTaunt`, 60 ticks, `DamageDealt` flat -50, its icon); skill `taunt` (`EnemiesAround`, `Range` 4, `AreaClip` `taunt_wave`, no damage, physical, category Debuffs, impact 4, cooldown 150, 10 mana, chance 1000, no weapon; `Raises` at character level 6 and 9 for 700 and 1400 gold with cooldowns 130 and 110, all else the same); the warrior's `Learnable` (level 3, 500 gold); `rat_king` `DebuffResist` 43; the catalog.
- Test: also `Stats/`, `Combat/CombatRulesTests.cs`, `Content/ContentBlobTests.cs`, `Content/ContentUiFieldsTests.cs`, `AI/BasicAttackUseTests.cs`, `UI/ContentFactsTests.cs`, `UI/StatsControllerTests.cs`.

**Interfaces:**
- Produces: `StatBlock.DamageDealt` (percent points, base 0 on every class and enemy, refused otherwise as `ShotRange` is; final = the sum of flat times the percent rule, never below -100). `CombatRules.ApplyDamageDealt(int damage, int damageDealt)` = damage × (100 + damageDealt) / 100, rounded half up, never below `MinDamage`; `SkillHits.Request` applies it last, after the crit, from `HitOrigin.Stats` (so a shot keeps what its shooter had when it left).
- `EffectAsset.IsTaunt` (bool), `EffectBlob.IsTaunt`; the bake refuses it on a buff and on an effect that any skill not used on enemies, or an enemy's skill, applies (a character has no AI to turn).
- `struct TauntRule`, built on demand from `LivingUnits`, a read-only `Fallen` lookup, a read-only `ActiveEffect` buffer lookup and the content: `bool Holds(in ActiveEffect effect, ref EffectBlob blob, Entity taunted, uint tick)`: the source is alive in the taunted unit's location and `Fallen.HasFallenSince(appliedTick)` is false, with appliedTick = tick − 1 − (`FullTicks` − `RemainingTicks`), asked before this tick's decrement (an effect applied in tick T first counts down in T + 1, and a fall in T itself ends the taunt); `bool TryGetTaunter(Entity unit, uint tick, out Entity taunter)`. `EnemyDecisionSystem.TryFindTarget` asks it first: the taunter, at any distance, when the enemy `CanGetAt` it, else its usual choice. `EffectTickSystem` asks `Holds` before it counts the effect down and ends a taunt that no longer holds, with its modifiers.
- `LoopedSkills.TryFindAttackReach` counts only looped skills whose level `Damages`.
- `UiConfig.StatLines` gains `DamageDealt` ("Damage dealt", Percent, a description) with a new `StatLine.IsInTooltipsOnly`: the stats window makes no row for such a line (its list is full, and no shipped content changes this stat on a character).
- Tooltip: the effect's lines "Attacks only the taunter" and "Damage dealt -50%"; the skill's as any area skill's.
- The enemy's chunk still holds 16 (the stat takes 8 bytes of the 28 left after M6): a test asserts `Capacity`; if it fails, `ActionIntent.Aim` and `Swing.Aim` keep only a place and a flag (16 bytes back).

- [ ] **Step 1: Write the failing tests:** `TauntTests.EnemiesInRadius_TurnToTaunter`, `OutsideRadius_Unchanged`, `NearerCharacter_Ignored`, `TaunterWalksAway_FollowedPastAggroRange`, `TaunterUnreachable_NearestInstead`, `TauntRunsOut_NearestAgain`, `SwingInProgress_LandsOnOldTarget`, `TaunterDies_TauntEnds`, `TaunterRecalled_TauntEnds`, `TaunterRejoinedAtOnce_TauntEnds`, `TaunterFallsInLandingTick_RejoinedNextTick_TauntEnds`, `Taunt_NoLastAttacker`, `HigherLevel_ShorterCooldown`, `StatsWindow_NoDamageDealtRow`, `SecondTaunter_SameOrHigherLevel_TakesOver`, `TwoTauntsInOneTick_HigherIdWins`, `SecondTaunter_LowerLevel_Refused`, `Taunted_DealsHalf` (after defense, spread and crit), `Taunted_NeverBelowMinDamage`, `Taunted_PoisonUnchanged`, `ArcherTauntedMidFlight_ArrowFull`, `RatKing_ResistsAboutThreeInTen` (1000 seeded rolls within 670 to 730), `DefendMode_TauntedEnemyCountsAsAttacker`, `Autobattle_Alone_Used`, `BasicAttackOff_OnlyTauntLooped_Attacks`, `Enemy_ChunkHoldsSixteen`, `Warrior_LearnsTaunt`, `SameSeed_SameResult`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks; the speed tests `WalledLocations_500Units*` once.
- [ ] **Step 4:** `docs/design/combat.md` (the planned section becomes built), `skills.md`, `world-and-locations.md`, `interface-bars-and-panels.md` (the tooltip's lines); `guidelines/content.md`, `systems.md` (the shared rule structs), `tick.md` (beside "An enemy's attacker"). Commit `feat: taunt`.

### Task 2: taunt on the screen

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md (hit effects, health bars), character-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, performance-tests, testing

**Files:**
- Create: `Presentation/Units/UnitMarks.cs`; `Tests/EditMode/Presentation/UnitMarksTests.cs`.
- Modify: `ContentAssets/EffectAsset.cs` (`Sprite? Mark`, presentation only), `Presentation/ContentAssetIndex.cs`, `UnitViews.cs`, `UnitView.cs`, `UnitViewFactory.cs`, `PresentationInstaller.cs`, `PresentationConfig` (`MarkOffset`, `MarkOrder`; `LootLabelOrder` and `NumberOrder` one higher), `Tests/PlayMode/ScreenshotTour.cs`.
- Content: `taunted`'s `Mark`, `taunt_mark` from Task 7.

**Interfaces:**
- Produces: a unit that holds an effect with a `Mark` shows the sprite over its head, above the health bar when it has one, never mirrored; of several the oldest; none on corpses and bodies. Effects are read once a tick, only of units whose `ActiveEffect` buffer isn't empty; no allocation once warm. M8's stun uses the same field.

- [ ] **Step 1: Write the failing tests:** `Taunted_ShowsMark`, `Ends_MarkGone`, `WoundedUnit_MarkAboveBar`, `EffectWithoutMark_None`, `UnitDies_MarkGone`, `PooledView_NoMarkLeft`, `OtherLocation_NotShown`.
- [ ] **Step 2:** Implement as above; a tour stop with a taunted pack (the next free number).
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `presentation-units-and-world.md`. Commit `feat: the taunt on the screen`.

### Task 3: resurrection in the simulation (used through an order; by hand and autobattle: Task 4)

**Reviewers:** architecture, design, performance
**Read:** design characters-and-progression.md (Groups, Death), combat.md (Hit timing), interface-and-graphics.md (Controls); guidelines systems, tick, requests, locations-and-groups, content, testing

**Files:**
- Create: `Sim/Roster/ReviveRequest.cs`, `ReviveSystem.cs`, `RiseEvent.cs`, `FallenReach.cs`; `Tests/EditMode/Roster/ReviveTests.cs`.
- Modify: `Sim/Content/SkillTarget.cs` (`FallenAlly = 60`), `ContentAssets/SkillAsset.cs`, `SkillLevelEntry.cs`, `ContentDefinitions.cs`, `ContentAssetConverter.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `Sim/Roster/FallenBody.cs`, `HealGroupSystem.cs` (its order), `Sim/Units/UnitFactory.cs`, `EntryFormation.cs`, `Sim/Core/SimConfig.cs`, `Authoring/SimConfigAuthoring.cs`, `Sim/Combat/SkillHits.cs`, `UI/Common/ContentFacts.cs`, `SlotLooks.cs`, `Tests/EditMode/Support/SimStateHasher.cs`, `TestConfig.cs` (`RiseTicks = 10`), `Core/SystemOrderTests.cs`. For a stance that sleeps through a fall also `Sim/Progression/CharacterDeathSystem.cs` (death wakes no toggle any more), `Sim/Roster/RejoinRaise.cs` with its two callers and `RecallGroupSystem.cs` (these wake them), `ActiveToggle.cs`, `ActiveToggleEditor.cs` (comments) and `Tests/EditMode/Skills/ToggleTests.cs`; `Sim/Combat/CombatRules.cs` (the share); `Tests/EditMode/Support/ReviveContent.cs` (the test skill and wand).
- Content: skill `resurrection` (magic, `FallenAlly`, range 5, impact 20, cooldown 600, 40 mana, `RevivePercent` 30, wand; levels 2 and 3 at character level 5 and 8 for 800 and 2000 gold: 45 and 60; category Buffs). It is on no class until Task 6; the tests give it to a character.

**Interfaces:**
- Produces: `SkillTarget.FallenAlly`; `RevivePercent` (int, a value of each level, 1…100 on every level of a `FallenAlly` skill, 0 on any other; counts as a change in `RejectUnchanged` and is part of the shape a raise keeps); `SkillBlob.Revives`. Bake: such a skill is active, no toggle, has `Range` above 0, no damage, heal, mana restore, effect, projectile or area, and no enemy has it.
- `ActionIntent.Target` and `Swing.Target` name the fallen **character**, not its body; `Fallen.Body` gives the place. `struct FallenReach`, the one test of whether a fallen member's body can be raised, built on demand from read-only lookups like `GroupReach`: `bool TryFindPlace(Entity member, int locationIndex, out float2 place)` (fallen, its body in that location and not rising); the range to the place is the caller's one comparison, `SkillReach.IsInRange`. `SkillHits` asks it, and so do Task 4's picks: `InvalidTarget` unless the target is a member of the user's group with such a place; `OutOfRange` past `Range` from the user's edge to it. The impact creates `ReviveRequest { Entity Character; int Percent; }`.
- `FallenBody` gains `uint RiseTick` (0: it lies) and `int RisePercent`. `ReviveSystem` (`SimCommandGroup`, `[UpdateAfter(typeof(RejoinGroupSystem))]`, `[UpdateBefore(typeof(ObserveGroupSystem))]`; it never names `HealGroupSystem`, a test tool absent from a release build, which gets `[UpdateBefore(typeof(ReviveSystem))]` itself): requests by the character's `PersistentId`, then the higher percent; a body that still lies gets `RiseTick` = tick + `SimConfig.RiseTicks` (10) and raises a `RiseEvent { Character, LocationIndex, Position }` (`SimEvent`); a body whose `RiseTick` has come becomes the character's unit at its place, with home at the entry, through `FallenMembers.Raise` and `UnitFactory`, with `Rejoining` enabled. Until then it is fallen for every rule.
- `UnitFactory.AddUnitComponents` takes the `health` and `mana` to start with instead of the maxima; `EntryFormation` and `CreateEnemy` pass the full ones, `ReviveSystem` max × percent / 100, at least 1 health. Placing one character (class, radius, collider, `AddUnitComponents`) becomes one method of `EntryFormation` that `Place` and `ReviveSystem` both call.
- Tooltip: "Raises a dead member of the group with 30% of health and mana".

- [ ] **Step 1: Write the failing tests:** `ReviveTests.RisesWhereItLay_AfterRiseTicks`, `HealthAndMana_ShareOfMax`, `HigherLevel_MoreHealth`, `WhileRising_NotAUnit_CantBeHit`, `BodyGone_GroupMemberAgain`, `OtherGroupsBody_InvalidTarget`, `OtherLocation_InvalidTarget`, `OutOfRange_NothingSpent`, `AcrossWall_Works`, `RaiserHitDuringCast_StillLands`, `MoveOrderDuringCast_Cancelled`, `TwoCasts_SameTick_OneRise_SecondWasted`, `RejoinDuringCast_Wasted`, `RejoinDuringRise_ArrivesAtEntryOnce`, `RecallDuringRise_NothingLeft`, `RaiserDiesDuringRise_StillRises`, `UnitsOnBody_PushedApart_NobodyInWall`, `RaisedNearGroup_FirstInOrder_LeadsAtOnce`, `RaisedFarFromGroup_WalksBackFirst`, `EnemyItHadHit_HasForgottenIt`, `WorkingStance_WorksWithManaForOneDrain`, `SleepingStance_SleepsOn`, `HigherLevel_OnlyReviveChanges_Bakes`, `Cooldowns_Kept`, `DiesAgain_RejoinDelayAnew`, `SavedWhileRising_LoadsDead`, `SameSeed_SameResult`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks (`SystemOrderTests` too).
- [ ] **Step 4:** `docs/design/characters-and-progression.md` (Death: the ways back), `combat.md` (Hit timing: a target that is dead), `skills.md` (mana after a raise; the values a raise may change), `world-and-locations.md` (how long a body lies), `interface-bars-and-panels.md` (the tooltip's lines); `dots-guidelines.md` ("Order and tick": revive between heal group and observe), `guidelines/tick.md`, `requests.md`, `systems.md` (`FallenReach`), `content.md`, `locations-and-groups.md` (`RejoinRaise` is no longer the one way back to life in a location). Commit `feat: resurrection`.

### Task 4: raising by hand and on autobattle, and the scroll

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Autobattle), skills.md (The skill bar), items-and-enhancement.md, economy.md; guidelines systems, items, content, testing

**Files:**
- Modify: `Sim/Content/ConsumableTrigger.cs` (`FallenMember = 30`), `ItemContentBuilder.cs`, `Sim/AI/LoopedSkills.cs`, `CharacterDecisionSystem.cs`, `DecisionContext.cs`, `RaiseTargets.cs` (new), `ManualOrders.cs` (a skill's target and an item's), `HandUseRefusal.cs`, `UI/Common/ContentFacts.cs`.
- Content: use skill `read_resurrection` (magic, `FallenAlly`, range 2, impact 0, cooldown 600, `RevivePercent` 30), consumable `resurrection_scroll` (200 gold, stack 20, trigger `FallenMember`), in `general_store`; the catalog.
- Test: `Tests/EditMode/AI/AutobattleReviveTests.cs` (new), `Content/ItemContentTests.cs`, `AI/HandUseTests.cs`.

**Interfaces:**
- Consumes: Task 3's `FallenReach.TryFindPlace`; whether the place is in range is `SkillReach.IsInRange` of the user's body, as `SkillHits` asks it.
- *(Replaced by Task 4 of `2026-12-23-target-aiming.md`: only the member the player names is raised.)* By hand: `RaiseTargets.PickByHand` takes the fallen member the aim names (`AimKind.Unit`) while it is valid and in range, also one being raised; else the nearest body of the group in range that nobody raises, and with every one being raised the nearest of them (ties by `PersistentId`); none: "Nobody to raise in range." Nobody walks to a body on a use by hand.
- Produces: `LoopedSkills` raises, with a looped skill or scroll that can be used now, the first member in the group's order whose body lies in its range, isn't rising and isn't being raised: no living member of the group has an enabled swing or an enabled intent of this tick with a `Revives` skill on it (both keep their old values when disabled). `LoopedSkills.TryFindBodyToWalkTo(Entity character, …, out float2 place)`: with such a slot and no body in range, the first in order within the character's `SearchRadius` that it can walk to, skipping one that rises or is being raised by the same test as in range; asked by `Decide` before loot, and only while `IsEnemyNear` is false; the walk stops within the range of the slot. The scan is `Sim/AI/RaiseTargets.cs`. A body whose path search failed is dropped into `DroppedTarget` as an unreachable enemy is (its entries renamed `Entries`/`DroppedEntry.Target`; the drop moved from `AutobattleTargets` to `DecisionContext`).
- A consumable's use skill may be `FallenAlly`, with the trigger `FallenMember` and no other; used by hand it picks its target as a skill does. A refused scroll is not used up.

- [ ] **Step 1: Write the failing tests:** `Autobattle_BodyInRange_RaisedInFight`, `Autobattle_GroupOrder_LeaderFirst`, `Autobattle_TwoHealers_OneBody_OnlyOneCasts`, `Autobattle_TwoHealers_TwoBodies_OneEach`, `Autobattle_FarBodyBeingRaised_NobodyElseWalks`, `HandUse_NamedBody`, `HandUse_NearestBody`, `HandUse_NoBody_SaysSo`, `Autobattle_FarBody_NoEnemyNear_WalksAndRaises`, `Autobattle_FarBody_EnemyNear_Fights`, `Autobattle_BodyUnreachable_FightsOn`, `Autobattle_SkillCoolingDown_DoesNotWalk`, `Autobattle_NotLooped_NotUsed`, `Autobattle_NoScrollLeft_SlotSkipped`, `Scroll_AnyClass_RaisesAtOnce_OneUsedUp`, `Scroll_NoBody_KeptAndSaysSo`, `Scroll_OwnCooldown`, `Autobattle_FarBody_BeforeLoot`; the bake refusals (`Items/ConsumableTests.cs`).
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/combat.md` (Autobattle), `characters-and-progression.md` (Death: autobattle sees a body), `interface-and-graphics.md` (Controls: a consumable used on a body), `skills.md`, `items-and-enhancement.md`, `economy.md` if it lists the store. Commit `feat: raising by hand and on autobattle, the resurrection scroll`.

### Task 5: rising on the screen, a body under the cursor, the taunt's wave on the ground

**Reviewers:** architecture, performance, ui
**Read:** design character-graphics.md (Dead characters' bodies), interface-and-graphics.md (Controls, hit effects); architecture presentation-units-and-world.md, presentation-input-and-settings.md; guidelines presentation-rules, testing

**Files:**
- Modify: `Presentation/Units/Bodies.cs`, `UnitAnimator.cs`, `ClipPlayer.cs`, `UnitViews.cs` (a raiser turns to the body), `Hits/CombatEvents.cs`, `Hits/HitEffects.cs`, `HitEffectClips.cs` (`Rise`, with the other lights in `PresentationConfig.HitEffects`), `ContentAssets/SkillAsset.cs` (`IsAreaOnGround`), `ContentAssetIndex.cs`, `Presentation/Input/WorldPointer.cs` (`TryPickBody`, apart from `Pick`, so `PointerHit` and `WorldInput` stay as they are), `Aiming.cs` (`AimAtEnemy` names bodies too, so it becomes `AimAtUnit`, and takes an item's skill through `ContentBlob.UsedSkill`), `UI/BottomBar/BottomBarController.cs` (its caller), `Tests/PlayMode/ScreenshotTour.cs`.
- Content: `taunt` (`IsAreaOnGround`), the config's `Rise` clip.
- Test: `Presentation/BodiesTests.cs`, `HitEffectsTests.cs`, `CombatEventsTests.cs`, `ClipPlayerTests.cs`, `UnitViewsTests.cs`, `AimingTests.cs`, `Content/HitArtImportTests.cs`, `ContentUiFieldsTests.cs`.

**Interfaces:**
- Consumes: `FallenBody.RiseTick`, `RiseEvent`, `AimKind.Unit` with a fallen member.
- Produces: a rising body plays its die clip backward so that it stands when the unit appears, which then faces as the body did, without a blink between the two; the clip `Rise` plays once at the body's place on a `RiseEvent`. A press of a slot with a `FallenAlly` skill or scroll sends the body whose drawn bounds hold the cursor (the front one of several, the watched group's only, none that already gets up). Bodies still can't be selected or clicked otherwise.
- The taunt's wave lies on the ground, under loot, shadows, units and bodies (Yura, 2026-12-23): a skill's area with the presentation field `IsAreaOnGround` (off by default) is drawn on `GroundLayer` at `AimOrder`; no order is added or renumbered. The other areas stay over the units.

- [ ] **Step 1: Write the failing tests:** `RisingBody_PlaysDieBackward`, `RiseEnds_UnitStandsSameFacing`, `RejoinDuringRise_BodyGone`, `RiseClip_AtBody`, `FirstSeenRising_RightFrame`, `CursorOnBody_NamesMember`, `CursorOnBody_ScrollSlot_NamesMember`, `CursorOnOtherGroupsBody_None`, `Raiser_TurnsToBody`; `RaisedWhileFalling_FallsOn_ThenGetsUp`, `CursorOnRisingBody_NamesTheOneBehind`, `AreaOnGround_UnderLootAndUnits`, `PooledView_ItsOwnLayerEachTime`, `TauntWave_OnTheGround_NoOther`.
- [ ] **Step 2:** Implement as above; a tour stop with a member getting up.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/character-graphics.md`, `interface-and-graphics.md`, `combat.md`, `characters-and-progression.md`; `presentation-units-and-world.md`, `presentation-input-and-settings.md`, the guidelines. Commit `feat: rising on the screen`.

### Task 6: the healer's first version

**Reviewers:** architecture, design, ui
**Read:** design characters-and-progression.md (Classes), combat.md (Heals, Autobattle), skills.md, items-and-enhancement.md; guidelines systems, content, testing

**Files:**
- Modify: the skill content chain with `SkillLevelEntry.cs` (`HealMagicPercent`), `CombatRules.cs` (`CalculateHeal`), `SkillHits.cs`, `LoopedSkills.cs` (`TryFindAllyInNeed`), `UI/Common/ContentFacts.cs`.
- Content: class `healer` (not a starter; the mage's stats but 80 health +8; the warrior's body and look; basic attack `slash`, `HoldsBackBasicAttack`; `StartingGear` `wooden_wand`, `cloth_armor`; known from the hire, in this order: `heal`, `resurrection`, `holy_bolt`). `heal` (magic, `Ally`, range 5, 150/180/210% of magic attack, impact 8, cooldown 30, 15 mana; levels 2 and 3 at character level 4 and 7 for 400 and 1000 gold). `holy_bolt` (range 5, 70/80/90% magic, no mana, cooldown 15, impact 3, speed 10, "Shoots a bolt of light"; levels 2 and 3 at character level 3 and 6 for 200 and 600 gold). All three need a wand. Item `wooden_wand` (one-handed `Wand`, rank 0, 300 gold, +4 magic attack), in `general_store`. The catalog.
- Test: `Integration/HealerTests.cs` (new), `Combat/CombatRulesTests.cs`, `AI/CharacterAITests.cs`, `Content/ItemContentTests.cs`, `Content/ContentUiFieldsTests.cs` (its fixed lists: the shot `holy_bolt`, the class `healer`), `UI/ContentFactsTests.cs`, `UI/Tavern/TavernControllerTests.cs`.

**Interfaces:**
- Produces: `HealMagicPercent` (int, a value of each level, at least 0; part of `Heals` and of the shape a raise keeps, a change in `RejectUnchanged`): the heal is `HealAmount` + max health × `HealPercent` / 100 + the user's magic attack at the impact × `HealMagicPercent` / 100, at least 1.
- `TryFindAllyInNeed`: of the members in range that a healing skill is wanted on, the one with the lowest health share (ties by `PersistentId`, `HandUseTarget`'s comparison, shared); for an ally skill that doesn't heal, the first in the group's order as before.
- Tooltip: "Restores 150% of magic attack as health".

- [ ] **Step 1: Write the failing tests:** `Heal_GrowsWithMagicAttack`, `Heal_OnlyMagicPercentRaised_Bakes`, `Heal_AllThreePartsAddUp`, `Potion_Unchanged`, `Autobattle_HealsMostWounded_NotFirst`, `Autobattle_EachMembersOwnThreshold`, `HealerContent`, `Healer_NotAStarter`, `Hire_Healer_ThreeSkillsLooped_InOrder`, `Healer_HealsBeforeRaising`, `Healer_KeepsDistance`, `Healer_WithoutWand_AttacksByHand`, `Tavern_ListsHealer`, `Group_WithHealer_RaisesItsWarrior` (integration); the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above; a tour stop with the healer.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/characters-and-progression.md` (the mage is no longer the only one with a magic defense of its own), `combat.md` (Heals; which classes hold the basic attack back), `skills.md`, `items-and-enhancement.md`, `interface-bars-and-panels.md` (the tooltip's lines). Commit `feat: the healer's first version`.

### Task 7: the art (cloud)

**Reviewers:** none of its own; the imports are reviewed with Tasks 1 to 6.

Runs first, on `plan06-m7-taunt-resurrection-art`, by the repo's scripts and the skill `pit-pixel-art`. Effects, sheets of frames in `Hits/`: `taunt_wave` (a ring that runs outward on the ground to 4.3 tiles from the center), `rise` (a soft light over a lying body, about 1 s), and the mark `taunt_mark` (one small red sprite). Projectile `holy_bolt`. Gear sheets `wooden_wand` and `wooden_wand_offhand`, all clips. Icons 32×32: `taunt`, `heal`, `resurrection`, `holy_bolt`, `wooden_wand`, `resurrection_scroll`; the effect icon `taunted` (10×10) and the class icon `healer` (16×16).

### M7 end

As M6's: the whole-PR review (architecture, design, performance, ui), its fixes as `fix: milestone review findings`; on the PC, once: the speed tests, the full PlayMode suite, the tour (the full EditMode suite runs on GitHub with each push); the Status line, `roadmap.md` and the design README last; Yura's go before merge.

---

## M8 — stun, knockback and charge (detailed)

Branch `plan06-m8-stun-knockback-charge`, its art on `plan06-m8-stun-knockback-charge-art`. Yura's answers on 2026-12-24 (M8 thread), in full in `docs/design/combat.md` (Planned: control effects) and `skills.md` (Charge, Force wave):

1. A stunned unit does nothing; a swing or a cast in progress is lost, its mana and cooldown stay spent.
2. A stun has no landing chance and gives no immunity afterwards. A new one on a stunned unit starts the time anew (1 s left and a stun of 1.5 s make 1.5 s).
3. A new stat, the resistance, shortens any control and any debuff, poison too: at 50% a stun of 4 s lasts 2 s. A knockback pushes half as far at 50% and does nothing at 100%, the swing included. Nobody can control a boss endlessly (13).
4. The last move or attack order given while stunned is carried out after the stun; a skill or a potion is refused ("Stunned.") and not remembered.
5. Stances go on working and draining, and can't be switched while stunned.
6. The rat king gets a tail strike: one target, half damage, a sure stun of 1.5 s, cooldown 8 s. Common enemies don't stun.
7. The charge: four times the walking speed, 100% damage, a stun of 1.5 s, 2 to 6 tiles, cooldown 12 s, 10 mana, level 4 for 800 gold, a sword or an axe. **Its levels raise the distance instead of the damage** (Yura's change).
8. It needs a straight way clear of walls and trees, runs through other units and hits only the chosen enemy. Other variants for other classes may come later.
9. By hand: the skill, then a click on the enemy; far away the warrior walks up first; nearer than the minimum "Too close.". On autobattle the ordinary order of the slots, for now.
10. The mage's force wave: no damage, everyone within 2 tiles is pushed 2.5 tiles; cooldown 12, 10, 8 s; 15 mana; level 3 for 500 gold. A wall stops the pushed one without damage. The warrior and the archer get no push.
11. On the screen: stars circle over a stunned unit, which freezes; the trail behind a charge and the one behind a pushed unit must look different.
12. Bleeding and burning come with the classes (Plan 07).
13. A boss is fully protected from stun and knockback only; a poison and a taunt land on it by the debuff chance, as before (his choice of three, 2026-12-24).

**[builder]** calls (the game's rules among them are in the design files):

- **A stun is an effect** (`IsStun`), so its icon, time and end come from what exists, plus a tag, `Stunned`, that the other systems ask instead of walking the effects. A push and a charge are states of their own: they hold a velocity.
- **One writer of velocities:** `UnitMovementSystem`, in the order push, stun, charge, swing, move intent.
- **A charge is a run and then an ordinary swing** at the named target, so its hit, crit, stun and attack clip need nothing new, and the blow lands like any started skill, though the target left the reach.
- A stunned unit still decides: it finds nothing to use (`SkillUsability`) and its velocity stays zero, so orders wait without a rule of their own.
- `Resistance` stands beside `DebuffResist`: the first is time, the second chance. Two stats with near names may confuse; whether they become one is for Plan 08, when gear gives them.
- The charge's distances by level, 6, 7 and 8 tiles, its raises (character level 7 and 10; 1000 and 2000 gold) and the wave's (level 6 and 9; 800 and 1600 gold) are placeholders.

**Size:** six code tasks and the art.

**Review Focus for M8:**

1. A charge whose target walks away still hits it. One that can't arrive (the target dead, gone or behind a wall, the warrior stunned, pushed, sent home or killed on the way): no endless run, no blow, and its body collides with units again. → `ChargeTests.TargetWalksAway_StillHit`, `TargetDies_EndsWithoutHit`, `TargetBehindWall_EndsInTime`, `StunnedOnTheWay_Ends`, `RecalledOnTheWay_NothingLeft`, `AfterAnyEnd_CollidesWithUnits`.
2. Many units in one place: a charge into a crowd ends with nobody inside anybody or a wall; a wave beside a wall pushes nobody through it. → `ChargeTests.IntoCrowd_PushedApart_NobodyInWall`, `PushTests.AtWall_StopsBeforeIt`, `CornerCrowd_NobodyInWall`.
3. A stun that ends together with another thing: death, Recall, a second stun in the same tick, a load. → `StunTests.DiesStunned_RisesFree`, `RecalledStunned_ReturnsFree`, `TwoStunsInOneTick_LongerStays`, `LoadedGame_NobodyStunned`.
4. A looped skill the stun or the minimum distance refuses: nobody stands trying it. → `CharacterAITests.Autobattle_SkipsUnusableLoopedSkill_UsesNext` (a charge at a target too near), `BasicAttackUseTests.OnlyChargeOrWaveLooped_Attacks`.
5. The shortened time of a debuff and what counts from it: a taunt on a unit with resistance still ends with its taunter's fall and only with it. → `ResistanceTests.ShortenedTaunt_TaunterFellBefore_Holds`, `ShortenedTaunt_TaunterFalls_Ends`.

### Task 1: resistance, stun and the rat king's tail strike in the simulation

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Planned: control effects; Buffs and debuffs; Hit timing), world-and-locations.md; guidelines systems, tick, movement, content, testing

**Files:**
- Create: `Sim/Effects/Stunned.cs`; `Tests/EditMode/Effects/StunTests.cs`, `ResistanceTests.cs`.
- Import from Task 7: the icon `stunned`. **Corrected in Task 1:** all of Task 7's sprites are imported here, not each with its task: `UiArtImportTests` and `HitArtImportTests` check every sprite of the manifests, so they stay red until the last one is in. Tasks 2, 3, 5 and 6 only use theirs.
- Modify: `Sim/Stats/StatType.cs` (`Resistance = 200`), `StatBlock.cs`, `StatRules.cs`, `Sim/Progression/LevelingRules.cs`, `Sim/Effects/EffectRules.cs`, `ExclusiveEffects.cs`, `ApplyEffectSystem.cs`, `EffectTickSystem.cs`, `TauntRule.cs`, `Sim/Units/UnitComponents.cs` (`ActiveEffect.AppliedTick`, `SkillUseResult.Stunned`), `UnitFactory.cs`, `Sim/Movement/UnitMovementSystem.cs`, `Sim/Combat/SkillUsability.cs`, `Sim/Loot/LootPickupSystem.cs`, the content chain (`EffectAsset.cs`, `EnemyAsset.cs`, `ContentDefinitions.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `EnemyContentBuilder.cs`, `UnitContentChecks.cs`, `ContentAssetConverter.cs`), `UI/Common/ContentFacts.cs`, `Presentation/UiConfig.asset`, `Tests/EditMode/Support/SimStateHasher.cs`.
- Content: effect `stunned` (debuff, `IsStun`, 15 ticks, "Can't do anything", its icon); skill `tail_strike` (`Enemy`, range 0.5, 50% physical, impact 5, cooldown 80, effect `stunned`, chance 1000); `rat_king`: `tail_strike` first in its `Skills`, `IsControlImmune`; the catalog.
- Test: also `Stats/`, `Progression/`, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `ContentUiFieldsTests.cs` (`EveryStatType_InShippedStatLines`: its percent rule names the stats), `Combat/SkillUsabilityTests.cs`, `UI/ContentFactsTests.cs`; `Units/UnitFactoryTests.cs`, `Movement/MovementTests.cs`, `Authoring/ContentAssetConverterTests.cs`, `Integration/SimStateHasherTests.cs`, `UI/StatsControllerTests.cs`, with `Effects/ControlFixture.cs` and `Support/StunContent.cs` for the two new files; and where a test puts a taunt on by hand, its `AppliedTick` must be the current tick, never a looser `Holds` or `HasFallenSince`: `Combat/TauntTests.cs`, `Performance/StressTests.cs`, `Tests/PlayMode/WallDenseFieldTests.cs`.

**Interfaces:**
- Produces: `StatBlock.Resistance` (percent; a class or an enemy may have a base; `StatRules.CalculateFinalStats` clamps it to 0…100; `LevelingRules.CalculateBaseStats` copies it). `EffectRules.ShortenedTicks(int fullTicks, int resistance)` = fullTicks × (100 − resistance) / 100, rounded down; `ActiveEffect.Endless` stays. `EffectRules.ShortenedDistance(float distance, int resistance)`, for Task 3.
- `ApplyEffectSystem`: a debuff's time is the shortened one; one with damage over time is shortened by whole hits: to the nearest multiple of its `HitIntervalTicks`, a half up, at least one interval below 100%, so every application still makes the same number of hits. At 0 the request is dropped before any roll. `ExclusiveEffects.WouldTake` compares with that time, so it takes the new application's ticks. `ActiveEffect.AppliedTick` is the tick it landed in, and `TauntRule.Holds` reads it instead of counting back from `FullTicks` (which a shortened time breaks).
- `EffectAsset.IsStun`, `EffectBlob.IsStun`. The bake refuses it on a buff, on a taunt, and on a skill with an `EffectChancePermille` below 1000. A stun lands without a roll (`DebuffResist` is not asked and `SimRandom` not drawn), whatever its level against the held one's; the time left becomes the longer of the held and the new one.
- `struct Stunned : IComponentData, IEnableableComponent` (no data) in `UnitFactory.StateTypes()`, added disabled. `ApplyEffectSystem` enables it and disables the unit's `Swing`; `EffectTickSystem` disables it when the last stun of the unit runs out. Nothing else writes it.
- `EnemyAsset.IsControlImmune` / `EnemyBlob.IsControlImmune`: a stun on such an enemy is dropped (Task 3: a push too).
- `SkillUsability`: `SkillUseResult.Stunned = 120`, asked first in `Check`, for characters and enemies (**corrected in the milestone review:** not in `CheckBesidesCooldown`, or a stunned character that holds back its basic attack would pick its target at another reach); `UnitMovementSystem.MoveUnit` gives a stunned unit zero velocity and keeps its `MoveIntent` and path; `ShouldYield` counts it as standing; `LootPickupSystem` skips it.
- Tooltips: the effect "Can't do anything for 1.5 s"; the stat line `Resistance` ("Resistance", Percent, "Shortens stuns, knockbacks and debuffs on the character", `IsInTooltipsOnly` until gear gives it: the window's list is full).
- The enemy's chunk still holds 16 (`TauntTests.Enemy_ChunkHoldsSixteen`): the stat takes 8 bytes and `Push` (Task 3) 12, of about 20 left; `AppliedTick` makes an `ActiveEffect` 28 bytes, so 4 instead of 5 of them lie in the chunk, which frees 8. If it fails, `ActionIntent.Aim` and `Swing.Aim` keep only a place and a flag.

- [ ] **Step 1: Write the failing tests:** `StunTests.Stunned_StandsAndUsesNothing` (a character on autobattle and an enemy), `SwingInProgress_Lost_CooldownAndManaSpent`, `SeveralHits_RestLost`, `NoRoll_DebuffResistIgnored` (`SimRandom`'s state unchanged), `SecondStun_StartsAnew` (5 ticks left and a stun of 15: 15), `ShorterSecondStun_KeepsLonger`, `LowerLevelStun_StartsAnew`, `TwoStunsInOneTick_LongerStays`, `TwoDifferentStuns_FreeAfterTheLast`, `Damage_DoesNotWake`, `Heal_Works`, `StunEnds_WalksOnAlongItsPath`, `NoPickupWhileStunned`, `Stance_DrainsAndStays`, `DiesStunned_RisesFree`, `RecalledStunned_ReturnsFree`, `LoadedGame_NobodyStunned`, `ControlImmune_SwingGoesOn`, `RatKing_StunsWithTail`, `SameSeed_SameResult`; `ResistanceTests.Half_HalvesStun` (40 ticks to 20), `Half_HalvesPoison_FewerHitsSameDamage`, `Quarter_PoisonByWholeHits` (60 ticks by 30: at 25% two hits, at 60% one, at 99% one, whenever it lands), `ClassBaseResistance_Counts`, `Full_NothingLands_NoRoll`, `AboveHundred_CountsAsHundred`, `BelowZero_CountsAsZero`, `Buffs_NotShortened`, `ShortenedTaunt_TaunterFellBefore_Holds`, `ShortenedTaunt_TaunterFalls_Ends`; the bake refusals; the tooltips.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks; the speed tests `WalledLocations_500Units*` once.
- [ ] **Step 4:** `docs/design/combat.md` (Resistance and Stun become built, with the fields' names in place of the numbers; Hit timing: a stun does interrupt a swing), `interface-bars-and-panels.md` (the tooltip's lines), `characters-and-progression.md`, `world-and-locations.md`; `guidelines/systems.md`, `tick.md` (its taunt paragraph too: the tick is kept now, not counted back), `content.md`. Commit `feat: stun and resistance`.

### Task 2: a stunned character by hand and on the screen

**Reviewers:** architecture, design, ui
**Read:** design interface-and-graphics.md (Controls, Signs over a head), interface-bars-and-panels.md (Dimming); guidelines requests, presentation-rules, testing; architecture presentation-units-and-world.md, presentation-ui-framework.md

**Files:**
- Import from Task 7: `stun_stars` (**corrected in Task 1:** imported there). Content: `stunned` gets it as its `MarkClip`.
- Modify: `Sim/AI/HandUseRefusal.cs`, `Sim/Skills/SwitchToggleSystem.cs`, `Sim/Roster/SetSkillBarSlotSystem.cs`, `UI/Common/SkillUseCheck.cs`, `UI/BottomBar/BottomBarReader.cs`, `BottomBarSnapshot.cs`, `BottomBarController.cs` (`StopLostAim`), `UI/Skills/SkillsReader.cs`, `ContentAssets/EffectAsset.cs` (`SpriteClip MarkClip`), `Presentation/ContentAssetIndex.cs`, `Presentation/Units/UnitMarks.cs`, `UnitView.cs`, `UnitViews.cs`, `UnitViewFactory.cs`, `UnitAnimator.cs`, `Tests/PlayMode/ScreenshotTour.cs`. **Corrected in Task 2:** also `Authoring/ContentAssetConverter.cs` (an effect with both signs is refused there: the blob, which the bake's builder checks, knows neither) and `Sim/Effects/StunnedUnits.cs` (new: the one check of the tag, for the systems that ask about any entity; `SkillUsability`, `UnitMovementSystem` and both toggle systems use it), `UI/Common/SkillAvailability.cs`, `UI/BottomBar/BottomBarSlot.cs`, `UI/Skills/SkillRow.cs`.
- Test: `AI/HandUseTests.cs`, `Skills/` (toggles), `UI/SkillUserTests.cs`, `UI/BottomBarRequirementsTests.cs`, `Presentation/UnitMarksTests.cs`, `UnitViewsTests.cs`. **Corrected in Task 2:** the bar and the skills window are compared in `UI/SkillsWindowRequirementsTests.cs`, not in `SkillUserTests.cs`; also `Presentation/AimingTests.cs`, `UnitAnimatorTests.cs`, `ContentAssetIndexTests.cs`, `UI/BottomBarControllerTests.cs`, `Authoring/ContentAssetConverterTests.cs`, `Presentation/HitReactionsTests.cs`, `Content/HitArtImportTests.cs`, `ContentUiFieldsTests.cs`, `Support/SimTestWorld.cs`.

**Interfaces:**
- Consumes: `Stunned`, `SkillUseResult.Stunned`.
- Produces: `HandUseRefusal.Stunned = "Stunned."` for a skill or a potion, at the click and for a use that waits (it is dropped with the words); "None left." comes before it. `SwitchToggleSystem` refuses a switch, on or off, with the same words. A move or attack order given while stunned replaces the older one and stays in `ManualOrder`.
- `SetSkillBarSlotSystem` refuses with "Stunned." a change that would take a switched-on toggle off a stunned character's bar, since that switches it off. An aiming in progress ends when the stun lands, with "Stunned." (`StopLostAim` takes any blocked slot for a used up or unmet one today; the snapshot says that the character is stunned). "Stunned." also comes before the seconds of a cooldown.
- `SkillUseCheck.Check` takes whether the character is stunned: every slot but a toggle's working frame is dimmed (`SkillAvailability.Blocked`), on the bar and in the skills window alike. **Corrected in Task 2:** a passive skill, which only the window lists, isn't: it is never used, and dimmed it would say that it gives nothing. And a stun isn't `SkillAvailability.Blocked`: that would drop the tooltip's "Asleep: wakes at" line and the color of a cost the mana is short of, which hold in a stun too. `Check` doesn't take the stun; the slot and the row carry `IsStunned` beside `Availability`, and the snapshot needs none.
- `EffectAsset.MarkClip`: a looping sign in place of `Mark` (the bake's asset check refuses both on one effect); `UnitMarks` plays it on scaled time; an effect that `IsStun` shows before older signs.
- A stunned unit's body holds the frame it shows (`UnitAnimator.Freeze`), a cancelled attack clip the idle's first; hit flash and recoil still play; it plays on when the stun ends.

- [ ] **Step 1: Write the failing tests:** `Stunned_SkillByHand_SaysStunned`, `Stunned_PotionByHand_NotUsed_SaysStunned`, `Stunned_NoPotionLeft_SaysNoneLeft`, `WaitingUse_StunLands_Dropped`, `MoveOrderWhileStunned_WalksAfter`, `AttackOrderWhileStunned_AttacksAfter`, `LastOrderWins`, `ToggleSwitchWhileStunned_Refused` (on and off), `WorkingToggleOffBarWhileStunned_Refused`, `StunWhileAiming_EndsWithStunned`, `StunnedOnCooldown_SaysStunned`, `Stunned_SlotsDimmed_BarAndWindow`, `Stunned_ShowsStars_Loop`, `StunAndTaunt_StarsShow`, `Stunned_BodyFrozen_ThenPlaysOn`, `StunInAttackClip_StandsFrozen`, `PooledView_NoStarsNoFreezeLeft`.
- [ ] **Step 2:** Implement as above; a tour stop with a stunned character and a stunned enemy.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `interface-bars-and-panels.md`; the presentation architecture files. Commit `feat: a stunned unit by hand and on the screen`.

### Task 3: knockback and the mage's force wave

**Reviewers:** architecture, design, performance
**Read:** design combat.md (Knockback), skills.md (Force wave); guidelines movement, systems, tick, content, testing

**Files:**
- Create: `Sim/Movement/Push.cs`, `Sim/Movement/PushRequest.cs`, `Sim/Movement/ApplyPushSystem.cs`, `Sim/Combat/BusyUnits.cs`; `Tests/EditMode/Combat/PushTests.cs`.
- Import from Task 7: the icon `force_wave`, the clip `force_wave_ring`.
- Modify: `UnitFactory.cs`, `UnitMovementSystem.cs`, `MovementRules.cs` and `SimConfigAuthoring.cs` (`PushSpeed`), `SkillHits.cs` (`Request`), `SkillExecutionSystem.cs`, `DecisionContext.cs` (`Act`), `CharacterDecisionSystem.cs` (builds the context), `EnemyDecisionSystem.cs`, `ManualOrders.cs`, the skill content chain (`PushDistance`), `ContentFacts.cs`, `SimStateHasher.cs`.
- Content: skill `force_wave` (`EnemiesAround`, range 2, `PushDistance` 2.5, magic, category Magic, no damage, impact 4, cooldown 120, 15 mana, staff mask 768, `AreaClip` `force_wave_ring`, `IsAreaOnGround`; `Raises` at character level 6 and 9 for 800 and 1600 gold with cooldowns 100 and 80); the mage's `Learnable` (level 3, 500 gold); the catalog.
- Test: also `Support/TestConfig.cs` (`PushSpeed`), `Core/SystemOrderTests.cs`, `Performance/StressTests.cs` with `CrowdArms.cs`, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `AI/BasicAttackUseTests.cs`, `AI/HandUseTests.cs`, `UI/ContentFactsTests.cs`.

**Interfaces:**
- Consumes: `EffectRules.ShortenedDistance`, `IsControlImmune`.
- Produces: `SkillAsset.PushDistance` (tiles, 0 for none; a skill's own value on every level; the bake refuses it below 0, on a skill not used on enemies, on a toggle and on a passive). `SkillHits.Request` creates `PushRequest { Entity Target; Entity Source; float2 Direction; float Distance }`, the direction from the user's center (a shot's: its way; a burst's: from its middle), the x axis when the two are on one spot.
- `ApplyPushSystem` (`SimResolveGroup`, after `ApplyEffectSystem`): ordered as `ApplyEffectSystem.OrderRequests` (the `PersistentId` of the target and of the source, then distance and direction); drops one for a dead or control immune target or with nothing left of its distance; else writes `Push { float2 Velocity; uint EndTick }` (enableable, in `StateTypes()`, added disabled), the distance over ceil(distance / (`PushSpeed` × tick length)) ticks from the next tick on, and disables the `Swing`. The last request of a tick wins.
- `UnitMovementSystem` moves a pushed unit by `Push.Velocity` up to `EndTick`, then disables it; a stunned one too; `ShouldYield` counts it as not walking. `PushSpeed` (config, 8 tiles per second; the config refuses 0 and below) × the tick length stays within `SensorMargin` (a test on the shipped config).
- `struct BusyUnits` (lookups of `Swing` and `Push`, Task 5 adds `Charge`): `bool IsBusy(Entity unit)`, the one answer to "starts nothing new now"; `SkillExecutionSystem.Use` returns `Swinging` by it, `DecisionContext.Act`, `ManualOrders.TryHandUse` (the use waits) and `EnemyDecisionSystem` ask it. `DecisionContext.Swings` stays beside it: `RaiseTargets` reads the swing itself.
- `RejectUnchanged` and the shape check are unchanged: a raise of the wave changes its cooldown. Tooltip: "Pushes 2.5 away".
- **As built (additions to the list above):** `Sim/Effects/ControlImmunity.cs`, the one answer to "no control takes hold of it" for `ApplyEffectSystem` and `ApplyPushSystem`. `PathState.IsHeld` is set by a swing and a push too, not only by a stun, and `ManualOrders.FollowMoveOrder` counts a held unit neither as arrived nor as stuck (an unreachable point still ends the order): a move order whose character swung with its body over the point ended early (a bug from before, `HandUseTests.UseSlot_BodyOverItsPoint_MoveOrderCarriedOutAfter`), and a push over the point or into a wall beside it would have ended one too. `ApplyPushSystem` also runs before `RecalculateStatsSystem`, so it reads the same stats as the stun. `Mage_LearnsForceWave` stands in `ItemContentTests` and `ByHand_NobodyNear_NoTargetInRange` is `HandUseTests.HandUse_Wave_NobodyNear_SaysSo`, beside their siblings.

- [ ] **Step 1: Write the failing tests:** `PushTests.Wave_PushesEveryoneAround_ByItsDistance` (within 0.1), `Wave_NoDamage_NoLastAttacker`, `OutsideRadius_Unmoved`, `AtWall_StopsBeforeIt`, `CornerCrowd_NobodyInWall`, `BreaksSwing_CooldownSpent`, `HalfResistance_HalfDistance`, `FullResistance_NotMoved_SwingGoesOn`, `ControlImmune_NotMoved_SwingGoesOn`, `SameSpot_PushedAlongX`, `SecondPush_Replaces`, `Stunned_IsPushed_StunRunsOn`, `PushEnds_WalksOn`, `StartsNothingWhilePushed`, `UseByHandWhilePushed_WaitsThenGoes`, `DiesPushed_BodyStays`, `Wave_LevelsShortenCooldown`, `Mage_LearnsForceWave`, `ByHand_NobodyNear_NoTargetInRange`, `BasicAttackUseTests.OnlyChargeOrWaveLooped_Attacks` (its wave half), `SameSeed_SameResult`; `ShippedPushSpeed_WithinSensorMargin`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks; a new speed case, `OneCrowdedLocation_200Units_ForceWaves` (a crowd with staffs that loops the wave; it asserts that waves landed and pushed), under the ceiling of the area case.
- [ ] **Step 4:** `docs/design/combat.md` (Knockback becomes built, the fields' names for the numbers; Hit timing), `skills.md` (Force wave; its cooldown by level beside the taunt's), `interface-bars-and-panels.md` (the tooltip's line); `guidelines/movement.md` (the order of velocities, the push), `systems.md` (`BusyUnits`), `tick.md`. Commit `feat: knockback and the force wave`.

### Task 4: a skill's range by level, and a minimum range

**Reviewers:** architecture, design
**Read:** design skills.md (Skill levels, Charge); guidelines content, movement, testing

No shipped skill changes in play: every raise keeps level 1's range and no skill has a minimum yet.

**Files:**
- Modify: `SkillLevelEntry.cs` (`Range`), `SkillAsset.cs` (`MinRange`), `ContentDefinitions.cs`, `ContentBlob.cs`, `SkillContentBuilder.cs`, `ContentAssetConverter.cs`, `CombatRules.cs` (`ReachOf`, `ConeOf`), `SkillReach.cs`, `SkillHits.cs`, `SkillImpactSystem.cs` (passes `Swing.Level`), `SkillExecutionSystem.cs`, `UnitComponents.cs`, `HandUseRefusal.cs`, and every caller of `ReachOf`: `HandUseTarget.cs`, `ManualOrders.cs`, `RaiseTargets.cs`, `LoopedSkills.cs`, `DecisionContext.cs`, `CharacterDecisionSystem.cs`, `EnemyDecisionSystem.cs`, `Presentation/Input/AimedPlaceReader.cs`, `UI/Common/ContentFacts.cs`.
- Test: `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `GroupSkillContentTests.cs` (both read `SkillBlob.Range`), `Combat/CombatRulesTests.cs`, `Combat/ConeTests.cs`, `Performance/ShotLineChanges.cs` (both call `ReachOf` or `ConeOf`), `Combat/SkillExecutionTests.cs`, `AI/CharacterAITests.cs`, `AI/HandUseTests.cs`, `UI/ContentFactsTests.cs`.

**Interfaces:**
- Produces: `SkillLevelBlob.Range` replaces `SkillBlob.Range` (every value that changes by level lives only in `Levels`). `SkillLevelEntry.Range` 0 keeps level 1's, so shipped assets stay valid; `RejectUnchanged` counts it as a change; the checks of a range hold on every level.
- `CombatRules.ReachOf(ref SkillBlob skill, int level, in StatBlock userStats)`, the level by `SkillLevels.LevelOfUse`, `Swing.Level` or, for an enemy and a basic attack, 1. `SkillHits.CollectTargets` takes the level too.
- `SkillBlob.MinRange` (tiles, edge to edge; the bake wants 0 ≤ `MinRange` < level 1's `Range`, and 0 on every skill that is not on one chosen enemy). `SkillReach.MinRange`; `bool IsTooClose(in UnitBody user, in UnitBody target)`; `Covers` is false when too close. `SkillUseResult.TooClose = 130`, asked in `SkillHits.CollectStartTargets` alone: `CollectTargets`, which the impact shares, knows no minimum; the words `HandUseRefusal.TooClose = "Too close."`; nobody walks for it.
- `TryFindAttackReach` leaves out a skill with a `MinRange`.
- Tooltip: "Range 2 to 6".

- [ ] **Step 1: Write the failing tests:** `Build_RaiseWithoutRange_KeepsLevelOnes`, `Build_RaiseRangeOnly_IsAChange`, `Build_MinRangeNotBelowRange_Throws`, `Build_MinRangeOnArea_Throws`, `Level3_ReachesItsRange_Level1DoesNot`, `NearerThanMin_TooClose_NoCooldown`, `AtMinExactly_Used`, `TargetSteppedNearer_ImpactStillLands`, `Autobattle_SkipsUnusableLoopedSkill_UsesNext` (too close), `ByHand_TooClose_SaysSo_StandsStill`, `ByHand_PastRange_WalksIntoRange_NotPastMin`, `Skill_Tooltip_RangeFromTo`, `Skill_Tooltip_NextLevelsRange`.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks (`Combat`, `AI`, `Content`, `UI`, `Integration`).
- [ ] **Step 4:** `docs/design/skills.md` (Skill levels: the range among the values of a level), `interface-bars-and-panels.md` (the reach may change with a level; "Range 2 to 6"), `interface-and-graphics.md` (Controls: "Too close."); `guidelines/movement.md` (A skill's reach), `content.md`. Commit `feat: a range by level and a minimum range`.

### Task 5: the warrior's charge

**Reviewers:** architecture, design, performance
**Read:** design skills.md (Charge), combat.md (Hit timing, Autobattle); guidelines movement, systems, tick, content, testing; the pages of `CollisionFilter` and `PhysicsCollider` for Unity Physics 6.6 (`unity docs --package com.unity.physics --url`)

**Files:**
- Create: `Sim/Combat/Charge.cs`, `Sim/Combat/ChargeSystem.cs`; `Tests/EditMode/Combat/ChargeTests.cs`.
- Import from Task 7: the icon `charge`.
- Modify: `UnitFactory.cs` (`AddPlayerTypes`), `CollisionLayers.cs`, `ColliderLibraryEditor` (`GetUnitSphere`), `ShotLine.cs`, `SkillReach.cs`, `CombatRules.cs`, `SkillHits.cs` (`CollectStartTargets` asks for a line only for a shot), `SkillExecutionSystem.cs`, `BusyUnits.cs`, `UnitMovementSystem.cs`, `MovementRules.cs` and `SimConfigAuthoring.cs` (`ChargeStopDistance`), `ManualCommandSystem.cs`, `ManualOrders.cs` and `HandUseRefusal.cs` (the words of a blocked line), the skill content chain (`ChargeSpeed`), `ContentFacts.cs`, `SimStateHasher.cs`.
- Content: skill `charge` (`Enemy`, range 6, `MinRange` 2, `ChargeSpeed` 10, 100% physical, category Physical, impact 2, cooldown 120, 10 mana, effect `stunned`, chance 1000, weapons 15; `Raises` at character level 7 and 10 for 1000 and 2000 gold with ranges 7 and 8, all else the same); the warrior's `Learnable` (level 4, 800 gold); the catalog.
- Test: also `Support/TestConfig.cs` (`ChargeStopDistance`), `Core/SystemOrderTests.cs`, `Performance/StressTests.cs` with `CrowdArms.cs`, `Content/ContentBlobTests.cs`, `ItemContentTests.cs`, `AI/CharacterAITests.cs`, `AI/BasicAttackUseTests.cs`, `AI/HandUseTests.cs`, `Physics/`, `UI/ContentFactsTests.cs`.

**Interfaces:**
- Consumes: `BusyUnits`, `Stunned`, `Push`, `SkillReach.MinRange`, the range by level.
- Produces: `SkillAsset.ChargeSpeed` (tiles per second, 0 for none), `SkillBlob.IsCharge`. The bake refuses it on anything but an `Enemy` skill without an area, a projectile or further hits, on a basic attack, a consumable's skill and an enemy's skill (only characters have the state), and with an upgrade. `ChargeSpeed` × the tick length stays within `SensorMargin` (10 × 0.1 = 1, the shipped margin; a test on the shipped content).
- `Charge : IComponentData, IEnableableComponent { Entity Target; ContentId SkillId; int Level; uint EndTick; bool IsCancelled; }` on characters only, added disabled; with it, `Stunned` and `Push` a player's state types are 16, and a `ComponentTypeSet` holds 15, so `UnitFactory` adds and removes the players' own types as a set of their own. `SkillExecutionSystem` spends the cooldown and the mana and enables it instead of the `Swing`; `EndTick` = tick + 2 × the ticks the way takes at `ChargeSpeed`, at least 2.
- `SkillReach.NeedsLine` is true for a charge, with a flag `IsBodyWide`: `Covers`, which knows the bodies, then casts a sphere instead of a ray, a little thinner than the user's body (a named margin, 0.05), and only as far as the run goes, to the target's edge, so a target or a user standing at a wall is no blocked way. The words of a blocked one are `HandUseRefusal.NoClearWay = "No clear way."`. (As built: also when no path clears the way, and when the walk that was to clear it ends nearer than the minimum: `ManualOrder.IsWayBlocked`. `SkillReach` has one constructor that takes every field, and `With` joins two reaches.)
- `ChargeSystem` (`SimActionGroup`, after `SkillExecutionSystem`, before `SkillImpactSystem`) is the only one that ends a charge. At its start the body takes `GetUnitSphere(radius, team, onlyWalls: true)`, which still belongs to its team's layer, so sensors find it, but collides with walls alone; at its end the usual one. It ends without a hit when the target is no living enemy here (`LivingUnits`; a killed enemy's entity is gone by the next tick), the user is stunned or pushed, `IsCancelled` (set by a manual move order in `ManualCommandSystem`), or `EndTick` came. (As built: a stun and a push that land set `IsCancelled` too, all three through `ActionBreaker`, since `UnitMovementSystem` has disabled a push of one tick again before `ChargeSystem` runs; it asks for no `Stunned` or `Push`.) Within `ChargeStopDistance` (`MovementRules`, 0.4: more than an ordinary walker's step of 0.25 a tick, which the config checks, since the target steps after the runner aimed) of the target's edge it ends and starts a `Swing` with `Aim` naming the target, `ImpactTick` by the skill's `ImpactTicks`, and the charge's level.
- `UnitMovementSystem` runs a charging unit straight at the target's present place at `ChargeSpeed`, the last step capped at the target's edge; no path, no yielding; others don't wait for it. It runs before `ChargeSystem` in the tick, so it asks the same first: a cancelled charge moves by the ordinary rule at once, one whose target is gone stands, and neither reads the target's place.
- Tooltip: "Rushes at the enemy", "Range 2 to 6", the stun's line from the effect.

- [ ] **Step 1: Write the failing tests:** `ChargeTests.RunsAtItsSpeed_ThenHitsAndStuns` (5 tiles in 5 to 6 ticks, a standing target), `CooldownAndManaSpentAtStart`, `ThroughOtherUnits_OnlyTargetHit`, `TargetWalksAway_StillHit`, `BlockedByTree_Refused`, `CornerCutsBody_RayClear_Refused`, `TargetAtWall_Allowed`, `UserAlongWall_Allowed`, `TargetDies_EndsWithoutHit` (killed on the way, the next tick run), `TargetBehindWall_EndsInTime`, `StunnedOnTheWay_Ends`, `PushedOnTheWay_Ends`, `MoveOrder_Ends_CooldownSpent`, `RecalledOnTheWay_NothingLeft`, `DiesOnTheWay_NoHit`, `AfterAnyEnd_CollidesWithUnits`, `IntoCrowd_PushedApart_NobodyInWall`, `SensorsFindCharging`, `ControlImmuneTarget_HitNotStunned`, `SlowedUser_SameSpeed`, `PotionByHandOnTheWay_WaitsThenGoes`, `AttackOrderOnTheWay_CarriedOutAfter`, `SwitchToAutobattleOnTheWay_RunsOn`, `Level2And3_ReachFarther_SameDamage`, `Autobattle_UsesInItsBand_ByHandToo`, `Autobattle_TooNear_NextSlot`, `ByHand_Far_WalksUpThenCharges`, `NoSwordOrAxe_Refused`, `Warrior_LearnsCharge`, `SameSeed_SameResult`; `BasicAttackUseTests.OnlyChargeOrWaveLooped_Attacks` (its charge half); `ShippedChargeSpeed_WithinSensorMargin`; the bake refusals; the tooltip.
- [ ] **Step 2:** Implement as above.
- [ ] **Step 3:** The affected tests and checks; a new speed case, `OneCrowdedLocation_200Units_Charges` (warriors that charge between enemies farther apart than the minimum; it asserts that charges started and landed), under the ceiling of the area case.
- [ ] **Step 4:** `docs/design/skills.md` (Charge becomes built, the fields' names for the numbers), `combat.md` (Autobattle; Hit timing: the blow on arrival), `interface-bars-and-panels.md` (the tooltip's lines), `interface-and-graphics.md` (Controls: "No clear way."); `guidelines/movement.md` (the charge's collider and line), `systems.md`, `tick.md`. Commit `feat: the warrior's charge`.

### Task 6: the charge and the push on the screen

**Reviewers:** architecture, performance, design
**Read:** design interface-and-graphics.md (Hit effects), character-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, performance-tests, testing

**Files:**
- Create: `Presentation/Units/MoveTrails.cs`; `Tests/EditMode/Presentation/MoveTrailsTests.cs`.
- Import from Task 7: `charge_streak_0` … `charge_streak_8`, `push_dust`.
- Modify: `UnitViews.cs`, `UnitView.cs`, `UnitAnimator.cs`, `HitEffectClips.cs`, `PresentationConfig.cs` and its asset, `PresentationInstaller.cs`, `PresentationLoop.cs`, `Tests/PlayMode/ScreenshotTour.cs`, the hits' atlas.
- Test: also `UnitViewsTests.cs`, `Content/HitArtImportTests.cs`.

**Interfaces:**
- Consumes: `Charge`, `Push` (read once a tick, only of units that have them enabled).
- Produces: `MoveTrails` leaves, once a tick at the feet of every charging unit, the light streak for its way on the screen (nine drawn ways, the others mirrored, as `ConeClips`), and at the feet of every pushed one the dust; each plays once where it was left, on the ground layer at `AimOrder`, under loot and units. They count against `HitDebrisMax`; pooled, no allocation once warm; a change of the watched location clears them.
- A charging unit faces its target and plays the walk clip at a faster rate (`ChargeClipSpeed`, `PresentationConfig`); a pushed one keeps its facing, back or front, and its frame.

**Corrections while building:**
- `MoveTrails` has no pool of its own: `HitEffects.LeaveOnGround` plays its clips, so the limit, the clearing and the pool are the effects'. The way on the screen is `ScreenWays`, taken out of `HitEffects`.
- The states are read in tick T, and the trail is left for the step of T + 1 (a streak as the drawn step ends): at the feet in T there would be one before the first step and none for the last.
- The hits' atlas packs the whole folder `Art/Hits`, so it needs no change.
- A pushed unit keeps its facing, left or right: a unit has one drawn side, so there is no back or front.
- A charge that a move order breaks off leaves no streak for that tick's step, which is already the walk's.

- [ ] **Step 1: Write the failing tests:** `Charging_LeavesStreaks_ForItsWay` (all 16 ways), `Pushed_LeavesDust_NoStreaks`, `Stands_LeavesNothing`, `Trails_UnderUnits`, `Limit_DebrisMax`, `WatchedLocationChanges_Cleared`, `Charging_FacesTarget_FastWalk`, `Pushed_KeepsFacing`, `PooledView_NothingLeft`, `NoAllocationsWarm`.
- [ ] **Step 2:** Implement as above; two tour stops, a charge on the way and a wave just landed.
- [ ] **Step 3:** The affected tests and checks.
- [ ] **Step 4:** `docs/design/interface-and-graphics.md`, `character-graphics.md`; `presentation-units-and-world.md`. Commit `feat: the charge and the push on the screen`.

### Task 7: the art (cloud)

**Reviewers:** none of its own; the imports are reviewed with Tasks 1 to 6.

Runs first, on `plan06-m8-stun-knockback-charge-art`, by the repo's scripts and the skill `pit-pixel-art`; **Yura sees a picture of it before the code** (promised in the thread). In `Hits/`: `stun_stars` (a loop of yellow stars that circle, pivot at the bottom middle, as `taunt_mark`), `charge_streak_0` … `_8` (thin light streaks behind the runner, every 22.5 degrees as Cleave's sweeps), `push_dust` (a low brown puff along the ground), `force_wave_ring` (a pale ring that runs outward to 2.3 tiles from the center and doesn't look like the taunt's red wave). Icons 32×32: `charge`, `force_wave`; the effect icon `stunned` (10×10). The tail strike needs none: the window lists no enemy skills.

### M8 end

As M7's: the whole-PR review (architecture, design, performance, ui), its fixes as `fix: milestone review findings`; on the PC, once: the speed tests, the full PlayMode suite, the tour; the Status line, `roadmap.md` and the design README last; Yura's go before merge. M8 is the plan's last milestone: after its merge comes the whole-main review.

**For Plan 07, from earlier milestones:**

- From M5, for the first buff that launches projectiles (the ice spikes): the launch (`Launch` and its archetype) is private to `SkillImpactSystem`. Move it to one shared struct, and let the tests that build a projectile by hand (`GameScenes`, `StressTests`, `ProjectileViewsTests`) use it.
- From M4, for the first support skill that restores mana: autobattle picks for an ally skill that heals by the health share (`HealthShares`); one that restores mana should pick by the mana share. By hand the player picks (`2026-12-23-target-aiming.md`). No shipped skill restores an ally's mana yet.
- Bleeding and burning as effects with damage over time (Yura, 2026-12-24).
