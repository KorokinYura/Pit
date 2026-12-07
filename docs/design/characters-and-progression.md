# Characters and progression

## Roster and hiring

- The player hires characters in the tavern through a character editor; appearance (skin, face, hair) is built from the same sprite layers as gear. **[Yura]** (Planned: the editor comes with the UI.)
- A hired character lives for the whole game. Characters not assigned to a group stay in the **pool** in the hub.
- Hiring costs the same for every new character, and the cost is deliberately high early on. The first character is free. **[Yura]** Values: `HireCost`, `FreeHires` (config).
- Only **starter classes** (`IsStarter` on the class) can be picked for the first character: they are self-sufficient solo, which lowers the entry barrier. **[Yura]** A short tutorial around the first hire comes with the UI.
- **Active character limit:** only a limited number of characters can be in groups at once ("active"). It starts at `StartingActiveCharacterLimit` (config) and grows with progress, for now through quest rewards. **[Yura]** Other ways to raise it come later.
- Together, the flat hiring cost and the limit keep a big roster from being automatically better than a few strong characters (see the anti-goals).

## Classes and stats

- A class sets the base stats, their growth per level, the body size, the basic attack, the skills known from the hire and the skills that can be learned later. **[Yura]** Content: `Assets/_Pit/Content/Classes/` (shipped: `warrior`, a starter class).
- Stats: max HP, attack, defense, debuff resist, attack speed, move speed, and a crit chance and crit power for each of basic attacks, physical skills and magic skills (see combat). Planned: cast speed, which shortens magic skills' casts (see combat). **[Yura, 2026-12-05]**
- Final stats are base stats (class plus level growth) changed by modifiers from equipment, passive skills and active effects. Each modifier is flat or percent; per stat: (base + all flat) × (100 + all percent) / 100. Speeds never fall below a floor (`MinSpeedPercent`), so no amount of slowing stops a unit. **[builder]**
- Gear matters a lot: each item gives a little, but many items together make a large power gap, so a strong character farms many times more than a weak one. **[Yura]**

## Levels and experience

- Killing enemies gives experience; a level needs more experience the higher it is (`XpBase` × level × (level + 1), config). Each level adds the class's growth to the base stats. **[builder]**
- Kill experience is split evenly among the living members of the killer's group that are in the kill's location. A solo character levels faster, a big group is safer. **[builder]**
- Gold from a kill goes to the player's shared wallet.
- Only kills made by a character in a group count. A kill by damage over time goes to the group its source (see combat, refresh) is in at the moment of the kill; if the source died earlier, that kill gives no gold or experience. **[Yura, 2026-12-01]** Damage over time is credited to its source only while the source has not died since it applied the effect; a source that died never credits it again, not after its group is wiped or recalled, and not after it rejoins. **[Yura, 2026-12-06]** A source that dies in the same moment as the kill still gets it. **[builder]** A source recalled to the hub alive before the kill is still in its group, so the kill still pays its gold to the wallet; its experience goes, as usual, only to that group's living members in the kill's location (none while the group is in the hub). **[Yura, 2026-12-06]**

## Groups

- Any combination: one big group, several small ones, solo characters. **[Yura]**
- Groups are created and disbanded in the hub; a character can move between groups or back to the pool only while in the hub.
- A character is in at most one group. A fallen character (see Death) stays in its group and can't be put into another one; it still counts toward the active character limit. **[Yura, 2026-12-05]**
- A group stays in its location while at least one of its members is alive there. When its last living member dies, the whole group is back in the hub with all its members, none of them fallen; Send sends it again whole, at full health. A group with living members in a location can't be disbanded. **[Yura, 2026-12-05]**
- **Rejoin** (one command per group) sends all fallen members of a group that is in a location from the hub back into that location: each arrives at the location's entry point, in formation, with full health, exactly as a sent group arrives, and walks and fights from there. Only members fallen for at least `RejoinDelayTicks` (config) rejoin; the command is rejected when the group is in the hub, has no fallen member or none past the delay. **[Yura, 2026-12-05]** A hub action for a member given in the same moment as its Rejoin (giving it an item, enhancing its gear, teaching it a skill) finds it already back in the location and is refused, so it arrives with full health for its current stats; a move between its own inventory and equipment in that moment works anywhere and happens after it arrives, as for a sent group. **[builder]**
- Recall brings the living members back; then the whole group is in the hub and nobody in it is fallen. **[Yura, 2026-12-05]**

## Death

- A character whose health reaches 0 dies: it stops being a unit, its active effects end, and it goes back to the hub, but it stays a member of its group. It is **fallen**: in the hub, but not in the pool (the pool is only characters without a group), so no other group can take it. Nothing is lost except time: level, experience, equipment, inventory and already picked-up loot are kept, and so are permanent modifiers (equipment, passives). **[Yura, 2026-12-05]**
- A fallen character is in the hub for hub actions (giving it items, buying into its inventory, enhancing its gear, learning skills), takes no orders and gets no share of kill experience. **[builder]** It comes back into the location with Rejoin, or stops being fallen when its group returns to the hub (see Groups). **[Yura, 2026-12-05]**
- The fallen state is saved: after a load the living members of a group go back into its location and the fallen ones stay fallen, with the time they have waited kept. **[Yura, 2026-12-05]**

## Control modes

- Each character switches between manual control and autobattle with a UI button. **[Yura]**
- Manual control works only for the watched group. A manually controlled character that the camera does not watch behaves as on autobattle. **[builder]**
- Under manual control the player walks a character to a point and orders attacks; see interface for the controls and combat for autobattle.
- A character on autobattle takes no orders from the player; it has to be switched to manual control first. **[Yura, 2026-12-04]**
