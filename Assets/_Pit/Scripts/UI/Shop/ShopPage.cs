using System;
using System.Text;
using Pit.Commands;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.UI.Common;

namespace Pit.UI.Shop
{
    /// <summary>
    /// What the three tabs share: the list, taking units back, the wait for the one deal sent (decision 15) and the list's
    /// tooltip lines, and a tab's category filter and search (decisions 21 and 24), which only the tabs that have them use.
    /// A tab says what its left grid shows, what a right click lists, what its lines cost and how its deal is sent.
    /// </summary>
    public abstract class ShopPage : IShopPage
    {
        // The deal it waits for; 0, which no sent deal has, for none.
        private ulong _dealId;
        // The shop's version the open tooltip's prices are of.
        private uint _tipsVersion;

        protected ShopPage(ShopView view, ShopReader reader, ShopTips tips, IShopCommandSender sender, int capacity)
        {
            View = view;
            Reader = reader;
            Tips = tips;
            Sender = sender;
            List = new PickList(capacity);
            GoodsTips = new TipLines(WriteGoodAt);
            ListTips = new TipLines(WriteLine);
        }

        public PickList List { get; }

        public abstract long Total { get; }

        public bool IsWaiting => _dealId != 0;

        public virtual bool HasFilter => false;

        public ItemCategory Category { get; private set; }

        public string Search => SearchText;

        /// <summary>Grows with each change of the filter or the search, so the left grid draws again.</summary>
        protected uint FilterVersion { get; private set; }

        public void Filter(ItemCategory category)
        {
            if (HasFilter && category != Category)
            {
                Category = category;
                FilterVersion++;
            }
        }

        public void Find(string text)
        {
            if (HasFilter && !string.Equals(text, Search, StringComparison.Ordinal))
            {
                SearchText = text;
                FilterVersion++;
            }
        }

        public bool MayReset => List.Lines.Count > 0 && !IsWaiting;

        public abstract string ConfirmLabel { get; }

        public IItemTipLines GoodsTips { get; }

        public IItemTipLines ListTips { get; }

        protected ShopView View { get; }

        protected ShopReader Reader { get; }

        protected ShopTips Tips { get; }

        protected IShopCommandSender Sender { get; }

        protected EconomyRules Rules => Reader.Snapshot.Value.Rules;

        /// <summary>Whether its deal costs gold (Buy, Buyback), so a total over the gold can't be confirmed.</summary>
        protected virtual bool CostsGold => false;

        /// <summary>Where a line of its list is: what a right click on it does.</summary>
        protected abstract ItemPlace LinePlace { get; }

        public abstract bool Read();

        public void Draw()
        {
            DrawGoods();
            View.DrawList(List, LinePlace);
            // A price changes without the item changing, so no slot draws again: the tooltip under the pointer is told here.
            uint version = Reader.Snapshot.Version;
            if (version != _tipsVersion)
            {
                _tipsVersion = version;
                View.RefreshTips();
            }
        }

        public abstract string Pick(int view, bool isWhole);

        public virtual void Return(int line, bool isWhole)
        {
            if (IsWaiting || line < 0 || line >= List.Lines.Count)
            {
                return;
            }

            List.Take(line, isWhole ? List.Lines[line].Count : 1);
        }

        public string WhyNotConfirm(long gold)
        {
            return IsWaiting ? ShopReasons.Waiting : List.Lines.Count == 0 ? ListTexts.Empty : CostsGold && Total > gold ? ShopReasons.NoGold : "";
        }

        public void Confirm(ItemContainerRef target)
        {
            if (WhyNotConfirm(long.MaxValue).Length == 0)
            {
                _dealId = Send(target);
            }
        }

        public string Settle(in ShopDealAnswer answer)
        {
            if (!IsWaiting || answer.DealId != _dealId)
            {
                return "";
            }

            _dealId = 0;
            if (answer.IsDone)
            {
                List.Clear();
                return "";
            }

            // A refusal's reason: the one string an answer makes.
            return answer.Reason.ToString();
        }

        public void Forget()
        {
            List.Clear();
            _dealId = 0;
        }

        /// <summary>Where the tab keeps its search text, read and written as one (set only through Find).</summary>
        protected abstract string SearchText { get; set; }

        /// <summary>Its left grid: placed, and its shown views drawn when what they show changed; the empty text.</summary>
        protected abstract void DrawGoods();

        /// <summary>Sends the list as one deal; returns its id.</summary>
        protected abstract ulong Send(ItemContainerRef target);

        /// <summary>The tooltip lines of the left grid's item at a place.</summary>
        protected abstract void WriteGood(int place, StringBuilder text);

        /// <summary>The tooltip lines of a line of its list.</summary>
        protected abstract void WriteLine(in PickLine line, StringBuilder text);

        private void WriteGoodAt(int view, StringBuilder text)
        {
            int place = View.Goods.PlaceOf(view);
            if (place >= 0)
            {
                WriteGood(place, text);
            }
        }

        private void WriteLine(int view, StringBuilder text)
        {
            int line = View.List.PlaceOf(view);
            if (line >= 0 && line < List.Lines.Count)
            {
                WriteLine(List.Lines[line], text);
            }
        }
    }
}
