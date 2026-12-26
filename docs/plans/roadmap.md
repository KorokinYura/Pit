# Roadmap

What is being built now and what comes next. The rules are in `docs/design/`, how the work runs in `docs/process.md`, put-off work in GitHub Issues (label `tech-debt`).

- Everything up to M1 of Plan 07 is built and merged. The finished plans and the documents before they were cut are in git: `git show 061554ec:docs/plans/<file>`.
- The last whole-`main` review looked at `main` at c74d6e94 (2026-12-24, after Plan 06). The next one comes after Plan 07 and starts from there.

## The order (Yura, 2026-12-19 and 2026-12-20)

- Content comes before any full balance pass: enough for several hours of dense play, 5 to 10 playable classes, several locations of different difficulty, a main quest chain that leads the player through the game, and many new weapons and armor with their crafting or other sources. **[Yura]**
- It is built by layers, mechanics before the classes that use them, as four plans: 06 to 09. **[Yura]**
- Plans 08 and 09 are only outlines here. Before a plan is written, and again before each of its milestones is detailed, Yura is asked about its details, since much may change. **[Yura]**
- Level gates and the experience curve are not tuned in these plans; they are balanced much later. **[Yura]**

| Plan | State |
|---|---|
| 06 — combat mechanics | done |
| 07 — classes | in progress: [the plan](2026-12-24-07-classes.md). M1 (ranged) done; next M2 (magic), then M3 (support) and M4 (melee), each detailed with Yura before it starts |
| 08 — items and crafting | after 07, not written yet |
| 09 — the start of the game and the world | after 08, not written yet |
| Balance pass | after the content; notes for it: [balance-report.md](../architecture/balance-report.md) |

Plan 07 also shows the shared skill book rule (one book teaches skills of several classes): the Rare spellbook teaches the warrior's Crushing blow (Whirlwind) and the mage's Ice spikes.

## Plan 08 — items and crafting (outline)

1. Gear by type and rank: weapons of every class's types and robe, light and heavy armor across the ranks, with their looks.
2. Recipe unlocks: the forge's basic recipes; the others bought from the trader, given by quests or dropped.
3. Sources by theme: ore, coal and the other resources dropped by the enemies they fit; the current dead ends closed (coal and iron ore, `treated_leather`, `great_axe`).

To decide there:

- A small resistance does nothing to the shipped poison (its few hits round back up; design: combat, Resistance), which matters once gear gives the stat.
- `Resistance` (how long) and `DebuffResist` (the chance) have near names: one stat or two, once gear gives them.

## Plan 09 — the start of the game and the world (outline)

1. The start: a new game in the allied camp with a palisade in the starting location, the camp NPC's monologue and the first main quest, the hub closed until the tutorial opens it.
2. The main chain: level-gated main quests with valuable rewards, opening locations as their rewards. To ask: whose level a gate checks, which tutorial quests belong to the main chain, how side quests are taken (the board, or something in the location).
3. New locations, one or two per milestone: each with its own look, enemies with their own loot tables, drops by theme and side quests (one-time and repeatable).
4. A check that the content holds several hours of play.

## After that

Everything else that is decided is marked **Planned** in `docs/design/`. The order isn't set. What depends on what:

- Freezing a location without a group is also a performance gain, so it may come earlier, once locations grow.
- Settlements need the friendly NPCs; generated dungeons need the boss locations' instances and the world map's send window.
- Weather and night are presentation only, so they can come at any time.
- Accuracy and dodge go well with block, parry and counter.

## Smaller work

Put-off work, bugs and Yura's wishes are [GitHub issues](https://github.com/KorokinYura/Pit/issues); `low-priority` marks what isn't urgent. The old tech debt list: `git show 540a2006:docs/plans/roadmap.md`.
