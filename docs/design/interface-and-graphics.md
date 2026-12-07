# Interface and graphics

## Watching and the camera

- At any moment the player either watches one of the groups or is in the hub. Other groups keep acting in their locations unseen. **[Yura]**
- The game keeps simulating while its window is unfocused (Player Settings → Run In Background), so groups keep fighting behind other windows. **[Yura, 2026-12-04]**
- The isometric camera follows the selected character. **[Yura]**
- Reopening the game watches the group watched at exit, wherever it is. Without one (the hub view at exit, a save from before this rule, or a group that is gone), it watches the first group out in a location, by the group's id; with none, the hub view. **[builder]**
- Disbanding the watched group switches to the hub view. **[builder]**
- **Planned:** a group panel on the side: HP bars, an "in combat" icon; clicking a group switches the camera to it.
- **[builder, playable slice; Yura tries it there]** Watching a group selects its first living character (by id). When the selected character dies or leaves, or its group stops being watched, the first living character of the watched group is selected, or none (the hub view, or a wiped-out group). The camera follows the selected character; with none selected it stays where it is. The zoom range and step are `DefaultZoom`, `MinZoom`, `MaxZoom` and `ZoomStep` in `PresentationConfig`.
- **[builder, playable slice; Yura tries it there]** A left click on another character of the watched group selects it (a character of another group in the same location is ground: the click walks there, or attacks an enemy standing behind it). The mouse wheel zooms one step per notch, forward closer.
- **Free camera [Yura, 2026-12-04]:** dragging with the middle mouse button pans the camera: the ground under the cursor follows the cursor (scaled by `PanSpeed` in `PresentationConfig`), and the camera stops following the selected character. `Enter` (either one) brings following back; so does selecting a character: a click on an own character (even the one already selected) and any change of the selected character (a new watched group, the selected one dying). While the camera is free, clicks, arrow keys, `Space` and the wheel work as usual. A drag that starts over the UI doesn't pan.

## Controls

- Arrow keys and a mouse click on the ground walk a character to a point. **[Yura]**
- Each character switches between manual control and autobattle with a UI button. **[Yura]**
- **[builder, playable slice; Yura tries it there]** Orders go to the selected character: a left click on the ground walks there, a left click on an enemy (on its drawn body) attacks it, arrow keys walk in screen directions: while a key is held, each tick sends the character `SteerDistance` (`PresentationConfig`) ahead of where it is, and letting go stops it where it is. `Space` toggles it between manual control and autobattle (the button comes with the UI). Manual control works only in the watched group (see characters). A click or the wheel over the UI never reaches the world; clicks off the map, in the hub view or with nothing selected do nothing.
- **No orders on autobattle [Yura, 2026-12-04; replaces "an order switches the character to manual control"]:** a character on autobattle takes no orders from the player: while the selected character is on autobattle, a click on the ground, a click on an enemy and the arrow keys do nothing (switching it to autobattle while an arrow key is held doesn't stop it either: autobattle owns it). `Space` switches it to manual control, after which orders work; `Space` again returns it to autobattle. A click on an own character still selects it in either mode; the free camera, `Enter` and the wheel work the same in either mode.

## Windows (planned, with the UI plan)

- **Skill bar:** skills and consumables are placed on the bar; right click loops a slot for autobattle. **[Yura]**
- **Inventory:** items move by drag & drop between slots of one container and between containers (inventory, stash, equipment); right click equips. **[Yura]** Lock icons and the quick unload button on the inventory.
- Hub windows (opened by clicking buildings): stash with sorting and search, shop (grouped by rank, buyback list), quest board with live progress, tavern with the character editor, crafting, skill learning, per-character heal threshold.
- Rejected actions tell the player why.

## Planned: final-version interface **[Yura, 2026-12-07]**

- **Path display** (a setting): draws the path a character is walking for the selected character, all characters, or none. **[Yura]** **[builder]** "All" means every character of the watched group (only the watched location is drawn). The default is the selected character; the line follows the smoothed path; settings are saved apart from the game save.
- **World map** with the open locations and found passages, and the send flow: location → group → boss key requirement with the auto re-entry checkbox (see world). **[Yura]**
- **NPC windows** in locations (dialog, quests), opened when the character arrives (see world). **[Yura]**
- The **group report**, **bestiary** and **loot filter** windows, and the **full inventory** icon on the group panel (see [tracking.md](tracking.md) and items). **[Yura]**

## Damage and heal numbers

- **[builder]** Every hit in the watched location shows its damage as a number over the unit that was hit, damage over time included, and every heal shows the HP it restored (as `+N`). A number rises and fades out (`NumberRise`, `NumberSeconds` in `PresentationConfig`).
- **Colors [Yura, 2026-12-07]:** plain damage to an enemy is white, a crit on an enemy orange, damage to a character red, healing a character green. The colors themselves are `EnemyHitColor`, `EnemyCritColor`, `CharacterHitColor` and `HealColor` in `PresentationConfig`.
- **[builder]** A crit's number is bigger (`CritNumberScale` times `NumberSize`) on either side; a crit on a character stays red. A heal on an enemy is green too. A heal at full health restored nothing and shows nothing.
- **[builder]** A number starts `NumberStartHeight` (`PresentationConfig`) above where its unit's feet are drawn, so it stands above the body instead of covering it (above where the hit was, when the unit is gone: a killed enemy). Only the watched location shows numbers; switching to another location or the hub view clears them. When the game runs several ticks in one frame (a hitch, a sped-up game), only the newest tick's numbers appear.

## Settings

- Damage numbers and heal numbers can be switched off. **[Yura, 2026-12-07]**
- **[builder]** Two separate switches, damage numbers and heal numbers, both on by default. Switching one off removes its numbers already on screen and shows no new ones of that kind; the other kind is unaffected. Switching it back on shows only the numbers of hits and heals that come after. Settings are saved on every change in their own file, `settings.json`, next to the game save and apart from it, so they survive a new game and a broken save; a missing or unreadable settings file means the defaults (an unreadable one is logged and replaced by the next save). **[builder]** A switch missing from the file (one added after the file was written) keeps its default. Until the settings window (UI plan) the switches are set from the debug panel ("Damage numbers", "Heal numbers"). The path display setting will be saved there too.
- **[builder]** A settings file that can't be written (a full disk, no access) is logged; the switch still applies until the game closes.

## Character graphics

- Fully 2D. A character is assembled from body sprites with the sprites of equipped main-slot items (weapon, shield, helmet, armor, gloves, boots) layered on top. **[Yura]**
- 4 diagonal directions; two are drawn, two are mirrored.
- Starting animations: idle, walk, attack, die.
- **[builder]** The two drawn directions are front right (toward the viewer) and back right (away from it); front left and back left are their mirror images. Every clip has front and back frames of equal count.
- **[builder]** A unit faces where it moves on screen: right when the move goes right, left when it goes left; back when it goes up the screen, front when it goes down. A move (nearly) straight up or down keeps the side the unit faced, and one (nearly) straight across keeps its front or back; "nearly" is within `FacingDeadZone` (`PresentationConfig`, a share of the move). A swing turns it toward where its target is when the swing starts (a skill on itself or its group keeps its facing), and while the attack clip plays it keeps facing its target, even when it is pushed. **[builder]** A unit that just appeared faces front right and stands.
- **[builder]** Walking and standing: a standing unit starts walking when it moves at least `MoveThreshold` per simulation tick (`PresentationConfig`, screen tiles), and a walking unit keeps walking until it moves less than the lower `StopThreshold`, so units pushed around in a melee don't flicker between walking and standing. A standing unit plays idle and keeps its last facing.
- **[builder]** Units don't animate in step: each unit's idle and walk run at its own point of the loop (presentation only, fixed for a unit while it is drawn; it never changes what happens in the game). Attack and die start from their first frame.
- **[builder]** The clip set: idle and walk loop; attack plays once per swing with the hit on its `AttackHitFrame`; die plays once and holds its last frame. Frame rates, frames, hit frames and tints are each class's and enemy's look (on its content asset). Content without a look, or with an incomplete clip (no frames, front and back of different lengths, a hit frame outside the attack clip), draws that clip from `FallbackLook` (`PresentationConfig`), a neutral mannequin, and the game logs it once.
- **[builder]** Every swing plays the attack clip from its start, buffs and self-heals too. The attack clip's hit frame meets the impact: the frames before it are spread evenly over the swing's time to impact (see combat, hit timing; a hit on the first frame holds it until then), so the hit frame shows when the damage number appears; the rest play at the clip's frame rate, and then the unit stands, or walks if it moves on. A swing that lands in the tick it starts (an `ImpactTicks` of 0, a consumable) plays no attack clip. While the attack clip plays the unit is not switched to walking or standing; a swing cancelled by a move order stops it.
- **[builder]** A fallen unit plays its die clip where it fell, lies on its last frame for `CorpseSeconds`, fades out over `CorpseFadeSeconds` (`PresentationConfig`) and is gone. Its body has no health bar and can't be clicked. Presentation only: the game already treats the unit as gone (the planned death rules, bodies staying in the location, will change this for characters). A change of the watched location clears the bodies; a death in a tick the screen never showed (several ticks in one frame) leaves none.
- **[builder]** Until the planned death rules (characters' bodies staying in the location, see characters and progression): when the last living member of the watched group dies, the group goes to the hub in that same moment, so the screen switches to the hub view and that last death shows no die clip. A fallen character that rejoins (with no `RejoinDelayTicks` wait it can do so at once) can be on screen next to its own fading body until the body is gone.
- **[builder]** A body is drawn at its sprite's own size. Placeholder bodies are as wide as the unit's footprint (`BodyRadius`) on screen, so bodies that touch touch on screen; clicking a unit still hits its footprint-wide circle. The health bar sits `HealthBarOffset` above the top of the unit's first idle frame.
- **[builder]** Equipment drawn on a character: six gear layers over the body, one per main slot (main hand, off hand, helmet, armor, gloves, boots); rings, earrings and the necklace are not drawn, and enemies draw no gear. Each layer plays the body's clip and frame (attack and die included, and a fallen character's gear lies and fades with its body), mirrored with it. The layers' order, bottom first, is `FrontLayerOrder` while the character faces the viewer and `BackLayerOrder` while it faces away (`PresentationConfig`), so a shield or weapon held in front of the body goes behind it when the character turns its back. Changing equipment anywhere, in a location too, shows on the next frame.
- **[builder]** An item's look is on its content asset: worn clips (idle, walk, attack, die) and a tint. A two-handed weapon is drawn on the main hand layer; a one-handed weapon in the off hand (dual wield) uses its look's off-hand clips; a shield in the off hand uses its worn clips. An item without a look (no frames in the clips it would use) is not drawn; one whose clips don't have the body's frame counts (per clip, front and back) is not drawn either, and the game logs it once.
- Placeholder sprites in the first version, proper art later.
- A nearer prop or unit is always drawn over a farther one (a farther tree never covers a nearer tree). **[Yura, 2026-12-07]**
