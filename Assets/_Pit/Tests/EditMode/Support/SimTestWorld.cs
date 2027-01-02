using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Movement;
using Pit.Sim.Physics;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Setup;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A World with every Pit.Sim, Unity Physics and Unity Transforms system and the core singletons.
    /// Each Tick runs exactly one fixed step. The config and rules come from <see cref="TestConfig"/> unless other settings
    /// are given (the balance report runs the shipped ones). <c>decisions: false</c> switches the AI off (see
    /// <see cref="DisableDecisions"/>), <c>enemyDecisions: false</c> the enemies' only, <c>ticks</c> runs that many ticks
    /// before the constructor returns and <c>stashCapacity</c> replaces the config's. Every location is open, whatever the
    /// settings say, unless <c>startLocation</c> names the one a new game begins in, and none ever freezes unless
    /// <c>freezeDelayTicks</c> gives the delay (SimConfig.FreezeDelayTicks).
    /// </summary>
    public sealed class SimTestWorld : IDisposable
    {
        private readonly FixedStepSimulationSystemGroup _fixedStep;
        private readonly float _deltaTime;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly SystemHandle _lookupSource;
        private readonly Action _updateFixedStep;
        private readonly SimConfig _config;
        private double _elapsedTime;
        // The shop deals' ids, numbered as ShopCommandSender numbers them.
        private ulong _lastDealId;

        public SimTestWorld(ContentDefinitions? content = null, uint seed = 1, ISimSettings? settings = null, bool decisions = true, bool enemyDecisions = true, int ticks = 0, int? stashCapacity = null, string? startLocation = null, int freezeDelayTicks = 0)
        {
            World = new World("SimTest");
            EntityManager = World.EntityManager;

            // A throw below would leave the World registered in World.All and the blob allocated, and the test's
            // using never runs for a constructor that did not return.
            try
            {
                DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, FindSystems());
                _lookupSource = World.CreateSystem<LookupSourceSystem>();

                // Without a rate manager the group runs exactly once per Update, so one Tick is one fixed step.
                _fixedStep = World.GetOrCreateSystemManaged<FixedStepSimulationSystemGroup>();
                _fixedStep.RateManager = null;
                _updateFixedStep = _fixedStep.Update;

                settings ??= new TestConfig();
                var config = settings.CreateSimConfig();
                // The world's seed: SimStateBootstrapSystem starts SimRandom from the config's.
                config.RandomSeed = seed;
                config.StashCapacity = stashCapacity ?? config.StashCapacity;
                config.FreezeDelayTicks = freezeDelayTicks;
                _deltaTime = 1f / config.TicksPerSecond;

                _config = config;
                CreateSingleton(config);
                CreateSingleton(new StartLocation { LocationId = startLocation != null ? new ContentId(startLocation) : default });
                CreateSingleton(settings.CreateStatRules());
                CreateSingleton(settings.CreateLevelingRules());
                CreateSingleton(settings.CreateMovementRules());
                CreateSingleton(settings.CreateCombatRules());
                CreateSingleton(settings.CreateRegenRules());
                CreateSingleton(settings.CreateEffectRules());
                CreateSingleton(settings.CreateDecisionRules());
                CreateSingleton(settings.CreateEconomyRules());
                CreateSingleton(settings.CreateEnhancementRules());

                var physicsStep = PhysicsStep.Default;
                physicsStep.Gravity = float3.zero;
                CreateSingleton(physicsStep);

                _content = new ContentBlobBuilder().Build(content ?? new TestContent().Create());
                CreateSingleton(new ContentDatabase { Blob = _content });

                // The clock, random and id counter as the first tick's bootstrap creates them, so set-ups before the
                // first tick find them.
                World.GetExistingSystem<SimStateBootstrapSystem>().Update(World.Unmanaged);

                if (!decisions)
                {
                    DisableDecisions();
                }
                else if (!enemyDecisions)
                {
                    DisableSystem<EnemyDecisionSystem>();
                }

                Tick(ticks);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public World World { get; }

        public EntityManager EntityManager { get; }

        public uint CurrentTick => GetSingleton<SimClock>().Tick;

        public void Tick(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                Step(_updateFixedStep);
            }

            // Tests read results right away, including the physics world.
            EntityManager.CompleteAllTrackedJobs();
        }

        /// <summary>
        /// One tick like <see cref="Tick"/>, run system by system, adding each one's milliseconds to
        /// <paramref name="msBySystem"/> (keyed by the system's name): the fixed-step group's systems in its update order,
        /// Pit's own groups opened up (they only update their systems), every other group (Unity Physics', Transforms')
        /// timed whole. Jobs are completed after each system, so the work a system schedules counts as its own. For
        /// profiling only: the completes change what runs in parallel, so the sum is not the plain tick's time.
        /// </summary>
        public void TickBySystem(IDictionary<string, double> msBySystem)
        {
            var managed = new Dictionary<SystemHandle, ComponentSystemBase>();
            foreach (var system in World.Systems)
            {
                managed[system.SystemHandle] = system;
            }

            Step(() => UpdateBySystem(_fixedStep, managed, msBySystem));
            EntityManager.CompleteAllTrackedJobs();
        }

        public T GetSingleton<T>() where T : unmanaged, IComponentData
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.GetSingleton<T>();
        }

        /// <summary>Sets MovementRules.MaxSearchNodes, how many cells one path search may close (1 fails every search).</summary>
        public void SetSearchBudget(int maxSearchNodes)
        {
            var rules = GetSingleton<MovementRules>();
            rules.MaxSearchNodes = maxSearchNodes;
            SetSingleton(rules);
        }

        /// <summary>What the latest tick's path searches cost (UnitMovementSystem.LastSearches).</summary>
        public PathSearchCounts LastPathSearches()
        {
            var handle = World.Unmanaged.GetExistingUnmanagedSystem<UnitMovementSystem>();
            return World.Unmanaged.GetUnsafeSystemRef<UnitMovementSystem>(handle).LastSearches;
        }

        /// <summary>What the characters' searches for a stand cost in the latest tick (Stands).</summary>
        public StandSearchCounts CharacterStandSearches()
        {
            var handle = World.Unmanaged.GetExistingUnmanagedSystem<CharacterDecisionSystem>();
            return World.Unmanaged.GetUnsafeSystemRef<CharacterDecisionSystem>(handle).LastStandSearches;
        }

        /// <summary>What the enemies' did.</summary>
        public StandSearchCounts EnemyStandSearches()
        {
            var handle = World.Unmanaged.GetExistingUnmanagedSystem<EnemyDecisionSystem>();
            return World.Unmanaged.GetUnsafeSystemRef<EnemyDecisionSystem>(handle).LastStandSearches;
        }

        /// <summary>Replaces a singleton's value, e.g. other economy rules before the first tick.</summary>
        public void SetSingleton<T>(T value) where T : unmanaged, IComponentData
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<T>());
            query.SetSingleton(value);
        }

        /// <summary>The reasons of the latest tick's refusals, in the order they were made.</summary>
        public string[] RejectionReasons()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }

        /// <summary>A tick that refused commands for these reasons, as CommandRejections records them.</summary>
        public void TickRefusing(params string[] reasons)
        {
            Tick();
            using var commands = new EntityCommandBuffer(Allocator.Temp);
            var rejections = new CommandRejections(commands);
            foreach (string reason in reasons)
            {
                rejections.Reject(reason);
            }

            commands.Playback(EntityManager);
        }

        /// <summary>The player's wallet; it exists from the first tick.</summary>
        public long Gold
        {
            get => GetSingleton<PlayerWallet>().Gold;
            set
            {
                var wallet = GetSingleton<PlayerWallet>();
                wallet.Gold = value;
                SetSingleton(wallet);
            }
        }

        /// <summary>The wallet's free hires, without the economy's own.</summary>
        public int FreeHires
        {
            get => GetSingleton<PlayerWallet>().FreeHires;
            set
            {
                var wallet = GetSingleton<PlayerWallet>();
                wallet.FreeHires = value;
                SetSingleton(wallet);
            }
        }

        /// <summary>The wallet's count of every character ever hired.</summary>
        public int HiredCount
        {
            get => GetSingleton<PlayerWallet>().HiredCount;
            set
            {
                var wallet = GetSingleton<PlayerWallet>();
                wallet.HiredCount = value;
                SetSingleton(wallet);
            }
        }

        /// <summary>SimConfig.CharacterLimit.</summary>
        public int CharacterLimit
        {
            get => GetSingleton<SimConfig>().CharacterLimit;
            set
            {
                var config = GetSingleton<SimConfig>();
                config.CharacterLimit = value;
                SetSingleton(config);
            }
        }

        public int CountEntitiesWith<T>()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.CalculateEntityCount();
        }

        /// <summary>Every event of this kind the last tick left.</summary>
        public T[] Events<T>() where T : unmanaged, IComponentData
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            using var events = query.ToComponentDataArray<T>(Allocator.Temp);
            return events.ToArray();
        }

        /// <summary>The location entity created from the content definition with this key.</summary>
        public Entity GetLocation(string key)
        {
            var id = new ContentId(key);
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in entities)
            {
                if (EntityManager.GetComponentData<Location>(entity).DefinitionId == id)
                {
                    return entity;
                }
            }

            throw new ArgumentException($"No location '{key}' exists. Tick at least once so locations are created.", nameof(key));
        }

        public float2 ToWorld(string locationKey, float2 localPosition)
        {
            return EntityManager.GetComponentData<Location>(GetLocation(locationKey)).Origin + localPosition;
        }

        /// <summary>A read-only lookup of the current component data, for test code that uses simulation structs.</summary>
        public ComponentLookup<T> GetLookup<T>() where T : unmanaged, IComponentData
        {
            ref var state = ref World.Unmanaged.ResolveSystemStateRef(_lookupSource);
            var lookup = state.GetComponentLookup<T>(true);
            lookup.Update(ref state);
            return lookup;
        }

        /// <summary>A buffer lookup of the current data, writable from test code between ticks.</summary>
        public BufferLookup<T> GetBufferLookup<T>() where T : unmanaged, IBufferElementData
        {
            ref var state = ref World.Unmanaged.ResolveSystemStateRef(_lookupSource);
            var lookup = state.GetBufferLookup<T>(false);
            lookup.Update(ref state);
            return lookup;
        }

        /// <summary>The shared stash entity; exists after the first tick.</summary>
        public Entity Stash
        {
            get
            {
                using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SharedStash>());
                return query.GetSingletonEntity();
            }
        }

        public ItemContainerRef InventoryOf(Entity owner)
        {
            return new ItemContainerRef { Owner = owner, Kind = ContainerKind.Inventory };
        }

        public ItemContainerRef EquipmentOf(Entity character)
        {
            return new ItemContainerRef { Owner = character, Kind = ContainerKind.Equipment };
        }

        public ItemContainers CreateItemContainers()
        {
            return new ItemContainers(GetBufferLookup<InventorySlot>(), GetBufferLookup<EquipmentSlot>(), GetLookup<SharedStash>(), GetLookup<GroupMember>(), GetLookup<Group>());
        }

        /// <summary>The stack a player sees in a slot now (empty for an empty slot or a missing container), as item requests name it.</summary>
        public ItemStack SeenStack(ItemContainerRef container, int slot)
        {
            var containers = CreateItemContainers();
            return containers.Exists(container) ? containers.Get(container, slot) : default;
        }

        public ContentId SeenItem(ItemContainerRef container, int slot)
        {
            return SeenStack(container, slot).ItemId;
        }

        /// <summary>Adds items to an owner's inventory (up to its capacity for the stash) as a setup step; all of them must fit.</summary>
        public void Give(Entity owner, string itemKey, int count)
        {
            var inventory = CreateItemContainers().GetInventory(InventoryOf(owner), _content);
            int added = inventory.TryAdd(new ContentId(itemKey), count);
            if (added != count)
            {
                throw new InvalidOperationException($"Only {added} of {count} '{itemKey}' fit into {owner}.");
            }
        }

        /// <summary>Writes a stack straight into a container slot as a setup step, bypassing the rules.</summary>
        public void Put(ItemContainerRef container, int slot, string itemKey, int count, bool isLocked = false, Entity instance = default)
        {
            CreateItemContainers().Set(container, slot, new ItemStack { ItemId = new ContentId(itemKey), Count = count, IsLocked = isLocked, Instance = instance });
        }

        /// <summary>Requests an item move of the item now in the slot and runs one tick so it is handled.</summary>
        public void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count = 0)
        {
            Request(new MoveItemRequest { From = from, FromSlot = fromSlot, ItemId = SeenItem(from, fromSlot), To = to, ToSlot = toSlot, Count = count });
        }

        /// <summary>Requests a lock change of a slot (inventory or equipment) and runs one tick.</summary>
        public void SetItemLock(ItemContainerRef container, int slot, bool isLocked)
        {
            Request(new SetItemLockRequest { Container = container, Slot = slot, ItemId = SeenItem(container, slot), IsLocked = isLocked });
        }

        /// <summary>Presses the quick unload button for a character and runs one tick.</summary>
        public void Unload(Entity character)
        {
            Request(new UnloadInventoryRequest { Character = character });
        }

        /// <summary>Drops a scroll on an item (one enhancement attempt) and runs one tick.</summary>
        public void Enhance(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot)
        {
            Request(new EnhanceItemRequest { Container = container, Slot = slot, ItemId = SeenItem(container, slot), Instance = SeenStack(container, slot).Instance, ScrollContainer = scrollContainer, ScrollSlot = scrollSlot, ScrollItemId = SeenItem(scrollContainer, scrollSlot) });
        }

        /// <summary>
        /// Requests dismantling the item in a stash slot into crystals as a one-line deal and runs one tick. The line names
        /// the slot's instance, as the window's does.
        /// </summary>
        public void Dismantle(int slot, string itemKey)
        {
            DismantleDeal((slot, itemKey));
            Tick();
        }

        /// <summary>
        /// A dismantle deal for the next tick, without ticking; each line names the instance its stash slot holds now, as
        /// the window's does. Returns its id.
        /// </summary>
        public ulong DismantleDeal(params (int Slot, string Item)[] lines)
        {
            ulong dealId = ++_lastDealId;
            var stash = InventoryOf(Stash);
            var requestLines = lines.Select(line => new DismantleRequestLine { Slot = line.Slot, ItemId = new ContentId(line.Item), Instance = SeenStack(stash, line.Slot).Instance });
            Queue(new DismantleRequest { DealId = dealId }, requestLines.ToArray());
            return dealId;
        }

        /// <summary>Requests a skill-bar slot change (a skill or an item; both null clear it) and runs one tick.</summary>
        public void SetSkillBarSlot(Entity character, int slot, string? skillKey, string? itemKey, bool isLooped)
        {
            Request(new SetSkillBarSlotRequest
            {
                Character = character,
                Slot = slot,
                SkillId = skillKey != null ? new ContentId(skillKey) : default,
                ItemId = itemKey != null ? new ContentId(itemKey) : default,
                IsLooped = isLooped,
            });
        }

        /// <summary>Puts a skill or an item into a skill-bar slot directly, past the rules: a setup shortcut.</summary>
        public void PutOnBar(Entity character, int slot, string? skillKey = null, string? itemKey = null, bool isLooped = false)
        {
            EntityManager.GetBuffer<SkillBarSlot>(character).ElementAt(slot) = new SkillBarSlot
            {
                SkillId = skillKey != null ? new ContentId(skillKey) : default,
                ItemId = itemKey != null ? new ContentId(itemKey) : default,
                IsLooped = isLooped,
            };
        }

        /// <summary>Requests the swap of two skill-bar slots as they are now and runs one tick.</summary>
        public void SwapSkillBarSlots(Entity character, int from, int to)
        {
            var bar = EntityManager.GetBuffer<SkillBarSlot>(character, true);
            var (fromSeen, toSeen) = (bar[from], bar[to]);
            Request(new SwapSkillBarSlotsRequest { Character = character, From = from, FromSkillId = fromSeen.SkillId, FromItemId = fromSeen.ItemId, To = to, ToSkillId = toSeen.SkillId, ToItemId = toSeen.ItemId });
        }

        /// <summary>Requests a character's heal threshold and runs one tick.</summary>
        public void SetHealThreshold(Entity character, int percent)
        {
            Request(new SetThresholdRequest { Character = character, Kind = ThresholdKind.Heal, Percent = percent });
        }

        /// <summary>Requests a character's mana threshold and runs one tick.</summary>
        public void SetManaThreshold(Entity character, int percent)
        {
            Request(new SetThresholdRequest { Character = character, Kind = ThresholdKind.Mana, Percent = percent });
        }

        /// <summary>Requests a character's autobattle search distance and runs one tick.</summary>
        public void SetSearchRadius(Entity character, float radius)
        {
            Request(new SetSearchRadiusRequest { Character = character, Value = radius });
        }

        /// <summary>Requests whether a character uses its basic attack without an attack order and runs one tick.</summary>
        public void SetAutoAttack(Entity character, bool isOn)
        {
            Request(new SetAutoActionRequest { Character = character, Kind = AutoActionKind.Attack, IsOn = isOn });
        }

        /// <summary>Requests whether a character walks to loot on autobattle and runs one tick.</summary>
        public void SetAutoLoot(Entity character, bool isOn)
        {
            Request(new SetAutoActionRequest { Character = character, Kind = AutoActionKind.Loot, IsOn = isOn });
        }

        /// <summary>Requests learning a skill for a character and runs one tick.</summary>
        public void Learn(Entity character, string skillKey)
        {
            Request(new LearnSkillRequest { Character = character, SkillId = new ContentId(skillKey) });
        }

        /// <summary>Requests raising a known skill's level for a character and runs one tick.</summary>
        public void Raise(Entity character, string skillKey)
        {
            Request(new RaiseSkillLevelRequest { Character = character, SkillId = new ContentId(skillKey) });
        }

        /// <summary>Requests switching a toggle skill on or off for a character and runs one tick.</summary>
        public void SwitchToggle(Entity character, string skillKey, bool isOn)
        {
            Request(new SwitchToggleRequest { Character = character, SkillId = new ContentId(skillKey), IsOn = isOn });
        }

        /// <summary>Sets a unit's mana directly, past the rules.</summary>
        public void SetMana(Entity unit, int current, int fraction = 0)
        {
            EntityManager.SetComponentData(unit, new Mana { Current = current, Fraction = fraction });
        }

        /// <summary>How many of an item an inventory (a character's or the stash's) holds, over all its slots.</summary>
        public int CountOf(Entity owner, string itemKey)
        {
            var id = new ContentId(itemKey);
            int count = 0;
            foreach (var slot in EntityManager.GetBuffer<InventorySlot>(owner, true))
            {
                if (slot.ItemId == id)
                {
                    count += slot.Count;
                }
            }

            return count;
        }

        /// <summary>
        /// Sets the level of a skill the character knows directly, adding the skill when it doesn't know it: a setup shortcut
        /// that skips raising. A passive's modifiers follow at the next tick.
        /// </summary>
        public void SetKnownLevel(Entity character, string skillKey, int level)
        {
            var id = new ContentId(skillKey);
            var known = EntityManager.GetBuffer<KnownSkill>(character);
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == id)
                {
                    known[i] = new KnownSkill { SkillId = id, Level = level };
                    EntityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
                    return;
                }
            }

            known.Add(new KnownSkill { SkillId = id, Level = level });
            EntityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
        }

        /// <summary>Whether what the character holds and wears is what the skill needs.</summary>
        public bool AreRequirementsMet(Entity character, string skillKey)
        {
            var blob = GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            var requirements = default(SkillRequirements);
            var gear = requirements.GearOf(EntityManager.GetBuffer<EquipmentSlot>(character, true), ref content);
            return requirements.AreMet(ref content.Skills[content.FindSkill(new ContentId(skillKey))], gear);
        }

        /// <summary>The level of a skill the character knows as its KnownSkill entry holds it; 0 when it doesn't know it.</summary>
        public int KnownLevel(Entity character, string skillKey)
        {
            var id = new ContentId(skillKey);
            foreach (var known in EntityManager.GetBuffer<KnownSkill>(character, true))
            {
                if (known.SkillId == id)
                {
                    return known.Level;
                }
            }

            return 0;
        }

        /// <summary>Sets a character's level and its class base stats for that level directly: a setup shortcut that skips XP.</summary>
        public void SetLevel(Entity character, int level)
        {
            var data = EntityManager.GetComponentData<Character>(character);
            ref var characterClass = ref _content.Value.Classes[_content.Value.FindClass(data.ClassId)];
            data.Level = level;
            EntityManager.SetComponentData(character, data);
            var stats = GetSingleton<LevelingRules>().CalculateBaseStats(characterClass.BaseStats, characterClass.GrowthPerLevel, level);
            EntityManager.SetComponentData(character, new BaseStats { Value = stats });
            EntityManager.SetComponentEnabled<StatsDirty>(character, true);
        }

        /// <summary>Gives a unit a flat modifier of no source; its final stats count it in from the next tick on.</summary>
        public void AddModifier(Entity unit, StatType stat, int flat)
        {
            EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = stat, Flat = flat });
            EntityManager.SetComponentEnabled<StatsDirty>(unit, true);
        }

        /// <summary>An effect that lands on the unit for sure, at level 1, in the tick this runs.</summary>
        public void LandEffect(Entity target, string effectKey)
        {
            Request(new ApplyEffectRequest { Target = target, EffectId = new ContentId(effectKey), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
        }

        /// <summary>The save the game would write now, as the text of its file.</summary>
        public string WriteSave()
        {
            return new SaveSerializer().Serialize(new SaveWriter().Write(World));
        }

        /// <summary>Loads that save into this new world: nothing to warn about, and written again it is the same but for the next id to give.</summary>
        public void LoadAlike(string json)
        {
            var serializer = new SaveSerializer();
            var report = new SaveLoader().Load(World, serializer.Deserialize(json));

            NUnit.Framework.Assert.That(report.Warnings, NUnit.Framework.Is.Empty);
            var again = new SaveWriter().Write(World);
            again.NextPersistentId = serializer.Deserialize(json).NextPersistentId;
            NUnit.Framework.Assert.That(serializer.Serialize(again), NUnit.Framework.Is.EqualTo(json));
        }

        /// <summary>
        /// The skills the unit swings over so many ticks, in their order; one of several hits once for each hit. A test failure
        /// when it tries one whose requirements it doesn't meet.
        /// </summary>
        public List<ContentId> SkillsSwung(Entity unit, int ticks)
        {
            var skills = new List<ContentId>();
            uint last = CurrentTick;
            for (int i = 0; i < ticks; i++)
            {
                Tick();
                var swing = EntityManager.GetComponentData<Swing>(unit);
                if (swing.StartTick > last)
                {
                    skills.Add(swing.SkillId);
                    last = swing.StartTick;
                }

                NUnit.Framework.Assert.That(EntityManager.GetComponentData<LastSkillResult>(unit).Value, NUnit.Framework.Is.Not.EqualTo(SkillUseResult.RequirementsNotMet), $"tick {i}");
            }

            return skills;
        }

        /// <summary>Ticks until the unit swings; a test failure unless it is this skill at this target.</summary>
        public void TickUntilSwung(Entity unit, string skillKey, Entity target)
        {
            for (int i = 0; i < 30 && !EntityManager.IsComponentEnabled<Swing>(unit); i++)
            {
                Tick();
            }

            var swing = EntityManager.GetComponentData<Swing>(unit);
            NUnit.Framework.Assert.That((swing.SkillId, swing.Target), NUnit.Framework.Is.EqualTo((new ContentId(skillKey), target)), "precondition: it swings");
        }

        /// <summary>The character's skill bar, slot by slot.</summary>
        public (ContentId Skill, bool IsLooped)[] BarOf(Entity character)
        {
            return EntityManager.GetBuffer<SkillBarSlot>(character).AsNativeArray().ToArray().Select(slot => (slot.SkillId, slot.IsLooped)).ToArray();
        }

        /// <summary>Requests running a recipe with stash ingredients and runs one tick.</summary>
        public void Craft(string recipeKey, int times = 1)
        {
            Request(new CraftItemRequest { RecipeId = new ContentId(recipeKey), Times = times });
        }

        /// <summary>Requests learning the recipe of the item now in the slot and runs one tick.</summary>
        public void LearnRecipe(ItemContainerRef container, int slot)
        {
            Request(new LearnRecipeRequest { Container = container, Slot = slot, ItemId = SeenItem(container, slot) });
        }

        /// <summary>Whether the player knows a recipe, as the rules and the interface ask.</summary>
        public bool IsRecipeKnown(string recipeKey)
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LearnedRecipe>());
            int recipe = _content.Value.FindRecipe(new ContentId(recipeKey));
            return new KnownRecipeLookup(query.GetSingletonBuffer<LearnedRecipe>(true)).IsKnown(ref _content.Value.Recipes[recipe]);
        }

        /// <summary>Requests a purchase from a shop as a one-line deal and runs one tick.</summary>
        public void Buy(string shopKey, string itemKey, int count, ItemContainerRef target)
        {
            BuyDeal(shopKey, target, (itemKey, count));
            Tick();
        }

        /// <summary>
        /// Requests a sale of the item in a stash slot as a one-line deal and runs one tick; count 0 sells the stack the slot
        /// holds now. The line names the slot's instance, as the window's does.
        /// </summary>
        public void Sell(int slot, string itemKey, int count = 0)
        {
            SellDeal((slot, itemKey, count == 0 ? SeenStack(InventoryOf(Stash), slot).Count : count));
            Tick();
        }

        /// <summary>Requests buying back the recent sale at an index of the buyback list (oldest first) and runs one tick.</summary>
        public void Buyback(int index)
        {
            BuybackDeal(index);
            Tick();
        }

        /// <summary>A buy deal for the next tick, without ticking, so several can share one; returns its id.</summary>
        public ulong BuyDeal(string shopKey, ItemContainerRef target, params (string Item, int Count)[] lines)
        {
            ulong dealId = ++_lastDealId;
            var request = new BuyRequest { DealId = dealId, ShopId = new ContentId(shopKey), Target = target };
            Queue(request, lines.Select(line => new BuyRequestLine { ItemId = new ContentId(line.Item), Count = line.Count }).ToArray());
            return dealId;
        }

        /// <summary>
        /// A sell deal for the next tick, without ticking; each line names the instance its stash slot holds now, as the
        /// window's does. Returns its id.
        /// </summary>
        public ulong SellDeal(params (int Slot, string Item, int Count)[] lines)
        {
            ulong dealId = ++_lastDealId;
            var stash = InventoryOf(Stash);
            var requestLines = lines.Select(line => new SellRequestLine { Slot = line.Slot, ItemId = new ContentId(line.Item), Instance = SeenStack(stash, line.Slot).Instance, Count = line.Count });
            Queue(new SellRequest { DealId = dealId }, requestLines.ToArray());
            return dealId;
        }

        /// <summary>A buyback deal of the sales at these indices of the buyback list for the next tick, without ticking; returns its id.</summary>
        public ulong BuybackDeal(params int[] indices)
        {
            ulong dealId = ++_lastDealId;
            var sales = BuybackList;
            Queue(new BuybackRequest { DealId = dealId }, indices.Select(index => new BuybackRequestLine { SaleId = sales[index].SaleId }).ToArray());
            return dealId;
        }

        /// <summary>The kept answers of the newest shop deals.</summary>
        public ShopDealAnswers Answers => GetSingleton<ShopDealAnswers>();

        /// <summary>The recent sales that can be bought back, oldest first; exists after the first tick.</summary>
        public BuybackEntry[] BuybackList
        {
            get
            {
                using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<BuybackList>());
                return EntityManager.GetBuffer<BuybackEntry>(query.GetSingletonEntity()).AsNativeArray().ToArray();
            }
        }

        /// <summary>Requests taking a quest and runs one tick; <paramref name="character"/> is who stands by its giver.</summary>
        public void TakeQuest(string questKey, Entity character = default)
        {
            Request(new TakeQuestRequest { QuestId = new ContentId(questKey), Character = character });
        }

        /// <summary>Requests abandoning a quest and runs one tick.</summary>
        public void AbandonQuest(string questKey)
        {
            Request(new AbandonQuestRequest { QuestId = new ContentId(questKey) });
        }

        /// <summary>Requests claiming a quest and runs one tick; <paramref name="character"/> is who stands by its giver.</summary>
        public void TurnInQuest(string questKey, Entity character = default)
        {
            Request(new TurnInQuestRequest { QuestId = new ContentId(questKey), Character = character });
        }

        /// <summary>How many characters may be in groups at once; exists after the first tick.</summary>
        public int ActiveCharacterLimit
        {
            get => GetSingleton<Sim.Roster.ActiveCharacterLimit>().Value;
            set => SetSingleton(new Sim.Roster.ActiveCharacterLimit { Value = value });
        }

        /// <summary>The quest log's active quests in taking order; exists after the first tick.</summary>
        public ActiveQuest[] ActiveQuests => EntityManager.GetBuffer<ActiveQuest>(QuestLogEntity, true).AsNativeArray().ToArray();

        /// <summary>Every quest completed at least once; exists after the first tick.</summary>
        public ContentId[] CompletedQuests => EntityManager.GetBuffer<CompletedQuest>(QuestLogEntity, true).AsNativeArray().ToArray().Select(quest => quest.QuestId).ToArray();

        /// <summary>The change version of an entity's buffer in its chunk, read without moving it.</summary>
        public uint ChangeVersionOf<T>(Entity entity) where T : unmanaged, IBufferElementData
        {
            EntityManager.CompleteDependencyBeforeRO<T>();
            var buffer = EntityManager.GetBufferTypeHandle<T>(true);
            return EntityManager.GetChunk(entity).GetChangeVersion(ref buffer);
        }

        /// <summary>The quest log singleton entity.</summary>
        public Entity QuestLogEntity
        {
            get
            {
                using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<QuestLog>());
                return query.GetSingletonEntity();
            }
        }

        /// <summary>Switches off character and enemy AI, so intents and orders set by a test are the only ones.</summary>
        public void DisableDecisions()
        {
            DisableSystem<CharacterDecisionSystem>();
            DisableSystem<EnemyDecisionSystem>();
        }

        /// <summary>Stops a system from updating, e.g. an AI system in a test that sets intents itself.</summary>
        public void DisableSystem<T>() where T : unmanaged, ISystem
        {
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<T>()).Enabled = false;
        }

        /// <summary>Lets a system disabled by <see cref="DisableSystem{T}"/> update again.</summary>
        public void EnableSystem<T>() where T : unmanaged, ISystem
        {
            World.Unmanaged.ResolveSystemStateRef(World.GetExistingSystem<T>()).Enabled = true;
        }

        /// <summary>Moves a unit's body to a point in its location's coordinates, as a test setup step.</summary>
        public void Teleport(Entity unit, float2 localPosition)
        {
            var position = LocationOf(unit).Origin + localPosition;
            EntityManager.SetComponentData(unit, LocalTransform.FromPosition(new float3(position, 0f)));
        }

        /// <summary>No body shoves the unit aside any more, as a test setup step.</summary>
        public void MakeImmovable(Entity unit)
        {
            var mass = EntityManager.GetComponentData<PhysicsMass>(unit);
            mass.InverseMass = 0f;
            EntityManager.SetComponentData(unit, mass);
        }

        /// <summary>The character stands at the place whatever happens: under manual control, without auto-attack, immovable. Runs two ticks.</summary>
        public void StandForGood(Entity character, float2 localPosition)
        {
            SetControlMode(character, ControlMode.Manual);
            SetAutoAttack(character, false);
            MakeImmovable(character);
            Teleport(character, localPosition);
        }

        /// <summary>Creates an enemy unit (not tied to a spawn slot) at a local position and returns it.</summary>
        public Entity SpawnEnemy(string enemyKey, string locationKey, float2 localPosition)
        {
            var location = EntityManager.GetComponentData<Location>(GetLocation(locationKey));
            int enemyIndex = _content.Value.FindEnemy(new ContentId(enemyKey));
            ref var enemy = ref _content.Value.Enemies[enemyIndex];

            using var allocatorQuery = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            var allocator = allocatorQuery.GetSingletonRW<PersistentIdAllocator>();
            ulong persistentId = allocator.ValueRW.Allocate();

            using var libraryQuery = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<ColliderLibraryEntry>());
            var colliders = new ColliderLibraryEditor(EntityManager.GetBuffer<ColliderLibraryEntry>(libraryQuery.GetSingletonEntity()));
            var collider = colliders.GetUnitSphere(enemy.BodyRadius, TeamKind.Enemies, passesUnits: enemy.IsDummy);

            var commands = new EntityCommandBuffer(Allocator.Temp);
            new UnitFactory(commands).CreateEnemy(ref enemy, GetSingleton<StatRules>(), location.Index, -1, location.Origin + localPosition, persistentId, collider);
            commands.Playback(EntityManager);
            commands.Dispose();

            return FindByPersistentId<EnemyUnit>(persistentId);
        }

        /// <summary>Puts a ground item at a local position of a location, despawning after the configured time.</summary>
        public Entity DropItem(string itemKey, int count, string locationKey, float2 localPosition)
        {
            var location = EntityManager.GetComponentData<Location>(GetLocation(locationKey));
            using var allocatorQuery = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<PersistentIdAllocator>());
            ulong persistentId = allocatorQuery.GetSingletonRW<PersistentIdAllocator>().ValueRW.Allocate();
            uint despawnTick = CurrentTick + (uint)GetSingleton<SimConfig>().GroundItemDespawnTicks;

            var commands = new EntityCommandBuffer(Allocator.Temp);
            new GroundItemFactory(commands).Create(new ContentId(itemKey), count, location.Index, location.Origin + localPosition, persistentId, despawnTick);
            commands.Playback(EntityManager);
            commands.Dispose();
            return FindByPersistentId<GroundItem>(persistentId);
        }

        /// <summary>Ticks until a living enemy is in the location (at most 20 ticks) and returns the first one found.</summary>
        public Entity TickUntilEnemyIn(string locationKey)
        {
            int index = EntityManager.GetComponentData<Location>(GetLocation(locationKey)).Index;
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>(), ComponentType.ReadOnly<LocalTransform>());
            for (int i = 0; i < 20; i++)
            {
                using var enemies = query.ToEntityArray(Allocator.Temp);
                foreach (var enemy in enemies)
                {
                    if (EntityManager.GetSharedComponent<LocationId>(enemy).Index == index && !EntityManager.IsComponentEnabled<Dead>(enemy))
                    {
                        return enemy;
                    }
                }

                Tick();
            }

            // A test failure, not an error: the test's setup expected an enemy.
            throw new NUnit.Framework.AssertionException($"No enemy appeared in {locationKey}.");
        }

        /// <summary>Requests damage for the next tick, as an attack or effect would.</summary>
        /// <param name="amount">In whole points.</param>
        /// <param name="shotWay">The way the projectile that lands it flew, zero when it never moved; null for a blow.</param>
        public void RequestDamage(Entity target, int amount, bool isCritical = false, Entity source = default, ContentId effectId = default, float2? shotWay = null, ContentId skillId = default, bool isBlocked = false, bool isParried = false)
        {
            var request = EntityManager.CreateEntity();
            EntityManager.AddComponentData(request, new DamageRequest { Target = target, Source = source, Amount = PointReads.Hundredths(amount), IsCritical = isCritical, IsBlocked = isBlocked, IsParried = isParried, EffectId = effectId, SkillId = skillId, IsShot = shotWay.HasValue, ShotWay = shotWay.GetValueOrDefault() });
        }

        /// <summary>Requests a heal for the next tick, as a heal skill would.</summary>
        /// <param name="amount">In whole points.</param>
        /// <param name="effectId">The effect whose healing over time it is; none for a heal at once.</param>
        public void RequestHeal(Entity target, int amount, ContentId effectId = default)
        {
            var request = EntityManager.CreateEntity();
            EntityManager.AddComponentData(request, new HealRequest { Target = target, Amount = PointReads.Hundredths(amount), EffectId = effectId });
        }

        /// <summary>Requests mana for the next tick, as a skill that restores mana would.</summary>
        public void RequestMana(Entity target, int amount)
        {
            var request = EntityManager.CreateEntity();
            EntityManager.AddComponentData(request, new RestoreManaRequest { Target = target, Amount = amount });
        }

        /// <summary>Sets and enables the unit's ActionIntent to use a skill on a target.</summary>
        public void OrderSkill(Entity user, string skillKey, Entity target, string? itemKey = null)
        {
            var itemId = itemKey != null ? new ContentId(itemKey) : default;
            EntityManager.SetComponentData(user, new ActionIntent { SkillId = new ContentId(skillKey), Target = target, ItemId = itemId });
            EntityManager.SetComponentEnabled<ActionIntent>(user, true);
        }

        /// <summary>A unit's position relative to the origin of the location it is in.</summary>
        public float2 LocalPosition(Entity unit)
        {
            return EntityManager.GetComponentData<LocalTransform>(unit).Position.xy - LocationOf(unit).Origin;
        }

        /// <summary>Sets and enables the unit's MoveIntent toward a point given in its location's coordinates.</summary>
        public void OrderMove(Entity unit, float2 localTarget, float stopDistance = 0f)
        {
            var target = LocationOf(unit).Origin + localTarget;
            EntityManager.SetComponentData(unit, new MoveIntent { TargetPosition = target, StopDistance = stopDistance });
            EntityManager.SetComponentEnabled<MoveIntent>(unit, true);
        }

        /// <summary>An entity with base/final stats, health (both in whole points), an empty modifier buffer and StatsDirty enabled.</summary>
        public Entity CreateStatEntity(int maxHp, int currentHp)
        {
            var stats = new StatBlock { MaxHp = maxHp, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 };
            var entity = EntityManager.CreateEntity(typeof(BaseStats), typeof(FinalStats), typeof(Health), typeof(StatsDirty));
            EntityManager.SetComponentData(entity, new BaseStats { Value = stats });
            EntityManager.SetComponentData(entity, new FinalStats { Value = GetSingleton<StatRules>().CalculateFinalStats(stats) });
            EntityManager.SetHealth(entity, currentHp);
            EntityManager.AddBuffer<StatModifier>(entity);
            return entity;
        }

        /// <summary>
        /// Hires a character, switches it to autobattle, so that it fights by itself, and returns it, or Entity.Null when the
        /// request was rejected. A hire of the game stays under manual control: a test of that queues the request.
        /// </summary>
        public Entity Hire(string name, string classKey)
        {
            return HireOnAutobattle(new HireCharacterRequest { Name = name, ClassId = new ContentId(classKey) });
        }

        /// <summary>As the other Hire, with a chosen look.</summary>
        public Entity Hire(string name, string classKey, in Appearance look)
        {
            return HireOnAutobattle(new HireCharacterRequest { Name = name, ClassId = new ContentId(classKey), IsLookChosen = true, Look = look });
        }

        private Entity HireOnAutobattle(in HireCharacterRequest request)
        {
            Queue(request);
            Tick();
            var character = FindCharacter(request.Name.ToString());
            if (character != Entity.Null)
            {
                EntityManager.SetComponentData(character, new Control { Mode = ControlMode.Auto });
            }

            return character;
        }

        /// <summary>Hires a character of any class after "starter", a warrior: a class that is no starter can't be the first.</summary>
        public Entity HireAfterStarter(string name, string classKey)
        {
            Hire("starter", "warrior");
            return Hire(name, classKey);
        }

        /// <summary>Begins a new game with a character of the class in the content's default look and runs one tick; returns it, or Entity.Null when it was refused.</summary>
        public Entity StartGame(string name, string classKey)
        {
            Queue(new StartGameRequest { Name = name, ClassId = new ContentId(classKey), Look = GetSingleton<ContentDatabase>().Blob.Value.Appearance.Default });
            Tick();
            return FindCharacter(name);
        }

        /// <summary>The keys of the open locations, of these.</summary>
        public string[] OpenOf(params string[] locationKeys)
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<OpenedLocation>());
            var opened = new OpenedLocationLookup(query.GetSingletonBuffer<OpenedLocation>(true));
            return locationKeys.Where(key => opened.IsOpen(new ContentId(key))).ToArray();
        }

        /// <summary>Opens a closed location, as a claimed quest does.</summary>
        public void OpenLocation(string locationKey)
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());
            query.GetSingletonBuffer<OpenedLocation>().Add(new OpenedLocation { LocationId = new ContentId(locationKey) });
        }

        /// <summary>Closes an open location; the hub too, by its key.</summary>
        public void CloseLocation(string locationKey)
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadWrite<OpenedLocation>());
            var opened = query.GetSingletonBuffer<OpenedLocation>();
            for (int i = opened.Length - 1; i >= 0; i--)
            {
                if (opened[i].LocationId == new ContentId(locationKey))
                {
                    opened.RemoveAt(i);
                }
            }
        }

        /// <summary>The character with this name, or Entity.Null.</summary>
        public Entity FindCharacter(string name)
        {
            var fixedName = new FixedString64Bytes(name);
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CharacterName>());
            using var characters = query.ToEntityArray(Allocator.Temp);
            foreach (var character in characters)
            {
                if (EntityManager.GetComponentData<CharacterName>(character).Value == fixedName)
                {
                    return character;
                }
            }

            return Entity.Null;
        }

        /// <summary>
        /// Puts an item into an equipment slot (a layout index) directly and flags the character's permanent stats as
        /// changed: a setup shortcut that skips the move rules.
        /// </summary>
        public void Equip(Entity character, string itemKey, int slot)
        {
            var equipment = EntityManager.GetBuffer<EquipmentSlot>(character);
            var target = equipment[slot];
            target.ItemId = new ContentId(itemKey);
            target.Instance = Entity.Null;
            target.IsLocked = false;
            equipment[slot] = target;
            EntityManager.SetComponentEnabled<PermanentStatsChanged>(character, true);
        }

        /// <summary>Creates a group of the given characters and returns it, or Entity.Null when the request was rejected.</summary>
        public Entity CreateGroup(params Entity[] characters)
        {
            var existing = new HashSet<Entity>(AllGroups());
            var request = EntityManager.CreateEntity(typeof(CreateGroupRequest));
            var members = EntityManager.AddBuffer<CreateGroupRequestMember>(request);
            foreach (var character in characters)
            {
                members.Add(new CreateGroupRequestMember { Character = character });
            }

            Tick();
            foreach (var group in AllGroups())
            {
                if (!existing.Contains(group))
                {
                    return group;
                }
            }

            return Entity.Null;
        }

        /// <summary>Requests a character's move into a group (Entity.Null: to the pool) and runs one tick.</summary>
        public void MoveMember(Entity character, Entity toGroup)
        {
            Request(new MoveMemberRequest { Character = character, ToGroup = toGroup });
        }

        /// <summary>Requests a new order of a group's members and runs one tick.</summary>
        public void Reorder(Entity group, params Entity[] members)
        {
            QueueReorder(group, members);
            Tick();
        }

        /// <summary>A reorder request for the next tick, without ticking.</summary>
        public void QueueReorder(Entity group, params Entity[] members)
        {
            var request = EntityManager.CreateEntity();
            EntityManager.AddComponentData(request, new ReorderGroupRequest { Group = group });
            var listed = EntityManager.AddBuffer<ReorderGroupRequestMember>(request);
            foreach (var member in members)
            {
                listed.Add(new ReorderGroupRequestMember { Character = member });
            }
        }

        /// <summary>Requests a group's name and runs one tick.</summary>
        public void Rename(Entity group, string name)
        {
            Request(new RenameGroupRequest { Group = group, Name = name });
        }

        public void SendGroup(Entity group, string locationKey)
        {
            Request(new SendGroupRequest { Group = group, LocationId = new ContentId(locationKey) });
        }

        public void Recall(Entity group)
        {
            Request(new RecallGroupRequest { Group = group });
        }

        public void Rejoin(Entity group)
        {
            Request(new RejoinGroupRequest { Group = group });
        }

        public void Disband(Entity group)
        {
            Request(new DisbandGroupRequest { Group = group });
        }

        /// <summary>Hires a warrior "a" and sends it to the arena, alone in its group.</summary>
        public Entity HireInArena()
        {
            var hero = Hire("a", "warrior");
            SendGroup(CreateGroup(hero), "arena");
            return hero;
        }

        /// <summary>
        /// Hires warriors "a" and "b", sends them to the arena as one group and kills "a" there; returns "a", dead in the
        /// arena (fallen, its body lying there) while "b" lives on.
        /// </summary>
        public Entity CreateDeadMember()
        {
            var dead = Hire("a", "warrior");
            SendGroup(CreateGroup(dead, Hire("b", "warrior")), "arena");
            RequestDamage(dead, 100000);
            Tick();
            if (!EntityManager.IsComponentEnabled<Fallen>(dead))
            {
                throw new NUnit.Framework.AssertionException("Setup: \"a\" did not die.");
            }

            return dead;
        }

        public void Observe(Entity group)
        {
            Request(new ObserveGroupRequest { Group = group });
        }

        /// <summary>Requests a group's autobattle target mode and runs one tick.</summary>
        public void SetGroupTargetMode(Entity group, GroupTargetMode mode)
        {
            Request(new SetGroupTacticsRequest { Group = group, Mode = mode });
        }

        public void SetControlMode(Entity character, ControlMode mode)
        {
            Request(new SetControlModeRequest { Character = character, Mode = mode });
        }

        /// <summary>Requests a manual move to a point in the character's location coordinates.</summary>
        public void OrderManualMove(Entity character, float2 localPosition)
        {
            Request(new ManualMoveRequest { Character = character, Position = LocationOf(character).Origin + localPosition });
        }

        public void OrderManualAttack(Entity character, Entity target)
        {
            Request(new ManualAttackRequest { Character = character, Target = target });
        }

        public void OrderManualFollow(Entity character, Entity ally)
        {
            Request(new ManualFollowRequest { Character = character, Ally = ally });
        }

        public void OrderManualApproach(Entity character, Entity target)
        {
            Request(new ManualApproachRequest { Character = character, Target = target });
        }

        public void OrderManualStop(Entity character)
        {
            Request(new ManualStopRequest { Character = character });
        }

        /// <summary>A request for the next tick, without ticking, so several can share one tick.</summary>
        public void Queue<T>(T request) where T : unmanaged, IComponentData
        {
            EntityManager.AddComponentData(EntityManager.CreateEntity(), request);
        }

        /// <summary>A request with a buffer of lines for the next tick, without ticking, as SimRequestWriter writes one.</summary>
        public void Queue<T, TElement>(T request, params TElement[] lines)
            where T : unmanaged, IComponentData
            where TElement : unmanaged, IBufferElementData
        {
            var entity = EntityManager.CreateEntity();
            EntityManager.AddComponentData(entity, request);
            var buffer = EntityManager.AddBuffer<TElement>(entity);
            foreach (var line in lines)
            {
                buffer.Add(line);
            }
        }

        /// <summary>Every projectile in flight, in every location, in the order of their places in memory.</summary>
        public Entity[] Projectiles()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            using var projectiles = query.ToEntityArray(Allocator.Temp);
            return projectiles.ToArray();
        }

        /// <summary>Every FallenBody entity, in every location.</summary>
        public Entity[] Bodies()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<FallenBody>());
            using var bodies = query.ToEntityArray(Allocator.Temp);
            return bodies.ToArray();
        }

        /// <summary>
        /// Fails unless the bodies match the fallen (the Death plan's "no body leaks"): every FallenBody's character is
        /// fallen with Fallen.Body naming that body, in a group that is in the body's location, and every fallen member of
        /// a group in a location has its body there, and a hub group has no fallen member. The one exception is a hub group
        /// waiting to reenter after a load (ReenterLocation, then the SendGroupRequest it turns into): its fallen members
        /// have no body (Fallen.Body is Entity.Null) until its send places them.
        /// </summary>
        public void AssertNoBodyLeaks()
        {
            using var bodyQuery = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<FallenBody>());
            using var bodies = bodyQuery.ToEntityArray(Allocator.Temp);
            foreach (var body in bodies)
            {
                var character = EntityManager.GetComponentData<FallenBody>(body).Character;
                if (!EntityManager.Exists(character) || !EntityManager.IsComponentEnabled<Fallen>(character) || EntityManager.GetComponentData<Fallen>(character).Body != body)
                {
                    throw new NUnit.Framework.AssertionException($"Tick {CurrentTick}: body {body} names {character}, which is not fallen with it.");
                }

                var group = EntityManager.GetComponentData<GroupMember>(character).Group;
                var location = EntityManager.Exists(group) ? EntityManager.GetComponentData<Group>(group).Location : Entity.Null;
                if (location == Entity.Null || EntityManager.GetComponentData<Location>(location).Index != EntityManager.GetSharedComponent<LocationId>(body).Index)
                {
                    throw new NUnit.Framework.AssertionException($"Tick {CurrentTick}: body {body} of {character} lies outside its group's location.");
                }
            }

            using var sendQuery = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SendGroupRequest>());
            using var sends = sendQuery.ToComponentDataArray<SendGroupRequest>(Allocator.Temp);
            foreach (var group in AllGroups())
            {
                var location = EntityManager.GetComponentData<Group>(group).Location;
                bool waitsToReenter = location == Entity.Null && (EntityManager.HasComponent<ReenterLocation>(group) || IsSent(sends, group));
                var members = EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray();
                foreach (var member in members)
                {
                    if (!EntityManager.IsComponentEnabled<Fallen>(member.Character))
                    {
                        continue;
                    }

                    if (waitsToReenter)
                    {
                        // What a load leaves: fallen with no body yet.
                        if (EntityManager.GetComponentData<Fallen>(member.Character).Body != Entity.Null)
                        {
                            throw new NUnit.Framework.AssertionException($"Tick {CurrentTick}: {member.Character} of group {group}, waiting to reenter, names a body before its send.");
                        }

                        continue;
                    }

                    if (location == Entity.Null)
                    {
                        throw new NUnit.Framework.AssertionException($"Tick {CurrentTick}: {member.Character} is fallen in group {group}, which is in the hub.");
                    }

                    int index = EntityManager.GetComponentData<Location>(location).Index;
                    var body = EntityManager.GetComponentData<Fallen>(member.Character).Body;
                    if (!EntityManager.Exists(body) || !EntityManager.HasComponent<FallenBody>(body) || EntityManager.GetSharedComponent<LocationId>(body).Index != index)
                    {
                        throw new NUnit.Framework.AssertionException($"Tick {CurrentTick}: fallen {member.Character} of group {group} has no body in its location.");
                    }
                }
            }
        }

        public void Dispose()
        {
            World.Dispose();
            if (_content.IsCreated)
            {
                _content.Dispose();
            }
        }

        /// <summary>One fixed step: advances the time by one tick, runs <paramref name="update"/>, then resets the update allocator.</summary>
        private void Step(Action update)
        {
            _elapsedTime += _deltaTime;
            World.SetTime(new TimeData(_elapsedTime, _deltaTime));
            update();
            // The game's InitializationSystemGroup does this once per frame; this world has no such group, so
            // without it every allocation from WorldUpdateAllocator (queries, Unity Physics) would stay for good and
            // a long run (the balance report's game hours) would grow without bound. The allocator is double
            // buffered: this rewinds what the step before last allocated.
            World.Unmanaged.ResetUpdateAllocator();
        }

        private void UpdateBySystem(ComponentSystemGroup group, Dictionary<SystemHandle, ComponentSystemBase> managed, IDictionary<string, double> msBySystem)
        {
            group.SortSystems();
            using var systems = group.GetAllSystems();
            foreach (var handle in systems)
            {
                if (managed.TryGetValue(handle, out var system) && system is ComponentSystemGroup child && child.GetType().Namespace?.StartsWith("Pit.") == true)
                {
                    UpdateBySystem(child, managed, msBySystem);
                    continue;
                }

                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                handle.Update(World.Unmanaged);
                EntityManager.CompleteAllTrackedJobs();
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                string name = World.Unmanaged.ResolveSystemStateRef(handle).DebugName.ToString();
                msBySystem[name] = (msBySystem.TryGetValue(name, out double sum) ? sum : 0.0) + ms;
            }
        }

        /// <summary>Creates a request entity and runs one tick so it is handled.</summary>
        private void Request<T>(T request) where T : unmanaged, IComponentData
        {
            Queue(request);
            Tick();
        }

        private bool IsSent(NativeArray<SendGroupRequest> sends, Entity group)
        {
            foreach (var send in sends)
            {
                if (send.Group == group)
                {
                    return true;
                }
            }

            return false;
        }

        private Entity FindByPersistentId<T>(ulong persistentId) where T : unmanaged, IComponentData
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<T>(), ComponentType.ReadOnly<PersistentId>());
            using var entities = query.ToEntityArray(Allocator.Temp);
            foreach (var entity in entities)
            {
                if (EntityManager.GetComponentData<PersistentId>(entity).Value == persistentId)
                {
                    return entity;
                }
            }

            throw new InvalidOperationException($"No {typeof(T).Name} with PersistentId {persistentId}.");
        }

        private Location LocationOf(Entity unit)
        {
            int index = EntityManager.GetSharedComponent<LocationId>(unit).Index;
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Location>());
            using var locations = query.ToComponentDataArray<Location>(Allocator.Temp);
            foreach (var location in locations)
            {
                if (location.Index == index)
                {
                    return location;
                }
            }

            throw new ArgumentException($"Unit {unit} is in no known location.", nameof(unit));
        }

        private Entity[] AllGroups()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Group>());
            using var groups = query.ToEntityArray(Allocator.Temp);
            return groups.ToArray();
        }

        /// <summary>
        /// Destroys the SimConfig entity and creates it again from the same config, as a re-stream of the Simulation
        /// subscene replaces its baked entity.
        /// </summary>
        public void RestreamConfig()
        {
            using var query = EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            EntityManager.DestroyEntity(query.GetSingletonEntity());
            CreateSingleton(_config);
        }

        private void CreateSingleton<T>(T value) where T : unmanaged, IComponentData
        {
            var entity = EntityManager.CreateEntity(typeof(T));
            EntityManager.SetComponentData(entity, value);
        }

        private static List<Type> FindSystems()
        {
            var assemblies = new HashSet<Assembly>
            {
                typeof(SimClockSystem).Assembly,
                typeof(PhysicsSystemGroup).Assembly,
                typeof(LocalTransform).Assembly,
            };

            // A system is attached to its [UpdateInGroup] parent only if that parent is in the same list,
            // so the Unity.Entities groups our systems and Unity Physics live in are added explicitly, together with
            // the command buffer systems they order against.
            var systems = new List<Type>
            {
                typeof(FixedStepSimulationSystemGroup),
                typeof(BeginSimulationEntityCommandBufferSystem),
                typeof(BeginFixedStepSimulationEntityCommandBufferSystem),
                typeof(EndFixedStepSimulationEntityCommandBufferSystem),
            };
            foreach (var system in DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default))
            {
                if (assemblies.Contains(system.Assembly))
                {
                    systems.Add(system);
                }
            }

            return systems;
        }
    }
}
