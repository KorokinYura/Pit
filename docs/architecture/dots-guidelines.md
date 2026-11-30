# Pit: гайдлайны кода и архитектуры на Unity DOTS (ECS)

Документ для ИИ и людей, которые пишут код Pit. Основа проекта: Unity DOTS (Entities, Burst, Collections, Mathematics, Transforms, Physics). Источник идей: проект [Cradle](https://github.com/MaximKorokin/Cradle) (top-down 2D RPG на классическом Unity + VContainer). Всё, что Cradle писал сам, а DOTS даёт из коробки, в Pit берётся из DOTS.

Главное правило: **прежде чем писать инфраструктуру, проверь, нет ли её в DOTS.** Самописным может быть только то, чего в DOTS нет (список в разделе 3).

Дизайн игры: `docs/specs` (в общей папке проекта). Этот документ описывает только *как* писать код.

---

## 1. Что берём из Cradle, а что нет

Cradle полезен как образец предметной области (статы, предметы с трейтами, статус-эффекты, команды над предметами, окна UI) и стиля кода. Его инфраструктура (свои сущности, модули, системы, раннер, шина событий, запросы, фабрики) в Pit **не переносится**: её заменяет ECS.

### 1.1 Таблица замен

| В Cradle (самописное) | В Pit (DOTS) |
|---|---|
| `Entity` (класс со словарём модулей), `EntityRepository` | `Entity` + `EntityManager` / `World`. Отдельного репозитория нет. |
| `IEntityModule`, `EntityModuleBase`, `HealthModule` и т. п. | `IComponentData` (unmanaged struct), `IBufferElementData`, тег-компоненты. Компонент хранит данные, логики в нём нет. |
| `RestrictionState` (Dead, Disabled, Stunned как флаги в модуле) | `IEnableableComponent` теги: `Dead`, `Stunned`, `Feared`… Включение без структурных изменений. |
| `EntityDefinition` (ScriptableObject с `[SerializeReference]` модулями) + `EntityFactory` + `I…ModuleFactory` | Префаб с Authoring-компонентами + `Baker<T>`. Создание: `EntityManager.Instantiate(prefab)` / `ecb.Instantiate(prefab)`. |
| `DefinitionCatalogBase` (`Resources.LoadAll`), каталоги определений | ScriptableObject остаётся только как авторинг. В рантайме контент живёт в `BlobAsset` (`BlobAssetReference<ItemDatabase>`) на синглтон-сущности, доступ через `SystemAPI.GetSingleton`. |
| `SystemBase`/`EntitySystemBase`, `SystemRunner`, `ITickSystem`/`IFixedTickSystem`/`ILateTickSystem`, `DispatcherService` | `ISystem` (Burst) или `SystemBase` (managed), группы систем, `[UpdateInGroup]`, `[UpdateBefore/After]`. Фиксированный тик: `FixedStepSimulationSystemGroup`. |
| `EntityQuery` с `Type[]` и предикатами-лямбдами | `SystemAPI.Query<…>().WithAll/WithNone/WithDisabled/WithChangeFilter`, `EntityQueryBuilder`. Остальные условия проверяются внутри цикла или job. |
| `IterateMatchingEntities` + `foreach` | `IJobEntity` (`ScheduleParallel`) или `foreach (… in SystemAPI.Query<…>())`. |
| `EventBusCore`, `GlobalEventBus`, `entity.Publish/Subscribe`, приоритеты подписчиков | Событий-колбэков нет. Вместо них: сущность-запрос (request entity), `DynamicBuffer` событий на цели, enableable-флаг, change filter. Порядок задаётся порядком систем, а не приоритетом подписки (раздел 4.5). |
| `TrackEntityAdded`, `TrackEntityCreatedEvent`, `MarkCreated` | Инициализация: запрос `WithNone<Initialized>` → система добавляет компоненты и `Initialized`. Очистка: `ICleanupComponentData`. |
| `SpatialModule` (позиция, направление) | `LocalTransform` (Unity Transforms) + свой `Facing`. |
| `KinematicsModule`, `MoveControl2D`, `Rigidbody2D` | Движение по сетке своей системой (раздел 3). Unity Physics только для запросов. |
| `EntitySensor`, `UnityWorldQuery` (`Physics2D.Overlap…`), `Collision2DTriggerDetector`, `Trigger2D` | Unity Physics: `CollisionWorld.OverlapAabb / CalculateDistance` с `CollisionFilter` (фракции на слоях). Триггеры: `ITriggerEventsJob`. |
| `CooldownCounter`, `TimeCounter`, `CoroutinesHandler`, корутины | Поля-таймеры в компонентах, которые уменьшает система по `SystemAPI.Time.DeltaTime`, либо «готов на тике N» (`uint ReadyTick`). Корутин в симуляции нет. |
| `MonoBehaviourDispatcher`, `MonoBehaviourSingleton`, `GameBootstrap` | Системы и синглтон-компоненты. Бутстрап: сабсцена + система инициализации. |
| `MyMath`, `Mathf`, `Vector2/3` | `Unity.Mathematics` (`float2`, `int2`, `math.*`). |
| `System.Random`, `UnityEngine.Random` | `Unity.Mathematics.Random` (сид в компоненте или синглтоне). |
| `List<T>`, `Dictionary<K,V>` в состоянии | `DynamicBuffer<T>`, `NativeList`, `NativeHashMap`, `FixedList…`, `FixedString…`. |
| `PoolService` для игровых объектов | Для сущностей пул не нужен (чанки). Пул остаётся только для GameObject-представлений и UI (раздел 5). |
| `GameSaveRepository`, `PersistenceModule`, codecs | Своё сохранение (DOTS не даёт версионируемых сейвов): система сборки DTO из компонентов по `PersistentId` → JSON. `SerializeUtility` для сейвов не использовать. |
| `StatsController` с событиями `StatChanged` | `DynamicBuffer<StatModifier>` + компонент итоговых статов; пересчёт системой по change filter или enableable-тегу `StatsDirty`. |
| `IInteractionStep` (Sequence/Parallel/Wait как объекты) | Умение = данные в блобе (список эффектов, тайминги). Состояние исполнения: компонент `ActionState` (фаза, таймер). Эффекты: сущности-запросы `DamageRequest`, `ApplyEffectRequest`. Полиморфных объектов в симуляции нет. |
| `IControlProvider` (Player/AI/Stun/Fear), `IntentModule` | Идея сохраняется: ввод игрока и ИИ пишут один компонент `MoveIntent` / `ActionIntent`, остальные системы читают только интент. Стан/страх: enableable-теги, которые системы интента проверяют. |
| `ItemCommandHandler` + `IItemCommand` | Команда = сущность-запрос (`TransferItemRequest`, `EquipRequest`…), её обрабатывает `ItemCommandSystem` и уничтожает. UI создаёт запросы через ECB. |
| `VContainer` (DI) | В симуляции DI нет: зависимости = компоненты, синглтоны, блобы. VContainer допустим **только** в слое UI/представления. |

### 1.2 Что берём из Cradle почти как есть

- **Окна UI** (`Documentation/WindowArchitecture.md` в Cradle): WindowManager → контроллер окна → view controller → data aggregator → view, `[Window(WindowId…)]`, чек-лист «добавить окно». DOTS не даёт UI, поэтому этот слой остаётся managed (uGUI или UI Toolkit) и может использовать VContainer.
- **`ObservableData<T>`** как мост между снапшотом из ECS и view.
- **Трейты предметов** как идея (Equippable, Usable, StatModifiers, Enchantable, Price, Restriction…), но в Pit это данные в блобе предмета + компоненты на сущности экземпляра.
- **Стиль кода** (раздел 7).
- **Формат документации фичи**: «Поток → Типы и зависимости → Чек-лист добавления» (как `WindowArchitecture.md`).

---

## 2. Структура проекта

```
Assets/_Pit/
  Scripts/
    Sim/            Pit.Sim.asmdef           компоненты + системы симуляции (ISystem, Burst)
      Common/       общие компоненты (PersistentId, LocationId, теги)
      Stats/ Combat/ Movement/ Grid/ AI/ Items/ Effects/ Quests/ Economy/ Spawning/ Loot/ ...
    Authoring/      Pit.Authoring.asmdef     MonoBehaviour-авторинги, Baker'ы, ScriptableObject-определения контента
    Presentation/   Pit.Presentation.asmdef  managed-системы синхронизации, View (GameObject/SpriteRenderer), камера, ввод
    UI/             Pit.UI.asmdef            окна, контроллеры, data aggregators (VContainer)
    Save/           Pit.Save.asmdef          DTO сохранения, JSON
  Tests/
    EditMode/       Pit.Tests.EditMode.asmdef тесты систем на тестовом World
  Content/          ScriptableObject-определения (предметы, умения, эффекты, враги, лут, квесты)
  Prefabs/          префабы сущностей (с Authoring) и префабы представлений
  Scenes/
    Main.unity      + SubScenes/ (по сабсцене на локацию и общая Content.subscene)
```

Правила зависимостей сборок:
- `Pit.Sim` ссылается только на пакеты DOTS (`Unity.Entities`, `Unity.Burst`, `Unity.Collections`, `Unity.Mathematics`, `Unity.Transforms`, `Unity.Physics`). Никаких `MonoBehaviour`, `GameObject`, UI, VContainer.
- `Pit.Authoring` → `Pit.Sim`. Только авторинг и бейкинг.
- `Pit.Presentation`, `Pit.UI`, `Pit.Save` → `Pit.Sim`. Симуляция о них не знает.
- Одна папка = одна фича. Namespace повторяет путь: `Pit.Sim.Combat`, `Pit.UI.Windows`.

---

## 3. Что пишем сами (в DOTS этого нет)

Только это и только как Burst-системы/джобы:

1. **Изометрическая сетка локации**: данные проходимости/занятости (`BlobAsset` из Tilemap + `NativeArray` занятости в синглтоне локации), перевод клетка ↔ мир.
2. **Поиск пути A\*** по сетке: Burst-джоб. NavMesh из AI Navigation с ECS не работает, поэтому свой.
3. **Движение по сетке**: система, которая ведёт `LocalTransform` по пути. Физических тел с динамикой нет.
4. **ИИ автобоя**: система выбора действия, пишет интенты.
5. **Правила игры**: урон, статы, эффекты, лут, опыт, квесты, экономика, предметы.
6. **Сохранение** (DOTS не даёт версионируемого формата).
7. **2D-отрисовка** слоёных спрайтов: Entities Graphics не поддерживает `SpriteRenderer`, поэтому представление = пул GameObject'ов (раздел 5).
8. **UI**.

Всё остальное (жизненный цикл, порядок обновления, запросы, хранение, структурные изменения, многопоточность, пространственные запросы, трансформы, время, рандом, контейнеры) берётся из DOTS.

---

## 4. Симуляция (ECS)

### 4.1 Компоненты

- `IComponentData` = `struct`, только данные, без методов с логикой (допустимы чистые хелперы-свойства вроде `IsFull`).
- Только blittable/unmanaged поля: `int`, `float`, `float2`, `Entity`, `FixedString64Bytes`, `BlobAssetReference<T>`. Никаких `string`, `class`, `List`.
- Один компонент = одна мысль. `Health { Current, Max }`, а не «модуль существа на 20 полей». Делим, если поля читают разные системы.
- Флаги-состояния, которые часто включаются/выключаются: `IEnableableComponent` (`Dead`, `Stunned`, `AutoBattle`). Добавление/удаление компонента (структурное изменение) только для редких переходов.
- Списки на сущности: `DynamicBuffer<T>` с `[InternalBufferCapacity(N)]` (инвентарь, модификаторы статов, активные эффекты, панель умений).
- Ссылка на другую сущность: поле `Entity`. Перед использованием проверять `SystemAPI.Exists(e)` / `HasComponent`.
- Устойчивый id для сохранений и UI: `PersistentId { ulong Value }`. Сам `Entity` между сессиями не стабилен.
- Данные контента не копируются в каждую сущность: компонент хранит `BlobAssetReference<…>` или индекс/хэш определения.
- Аспекты (`IAspect`) не используем: они помечены устаревшими.

### 4.2 Системы

- По умолчанию `public partial struct XxxSystem : ISystem` с `[BurstCompile]` на `OnUpdate`. `SystemBase` (managed) только там, где нужен managed-код: представление, UI-мост, сохранение.
- `Entities.ForEach` не используем (устарел). Циклы: `foreach (var (a, b) in SystemAPI.Query<RefRW<A>, RefRO<B>>())` для простого, `IJobEntity` + `ScheduleParallel()` для массового.
- В `OnCreate`: `state.RequireForUpdate<…>()` на всё, без чего система не имеет смысла (синглтоны, контент).
- Система делает одно дело. Имя глагольное по смыслу: `ApplyDamageSystem`, `TickStatusEffectsSystem`, `RecalculateStatsSystem`.
- Структурные изменения (создать/удалить сущность, добавить/убрать компонент) только через `EntityCommandBuffer` из ECB-системы своей группы (`EndFixedStepSimulationEntityCommandBufferSystem.Singleton`). В джобах `ParallelWriter` с `[ChunkIndexInQuery]` как sortKey.
- Никакого статического изменяемого состояния. Глобальное состояние = синглтон-компонент.

### 4.3 Порядок и тик

- Вся игровая логика живёт в `FixedStepSimulationSystemGroup` с шагом из конфига (стартово `1/20` с). Шаг выставляется один раз при бутстрапе: `World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().Timestep`.
- Свои подгруппы внутри него, порядок задаётся атрибутами, а не регистрацией:

```
FixedStepSimulationSystemGroup
  InputGroup         интенты от игрока и ИИ
  ActionGroup        выбор и исполнение умений, движение по сетке
  ResolveGroup       урон, лечение, эффекты, смерть
  RewardGroup        опыт, лут, квесты
  CleanupGroup       уничтожение запросов, деспаун
PresentationSystemGroup
  синхронизация представления, UI-мост
```

- Время: `SystemAPI.Time.DeltaTime` (внутри фиксированной группы это шаг тика). Счётчик тиков: синглтон `SimTick { uint Value }`.

### 4.4 Несколько локаций одновременно

- Один `World`. Каждая сущность локации несёт `LocationId` (`ISharedComponentData`), чанки разделяются по локациям автоматически.
- Локации размещаются в мировом пространстве со смещением (например, локация N по X на `N * 10000`), чтобы один `PhysicsWorld` обслуживал все локации и пространственные запросы не задевали соседей.
- Системы правил работают по всем локациям сразу. Фильтр по локации (`WithSharedComponentFilter`) нужен только представлению и тому, что касается одной локации.
- Хаб тоже локация, просто без боевых систем (`RequireForUpdate`/теги).

### 4.5 Как заменить события

| Нужно | Как делать |
|---|---|
| «Сделай X» (команда, урон, наложить эффект) | Сущность-запрос с компонентом `XxxRequest`. Система-обработчик читает все запросы, применяет и уничтожает их через ECB в той же группе. |
| «С сущностью случилось X» и это нужно нескольким системам (получил урон, умер) | `DynamicBuffer<DamageTakenEvent>` на цели или enableable-тег (`JustDied`). Читают системы, стоящие после, очищает `CleanupGroup`. |
| «Значение изменилось» | `WithChangeFilter<T>()` или enableable `XxxDirty`. |
| ECS → UI | Managed-система в `PresentationSystemGroup` собирает снапшот и кладёт его в `ObservableData` UI. UI в ECS не лезет. |
| UI → ECS | UI создаёт сущность-запрос через `EntityManager`/ECB в главном потоке. Прямой записи компонентов из UI нет. |

Приоритеты подписчиков из Cradle (`priority`, `int.MaxValue`) заменяются явным порядком систем.

### 4.6 Контент (определения)

- Дизайнерские данные (предметы, умения, эффекты, классы, враги, таблицы лута, квесты) редактируются как ScriptableObject в `Content/`.
- Бейкер на `Content.subscene` собирает их в блобы (`BlobBuilder` → `AddBlobAsset`) и кладёт в синглтон `ContentDatabase`.
- В рантайме системы обращаются к контенту только через блоб: `ref var item = ref db.Items.Value.Items[itemIndex];`.
- Ссылка на определение в состоянии и в сейве: стабильный числовой id (хэш GUID ассета), а не индекс в массиве.
- `Resources.LoadAll` не используем.

### 4.7 Предметы

- Определение предмета (фиксированные статы, слот, трейты) = данные в блобе.
- Экземпляр стакающихся ресурсов = запись в буфере инвентаря `{ DefId, Count }`.
- Экземпляр экипировки с улучшениями = отдельная сущность: `ItemInstance { DefId }`, `Enhancement { Level }`, `DynamicBuffer<Socket>`… Новые виды улучшений = новые компоненты, старый код не трогаем.
- Инвентарь, склад, экипировка: `DynamicBuffer<ItemSlot>` на владельце. Все операции над предметами идут через запросы и одну систему `ItemCommandSystem` (как `ItemCommandHandler` в Cradle).

### 4.8 Физика и пространственные запросы

- Unity Physics используется для «кто рядом/кто в радиусе/в кого попали»: `PhysicsCollider` на юнитах и луте (kinematic или static, без динамики), запросы `SystemAPI.GetSingleton<PhysicsWorldSingleton>().CollisionWorld`.
- Фракции и типы целей = слои `CollisionFilter`, а не перебор с предикатами.
- Если окажется, что для сетки проще и быстрее свой spatial hash (`NativeParallelMultiHashMap<int2, Entity>`), это решение фиксируется в этом документе с причиной.

---

## 5. Представление (рисуем только наблюдаемую локацию)

- Entities Graphics не рисует 2D-спрайты, поэтому юнит на экране = GameObject из пула (`SpriteRenderer`-слои тела и экипировки, `Animator`).
- `PresentationSystemGroup` содержит managed-систему, которая для сущностей наблюдаемой локации (`WithSharedComponentFilter(new LocationId{…})`):
  - создаёт view при появлении (`WithNone<ViewLink>`), возвращает в пул при исчезновении (`ICleanupComponentData`);
  - копирует позицию с интерполяцией между тиками (храним `PreviousPosition`), направление, параметры анимации, экипировку.
- Связь сущность ↔ view: managed-компонент `ViewLink` (class `IComponentData`) или словарь в системе представления. В Burst-системах view не трогаем.
- Карты рисуются Tilemap'ом в обычной сцене локации. Та же карта бейкается в блоб сетки для симуляции (одно место правды: префаб/ассет Tilemap).
- Камера: Cinemachine, цель берётся из выбранной сущности через систему представления.
- Ввод: Input System → managed-система ввода → интенты/запросы в ECS.

---

## 6. Тестирование

- Тесты гоняются Unity Test Framework в EditMode, из командной строки: `Unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml`. Отдельного `dotnet test` больше нет.
- Тест системы: создать `World`, нужные системы, сущности; выставить время; вызвать `Update`; проверить компоненты.

```csharp
var world = new World("Test");
var em = world.EntityManager;
var sys = world.CreateSystem<ApplyDamageSystem>();
var target = em.CreateEntity(typeof(Health));
em.SetComponentData(target, new Health { Current = 10, Max = 10 });
var req = em.CreateEntity(typeof(DamageRequest));
em.SetComponentData(req, new DamageRequest { Target = target, Amount = 3 });
sys.Update(world.Unmanaged);
// если система пишет через ECB-синглтон: создать и обновить
// EndFixedStepSimulationEntityCommandBufferSystem после неё
Assert.AreEqual(7, em.GetComponentData<Health>(target).Current);
world.Dispose();
```

- Формулы (урон, шанс дебафа, кривая опыта) выносятся в `static` чистые Burst-совместимые функции и тестируются отдельно без World.
- Каждая система правил покрывается тестом. TDD по умолчанию.

---

## 7. Стиль кода (из Cradle)

- C# с `#nullable enable` в managed-сборках; в `Pit.Sim` nullable не нужен (structs).
- `PascalCase` для типов, методов, свойств, публичных полей компонентов. `_camelCase` для приватных полей классов. `camelCase` для локальных переменных и параметров.
- Классы по умолчанию `sealed`. События-данные и контексты как `readonly struct`.
- Сериализуемые поля авторинга/ScriptableObject: `[field: SerializeField] public T Name { get; private set; }` или публичные поля в Authoring.
- Значения enum с шагом 10 (`None = 0, Action = 10, Item = 30`) для вставок; битовые флаги через `[Flags]` и `1 << n`.
- Ранний возврат вместо вложенных `if`. Паттерн `TryGet…(out …)`.
- Один публичный тип на файл, имя файла = имя типа. Исключение: маленький компонент и его авторинг/бейкер рядом (`HealthAuthoring.cs` содержит `HealthAuthoring` и вложенный `Baker`).
- Никакого LINQ и аллокаций в системах симуляции (в Cradle `ToArray()` в тиках, у нас нельзя).
- Логирование: свой тонкий `PitLog` (аналог `SLog`) в managed-коде; в Burst только `Debug.Log` со строковыми литералами/`FixedString`.
- Комментарии объясняют «почему», а не «что».
- Магические числа в конфиг (синглтон-компонент из авторинга), а не в код.

---

## 8. Чек-лист «добавить механику»

- [ ] Данные: компоненты (`Sim/<Feature>/…Components.cs`), при необходимости буферы и enableable-теги.
- [ ] Контент: ScriptableObject-определение в `Authoring`, поля в блобе `ContentDatabase`, бейкинг.
- [ ] Авторинг: `XxxAuthoring` + `Baker` на префабе сущности.
- [ ] Системы: `ISystem` + `[BurstCompile]`, правильная подгруппа и `[UpdateBefore/After]`, `RequireForUpdate`.
- [ ] Взаимодействие с другими механиками только через компоненты, запросы и буферы событий (раздел 4.5).
- [ ] Сохранение: поля в DTO, если состояние должно переживать перезапуск.
- [ ] Представление/UI: managed-система-мост и view, если механика видна игроку.
- [ ] Тесты EditMode на каждую систему правил.
- [ ] Обновить этот документ, если появился новый паттерн или исключение из правил.

## 9. Красные флаги для ревью

- `class` с логикой, хранящий состояние сущности (модуль в стиле Cradle).
- Своя шина событий, `Action`/`event` в симуляции, подписки.
- Свой раннер, `Update()` в MonoBehaviour для игровой логики.
- `GetComponent`, `GameObject`, `Transform` внутри `Pit.Sim`.
- Структурные изменения внутри цикла запроса без ECB.
- `List`, `Dictionary`, `string`, LINQ в компонентах или Burst-системах.
- Самописный таймер/рандом/вектора/пул сущностей вместо DOTS.
- `Resources.Load`, синглтоны-MonoBehaviour.
