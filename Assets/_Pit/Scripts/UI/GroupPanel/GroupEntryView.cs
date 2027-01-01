using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// One group on the group panel: a frame with its name, its place and two small buttons, its members below and their
    /// effects beside it. It writes only what changed, decides nothing and is reused for any group.
    /// </summary>
    public sealed class GroupEntryView : MonoBehaviour
    {
        [Tooltip("The whole frame, under the members; no navigation, so no key presses it.")]
        public Button Control = null!;
        public Image Frame = null!;
        public TMP_Text Name = null!;
        [Tooltip("Shows the name in full when it is cut.")]
        public FullNameTip NameTip = null!;
        public TMP_Text Place = null!;
        public Button GearButton = null!;
        public HoverTip GearTip = null!;
        public EffectsSwitch Effects = null!;
        [Tooltip("An inactive row of effects, in a stack beside the members; the entry makes a row for each member from it.")]
        public EffectsRowView EffectsTemplate = null!;
        [Tooltip("Right of the place; its room stays empty out of combat.")]
        public Image Combat = null!;
        [Tooltip("The first member; the entry makes the rest from it.")]
        public MemberEntryView FirstMember = null!;
        public Sprite Plain = null!;
        public Sprite Watched = null!;

        private readonly List<MemberEntryView> _members = new List<MemberEntryView>();
        private readonly List<EffectsRowView> _effectRows = new List<EffectsRowView>();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private ContentFacts _facts = null!;
        private Tooltip _tooltip = null!;
        private FixedString32Bytes _name;
        private string _place = "";
        private bool _isWatched;
        private bool _inCombat;

        /// <summary>The group drawn; <see cref="Entity.Null"/> while hidden.</summary>
        public Entity Group { get; private set; }

        /// <summary>The PersistentId of the group drawn last.</summary>
        public ulong GroupId { get; private set; }

        public Action<GroupEntryView>? Clicked { get; set; }

        public Action<GroupEntryView>? GearClicked { get; set; }

        public Action<GroupEntryView>? EffectsClicked { get; set; }

        public Action<MemberEntryView>? MemberClicked { get; set; }

        public Action<MemberEntryView>? MemberRightClicked { get; set; }

        /// <summary>See <see cref="MemberEntryView.Hovered"/>; with the member's effects.</summary>
        public Action<MemberEntryView, EffectsRowView, bool>? MemberHovered { get; set; }

        /// <summary>Every entry made so far; those past the group's members are hidden.</summary>
        public IReadOnlyList<MemberEntryView> Members => _members;

        /// <summary>Every row made so far, one per entry of <see cref="Members"/>.</summary>
        public IReadOnlyList<EffectsRowView> EffectRows => _effectRows;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="panel">The panel, which the tooltips stand right of.</param>
        public void Attach(UiConfig config, ContentAssetIndex assets, ContentFacts facts, Tooltip tooltip, RectTransform panel)
        {
            _config = config;
            _assets = assets;
            _facts = facts;
            _tooltip = tooltip;
            NameTip.Attach(tooltip, panel);
            GearTip.Attach(tooltip, "Settings", "Open this group's settings.", panel);
            Effects.Attach(tooltip, panel);
            Name.color = config.TextColor;
            Place.color = config.TextColor;
            Combat.enabled = false;
            Frame.sprite = Plain;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
            GearButton.onClick.AddListener(() => GearClicked?.Invoke(this));
            Effects.Control.onClick.AddListener(() => EffectsClicked?.Invoke(this));
        }

        public void Show(RosterSnapshot roster, in RosterGroup group, bool isWatched, Entity selected, bool showsEffects)
        {
            Group = group.Group;
            GroupId = group.Id;
            gameObject.SetActive(true);
            DrawTitle(group);
            if (isWatched != _isWatched)
            {
                _isWatched = isWatched;
                Frame.sprite = isWatched ? Watched : Plain;
            }

            Effects.Show(showsEffects);
            for (int i = 0; i < group.MemberCount; i++)
            {
                if (i == _members.Count)
                {
                    MakeMember();
                }

                var member = roster.MemberOf(group, i);
                // First: the member's tooltip stands beside them.
                _effectRows[i].Show(roster, member, showsEffects);
                _members[i].Show(member, member.Character == selected);
            }

            HideMembersFrom(group.MemberCount);
        }

        /// <summary>See <see cref="MemberEntryView.Blink"/>.</summary>
        public void Blink(bool isDim)
        {
            for (int i = 0; i < _members.Count; i++)
            {
                _members[i].Blink(isDim);
            }
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            Group = Entity.Null;
            gameObject.SetActive(false);
            HideMembersFrom(0);
        }

        private void DrawTitle(in RosterGroup group)
        {
            if (group.Name != _name)
            {
                _name = group.Name;
                Name.SetText(group.Name.ToString());
                NameTip.Refresh();
            }

            if (group.PlaceName != _place)
            {
                _place = group.PlaceName;
                Place.SetText(_place);
            }

            if (group.InCombat != _inCombat)
            {
                _inCombat = group.InCombat;
                Combat.enabled = _inCombat;
            }
        }

        private void MakeMember()
        {
            var member = _members.Count == 0 ? FirstMember : Instantiate(FirstMember, FirstMember.transform.parent, false);
            member.Attach(_config, _assets);
            var effects = Instantiate(EffectsTemplate, EffectsTemplate.transform.parent, false);
            effects.Attach(_config, _assets, _facts, _tooltip);
            _effectRows.Add(effects);
            member.Clicked = clicked => MemberClicked?.Invoke(clicked);
            member.RightClicked = clicked => MemberRightClicked?.Invoke(clicked);
            member.Hovered = (hovered, isOver) => MemberHovered?.Invoke(hovered, effects, isOver);
            _members.Add(member);
        }

        private void HideMembersFrom(int index)
        {
            for (int i = index; i < _members.Count; i++)
            {
                _members[i].Hide();
                _effectRows[i].Hide();
            }
        }
    }
}
