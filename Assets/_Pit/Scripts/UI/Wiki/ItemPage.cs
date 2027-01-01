using System.Text;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// An open item's entry, its head on the prefab and the rest in the window's column: the big slot, the name and the card's
    /// text, then how it is made, whether the shop sells it, who drops it, which quests and whether dismantling give it, and what
    /// it is used in. A part with nothing to say is left out with its header; with no source at all the page says so.
    /// </summary>
    public sealed class ItemPage : WikiPage
    {
        private const string FromDismantling = "Dismantling equipment of rank 1 or higher gives it.";
        private const string FromBreaking = "Equipment that breaks while being enhanced gives it too.";
        private const string NoSource = "No known source.";

        [Tooltip("The big slot's background, tinted by the rarity.")]
        public Image Back = null!;
        [Tooltip("The item's icon at twice its size.")]
        public Image Icon = null!;
        public TMP_Text Name = null!;
        public FullNameTip NameTip = null!;
        [Tooltip("The card's text, wrapped on the column's lines; it reads markup, as the card.")]
        public TMP_Text Card = null!;
        [Tooltip("The line the card's text starts on.")]
        public int CardLine;
        [Tooltip("The lines the slot takes (manifest wiki.itemHead.lines); a longer card makes the head longer.")]
        public int HeadLines;

        private readonly StringBuilder _text = new StringBuilder();
        private readonly ChanceText _chances = new ChanceText();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private WikiFacts _facts = null!;
        private WikiKnowledge _knowledge = null!;
        private SlotLooks _looks = null!;
        private ItemText _itemText = null!;
        private ContentId _item;
        // What the card's text takes from elsewhere, as written.
        private uint _cardVersion;
        private bool _hasSource;

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, WikiFacts facts, WikiKnowledge knowledge, SlotLooks looks, ItemText itemText, Tooltip tooltip)
        {
            _config = config;
            _assets = assets;
            _facts = facts;
            _knowledge = knowledge;
            _looks = looks;
            _itemText = itemText;
            NameTip.Attach(tooltip);
            Name.color = config.ItemNameColor;
            Card.color = config.TextColor;
        }

        public override void Show(ContentId item)
        {
            _item = item;
            Name.SetText(_assets.ItemName(item));
            NameTip.Refresh();
            Icon.sprite = _looks.IconOf(default, item);
            Icon.enabled = Icon.sprite != null;
            Back.color = _looks.BackOf(default, item);
            var shown = new ShownItem(item);
            _cardVersion = _itemText.VersionOf(shown);
            _itemText.WriteBody(_text, shown);
            Card.SetText(_text);

            Column.Begin(CardLine);
            Column.AddText(Card);
            Column.GoDownTo(HeadLines);
            _hasSource = false;
            AddRecipes(item);
            AddShop(item);
            AddEnemies(item);
            AddQuests(item);
            AddDismantling(item);
            if (!_hasSource)
            {
                Column.AddLine().ShowMuted(NoSource);
            }

            AddUses(item);
            Column.End();
        }

        /// <summary>The whole page again when the card's text would be another: its length moves the rest.</summary>
        public override void Refresh()
        {
            if (_itemText.VersionOf(new ShownItem(_item)) != _cardVersion)
            {
                Show(_item);
            }
        }

        /// <summary>Each known recipe that makes it, under a header of its own.</summary>
        private void AddRecipes(ContentId item)
        {
            var recipes = _facts.RecipesFor(item);
            for (int i = 0; i < recipes.Count; i++)
            {
                if (!_knowledge.IsRecipeKnown(recipes[i]))
                {
                    continue;
                }

                AddSource("Made at the forge");
                var ingredients = _facts.IngredientsOf(recipes[i]);
                for (int j = 0; j < ingredients.Count; j++)
                {
                    var row = Column.AddDrop();
                    if (_knowledge.IsItemOpen(ingredients[j].Item))
                    {
                        row.Show(ingredients[j].Item, _assets.ItemName(ingredients[j].Item), CountOf(ingredients[j].Count));
                    }
                    else
                    {
                        row.ShowClosed();
                    }
                }
            }
        }

        /// <summary>No price: the card has it.</summary>
        private void AddShop(ContentId item)
        {
            if (_facts.IsSold(item))
            {
                AddSource("Sold at");
                Column.AddLine().ShowPlain(_config.NameOf(BuildingKind.Shop));
            }
        }

        /// <summary>The open ones, the likeliest first, then the closed ones: a closed line between two chances would tell its own.</summary>
        private void AddEnemies(ContentId item)
        {
            var sources = _facts.DroppedBy(item);
            bool hasHeader = false;
            int closed = 0;
            for (int i = 0; i < sources.Count; i++)
            {
                var enemy = sources[i].EnemyId;
                if (!_knowledge.IsListed(enemy))
                {
                    continue;
                }

                if (!hasHeader)
                {
                    hasHeader = true;
                    AddSource("Dropped by", "Chance per kill");
                }

                if (_knowledge.IsDropOpen(enemy, item))
                {
                    Column.AddLine().ShowLink(_assets.EnemyName(enemy), enemy, WikiTab.Enemies, _chances.Of(sources[i].Chance));
                }
                else
                {
                    closed++;
                }
            }

            for (int i = 0; i < closed; i++)
            {
                Column.AddLine().ShowClosed(WikiEntry.ClosedValue);
            }
        }

        private void AddQuests(ContentId item)
        {
            var quests = _facts.QuestsGiving(item);
            if (quests.Count == 0)
            {
                return;
            }

            AddSource("Quests");
            for (int i = 0; i < quests.Count; i++)
            {
                var line = Column.AddLine();
                if (_knowledge.IsQuestOpen(quests[i]))
                {
                    line.ShowPlain(_assets.QuestName(quests[i]));
                }
                else
                {
                    line.ShowClosed("");
                }
            }
        }

        private void AddDismantling(ContentId item)
        {
            if (_facts.IsFromDismantling(item))
            {
                AddSource("Dismantling");
                Column.AddLine().ShowPlain(FromDismantling);
                Column.AddLine().ShowPlain(FromBreaking);
            }
        }

        /// <summary>What the known recipes make of it.</summary>
        private void AddUses(ContentId item)
        {
            var recipes = _facts.RecipesUsing(item);
            bool hasHeader = false;
            for (int i = 0; i < recipes.Count; i++)
            {
                if (!_knowledge.IsRecipeKnown(recipes[i]))
                {
                    continue;
                }

                if (!hasHeader)
                {
                    hasHeader = true;
                    Column.AddHeader("Used in");
                }

                var line = Column.AddLine();
                var result = _facts.ResultOf(recipes[i]);
                if (_knowledge.IsItemOpen(result))
                {
                    line.ShowLink(_assets.ItemName(result), result, WikiTab.Items);
                }
                else
                {
                    line.ShowClosed("");
                }
            }
        }

        private void AddSource(string header, string right = "")
        {
            _hasSource = true;
            Column.AddHeader(header, right);
        }

        private string CountOf(int count)
        {
            return default(NumberText).AppendGrouped(_text.Clear().Append('x'), count).ToString();
        }
    }
}
