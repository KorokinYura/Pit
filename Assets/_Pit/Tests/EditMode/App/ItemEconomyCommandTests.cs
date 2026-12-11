using NUnit.Framework;
using Pit.App;
using Pit.Commands;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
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
            sender.DismantleItem(7, new ContentId("iron_sword"));

            var move = Request<MoveItemRequest>(entityManager);
            Assert.That((move.From, move.FromSlot, move.ItemId, move.To, move.ToSlot, move.Count), Is.EqualTo((stash, 1, new ContentId("iron_sword"), equipment, 2, 3)));
            var itemLock = Request<SetItemLockRequest>(entityManager);
            Assert.That((itemLock.Container, itemLock.Slot, itemLock.ItemId, itemLock.IsLocked), Is.EqualTo((inventory, 4, new ContentId("rat_tail"), true)));
            Assert.That(Request<UnloadInventoryRequest>(entityManager).Character, Is.EqualTo(character));
            var enhance = Request<EnhanceItemRequest>(entityManager);
            Assert.That((enhance.Container, enhance.Slot, enhance.ItemId, enhance.Instance, enhance.ScrollContainer, enhance.ScrollSlot, enhance.ScrollItemId), Is.EqualTo((equipment, 5, new ContentId("iron_sword"), instance, stash, 6, new ContentId("weapon_scroll"))));
            var dismantle = Request<DismantleItemRequest>(entityManager);
            Assert.That((dismantle.Slot, dismantle.ItemId), Is.EqualTo((7, new ContentId("iron_sword"))));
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

            var give = Request<GiveItemRequest>(entityManager);
            Assert.That((give.Character, give.ItemId, give.Count), Is.EqualTo((character, new ContentId("rat_tail"), 7)));
            Assert.That(Request<GiveGoldRequest>(entityManager).Amount, Is.EqualTo(250));
        }

        [Test]
        public void ShopSender_WritesRequests()
        {
            using var world = new World("Shop");
            var entityManager = world.EntityManager;
            var sender = new ShopCommandSender(new SimRequestWriter(world));
            var target = new ItemContainerRef { Owner = entityManager.CreateEntity(), Kind = ContainerKind.Inventory };

            sender.Buy(new ContentId("general_store"), new ContentId("rage_potion"), 2, target);
            sender.Sell(3, new ContentId("rat_tail"), 4);
            sender.Buyback(5);

            var buy = Request<BuyItemRequest>(entityManager);
            Assert.That((buy.ShopId, buy.ItemId, buy.Count, buy.Target), Is.EqualTo((new ContentId("general_store"), new ContentId("rage_potion"), 2, target)));
            var sell = Request<SellItemRequest>(entityManager);
            Assert.That((sell.Slot, sell.ItemId, sell.Count), Is.EqualTo((3, new ContentId("rat_tail"), 4)));
            var buyback = Request<BuybackItemRequest>(entityManager);
            Assert.That(buyback.SaleId, Is.EqualTo(5UL));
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
            sender.LearnSkill(character, new ContentId("second_wind"));
            var look = new Appearance { Body = BodyType.Female, Hair = new ContentId("hair_long"), Skin = new ContentId("skin_tan") };
            sender.SetAppearance(character, look);

            var bar = Request<SetSkillBarSlotRequest>(entityManager);
            Assert.That((bar.Character, bar.Slot, bar.SkillId, bar.ItemId, bar.IsLooped), Is.EqualTo((character, 2, new ContentId("whirlwind"), new ContentId("rage_potion"), true)));
            var swap = Request<SwapSkillBarSlotsRequest>(entityManager);
            Assert.That((swap.Character, swap.From, swap.FromSkillId, swap.FromItemId), Is.EqualTo((character, 1, new ContentId("whirlwind"), default(ContentId))));
            Assert.That((swap.To, swap.ToSkillId, swap.ToItemId), Is.EqualTo((12, default(ContentId), new ContentId("rage_potion"))));
            var threshold = Request<SetHealThresholdRequest>(entityManager);
            Assert.That((threshold.Character, threshold.Percent), Is.EqualTo((character, 40)));
            var learn = Request<LearnSkillRequest>(entityManager);
            Assert.That((learn.Character, learn.SkillId), Is.EqualTo((character, new ContentId("second_wind"))));
            var appearance = Request<SetAppearanceRequest>(entityManager);
            Assert.That((appearance.Character, appearance.Value), Is.EqualTo((character, look)));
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

        [Test]
        public void SentBuy_IsProcessedBySimulation()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Gold = 100;

            new ShopCommandSender(new SimRequestWriter(sim.World)).Buy(new ContentId("general_store"), new ContentId("rage_potion"), 1, sim.InventoryOf(sim.Stash));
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
    }
}
