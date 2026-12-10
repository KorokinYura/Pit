using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// One group on the group panel: a frame with its name and place and its members below. It writes only what changed,
    /// decides nothing and is reused for any group.
    /// </summary>
    public sealed class GroupEntryView : MonoBehaviour
    {
        [Tooltip("The whole frame, under the members; no navigation, so no key presses it.")]
        public Button Control = null!;
        public Image Frame = null!;
        public TMP_Text Name = null!;
        public TMP_Text Place = null!;
        [Tooltip("Right of the place.")]
        public Image Combat = null!;
        [Tooltip("The first member; the entry makes the rest from it.")]
        public MemberEntryView FirstMember = null!;
        public Sprite Plain = null!;
        public Sprite Watched = null!;

        private readonly List<MemberEntryView> _members = new List<MemberEntryView>();
        private UiConfig _config = null!;
        private FixedString32Bytes _name;
        private string _place = "";
        private bool _isWatched;
        private bool _inCombat;

        /// <summary>The group drawn; <see cref="Entity.Null"/> while hidden.</summary>
        public Entity Group { get; private set; }

        public Action<GroupEntryView>? Clicked { get; set; }

        public Action<MemberEntryView>? MemberClicked { get; set; }

        /// <summary>See <see cref="MemberEntryView.Hovered"/>.</summary>
        public Action<MemberEntryView, bool>? MemberHovered { get; set; }

        /// <summary>Every entry made so far; those past the group's members are hidden.</summary>
        public IReadOnlyList<MemberEntryView> Members => _members;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config)
        {
            _config = config;
            Name.color = config.TextColor;
            Place.color = config.DisabledTextColor;
            Combat.enabled = false;
            Frame.sprite = Plain;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Show(RosterSnapshot roster, in RosterGroup group, bool isWatched)
        {
            Group = group.Group;
            SetActive(true);
            DrawTitle(group);
            if (isWatched != _isWatched)
            {
                _isWatched = isWatched;
                Frame.sprite = isWatched ? Watched : Plain;
            }

            for (int i = 0; i < group.MemberCount; i++)
            {
                if (i == _members.Count)
                {
                    MakeMember();
                }

                _members[i].Show(roster.MemberOf(group, i));
            }

            HideMembersFrom(group.MemberCount);
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            Group = Entity.Null;
            SetActive(false);
            HideMembersFrom(0);
        }

        private void DrawTitle(in RosterGroup group)
        {
            if (group.Name != _name)
            {
                _name = group.Name;
                Name.SetText(group.Name.ToString());
            }

            string place = group.PlaceName;
            if (place == _place && group.InCombat == _inCombat)
            {
                return;
            }

            if (place != _place)
            {
                _place = place;
                Place.SetText(place);
            }

            _inCombat = group.InCombat;
            Combat.enabled = _inCombat;
            LayTitle();
        }

        /// <summary>The line from the right: the combat icon, the place, and the name in what is left.</summary>
        private void LayTitle()
        {
            float right = _inCombat ? Combat.rectTransform.rect.width + _config.GroupTitleGap : 0f;
            float width = Mathf.Min(_config.GroupPlaceWidth, Mathf.Ceil(Place.preferredWidth));
            var place = Place.rectTransform;
            place.anchoredPosition = new Vector2(-right, place.anchoredPosition.y);
            place.sizeDelta = new Vector2(width, place.sizeDelta.y);
            var name = Name.rectTransform;
            name.sizeDelta = new Vector2(-(right + width + _config.GroupTitleGap), name.sizeDelta.y);
        }

        private void MakeMember()
        {
            var member = _members.Count == 0 ? FirstMember : Instantiate(FirstMember, FirstMember.transform.parent, false);
            member.Attach(_config);
            member.Clicked = clicked => MemberClicked?.Invoke(clicked);
            member.Hovered = (hovered, isOver) => MemberHovered?.Invoke(hovered, isOver);
            _members.Add(member);
        }

        private void HideMembersFrom(int index)
        {
            for (int i = index; i < _members.Count; i++)
            {
                _members[i].Hide();
            }
        }

        private void SetActive(bool isActive)
        {
            if (gameObject.activeSelf != isActive)
            {
                gameObject.SetActive(isActive);
            }
        }
    }
}
