# Old section numbers

Older plans and code comments cite `dots-guidelines.md` by section number. Where each went ("this core" is `dots-guidelines.md`):

| Old section | Now |
|---|---|
| 1 intro, 1.1 (Cradle replacement table) | [systems](systems.md) |
| 1.2 (what we take from Cradle) | [presentation-rules](presentation-rules.md) |
| 2 (project structure, assemblies) | [structure](structure.md) |
| 3, 4.1 | this core |
| 4.2 "Default", "No `Entities.ForEach`", "In `OnCreate`", "A system does one thing", "Structural changes", "Systems that move units", "A `FixedString`", "Gameplay math", "No static mutable state" | this core, "Systems" |
| 4.2 "An entity that gets many components", "Logic over buffers or lookups", "`RequireForUpdate` ignores enabled bits", "Exception … `ColliderLibrarySystem`" | [systems](systems.md) |
| 4.2 "Requests are handled in an order", "A request that changes several buffers", "A deal" | [requests](requests.md) |
| 4.3 "All gameplay logic", the group tree, "Time", "Request entities are destroyed" | this core, "Order and tick" |
| 4.3 "`SimTimestepSystem`", "Running state is never baked", "An entity created in a command buffer" | [systems](systems.md) |
| 4.3 "**Decision (2026-12-01, Yura; mechanism 2026-12-07): kill credit**", "Death outcomes happen", "Death:", "A request that needs this tick's recalculated stats", "The commands that put characters into a location", "**Test tools in the simulation**", "`PlayerStateBootstrapSystem`", "Enhancement, loot, gold", "**The one roll outside `SimRandom`**", "**Swings (Plan 04).**", "A living unit (in a location)" | [tick](tick.md) |
| 4.4 "One `World`", "`LocationId.Index`", "Location `i`", "Rules systems run over all locations" | this core, "Several locations at once" |
| 4.4 "Rules that compare two units' bodies", "A group is in the hub", "A character keeps its `SkillCooldown` buffer", "A dead member stays" | [locations-and-groups](locations-and-groups.md) |
| 4.5 rows "Do X" to "The request was invalid", and "Cradle's subscriber priorities" | this core, "How to replace events" |
| 4.5 rows "can't be carried out yet", "The UI waits for a request's outcome", "UI → ECS" | [requests](requests.md) |
| 4.6 | [content](content.md) |
| 4.7 | [items](items.md) |
| 4.8 | [movement](movement.md) |
| 4.9 | [saving](saving.md) |
| 5 projection, map, painting, tile art, blends, village, prop fade, unit views, interpolation, sizes, looks, frame player, swings and deaths, layers, loot, damage numbers | [views-and-maps](views-and-maps.md) |
| 5 the rest (loop, reads, watched location, missing singletons, scene and config, view pools, settings, filters, changed work, selection and camera, debug panel, UI, input) | [presentation-rules](presentation-rules.md) |
| 6 rendered frame time, timed tests | [performance-tests](performance-tests.md) |
| 6 the rest | [testing](testing.md) |
| 7, 8, 9 | this core |
