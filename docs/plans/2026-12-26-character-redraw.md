# Plan 09 — characters redrawn: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** M1 and M2 are done, M3 is an outline.

**Goal:** Every person and beast in the game has the approved look, and a character stands, walks and strikes by the weapon it holds.

**Architecture:** A unit is a small 3D model built from distance fields, posed by a table of motions, lit and cut to the art's pixel grid by a seeded script. The script draws each layer (body, hair, armor, weapon and so on) against the same model, so the layers fit together in every frame. In the game the held weapons choose the set of clips, and the skill chooses the motion.

**Tech Stack:** Python 3.12, numpy, Pillow (`art/requirements.txt`); in the game as in [Plan 07](2026-12-24-07-classes.md).

**Spec:** `docs/design/weapon-motions.md`, with character-graphics.md (layers, clips, hit frames). The approved samples and their scripts: the project files' `art/units/volume-sample-v4/`.

**Order:** before Plan 08 (Yura, 2026-12-26). Plan 08 then draws its own items and enemies with this generator.

| # | Milestone | What Yura sees | Where |
|---|---|---|---|
| M1 | The people's art | done | |
| M2 | In the game | done | |
| M3 | Enemies | the rats, the wolf and the bandits in the same look | cloud, then Yura's PC |

## Global Constraints

- `CLAUDE.md`, `docs/process.md` and `docs/architecture/art-pipeline.md` hold.
- Content keys, item names and sheet names of shipped items never change.
- Every frame of a layer has the same pose as the body's frame of that name; a layer never decides a pose.
- Sheets are stored at one pixel for each art pixel, 64 pixels per unit. **[Yura]**
- Frames are trimmed and frames that repeat are stored once; the manifest holds each frame's rectangle and pivot.
- The speed ceilings stay (`docs/process.md`, "Test runs"), measured with 50 geared characters on the screen.

## Review Focus

1. An enemy killed in any pose falls without a jump.
2. The bandits on the people's sets: no hand, blade or strap shows through or floats, in every frame.

---

## M3 — enemies (outline)

1. The bandit and the bandit archer, on the people's sets.
2. The rat, the rat king, the wolf.
3. In the game; the old scripts removed, with what only they draw in `gear.py`, `hair.py`, `bows.py` and `rig.py`.
