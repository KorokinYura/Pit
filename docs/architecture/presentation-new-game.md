# The creation screen of a new game

`UI/NewGame/`, prefab `NewGame.prefab`, laid out by the art manifest's `newGame` block. No window of the `WindowStack`: it covers the canvas right under the stack's layer, so the settings, the dev tools' windows, the tooltip and the save message stand over it.

- **When:** `NewGameScreen.Sync` (by `UiLoop`, after `SaveMessages`) opens it once the load is done (`LoadStatus.IsDone`), no character exists, nothing modal is open and no save notice waits; the windows opened during the load close then. It closes for good when a character exists and the watched group is in a location, or the hub is open (a hire of the dev tools), but not while `SwitchFade.HoldsMap`: the fade starts from the closed village's picture, which the player never sees. A container without a save session never finishes the load, so it never opens there.
- **Keys:** `Controls.HasScreen` holds the game's keys, apart from `IsModal`, or a save message could not open over the screen. A tool's key asks `IsPressedOverScreen`.
- **Made and destroyed:** `NewGameFactory` makes the view and `NewGameController` when needed; nothing is pooled, since a game shows it once at most.
- **Act:** Begin asks `HireRule` through the read, sends `INewGameCommandSender.StartGame` and is held until a tick has run; Back is `IGameExit.SaveAndLeave`.
