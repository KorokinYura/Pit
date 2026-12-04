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
- Stats: max HP, attack, defense, debuff resist, attack speed, move speed, and a crit chance and crit power for each of basic attacks, physical skills and magic skills (see combat).
- Final stats are base stats (class plus level growth) changed by modifiers from equipment, passive skills and active effects. Each modifier is flat or percent; per stat: (base + all flat) × (100 + all percent) / 100. Speeds never fall below a floor (`MinSpeedPercent`), so no amount of slowing stops a unit. **[builder]**
- Gear matters a lot: each item gives a little, but many items together make a large power gap, so a strong character farms many times more than a weak one. **[Yura]**

## Levels and experience

- Killing enemies gives experience; a level needs more experience the higher it is (`XpBase` × level × (level + 1), config). Each level adds the class's growth to the base stats. **[builder]**
- Kill experience is split evenly among the living members of the killer's group that are in the kill's location. A solo character levels faster, a big group is safer. **[builder]**
- Gold from a kill goes to the player's shared wallet.
- Only kills made by a character in a group count. A kill by damage over time goes to the group its source is in at the moment of the kill; if the source died earlier, that kill gives no gold or experience. **[Yura, 2026-12-01]**

## Groups

- Any combination: one big group, several small ones, solo characters. **[Yura]**
- Groups are created and disbanded in the hub; a character can move between groups or back to the pool only while in the hub.

## Death

- A character whose health reaches 0 dies and goes straight back to the pool in the hub. **[Yura]** Nothing is lost except time: level, experience, equipment, inventory and already picked-up loot are kept; active effects end.
- A group whose last member dies is empty and back in the hub.

## Control modes

- Each character switches between manual control and autobattle with a UI button. **[Yura]**
- Manual control works only for the watched group. A manually controlled character that the camera does not watch behaves as on autobattle. **[builder]**
- Under manual control the player walks a character to a point and orders attacks; see interface for the controls and combat for autobattle.
- A character on autobattle takes no orders from the player; it has to be switched to manual control first. **[Yura, 2026-12-04]**
