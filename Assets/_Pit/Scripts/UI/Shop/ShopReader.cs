using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.UI.Shop
{
    /// <summary>
    /// Reads the hub's shop for its window, read-only and with no allocation once warm. The goods and the items' prices come
    /// from the simulation's content, so the window shows what a buy costs; they are read again only when the content entity
    /// or its blob changed, the rules when any of their fields did. The recent sales are read only while the Buyback tab asks
    /// for them; the deals' kept answers every frame.
    /// </summary>
    public sealed class ShopReader
    {
        private readonly EntityManager _entityManager;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _buyback;
        private readonly EntityQuery _answers;
        // The goods by rank as they are read, made once.
        private readonly List<(int Rank, int Order, ShopGood Good)> _sorted = new List<(int Rank, int Order, ShopGood Good)>();
        // What the goods were read from: a re-bake replaces the content entity (the query's order version), a blob set
        // in place keeps it.
        private int? _contentVersion;
        private BlobAssetReference<ContentBlob> _contentBlob;

        public ShopReader(World world, ContentAssetIndex assets)
        {
            _entityManager = world.EntityManager;
            _assets = assets;
            // Owned by the world and disposed with it.
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _economy = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>());
            _buyback = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<BuybackList>(), ComponentType.ReadOnly<BuybackEntry>());
            _answers = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ShopDealAnswers>());
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<ShopSnapshot> Snapshot { get; } = new ObservableData<ShopSnapshot>(new ShopSnapshot());

        /// <summary>The rules' buyback capacity now (0 without the rules), read once when the window is made.</summary>
        public int ReadBuybackCapacity()
        {
            return _economy.TryGetSingleton<EconomyRules>(out var rules) ? rules.BuybackCapacity : 0;
        }

        /// <summary>The goods, the prices and the rules, read again when the content or the rules changed.</summary>
        public void ReadGoods()
        {
            var snapshot = Snapshot.Value;
            bool isChanged = false;
            if (_economy.TryGetSingleton<EconomyRules>(out var rules) && !IsSame(rules, snapshot.Rules))
            {
                snapshot.Rules = rules;
                isChanged = true;
            }

            int version = _content.GetCombinedComponentOrderVersion(false);
            if (_content.TryGetSingleton<ContentDatabase>(out var content) && content.Blob.IsCreated && (version != _contentVersion || content.Blob != _contentBlob))
            {
                _contentVersion = version;
                _contentBlob = content.Blob;
                Fill(snapshot, ref content.Blob.Value);
                isChanged = true;
            }

            if (isChanged)
            {
                Snapshot.Set(snapshot);
            }
        }

        /// <summary>
        /// Every field of the rules, so whatever a price formula reads is drawn anew when it changes (a test changes each
        /// field). No boxing, which the struct's own Equals would do.
        /// </summary>
        private bool IsSame(in EconomyRules a, in EconomyRules b)
        {
            return a.StartingGold == b.StartingGold && a.HireCost == b.HireCost && a.FreeHires == b.FreeHires
                && a.SellPricePercent == b.SellPricePercent && a.CrystalItemId == b.CrystalItemId
                && a.CrystalValue == b.CrystalValue && a.BuybackCapacity == b.BuybackCapacity;
        }

        /// <summary>The deals' kept answers into the snapshot, every frame: one read, no new version (a page compares deal ids).</summary>
        public void ReadAnswers()
        {
            if (_answers.TryGetSingleton<ShopDealAnswers>(out var answers))
            {
                Snapshot.Value.Answers = answers;
            }
        }

        /// <summary>The recent sales, newest first; nothing before the list exists.</summary>
        public void ReadSales()
        {
            if (!_buyback.TryGetSingletonEntity<BuybackList>(out var list))
            {
                return;
            }

            var snapshot = Snapshot.Value;
            var entries = _entityManager.GetBuffer<BuybackEntry>(list, true);
            bool isChanged = false;
            for (int i = 0; i < entries.Length; i++)
            {
                var entry = entries[entries.Length - 1 - i];
                int level = entry.Instance != Entity.Null && _entityManager.HasComponent<Enhancement>(entry.Instance) ? _entityManager.GetComponentData<Enhancement>(entry.Instance).Level : 0;
                var item = new SlotItem(entry.ItemId, entry.Count, entry.Instance, level, false);
                isChanged |= snapshot.SetSale(i, new Sale(entry.SaleId, item, entry.Price));
            }

            isChanged |= snapshot.EndSalesAt(entries.Length);
            if (isChanged)
            {
                Snapshot.Set(snapshot);
            }
        }

        /// <summary>The hub's shop's goods: the main-slot gear by rank from the lowest, in the shop's order within a rank, then the rest, without headers.</summary>
        private void Fill(ShopSnapshot snapshot, ref ContentBlob content)
        {
            snapshot.ClearGoods();
            for (int i = 0; i < content.Items.Length; i++)
            {
                ref var item = ref content.Items[i];
                snapshot.AddPrice(item.Id, new ItemPrice(item.Price, item.IsSellable));
            }

            var shop = _assets.HubShop;
            snapshot.ShopId = shop != null ? new ContentId(shop.name) : default;
            int shopIndex = shop != null ? content.FindShop(snapshot.ShopId) : -1;
            if (shopIndex < 0)
            {
                return;
            }

            _sorted.Clear();
            ref var goods = ref content.Shops[shopIndex].ItemIds;
            for (int i = 0; i < goods.Length; i++)
            {
                int index = content.FindItem(goods[i]);
                if (index < 0)
                {
                    continue;
                }

                ref var item = ref content.Items[index];
                bool hasRank = default(EquipmentFit).HasRank(item.Kind, item.Equipment);
                _sorted.Add((hasRank ? item.Rank : int.MaxValue, i, new ShopGood(item.Id, item.Price, Math.Max(item.MaxStack, 1), hasRank, hasRank ? item.Rank : 0)));
            }

            _sorted.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order));
            foreach (var (_, _, good) in _sorted)
            {
                snapshot.AddGood(good);
            }
        }
    }
}
