# A new game: the creation screen and the training

## The creation screen

`UI/NewGame/`, prefab `NewGame.prefab`, laid out by the art manifest's `newGame` block. No window of the `WindowStack`: it covers the canvas right under the stack's layer, so the settings, the dev tools' windows, the tooltip and the save message stand over it.

- **When:** `NewGameScreen.Sync` (by `UiLoop`, after `SaveMessages`) opens it once the load is done (`LoadStatus.IsDone`), no character exists, nothing modal is open and no save notice waits; the windows opened during the load close then. It closes for good when a character exists and the watched group is in a location, or the hub is open (a hire of the dev tools), but not while `SwitchFade.HoldsMap`: the fade starts from the closed village's picture, which the player never sees. A container without a save session never finishes the load, so it never opens there.
- **Keys:** `Controls.HasScreen` holds the game's keys, apart from `IsModal`, or a save message could not open over the screen. A tool's key asks `IsPressedOverScreen`.
- **Made and destroyed:** `NewGameFactory` makes the view and `NewGameController` when needed; nothing is pooled, since a game shows it once at most.
- **Act:** Begin asks `HireRule` through the read, sends `INewGameCommandSender.StartGame` and is held until a tick has run; Back is `IGameExit.SaveAndLeave`.

## The training

- **Where the player is:** `TrainingProgress` (`Presentation/Roster/`) answers it from `QuestsReader`'s read alone; nothing else asks which training quest is taken.
- **`UiConfig.TrainingSteps`** has an entry a training quest: the controls its plate shows (an input action, its words, and when it does nothing: `StepControls` leaves it out then, with `UntilMaterialsStored` once the stash holds the rewards of the quest before, and on autobattle puts `AutobattleOffControl` in place of what needs manual control) and the windows that come with it.
- **`ShownWindows`** (`ITrainingWindows`) answers whether a window is there yet; a window no step names always is. `WindowStack.CanOpen` asks it, and `Toggle` asks `CanOpen`, so the button, the key and every other way in agree: a new way to open a window goes through the stack. It also says whether the plate is there (`HasPlate`) and gives the free windows' first place, below it; `WindowStack` puts the top of a character's window beside the stash there too, and every character or global window at a first place that is too tall for that left of the plate (`PlateReach`).
- **The plate** (`UI/Training/`, `QuestPlate.prefab`, the manifest's `questPlate` block) is no window. `QuestPlateController.Refresh` writes only what changed, a kill its counter alone; with the watched group wiped out it shows `RejoinControl` for every other but `ClaimControl`. Its keys come from `KeyNames`; a binding that is no mouse button is a key cap.
