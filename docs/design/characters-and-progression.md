# Characters and progression

## Roster and hiring

- The player hires characters in the tavern through a character editor; appearance (skin, face, hair) is built from the same sprite layers as gear. **[Yura]** (Planned: the editor comes with the UI.)
- **Planned: appearance [Yura, 2026-12-08].** Each character has its own look: a body (male or female; a woman has a female body), a hairstyle, a beard (or none) and a skin tone, drawn as layers over the bare body (see interface, "Planned: the new character look"). **[builder]** The choice is saved with the character. Until the editor exists, a hire gets a random body, hairstyle, beard (or none, male only) and skin tone (seeded from the character's identity, so it never shifts the game's other random rolls) and the debug panel can change them. A save without them loads the male body, the first hairstyle and skin tone and no beard, with no warning; an option that no longer exists loads that default with a warning, and a beard on a female body loads as none. The options are content (`AppearanceAsset`), so more are added without code. **[Yura, 2026-12-08]** Clothes are not fitted to the body: both bodies share one rig, so every piece of gear and every hairstyle is drawn once and fits both. **[builder]** Beards only for the male body (a female character has none). Faces have no option of their own yet: they differ by hair, beard and skin, and a face layer can come later without redrawing (builder's call; asked with the plan).
- Every new character (each hire, the free first character of a new game included) starts wearing its class's starting gear: basic main-slot equipment, fresh (not enhanced), free, worn rather than put in the inventory. **[Yura, 2026-12-08]** The list per class: `StartingGear` on the class asset; the content build rejects an item that is not main-slot equipment, one above the starting rank (basic gear is rank 0), or one that finds no free slot next to the items listed before it. **[builder]** Characters already in a save keep exactly their saved equipment. **[Yura, 2026-12-08]**
- A hired character lives for the whole game. Characters not assigned to a group stay in the **pool** in the hub.
- Hiring costs the same for every new character, and the cost is deliberately high early on. The first character is free. **[Yura]** Values: `HireCost`, `FreeHires` (config).
- Only **starter classes** (`IsStarter` on the class) can be picked for the first character: they are self-sufficient solo, which lowers the entry barrier. **[Yura]** Planned: the first character is created in the character editor when a new game starts, not in the tavern, and the tutorial follows (see [new-game-and-tutorial.md](new-game-and-tutorial.md)). **[Yura, 2026-12-07]**
- **Active character limit:** only a limited number of characters can be in groups at once ("active"). It starts at `StartingActiveCharacterLimit` (config) and grows with progress, for now through quest rewards. **[Yura]** Planned: upgrading the tavern raises it too (see world, hub building upgrades). **[Yura, 2026-12-07]**
- Together, the flat hiring cost and the limit keep a big roster from being automatically better than a few strong characters (see the anti-goals).

## Classes and stats

- A class sets the base stats, their growth per level, the body size, the basic attack, the skills known from the hire and the skills that can be learned later. **[Yura]** Content: `Assets/_Pit/Content/Classes/` (shipped: `warrior`, a starter class).
- Stats: max HP, attack, defense, debuff resist, attack speed, move speed, and a crit chance and crit power for each of basic attacks, physical skills and magic skills (see combat), and cast speed, which shortens magic skills' casts (used by hit timing, see combat). **[Yura, 2026-12-05]**
- Final stats are base stats (class plus level growth) changed by modifiers from equipment, passive skills and active effects. Each modifier is flat or percent; per stat: (base + all flat) × (100 + all percent) / 100. Speeds never fall below a floor (`MinSpeedPercent`), so no amount of slowing stops a unit. **[builder]**
- Gear matters a lot: each item gives a little, but many items together make a large power gap, so a strong character farms many times more than a weak one. **[Yura]**

## Levels and experience

- Killing enemies gives experience; a level needs more experience the higher it is (`XpBase` × level × (level + 1), config). Each level adds the class's growth to the base stats. **[builder]**
- Kill experience is split evenly among the living members of the killer's group that are in the kill's location. A solo character levels faster, a big group is safer. **[builder]**
- Gold from a kill goes to the player's shared wallet.
- Only kills made by a character in a group count. A kill by damage over time goes to the group its source (see combat, refresh) is in at the moment of the kill. **[Yura, 2026-12-01]** A damage-over-time hit is credited to its source only if the source is alive and in the target's location when the hit lands; otherwise the hit has no source, and a kill by it gives no gold or experience to anyone. So a source in the hub (fallen, its group wiped, or recalled alive) gets nothing, and a source that rejoined and is alive in the location is credited again by the effect it left. **[Yura, 2026-12-07]** A source that dies in the same moment as the kill still gets it: it was alive when the hit landed. **[builder]**

## Groups

- Any combination: one big group, several small ones, solo characters. **[Yura]**
- Groups are created and disbanded in the hub; a character can move between groups or back to the pool only while in the hub.
- A character is in at most one group. A fallen character (see Death) stays in its group and can't be put into another one; it still counts toward the active character limit. **[Yura, 2026-12-05]**
- A group stays in its location while at least one of its members is alive there. When its last living member dies, the whole group is back in the hub with all its members, none of them fallen; Send sends it again whole, at full health. A group with living members in a location can't be disbanded. **[Yura, 2026-12-05]**
- **Rejoin** (one command per group) sends all fallen members of a group that is in a location from the hub back into that location: each arrives at the location's entry point, in formation, with full health, exactly as a sent group arrives, and walks and fights from there. Only members fallen for at least `RejoinDelayTicks` (config) rejoin; the command is rejected when the group is in the hub, has no fallen member or none past the delay. **[Yura, 2026-12-05]** A hub action for a member given in the same moment as its Rejoin (giving it an item, enhancing its gear, teaching it a skill) finds it already back in the location and is refused, so it arrives with full health for its current stats; a move between its own inventory and equipment in that moment works anywhere and happens after it arrives, as for a sent group. **[builder]**
- A group's members have an order; the first is the group's leader (in a location, the first one alive there). A group has an autobattle target mode (focus, defend, spread; see combat, autobattle), which also decides what its idle members do. **[Yura, 2026-12-08]** **[builder]** The order is the one the members were put into the group in, and a new group's mode is defend. **Planned (Plan 05):** the group window lets the player reorder members and choose the mode (until then the order is fixed at creation and the mode is switched on the debug panel).
- Recall brings the living members back; then the whole group is in the hub and nobody in it is fallen. **[Yura, 2026-12-05]**

## Death

- A character whose health reaches 0 dies: it stops being a unit, its active effects end, and it goes back to the hub, but it stays a member of its group. It is **fallen**: in the hub, but not in the pool (the pool is only characters without a group), so no other group can take it. Nothing is lost except time: level, experience, equipment, inventory and already picked-up loot are kept, and so are permanent modifiers (equipment, passives). **[Yura, 2026-12-05]**
- A fallen character is in the hub for hub actions (giving it items, buying into its inventory, enhancing its gear, learning skills), takes no orders and gets no share of kill experience. **[builder]** It comes back into the location with Rejoin, or stops being fallen when its group returns to the hub (see Groups). **[Yura, 2026-12-05]**
- The fallen state is saved: after a load the living members of a group go back into its location and the fallen ones stay fallen, with the time they have waited kept. **[Yura, 2026-12-05]**

### Planned: bodies stay in the location **[Yura, 2026-12-07]**

Replaces the rule above that a fallen character goes back to the hub.

- A character that dies does not go back to the hub or the pool: its body stays lying where it died, in the location, and it stays a member of its group. **[Yura]** While dead it gets no share of kill experience. **[Yura]** It takes no orders and does not block other units. **[builder]**
- **Rejoin** keeps its job: it brings a dead member back to life and back to its group. **[Yura]** **[builder]** It stays a per-group command, as today (no automatic Rejoin), for members dead for at least `RejoinDelayTicks` (config); each comes back at the location's entry point with full health, its body disappears, and it walks to its group from there. The name stays Rejoin: "Respawn" already means an enemy coming back in its spawn zone.
- Some classes will get a **resurrection** skill that brings a dead ally back where its body lies. **[Yura]**
- A dead character is in the location, not in the hub, so the hub actions that work on a fallen character today (giving it items, buying into its inventory, enhancing its gear, learning skills) do not work on it. **[builder]** Unloading its inventory to the stash still works from anywhere, as for any character. **[builder]** It takes no item orders otherwise: moves between its own inventory and equipment, and out of them, are refused while it is dead.
- When the last living member dies, the whole group goes back to the hub as today, everyone alive and nobody dead. **[builder]** Recall works the same: the dead members come back with the living ones.
- **[builder]** After a load a dead member stays dead and lies at the location's entry point (positions are not saved), with the time it has waited kept.
- Kill credit does not change: a dead source earns nothing from the damage over time it left (see Levels and experience).
- **The body.** **[Yura, 2026-12-08]** **[builder]** The body lies where the character died, with its gear drawn on it, until Rejoin, Recall or the group's return to the hub removes it; it does not fade. It is not a unit: enemies, autobattle, paths and collisions don't see it, it has no health bar and can't be clicked (the resurrection skill will target it later). It is drawn only in its location: watching that location later (or after a load) shows the body already lying.
- **Leader after Rejoin.** **[Yura, 2026-12-08]** A member that comes back with Rejoin does not lead at once: it first walks to its group, and meanwhile the first living member in the group's order that is not on its way back leads. **[builder]** It counts as back with its group once it is within `RegroupDistance` (config) of the member leading meanwhile, or as soon as no other member of the group is alive in the location; from then on the usual rule holds (the first living member leads). On its way, on autobattle, it fights as a member that is not the leader in defend mode, whatever the group's mode (so it fights only near the leader or within its own basic attack range), and walks to the leader when idle; under manual control it follows its orders. A leader it can't reach (no path) is ignored, as for any member, and it stays not leading until it reaches the group, the others die, or the group returns to the hub. Not saved: after a load every living member starts at the entry, so nobody is on the way.

## Control modes

- Each character switches between manual control and autobattle with a UI button. **[Yura]**
- Manual control works only for the watched group. A manually controlled character that the camera does not watch behaves as on autobattle. **[builder]**
- Under manual control the player walks a character to a point and orders attacks; see interface for the controls and combat for autobattle.
- A character on autobattle takes no orders from the player; it has to be switched to manual control first. **[Yura, 2026-12-04]**
- A save whose control mode for a character is unknown loads that character on autobattle, with a warning. **[builder]**
