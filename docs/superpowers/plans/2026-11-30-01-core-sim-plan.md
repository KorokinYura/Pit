# План 1: ядро симуляции боя (Core Sim) — план реализации

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Чистая C#-библиотека без Unity, в которой несколько групп персонажей одновременно воюют в разных локациях (ручное управление или автобой), получают опыт, золото и лут, умирают и возвращаются в пул, — полностью проверяемая тестами без редактора.

**Architecture:** Библиотека `Pit.Core` (netstandard2.1, без ссылок на UnityEngine) содержит модель мира, обновляемую фиксированными тиками (10 в секунду). Все расчёты целочисленные и используют собственный сидируемый ГСЧ, поэтому симуляция детерминирована. Unity (план 3) будет только рисовать одну наблюдаемую локацию и передавать команды.

**Tech Stack:** C# 9, .NET Standard 2.1 (ядро), .NET 8 + NUnit 3 (тесты; NUnit совместим с Unity Test Framework).

**Spec:** `/mnt/project-files/docs/specs/2026-11-30-iso-rpg-design.md` (утверждён 2026-11-30). Этот план покрывает разделы 5.1–5.3c и бой из 5.5; остальное — в планах 2–4 (см. «Дорожная карта» в конце).

## Global Constraints

- Ядро не ссылается на `UnityEngine` и любые Unity-сборки. Target `netstandard2.1`, `LangVersion 9.0`, `Nullable enable`.
- Только целочисленная арифметика в логике (никаких `float`/`double`), шансы в промилле (0–1000), проценты — целые.
- Весь случайный выбор — через `SimRandom`; `System.Random`, `DateTime`, `Guid` в логике запрещены.
- Порядок обхода коллекций детерминирован: юниты — по возрастанию `Id`.
- `SimConstants.TicksPerSecond = 10`.
- Результат боя не зависит от того, какая группа наблюдается (анти-цель спеки) — кроме ручных команд игрока для наблюдаемой группы.
- Персонаж на ручном управлении вне наблюдаемой группы ведёт себя как на автобое (спека 5.3).
- Смерть: персонаж убирается из локации и группы, попадает в пул; опыт, уровень и инвентарь сохраняются (спека 5.2).
- Опыт за убийство делится поровну между живыми членами группы убийцы в той же локации (спека 5.3).
- Локация существует в одном экземпляре; враги возрождаются бесконечно по таймеру точки спавна (спека 5.3a).
- Инвентарь: ограничен слотами, веса нет; ресурсы складываются в стопку, экипировка — 1 на слот; полный инвентарь не берёт то, что некуда положить, но докладывает в существующие стопки (спека 5.3b).
- Предметы на земле исчезают через `SimConstants.GroundItemDespawnTicks = 600` (60 с).
- Дебаф проходит с шансом, который снижается статом цели `DebuffResist`; бафы проходят всегда (спека 5.3c).
- Тесты: `dotnet test PitCore.sln` из корня репозитория. Требуется .NET 8 SDK.

## Review Focus

1. **Группа целиком погибла** в локации, на которую никто не смотрит: все персонажи в пуле, группа пустая и без локации, локация продолжает тикать без ошибок. → тест `AllMembersDie_GroupEmptied_LocationKeepsTicking` в Task 11.
2. **Две группы в одной локации** делят врагов; опыт за убийство получает только группа убийцы. → тест `TwoGroupsSameLocation_XpOnlyToKillersGroup` в Task 11.
3. **Полный инвентарь:** ресурс с существующей стопкой подбирается, новая экипировка остаётся на земле и исчезает через 600 тиков. → тест `FullInventory_StacksResource_LeavesEquipment_ThenDespawns` в Task 10.
4. **Недостижимая цель** (враг за стеной): путь `null`, юнит не падает и не зависает, переходит к следующей цели или стоит. → тест `UnreachableEnemy_UnitIdlesWithoutException` в Task 10.
5. **Смерть от DoT:** убийство засчитывается источнику эффекта (опыт и лут выдаются). → тест `DotKill_CreditsEffectSource` в Task 11.

---

## Структура файлов

```
PitCore.sln
Core/Pit.Core.csproj
Core/src/Sim/SimConstants.cs        константы тиков и таймеров
Core/src/Sim/SimRandom.cs           детерминированный ГСЧ
Core/src/Grid/GridPos.cs            координата клетки
Core/src/Grid/GridMap.cs            проходимость
Core/src/Grid/Pathfinder.cs         A* по 8 направлениям
Core/src/Stats/StatType.cs, StatModifier.cs, StatBlock.cs
Core/src/Content/*.cs               ClassDef, SkillDef, EffectDef, EnemyDef, ItemDef, LootTable, LocationDef, ContentDb
Core/src/Items/ItemStack.cs, Container.cs
Core/src/Characters/Character.cs, SkillBar.cs, Leveling.cs
Core/src/Units/Unit.cs, Team.cs, ControlMode.cs, UnitAction.cs
Core/src/Effects/ActiveEffect.cs, EffectSystem.cs
Core/src/Combat/CombatRules.cs, SkillSystem.cs
Core/src/World/Location.cs, SpawnPoint.cs, GroundItem.cs, SimEvent.cs
Core/src/AI/EnemyAI.cs, CharacterAI.cs
Core/src/World/Group.cs, GameWorld.cs
Core.Tests/Pit.Core.Tests.csproj
Core.Tests/TestContent.cs           общий набор тестового контента
Core.Tests/<зеркально src>/…Tests.cs
```

Пространства имён: `Pit.Core.<Папка>` (например `Pit.Core.Grid`). Тесты: `Pit.Core.Tests.<Папка>`.

---

### Task 1: Каркас решения и SimRandom

**Files:**
- Create: `PitCore.sln`, `Core/Pit.Core.csproj`, `Core.Tests/Pit.Core.Tests.csproj`
- Modify: `.gitignore` (в репозитории уже Unity-шаблон, который игнорирует `*.sln` и `*.csproj`; Unity позже сгенерирует свой `Pit.sln` в корне, поэтому наше решение называется `PitCore.sln`)
- Create: `Core/src/Sim/SimConstants.cs`, `Core/src/Sim/SimRandom.cs`
- Test: `Core.Tests/Sim/SimRandomTests.cs`

**Interfaces:**
- Produces:
  - `static class SimConstants { const int TicksPerSecond = 10; const int GroundItemDespawnTicks = 600; const int BaseMoveIntervalTicks = 4; }`
  - `sealed class SimRandom { SimRandom(ulong seed); ulong State { get; } static SimRandom FromState(ulong state); int NextInt(int minInclusive, int maxExclusive); bool RollPermille(int chancePermille); }`

- [ ] **Step 1: Создать решение.** Репозиторий уже существует (ветка от `main`). `dotnet new sln -n PitCore`; в конец `.gitignore` добавить исключения `!/PitCore.sln`, `!/Core/*.csproj`, `!/Core.Tests/*.csproj` и игнор `/Core/bin/`, `/Core/obj/`, `/Core.Tests/bin/`, `/Core.Tests/obj/`; проверить `git status`, что sln и csproj видны; `Core/Pit.Core.csproj` (classlib, `netstandard2.1`, `LangVersion 9.0`, `Nullable enable`, `TreatWarningsAsErrors true`); `Core.Tests/Pit.Core.Tests.csproj` (`net8.0`, NUnit 3, NUnit3TestAdapter, Microsoft.NET.Test.Sdk, ссылка на Core). Добавить оба в sln.
- [ ] **Step 2: Написать падающие тесты**

```csharp
[Test] public void SameSeed_SameSequence() {
    var a = new SimRandom(42); var b = new SimRandom(42);
    for (int i = 0; i < 100; i++) Assert.That(a.NextInt(0, 1000), Is.EqualTo(b.NextInt(0, 1000)));
}
[Test] public void FromState_ContinuesSequence() {
    var a = new SimRandom(7); a.NextInt(0, 10);
    var b = SimRandom.FromState(a.State);
    Assert.That(b.NextInt(0, 1000), Is.EqualTo(a.NextInt(0, 1000)));
}
[Test] public void NextInt_StaysInRange() {
    var r = new SimRandom(1);
    for (int i = 0; i < 10000; i++) Assert.That(r.NextInt(3, 6), Is.InRange(3, 5));
}
[Test] public void RollPermille_Extremes() {
    var r = new SimRandom(1);
    for (int i = 0; i < 1000; i++) { Assert.That(r.RollPermille(0), Is.False); Assert.That(r.RollPermille(1000), Is.True); }
}
[Test] public void ZeroSeed_StillProducesValues() {
    var r = new SimRandom(0);
    Assert.That(Enumerable.Range(0, 20).Select(_ => r.NextInt(0, 1000)).Distinct().Count(), Is.GreaterThan(1));
}
```

- [ ] **Step 3: Запустить** `dotnet test PitCore.sln` — ожидается FAIL (тип не найден).
- [ ] **Step 4: Реализовать** `SimRandom` как xorshift64*; seed 0 заменять фиксированной ненулевой константой; `NextInt` через остаток от деления 64-битного значения; `RollPermille(c)` = `NextInt(0,1000) < c`.
- [ ] **Step 5: Запустить** `dotnet test PitCore.sln` — PASS.
- [ ] **Step 6: Commit** `feat(core): solution scaffold and deterministic SimRandom`

---

### Task 2: Сетка и поиск пути

**Files:**
- Create: `Core/src/Grid/GridPos.cs`, `GridMap.cs`, `Pathfinder.cs`
- Test: `Core.Tests/Grid/GridMapTests.cs`, `PathfinderTests.cs`

**Interfaces:**
- Produces:
  - `readonly struct GridPos : IEquatable<GridPos> { GridPos(int x, int y); int X; int Y; int DistanceTo(GridPos o) /* Чебышёв */; }` + `==`, `!=`, `GetHashCode`, `ToString` `"(x,y)"`.
  - `sealed class GridMap { GridMap(int width, int height); int Width; int Height; bool InBounds(GridPos p); bool IsWalkable(GridPos p) /* false вне границ */; void SetBlocked(GridPos p, bool blocked); }`
  - `static class Pathfinder { static List<GridPos>? FindPath(GridMap map, GridPos from, GridPos goal, int range, Func<GridPos, bool> isOccupied); }` — путь без стартовой клетки, заканчивается на первой клетке с `DistanceTo(goal) <= range`; пустой список, если старт уже в радиусе; `null`, если недостижимо. 8 направлений, стоимость 10/14, срезать углы между двумя заблокированными клетками нельзя, занятые клетки непроходимы (кроме самой `goal`, если `range == 0`). Ограничение раскрытия: `Width*Height` узлов. Порядок соседей фиксированный: N, NE, E, SE, S, SW, W, NW (для детерминизма).

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void DistanceTo_IsChebyshev() => Assert.That(new GridPos(0,0).DistanceTo(new GridPos(3,5)), Is.EqualTo(5));
[Test] public void OutOfBounds_NotWalkable() => Assert.That(new GridMap(5,5).IsWalkable(new GridPos(5,0)), Is.False);
[Test] public void StraightPath() {
    var p = Pathfinder.FindPath(new GridMap(10,10), new GridPos(0,0), new GridPos(3,0), 0, _ => false);
    Assert.That(p, Is.EqualTo(new[]{ new GridPos(1,0), new GridPos(2,0), new GridPos(3,0) }));
}
[Test] public void DiagonalPath_UsesDiagonals() =>
    Assert.That(Pathfinder.FindPath(new GridMap(10,10), new GridPos(0,0), new GridPos(4,4), 0, _ => false)!.Count, Is.EqualTo(4));
[Test] public void Range_StopsAdjacent() {
    var p = Pathfinder.FindPath(new GridMap(10,10), new GridPos(0,0), new GridPos(5,0), 1, _ => false)!;
    Assert.That(p.Last(), Is.EqualTo(new GridPos(4,0)));
}
[Test] public void AlreadyInRange_EmptyPath() =>
    Assert.That(Pathfinder.FindPath(new GridMap(10,10), new GridPos(0,0), new GridPos(1,1), 1, _ => false), Is.Empty);
[Test] public void WalledOff_ReturnsNull() {
    var m = new GridMap(10,10);
    for (int y = 0; y < 10; y++) m.SetBlocked(new GridPos(5,y), true);
    Assert.That(Pathfinder.FindPath(m, new GridPos(0,0), new GridPos(9,0), 0, _ => false), Is.Null);
}
[Test] public void NoCornerCutting() {
    var m = new GridMap(3,3); m.SetBlocked(new GridPos(1,0), true); m.SetBlocked(new GridPos(0,1), true);
    Assert.That(Pathfinder.FindPath(m, new GridPos(0,0), new GridPos(1,1), 0, _ => false), Is.Null);
}
[Test] public void OccupiedTiles_AreAvoided() {
    var occ = new HashSet<GridPos>{ new GridPos(1,0) };
    var p = Pathfinder.FindPath(new GridMap(3,3), new GridPos(0,0), new GridPos(2,0), 0, occ.Contains)!;
    Assert.That(p, Does.Not.Contain(new GridPos(1,0)));
}
```

- [ ] **Step 2: Запустить** — FAIL.
- [ ] **Step 3: Реализовать** три типа по Interfaces. Открытый список A* — `SortedSet` по (f, порядковый номер вставки) для детерминизма; эвристика октильная (10/14).
- [ ] **Step 4: Запустить** — PASS.
- [ ] **Step 5: Commit** `feat(core): grid and A* pathfinding`

---

### Task 3: Характеристики

**Files:**
- Create: `Core/src/Stats/StatType.cs`, `StatModifier.cs`, `StatBlock.cs`
- Test: `Core.Tests/Stats/StatBlockTests.cs`

**Interfaces:**
- Produces:
  - `enum StatType { MaxHp, Attack, Defense, DebuffResist, AttackSpeed, MoveSpeed }` (AttackSpeed/MoveSpeed — проценты, 100 = норма).
  - `readonly struct StatModifier { StatModifier(StatType stat, int flat, int percent); StatType Stat; int Flat; int Percent; }`
  - `sealed class StatBlock { static StatBlock Compute(IReadOnlyDictionary<StatType,int> baseStats, IEnumerable<StatModifier> modifiers); int Get(StatType s); }` — значение = `(base + Σflat) * (100 + Σpercent) / 100`, целочисленно, не меньше 0; для `AttackSpeed`/`MoveSpeed` не меньше 10; отсутствующий базовый стат = 0, кроме `AttackSpeed`/`MoveSpeed` = 100.

- [ ] **Step 1: Падающие тесты**

```csharp
static Dictionary<StatType,int> B(int atk) => new() { [StatType.Attack] = atk };
[Test] public void FlatThenPercent() =>
    Assert.That(StatBlock.Compute(B(10), new[]{ new StatModifier(StatType.Attack, 10, 0), new StatModifier(StatType.Attack, 0, 50) }).Get(StatType.Attack), Is.EqualTo(30));
[Test] public void MissingSpeed_Defaults100() => Assert.That(StatBlock.Compute(B(1), Array.Empty<StatModifier>()).Get(StatType.MoveSpeed), Is.EqualTo(100));
[Test] public void NeverNegative() =>
    Assert.That(StatBlock.Compute(B(5), new[]{ new StatModifier(StatType.Attack, -50, 0) }).Get(StatType.Attack), Is.EqualTo(0));
[Test] public void SpeedFloor10() =>
    Assert.That(StatBlock.Compute(B(1), new[]{ new StatModifier(StatType.AttackSpeed, 0, -500) }).Get(StatType.AttackSpeed), Is.EqualTo(10));
```

- [ ] **Step 2: Запустить** — FAIL. **Step 3: Реализовать.** **Step 4: Запустить** — PASS.
- [ ] **Step 5: Commit** `feat(core): stat block with flat and percent modifiers`

---

### Task 4: Определения контента и тестовый контент

**Files:**
- Create: `Core/src/Content/ClassDef.cs`, `SkillDef.cs`, `EffectDef.cs`, `EnemyDef.cs`, `ItemDef.cs`, `LootTable.cs`, `LocationDef.cs`, `ContentDb.cs`
- Create: `Core.Tests/TestContent.cs`
- Test: `Core.Tests/Content/ContentDbTests.cs`

**Interfaces:**
- Produces (все определения — `sealed class` с init-свойствами, неизменяемые после создания):
  - `ClassDef { string Id; IReadOnlyDictionary<StatType,int> BaseStats; IReadOnlyDictionary<StatType,int> GrowthPerLevel; string BasicAttackSkillId; IReadOnlyList<string> SkillIds; }`
  - `enum SkillTarget { Self, Enemy, Ally, Group }`
  - `SkillDef { string Id; SkillTarget Target; int Range; int CooldownTicks; int DamagePercent; string? EffectId; int EffectChancePermille = 1000; }`
  - `EffectDef { string Id; bool IsDebuff; int DurationTicks; IReadOnlyList<StatModifier> Modifiers; int DamagePerSecond; }`
  - `EnemyDef { string Id; IReadOnlyDictionary<StatType,int> Stats; string BasicAttackSkillId; IReadOnlyList<string> SkillIds; int XpReward; int GoldMin; int GoldMax; string? LootTableId; int AggroRange; }`
  - `enum ItemKind { Resource, Equipment, Consumable }`; `ItemDef { string Id; ItemKind Kind; int MaxStack; }` (для `Equipment` MaxStack всегда 1)
  - `LootEntry { string ItemId; int ChancePermille; int Min; int Max; }`; `LootTable { string Id; IReadOnlyList<LootEntry> Entries; }`
  - `SpawnPointDef { GridPos Pos; string EnemyId; int RespawnTicks; }`; `LocationDef { string Id; int Width; int Height; IReadOnlyList<GridPos> Blocked; IReadOnlyList<SpawnPointDef> Spawns; GridPos Entry; }`
  - `sealed class ContentDb { void Add(ClassDef|SkillDef|EffectDef|EnemyDef|ItemDef|LootTable|LocationDef) /* перегрузки */; ClassDef Class(string id); SkillDef Skill(string id); EffectDef Effect(string id); EnemyDef Enemy(string id); ItemDef Item(string id); LootTable Loot(string id); LocationDef Location(string id); }` — неизвестный id → `KeyNotFoundException` с id в тексте; повторный id → `ArgumentException`.
- `TestContent.Create(): ContentDb` (используется всеми следующими тестами) — ровно это:
  - класс `warrior`: MaxHp 100, Attack 12, Defense 4; рост за уровень MaxHp +10, Attack +2, Defense +1; базовая атака `slash`; умения `slash`, `battle_cry`.
  - `slash`: Enemy, Range 1, Cooldown 10, DamagePercent 100. `battle_cry`: Group, Range 0, Cooldown 150, DamagePercent 0, Effect `battle_cry_fx`.
  - эффект `battle_cry_fx`: бафф, 100 тиков, Attack +20%. эффект `poison`: дебаф, 50 тиков, DamagePerSecond 3.
  - враг `rat`: MaxHp 30, Attack 6, Defense 0; атака `bite` (Enemy, Range 1, Cooldown 12, 100%); XP 20; золото 1–3; лут `rat_loot`; AggroRange 5.
  - враг `rat_king`: MaxHp 120, Attack 10, Defense 2; атака `bite`; умения `poison_bite` (Enemy, Range 1, Cooldown 50, 50%, Effect `poison`, шанс 500); XP 100; золото 10–20; лут `rat_loot`; AggroRange 6.
  - предметы `rat_tail` (Resource, MaxStack 99), `rusty_sword` (Equipment, 1). лут `rat_loot`: `rat_tail` 1000‰ ×1–1, `rusty_sword` 100‰ ×1–1.
  - локация `field`: 20×20, без препятствий, спавн `rat` в (10,10) респаун 100, вход (1,1). локация `cellar`: 12×12, спавн `rat_king` в (6,6) респаун 300, вход (1,1).

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void Lookup_ReturnsDef() => Assert.That(TestContent.Create().Enemy("rat").XpReward, Is.EqualTo(20));
[Test] public void UnknownId_Throws() => Assert.That(() => TestContent.Create().Skill("nope"), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("nope"));
[Test] public void DuplicateId_Throws() { var db = TestContent.Create(); Assert.That(() => db.Add(db.Item("rat_tail")), Throws.ArgumentException); }
```

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): content definitions and ContentDb`

---

### Task 5: Контейнер со слотами и стопками

**Files:**
- Create: `Core/src/Items/ItemStack.cs`, `Container.cs`
- Test: `Core.Tests/Items/ContainerTests.cs`

**Interfaces:**
- Produces:
  - `sealed class ItemStack { string ItemId; int Count; }` (изменяемый Count)
  - `sealed class Container { Container(int slotCount); int SlotCount; ItemStack? this[int slot] { get; } int TryAdd(ItemDef def, int count) /* сколько положено */; bool CanAcceptAny(ItemDef def); int CountOf(string itemId); }` — `TryAdd` сначала докладывает в существующие стопки того же предмета (по возрастанию индекса слота) до `MaxStack`, затем занимает пустые слоты по возрастанию. Перемещение между слотами и контейнерами — в плане 2.

- [ ] **Step 1: Падающие тесты**

```csharp
static readonly ItemDef Tail = new() { Id = "rat_tail", Kind = ItemKind.Resource, MaxStack = 99 };
static readonly ItemDef Sword = new() { Id = "rusty_sword", Kind = ItemKind.Equipment, MaxStack = 1 };
[Test] public void Resources_StackInOneSlot() { var c = new Container(3); c.TryAdd(Tail, 5); c.TryAdd(Tail, 7);
    Assert.That(c[0]!.Count, Is.EqualTo(12)); Assert.That(c[1], Is.Null); }
[Test] public void Equipment_OnePerSlot() { var c = new Container(3); Assert.That(c.TryAdd(Sword, 2), Is.EqualTo(2)); Assert.That(c[1]!.ItemId, Is.EqualTo("rusty_sword")); }
[Test] public void Full_ReturnsPartial() { var c = new Container(1); Assert.That(c.TryAdd(Sword, 2), Is.EqualTo(1)); }
[Test] public void Full_ButExistingStack_StillAccepts() { var c = new Container(1); c.TryAdd(Tail, 1);
    Assert.That(c.CanAcceptAny(Tail), Is.True); Assert.That(c.CanAcceptAny(Sword), Is.False); Assert.That(c.TryAdd(Tail, 3), Is.EqualTo(3)); }
[Test] public void StackOverflow_SpillsToNextSlot() { var c = new Container(2); c.TryAdd(Tail, 98); c.TryAdd(Tail, 5);
    Assert.That(c[0]!.Count, Is.EqualTo(99)); Assert.That(c[1]!.Count, Is.EqualTo(4)); }
```

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): slot container with resource stacking`

---

### Task 6: Персонаж, панель умений, уровни

**Files:**
- Create: `Core/src/Characters/Character.cs`, `SkillBar.cs`, `Leveling.cs`, `Core/src/Units/ControlMode.cs`
- Test: `Core.Tests/Characters/LevelingTests.cs`, `SkillBarTests.cs`

**Interfaces:**
- Consumes: `ClassDef`, `Container`, `StatBlock`, `StatModifier`.
- Produces:
  - `enum ControlMode { Manual, Auto }`
  - `sealed class SkillBar { const int SlotCount = 8; string? SkillAt(int slot); bool IsLooped(int slot); void Set(int slot, string? skillId); void SetLooped(int slot, bool looped); IEnumerable<string> LoopedSkillsInOrder(); }` — пустой слот не может быть зациклен (SetLooped игнорируется); `Set(slot, null)` сбрасывает цикл.
  - `sealed class Character { int Id; string Name; string ClassId; int Level = 1; long Xp; Container Inventory /* 20 слотов */; SkillBar SkillBar; ControlMode Mode = ControlMode.Auto; }`
  - `static class Leveling { const int InventorySlots = 20; static long XpToNext(int level) /* 50 * level * (level+1) */; static int AddXp(Character c, long amount) /* возвращает число полученных уровней */; static StatBlock ComputeStats(ClassDef cls, int level, IEnumerable<StatModifier> extra); }` — базовые = `BaseStats + GrowthPerLevel * (level-1)`. Максимального уровня нет. Новый персонаж: на панели слот 0 = базовая атака класса (зациклена), далее остальные `SkillIds` класса по порядку (не зациклены).

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void XpCurve() { Assert.That(Leveling.XpToNext(1), Is.EqualTo(100)); Assert.That(Leveling.XpToNext(2), Is.EqualTo(300)); }
[Test] public void AddXp_MultipleLevels() { var c = NewWarrior(); Assert.That(Leveling.AddXp(c, 450), Is.EqualTo(2));
    Assert.That(c.Level, Is.EqualTo(3)); Assert.That(c.Xp, Is.EqualTo(50)); }
[Test] public void Stats_GrowWithLevel() { var db = TestContent.Create();
    Assert.That(Leveling.ComputeStats(db.Class("warrior"), 3, Array.Empty<StatModifier>()).Get(StatType.MaxHp), Is.EqualTo(120)); }
[Test] public void EmptySlot_CannotLoop() { var b = new SkillBar(); b.SetLooped(3, true); Assert.That(b.IsLooped(3), Is.False); }
[Test] public void LoopedInOrder() { var b = new SkillBar(); b.Set(0,"a"); b.Set(2,"c"); b.Set(1,"b");
    b.SetLooped(2,true); b.SetLooped(0,true); Assert.That(b.LoopedSkillsInOrder(), Is.EqualTo(new[]{"a","c"})); }
```

(`NewWarrior()` — хелпер в тесте: `new Character { Id = 1, Name = "T", ClassId = "warrior" }`.) Создание персонажа с заполненной панелью — `GameWorld.Hire` в Task 11.

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): character, skill bar and leveling`

---

### Task 7: Юниты и эффекты (бафы/дебафы)

**Files:**
- Create: `Core/src/Units/Unit.cs`, `Team.cs`, `UnitAction.cs`, `Core/src/Effects/ActiveEffect.cs`, `EffectSystem.cs`
- Test: `Core.Tests/Effects/EffectSystemTests.cs`

**Interfaces:**
- Consumes: `StatBlock`, `EffectDef`, `Character`, `EnemyDef`, `SimRandom`.
- Produces:
  - `enum Team { Players, Enemies }`
  - `sealed class ActiveEffect { string EffectId; int SourceUnitId; int RemainingTicks; }`
  - `sealed class Unit { int Id; Team Team; GridPos Pos; int Hp; bool IsDead => Hp <= 0; Character? Character; EnemyDef? Enemy; int? GroupId; GridPos Home /* точка спавна или вход */; List<ActiveEffect> Effects; Dictionary<string,int> ReadyAtTick /* кулдауны */; int NextMoveTick; GridPos? MoveTarget /* ручная команда */; int? TargetUnitId; int LastDamagedBy; StatBlock Stats; }`
  - `static class EffectSystem { static bool TryApply(Unit target, EffectDef fx, SkillDef skill, int sourceUnitId, SimRandom rng); static void Tick(Unit u, ContentDb db, int tick); static IEnumerable<StatModifier> Modifiers(Unit u, ContentDb db); }`
    - `TryApply`: для дебафа шанс = `skill.EffectChancePermille * 100 / (100 + target.Stats.Get(DebuffResist))`, ролл через `rng`; бафф всегда проходит, ГСЧ не трогается. Повторное наложение того же эффекта обновляет `RemainingTicks` и `SourceUnitId`, не создаёт второй экземпляр.
    - `Tick`: если `tick % TicksPerSecond == 0` и у эффекта `DamagePerSecond > 0` — снять столько HP и записать `LastDamagedBy = SourceUnitId`; затем уменьшить `RemainingTicks`, удалить истёкшие.
  - Пересчёт `Unit.Stats` (класс/враг + модификаторы эффектов) — `Location.RecomputeStats(Unit)` в Task 9; в этой задаче тесты выставляют `Stats` напрямую. HP не превышает новый MaxHp после истечения баффа.

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void Buff_AlwaysApplies() { var (u, db) = Target(resist: 1000);
    Assert.That(EffectSystem.TryApply(u, db.Effect("battle_cry_fx"), db.Skill("battle_cry"), 9, new SimRandom(1)), Is.True); }
[Test] public void Debuff_ResistLowersRate() {
    int Hits(int resist) { var (u, db) = Target(resist); var r = new SimRandom(5); int n = 0;
        for (int i = 0; i < 2000; i++) { u.Effects.Clear(); if (EffectSystem.TryApply(u, db.Effect("poison"), db.Skill("poison_bite"), 9, r)) n++; } return n; }
    Assert.That(Hits(0), Is.InRange(900, 1100));   // 500‰
    Assert.That(Hits(100), Is.InRange(400, 600));  // 250‰
}
[Test] public void Reapply_RefreshesNotStacks() { var (u, db) = Target(0); var fx = db.Effect("battle_cry_fx"); var sk = db.Skill("battle_cry");
    EffectSystem.TryApply(u, fx, sk, 1, new SimRandom(1)); u.Effects[0].RemainingTicks = 3;
    EffectSystem.TryApply(u, fx, sk, 2, new SimRandom(1));
    Assert.That(u.Effects.Count, Is.EqualTo(1)); Assert.That(u.Effects[0].RemainingTicks, Is.EqualTo(100)); Assert.That(u.Effects[0].SourceUnitId, Is.EqualTo(2)); }
[Test] public void Poison_DamagesOncePerSecond_ThenExpires() { var (u, db) = Target(0); u.Hp = 100;
    u.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = 7, RemainingTicks = 50 });
    for (int t = 1; t <= 60; t++) EffectSystem.Tick(u, db, t);
    Assert.That(u.Hp, Is.EqualTo(85)); Assert.That(u.Effects, Is.Empty); Assert.That(u.LastDamagedBy, Is.EqualTo(7)); }
```

(`Target(resist)` — хелпер: юнит с `Stats` из `StatBlock.Compute` с `DebuffResist = resist`, и `TestContent.Create()`.)

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): units and buff/debuff effects`

---

### Task 8: Правила боя и применение умений

**Files:**
- Create: `Core/src/Combat/CombatRules.cs`, `SkillSystem.cs`
- Test: `Core.Tests/Combat/SkillSystemTests.cs`

**Interfaces:**
- Consumes: `Unit`, `SkillDef`, `EffectSystem`, `ContentDb`, `SimRandom`.
- Produces:
  - `static class CombatRules { static int Damage(int attack, int damagePercent, int defense) /* max(1, attack*pct/100 - defense); 0 если pct == 0 */; static int CooldownTicks(SkillDef s, bool isBasicAttack, int attackSpeed) /* базовая атака: Cooldown*100/attackSpeed, иначе Cooldown */; static int MoveIntervalTicks(int moveSpeed) /* BaseMoveIntervalTicks*100/moveSpeed, не меньше 1 */; }`
  - `enum SkillUseResult { Used, OnCooldown, OutOfRange, InvalidTarget }`
  - `static class SkillSystem { static SkillUseResult TryUse(Unit user, SkillDef skill, Unit? target, IReadOnlyList<Unit> allies, ContentDb db, SimRandom rng, int tick, bool isBasicAttack); }`
    - `Self`: цель = user. `Enemy`: target живой, другой команды, `DistanceTo <= Range`. `Ally`: живой, той же команды. `Group`: все живые `allies` с тем же `GroupId`, что у user (для врагов — только user). Урон наносится, `LastDamagedBy = user.Id`. Эффект применяется к каждой цели через `EffectSystem.TryApply`. При `Used` записывается `ReadyAtTick[skill.Id] = tick + CooldownTicks(...)`.

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void Damage_FloorsAtOne() => Assert.That(CombatRules.Damage(5, 100, 50), Is.EqualTo(1));
[Test] public void Damage_Percent() => Assert.That(CombatRules.Damage(20, 50, 4), Is.EqualTo(6));
[Test] public void AttackSpeed_ShortensBasicCooldown() => Assert.That(CombatRules.CooldownTicks(Slash, true, 200), Is.EqualTo(5));
[Test] public void Slash_HitsAdjacentEnemy() { var (w, rat, db) = Duel(distance: 1);
    Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[]{w}, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.Used));
    Assert.That(rat.Hp, Is.EqualTo(30 - 12)); Assert.That(rat.LastDamagedBy, Is.EqualTo(w.Id)); }
[Test] public void OutOfRange() { var (w, rat, db) = Duel(distance: 2);
    Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[]{w}, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.OutOfRange)); }
[Test] public void Cooldown_Blocks() { var (w, rat, db) = Duel(1); var s = db.Skill("slash");
    SkillSystem.TryUse(w, s, rat, new[]{w}, db, new SimRandom(1), 0, true);
    Assert.That(SkillSystem.TryUse(w, s, rat, new[]{w}, db, new SimRandom(1), 9, true), Is.EqualTo(SkillUseResult.OnCooldown));
    Assert.That(SkillSystem.TryUse(w, s, rat, new[]{w}, db, new SimRandom(1), 10, true), Is.EqualTo(SkillUseResult.Used)); }
[Test] public void GroupBuff_OnlySameGroup() { /* w1,w2 в группе 1, w3 в группе 2 */
    var (w1, w2, w3, db) = ThreeWarriors();
    SkillSystem.TryUse(w1, db.Skill("battle_cry"), null, new[]{w1,w2,w3}, db, new SimRandom(1), 0, false);
    Assert.That(w2.Effects.Select(e => e.EffectId), Does.Contain("battle_cry_fx")); Assert.That(w3.Effects, Is.Empty); }
[Test] public void DeadTarget_Invalid() { var (w, rat, db) = Duel(1); rat.Hp = 0;
    Assert.That(SkillSystem.TryUse(w, db.Skill("slash"), rat, new[]{w}, db, new SimRandom(1), 0, true), Is.EqualTo(SkillUseResult.InvalidTarget)); }
```

(`Duel`, `ThreeWarriors` — хелперы теста, собирают юниты со статами уровня 1 из `TestContent`.)

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): combat rules and skill use`

---

### Task 9: Локация (спавн, движение, лут на земле, смерти)

**Files:**
- Create: `Core/src/World/Location.cs`, `SpawnPoint.cs`, `GroundItem.cs`, `SimEvent.cs`
- Test: `Core.Tests/World/LocationTests.cs`

**Interfaces:**
- Consumes: всё выше.
- Produces:
  - `sealed class GroundItem { int Id; string ItemId; int Count; GridPos Pos; int DespawnAtTick; }`
  - `abstract record SimEvent; sealed record UnitKilled(int VictimUnitId, int KillerUnitId, string? EnemyId, int? VictimCharacterId, GridPos Pos) : SimEvent;`
  - `sealed class SpawnPoint { SpawnPointDef Def; int? AliveUnitId; int RespawnAtTick; }`
  - `sealed class Location {`
    - `Location(LocationDef def, ContentDb db, SimRandom rng, Func<int> nextUnitId);`
    - `string Id; GridMap Map; IReadOnlyList<Unit> Units /* по Id */; IReadOnlyList<GroundItem> GroundItems;`
    - `Unit AddCharacter(Character c, int groupId, int tick)` — ставит на ближайшую свободную клетку к `Def.Entry` (поиск кольцами по Чебышёву, порядок как у соседей в Pathfinder), полный HP, `Home = Entry`.
    - `void RemoveUnit(int unitId);`
    - `void RecomputeStats(Unit u)` — класс+уровень (через `Leveling.ComputeStats`) или `EnemyDef.Stats`, плюс `EffectSystem.Modifiers`; HP обрезается до MaxHp.
    - `void DropLoot(EnemyDef e, GridPos pos, int tick)` — каждая запись таблицы роллится по `ChancePermille`, количество `NextInt(Min, Max+1)`, `DespawnAtTick = tick + GroundItemDespawnTicks`.
    - `bool TryStep(Unit u, GridPos goal, int range, int tick)` — один шаг по `Pathfinder` с учётом занятых клеток, если `tick >= u.NextMoveTick`; ставит `NextMoveTick = tick + MoveIntervalTicks`. Возвращает false, если пути нет.
    - `void Tick(int tick, Func<Unit, bool> isManual, List<SimEvent> events)` — порядок за тик: (1) спавн врагов, у которых `tick >= RespawnAtTick` и нет живого юнита; (2) `EffectSystem.Tick` + `RecomputeStats` всем юнитам; (3) ИИ/команды всех живых юнитов по возрастанию Id (Task 10 подключает сюда `EnemyAI`/`CharacterAI`; в этой задаче — пустой хук `Action<Unit,int>? Think`); (4) мёртвые: событие `UnitKilled` (killer = `LastDamagedBy`), удаление юнита, для врага — `DropLoot` и `RespawnAtTick = tick + RespawnTicks`; (5) удаление предметов с `DespawnAtTick <= tick`.
  - `}`
  - При создании все точки спавна имеют `RespawnAtTick = 0` (враги появляются на первом тике).

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void EnemySpawnsOnFirstTick() { var loc = Field(); loc.Tick(0, _ => false, new());
    Assert.That(loc.Units.Single().Enemy!.Id, Is.EqualTo("rat")); Assert.That(loc.Units.Single().Pos, Is.EqualTo(new GridPos(10,10))); }
[Test] public void DeadEnemy_EmitsEvent_DropsLoot_Respawns() { var loc = Field(); var ev = new List<SimEvent>();
    loc.Tick(0, _ => false, ev); var rat = loc.Units.Single(); rat.Hp = 0; rat.LastDamagedBy = 77;
    loc.Tick(1, _ => false, ev);
    Assert.That(ev.OfType<UnitKilled>().Single().KillerUnitId, Is.EqualTo(77));
    Assert.That(loc.GroundItems.Any(g => g.ItemId == "rat_tail"), Is.True);
    Assert.That(loc.Units, Is.Empty);
    for (int t = 2; t <= 101; t++) loc.Tick(t, _ => false, ev);
    Assert.That(loc.Units.Count, Is.EqualTo(1)); }
[Test] public void GroundItem_DespawnsAfter600() { var loc = Field(); loc.DropLoot(Db.Enemy("rat"), new GridPos(3,3), 0);
    loc.Tick(599, _ => false, new()); Assert.That(loc.GroundItems, Is.Not.Empty);
    loc.Tick(600, _ => false, new()); Assert.That(loc.GroundItems, Is.Empty); }
[Test] public void AddCharacter_AvoidsOccupiedEntry() { var loc = Field();
    var a = loc.AddCharacter(W(1), 1, 0); var b = loc.AddCharacter(W(2), 1, 0);
    Assert.That(a.Pos, Is.EqualTo(new GridPos(1,1))); Assert.That(b.Pos, Is.Not.EqualTo(a.Pos)); }
[Test] public void TryStep_RespectsMoveInterval() { var loc = Field(); var u = loc.AddCharacter(W(1), 1, 0);
    Assert.That(loc.TryStep(u, new GridPos(5,1), 0, 0), Is.True); var p = u.Pos;
    loc.TryStep(u, new GridPos(5,1), 0, 3); Assert.That(u.Pos, Is.EqualTo(p));
    loc.TryStep(u, new GridPos(5,1), 0, 4); Assert.That(u.Pos, Is.Not.EqualTo(p)); }
```

(`Field()` — `new Location(Db.Location("field"), Db, new SimRandom(1), counter)`; `W(id)` — воин 1 уровня.)

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): location ticking, spawns, ground items`

---

### Task 10: ИИ врагов и персонажей, ручные команды, подбор лута

**Files:**
- Create: `Core/src/AI/EnemyAI.cs`, `CharacterAI.cs`
- Modify: `Core/src/World/Location.cs` (вызов ИИ в шаге 3 тика, подбор лута)
- Test: `Core.Tests/AI/EnemyAITests.cs`, `CharacterAITests.cs`

**Interfaces:**
- Consumes: `Location`, `SkillSystem`, `Container`, `Pathfinder`.
- Produces:
  - `static class EnemyAI { static void Think(Unit u, Location loc, int tick); }` — цель = ближайший живой юнит игроков в пределах `AggroRange` от врага (ничья — меньший Id); есть цель: сначала зацикленные/прочие умения из `EnemyDef.SkillIds` по порядку, если готовы и цель в радиусе; иначе базовая атака; вне радиуса — шаг к цели. Нет цели: шаг к `Home`.
  - `static class CharacterAI { const int LootSafeRadius = 5; static void ThinkAuto(Unit u, Location loc, int tick); static void ThinkManual(Unit u, Location loc, int tick); }`
    - `ThinkAuto`: (1) зацикленные умения панели по порядку (кроме базовой атаки): `Self`/`Group`-бафф — если эффекта ещё нет у себя; `Ally` — на союзника группы без этого эффекта; `Enemy` — на текущую цель в радиусе. (2) Если врагов в радиусе `LootSafeRadius` нет и на земле есть предмет, который `Inventory.CanAcceptAny`, — идти к ближайшему такому. (3) Иначе цель = ближайший живой враг в локации, достижимый по пути; базовая атака в радиусе, иначе шаг. Недостижимых врагов пропускать (не ронять исключение). (4) Нет целей — стоять.
    - `ThinkManual`: если есть `MoveTarget` — шаг к нему, по достижении сбросить; если есть `TargetUnitId` — идти к цели и бить базовой атакой; без команд — базовая атака по врагу в радиусе базовой атаки, без движения.
  - Подбор: в конце шага 3 `Location.Tick` каждый живой персонаж на клетке с предметом выполняет `Inventory.TryAdd`; остаток остаётся на земле (тот же `DespawnAtTick`).
  - `Location.Tick` вызывает: враги → `EnemyAI.Think`; персонажи → `isManual(u) ? ThinkManual : ThinkAuto`.

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void AutoWarrior_KillsRat_AndPicksUpTail() { var (loc, w) = FieldWithWarrior(ControlMode.Auto);
    RunTicks(loc, 0, 600, manual: false);
    Assert.That(w.Character!.Inventory.CountOf("rat_tail"), Is.GreaterThanOrEqualTo(1)); }
[Test] public void Rat_IgnoresWarriorOutsideAggro() { var (loc, w) = FieldWithWarrior(ControlMode.Manual);
    RunTicks(loc, 0, 50, manual: true); Assert.That(loc.Units.Single(u => u.Enemy != null).Pos, Is.EqualTo(new GridPos(10,10))); }
[Test] public void ManualIdle_DoesNotMove_ButRetaliates() { /* крыса рядом с ручным воином */
    var (loc, w) = FieldWithWarrior(ControlMode.Manual, warriorAt: new GridPos(9,10)); var start = w.Pos;
    RunTicks(loc, 0, 200, manual: true);
    Assert.That(w.Pos, Is.EqualTo(start)); Assert.That(loc.Units.Any(u => u.Enemy != null && u.Hp < 30) || KilledAny(loc), Is.True); }
[Test] public void ManualMoveCommand_ReachesTile() { var (loc, w) = FieldWithWarrior(ControlMode.Manual);
    w.MoveTarget = new GridPos(1,6); RunTicks(loc, 0, 40, manual: true); Assert.That(w.Pos, Is.EqualTo(new GridPos(1,6))); }
[Test] public void GroupBuff_UsedWhenLooped() { var (loc, w) = FieldWithWarrior(ControlMode.Auto);
    w.Character!.SkillBar.SetLooped(1, true); RunTicks(loc, 0, 2, manual: false);
    Assert.That(w.Effects.Select(e => e.EffectId), Does.Contain("battle_cry_fx")); }
[Test] public void UnreachableEnemy_UnitIdlesWithoutException() { /* крыса огорожена стеной */
    var (loc, w) = FieldWithWarrior(ControlMode.Auto, wallAroundRat: true);
    Assert.DoesNotThrow(() => RunTicks(loc, 0, 300, manual: false)); }
[Test] public void FullInventory_StacksResource_LeavesEquipment_ThenDespawns() {
    var (loc, w) = FieldWithWarrior(ControlMode.Auto, killRats: false);
    var inv = w.Character!.Inventory; inv.TryAdd(Db.Item("rat_tail"), 1); inv.TryAdd(Db.Item("rusty_sword"), Leveling.InventorySlots - 1);
    loc.PlaceGroundItem("rat_tail", 2, w.Pos, 0); loc.PlaceGroundItem("rusty_sword", 1, w.Pos, 0);
    loc.Tick(1, _ => false, new());
    Assert.That(inv.CountOf("rat_tail"), Is.EqualTo(3));
    Assert.That(loc.GroundItems.Single().ItemId, Is.EqualTo("rusty_sword"));
    RunTicks(loc, 2, 600, manual: false); Assert.That(loc.GroundItems, Is.Empty); }
```

Хелперы теста: `FieldWithWarrior(mode, warriorAt?, wallAroundRat?, killRats = true)` (`killRats: false` — без точки спавна), `RunTicks(loc, from, to, manual)`, `KilledAny`. Для теста инвентаря добавить в `Location` метод `GroundItem PlaceGroundItem(string itemId, int count, GridPos pos, int tick)` (публичный, используется и `DropLoot`).

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): enemy and character AI, manual commands, loot pickup`

---

### Task 11: Мир, группы, пул, опыт и золото

**Files:**
- Create: `Core/src/World/Group.cs`, `GameWorld.cs`
- Test: `Core.Tests/World/GameWorldTests.cs`

**Interfaces:**
- Consumes: `Location`, `Character`, `Leveling`, `SimRandom`, `UnitKilled`.
- Produces:
  - `sealed class Group { int Id; List<int> CharacterIds; string? LocationId; }`
  - `sealed class GameWorld {`
    - `GameWorld(ContentDb db, ulong seed, int maxActiveCharacters = 4);`
    - `int Tick { get; } long Gold { get; } IReadOnlyList<Character> Roster; IReadOnlyList<Group> Groups; int? ObservedGroupId { get; set; }`
    - `Character Hire(string name, string classId)` — без цены (цена — план 2); заполняет панель по правилу Task 6.
    - `Group CreateGroup(IEnumerable<int> characterIds)` — `InvalidOperationException`, если персонаж уже в группе или суммарно в группах станет больше `maxActiveCharacters`.
    - `void Disband(int groupId)` — только если группа не в локации.
    - `void SendGroup(int groupId, string locationId)` — мгновенно; создаёт `Location` по требованию (один экземпляр на id), добавляет юниты. Группа в локации не может быть отправлена в другую без `RecallGroup`.
    - `void RecallGroup(int groupId)` — убирает юнитов, `LocationId = null`.
    - `void IssueMove(int characterId, GridPos target); void IssueAttack(int characterId, int targetUnitId);` — действуют, только если группа персонажа наблюдаемая и персонаж в `Manual`.
    - `Location? GetLocation(string id); Unit? FindUnit(int characterId);`
    - `string StateHash()` — детерминированная строка: тик, золото, по каждому персонажу (уровень, опыт, инвентарь), по каждой локации (юниты: Id, позиция, HP; предметы на земле).
    - `void Advance()` — `Tick++`; все созданные локации по возрастанию id: `loc.Tick(Tick, isManual, events)` где `isManual(u) = u.Character?.Mode == Manual && u.GroupId == ObservedGroupId`; затем обработка событий.
  - `}`
  - Обработка `UnitKilled`: (а) жертва — враг, убийца — персонаж: золото `NextInt(GoldMin, GoldMax+1)` в общий `Gold`; опыт `XpReward` поровну между живыми членами группы убийцы в этой же локации (целочисленно; остаток — участнику с наименьшим Id); (б) жертва — персонаж: убрать из группы (`CharacterIds`), персонаж остаётся в `Roster` с прежними уровнем/опытом/инвентарём; группа без участников получает `LocationId = null`.
  - Один `SimRandom` на мир, передаётся во все локации; id юнитов — общий счётчик мира.

- [ ] **Step 1: Падающие тесты**

```csharp
[Test] public void ActiveLimit_Enforced() { var w = World(); var ids = Enumerable.Range(0,5).Select(i => w.Hire($"c{i}", "warrior").Id).ToList();
    w.CreateGroup(ids.Take(3)); Assert.That(() => w.CreateGroup(ids.Skip(3)), Throws.InvalidOperationException); }
[Test] public void CharacterInTwoGroups_Rejected() { var w = World(); var a = w.Hire("a","warrior").Id; w.CreateGroup(new[]{a});
    Assert.That(() => w.CreateGroup(new[]{a}), Throws.InvalidOperationException); }
[Test] public void KillGivesGoldAndXp() { var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field");
    for (int i = 0; i < 600; i++) w.Advance();
    Assert.That(w.Gold, Is.GreaterThan(0)); Assert.That(c.Xp + (c.Level - 1) * 100, Is.GreaterThan(0)); }
[Test] public void XpSplitEqually() { var w = World(); var a = w.Hire("a","warrior"); var b = w.Hire("b","warrior");
    var g = w.CreateGroup(new[]{a.Id, b.Id}); w.SendGroup(g.Id, "field");
    RunUntilFirstKill(w); Assert.That(a.Xp + b.Xp, Is.EqualTo(20)); Assert.That(a.Xp, Is.EqualTo(10)); }
[Test] public void TwoGroupsSameLocation_XpOnlyToKillersGroup() { var w = World();
    var g1 = Solo(w, out var c1); var g2 = Solo(w, out var c2); w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "field");
    var killer = RunUntilFirstKill(w);
    var other = killer == c1.Id ? c2 : c1; Assert.That(other.Xp, Is.EqualTo(0)); }
[Test] public void AllMembersDie_GroupEmptied_LocationKeepsTicking() { var w = World(); var g = Solo(w, out var c);
    w.SendGroup(g.Id, "cellar"); w.FindUnit(c.Id)!.Hp = 1;
    for (int i = 0; i < 300 && g.CharacterIds.Count > 0; i++) w.Advance();
    Assert.That(g.CharacterIds, Is.Empty); Assert.That(g.LocationId, Is.Null); Assert.That(w.Roster, Does.Contain(c));
    Assert.DoesNotThrow(() => { for (int i = 0; i < 100; i++) w.Advance(); }); }
[Test] public void DotKill_CreditsEffectSource() { /* враг с 1 HP и ядом от персонажа; персонаж далеко */
    var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field"); w.Advance();
    var rat = w.GetLocation("field")!.Units.First(u => u.Enemy != null); var me = w.FindUnit(c.Id)!;
    rat.Hp = 1; rat.Effects.Add(new ActiveEffect { EffectId = "poison", SourceUnitId = me.Id, RemainingTicks = 50 });
    for (int i = 0; i < 20; i++) w.Advance();
    Assert.That(c.Xp + (c.Level - 1) * 100, Is.GreaterThanOrEqualTo(20)); }
[Test] public void Recall_RemovesUnits_KeepsGroup() { var w = World(); var g = Solo(w, out var c); w.SendGroup(g.Id, "field");
    w.RecallGroup(g.Id); Assert.That(w.FindUnit(c.Id), Is.Null); Assert.That(g.CharacterIds, Does.Contain(c.Id)); }
[Test] public void ManualCommand_IgnoredWhenNotObserved() { var w = World(); var g = Solo(w, out var c); c.Mode = ControlMode.Manual;
    w.SendGroup(g.Id, "field"); w.ObservedGroupId = null; w.IssueMove(c.Id, new GridPos(1,8));
    Assert.That(w.FindUnit(c.Id)!.MoveTarget, Is.Null); }
```

(`World()` = `new GameWorld(TestContent.Create(), 123)`; `Solo` — нанять воина и создать группу из него; `RunUntilFirstKill` — `Advance` до первого убийства врага, возвращает id персонажа-убийцы; для этого `GameWorld` публикует `IReadOnlyList<SimEvent> LastTickEvents`.)

- [ ] **Step 2: FAIL. Step 3: Реализовать. Step 4: PASS.**
- [ ] **Step 5: Commit** `feat(core): game world, groups, roster, xp and gold`

---

### Task 12: Сквозной прогон и детерминизм

**Files:**
- Test: `Core.Tests/Integration/MultiGroupRunTests.cs`

**Interfaces:**
- Consumes: `GameWorld` (Task 11).

- [ ] **Step 1: Написать тесты**

```csharp
[Test] public void TwoGroupsInTwoLocations_BothProgress() {
    var w = new GameWorld(TestContent.Create(), 99);
    var a = w.Hire("a","warrior"); var b = w.Hire("b","warrior"); var c = w.Hire("c","warrior");
    var g1 = w.CreateGroup(new[]{a.Id}); var g2 = w.CreateGroup(new[]{b.Id, c.Id});
    w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "cellar"); w.ObservedGroupId = g1.Id;
    for (int i = 0; i < 6000; i++) w.Advance();   // 10 минут игрового времени
    Assert.That(TotalXp(a), Is.GreaterThan(0));
    Assert.That(TotalXp(b) + TotalXp(c), Is.GreaterThan(0));
}
[Test] public void ObservedGroup_DoesNotChangeOutcome_WhenAllAuto() {
    string Run(int? observeIndex) {
        var w = new GameWorld(TestContent.Create(), 2024);
        var g1 = w.CreateGroup(new[]{ w.Hire("a","warrior").Id }); var g2 = w.CreateGroup(new[]{ w.Hire("b","warrior").Id });
        w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "cellar");
        for (int i = 0; i < 3000; i++) { w.ObservedGroupId = (i / 500 % 2 == 0) ? g1.Id : g2.Id; if (observeIndex == null) w.ObservedGroupId = null; w.Advance(); }
        return w.StateHash();
    }
    Assert.That(Run(0), Is.EqualTo(Run(null)));
}
[Test] public void UnobservedManual_BehavesAsAuto() {
    string Run(ControlMode mode) {
        var w = new GameWorld(TestContent.Create(), 7);
        var ch = w.Hire("a","warrior"); ch.Mode = mode; var g = w.CreateGroup(new[]{ ch.Id });
        w.SendGroup(g.Id, "field"); w.ObservedGroupId = null;
        for (int i = 0; i < 2000; i++) w.Advance();
        return w.StateHash();
    }
    Assert.That(Run(ControlMode.Manual), Is.EqualTo(Run(ControlMode.Auto)));
}
[Test] public void SameSeed_SameResult() =>
    Assert.That(RunSeed(5), Is.EqualTo(RunSeed(5)));
```

(`TotalXp(c)` = сумма `XpToNext` за пройденные уровни + `c.Xp`; `RunSeed` — как первый тест, возвращает `StateHash()`.)

- [ ] **Step 2: Запустить** `dotnet test PitCore.sln` — все тесты PASS. Если падает, чинить причину в соответствующей задаче, а не тест.
- [ ] **Step 3: Commit** `test(core): multi-group integration and determinism`

---

## Дорожная карта следующих планов (пишутся после завершения этого)

- **План 2 — экономика и предметы в ядре:** экипировка (≈8 слотов, видимые/невидимые), модель экземпляра предмета с улучшениями, заточка, перемещение предметов между слотами и контейнерами (инвентарь, склад, экипировка), общий склад, магазин, расходники-бафы на панели, цена найма, квесты (одноразовые/многоразовые), сохранение и загрузка.
- **План 3 — Unity-представление:** Unity-проект, подключение `Pit.Core` как пакета, изометрический Tilemap → `LocationDef`, загрузка контента из данных, рисование одной наблюдаемой локации с интерполяцией, сборка персонажа из спрайтовых слоёв (4 направления, 2 зеркалом), камера за персонажем, ввод (стрелки, клик), панель групп, временные спрайты; контент первой версии (2 класса, 2 локации разной сложности, сильный враг с дебафом).
- **План 4 — интерфейс и хаб:** хаб как изометрическая локация с кликабельными зданиями, окна склада/магазина/доски квестов/таверны с простым редактором, панель умений с зацикливанием по ПКМ и переключатель автобоя, инвентарь с drag & drop и экипировка по ПКМ.
