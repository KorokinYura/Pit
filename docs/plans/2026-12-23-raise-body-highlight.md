# The body a press would raise: plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`.

**Status:** agreed with Yura (2026-12-23), built the same day on `raise-body-highlight`; the PR waits for Yura.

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
