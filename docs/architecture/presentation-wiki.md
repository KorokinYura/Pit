# Presentation: the wiki window

What it shows: [wiki.md](../design/wiki.md). The index of the presentation files is in [presentation.md](presentation.md); on a conflict, the guidelines win.

`UI/Wiki/`, prefab `Wiki.prefab`, laid out by the art manifest's `wiki` block; a free window made by `WikiWindowFactory`. It only reads, and sends nothing.

- **What there is:** `WikiFacts` is the content turned round (who drops what, who lives where, who is of one clan), made once per content. `WikiKnowledge` says what of it is open and what is left out (`IsListed`, `IsPlaceListed`); no page decides that itself. Names and looks come from `ContentAssetIndex`, an enemy's numbers from `EnemyNumbersReader`. No view or page reads the content blob.
- **When it reads:** `WikiController` calls `WikiKnowledge.Read` each frame while the window is open, so after `QuestsReader.Read` and `KnownRecipes.Read`. It costs nothing while the window is closed.
- **What is drawn again:** the list and the page when `WikiKnowledge.OpenVersion` moved or another entry was chosen. What changes without either the page watches itself in `WikiPage.Refresh`, called each frame: an enemy's kills, whose line alone is drawn, and an item's card text (`ItemText.VersionOf`). The exception to a reader's snapshot: the page asks the readers live as it draws, and `OpenVersion` does a snapshot version's job.
- **The tabs:** a `TabEntries` each keeps what its tab lists, searches, filters and has chosen, from an opening to the close. Both drop a chosen entry that closed, shown or not; only the shown one gathers its list.
- **The list:** `WikiListView` is the search and a `RowList` of `WikiRowView` (the items' `WikiItemRowView` adds the slot), over the tab's `WikiEntry`s: the open ones in the content's order, then the closed ones, which only a list without a search has.
- **A page** (`EnemyPage`, `ItemPage`, both a `WikiPage`) fills the shared `WikiColumn` from the top down: `Begin` under its head, then headers, texts, lines, drops and slots, then `End`. The column places each part on whole lines (its `PixelScroll` scrolls by them), makes the parts' views on demand from its inactive templates and uses them again. A page adds a header only when it has something to put under it.
- **Links:** every name that leads on is a `LinkView`, and an open item's slot on a page is one too; both tell `WikiController.Open(entry, tab)` through the column. `Open` ignores a closed entry and clears a search or a filter that hides an open one. A closed name is `WikiEntry.ClosedName`; a closed `WikiSlotView` holds no item, so it has nothing to show in a tooltip.
- **The header's tooltips** of the group panel stand right of the wiki's button, its last, because that one reaches past the panel.
