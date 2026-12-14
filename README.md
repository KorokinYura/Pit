# Pit

An isometric 2D party RPG on Unity DOTS. Game rules: `docs/design/` (start with its `README.md`); code rules:
`docs/architecture/dots-guidelines.md`; plans: `docs/plans/roadmap.md`.

## How to play the slice

1. Open the project in Unity 6, open `Assets/_Pit/Scenes/Main.unity` and press Play. The debug panel (scene
   `DevTools.unity`) opens next to the game by itself.
2. Press **Quick start** on the panel. It sends a group waiting in the hub, if there is one, to the first combat
   location and watches it; otherwise it puts the first pool character in a new group, or hires a hero first when the
   pool is empty, then sends and watches that group. While the watched group is already in a location it does
   nothing. Characters start on autobattle and fight the rats by themselves.
3. The game saves when play mode ends and loads that save the next time. The editor's save (and settings) live in
   `EditorSave/` in the project folder, never in a build's save; delete `save.json` and `save.json.bak` there for a
   new game (deleting the whole folder also resets the settings).

### Controls

| Input | What it does |
|---|---|
| Left click on an own character | Selects it (and the camera follows it again) |
| `Space` | Switches the selected character between autobattle and manual control |
| Left click on the ground | The selected character walks there (manual control only) |
| Left click on an enemy | The selected character attacks it (manual control only) |
| Mouse wheel | Zooms: forward is closer |
| Middle mouse drag | Pans a free camera, which stops following |
| `Enter` | The camera follows the selected character again |

A character on autobattle takes no orders until `Space` switches it to manual control. Clicks and the wheel over the
debug panel don't reach the world, and the panel never takes keyboard focus, so `Enter` and `Space` always go to the
game.

### The debug panel

- **Hire** a hero of the class picked in the list. The first hires are free (`FreeHires` in the economy rules); after
  that a hire costs gold, earned by killing enemies.
- Tick **For new group** on pool characters, then **Create group from ticked**; a group in the hub is sent with
  **Send** (to the location picked in its list), brought back with **Recall**, watched with **Watch** (**Watch hub**
  shows the hub); **Disband** returns the members of a group in the hub to the pool.
- A character who dies stays in its group and lies where it died; the panel shows it as dead. **Rejoin** brings the
  members dead for at least `RejoinDelayTicks` (simulation config) back at the location's entry at full health; members
  dead more recently stay dead. A click while no dead member is ready yet is rejected and shows under
  **Rejected commands**. A group whose members are all dead stays in its location until **Recall** or **Rejoin**.
- On a character's row: **Select** selects it and makes the camera follow it, the mode button toggles autobattle,
  **Unload** moves its unlocked items to the stash, and the **search distance** slider sets how far from itself the
  character looks for enemies on autobattle (`MinSearchRadius`…`MaxSearchRadius`); the **Body**, **Hair**, **Beard**
  and **Skin** pickers change its look (`DevTools/CharacterView.cs`).
- On a group's row: the **target mode** switch (defend, focus or spread) sets how its characters on autobattle pick
  enemies.
- The **Damage numbers** and **Heal numbers** toggles show or hide the floating numbers; the choice is kept between
  sessions.

## Tests

Close the project in the editor first (batchmode needs it), then from the project folder in PowerShell. Use the
editor version in `ProjectSettings/ProjectVersion.txt` (`6000.6.11f1`). Windows PowerShell refuses to run scripts by
default (execution policy `Restricted`), so start them through `powershell -ExecutionPolicy Bypass -File`:

```powershell
$env:UNITY_EDITOR = "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
powershell -ExecutionPolicy Bypass -File tools/run-editmode-tests.ps1                     # EditMode suite; -Filter <name or regex> runs part of it
powershell -ExecutionPolicy Bypass -File tools/run-editmode-tests.ps1 -Platform PlayMode  # the play mode smoke test of the slice
```

The PlayMode run renders, so a Unity window may show for a moment. It plays the real scenes with the save kept in
`TestResults/save` (passed as `-pitSaveDir`), never your own save, and writes a screenshot to
`TestResults/slice-smoke.png`. Results and logs are in `TestResults/`.

### Balance report

```powershell
powershell -ExecutionPolicy Bypass -File tools/run-balance-report.ps1   # plays the shipped scenarios headless; prints the path of the report
```

It plays every scenario of `Assets/_Pit/Balance/BalanceScenarios.asset` (location, class, characters, level, gear)
for its game hours with each of its seeds, on the shipped content and config, and writes the mean gold, experience,
kills, loot value and deaths per game hour, the end level and the tick cost as a Markdown table to
`BalanceReports/balance-<date>.md`. It takes about 10–15 minutes (11 in the last measured run) and never runs with the normal suite. Edit the scenarios
in the inspector to measure other setups.
