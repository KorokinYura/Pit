using System;
using System.Collections.Generic;
using System.Text;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// The group panel's prefab: two buttons and the player's gold over a scrolled list of the groups. It tells
    /// <see cref="GroupPanelController"/> what the player clicked, makes its entries on demand and reuses them. It decides
    /// nothing.
    /// </summary>
    public sealed class GroupPanelView : MonoBehaviour
    {
        // From here the gold is written in whole millions, so it fits its place.
        private const long MillionsFrom = 100_000_000;
        private const long Million = 1_000_000;

        public Button HubButton = null!;
        public Button GroupsButton = null!;
        public HoverTip HubTip = null!;
        public HoverTip GroupsTip = null!;
        [Tooltip("The player's gold, right of the buttons.")]
        public TMP_Text Gold = null!;
        public HoverTip GoldTip = null!;
        public PixelText GoldPixels = null!;
        public PixelScroll Scroll = null!;
        [Tooltip("Stacks the groups.")]
        public VerticalLayoutGroup List = null!;
        [Tooltip("The first group; the panel makes the rest from it.")]
        public GroupEntryView FirstGroup = null!;

        private readonly List<GroupEntryView> _groups = new List<GroupEntryView>();
        private readonly StringBuilder _gold = new StringBuilder();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private Tooltip _tooltip = null!;
        private uint _version;
        private uint _hiddenVersion;
        private Entity _watched;
        private long _drawnGold = -1;

        /// <summary>Every entry made so far; those past the groups are hidden.</summary>
        public IReadOnlyList<GroupEntryView> Groups => _groups;

        public Action? HubAsked { get; set; }

        public Action? GroupsAsked { get; set; }

        public Action<Entity>? GroupClicked { get; set; }

        public Action<Entity>? MemberClicked { get; set; }

        public Action<Entity>? MemberRightClicked { get; set; }

        public Action<Entity>? SettingsAsked { get; set; }

        /// <summary>The player hides or shows the effects of the group with this PersistentId.</summary>
        public Action<ulong>? EffectsToggled { get; set; }

        /// <summary>Places it and wires everything; once, before the first draw.</summary>
        /// <param name="barHeight">The bottom bar's height, which it stays above.</param>
        public void Attach(UiConfig config, ContentAssetIndex assets, Tooltip tooltip, float barHeight)
        {
            _config = config;
            _assets = assets;
            _tooltip = tooltip;
            float margin = config.GroupPanelMargin;
            var rect = (RectTransform)transform;
            rect.offsetMin = new Vector2(margin, barHeight + margin);
            rect.offsetMax = new Vector2(margin + config.GroupPanelWidth, -margin);
            // The list's mask, which is inside the panel, lets the effects right of the panel through.
            Scroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(0f, 0f, -(config.GroupPanelWidth + config.GroupEffectsWidth), 0f);
            List.spacing = config.GroupEntrySpacing;
            FirstGroup.gameObject.SetActive(false);
            HubTip.Attach(tooltip, "Hub", "Look at the hub.", rect);
            GroupsTip.Attach(tooltip, "Groups", "Open the groups window (G).", rect);
            Gold.color = config.DigitColor;
            GoldPixels.Ring(config.TextShadowColor);
            GoldTip.Attach(tooltip, "Gold", "", rect);
            HubButton.onClick.AddListener(() => HubAsked?.Invoke());
            GroupsButton.onClick.AddListener(() => GroupsAsked?.Invoke());
        }

        /// <summary>
        /// Draws the groups when they, the watched one (<see cref="Entity.Null"/>: none) or the hidden effects changed since
        /// the last draw.
        /// </summary>
        public void Draw(ObservableData<RosterSnapshot> data, Entity watched, HiddenEffects hidden)
        {
            if (data.Version == _version && watched == _watched && hidden.Version == _hiddenVersion)
            {
                return;
            }

            _version = data.Version;
            _watched = watched;
            _hiddenVersion = hidden.Version;
            var roster = data.Value;
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                if (i == _groups.Count)
                {
                    MakeGroup();
                }

                var group = roster.Groups[i];
                _groups[i].Show(roster, group, group.Group == watched, !hidden.Has(group.Id));
            }

            for (int i = roster.Groups.Count; i < _groups.Count; i++)
            {
                _groups[i].Hide();
            }
        }

        /// <summary>The player's gold, written only when it changed: grouped, or in whole millions from a hundred of them.</summary>
        public void DrawGold(long gold)
        {
            if (gold == _drawnGold)
            {
                return;
            }

            _drawnGold = gold;
            var number = default(NumberText);
            _gold.Clear();
            if (gold < MillionsFrom)
            {
                number.AppendGrouped(_gold, gold);
            }
            else
            {
                number.AppendGrouped(_gold, gold / Million).Append('M');
            }

            Gold.SetText(_gold);
            GoldTip.Say("Gold", number.AppendGrouped(_gold.Clear(), gold).ToString());
        }

        public void ShowGroupsButton(bool isUsable)
        {
            GroupsButton.interactable = isUsable;
        }

        private void MakeGroup()
        {
            var group = _groups.Count == 0 ? FirstGroup : Instantiate(_config.GroupPanelPrefab.FirstGroup, FirstGroup.transform.parent, false);
            group.Attach(_config, _assets, _tooltip, (RectTransform)transform);
            group.Clicked = clicked => GroupClicked?.Invoke(clicked.Group);
            group.MemberClicked = member => MemberClicked?.Invoke(member.Drawn.Character);
            group.MemberRightClicked = member => MemberRightClicked?.Invoke(member.Drawn.Character);
            group.GearClicked = clicked => SettingsAsked?.Invoke(clicked.Group);
            group.EffectsClicked = clicked => EffectsToggled?.Invoke(clicked.GroupId);
            group.MemberHovered = OnMemberHovered;
            _groups.Add(group);
        }

        private void OnMemberHovered(MemberEntryView member, EffectsRowView effects, bool isOver)
        {
            if (isOver)
            {
                _tooltip.ShowBeside(member.Rect, effects.HasIcons ? effects.Rect : (RectTransform)transform, member.Name.text, Describe(member.Drawn));
            }
            else
            {
                _tooltip.Hide();
            }
        }

        private string Describe(in RosterCharacter member)
        {
            string health = member.IsDead ? "Dead" : $"Health: {member.Health}/{member.MaxHealth}";
            return $"{member.DescribeClass()}\nExperience: {member.Xp}/{member.XpToNext}\n{health}\nRight click: inventory";
        }
    }
}
