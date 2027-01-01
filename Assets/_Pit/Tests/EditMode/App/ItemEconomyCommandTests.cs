using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using VContainer;

namespace Pit.Tests.App
{
    public sealed class ItemEconomyCommandTests
    {
        [Test]
        public void Container_ResolvesFeatureSenders()
        {
            using var world = new World("DI");
            var builder = new ContainerBuilder();
            new SimInstaller(world).Install(builder);
            using var container = builder.Build();

            Assert.That(container.Resolve<IItemCommandSender>(), Is.TypeOf<ItemCommandSender>());
            Assert.That(container.Resolve<IShopCommandSender>(), Is.TypeOf<ShopCommandSender>());
            Assert.That(container.Resolve<ICraftCommandSender>(), Is.TypeOf<CraftCommandSender>());
            Assert.That(container.Resolve<ICharacterCommandSender>(), Is.TypeOf<CharacterCommandSender>());
            Assert.That(container.Resolve<IQuestCommandSender>(), Is.TypeOf<QuestCommandSender>());
            Assert.That(container.Resolve<INewGameCommandSender>(), Is.TypeOf<NewGameCommandSender>());
            Assert.That(container.Resolve<IDevCommandSender>(), Is.TypeOf<DevCommandSender>());
            Assert.That(container.Resolve<SimRequestWriter>(), Is.SameAs(container.Resolve<SimRequestWriter>()));
        }

        [Test]
        public void ItemSender_WritesRequests()
        {
            using var world = new World("Items");
            var entityManager = world.EntityManager;
            var sender = new ItemCommandSender(new SimRequestWriter(world));
            var character = entityManager.CreateEntity();
            var stash = new ItemContainerRef { Owner = entityManager.CreateEntity(), Kind = ContainerKind.Inventory };
            var inventory = new ItemContainerRef { Owner = character, Kind = ContainerKind.Inventory };
            var equipment = new ItemContainerRef { Owner = character, Kind = ContainerKind.Equipment };

            sender.MoveItem(stash, 1, new ContentId("iron_sword"), equipment, 2, 3);
            sender.SetLock(inventory, 4, new ContentId("rat_tail"), true);
            sender.Unload(character);
            var instance = entityManager.CreateEntity();
            sender.EnhanceItem(equipment, 5, new ContentId("iron_sword"), instance, stash, 6, new ContentId("weapon_scroll"));
            sender.LearnRecipe(stash, 9, new ContentId("recipe_bow"));
            ulong dismantleId = sender.Dismantle(new[] { new DismantleRequestLine { Slot = 7, ItemId = new ContentId("iron_sword"), Instance = instance }, new DismantleRequestLine { Slot = 8, ItemId = new ContentId("great_axe") } });

            var move = Request<MoveItemRequest>(entityManager);
            Assert.That((move.From, move.FromSlot, move.ItemId, move.To, move.ToSlot, move.Count), Is.EqualTo((stash, 1, new ContentId("iron_sword"), equipment, 2, 3)));
            var itemLock = Request<SetItemLockRequest>(entityManager);
            Assert.That((itemLock.Container, itemLock.Slot, itemLock.ItemId, itemLock.IsLocked), Is.EqualTo((inventory, 4, new ContentId("rat_tail"), true)));
            Assert.That(Request<UnloadInventoryRequest>(entityManager).Character, Is.EqualTo(character));
            var enhance = Request<EnhanceItemRequest>(entityManager);
            Assert.That((enhance.Container, enhance.Slot, enhance.ItemId, enhance.Instance, enhance.ScrollContainer, enhance.ScrollSlot, enhance.ScrollItemId), Is.EqualTo((equipment, 5, new ContentId("iron_sword"), instance, stash, 6, new ContentId("weapon_scroll"))));
            var learn = Request<LearnRecipeRequest>(entityManager);
            Assert.That((learn.Container, learn.Slot, learn.ItemId), Is.EqualTo((stash, 9, new ContentId("recipe_bow"))));
            Assert.That(Request<DismantleRequest>(entityManager).DealId, Is.EqualTo(dismantleId));
            Assert.That(dismantleId, Is.EqualTo(1UL), "numbered from the sender's own counter");
            Assert.That(Lines<DismantleRequest, DismantleRequestLine>(entityManager).Select(line => (line.Slot, line.ItemId, line.Instance)), Is.EqualTo(new[] { (7, new ContentId("iron_sword"), instance), (8, new ContentId("great_axe"), Entity.Null) }));
            Assert.That(sender.Dismantle(new DismantleRequestLine[0]), Is.EqualTo(2UL), "each deal its own id");
        }

        [Test]
        public void DevSender_WritesRequests()
        {
            using var world = new World("Dev");
            var entityManager = world.EntityManager;
            var sender = new DevCommandSender(new SimRequestWriter(world));
            var character = entityManager.CreateEntity();

            sender.GiveItem(character, new ContentId("rat_tail"), 7);
            sender.GiveGold(250);
            var group = entityManager.CreateEntity();
            sender.GiveXp(character, 5_000_000_000);
            sender.KillEnemies(group, character);
            sender.HealGroup(group);
            sender.CompleteTraining();

            var give = Request<GiveItemRequest>(entityManager);
            Assert.That((give.Character, give.ItemId, give.Count), Is.EqualTo((character, new ContentId("rat_tail"), 7)));
            Assert.That(Request<GiveGoldRequest>(entityManager).Amount, Is.EqualTo(250));
            var xp = Request<GiveXpRequest>(entityManager);
            Assert.That((xp.Character, xp.Amount), Is.EqualTo((character, 5_000_000_000)));
            var kill = Request<KillEnemiesRequest>(entityManager);
            Assert.That((kill.Group, kill.Killer), Is.EqualTo((group, character)));
            Assert.That(Request<HealGroupRequest>(entityManager).Group, Is.EqualTo(group));
            using var opens = entityManager.CreateEntityQuery(ComponentType.ReadOnly<CompleteTrainingRequest>());
            Assert.That(opens.CalculateEntityCount(), Is.EqualTo(1));
        }

        [Test]
        public void ShopDeals_WriteOneRequestEachWithTheirLines()
        {
            using var world = new World("Shop");
            var entityManager = world.EntityManager;
            var sender = new ShopCommandSender(new SimRequestWriter(world));
            var target = new ItemContainerRef { Owner = entityManager.CreateEntity(), Kind = ContainerKind.Inventory };
            var instance = entityManager.CreateEntity();
            var buyLines = new List<BuyRequestLine> { new BuyRequestLine { ItemId = new ContentId("rage_potion"), Count = 2 }, new BuyRequestLine { ItemId = new ContentId("rusty_sword"), Count = 1 } };
            var sellLines = new List<SellRequestLine> { new SellRequestLine { Slot = 3, ItemId = new ContentId("iron_sword"), Instance = instance, Count = 1 } };
            var buybackLines = new List<BuybackRequestLine> { new BuybackRequestLine { SaleId = 5 }, new BuybackRequestLine { SaleId = 7 } };

            ulong buyId = sender.Buy(new ContentId("general_store"), target, buyLines);
            // The caller may reuse its list at once: the lines were copied during the call.
            buyLines.Clear();
            ulong sellId = sender.Sell(sellLines);
            sellLines.Clear();
            ulong buybackId = sender.Buyback(buybackLines);
            buybackLines.Clear();

            Assert.That(new[] { buyId, sellId, buybackId }, Is.EqualTo(new ulong[] { 1, 2, 3 }), "numbered from the sender's own counter");
            var buy = Request<BuyRequest>(entityManager);
            Assert.That((buy.DealId, buy.ShopId, buy.Target), Is.EqualTo((buyId, new ContentId("general_store"), target)));
            Assert.That(Lines<BuyRequest, BuyRequestLine>(entityManager).Select(line => (line.ItemId, line.Count)), Is.EqualTo(new[] { (new ContentId("rage_potion"), 2), (new ContentId("rusty_sword"), 1) }));
            Assert.That(Request<SellRequest>(entityManager).DealId, Is.EqualTo(sellId));
            var sold = Lines<SellRequest, SellRequestLine>(entityManager).Single();
            Assert.That((sold.Slot, sold.ItemId, sold.Instance, sold.Count), Is.EqualTo((3, new ContentId("iron_sword"), instance, 1)));
            Assert.That(Request<BuybackRequest>(entityManager).DealId, Is.EqualTo(buybackId));
            Assert.That(Lines<BuybackRequest, BuybackRequestLine>(entityManager).Select(line => line.SaleId), Is.EqualTo(new ulong[] { 5, 7 }));
        }

        [Test]
        public void CraftSender_WritesRequest()
        {
            using var world = new World("Craft");

            new CraftCommandSender(new SimRequestWriter(world)).Craft(new ContentId("long_sword"), 2);

            var craft = Request<CraftItemRequest>(world.EntityManager);
            Assert.That((craft.RecipeId, craft.Times), Is.EqualTo((new ContentId("long_sword"), 2)));
        }

        [Test]
        public void CharacterSender_WritesRequests()
        {
            using var world = new World("Character");
            var entityManager = world.EntityManager;
            var sender = new CharacterCommandSender(new SimRequestWriter(world));
            var character = entityManager.CreateEntity();

            sender.SetSkillBarSlot(character, 2, new ContentId("whirlwind"), new ContentId("rage_potion"), true);
            var fromSeen = new SkillBarSlot { SkillId = new ContentId("whirlwind"), IsLooped = true };
            sender.SwapSkillBarSlots(character, 1, fromSeen, 12, new SkillBarSlot { ItemId = new ContentId("rage_potion") });
            sender.SetHealThreshold(character, 40);
            sender.SetAutoAttack(character, true);
            sender.LearnSkill(character, new ContentId("second_wind"));
            sender.RaiseSkill(character, new ContentId("battle_cry"));
            sender.SwitchToggle(character, new ContentId("guard_stance"), true);
            var look = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_tan") };
            sender.SetAppearance(character, look);

            var bar = Request<SetSkillBarSlotRequest>(entityManager);
            Assert.That((bar.Character, bar.Slot, bar.SkillId, bar.ItemId, bar.IsLooped), Is.EqualTo((character, 2, new ContentId("whirlwind"), new ContentId("rage_potion"), true)));
            var swap = Request<SwapSkillBarSlotsRequest>(entityManager);
            Assert.That((swap.Character, swap.From, swap.FromSkillId, swap.FromItemId), Is.EqualTo((character, 1, new ContentId("whirlwind"), default(ContentId))));
            Assert.That((swap.To, swap.ToSkillId, swap.ToItemId), Is.EqualTo((12, default(ContentId), new ContentId("rage_potion"))));
            var threshold = Request<SetThresholdRequest>(entityManager);
            Assert.That((threshold.Character, threshold.Kind, threshold.Percent), Is.EqualTo((character, ThresholdKind.Heal, 40)));
            var autoAttack = Request<SetAutoActionRequest>(entityManager);
            Assert.That((autoAttack.Character, autoAttack.Kind, autoAttack.IsOn), Is.EqualTo((character, AutoActionKind.Attack, true)));
            var learn = Request<LearnSkillRequest>(entityManager);
            Assert.That((learn.Character, learn.SkillId), Is.EqualTo((character, new ContentId("second_wind"))));
            var raise = Request<RaiseSkillLevelRequest>(entityManager);
            Assert.That((raise.Character, raise.SkillId), Is.EqualTo((character, new ContentId("battle_cry"))));
            var toggle = Request<SwitchToggleRequest>(entityManager);
            Assert.That((toggle.Character, toggle.SkillId, toggle.IsOn), Is.EqualTo((character, new ContentId("guard_stance"), true)));
            var appearance = Request<SetAppearanceRequest>(entityManager);
            Assert.That((appearance.Character, appearance.Value), Is.EqualTo((character, look)));
        }

        /// <summary>
        /// Each switch is numbered after the one sent before it, whoever it is for: requests of one tick are applied in the
        /// order the player pressed (SwitchToggleSystem).
        /// </summary>
        [Test]
        public void CharacterSender_SwitchToggle_NumbersThePresses()
        {
            using var world = new World("Character");
            var sender = new CharacterCommandSender(new SimRequestWriter(world));
            var first = world.EntityManager.CreateEntity();
            var second = world.EntityManager.CreateEntity();

            sender.SwitchToggle(first, new ContentId("guard_stance"), true);
            sender.SwitchToggle(second, new ContentId("guard_stance"), true);
            sender.SwitchToggle(first, new ContentId("berserker_stance"), true);

            using var query = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SwitchToggleRequest>());
            var sent = query.ToComponentDataArray<SwitchToggleRequest>(Allocator.Temp).ToArray().OrderBy(request => request.PressNumber).ToArray();
            Assert.That(sent.Select(request => (request.Character, request.SkillId)), Is.EqualTo(new[] { (first, new ContentId("guard_stance")), (second, new ContentId("guard_stance")), (first, new ContentId("berserker_stance")) }));
            Assert.That(sent.Select(request => request.PressNumber), Is.Unique);
        }

        /// <summary>Its request is the heal threshold's too, so it has a world of its own here.</summary>
        [Test]
        public void CharacterSender_ManaThreshold_WritesItsKind()
        {
            using var world = new World("Character");
            var character = world.EntityManager.CreateEntity();

            new CharacterCommandSender(new SimRequestWriter(world)).SetManaThreshold(character, 25);

            var threshold = Request<SetThresholdRequest>(world.EntityManager);
            Assert.That((threshold.Character, threshold.Kind, threshold.Percent), Is.EqualTo((character, ThresholdKind.Mana, 25)));
        }

        /// <summary>Its request is the auto-attack's too, so it has a world of its own here.</summary>
        [Test]
        public void CharacterSender_AutoLoot_WritesItsKind([Values] bool isOn)
        {
            using var world = new World("Character");
            var character = world.EntityManager.CreateEntity();

            new CharacterCommandSender(new SimRequestWriter(world)).SetAutoLoot(character, isOn);

            var request = Request<SetAutoActionRequest>(world.EntityManager);
            Assert.That((request.Character, request.Kind, request.IsOn), Is.EqualTo((character, AutoActionKind.Loot, isOn)));
        }

        [Test]
        public void QuestSender_WritesRequests()
        {
            using var world = new World("Quests");
            var entityManager = world.EntityManager;
            var sender = new QuestCommandSender(new SimRequestWriter(world));

            sender.Take(new ContentId("rat_hunt"));
            sender.Abandon(new ContentId("tail_collector"));
            sender.TurnIn(new ContentId("veteran"));

            Assert.That(Request<TakeQuestRequest>(entityManager).QuestId, Is.EqualTo(new ContentId("rat_hunt")));
            Assert.That(Request<AbandonQuestRequest>(entityManager).QuestId, Is.EqualTo(new ContentId("tail_collector")));
            Assert.That(Request<TurnInQuestRequest>(entityManager).QuestId, Is.EqualTo(new ContentId("veteran")));
        }

        /// <summary>Who stands beside the NPC goes with a take and a claim there.</summary>
        [Test]
        public void QuestSender_AtAnNpc_NamesTheCharacter()
        {
            using var world = new World("Quests");
            var entityManager = world.EntityManager;
            var sender = new QuestCommandSender(new SimRequestWriter(world));
            var character = entityManager.CreateEntity();

            sender.Take(new ContentId("rat_hunt"), character);
            sender.TurnIn(new ContentId("veteran"), character);

            var take = Request<TakeQuestRequest>(entityManager);
            Assert.That((take.QuestId, take.Character), Is.EqualTo((new ContentId("rat_hunt"), character)));
            var claim = Request<TurnInQuestRequest>(entityManager);
            Assert.That((claim.QuestId, claim.Character), Is.EqualTo((new ContentId("veteran"), character)));
        }

        [Test]
        public void NewGameSender_WritesRequest()
        {
            using var world = new World("NewGame");
            var look = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_tan") };

            new NewGameCommandSender(new SimRequestWriter(world)).StartGame("Mira", new ContentId("archer"), look);

            var start = Request<StartGameRequest>(world.EntityManager);
            Assert.That((start.Name.ToString(), start.ClassId, start.Look), Is.EqualTo(("Mira", new ContentId("archer"), look)));
        }

        [Test]
        public void SentBuy_IsProcessedBySimulation()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Gold = 100;

            var lines = new[] { new BuyRequestLine { ItemId = new ContentId("rage_potion"), Count = 1 } };
            new ShopCommandSender(new SimRequestWriter(sim.World)).Buy(new ContentId("general_store"), sim.InventoryOf(sim.Stash), lines);
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(50));
            var slot = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash)[0];
            Assert.That((slot.ItemId, slot.Count), Is.EqualTo((new ContentId("rage_potion"), 1)));
        }

        /// <summary>The only request of a type, which also proves each call wrote exactly one entity of it.</summary>
        private T Request<T>(EntityManager entityManager) where T : unmanaged, IComponentData
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return query.GetSingleton<T>();
        }

        /// <summary>The lines of the only request of a type.</summary>
        private TElement[] Lines<T, TElement>(EntityManager entityManager)
            where T : unmanaged, IComponentData
            where TElement : unmanaged, IBufferElementData
        {
            using var query = entityManager.CreateEntityQuery(ComponentType.ReadOnly<T>());
            return entityManager.GetBuffer<TElement>(query.GetSingletonEntity()).AsNativeArray().ToArray();
        }
    }
}
