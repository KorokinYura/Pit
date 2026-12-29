using System;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Groups
{
    /// <summary>
    /// One character in a list of the groups window: its name, level and class, and its health and the leader's crown where
    /// the list shows them. The name ends where the level and class begin, so it takes the room they leave. It is clicked
    /// and dragged; it writes only what changed, decides nothing and is reused for any character.
    /// </summary>
    public sealed class CharacterRowView : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("The whole row; no navigation, so no key presses it.")]
        public ChoiceButton Control = null!;
        public TMP_Text Name = null!;
        [Tooltip("The level and the class, right aligned, at most as wide as here, cut with an ellipsis. The prefab's gap between it and the name is kept.")]
        public TMP_Text Class = null!;
        [Tooltip("Shows the name and the class, which may be cut, in full.")]
        public FullNameTip Tip = null!;

        private RosterCharacter _drawn;
        // Only a row of a group's members has these.
        private CharacterHealthView? _health;
        private LeaderName? _leader;
        // Between the name and the level and class, as the prefab has it.
        private float _gap;
        private bool _isDragged;

        public Action<CharacterRowView>? Clicked { get; set; }

        public Action<CharacterRowView>? RightClicked { get; set; }

        public Action<CharacterRowView>? DragStarted { get; set; }

        public Action<PointerEventData>? DragMoved { get; set; }

        /// <summary>Let go over an object, or over none; after what is there heard of the drop.</summary>
        public Action<GameObject?>? DragEnded { get; set; }

        /// <summary>The character as drawn.</summary>
        public ref readonly RosterCharacter Drawn => ref _drawn;

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect its tooltip stands right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            _health = GetComponent<CharacterHealthView>();
            _leader = GetComponent<LeaderName>();
            _gap = Class.rectTransform.offsetMin.x - Name.rectTransform.offsetMax.x;
            Tip.Attach(tooltip, beside);
            Tip.Detail = Class;
            Name.color = config.TextColor;
            Class.color = config.DisabledTextColor;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
        }

        /// <summary>Whether its tooltip says how to open the inventory: only while there is one.</summary>
        public void ShowInventoryHint(bool hasInventory)
        {
            Tip.Hint = hasInventory ? "Right click: inventory" : "";
            Tip.Refresh();
        }

        public void Show(in RosterCharacter character, bool isChosen)
        {
            gameObject.SetActive(true);
            Control.Choose(isChosen);
            if (character.Name != _drawn.Name)
            {
                Name.SetText(character.Name.ToString());
                Tip.Refresh();
            }

            if (_leader != null && character.IsLeader != _drawn.IsLeader)
            {
                _leader.Show(character.IsLeader);
                Tip.Refresh();
            }

            if (character.ClassName != _drawn.ClassName || character.Level != _drawn.Level)
            {
                Class.SetText(character.DescribeLevelFirst());
                FitName();
                Tip.Refresh();
            }

            _drawn = character;
            if (_health != null)
            {
                _health.Show(character);
            }
        }

        /// <summary>The name's right end a gap left of where the level and class begin, on a whole unit; its left end is the crown's.</summary>
        private void FitName()
        {
            var column = Class.rectTransform;
            float drawn = Mathf.Min(Mathf.Ceil(Class.preferredWidth), column.rect.width);
            var name = Name.rectTransform;
            name.offsetMax = new Vector2(column.offsetMax.x - drawn - _gap, name.offsetMax.y);
        }

        /// <summary>For a pooled window's next opening: drawn anew at its next show.</summary>
        public void Forget()
        {
            _drawn = default;
            if (_health != null)
            {
                _health.Forget();
            }

            if (_leader != null)
            {
                _leader.Show(false);
            }
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
            Tip.Leave();
            // A hidden object hears no more of its drag.
            _isDragged = false;
        }

        public void OnPointerClick(PointerEventData pointer)
        {
            // The button hears of the left one.
            if (pointer.button == PointerEventData.InputButton.Right)
            {
                RightClicked?.Invoke(this);
            }
        }

        public void OnBeginDrag(PointerEventData pointer)
        {
            if (pointer.button != PointerEventData.InputButton.Left)
            {
                return;
            }

            // Let go over the row it started on, the drag would count as a click.
            pointer.eligibleForClick = false;
            _isDragged = true;
            Tip.Leave();
            DragStarted?.Invoke(this);
            DragMoved?.Invoke(pointer);
        }

        public void OnDrag(PointerEventData pointer)
        {
            if (_isDragged)
            {
                DragMoved?.Invoke(pointer);
            }
        }

        public void OnEndDrag(PointerEventData pointer)
        {
            if (_isDragged)
            {
                _isDragged = false;
                DragEnded?.Invoke(pointer.pointerCurrentRaycast.gameObject);
            }
        }
    }
}
