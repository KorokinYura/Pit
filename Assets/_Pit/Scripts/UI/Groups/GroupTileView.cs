using System;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Groups
{
    /// <summary>
    /// A tile of the groups window, a group's or the Pool's or the one that adds a group: it is clicked or
    /// double-clicked, and characters are dropped on it. It writes only what changed, decides nothing and is reused for
    /// any group.
    /// </summary>
    public sealed class GroupTileView : MonoBehaviour, IDropHandler, IPointerClickHandler
    {
        [Tooltip("The whole tile; no navigation, so no key presses it.")]
        public ChoiceButton Control = null!;
        public TMP_Text Name = null!;
        public TMP_Text Place = null!;
        [Tooltip("How many characters there are.")]
        public TMP_Text Count = null!;
        public Image Combat = null!;
        [Tooltip("A member is dead.")]
        public Image Dead = null!;
        [Tooltip("Shows the name in full when it is cut.")]
        public FullNameTip Tip = null!;

        // The group a click showed; a second click on it is a double one.
        private Entity _clickedGroup;
        private FixedString32Bytes _name;
        private string _place = "";
        private int _count = -1;
        private bool _inCombat;
        private bool _hasDead;

        /// <summary>The group drawn; <see cref="Entity.Null"/> for none.</summary>
        public Entity Group { get; private set; }

        public Action<GroupTileView>? Clicked { get; set; }

        /// <summary>The group was double-clicked.</summary>
        public Action<Entity>? Opened { get; set; }

        /// <summary>A drag was let go over it.</summary>
        public Action<GroupTileView>? Dropped { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            Tip.Attach(tooltip);
            Name.color = config.TextColor;
            Place.color = config.DisabledTextColor;
            Count.color = config.DigitColor;
            Combat.enabled = false;
            Dead.enabled = false;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Show(in RosterGroup group, bool hasDead)
        {
            Group = group.Group;
            gameObject.SetActive(true);
            if (group.Name != _name)
            {
                _name = group.Name;
                Name.SetText(group.Name.ToString());
                Tip.Refresh();
            }

            if (group.PlaceName != _place)
            {
                _place = group.PlaceName;
                Place.SetText(_place);
            }

            ShowCount(group.MemberCount);
            if (group.InCombat != _inCombat)
            {
                _inCombat = group.InCombat;
                Combat.enabled = _inCombat;
            }

            if (hasDead != _hasDead)
            {
                _hasDead = hasDead;
                Dead.enabled = hasDead;
            }
        }

        public void ShowCount(int count)
        {
            if (count != _count)
            {
                _count = count;
                Count.SetText("×{0}", count);
            }
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            Group = Entity.Null;
            gameObject.SetActive(false);
            Tip.Leave();
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            if (pointer.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            if (pointer.clickCount == 1)
            {
                _clickedGroup = Group;
            }
            else if (pointer.clickCount == 2 && Group != Entity.Null && Group == _clickedGroup)
            {
                Opened?.Invoke(Group);
            }
        }

        public void OnDrop(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                Dropped?.Invoke(this);
            }
        }
    }
}
