using System;
using Pit.Presentation.Roster;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// One member on the group panel: a thin health bar with the name inside. It writes only what changed, decides nothing
    /// and is reused for any member.
    /// </summary>
    public sealed class MemberEntryView : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("No navigation, so no key presses it.")]
        public Button Control = null!;
        public Image HealthFill = null!;
        public TMP_Text Name = null!;
        [Tooltip("The dead mark.")]
        public Image Dead = null!;

        private RosterCharacter _drawn;
        private bool _isHovered;

        public Action<MemberEntryView>? Clicked { get; set; }

        /// <summary>The pointer came over it or what it or its tooltip says changed under the pointer (true), or the pointer left it (false).</summary>
        public Action<MemberEntryView, bool>? Hovered { get; set; }

        /// <summary>The member as drawn.</summary>
        public ref readonly RosterCharacter Drawn => ref _drawn;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config)
        {
            Name.color = config.TextColor;
            HealthFill.fillAmount = 0f;
            Dead.enabled = false;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        public void Show(in RosterCharacter member)
        {
            SetActive(true);
            if (member.Equals(_drawn))
            {
                return;
            }

            if (member.Name != _drawn.Name)
            {
                Name.SetText(member.Name.ToString());
            }

            float share = ShareOf(member);
            if (share != ShareOf(_drawn))
            {
                HealthFill.fillAmount = share;
            }

            if (member.IsDead != _drawn.IsDead)
            {
                Dead.enabled = member.IsDead;
            }

            bool isTooltipNew = !ShowsSame(member, _drawn);
            _drawn = member;
            if (_isHovered && isTooltipNew)
            {
                Hovered?.Invoke(this, true);
            }
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            SetActive(false);
            // A hidden object may not hear that the pointer left it.
            SetHovered(false);
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            SetHovered(false);
        }

        /// <summary>Whether two members look the same to the player.</summary>
        private bool ShowsSame(in RosterCharacter a, in RosterCharacter b)
        {
            return a.Name == b.Name
                && a.ClassName == b.ClassName
                && a.Level == b.Level
                && a.Health == b.Health
                && a.MaxHealth == b.MaxHealth
                && a.IsDead == b.IsDead;
        }

        private float ShareOf(in RosterCharacter member)
        {
            return member.MaxHealth > 0 && !member.IsDead ? (float)member.Health / member.MaxHealth : 0f;
        }

        private void SetActive(bool isActive)
        {
            if (gameObject.activeSelf != isActive)
            {
                gameObject.SetActive(isActive);
            }
        }

        private void SetHovered(bool isHovered)
        {
            if (_isHovered != isHovered)
            {
                _isHovered = isHovered;
                Hovered?.Invoke(this, isHovered);
            }
        }
    }
}
