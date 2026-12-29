using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Pit.UI.Quests
{
    /// <summary>
    /// A quest's reward rows in a column of whole lines, made from the column's template as they are needed: the quests window's
    /// details and an NPC's window. Item slots have their tooltip; a left click on a slot is told to the owner.
    /// </summary>
    public sealed class RewardRows
    {
        private readonly RewardRowView _template;
        private readonly float _lineHeight;
        private readonly int _rowLines;
        private readonly Sprite _gold;
        private readonly Sprite _characters;
        private readonly UiConfig _config;
        private readonly ContentAssetIndex _assets;
        private readonly QuestLines _lines;
        private readonly SlotLooks _looks;
        private readonly Tooltip _tooltip;
        private readonly ItemTooltip _itemTooltip;
        private readonly Action<int> _clicked;
        private readonly List<RewardRowView> _views = new List<RewardRowView>();
        private readonly StringBuilder _text = new StringBuilder(64);

        /// <param name="template">A row in the column, hidden from now on; its height is whole lines.</param>
        /// <param name="clicked">A row's slot was left clicked: the row's index.</param>
        public RewardRows(RewardRowView template, float lineHeight, Sprite gold, Sprite characters, UiConfig config, ContentAssetIndex assets, QuestLines lines, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip, Action<int> clicked)
        {
            _template = template;
            _lineHeight = lineHeight;
            _gold = gold;
            _characters = characters;
            _config = config;
            _assets = assets;
            _lines = lines;
            _looks = looks;
            _tooltip = tooltip;
            _itemTooltip = itemTooltip;
            _clicked = clicked;
            _rowLines = Mathf.RoundToInt(((RectTransform)template.transform).rect.height / lineHeight);
            template.gameObject.SetActive(false);
        }

        /// <summary>Every row made so far; those past the shown quest's rewards are hidden.</summary>
        public IReadOnlyList<RewardRowView> Views => _views;

        /// <summary>The quest's rewards from this line down; the first line under them.</summary>
        public int Show(QuestFacts quest, int line)
        {
            int count = _lines.RewardCount(quest);
            for (int i = 0; i < count; i++)
            {
                if (i == _views.Count)
                {
                    Make();
                }

                var view = _views[i];
                view.gameObject.SetActive(true);
                Fill(view, _lines.RewardAt(quest, i));
                var rect = (RectTransform)view.transform;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -line * _lineHeight);
                line += _rowLines;
            }

            HideFrom(count);
            return line;
        }

        public void Hide()
        {
            HideFrom(0);
        }

        /// <summary>For the view's next opening: no slot keeps anything of this one.</summary>
        public void Forget()
        {
            foreach (var view in _views)
            {
                view.Slot.Forget();
            }
        }

        private void HideFrom(int first)
        {
            for (int i = first; i < _views.Count; i++)
            {
                _views[i].gameObject.SetActive(false);
            }
        }

        private void Fill(RewardRowView view, in QuestRewardRow reward)
        {
            bool isItem = reward.Kind == QuestRewardKind.Item;
            view.Slot.Show(isItem ? new SlotItem(reward.ItemId, 1, Entity.Null, 0, false) : default);
            view.Mark.gameObject.SetActive(!isItem);
            if (!isItem)
            {
                view.Mark.sprite = reward.Kind == QuestRewardKind.Gold ? _gold : _characters;
            }

            view.Name.SetText(_lines.AppendRewardName(_text.Clear(), reward));
            view.Name.color = isItem && _assets.TryGetItem(reward.ItemId, out var item) ? _config.NameColorOf(item.Rarity) : _config.TextColor;
            view.Amount.SetText(_lines.AppendRewardAmount(_text.Clear(), reward));
        }

        private void Make()
        {
            var reward = Object.Instantiate(_template, _template.transform.parent, false);
            reward.name = $"Reward{_views.Count}";
            int index = _views.Count;
            reward.Slot.AttachShown(_config, _looks, _tooltip, _itemTooltip, null);
            reward.Slot.Slot.Clicked = button =>
            {
                if (button == PointerEventData.InputButton.Left)
                {
                    _clicked(index);
                }
            };
            reward.Amount.color = _config.DigitColor;
            _views.Add(reward);
        }
    }
}
