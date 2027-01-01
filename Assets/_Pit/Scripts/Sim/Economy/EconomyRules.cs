using System;
using Pit.Sim.Content;
using Pit.Sim.Progression;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Economy
{
    /// <summary>Gold and crystal balance: starting gold, hiring cost, sell price and crystal value (singleton).</summary>
    public struct EconomyRules : IComponentData, IEquatable<EconomyRules>
    {
        public long StartingGold;
        public int HireCost;
        /// <summary>How many first characters are hired for free; quests add their own to the wallet.</summary>
        public int FreeHires;
        /// <summary>Share of an item's price paid back when it is sold.</summary>
        public int SellPricePercent;
        public ContentId CrystalItemId;
        /// <summary>The gold worth of one crystal; an item yields its price divided by it.</summary>
        public int CrystalValue;
        /// <summary>
        /// How many recent sales can be bought back; 0 turns buyback off. A lowered value trims the list at the next sale.
        /// </summary>
        public int BuybackCapacity;

        /// <summary>The cost of the next character when <paramref name="hiredCount"/> characters were ever hired.</summary>
        /// <param name="freeHires">The wallet's.</param>
        public int CalculateHireCost(int hiredCount, int freeHires)
        {
            return FreeHiresLeft(hiredCount, freeHires) > 0 ? 0 : HireCost;
        }

        /// <summary>How many hires are still free when <paramref name="hiredCount"/> characters were ever hired; never below 0.</summary>
        /// <param name="freeHires">The wallet's.</param>
        public int FreeHiresLeft(int hiredCount, int freeHires)
        {
            return math.max(0, FreeHires - hiredCount) + freeHires;
        }

        /// <summary>
        /// Pays the next hire and counts it among those ever hired: one of the first free ones, else one of the wallet's, else
        /// the gold, which HireRule asked for.
        /// </summary>
        public void PayHire(ref PlayerWallet wallet)
        {
            int hiredCount = wallet.HiredCount++;
            if (hiredCount < FreeHires)
            {
                return;
            }

            if (wallet.FreeHires > 0)
            {
                wallet.FreeHires--;
                return;
            }

            wallet.Gold -= HireCost;
        }

        /// <summary>What buying <paramref name="count"/> items of the given price costs.</summary>
        public long CalculateBuyPrice(int price, int count)
        {
            return (long)price * count;
        }

        /// <summary>What selling <paramref name="count"/> items of the given price pays, rounded down.</summary>
        public long CalculateSellPrice(int price, int count)
        {
            return (long)price * count * SellPricePercent / 100;
        }

        /// <summary>Crystals from dismantling or breaking an item of the given price, rounded down.</summary>
        public int CalculateCrystalYield(int price)
        {
            return CrystalValue > 0 ? price / CrystalValue : 0;
        }

        /// <summary>
        /// Crystals from dismantling one item of the given price: only an item that can be enhanced
        /// (<paramref name="maxEnhancementLevel"/> above 0) can be dismantled; any other yields 0.
        /// </summary>
        public int CalculateDismantleYield(int price, int maxEnhancementLevel)
        {
            return maxEnhancementLevel > 0 ? CalculateCrystalYield(price) : 0;
        }

        /// <summary>
        /// Every field, so a reader that keeps what it made from the rules (the shop's prices, the forge's dismantle rule)
        /// makes it again whenever any changed; no boxing, which the struct's default Equals would do.
        /// </summary>
        public bool Equals(EconomyRules other)
        {
            return StartingGold == other.StartingGold && HireCost == other.HireCost && FreeHires == other.FreeHires
                && SellPricePercent == other.SellPricePercent && CrystalItemId == other.CrystalItemId
                && CrystalValue == other.CrystalValue && BuybackCapacity == other.BuybackCapacity;
        }

        public override bool Equals(object obj)
        {
            return obj is EconomyRules other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(StartingGold, HireCost, FreeHires, SellPricePercent, CrystalItemId, CrystalValue, BuybackCapacity);
        }
    }
}
