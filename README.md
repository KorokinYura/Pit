# Pit

An isometric 2D party RPG on Unity DOTS. Game rules: `docs/design/` (start with its `README.md`); code rules:
`docs/architecture/dots-guidelines.md`; plans: `docs/plans/roadmap.md`.

## How to play the slice

1. Open the project in Unity 6, open `Assets/_Pit/Scenes/Main.unity` and press Play. Open the Debug window with the
   wrench, the first button over the group panel, or with the backquote key (`` ` ``).
2. Press **Quick start** in it. It sends a group waiting in the hub, if there is one, to the first combat location and
   watches it; otherwise it puts the first character without a group in a new one, or hires a hero first when there is
   none, then sends and watches that group. While the watched group is already in a location it is off. The hero it hires
   is on autobattle and fights the rats by itself; any other character keeps its control mode (`Space` switches it).
   Without it: a new game first asks for your first character, and the groups window makes and sends groups.
3. The game saves when play mode ends and on the autosave timer (the `SaveSettings` interval), and loads that save the next time. The editor's save (and settings) live in
   `EditorSave/` in the project folder, never in a build's save; delete `save.json` and `save.json.bak` there for a
   new game (deleting the whole folder also resets the settings).

### Controls

| Input | What it does |
|---|---|
| Left click on an own character | Selects it (and the camera follows it again) |
| `Space` | Switches the selected character between autobattle and manual control |
| Right click on the ground | The selected character walks there (manual control only) |
| Right click on an enemy | The selected character attacks it (manual control only) |
| Right click on an ally | The selected character follows it (manual control only) |
| `S` | The selected character stops, breaking off its cast (manual control only) |
| Mouse wheel | Zooms: forward is closer |
| Middle mouse drag | Pans a free camera, which stops following |
| `Enter` | The camera follows the selected character again |
| `1` to `9`, `0` | Use a slot of the bottom bar, as a left click on it (manual control only) |
| The key or slot of an aimed skill, then a left click | Aims it, then uses it at the place or on the unit clicked; for a heal or a resurrection, also on a member's entry on the group panel (manual control only) |
| Right click (on the field or the bottom bar) or `Esc` while aiming | Calls the aiming off; the right click on the field also gives its order |
| Left `Alt` | While held, shows the loot names, and with the setting Health bars at On Alt also every health bar |
| `I` or `Tab`, `K`, `T` | The selected character's inventory, skills and stats windows |
| `G`, `J` | The groups and the quests windows |
| `` ` `` (backquote) | The Debug window (editor and development builds only) |
| `Esc` | Closes the focused window; with none open, opens the settings |

A character on autobattle takes no orders until `Space` switches it to manual control. Clicks and the wheel over the
interface don't reach the world, and while a text field is typed in the game's keys do nothing.

### The debug panel

The Debug window (scene `DevTools.unity`, loaded next to the game by itself) has the test tools: Quick start, the game's
speed, gold, killing a location's enemies, healing a group, experience and items for the selected character, and the
last rejected commands. What each does: `docs/design/interface-settings-and-debug.md`, "The debug panel". Hiring, looks,
groups and a character's settings are in the game's own windows, described in the files that
`docs/design/interface-and-graphics.md` lists (the tavern, the groups window, the stats window).

## Tests

Close the project in the editor first (batchmode needs it), then from the project folder in PowerShell. Use the
editor version in `ProjectSettings/ProjectVersion.txt` (`6000.6.11f1`). Windows PowerShell refuses to run scripts by
default (execution policy `Restricted`), so start them through `powershell -ExecutionPolicy Bypass -File`:

```powershell
$env:UNITY_EDITOR = "C:\Program Files\Unity\Hub\Editor\6000.6.11f1\Editor\Unity.exe"
powershell -ExecutionPolicy Bypass -File tools/run-editmode-tests.ps1                     # EditMode suite; -Filter <name or regex> runs part of it
powershell -ExecutionPolicy Bypass -File tools/run-editmode-tests.ps1 -Platform PlayMode  # the PlayMode tests (the slice smoke test, the UI smoke test, the field, village and group panel performance tests)
powershell -ExecutionPolicy Bypass -File tools/run-player-speed.ps1 -Filter <regex>       # the rendered performance tests in a built player (a window opens; leave it uncovered)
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

## Building the game

With the project closed in the editor and `UNITY_EDITOR` set as above:

```powershell
powershell -ExecutionPolicy Bypass -File tools/build-game.ps1
```

The newest build, with the test tools, is always `Pit_Builds\Pit\Pit.exe` beside the project's folder; the few before it
stay there under their versions. The game shows its version in the bottom right corner. All builds share one save, in
`%USERPROFILE%\AppData\LocalLow\PitTeam\Pit`: copy it before starting an older build, which drops what it doesn't know.
