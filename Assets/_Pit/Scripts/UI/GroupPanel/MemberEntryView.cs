using System;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.GroupPanel
{
    /// <summary>
    /// One member on the group panel: its class icon, its name, with a crown for the leader and, at the right end, the marks
    /// (dead, under manual control, attacked), and its health and mana bars. It writes only what changed, decides nothing and is
    /// reused for any member.
    /// </summary>
    public sealed class MemberEntryView : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        [Tooltip("No navigation, so no key presses it.")]
        public Button Control = null!;
        public Image ClassIcon = null!;
        public LeaderName Leader = null!;
        public Image HealthFill = null!;
        [Tooltip("Under the health bar.")]
        public Image ManaFill = null!;
        public TMP_Text Name = null!;
        [Tooltip("The dead mark.")]
        public Image Dead = null!;
        [Tooltip("The open hand: under manual control. At the right end, or left of the dead mark.")]
        public Image ByHand = null!;
        [Tooltip("The \"!\" left of the hand: attacked under manual control.")]
        public Image Attacked = null!;
        [Tooltip("The two pictures Attacked shows in turn.")]
        public Sprite AttackedBright = null!;
        public Sprite AttackedDim = null!;
        [Tooltip("Between two marks, and from the name's end to the first.")]
        public float MarkGap;

        private ContentAssetIndex _assets = null!;
        private RosterCharacter _drawn;
        private (bool IsDead, bool IsByHand, bool IsAttacked) _marks;
        private bool _isHovered;

        public Action<MemberEntryView>? Clicked { get; set; }

        public Action<MemberEntryView>? RightClicked { get; set; }

        /// <summary>The pointer came over it, or whom it shows or what its tooltip says changed under the pointer (true), or the pointer left it (false).</summary>
        public Action<MemberEntryView, bool>? Hovered { get; set; }

        /// <summary>The member as drawn.</summary>
        public ref readonly RosterCharacter Drawn => ref _drawn;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets)
        {
            _assets = assets;
            ClassIcon.enabled = false;
            Name.color = config.TextColor;
            HealthFill.fillAmount = 0f;
            ManaFill.fillAmount = 0f;
            Dead.enabled = false;
            ByHand.enabled = false;
            Attacked.enabled = false;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        /// <param name="isSelected">The player controls it, so nothing tells that it is attacked.</param>
        public void Show(in RosterCharacter member, bool isSelected)
        {
            gameObject.SetActive(true);
            DrawMarks(member.IsDead, member.IsByHand, member.IsByHand && member.IsAttacked && !isSelected);
            if (member.Equals(_drawn))
            {
                return;
            }

            if (member.Name != _drawn.Name)
            {
                Name.SetText(member.Name.ToString());
            }

            if (member.ClassId != _drawn.ClassId)
            {
                var icon = _assets.ClassIcon(member.ClassId);
                ClassIcon.sprite = icon;
                ClassIcon.enabled = icon != null;
            }

            Leader.Show(member.IsLeader);
            if (member.HealthShare != _drawn.HealthShare)
            {
                HealthFill.fillAmount = member.HealthShare;
            }

            if (member.ManaShare != _drawn.ManaShare)
            {
                ManaFill.fillAmount = member.ManaShare;
            }

            bool isTooltipNew = !ShowsSame(member, _drawn);
            _drawn = member;
            if (_isHovered && isTooltipNew)
            {
                Hovered?.Invoke(this, true);
            }
        }

        /// <summary>Which of its two pictures the "!" shows now, seen or not; the same one again writes nothing.</summary>
        public void Blink(bool isDim)
        {
            Attacked.sprite = isDim ? AttackedDim : AttackedBright;
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
            // A hidden object may not hear that the pointer left it.
            SetHovered(false);
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            // The button hears of the left one.
            if (pointer.button == PointerEventData.InputButton.Right)
            {
                RightClicked?.Invoke(this);
            }
        }

        public void OnPointerEnter(PointerEventData pointer)
        {
            SetHovered(true);
        }

        public void OnPointerExit(PointerEventData pointer)
        {
            SetHovered(false);
        }

        /// <summary>Each mark stands left of the one before it, and the name gets the room they leave.</summary>
        private void DrawMarks(bool isDead, bool isByHand, bool isAttacked)
        {
            if ((isDead, isByHand, isAttacked) == _marks)
            {
                return;
            }

            _marks = (isDead, isByHand, isAttacked);
            float right = 0f;
            Place(Dead, isDead, ref right);
            Place(ByHand, isByHand, ref right);
            Place(Attacked, isAttacked, ref right);
            Name.rectTransform.offsetMax = new Vector2(right, Name.rectTransform.offsetMax.y);
        }

        private void Place(Image mark, bool isShown, ref float right)
        {
            mark.enabled = isShown;
            if (isShown)
            {
                var rect = mark.rectTransform;
                rect.anchoredPosition = new Vector2(right, rect.anchoredPosition.y);
                right -= rect.rect.width + MarkGap;
            }
        }

        /// <summary>Whether it is the same member with the same tooltip, in the same place: its effects push it away.</summary>
        private bool ShowsSame(in RosterCharacter a, in RosterCharacter b)
        {
            return a.Character == b.Character
                && a.Name == b.Name
                && a.ClassName == b.ClassName
                && a.Level == b.Level
                && a.Xp == b.Xp
                && a.XpToNext == b.XpToNext
                && a.Health == b.Health
                && a.MaxHealth == b.MaxHealth
                && a.Mana == b.Mana
                && a.MaxMana == b.MaxMana
                && a.IsDead == b.IsDead
                && a.IsByHand == b.IsByHand
                && a.EffectCount == b.EffectCount;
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
