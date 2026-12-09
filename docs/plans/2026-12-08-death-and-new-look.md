# Death and the new look — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-08, plan PR #29); M1 "bodies stay" done (Tasks 1–5 and 5b, PR #31); M2 "the new character look" done (Tasks 6, 7, 8a, 8b, 10 and the milestone review fixes, PR #32; Task 9's art sample approved by Yura); M3 "the enemies redrawn" done (Tasks 11, 12 and 13 and the milestone review fixes, PR #33; Task 12 reduced by Yura on 2026-12-09 to one fixed bandit look). The plan is done; its whole-`main` review ran on 2026-12-09, its fixes are the plan `2026-12-09-main-review-fixes.md`.

**Goal:** A character that dies lies where it fell until Rejoin (no longer sent to the hub), a rejoined first member walks back to its group before it leads again, and every unit is redrawn in the reference style Yura chose: one drawn side (humanoids from the front, beasts side-on), two bare humanoid bodies (male and female) with hair, beard and skin tone per character, a new drawn cloak slot and a hood, and the enemies redrawn to match.

**Architecture:** A dead character stops being a unit as today, and a small **body** entity (`FallenBody`, with `LocalTransform` and `LocationId`, like a `GroundItem`) is created where it died; `Fallen` keeps the death tick and points at the body. One struct, `FallenMembers`, is the only place that makes a member fallen (creates its body) or raises it (destroys the body), used by death, wipe, Rejoin, Recall and the load. `ItemContainers.IsInHub` no longer counts a fallen character as in the hub. An enableable `Rejoining` tag keeps a rejoined member from leading until it reaches its group (`GroupLeaders.Fill` skips it, `RejoinArrivalSystem` clears it). Presentation draws bodies with a new `Bodies` class keyed by body entities. For the new look, facing drops to two values (right, mirrored left), clips lose their back frames, an `Appearance` component (body type, hairstyle, beard, skin tone as content ids from an `AppearanceAsset`) is saved and drawn as extra layers, both bodies share one rig so gear and hair are drawn once (Yura: clothes are not fitted to the body), and the cloak is a twelfth equipment slot drawn on two layers. The art is drawn in the cloud by a seeded Python generator (as the field art was), shown to Yura as a sample first, and handed to the PC through git.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics 6.6, Burst, Collections, URP 2D, VContainer 1.19, Unity Test Framework (EditMode; PlayMode smoke and rendered performance tests through `tools/run-editmode-tests.ps1`); art: Python 3 + Pillow + NumPy in the cloud (`/mnt/project-files/art/`).

**Spec:** `docs/design/` — characters-and-progression.md ("Death", and "Appearance" in "Roster and hiring"), combat.md (the group's leader), items-and-enhancement.md ("The cloak" in "Equipment slots"), interface-and-graphics.md ("Character graphics", with "Dead characters' bodies" and the new look's rules merged in). Rules: `CLAUDE.md`, `docs/architecture/dots-guidelines.md`, `docs/architecture/presentation.md`. Roadmap: `docs/plans/roadmap.md`, "Death and the new look". References (style only, never copied): `/mnt/project-files/art/references/character/` (01–07) and `/mnt/project-files/art/references/enemies/`.

**Decisions taken for this plan (Yura, 2026-12-08, in the plan thread):** (1) the rejoined first member walks to its group while the next living member leads (asked again and confirmed); (2) units are drawn from the front only (no back view; narrowed in M3, Yura 2026-12-09: humanoids from the front, beasts side-on); (3) a hood is helmet-slot headgear, the cloak has no hood and hangs behind the back; (4) the body is drawn in layers for the Plan 05 editor: hair and beard layers (3–4 hairstyles, 3 beards to start), skin tone as a tint, headgear hides the hair; (5) a woman gets a female body (two bodies), and clothes are not fitted to the body: both bodies share one rig, gear and hair are drawn once; (6) the enemies' style reference is the Stoneshard enemies page (wolf, rat swarm, brigands); (7) enemy patrols and packs are **not** in this plan (decided for later: a pack always helps its own; design: world-and-locations); (8) the dead body is its own entity in the location (approach 1 of three: a `Dead` unit was rejected for the risk of every combat and AI system having to skip it, the body's position on `Fallen` for not fitting the per-location `LocationId` model). (9) **added in M1:** when the whole group dies it stays in its location, every member a body, the location still watchable, until Recall (option B, Task 5b; replaces the wipe returning the group to the hub at once). **[builder]** No separate face option (a face layer can be added later without redrawing); beards only for the male body; a hire's look is random until the editor.

**Out of this plan:** patrols, packs, spawn spread, temperament and leash (all stay planned), the resurrection skill (later; it will target the body), the character editor and the group window (Plan 05), more bandit kinds, a face layer, cellar and hub tiles. No balance report runs in this plan (Yura, 2026-12-07: only when he asks).

**Where it runs:** code tasks on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session. The session only coordinates (`CLAUDE.md`, Process): per task a fresh implementer subagent (reads the task, `docs/design/`, the guidelines and the area doc, invokes `superpowers:test-driven-development` and the Unity skills the task names), the reviewers of the task's `**Reviewers:**` line, fixes, one commit, a short report in Russian with `Скиллы: …` and `Ревьюеры: …`, then Yura's go. **Art is drawn only in the cloud** (Tasks 9, 10, 11, 12): a cloud session runs the generator in `/mnt/project-files/art/units/`, shows previews in the thread, and pushes the PNGs and their `manifest.json` to an art branch (`<milestone branch>-art`); the PC session merges that branch and imports it. The PC never redraws art and art never travels as text in Remote Control instructions (lesson of the field art pass). After the last task: the whole-`main` review by every role.

**Milestones (one branch and PR to `main` each; each PR's last change updates this plan's Status line, `docs/plans/roadmap.md` and the design README's state paragraph):**

| Milestone | Tasks | What Yura sees |
|---|---|---|
| M1 — bodies stay | 1–5, 5b | Press Play, let a character die in the field: it lies where it fell (today's placeholder art), the others keep fighting; the debug panel shows it as dead in the field and won't give it an item; Rejoin: the body disappears, the character appears at the entry and walks to its group while the second member leads; save and reload: the dead member lies at the entry; the whole group dies: everyone lies, the location stays on screen, Recall brings them back (Task 5b, Yura 2026-12-08) |
| M2 — the new character look | 6–10 | Characters drawn in the new style from the front only: a male or female bare body with its own hair, beard and skin, wearing the redrawn gear; a cloth cloak and a cloth hood in the general store; the debug panel changes a character's body, hair, beard and skin |
| M3 — the enemies redrawn | 11–13 | Rats, the rat king, wolves and bandits in the same style; the bandit has one fixed look (Yura, 2026-12-09); the rendered performance tests on the big field still under their ceilings |

## Global Constraints

- Everything in the Global Constraints of Plans 01–04 and the Large maps plan still holds (English only, DI, `static` only when required, naming, SOLID, no hardcoded balance or look-and-feel, determinism through `SimRandom` only, presentation never writes components, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor, asset changes through a throwaway batchmode `-executeMethod` script with the editor closed, deleted afterwards).
- **No balance report** in this plan (Yura, 2026-12-07).
- **Old saves stay valid:** the equipment layout only grows by appending (the cloak is index 11); a save without `Appearance` loads the male body, the first hairstyle and skin tone and no beard, with no warning; a save's fallen members load as fallen with bodies at the entry. Shipped content is never renamed (appearance options included).
- **Every new number is config or content:** `RegroupDistance` (existing) decides arrival; appearance options in `AppearanceAsset`; the cloak's and hood's stats and prices on their item assets; layer order in `PresentationConfig.LayerOrder`; frame counts and rates in the looks.
- **Appearance never touches the simulation's random stream:** a hire's look is rolled from its own seed, `math.hash` of the new character's `PersistentId` and the simulation seed, so hires keep every other random sequence (combat, loot, spawns) exactly as today; the same seed and the same hires give the same looks.
- **No body leaks:** at the end of every tick, every `FallenBody` entity's character is fallen with `Fallen.Body` pointing back at it, and every fallen member of a group **in a location** has exactly one body there. The one exception: right after a load, a hub group waiting to reenter (`ReenterLocation`) has fallen members without bodies until its send places them (Task 4). A test helper asserts this after every tick of the Task 1 soak test.
- **Art:** Pit's own sprites in the references' style, never traced or copied; drawn by a seeded, reproducible generator kept in `/mnt/project-files/art/units/` (not in the repo); unit and gear sheets stay at 128 pixels per unit, a humanoid about 1.5 times its footprint (existing `LooksTests`); every sheet is packed into `UnitsAtlas`.
- **Performance ceilings stay:** simulation tick under 10 ms (EditMode stress tests) and the rendered ceilings in `docs/architecture/measurements.md`; more layers per character must not push them over.

## Review Focus

1. **A death in the same tick as a Rejoin, a Recall or the group's wipe** (two members die together, the last one dies the tick a Rejoin arrives): no body is left behind and no fallen character is without a body. → `Soak_DeathsRejoinsRecalls_NoBodyLeaks` and `SameTickDeathAndRecall_NoBody` in Task 1.
2. **A hub action aimed at a dead member** (give it an item, buy into its inventory, enhance its gear, teach it a skill): refused with nothing changed; unloading its inventory still works. → `HubActions_OnDeadMember_Refused`, `Unload_DeadMember_Works` in Task 2.
3. **The rejoined first member never arrives** (its acting leader dies on the way, the leader stands where it can't be reached, the group is recalled): the group always has a leader while a member is alive, and the tag never survives a return to the hub. → `Rejoined_OthersDie_LeadsAtOnce`, `Rejoined_LeaderUnreachable_OtherStillLeads`, `Recall_ClearsRejoining` in Task 3.
4. **An old save** (no appearance, 11 equipment slots, fallen members, every member fallen): it loads; fallen members lie at the entry; a group saved with nobody alive stays in its location with every body at the entry (the Task 5b rule; first written as "in the hub"). → `OldSave_NoAppearance_LoadsFirstOptions` (Task 8a), `Load_FallenMember_BodyAtEntry` (Task 4), `Load_AllFallen_StaysInLocation_BodiesAtEntry` (Task 5b), `OldSave_ElevenSlots_LoadsWithEmptyCloak` (Task 7).
5. **A look that doesn't fit a body** (gear or a hairstyle whose frame counts differ from the body's, the female body's clips not matching the male one's, an incomplete body clip): the layer is hidden with one warning, the rest of the character still draws, nothing throws. → `GearWithoutBodyClips_Hidden_WarnsOnce`, `HairWithoutBodyClips_Hidden_WarnsOnce` in Task 8b.

---

## File structure

```
Assets/_Pit/Scripts/
  Sim/Roster/FallenBody.cs                  new: FallenBody { Entity Character } (Task 1)
  Sim/Roster/FallenMembers.cs               new: Fall / Raise, the only writer of Fallen and bodies (Task 1)
  Sim/Roster/CharacterComponents.cs         Fallen gets Entity Body (Task 1); Rejoining tag (Task 3)
  Sim/Progression/CharacterDeathSystem.cs   bodies instead of the hub (Task 1)
  Sim/Roster/RejoinGroupSystem.cs, RecallGroupSystem.cs   raise through FallenMembers (Task 1); Rejoining (Task 3)
  Sim/Items/ItemContainers.cs               IsInHub without Fallen (Task 2), + the systems constructing it
  Sim/AI/RejoinArrivalSystem.cs             new: clears Rejoining on arrival (Task 3)
  Sim/AI/GroupLeaders.cs, CharacterDecisionSystem.cs   skip rejoining leaders; rejoining fights as defend (Task 3)
  Sim/Roster/SendGroupSystem.cs             a reentering group's fallen members get bodies at the entry (Task 4)
  Presentation/Units/Bodies.cs              new: views of bodies (Task 5); Corpses.cs skips characters with a body
  Presentation/Units/Facing.cs, FacingRules.cs, UnitLayers.cs, UnitAnimator.cs   two facings, one layer order (Task 6)
  ContentAssets/SpriteClip.cs, BodyLook.cs, GearClips.cs   front frames only (Task 6)
  Sim/Content/EquipmentSlotKind.cs, EquipmentType.cs; Sim/Items/EquipmentLayout.cs, EquipmentFit.cs   the cloak (Task 7)
  ContentAssets/GearLook.cs                 the cloak's Over clips (Task 7)
  Sim/Roster/Appearance.cs, SetAppearanceSystem.cs   new (Task 8a)
  ContentAssets/AppearanceAsset.cs          new: bodies, hairstyles, beards, skin tones (Task 8a; looks in 8b)
  Presentation/Units/UnitLayer.cs, UnitLooks.cs, UnitViewFactory.cs   hair, beard, cloak layers, body by type (Tasks 7, 8b)
  Save/Records/CharacterRecord.cs           Appearance (Task 8a)
  DevTools/                                 dead label (Task 2), appearance pickers (Task 8a)
Assets/_Pit/Art/Units/                      new art (Tasks 10–12), replacing Art/Placeholders/Units and /Gear
Assets/_Pit/Content/Appearance/appearance.asset   new (Task 8a)
Assets/_Pit/Content/Items/cloth_cloak.asset, cloth_hood.asset   new (Task 7)
/mnt/project-files/art/units/               the generator (cloud only; Tasks 9–12)
```

### System order after this plan (only the changes)

- `RejoinArrivalSystem` runs in `SimInputGroup`, after `EnemyDecisionSystem` and right before `CharacterDecisionSystem`, after movement of the previous tick has settled (it reads positions and clears `Rejoining`; the decision in the same tick already sees the cleared tag).
- `CharacterDeathSystem`, `RejoinGroupSystem`, `RecallGroupSystem`, `SendGroupSystem` keep their places.

---

## M1 — bodies stay

### Task 1: A death leaves a body

**Reviewers:** architecture, design

Yura (2026-12-07, 2026-12-08): a dead character's body stays in the location until Rejoin; Recall and the group's wipe bring everyone back alive.

**Files:**
- Create: `Sim/Roster/FallenBody.cs` (`public struct FallenBody : IComponentData { public Entity Character; }`, named apart from `BodyLook` and the unit view's body layer; the entity also has `LocalTransform` and `LocationId`, no collider, no `PersistentId`: bodies are not saved, the load makes them again, Task 4)
- Create: `Sim/Roster/FallenMembers.cs` (a struct over an `EntityCommandBuffer` and `ComponentLookup<Fallen>`; the only simulation code that enables or disables `Fallen` and creates or destroys bodies; the one exception is `SaveLoader.RestoreFallen`, which restores `Fallen.Tick` with no body, see Task 4)
- Modify: `Sim/Roster/CharacterComponents.cs` (`Fallen { uint Tick; Entity Body; }`, doc comment: dead in its group's location, its body lying there), `Sim/Progression/CharacterDeathSystem.cs` (reads the dying unit's `LocalTransform` and `LocationId` before `RemoveUnitComponents`; a member with a living groupmate falls through `FallenMembers.Fall`; a wipe raises every fallen member through `Raise`), `Sim/Roster/RejoinGroupSystem.cs`, `RecallGroupSystem.cs`, `DisbandGroupSystem.cs` (all through `Raise`)
- Test: `Tests/EditMode/Roster/BodyTests.cs` (new), `FallenTests.cs` (updated: no "back to the hub"), `Tests/EditMode/Support/SimTestWorld.cs` (`AssertNoBodyLeaks()` for the Global Constraint)

**Interfaces:**
- Produces: `FallenBody`; `Fallen.Body`; `FallenMembers(EntityCommandBuffer commands, ComponentLookup<Fallen> fallen)` with `void Fall(Entity character, uint tick, int locationIndex, float2 position)` (creates the body, sets `Fallen { Tick, Body }`, enables it) and `void Raise(Entity character)` (destroys `Fallen.Body` when it is not `Entity.Null`, disables `Fallen`, clears `Body`); a fallen character's body is found through `Fallen.Body` only (no query by character).

- [ ] **Step 1: Write failing tests**

```csharp
// BodyTests
[Test] public void Death_WithLivingGroupmate_BodyWhereItDied()        // one FallenBody, same LocationId and position, Fallen.Body points at it
[Test] public void Body_IsNoUnit_NotTargeted_NoCollider()           // enemies ignore it; no PhysicsCollider; a unit walks through its spot
[Test] public void TwoDieSameTick_OneAlive_TwoBodies()
[Test] public void LastMemberDies_GroupInHub_NoBodies()              // the earlier fallen member's body is gone too
[Test] public void Rejoin_DestroysBody_ArrivesAtEntry()
[Test] public void Recall_DestroysBodies_EveryoneInHub()
[Test] public void SameTickDeathAndRecall_NoBody()                   // Review Focus 1
[Test] public void Soak_DeathsRejoinsRecalls_NoBodyLeaks()           // Review Focus 1: 2 groups, seeded deaths, Rejoin and Recall every few ticks, AssertNoBodyLeaks each tick
[Test] public void DeadMember_GetsNoKillXp()                          // unchanged rule, pinned for the new state
[Test] public void Raise_WithoutBody_OnlyClearsFallen()             // a fallen member right after a load (Body is Entity.Null)
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `CharacterDeathSystem` keeps its order and its wipe check; only the fall itself goes through `FallenMembers`. `UnitFactory.RemoveUnitComponents` is unchanged.
- [ ] **Step 4: Run the whole EditMode suite** (`unity-pipeline`, open editor).
- [ ] **Step 5: Update `docs/architecture/dots-guidelines.md`** (the body is a per-location entity like a ground item; `FallenMembers` is its only writer) **and commit** `feat: a dead character leaves a body in the location (Death Task 1)`.

### Task 2: The dead are in the location, not in the hub

**Reviewers:** architecture, design

**Files:**
- Modify: `Sim/Items/ItemContainers.cs` (`IsInHub`: the stash, or a character with no group or whose group is in no location; the `Fallen` lookup and constructor parameter go away), every place constructing it (`BuyItemSystem`, `BuybackItemSystem`, `SellItemSystem`, `LearnSkillSystem`, `DismantleItemSystem`, `EnhanceItemSystem`, `UnloadInventorySystem`, `SetItemLockSystem`, `ItemCommandSystem`, `AttachItemInstanceSystem`, `Tests/EditMode/Support/SimTestWorld.cs`); `ItemCommandSystem` keeps its own read-only `ComponentLookup<Fallen>` for the refusal below
- Modify: `docs/architecture/dots-guidelines.md` (the line saying `ItemContainers.IsInHub` counts a fallen character)
- Modify: `DevTools/DebugSnapshotReader.cs` (a fallen member's place is its group's location, the suffix ` (dead)`), `CharacterView.cs` (` · dead`), `GroupRow`/`GroupView` (`HasFallen` → `HasDead`, Rejoin enabled as today)
- Modify: `docs/design/characters-and-progression.md` ("Death" rewritten to the new rules, the "Planned: bodies stay" section folded into it; Rejoin, Recall and the wipe as built), `docs/design/interface-and-graphics.md` (only the debug panel line if it names "fallen"), `docs/design/README.md`
- Test: `Tests/EditMode/Items/ItemCommandTests.cs`, `Economy/` shop tests, `Skills/` learn tests, `DevTools/DebugSnapshotReaderTests.cs`, `DebugPanelTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void HubActions_OnDeadMember_Refused()     // Review Focus 2: move an item into it from the stash, buy into it, enhance its gear, learn a skill: each refused, nothing changes
[Test] public void Unload_DeadMember_Works()             // Review Focus 2
[Test] public void OwnInventoryToEquipment_DeadMember_Refused()   // [builder] a dead character takes no orders: moves between its own containers and out of them (to the stash) are refused; only Unload moves its items
[Test] public void Snapshot_DeadMember_PlaceIsLocation_SuffixDead()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `ItemCommandSystem` refuses any move whose source or target container owner is fallen (the unload is its own system and is unaffected). The rule is in the design (characters, the Planned death section, **[builder]**).
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: the dead stay out of the hub (Death Task 2)`.

### Task 3: The rejoined first member walks to its group before it leads

**Reviewers:** architecture, design, performance

Yura (2026-12-08): a rejoined first member first walks to its group while the next living member leads.

**Files:**
- Modify: `Sim/Roster/CharacterComponents.cs` (`public struct Rejoining : IComponentData, IEnableableComponent {}`), `CharacterFactory.cs` (added, disabled), `RejoinGroupSystem.cs` (enabled on each arriving member), `FallenMembers`/`RecallGroupSystem`/`CharacterDeathSystem` (disabled when the member falls, is recalled, or its group wipes)
- Create: `Sim/AI/RejoinArrivalSystem.cs` (Burst, `[UpdateInGroup(typeof(SimInputGroup))]`, after `EnemyDecisionSystem`, before `CharacterDecisionSystem`; per location it fills a `GroupLeaders` from the tags as they stand, then collects every rejoining character that arrived (it is the leader `Fill` fell back to because every living member is rejoining, or it is within `DecisionRules.RegroupDistance` of `LeaderOf(group)`, edge distance as regrouping measures), and only then disables their tags (collect first, then write: the result never depends on iteration order))
- Modify: `Sim/AI/GroupLeaders.cs` (`Fill(..., ComponentLookup<Rejoining> rejoining)` picks the first living member without an enabled `Rejoining`, falling back to the first living one; the one place this rule lives, used by both systems), `Sim/AI/CharacterDecisionSystem.cs` (a rejoining character on autobattle decides with the defend mode and as a non-leader, whatever its group's mode)
- Modify: `docs/design/combat.md` (leader paragraph: the Planned sentence becomes the rule), `docs/design/characters-and-progression.md` ("Leader after Rejoin" as built)
- Modify: `docs/architecture/dots-guidelines.md` (4.3 system order: `RejoinArrivalSystem`)
- Test: `Tests/EditMode/AI/RejoinLeaderTests.cs` (new), `GroupLeaderTests.cs`, `SystemOrderTests` (the new system's place)

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void RejoinedFirst_SecondLeads_UntilWithinRegroupDistance()
[Test] public void RejoinedFirst_WalksToLeader_InSpreadModeToo()
[Test] public void RejoinedFirst_Arrives_LeadsAgain_SameTick()
[Test] public void AllLivingRejoining_FirstArrivesAndLeads()
[Test] public void TwoRejoined_ArrivalIndependentOfOrder()          // group [A, B, C], A and B rejoining: same result whatever the query order
[Test] public void Rejoined_OthersDie_LeadsAtOnce()                   // Review Focus 3
[Test] public void Rejoined_LeaderUnreachable_OtherStillLeads()       // Review Focus 3: no path to the leader: it stands, the other keeps leading, no exception
[Test] public void Recall_ClearsRejoining()                           // Review Focus 3
[Test] public void Rejoined_Manual_FollowsOrders_TagClearedOnArrival()
[Test] public void SameSeed_SameDecisions_WithRejoins()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `RejoinArrivalSystem` iterates only enabled `Rejoining` (an empty query costs one `IsEmpty` check); no per-tick allocation outside Temp.
- [ ] **Step 4: Run the whole EditMode suite** plus the AI stress test (`tools/run-editmode-tests.ps1` only if the editor is closed; otherwise listed as pending).
- [ ] **Step 5: Commit** `feat: a rejoined leader walks to its group first (Death Task 3)`.

### Task 4: Dead members after a load

**Reviewers:** architecture, design

**[builder]** After a load a dead member stays dead and lies at the location's entry point, with the time it has waited kept.

**Files:**
- Modify: `Sim/Roster/EntryFormation.cs` (`Place(NativeArray<Entity> arriving, in Location location, NativeArray<Entity> lying, NativeList<float2> lyingSpots)`: one formation for both lists, spacing over every member, the living placed as units first, then one spot per lying member returned for its body; the old `Place` calls it with an empty `lying`), `Sim/Roster/SendGroupSystem.cs` (a sent group's fallen members, possible only for a group reentering after a load, get a body through `FallenMembers.Fall` at their returned spots, keeping their `Fallen.Tick`), `Save/SaveLoader.cs` (`RestoreFallen` keeps setting `Tick`; `Body` stays `Entity.Null` until the send), `Save/SaveWriter.cs` (unchanged record; checked)
- Modify: `docs/design/README.md` section 5 ("Saving": dead members lie at the entry after a load), `docs/architecture/dots-guidelines.md` (`SaveLoader.RestoreFallen` is the one writer of `Fallen` besides `FallenMembers`: it restores the tick with no body until the send)
- Test: `Tests/EditMode/Save/SaveLoaderTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Load_FallenMember_BodyAtEntry()          // Review Focus 4: one body per fallen member, in the location, within the formation around the entry
[Test] public void Load_FallenMember_WaitKept_RejoinAfterRest()
// Load_AllFallen_GroupInHub_NoBodies was written here first; Task 5b replaced it with Load_AllFallen_StaysInLocation_BodiesAtEntry (a group saved with nobody alive stays in its location)
[Test] public void SaveLoad_DeadMember_RoundTrips()         // a body after load, AssertNoBodyLeaks
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `SendGroupSystem` sends only hub groups and already skips fallen members; a hub group has fallen members only right after a load (death, Recall and the wipe raise everyone who comes back), so the bodies are placed where it skips them today.
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: dead members lie at the entry after a load (Death Task 4)`.

### Task 5: Bodies on screen

**Reviewers:** architecture, design, performance

**Files:**
- Create: `Presentation/Units/Bodies.cs` (injected into `UnitViews`, a singleton the container disposes, `UnitViews` does not own it; synced inside `UnitViews.Sync` after the living units are drawn and before `Corpses` and `EndFrame`, so a dying unit's view is still there to read its facing): its own `EntityViewSet<UnitView>` over a read-only query of `FallenBody` + `LocalTransform` + `LocationId` (views from `UnitViewFactory`, its own pool, never mixed with the unit views'), synced on a new tick or a watched-location change: a new view is styled from the body's character (`Character.ClassId` look, `EquipmentSlot` gear) and, when that character's `UnitDiedEvent` is in the newest tick, plays die from frame 0 facing as the unit's view faced (read with `TryGet`, never taken), else shows the die clip's last frame; health bar hidden, never in `Visible` (not pickable); off hand not drawn (existing rule); no fade; a body gone → its view is restored and released by its set
- Modify: `Presentation/Units/Corpses.cs` (skips a victim whose `Fallen` is enabled: a character with a body; its unit view is released as any gone entity's, so nothing is drawn twice; a wiped group's last death is unchanged), `UnitViews.cs`, `PresentationInstaller.cs`
- Modify: `docs/architecture/presentation.md` ("Swings and deaths on screen": bodies), `docs/design/interface-and-graphics.md` (corpse line 60: enemies only, characters lie until their body is gone; in line 61 only the sentence about a rejoined character next to its own fading body goes, the wipe sentence stays; the bodies bullet of "Planned: the new character look" moves into the current rules)
- Test: `Tests/EditMode/Presentation/BodiesTests.cs` (new), `UnitViewsTests.cs`, `SelectionTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Death_SeenTick_PlaysDie_ThenLies_NoFade()          // still drawn after CorpseSeconds + CorpseFadeSeconds
[Test] public void Body_FirstSeen_DrawnOnLastDieFrame()             // watch another location, switch back
[Test] public void Body_NotPickable_NoHealthBar()
[Test] public void Body_Gone_ViewReleased_PooledViewClean()          // Rejoin: the view goes back to the pool with tint, bar and no gear
[Test] public void Body_DrawsGear_OffHandHidden()
[Test] public void EnemyCorpse_StillFades()
[Test] public void SelectedDies_NextLivingSelected()               // existing rule, with the body on screen
[Test] public void Sync_NoBodies_NoAllocation()                     // the 250-view performance pattern: an empty query costs one IsEmpty check
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke and rendered tests through `tools/run-editmode-tests.ps1` (editor closed, or pending in the report).**
- [ ] **Step 5: Commit** `feat: bodies lie on screen until Rejoin (Death Task 5)`, then the M1 PR (Status line, roadmap, README state paragraph as its last change).

### Task 5b: A wiped group lies in its location until Recall

**Reviewers:** architecture, design, performance

Yura (2026-12-08, in the M1 thread, option B): when the whole group dies, its members' bodies stay and the location can still be watched; the group stays in its location, every member dead with a body, until the player recalls it. This replaces the rule that the wipe brings everyone back to the hub at once (Yura, 2026-12-05). **[builder, Yura said "норм"]** Rejoin keeps working for a group with nobody alive (after `RejoinDelayTicks` a member arrives at the entry; with nobody else alive the first one back leads, Task 3's rule); the location keeps being simulated (a group is in it); a group saved with every member dead loads in its location with the bodies at the entry.

**Files:**
- Modify: `Sim/Progression/CharacterDeathSystem.cs` (no wipe branch: every dying member with a group falls through `FallenMembers.Fall`, the group keeps its `Location`; the `wipedGroups` set and the wipe's `Raise`/`Rejoining` code go), `Sim/Roster/RejoinGroupSystem.cs` (works with no living member), `RecallGroupSystem.cs` (an all-dead group is recalled like any other), `SendGroupSystem.cs` + `EntryFormation` (a reentering group with nobody alive lays only bodies: today it rejects a send with no living member), `Save/SaveLoader.cs` (an all-fallen group in a location is restored like any other, with `ReenterLocation`; the "every member fallen → hub" repair and its warning go; the Task 4 hub-saved repair stays), anything else that assumed a group in a location has a living member (grep `HasLivingMember`, `LivingUnits`, `GroupLeaders.LeaderOf` returning `Entity.Null`, the location freeze rule's group count, kill credit)
- Modify: `Presentation/` only if needed: the screen no longer switches to the hub view on a wipe (the group stays watched); with no living member nothing is selected and the camera stays where it is (existing rules, check them); the wipe's deaths are bodies (`Corpses` skips them because `Fallen` is enabled)
- Modify: `docs/design/characters-and-progression.md` (Groups: "A group stays in its location while at least one member is alive" → until Recall; Death: the wipe rule), `interface-and-graphics.md` (line 61 goes: the last death is a body like the others; the watched group stays watched, nothing selected), `world-and-locations.md:54` (a group farms until recalled; the wipe line), README (Saving: an all-dead group loads in its location), keeping the planned tutorial and boss-run lines consistent (the tutorial's "wiped-out group comes back at the camp's entry" and the boss run's "ends when the group is wiped out" stay planned; say how they relate to this rule in one clause each if they now read wrong); `docs/architecture/dots-guidelines.md` (4.4 body lifecycle, 4.9 load)
- Test: `Tests/EditMode/Roster/BodyTests.cs`, `FallenTests.cs` (wipe tests rewritten: the group stays), `AI/RejoinLeaderTests.cs`, `Save/SaveLoaderTests.cs` (`Load_AllFallen_GroupInHub_NoBodies` becomes `Load_AllFallen_StaysInLocation_BodiesAtEntry`), `Presentation/UnitViewsTests.cs` / `BodiesTests.cs` / `SelectionTests.cs` (`WipedGroupInTheWatchedLocation_LastDeath_StillACorpse` becomes a body)

**Interfaces:**
- Consumes: `FallenMembers.Fall/Raise` (Task 1), `Rejoining` and `GroupLeaders.Fill` (Task 3), `EntryFormation.Place(arriving, location, lying, lyingSpots)` and `TakesHubActions` (Task 4), `Bodies` (Task 5).
- Produces: no new types. A group in a location may have no living member; `GroupLeaders.LeaderOf` is `Entity.Null` for it.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void LastMemberDies_GroupStaysInLocation_AllBodies()       // one body per member, Group.Location unchanged, AssertNoBodyLeaks
[Test] public void AllDieSameTick_GroupStays_AllBodies()
[Test] public void WipedGroup_Recall_AllInHubAlive_NoBodies()
[Test] public void WipedGroup_Rejoin_FirstBackLeadsAtOnce()              // after RejoinDelayTicks: at the entry, its body gone, leads (nobody else alive)
[Test] public void WipedGroup_LocationStaysSimulated()                    // enemies still act / spawn timers run (the freeze rule counts the group)
[Test] public void WipedGroup_DeadMembers_TakeNoHubActions()              // IsInHub false; Unload still works
[Test] public void Load_AllFallen_StaysInLocation_BodiesAtEntry()         // replaces Load_AllFallen_GroupInHub_NoBodies; no warning
[Test] public void WatchedGroupWiped_StaysWatched_NothingSelected_BodiesDrawn()   // presentation: no switch to the hub view, the last death plays die and lies
[Test] public void Soak_WithWipes_NoBodyLeaks()                           // the Task 1 soak with wipes allowed, AssertNoBodyLeaks every tick
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Keep `FallenMembers` the only writer of bodies. A group with nobody alive is an ordinary group in a location for every system; nothing new is saved.
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke and rendered tests through `tools/run-editmode-tests.ps1` (editor closed).**
- [ ] **Step 5: Commit** `feat: a wiped group lies in its location until Recall (Death Task 5b)`.

---

## M2 — the new character look

### Task 6: One drawn side

**Reviewers:** architecture, design, performance

Yura (2026-12-08): units are drawn from the front only; left is the mirror of right. (Narrowed by Yura, 2026-12-09: humanoids from the front, beasts side-on; one drawn side either way.)

**Files:**
- Modify: `Presentation/Units/Facing.cs` (`enum Facing { Right, Left }`), `FacingRules.cs` (`From` uses the screen x only, keeps the previous side under the threshold and within `FacingDeadZone`; `IsBack` removed), `UnitAnimator.cs` (no front/back turn), `UnitLayers.cs` (one order, applied when a view is taken), `PresentationConfig.cs` (`LayerOrder` replaces `FrontLayerOrder` with `[FormerlySerializedAs("FrontLayerOrder")]`; `BackLayerOrder` removed)
- Modify: `ContentAssets/SpriteClip.cs` (`Frames` with `[FormerlySerializedAs("Front")]`; `Back` removed; `IsComplete` without it), `GearClips.cs`, `BodyLook.cs`, every reader of `Front` (`Presentation/Units/UnitViewFactory.cs`, `UnitLooks.cs`, `UnitAnimator.cs`, `UnitLayers.cs`), `LooksTests`, the placeholder look assets (their back frames simply stop being referenced; the sheets are replaced in Tasks 10–12)
- Modify: `docs/design/interface-and-graphics.md` (the 4-direction rules, the shield and off hand behind the body while facing away, become the one-side rule), `docs/architecture/presentation.md`
- Test: `FacingTests.cs`, `UnitAnimatorTests.cs`, `UnitLayersTests.cs`, `LooksTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void From_UpScreen_KeepsSide()                // a move straight up keeps right or left
[Test] public void From_LeftMove_Left_Mirrored()
[Test] public void Layers_OneOrder_ShieldAlwaysInFront()
[Test] public void Clip_NoBackFrames_IsComplete()
[Test] public void Config_LayerOrder_MigratedFromFrontLayerOrder()   // Assets/_Pit/Presentation/PresentationConfig.asset keeps its order
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Look assets keep their serialized `Front` data through `FormerlySerializedAs`; a throwaway batchmode script re-saves them so the YAML loses `Back` (editor closed, deleted after).
- [ ] **Step 4: Run the whole EditMode suite; PlayMode smoke through the script.**
- [ ] **Step 5: Commit** `feat: units drawn from the front only (New look Task 6)`.

### Task 7: The cloak slot and the hood

**Reviewers:** architecture, design, performance

Yura (2026-12-08): a new drawn slot, the cloak, hanging behind the back; a hood is helmet-slot headgear.

**Files:**
- Modify: `Sim/Content/EquipmentSlotKind.cs` (`Cloak = 100`), `EquipmentType.cs` (`Cloak = 110`), `Sim/Items/EquipmentLayout.cs` (`Count` 12, index 11 is `Cloak`), `EquipmentFit.cs` (`Cloak` fits `Cloak`; `IsMain` includes it; `ScrollCategoryOf(Cloak)` is `Armor`: armor scrolls enhance it **[builder]**), save (11-slot saves load with an empty cloak)
- Modify: `ContentAssets/GearLook.cs` (`Over` clips: drawn on the second cloak layer; empty for every other item), `Presentation/Units/UnitLayer.cs` (append `Cloak`, `CloakOver`), `UnitLayers.cs` (a cloak's `Worn` on `Cloak`, its `Over` on `CloakOver`), `Assets/_Pit/Presentation/PresentationConfig.asset` `LayerOrder` (bottom first: `Cloak`, `Body`, `Boots`, `Armor`, `Gloves`, `CloakOver`, `Helmet`, `OffHand`, `MainHand`; Task 8b inserts hair and beard)
- Create: `Content/Items/cloth_cloak.asset` (rank 0, `Cloak`, a small `Defense` bonus, price like `cloth_gloves`), `cloth_hood.asset` (rank 0, `Helmet`, like `leather_cap` but weaker), both in the general store's list; placeholder gear sheets for both drawn by the cloud generator in the current placeholder style (the real art comes in Task 10)
- Modify: `docs/design/items-and-enhancement.md` (the cloak and hood as built: twelve slots, seven main ones; shipped item list), `interface-and-graphics.md` (cloak layers as built)
- Test: `Tests/EditMode/Items/EquipmentTests.cs`, `Save/SaveLoaderTests.cs`, `Presentation/UnitLayersTests.cs`, `Content/ItemContentTests.cs`, `Economy/EconomyContentTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Cloak_EquipsInCloakSlot_Only()
[Test] public void Cloak_IsMain_CanHaveRankAndEnhancement()
[Test] public void Hood_IsHelmet_ReplacesCap()
[Test] public void OldSave_ElevenSlots_LoadsWithEmptyCloak()     // Review Focus 4
[Test] public void CloakLayers_BehindBodyAndOverArmor()
[Test] public void ItemWithoutOver_CloakOverHidden()
[Test] public void GeneralStore_SellsClothCloakAndHood()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Placeholder PNGs arrive on the art branch (cloud); the PC imports them with the existing placeholder import settings.
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: the cloak slot and the cloth hood (New look Task 7)`.

### Task 8a: Appearance in the simulation

**Reviewers:** architecture, design

**Files:**
- Create: `Sim/Roster/Appearance.cs` (`public enum BodyType : byte { Male = 0, Female = 1 }`; `public struct Appearance : IComponentData { public BodyType Body; public ContentId Hair; public ContentId Beard; public ContentId Skin; }`, `Beard` default for none and always default on a female body), `SetAppearanceSystem.cs` (handles `SetAppearanceRequest { Entity Character; Appearance Value; }`: rejects an unknown option or a beard on a female body)
- Create: `ContentAssets/AppearanceAsset.cs` (lists of options, each with a `Key`: `Hairstyles`, `Beards`, `SkinTones` (a `Color` each); no "none" entry: no beard is the default `ContentId`; the looks are added in Task 8b), `Content/Appearance/appearance.asset` (4 hairstyles, 3 beards, 4 skin tones; keys like `hair_short`, never renamed), the blob part `AppearanceOptions` (the ids of each list, and `Appearance Roll(uint seed)`: a local `Random` from the seed picks body, hairstyle, skin, and for a male body a beard or none with equal chances) through `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs`, `ContentBlobBuilder.cs` (rejects an empty hairstyle or skin tone list and a duplicate key, naming the asset), `Authoring/ContentAssetConverter.cs` (a `case AppearanceAsset`), `ContentCatalog` reference
- Modify: `Sim/Roster/HireCharacterSystem.cs` (a hire calls `AppearanceOptions.Roll(math.hash(new uint2(persistentId, simSeed)))` (the 64-bit id folded as the guidelines fold ids) and passes the result to `CharacterFactory`, which only adds it: the factory is also used by the loader), `SetAppearanceSystem` handles several requests of a tick in `PersistentId` order and rejects a second one for the same character (guidelines 4.2), `Commands/ICharacterCommandSender.cs` + `CharacterCommandSender.cs` (`void SetAppearance(Entity character, Appearance appearance)`), `Save/Records/CharacterRecord.cs` (`Body`, `Hair`, `Beard`, `Skin`; missing → male body, the first hairstyle and skin tone, no beard, no warning; an unknown option → that default with a warning; a female body with a beard → none, with a warning), writer, loader, `DevTools/` (per character: body, hair, beard, skin pickers)
- Modify: `docs/design/characters-and-progression.md` ("Planned: appearance" as built), `docs/architecture/dots-guidelines.md` (4.3: `SetAppearanceSystem`'s place; the appearance roll's own seed beside the random rules)
- Test: `Tests/EditMode/Roster/AppearanceTests.cs` (new), save tests, DevTools tests, `Content/ContentBlobTests.cs`, `SystemOrderTests`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_RollsAppearance_Seeded_SameSeedSameLook()
[Test] public void Hire_LeavesSimRandomUntouched()            // the SimRandom state after a hire is the state before it
[Test] public void Hire_Female_NoBeard()
[Test] public void SetAppearance_UnknownOption_Rejected()
[Test] public void SetAppearance_FemaleWithBeard_Rejected()
[Test] public void Appearance_SavedAndLoaded()
[Test] public void OldSave_NoAppearance_LoadsFirstOptions()    // Review Focus 4, no warning
[Test] public void Build_DuplicateAppearanceKey_Throws()
[Test] public void Build_EmptyHairstylesOrSkinTones_Throws()
[Test] public void SetAppearance_TwoRequestsSameTick_SecondRejected()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: each character's appearance (New look Task 8a)`.

### Task 8b: Bodies, hair and beards on screen

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `ContentAssets/AppearanceAsset.cs` (`MaleBody` and `FemaleBody` `BodyLook`s on one shared rig: equal frame counts per clip, checked by the content tests; each hairstyle and beard a `GearClips`, drawn once), `GearLook` unchanged (gear is drawn once and fits both bodies, Yura 2026-12-08), `ClassAsset.cs` (the class look is used only by units without an appearance; characters draw the appearance's body)
- Modify: `Presentation/Units/UnitLayer.cs` (append `Hair`, `Beard`), `UnitLooks.cs` (a character's body look by `Appearance.Body`; incomplete → fallback, as today), `UnitLayers.cs` (hair and beard layers; hair hidden while the helmet slot holds an item with a look; beard drawn always), `UnitViewFactory.cs` (skin tone as the body layer's tint), `UnitViews.cs` (reads `Appearance` like `EquipmentSlot`: on a new view or a chunk change), `Bodies.cs` (a dead character's body is drawn with its appearance too), `PresentationConfig.asset` `LayerOrder` (bottom first: `Cloak`, `Body`, `Boots`, `Armor`, `Gloves`, `CloakOver`, `Beard`, `Hair`, `Helmet`, `OffHand`, `MainHand`)
- Placeholder art until Task 10: both bodies use today's warrior sheet; one placeholder hairstyle and beard sheet from the cloud generator
- Modify: `docs/architecture/presentation.md` (appearance layers), `docs/design/interface-and-graphics.md` (body, hair and beard as built)
- Test: `UnitLayersTests.cs`, `UnitLooksTests.cs`, `UnitViewsTests.cs`, `LooksTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Female_DrawsFemaleBody_SameGearSprites()
[Test] public void Helmet_HidesHair_BeardStays()
[Test] public void SkinTone_TintsBodyLayerOnly()
[Test] public void AppearanceChange_ShowsNextFrame()
[Test] public void GearWithoutBodyClips_Hidden_WarnsOnce()      // Review Focus 5: gear whose frame counts don't fit the body
[Test] public void HairWithoutBodyClips_Hidden_WarnsOnce()      // Review Focus 5
[Test] public void Bodies_ShareRig_SameFrameCounts()            // LooksTests: the female body's clips match the male body's frame counts
[Test] public void Enemy_NoAppearance_ClassicLook()
[Test] public void UnchangedAppearance_NotReapplied()           // AppliedCount
[Test] public void Body_DrawsAppearance()                       // a dead female character lies with her body, hair and skin tone
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite; the 250-view performance test.**
- [ ] **Step 5: Commit** `feat: bodies, hair and beards drawn per character (New look Task 8b)`.

### Task 9: The art sample (cloud; Yura's art gate, no commit)

**Reviewers:** none (no diff): Yura reviews the sample; his go opens Task 10.

A cloud session (skills: `superpowers:brainstorming` only if Yura reopens a choice; `sprite-editor` guidance for frame layout) writes the generator in `/mnt/project-files/art/units/` (`rig.py`: one humanoid skeleton with joint positions per frame, shared by both bodies; `body.py`, `hair.py`, `gear.py`: each layer drawn on the rig, so every layer matches the body's frames; `units_art.py <outdir>` writes every sheet plus `manifest.json` with each frame's rect and pivot; seeded and reproducible). Frames (generator input; the counts and `AttackHitFrame` end up on the looks, Yura may change them after the sample): starting with idle 4, walk 6, attack 5 with `AttackHitFrame` 2 (counted from 0), die 4, facing right, pivot at the feet, 128 pixels per unit, about 1.5 times the footprint of the warrior's `BodyRadius`.

- [ ] **Step 1:** Draw the sample: both bare bodies, one hairstyle on each, one beard, the cloth armor and the cloth cloak, idle and walk; a mock scene of four characters on the field art (`field_scene.py` style).
- [ ] **Step 2:** Post the previews in the thread (scaled 4× and at game size) and wait for Yura's notes; repeat until he says the style is right. Record his notes in `art-style` project memory.
- [ ] **Step 3:** No repo commit: the sample lives in the project files; the generator is the deliverable of Task 10.

### Task 10: The humanoid set

**Reviewers:** architecture, design, performance

- [ ] **Step 1 (cloud):** Generate the full set: both bodies' four clips on the shared rig, 4 hairstyles, 3 beards (male), and the gear of every shipped drawn item, each drawn once for both bodies (`rusty_sword`, `iron_sword`, `long_sword` with their off-hand clips, `great_axe`, `wooden_shield`, `leather_cap`, `iron_helmet`, `cloth_hood`, `cloth_armor`, `cloth_gloves`, `cloth_boots`, `cloth_cloak` with its `Over` clips). Items of one kind may share a sheet and differ by tint only where they look alike today (the swords); the rest get their own sheets. Push the PNGs and `manifest.json` to the art branch.
- [ ] **Step 2 (PC):** Merge the art branch; a throwaway batchmode script (editor closed, deleted after; skills `sprite-editor`, `manage-sprite-atlas`) imports `Art/Units/` (slices by the manifest, 128 PPU, point filter as the placeholders), fills `appearance.asset`, every item's `GearLook` and the class fallback, adds the sheets to `UnitsAtlas`, and removes the replaced placeholder sheets that nothing references any more.
- [ ] **Step 3:** Tests: `LooksTests` (every humanoid sheet ~1.5× the footprint, 128 PPU, every look complete, both bodies on equal frame counts, `UnitSheets_InTheAtlas`), the whole EditMode suite, PlayMode smoke and the rendered tests through the script (more layers per character: record the numbers in `measurements.md`).
- [ ] **Step 4: Commit** `art: the humanoid set in the new style (New look Task 10)`, then the M2 PR.

---

## M3 — the enemies redrawn

### Task 11: Rat, rat king and wolf

**Reviewers:** architecture, design, performance

- [ ] **Step 1 (cloud):** Generate a single rat (not a swarm), the rat king (a big rat, clearly a boss, about twice a rat as today) and the wolf (about 1.3 times a rat's width as today), four clips each, side-on facing right (Yura, 2026-12-09: beasts are drawn side-on); post a preview and wait for Yura's notes.
- [ ] **Step 2 (PC):** Import as in Task 10, fill the enemy looks, remove the old sheets.
- [ ] **Step 3:** `LooksTests` sizes (rat king about twice a rat), EditMode suite. **Commit** `art: rats and the wolf redrawn (New look Task 11)`.

### Task 12: The bandit redrawn

**Reviewers:** architecture, design, performance

**[builder]** The bandit has one fixed look drawn from the brigand references: the male body (skin tone baked in) with its own hood, beard, outfit and club flattened into its sheet, cut on the humanoid frame and drawn like the humanoid set (facing right, mirrored to the left). No hair or beard layers are drawn over it and no simulation or presentation code changes. **Yura, 2026-12-09:** one fixed bandit look from the brigand references instead of a hairstyle and beard per bandit.

**Files:**
- Create: `Art/Units/bandit.png.meta`, `bandit.manifest.json.meta` (the sheet and its manifest come from the art branch)
- Modify: `Content/Enemies/bandit.asset` (its `Look`)
- Delete: `Art/Placeholders/Units/bandit.png` (+ `.meta`)
- Test: `Content/LooksTests.cs` (the bandit among the redrawn enemies, as wide as the warrior, cut just above a helmet's top; only the fallback's placeholder sheet stays)

- [ ] **Step 1 (cloud):** Generate the bandit sheet (male body, its own hood, beard, outfit and club); preview; Yura's notes (approved as bandit-v2).
- [ ] **Step 2 (PC):** Tests first, then a throwaway batchmode import as in Task 11 (sliced by `bandit.manifest.json`), fill the bandit's look, remove its placeholder sheet.
- [ ] **Step 3:** EditMode suite. **Commit** `art: the bandit redrawn (New look Task 12)`.

### Task 13: Measured with the new art

**Reviewers:** performance, design

- [ ] **Step 1:** The rendered performance tests on the big field and the wall-dense field through `tools/run-editmode-tests.ps1` (editor closed), the 16:9 runs included; record them in `docs/architecture/measurements.md`; a ceiling that fails goes to Yura with the numbers before anything is tuned. Add a rendered humanoid crowd case: the wall-dense field with geared characters (each drawing body, gear, hair and beard) and bandits (one sheet each) on screen instead of rats, both screen sizes; record its tick-frame average and p99, draw calls and SetPass calls next to the rat run's, and give it ceilings per guidelines §6 (`FrameCeilingMs` on the tick frames' average, a p99 ceiling about 1.5 times the measured tick-frame p99, rounded up). Re-check the units atlas's page count (`measurements.md`, "Units atlas pages") after the enemies are redrawn.
- [ ] **Step 2:** Design docs: the "The new character look" section merges into the current "Character graphics" rules once the enemies are redrawn; README state paragraph; roadmap.
- [ ] **Step 3: Commit** `docs: the new look measured and documented (New look Task 13)`, then the M3 PR, then the whole-`main` review by every role (`superpowers:dispatching-parallel-agents`).
