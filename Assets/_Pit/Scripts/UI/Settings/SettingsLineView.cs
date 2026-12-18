using System;
using System.Collections.Generic;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Settings
{
    /// <summary>
    /// One settings line's row, made from its kind's template once: the label, the row's tooltip, and the kind's own parts
    /// (a switch; up to three choice buttons; a stepper's arrows and value; a note has none). A click becomes the line's
    /// new value, handed to the window's view; it draws a value only when it changed and decides nothing.
    /// </summary>
    public sealed class SettingsLineView : MonoBehaviour
    {
        [Tooltip("The line's label; a switch's is its child, so it is part of the switch.")]
        public TMP_Text Label = null!;
        [Tooltip("On the row, which takes the pointer: what the line does, or why it is off.")]
        public HoverTip Tip = null!;

        // A kind's own parts; the others' are left empty on its template.
        [SerializeField]
        private SettingsSwitch? _switch;
        [SerializeField]
        private ChoiceButton[] _choices = Array.Empty<ChoiceButton>();
        [SerializeField]
        private TMP_Text[] _choiceLabels = Array.Empty<TMP_Text>();
        [SerializeField]
        private Button? _left;
        [SerializeField]
        private Button? _right;
        [SerializeField]
        private TMP_Text? _value;

        private UiConfig _config = null!;
        private Action<SettingsLine, int> _changed = null!;
        // What was drawn last; -1 for nothing since the view was made or forgotten.
        private int _drawn = -1;

        /// <summary>A switch line's checkbox; null on another kind's.</summary>
        public SettingsSwitch? Switch => _switch != null ? _switch : null;

        /// <summary>A choice line's buttons, those past its options hidden; none on another kind's.</summary>
        public IReadOnlyList<ChoiceButton> Choices => _choices;

        public IReadOnlyList<TMP_Text> ChoiceLabels => _choiceLabels;

        /// <summary>A stepper's arrow back; null on another kind's.</summary>
        public Button? Left => _left != null ? _left : null;

        public Button? Right => _right != null ? _right : null;

        /// <summary>A stepper's value text; null on another kind's.</summary>
        public TMP_Text? Value => _value != null ? _value : null;

        public SettingsLine Line { get; private set; } = null!;

        /// <summary>
        /// Once, on a row just made from a template: the line it shows, its texts, its tooltip, its controls' places (a
        /// choice's buttons right aligned where the template's last one ends, each wide enough for every label), and the
        /// clicks, handed on as the line's new value.
        /// </summary>
        public void Bind(SettingsLine line, UiConfig config, Tooltip tooltip, float choiceWidth, float wideWidth, float gap, Action<SettingsLine, int> changed)
        {
            Line = line;
            _config = config;
            _changed = changed;
            Label.SetText(line.Label);
            Label.color = line.IsEnabled && line.Kind != SettingsLineKind.Note ? config.TextColor : config.DisabledTextColor;
            Tip.Attach(tooltip, line.Label, line.Tooltip);
            var labelRect = Label.rectTransform;
            switch (line.Kind)
            {
                case SettingsLineKind.Switch:
                    var box = Switch!;
                    box.interactable = line.IsEnabled;
                    box.onClick.AddListener(() => Change(line.Toggled(line.Get())));
                    // The switch is as wide as its box and label, a click right of the label isn't the switch's; at most
                    // to the row's end, where a longer label is cut with its ellipsis.
                    var place = (RectTransform)box.transform;
                    float room = ((RectTransform)transform).sizeDelta.x - place.anchoredPosition.x;
                    place.sizeDelta = new Vector2(Mathf.Min(labelRect.anchoredPosition.x + Mathf.Ceil(Label.GetPreferredValues(line.Label).x), room), place.sizeDelta.y);
                    labelRect.sizeDelta = new Vector2(place.sizeDelta.x - labelRect.anchoredPosition.x, labelRect.sizeDelta.y);
                    break;
                case SettingsLineKind.Choice:
                    BindChoices(line, choiceWidth, wideWidth, gap);
                    break;
                case SettingsLineKind.Stepper:
                    Left!.interactable = line.IsEnabled;
                    Right!.interactable = line.IsEnabled;
                    Left.onClick.AddListener(() => Change(line.Stepped(line.Get(), -1)));
                    Right.onClick.AddListener(() => Change(line.Stepped(line.Get(), 1)));
                    Value!.color = line.IsEnabled ? config.TextColor : config.DisabledTextColor;
                    EndLabelAt(((RectTransform)Left.transform).anchoredPosition.x, gap);
                    break;
            }
        }

        /// <summary>Every frame while shown: the line's value, written only when it changed.</summary>
        public void Draw(int value)
        {
            if (value == _drawn)
            {
                return;
            }

            _drawn = value;
            switch (Line.Kind)
            {
                case SettingsLineKind.Switch:
                    Switch!.Set(value != 0);
                    break;
                case SettingsLineKind.Choice:
                    for (int i = 0; i < Line.Options.Count; i++)
                    {
                        bool isChosen = i == value;
                        _choices[i].Choose(isChosen);
                        _choiceLabels[i].color = !Line.IsEnabled ? _config.DisabledTextColor : isChosen ? _config.ChosenColor : _config.TextColor;
                    }

                    break;
                case SettingsLineKind.Stepper:
                    Value!.SetText(Line.Options[value]);
                    break;
            }
        }

        /// <summary>Draws the next value anew.</summary>
        public void Forget()
        {
            _drawn = -1;
        }

        private void Change(int value)
        {
            if (Line.IsEnabled)
            {
                _changed(Line, value);
            }
        }

        /// <summary>
        /// The options' buttons, right aligned to the template's last one, every one wide when a label needs it (a label
        /// stretches with its button, inset as on the template); the rest hidden.
        /// </summary>
        private void BindChoices(SettingsLine line, float choiceWidth, float wideWidth, float gap)
        {
            if (line.Options.Count > _choices.Length)
            {
                throw new InvalidOperationException($"Settings line '{line.Label}': {line.Options.Count} choices, but a choice line has {_choices.Length} buttons at most (the art manifest's settings.line.choice.max).");
            }

            var last = (RectTransform)_choices[_choices.Length - 1].transform;
            float right = last.anchoredPosition.x + last.sizeDelta.x;
            float inset = -_choiceLabels[0].rectTransform.sizeDelta.x;
            float width = choiceWidth;
            foreach (string option in line.Options)
            {
                if (Mathf.Ceil(_choiceLabels[0].GetPreferredValues(option).x) > choiceWidth - inset)
                {
                    width = wideWidth;
                }
            }

            int count = line.Options.Count;
            for (int i = 0; i < _choices.Length; i++)
            {
                var button = _choices[i];
                bool isShown = i < count;
                button.gameObject.SetActive(isShown);
                if (!isShown)
                {
                    continue;
                }

                int index = i;
                var place = (RectTransform)button.transform;
                place.sizeDelta = new Vector2(width, place.sizeDelta.y);
                place.anchoredPosition = new Vector2(right - (count - i) * width - (count - 1 - i) * gap, place.anchoredPosition.y);
                _choiceLabels[i].SetText(line.Options[i]);
                button.interactable = line.IsEnabled;
                button.onClick.AddListener(() =>
                {
                    if (index != line.Get())
                    {
                        Change(index);
                    }
                });
            }

            EndLabelAt(((RectTransform)_choices[0].transform).anchoredPosition.x, gap);
        }

        /// <summary>The label ends a gap before the line's first control.</summary>
        private void EndLabelAt(float x, float gap)
        {
            var label = Label.rectTransform;
            label.sizeDelta = new Vector2(x - gap - label.anchoredPosition.x, label.sizeDelta.y);
        }
    }
}
