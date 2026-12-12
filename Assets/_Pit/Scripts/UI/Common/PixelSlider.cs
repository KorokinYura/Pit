using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Pit.UI.Common
{
    /// <summary>
    /// A slider whose thumb stays on whole canvas units, with its value written beside it. The player moves it by steps,
    /// with the pointer only: no key does.
    /// </summary>
    public sealed class PixelSlider : Slider
    {
        // The base class's editor shows none of these: set in Inspector's Debug mode or by a script.
        public TMP_Text Readout = null!;
        [Tooltip("How the value is written, as TextMesh Pro's SetText takes it.")]
        public string Format = "{0}";
        [Tooltip("The player's values are whole multiples of this, and the two ends.")]
        public float Step = 1f;

        private bool _isShowing;
        // Pressed since the last Forget: a drag held through a pooled window's close and reopening moves nothing.
        private bool _isHeld;

        /// <summary>The player moved it: the new value.</summary>
        public Action<float>? Moved { get; set; }

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            Readout.color = config.DigitColor;
            Write();
        }

        /// <summary>Not the player's doing: a value between two steps is shown as it is.</summary>
        public void Show(float value, float min, float max)
        {
            if (value == this.value && min == minValue && max == maxValue)
            {
                return;
            }

            _isShowing = true;
            minValue = min;
            maxValue = max;
            SetValueWithoutNotify(value);
            _isShowing = false;
            Write();
            Settle();
        }

        /// <summary>
        /// For a pooled window's next opening: nobody hears it move until told, and a thumb still held from the last opening
        /// moves no more (its drag events are ignored until the next press).
        /// </summary>
        public void Forget()
        {
            Moved = null;
            _isHeld = false;
            InstantClearState();
            var eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }

        public override void OnMove(AxisEventData move)
        {
        }

        public override void OnPointerDown(PointerEventData pointer)
        {
            if (pointer.button == PointerEventData.InputButton.Left)
            {
                _isHeld = true;
            }

            base.OnPointerDown(pointer);
        }

        public override void OnDrag(PointerEventData pointer)
        {
            if (_isHeld)
            {
                base.OnDrag(pointer);
            }
        }

        /// <summary>One still selected would keep the keys.</summary>
        public override void OnPointerUp(PointerEventData pointer)
        {
            base.OnPointerUp(pointer);
            var eventSystem = EventSystem.current;
            if (eventSystem != null && !eventSystem.alreadySelecting && eventSystem.currentSelectedGameObject == gameObject)
            {
                eventSystem.SetSelectedGameObject(null);
            }
        }

        protected override void Set(float input, bool sendCallback = true)
        {
            if (_isShowing || !sendCallback)
            {
                base.Set(input, false);
                return;
            }

            float before = value;
            base.Set(Mathf.Round(input / Step) * Step, true);
            if (value != before)
            {
                Write();
                Settle();
                Moved?.Invoke(value);
            }
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            Settle();
        }

        protected override void OnRectTransformDimensionsChange()
        {
            base.OnRectTransformDimensionsChange();
            Settle();
        }

        private void Write()
        {
            Readout.SetText(Format, value);
        }

        /// <summary>The base class puts the thumb at the value's share of its area, which is a fraction of a unit off.</summary>
        private void Settle()
        {
            // Also called while the component is being added.
            if (handleRect == null || handleRect.parent == null)
            {
                return;
            }

            float left = normalizedValue * ((RectTransform)handleRect.parent).rect.width - handleRect.pivot.x * handleRect.rect.width;
            handleRect.anchoredPosition = new Vector2(Mathf.Round(left) - left, handleRect.anchoredPosition.y);
        }
    }
}
