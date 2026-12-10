using System;
using Pit.Presentation.Roster;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.UI.Groups
{
    /// <summary>
    /// One character in a list of the groups window: its name, class and level, and its health where the list
    /// shows it. It is clicked and dragged; it writes only what changed, decides nothing and is reused for any character.
    /// </summary>
    public sealed class CharacterRowView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Tooltip("The whole row; no navigation, so no key presses it.")]
        public ChoiceButton Control = null!;
        public TMP_Text Name = null!;
        [Tooltip("The class and the level.")]
        public TMP_Text Class = null!;
        [Tooltip("Shows the name in full when it is cut.")]
        public FullNameTip Tip = null!;

        private RosterCharacter _drawn;
        // Only a row that shows the health has one.
        private CharacterHealthView? _health;
        private bool _isDragged;

        public Action<CharacterRowView>? Clicked { get; set; }

        public Action<CharacterRowView>? DragStarted { get; set; }

        public Action<PointerEventData>? DragMoved { get; set; }

        /// <summary>After what it was let go over heard of the drop.</summary>
        public Action? DragEnded { get; set; }

        /// <summary>The character as drawn.</summary>
        public ref readonly RosterCharacter Drawn => ref _drawn;

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config, Tooltip tooltip)
        {
            _health = GetComponent<CharacterHealthView>();
            Tip.Attach(tooltip);
            Name.color = config.TextColor;
            Class.color = config.DisabledTextColor;
            Control.onClick.AddListener(() => Clicked?.Invoke(this));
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

            if (character.ClassName != _drawn.ClassName || character.Level != _drawn.Level)
            {
                Class.SetText($"{character.ClassName}, level {character.Level}");
            }

            _drawn = character;
            if (_health != null)
            {
                _health.Show(character);
            }
        }

        /// <summary>Until the next <see cref="Show"/>.</summary>
        public void Hide()
        {
            gameObject.SetActive(false);
            Tip.Leave();
            // A hidden object hears no more of its drag.
            EndDrag();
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
            EndDrag();
        }

        private void EndDrag()
        {
            if (_isDragged)
            {
                _isDragged = false;
                DragEnded?.Invoke();
            }
        }
    }
}
