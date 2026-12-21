# Plan 06 — combat mechanics: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-20, plan PR #61, with M6 and M8). M1 done (2026-12-20, PR #62). M2 detailed with Yura (2026-12-20) and done (2026-12-21, its PR). M3 to M8 are outlines, each detailed with Yura before it starts (Yura, 2026-12-20). M6's skill upgrades and M8 (stun, knockback, charge) come from the roadmap's candidate list, not from this thread's answers: Yura's approval of the plan confirms them.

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
| M2 — weapon and armor types, magic attack, sets | Items show their weapon or armor type; a warrior skill tied to swords and axes (Whirlwind) is greyed out and not used with no weapon or a shield alone; Toughness gives nothing without heavy body armor (the new `iron_armor`); the stats window shows magic attack and magic defense; jewelry gives magic defense; wearing two pieces of a set shows its partial bonus, four the full one |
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

## M3 to M8 — outlines


Each is detailed with Yura before it starts (Yura, 2026-12-20): the questions below are asked then, the answers recorded in `docs/design/`, and the milestone's tasks written into this file. The task lists are a first cut.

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
