using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.Events;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window's view of one group: its name and place, its members in their order, its target mode and what can
    /// be done with it. It writes only what changed and decides nothing.
    /// </summary>
    public sealed class GroupSettingsView : MonoBehaviour
    {
        public TextButton BackButton = null!;
        public NameField Name = null!;
        public TMP_Text Place = null!;
        public TMP_Text MembersTitle = null!;
        [Tooltip("The group's members in its order.")]
        public CharacterListView Members = null!;
        public TMP_Text ModesTitle = null!;
        public TargetModeView Modes = null!;
        public TextButton SendButton = null!;
        public TextButton RecallButton = null!;
        public TextButton RejoinButton = null!;
        public TextButton DisbandButton = null!;

        private Entity _group;
        private FixedString32Bytes _name;
        private string _place = "";

        public Action? BackAsked { get; set; }

        public Action? SendAsked { get; set; }

        public Action? RecallAsked { get; set; }

        public Action? RejoinAsked { get; set; }

        public Action? DisbandAsked { get; set; }

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect its rows' tooltips stand right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            Name.Attach(config, FixedString32Bytes.UTF8MaxLengthInBytes);
            Name.RestoresOnEsc = true;
            Place.color = config.DisabledTextColor;
            MembersTitle.color = config.DisabledTextColor;
            ModesTitle.color = config.DisabledTextColor;
            Members.Attach(config, tooltip, beside);
            Modes.Attach(config, tooltip);
            Wire(BackButton, config, () => BackAsked?.Invoke());
            Wire(SendButton, config, () => SendAsked?.Invoke());
            Wire(RecallButton, config, () => RecallAsked?.Invoke());
            Wire(RejoinButton, config, () => RejoinAsked?.Invoke());
            Wire(DisbandButton, config, () => DisbandAsked?.Invoke());
        }

        /// <summary>For a pooled window's next opening: no group drawn, its list and modes drawn anew.</summary>
        public void Forget()
        {
            _group = Entity.Null;
            _name = default;
            _place = "";
            BackAsked = null;
            SendAsked = null;
            RecallAsked = null;
            RejoinAsked = null;
            DisbandAsked = null;
            Name.Forget();
            Members.Forget();
            Modes.Forget();
        }

        /// <param name="order">The members in an order the roster doesn't show yet; null for the group's own.</param>
        public void Draw(RosterSnapshot roster, in RosterGroup group, IReadOnlyList<Entity>? order)
        {
            if (group.Group != _group)
            {
                Members.ScrollToTop();
            }

            if (group.Group != _group || group.Name != _name)
            {
                _group = group.Group;
                _name = group.Name;
                string name = group.Name.ToString();
                Name.Show(name);
                Name.ShowHint(name);
            }

            if (group.PlaceName != _place)
            {
                _place = group.PlaceName;
                Place.SetText(_place);
            }

            for (int i = 0; i < group.MemberCount; i++)
            {
                Members.Show(i, order == null ? roster.MemberOf(group, i) : Find(roster, order[i]), false);
            }

            Members.EndAt(group.MemberCount);
            Modes.Show(group.Mode);
            SendButton.interactable = group.IsInHub;
            RecallButton.interactable = !group.IsInHub;
            RejoinButton.interactable = group.CanRejoin;
            DisbandButton.interactable = group.IsInHub;
        }

        private RosterCharacter Find(RosterSnapshot roster, Entity character)
        {
            return roster.TryFindMember(character, out _, out var member)
                ? member
                : throw new ArgumentException($"{character} is in no group.");
        }

        private void Wire(TextButton button, UiConfig config, UnityAction clicked)
        {
            button.Attach(config);
            button.onClick.AddListener(clicked);
        }
    }
}
