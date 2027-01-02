# Roadmap

What is being built now and what comes next. The rules are in `docs/design/`, how the work runs in `docs/process.md`, put-off work in GitHub Issues (label `tech-debt`).

- Everything up to M4 of Plan 07 and M3 of Plan 08 is built and merged, the first part of its M4 is in PR #184. The finished plans and the documents before they were cut are in git: `git show 061554ec:docs/plans/<file>`.
- The last whole-`main` review looked at `main` at c74d6e94 (2026-12-24, after Plan 06). The next one starts from there and is due now.

## The order (Yura, 2026-12-19 and 2026-12-20)

- Content comes before any full balance pass: enough for several hours of dense play, 5 to 10 playable classes, several locations of different difficulty, a main quest chain that leads the player through the game, and many new weapons and armor with their crafting or other sources. **[Yura]**
- It is built by layers, mechanics before the classes that use them, in Plans 06 and 07. The demo after them is built as playable pieces, a location or two at a time. **[Yura]**
- Plans are outlines. Before a plan is written, and again before each of its milestones is detailed, Yura is asked about its details, since much may change. **[Yura]**
- Level gates and the experience curve are not tuned in these plans; they are balanced at the demo's end. **[Yura]**

| Plan | State |
|---|---|
| 06 — combat mechanics | done |
| 07 — classes | in progress: [the plan](2026-12-24-07-classes.md). M1 (ranged), M2 (the mage), M3 (the Cleric) and M4 (the Guardian) done; next is the warrior by weapon, detailed with Yura before it starts; the shaman and the Runekeeper after the demo |
| 08 — the demo | in progress: [the plan](2026-12-26-08-demo.md). It takes in the old outlines of items and crafting and of the start and the world. M1 (the rules of enemies), M2 (the start), M3 (the village, crafting, the fields, the weapons of rank 0) and the first part of M4 (the old forest and the pack leader's den, PR #184) are done; next is its second part, [the armor of rank 0](2027-01-01-08-m4-rank0-armor.md) (PR #190); the order of the two plans is in its table |
| 09 — characters redrawn | done; its plan is in git at 921650ea |
| 10 — damage and base stats | done; its plan is in git at 7a8d887e |
| 11 — the wiki | done; its plan is in git at b00d75b1 |
| Balance pass | at the demo's end (Plan 08 M8); notes for it: [balance-report.md](../architecture/balance-report.md) |

Plan 07 also shows the shared skill book rule (one book teaches skills of several classes): the Rare spellbook teaches the warrior's Crushing blow (Whirlwind) and the mage's Ice spikes.

To decide when gear gives the stats (Plan 08):

- A small resistance does nothing to the shipped poison (its few hits round back up; design: combat, Resistance).
- `Resistance` (how long) and `DebuffResist` (the chance) have near names: one stat or two.

## After that

Everything else that is decided is marked **Planned** in `docs/design/`. The order isn't set. What depends on what:

- Settlements need the demo's NPCs; generated dungeons need its boss locations' instances.
- Weather and night are presentation only, so they can come at any time.
- Accuracy and dodge go well with block, parry and counter.

## Smaller work

Put-off work, bugs and Yura's wishes are [GitHub issues](https://github.com/KorokinYura/Pit/issues); `low-priority` marks what isn't urgent. The old tech debt list: `git show 540a2006:docs/plans/roadmap.md`.
