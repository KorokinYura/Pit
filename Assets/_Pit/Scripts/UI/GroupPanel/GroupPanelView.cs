using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Locations;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// The group panel's prefab: four buttons (Hub, Groups, Quests with its mark while a taken quest is ready
    /// to claim, and Wiki), with the dev tools' wrench before them once they show it, over a scrolled list of the groups. It tells
    /// <see cref="GroupPanelController"/> what the player clicked, makes its entries on demand and reuses them. It decides
    /// nothing.
    /// </summary>
    public sealed class GroupPanelView : MonoBehaviour
    {
        private const string HubName = "Village";
        private const string HubDescription = "Look at the village.";
        private const string GroupsName = "Groups";
        private const string GroupsDescription = "Open or close the groups window.";
        private const string QuestsName = "Quests";
        private const string QuestsDescription = "Open or close the quests window.";
        private const string WikiName = "Wiki";
        private const string WikiDescription = "Open or close the wiki: enemies and items.";
        private const string ToolName = "Debug";
        private const string ToolDescription = "Open or close the debug window.";

        public Button HubButton = null!;
        public Button GroupsButton = null!;
        public HoverTip HubTip = null!;
        public HoverTip GroupsTip = null!;
        public Button QuestsButton = null!;
        public HoverTip QuestsTip = null!;
        [Tooltip("The last one, past the panel's right edge; hidden until the training comes to the wiki.")]
        public Button WikiButton = null!;
        public HoverTip WikiTip = null!;
        [Tooltip("Over the Quests button's top right (a child of it): a taken quest is ready to claim.")]
        public Image QuestsMark = null!;
        [Tooltip("The dev tools' wrench, hidden: only they show it, in the first place (ShowTool).")]
        public Button ToolButton = null!;
        public HoverTip ToolTip = null!;
        [Tooltip("From a button of the header to the next.")]
        public float HeaderPitch;
        public PixelScroll Scroll = null!;
        [Tooltip("Stacks the groups.")]
        public VerticalLayoutGroup List = null!;
        [Tooltip("The first group; the panel makes the rest from it.")]
        public GroupEntryView FirstGroup = null!;

        private readonly List<GroupEntryView> _groups = new List<GroupEntryView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;
        private Tooltip _tooltip = null!;
        private uint _version;
        private uint _hiddenVersion;
        private Entity _watched;
        private Entity _selected;
        // As last drawn; null for not drawn yet.
        private bool? _isMarked;
        private bool? _isDim;
        // The member's entry under the pointer, with its effects; null for none.
        private MemberEntryView? _hovered;
        private EffectsRowView? _hoveredEffects;
        private bool _hasInventory;

        /// <summary>Every entry made so far; those past the groups are hidden.</summary>
        public IReadOnlyList<GroupEntryView> Groups => _groups;

        public Action? HubAsked { get; set; }

        public Action? GroupsAsked { get; set; }

        public Action? QuestsAsked { get; set; }

        public Action? WikiAsked { get; set; }

        /// <summary>The player clicked the dev tools' wrench.</summary>
        public Action? ToolAsked { get; set; }

        public Action<Entity>? GroupClicked { get; set; }

        public Action<Entity>? MemberClicked { get; set; }

        public Action<Entity>? MemberRightClicked { get; set; }

        /// <summary>The pointer is over this member's entry, also when the entry shows it instead of another; <see cref="Entity.Null"/>: it left.</summary>
        public Action<Entity>? MemberHovered { get; set; }

        public Action<Entity>? SettingsAsked { get; set; }

        /// <summary>The player hides or shows the effects of the group with this PersistentId.</summary>
        public Action<ulong>? EffectsToggled { get; set; }

        /// <summary>Places it and wires everything; once, before the first draw.</summary>
        /// <param name="barHeight">The bottom bar's height, which it stays above.</param>
        public void Attach(UiConfig config, ContentAssetIndex assets, ContentFacts facts, Tooltip tooltip, float barHeight)
        {
            _config = config;
            _assets = assets;
            _facts = facts;
            _tooltip = tooltip;
            float margin = config.GroupPanelMargin;
            var rect = (RectTransform)transform;
            rect.offsetMin = new Vector2(margin, barHeight + margin);
            rect.offsetMax = new Vector2(margin + config.GroupPanelWidth, -margin);
            // The list's mask, which is inside the panel, lets the effects right of the panel through.
            Scroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(0f, 0f, -(config.GroupPanelWidth + config.GroupEffectsWidth), 0f);
            List.spacing = config.GroupEntrySpacing;
            FirstGroup.gameObject.SetActive(false);
            // The last button reaches past the panel, so the header's tooltips stand right of it, also once ShowTool moved it.
            var last = (RectTransform)WikiButton.transform;
            HubTip.Attach(tooltip, HubName, HubDescription, last);
            GroupsTip.Attach(tooltip, GroupsName, GroupsDescription, last);
            HubButton.onClick.AddListener(() => HubAsked?.Invoke());
            GroupsButton.onClick.AddListener(() => GroupsAsked?.Invoke());
            QuestsTip.Attach(tooltip, QuestsName, QuestsDescription, last);
            QuestsButton.onClick.AddListener(() => QuestsAsked?.Invoke());
            WikiTip.Attach(tooltip, WikiName, WikiDescription, last);
            WikiButton.onClick.AddListener(() => WikiAsked?.Invoke());
            ToolTip.Attach(tooltip, ToolName, ToolDescription, last);
            ToolButton.onClick.AddListener(() => ToolAsked?.Invoke());
        }

        /// <summary>Shows the dev tools' wrench in the header's first place and moves the other buttons one place right; once.</summary>
        public void ShowTool()
        {
            if (ToolButton.gameObject.activeSelf)
            {
                return;
            }

            ToolButton.gameObject.SetActive(true);
            foreach (var button in new[] { HubButton, GroupsButton, QuestsButton, WikiButton })
            {
                ((RectTransform)button.transform).anchoredPosition += new Vector2(HeaderPitch, 0f);
            }
        }

        /// <summary>
        /// Draws the groups when they, the watched one or the selected character (<see cref="Entity.Null"/>: none) or the
        /// hidden effects changed since the last draw.
        /// </summary>
        public void Draw(ObservableData<RosterSnapshot> data, Entity watched, Entity selected, HiddenEffects hidden)
        {
            if (data.Version == _version && watched == _watched && selected == _selected && hidden.Version == _hiddenVersion)
            {
                return;
            }

            _version = data.Version;
            _watched = watched;
            _selected = selected;
            // An entry may be new.
            _isDim = null;
            _hiddenVersion = hidden.Version;
            var roster = data.Value;
            for (int i = 0; i < roster.Groups.Count; i++)
            {
                if (i == _groups.Count)
                {
                    MakeGroup();
                }

                var group = roster.Groups[i];
                _groups[i].Show(roster, group, group.Group == watched, selected, !hidden.Has(group.Id));
            }

            for (int i = roster.Groups.Count; i < _groups.Count; i++)
            {
                _groups[i].Hide();
            }
        }

        /// <summary>Every frame, after <see cref="Draw"/>: the attacked members' marks blink, all in phase.</summary>
        public void Animate(float unscaledTime)
        {
            bool isDim = Mathf.Repeat(unscaledTime, 2f * _config.AttackedBlinkSeconds) >= _config.AttackedBlinkSeconds;
            if (isDim == _isDim)
            {
                return;
            }

            _isDim = isDim;
            for (int i = 0; i < _groups.Count; i++)
            {
                _groups[i].Blink(isDim);
            }
        }

        /// <summary>The Groups, Quests and Wiki buttons' tooltips, and the wrench's, name the keys that open their windows; "" for none.</summary>
        public void NameKeys(string groupsKeys, string questsKeys, string wikiKeys, string toolKeys)
        {
            GroupsTip.Say(default(KeyTitle).Of(GroupsName, groupsKeys), GroupsDescription);
            QuestsTip.Say(default(KeyTitle).Of(QuestsName, questsKeys), QuestsDescription);
            WikiTip.Say(default(KeyTitle).Of(WikiName, wikiKeys), WikiDescription);
            ToolTip.Say(default(KeyTitle).Of(ToolName, toolKeys), ToolDescription);
        }

        /// <summary>Dims the Hub button while the hub is closed and says why in its tooltip; writes only a change.</summary>
        public void ShowHubButton(bool isOpen)
        {
            if (isOpen != HubButton.interactable)
            {
                HubButton.interactable = isOpen;
                HubTip.Say(HubName, isOpen ? HubDescription : LocationRefusals.HubClosed);
            }
        }

        public void ShowGroupsButton(bool isUsable)
        {
            GroupsButton.interactable = isUsable;
        }

        public void ShowQuestsButton(bool isUsable)
        {
            QuestsButton.interactable = isUsable;
        }

        /// <summary>The wiki's button, there once its window can be opened.</summary>
        public void ShowWikiButton(bool isShown)
        {
            if (isShown != WikiButton.gameObject.activeSelf)
            {
                WikiButton.gameObject.SetActive(isShown);
            }
        }

        /// <summary>The Quests button's mark, drawn only when whether a quest is ready changed.</summary>
        public void DrawQuestsMark(bool isAnyReady)
        {
            if (isAnyReady == _isMarked)
            {
                return;
            }

            _isMarked = isAnyReady;
            QuestsMark.gameObject.SetActive(isAnyReady);
        }

        /// <summary>Whether the members' tooltips say how to open the inventory: only while there is one.</summary>
        public void ShowInventoryHint(bool hasInventory)
        {
            if (hasInventory == _hasInventory)
            {
                return;
            }

            _hasInventory = hasInventory;
            if (_hovered != null)
            {
                ShowTooltip(_hovered, _hoveredEffects!);
            }
        }

        private void MakeGroup()
        {
            var group = _groups.Count == 0 ? FirstGroup : Instantiate(_config.GroupPanelPrefab.FirstGroup, FirstGroup.transform.parent, false);
            group.Attach(_config, _assets, _facts, _tooltip, (RectTransform)transform);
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
            MemberHovered?.Invoke(isOver ? member.Drawn.Character : Entity.Null);
            _hovered = isOver ? member : null;
            _hoveredEffects = isOver ? effects : null;
            if (isOver)
            {
                ShowTooltip(member, effects);
            }
            else
            {
                _tooltip.Hide();
            }
        }

        private void ShowTooltip(MemberEntryView member, EffectsRowView effects)
        {
            _tooltip.ShowBeside(member.Rect, effects.HasIcons ? effects.Rect : (RectTransform)transform, member.Name.text, Describe(member.Drawn));
        }

        private string Describe(in RosterCharacter member)
        {
            string vitals = member.IsDead ? "Dead" : $"Health: {member.Health}/{member.MaxHealth}\nMana: {member.Mana}/{member.MaxMana}";
            // The tooltip's body reads markup: the class's name as it is.
            return $"{default(RawText).Of(member.DescribeClass())}\nExperience: {member.Xp}/{member.XpToNext}\n{vitals}{(member.IsByHand ? "\nAutobattle: off" : "")}{(_hasInventory ? "\nRight click: inventory" : "")}";
        }
    }
}
