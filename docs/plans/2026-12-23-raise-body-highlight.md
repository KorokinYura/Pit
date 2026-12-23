# The body a press would raise: plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`.

**Status:** done and merged (PR #86, 2026-12-23). Yura saw Task 1's pictures and changed it the same day: a yellow outline instead of the light (Task 2), and the skill or the scroll is pressed first, the body picked after it (Task 3). Where they differ, Tasks 2 and 3 replace what Task 1 and the Decisions say. The same choice of a target for skills on one enemy and for the heal is a plan of its own (`2026-12-23-target-aiming.md`).

**Goal:** before the player presses the key of a resurrection or its scroll, the game shows whom the press raises, and two bodies side by side can be told apart by the cursor.

**Spec:** `docs/design/interface-and-graphics.md`, Controls (a skill on a dead member's body). Yura, 2026-12-23: a body lights up under the cursor, picked by its lying figure, with its name over it, only while the selected character can raise it; its own small PR after Plan 06 M7. The rules of raising don't change.

**Architecture:** `Bodies.TryPick` stays the one pick, for the press (`Aiming.AimAtUnit`) and for the light. It tests the drawn figure's own mesh instead of the art frame. A new `RaiseHighlight` in the presentation loop lights the picked body and names it when a press would raise it.

## Global constraints

- Presentation and input only: nothing in `Pit.Sim` changes, and nothing new writes a component or sends a request.
- With no body drawn a frame costs one comparison; with bodies one whose lit body did not change allocates nothing once a figure has been read; a change of it writes the name (a string, a text mesh). No physics query.
- Colors, shares and distances are fields of `PresentationConfig`, each with a tooltip.
- English only; analyzer warnings PIT0001 to PIT0004: none.

## Decisions

- **The figure** is the triangles of the body layer's drawn sprite (`Sprite.vertices`, `Sprite.triangles`): the units' sheets are imported with `SpriteMeshType.Tight`, whose mesh is cut from the pixels' alpha, and the texture needn't be readable. Both properties return copies, so a figure is read once per sprite and kept. Gear, hair and beard don't count, as today.
- **The look** is a steady mix toward a warm light color with `SpriteFlash.shader`, in one material of its own: gear layers would each get an outline of their own, and an outline needs room the tight mesh doesn't have. A hit's flash wins while it plays.
- **Who lights it:** the selected character takes orders (`CharacterOrders.TakesOrders`) and its skill bar holds a slot that raises (`SkillTarget.FallenAlly`): a skill, or an item it still carries. The bar, not the inventory: only a slot's key names a body, on whatever page it is. The user's gear must meet the skill's requirements (the simulation's `SkillRequirements`): waiting doesn't cure a wrong weapon and the key refuses, and with a scroll beside it the scroll's reach alone decides. Cooldown and mana don't matter.
- **In reach** is the simulation's own `CombatRules.ReachOf(...).IsInRange` with the user's `FinalStats`, from the user's `LocalTransform` and `BodyRadius` to the body's `LocalTransform`, a point: what `RaiseTargets.PickByHand` reads for the key, so not the drawn feet, which trail it while the user walks. With a skill and a scroll on the bar the longer reach decides, so between the two reaches the scroll's key still raises the nearest one: said in the design doc.
- **The name** is a label of the loot names' kind (plate and pixel text), in the plain light color of common items' names. It has an order of its own, over the loot's names and under the damage numbers, takes no part in their stacking, and stands over the die clip's last frame from the start, so it doesn't slide while the body falls.

## Review focus

- Two bodies whose frames overlap but whose figures don't: the one under the cursor, not the front one.
- A body mirrored to the left, and one still falling: the figure as it is drawn.
- The body is taken away, the watched group changes or the view goes back to its pool while lit: no view keeps the light.
- The last scroll is used while the cursor stays on a body: the light and the name go.
- A body hit by a flash (it just fell) while lit: the flash plays, then the light comes back.

---

### Task 1: The figure, the light and the name

**Files:**
- Create `Assets/_Pit/Scripts/Presentation/Units/SpriteFigures.cs`: `public bool Contains(Sprite sprite, Vector2 point)` (the sprite's own space, its pivot at zero), a figure cached per sprite.
- Create `Assets/_Pit/Scripts/Presentation/Units/RaiseHighlight.cs`: `public void Sync()`, `public Entity Shown { get; }` (the member, `Entity.Null` for none), `Dispose()` for its material and label.
- Create `Assets/_Pit/Scripts/Presentation/Input/RaiseReach.cs`: `public bool WouldRaise(Entity user, Entity member)`: orders, bar, requirements and reach as decided above. Reads only.
- Modify `Bodies.cs` (`TryPick` asks the bounds first, then `SpriteFigures`; returns at once with no view drawn), `UnitViews.cs` and `WorldPointer.cs` (their comments; the body's view for the light), `PresentationLoop.cs` (after `_aiming.Sync()`, so after `HitReactions` and the selection), `PresentationInstaller.cs`, `PresentationConfig.cs` and its asset.
- Rename `LootLabelFactory` to `FieldLabelFactory` and `LootLabelView` to `FieldLabelView` (with their `.meta` files, by `git mv`): two users now. No other change to the loot names.
- Docs: `docs/design/interface-and-graphics.md` (Controls: the frame's rectangle becomes the figure; the light and the name), `docs/architecture/presentation-units-and-world.md`, `docs/architecture/presentation-input-and-settings.md`.

**Config fields:** `RaiseHighlightColor` (1, 0.93, 0.7), `RaiseHighlightShare` 0.35, `RaiseNameOffset` (screen tiles above the figure's top) 0.35 (0.1 at first: the front body's name hid the body behind it), `RaiseNameOrder` 4 (its text 5), with `NumberOrder` raised from 4 to 6.

- [ ] **Step 1: failing tests**
  - `SpriteFiguresTests`: a point in the figure, one in the frame's empty corner, one outside; the last frame of the shipped `body_male` and `body_female` die clips holds a point in its lying part and not one at a standing head's height; a second question of a sprite allocates nothing.
  - `BodiesTests`: `TryPick_TwoBodiesSideBySide_TheOneUnderTheCursor`, `TryPick_FiguresOverlap_TheFrontOne`, `TryPick_AboveTheLyingFigure_Nobody`, `TryPick_FacingLeft_TheMirroredFigure`, `TryPick_NoBodies_NoAllocation`.
  - `RaiseHighlightTests`: lit and named with the skill on the bar, with a carried scroll; the shown member is `Aiming.AimAtUnit`'s for the same cursor; not lit on autobattle, over the UI, out of reach, without a slot that raises, with the last scroll gone, for a body that gets up; lit during the cooldown and without mana; the view's own material back when the cursor leaves and when the body goes; a flash wins and the light returns; with the wrong weapon not lit, and with a scroll beside it only in the scroll's reach; between the two reaches lit, and the scroll's key raises the nearest; at the edge of each reach lit exactly when a real press raises that very member; the name keeps its place during the fall and is ordered between the loot's names and the numbers; a frame whose lit body did not change allocates nothing, nor does one with the cursor on no body.
  - `ReadOnlyPresentationTests`: the highlight joins the reads that must not change the simulation.
- [ ] **Step 2:** run them red (when the PC is free; before that say so in the report).
- [ ] **Step 3:** implement, then the tests above, `UnitViewsTests`, `HitReactionsTests`, `WorldPointerTests`, `AimingTests`, `LootLabelsTests` and `ReadOnlyPresentationTests` green, no analyzer warnings, `tools/format.ps1`. When compiling is possible, count the triangles of the lying figures once: in a throwaway EditMode test (not committed) load the shipped `body_male` and `body_female` looks as `SpriteFiguresTests` does and print `sprite.triangles.Length / 3` of each die frame with `TestContext.WriteLine`; the largest number goes into the report, since the pick walks that many for a body whose bounds hold the cursor.
- [ ] **Step 4:** a stop of the screenshot tour: two bodies side by side, the cursor on the one behind and then on the front one, the light and name shown; then the one behind at the default zoom with Alt's names on and an item beside it.
- [ ] **Step 5:** docs, then one commit.

Reviewers: architecture, ui, performance; design for the doc.

---

## Yura's change (2026-12-23)

**[Yura]** A yellow outline, not a glow of the body itself. First the skill or the scroll is pressed, and only then does the body under the cursor light up. The same key pressed again uses the skill at once. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*

Decisions **[builder]**:

- **The outline** is copies of the view's visible layers in one flat color, moved one art pixel each way (rounded up to whole screen pixels: at the default zoom an art pixel is 0.7 of one, and the line dropped out; at the closest it is 1.4, and one screen pixel was thinner than the art's own), under all the layers of the view. Copies, not a shader over the figure: the tight mesh has no room for an outline, and copies of all layers together give the gear and the body one common outline. The figure keeps its own colors, and a hit's flash and the outline don't touch each other.
- **One aiming, two kinds.** A skill on a place is aimed as before. A skill on a unit goes through the same `Aiming`: one at a time, the slot's frame, the right click, `Esc` and every ending are the same.
- **Only the pressed slot counts**: its reach, not the longest on the bar. `RaiseReach`'s walk over the bar goes.
- **A named target is binding.** A use by hand waits for the swing to end. If the named member can't be raised or reached by then, the use is refused with a reason (one for too far, one for getting up or gone) and spends no mana, cooldown or item; no other body is taken in its place. A use that names nobody takes the nearest, as before. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*
- **A click that names nobody in reach** (the ground, another unit, a body out of range) sends nothing, says why, and the aiming goes on, as on a red place.
- **The same slot again** names the body under the cursor if this slot can reach it, and is used at once. On a body it can't raise it refuses as a click there does. Over the ground, anybody standing and the UI it names nobody and the nearest is raised, so a second click on the slot works too. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*
- **With no body of the group lying here** the press doesn't aim: it is sent, and the simulation says that there is nobody to raise. When the last body gets up or is gone meanwhile, the aiming ends and the line above the bar says so.

### Task 2: The yellow outline

**Files:**
- Create `Assets/_Pit/Scripts/Presentation/Units/UnitOutline.cs`: `public void Show(UnitView view)` (called every frame while shown, after the views' sync), `public void Hide()`, `Dispose()`. It outlines one view at a time and reuses its renderers. It knows nothing of bodies: a lying body, a layered character and an enemy's single sheet all work.
- Modify `RaiseHighlight.cs`: the outline replaces the material, `TakeLight` and the flash rule. The name and the pick stay.
- Modify `PresentationConfig.cs` and its asset: `RaiseHighlightColor` and `RaiseHighlightShare` become `TargetOutlineColor` (255, 214, 64) and `TargetOutlineWidth` (art pixels, 1), with tooltips; `PresentationInstaller.cs`. `FlashMaterials.cs`: its two property names stay public, the outline's material sets them too.
- Docs: `docs/design/interface-and-graphics.md`, `docs/architecture/presentation-units-and-world.md`, and every other mention of the light.

**Requirements:** the copies follow the frame, the mirroring, the hidden layers, the alpha and the recoil of the layers they copy; they sort inside the view's own sorting group under the body, so a prop in front covers them too; they are gone before the view goes to its pool or is destroyed; a frame in which nothing changed writes nothing and allocates nothing. Four directions; eight only if the picture shows broken corners.

- [ ] **Step 1: failing tests**, `UnitOutlineTests`: one copy per direction and visible layer, one art pixel out, rounded up to whole screen pixels, at zooms 3, 6 and 12; one flat color whatever the layer's tint; under every layer; the next frame's sprite and a mirrored view followed; a gear layer shown or hidden meanwhile; a view with only a body layer; another view shown takes the copies over; `Hide` leaves the view as it was; the view destroyed while outlined; an unchanged frame allocates nothing. `RaiseHighlightTests` changes to the outline: the body keeps its own material, also during a flash.
- [ ] **Step 2:** implement; green when Unity is free; `tools/format.ps1`; no analyzer warnings.
- [ ] **Step 3:** docs, then one commit.

Reviewers: architecture, ui, performance.

### Task 3: The skill first, then the body

**Files:**
- Modify `Presentation/Input/Aiming.cs`: `IsAimed(slot)` is true also for a slot, a skill's or an item's, that raises; what is aimed is a place or a unit; the strike on a unit sends `AimKind.Unit`, or `AimKind.None` for the second press with nobody named. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*
- Create `Presentation/Input/AimedUnitReader.cs`, the twin of `AimedPlaceReader`: whom the aimed slot names at a screen point, and why nobody (nothing there, out of range). It takes over what is left of `RaiseReach.cs`, which goes: the reach of the aimed slot by `CombatRules.ReachOf` from the simulated positions.
- Modify `AimedStrike.cs` (a click and the second press on a unit, the reasons through `Rejections`), `AimedPlaceReader.cs` (for a unit only the ring of the reach, no area; the drawing with it), `UI/BottomBar/BottomBarController.cs` (`UseSlot`; the aiming ends also when the item is gone), `PlayerOrders.cs` only where its comments need it. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*
- Rename `RaiseHighlight` to `AimedUnitHighlight` (`git mv`, with its tests): it shows whom `AimedUnitReader` names while a unit is aimed, and nothing without aiming.
- Modify `Pit.Sim`: `RaiseTargets.PickByHand` and `ManualOrders.TryHandUse`: a named member is binding; a refusal reason of its own beside `HandUseRefusal.NobodyToRaise`. `SkillAim`'s summary.
- Modify the screenshot tour's stop: the slot is pressed first.
- Docs: `docs/design/interface-and-graphics.md` (Controls: Aimed by hand; a skill on a dead member's body; the rule of the longer reach goes), `characters-and-progression.md`, `character-graphics.md`, `docs/architecture/presentation-input-and-settings.md`, `presentation-units-and-world.md`, the row in `docs/plans/roadmap.md`. Yura's decisions as **[Yura, 2026-12-23]**, ours as **[builder]**.

- [ ] **Step 1: failing tests**
  - Simulation: a named member that got up, was raised by another use or left the range during the swing: refused with the reason, no mana, cooldown or item spent, and the nearer body beside it not raised; a named member in range raised although another is nearer; nobody named: the nearest, as before.
  - Aiming and bar: the first press of the skill and of the scroll starts the aiming and sends nothing; a left click on a body in reach raises that one and ends the aiming; a click on the ground, on a living unit and on a body out of range sends nothing, gives no walk, attack or selection, says why and keeps the aiming; the right click and `Esc` call it off; the second press takes the body under the cursor, refuses on one it can't raise, and else names nobody, also over the UI; the last body gone ends the aiming; with no body lying here the first press is sent; the last scroll used up elsewhere ends the aiming; a place skill pressed meanwhile takes the aiming over, and back; Fireball and Cleave as before. *(The second press and the nearest body: replaced by Task 4 of `2026-12-23-target-aiming.md`.)*
  - Highlight: nothing before the press; the outline and the name on the body this slot reaches; with the skill and the scroll on the bar a body between the reaches is outlined for the skill and not for the scroll; gone when the aiming ends.
  - The outlined member is the one a real click raises, at both edges of each reach.
  - `ReadOnlyPresentationTests`: the reader joins.
- [ ] **Step 2:** implement; the affected EditMode tests green, no analyzer warnings, `tools/format.ps1`.
- [ ] **Step 3:** the tour's pictures: aiming on, the outline and the name on one of two bodies, behind and in front; the default zoom.
- [ ] **Step 4:** docs, then one commit.

Reviewers: architecture, ui, design.
