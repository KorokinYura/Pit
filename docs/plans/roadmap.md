# Roadmap

Which plan builds what, in order. The rules themselves are in `docs/design/`; this file only says where they get built. It replaces the "Roadmap" sections at the end of Plans 01 and 02 (kept there as history); the list of later plans is unchanged, apart from the playable slice inserted before them.

Process (see `CLAUDE.md`): plans are executed in milestones of 3–6 tasks, one PR each; every task by a fresh implementer agent and reviewed by a separate fresh reviewer agent; once per plan an independent review of the whole codebase on `main`. Each step uses the superpowers and Unity skills that fit it, with Pit's overrides of their defaults (see the Skills section of `CLAUDE.md`).

| Plan | State |
|---|---|
| 01 — Unity DOTS foundation and core simulation | done (plan PRs #3, #4; code PR #5) |
| 02 — items and economy | done (plan PR #6; code PR #7) |
| 03 — playable slice | in progress: `2026-12-03-03-playable-slice.md`; M1 (PR #10) and M2 (PR #11) merged (drawing, input, selection, debug panel, Rejoin), M3 (Tasks 9–11: stress test, balance report) in progress |
| 04 — presentation | after the slice |
| 05 — UI and hub | after presentation |
| Class and skill content | after the first playable hub, order with 05 open |
| Second layer | later |

Process and docs plans (not numbered gameplay plans): `2026-12-06-skills-in-process.md` (done, PR #13) and `2026-12-06-docs-review-fixes.md` (done, PR #14).

## Plan 03 — playable slice

One combat location drawn with placeholders, the camera on the selected character, click and arrow-key orders, autobattle, HP bars, visible loot, a debug panel in its own assembly (gold, experience, inventories, hire, send, recall), a stress test with many units against a tick time ceiling, and a headless balance report (gold and experience per hour by location and gear). It builds a first, final part of the presentation plan (the map drawn from content, pooled placeholder views with interpolation, the follow camera, world input), so Plan 04 extends that code instead of starting over.

## Plan 04 — presentation

- Hit timing, built with or right before the attack animations: damage lands at the swing's or cast's impact; attack speed shortens the basic attack's swing and cooldown and physical skills' casts, the new cast speed stat shortens magic skills' casts; the skill's `DamageKind` becomes `Kind` (`SkillKind`), content assets rewritten (design: combat). **[Yura, 2026-12-05]**
- Tilemap → location asset import: maps painted with an isometric Tilemap, baked into the nav grid (one source of truth).
- Layered sprite views (4 directions, 2 drawn and 2 mirrored), animations (idle, walk, attack, die), the six main equipment slots drawn from each character's equipment (`ItemAsset` gets its layered sprites).
- Group panel (HP bars, "in combat" icon, click to watch).
- Critical hits as bigger damage numbers: needs a hit event carrying an `IsCritical` flag from skill execution (today `DamageRequest` has none).
- First-version content left for the view: sprites for the shipped classes, enemies and items. (Two combat locations of different difficulty and a strong enemy with a debuff, `rat_king` with `poison_bite`, already ship; the second class comes with the class and skill content plan.)

## Plan 05 — UI and hub

- Window architecture (from Cradle) with VContainer; the hub as an isometric location with clickable buildings.
- Stash (sorting and search, it is unlimited), shop (grouped by rank, selling and dismantling only from the stash, the buyback list), quest board (live progress per objective, claiming), tavern with the simple character editor and the first-hire tutorial, crafting window (uses `ItemCraftedEvent`), skill learning window, per-character heal threshold.
- Skill bar with right-click looping, manual one-shot use of slots, item icons dimmed while none are left, the autobattle toggle.
- Drag & drop inventory and right-click equip, lock icons, the quick unload button, dropping a scroll on an item to enhance it.
- Idea (Yura, 2026-12-05): a groups window: the existing groups as tiles at the top with a "+" that opens a detailed create-group window; the characters without a group as a grid below; double-clicking a group opens its settings (likely the same window).
- Uses the command senders (`ISimCommandSender`, `IItemCommandSender`, `IShopCommandSender`, `ICraftCommandSender`, `ICharacterCommandSender`, `IQuestCommandSender`) and `ISaveService`.
- Saving: autosave when the player returns to the hub view and on pause; the UI tells the player about a broken or partly loaded save (the rename to `.broken` and the `.bak` backup are built, in `Save/`).

## Class and skill content

- The second class of the first version, with a learnable skill from the same book as the warrior's, so the shared-book rule shows in real content. Every new enemy gets its own loot table.
- Skill upgrades (passives that change one active skill): multi-hit and area attacks first.
- Damage types, enemy vulnerabilities and resistances, monster tiers (design: combat).
- Mana, mana and HP regeneration, toggle skills, exclusive buffs (design: skills).
- Bows: a weapon that overrides the basic attack (design: combat).

## Later

- Accuracy and dodge.
- Ideas from Yura (2026-12-05), order not set:
  - Enemy spawning: a random spot around the spawn point, packs of several enemies on one point, patrols near the point (design: world).
  - Enemy temperament: aggressive, passive, social, and a leash range (design: combat).
  - Group target modes for autobattle: focus, defend, spread (design: combat).
  - Life steal, one stat (design: combat).
  - Gold only from humanoid enemies; beasts drop trophies that only sell to the shop. Yura's numbers for the content: trophies get `MaxStack` 999 in their content asset and are cheap (design: economy).
- Second layer: item sets, gem sockets, recipe unlocks, special items with their own upgrades, new equipment slots, other ways to raise the active character limit (design: items).
