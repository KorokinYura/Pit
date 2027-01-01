# Presentation: the wiki window

What it shows: [wiki.md](../design/wiki.md). The index of the presentation files is in [presentation.md](presentation.md); on a conflict, the guidelines win.

`UI/Wiki/`, prefab `Wiki.prefab`, laid out by the art manifest's `wiki` block; a free window made by `WikiWindowFactory`. It only reads, and sends nothing.

- **What there is:** `WikiFacts` is the content turned round (who drops what, who lives where, who is of one clan), made once per content. `WikiKnowledge` says what of it is open and what is left out (`IsListed`, `IsPlaceListed`); no page decides that itself. Names and looks come from `ContentAssetIndex`, an enemy's numbers from `EnemyNumbersReader`. No view or page reads the content blob.
- **When it reads:** `WikiController` calls `WikiKnowledge.Read` each frame while the window is open, so after `QuestsReader.Read` and `KnownRecipes.Read`. It costs nothing while the window is closed.
- **What is drawn again:** the list and the page when `WikiKnowledge.OpenVersion` moved or another entry was chosen. A kill moves only `Version`: the page draws its kills' line alone (`EnemyPage.DrawKills`).
- **The list:** `WikiListView` is the search and a `RowList` of `WikiRowView`, over the `WikiEntry`s the controller gathers: the open ones in the content's order, then the closed ones, which only a list without a search has.
- **A page** fills the shared `WikiColumn` from the top down: `Begin` under its head, then headers, texts, lines, drops and slots, then `End`. The column places each part on whole lines (its `PixelScroll` scrolls by them), makes the parts' views on demand from its inactive templates and uses them again. A page adds a header only when it has something to put under it.
- **Links:** every name that leads on is a `LinkView`, which tells `WikiController.Open(entry, tab)` through the column. `Open` ignores a closed entry and clears a search that hides an open one. A closed name is `WikiEntry.ClosedName`; a closed `WikiSlotView` holds no item, so it has nothing to show in a tooltip.
- **The chosen entry** is dropped once it is no longer open ("Show all" switched off), so it doesn't come back by itself.
- **"Show all"** is there only once `DebugTools.Start` has set `WikiKnowledge.CanShowAll`: a release build has no dev tools and no checkbox.
- **First place:** the middle of the screen, as the settings window's, but `WindowStack` keeps it off the quest plate.
- **Its button** is the group panel's last and hidden until the training comes to it (`WindowStack.CanOpen`). It reaches past the panel, so the tooltips of the header's buttons stand right of it.
