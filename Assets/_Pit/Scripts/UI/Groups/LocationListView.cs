using System;
using System.Collections.Generic;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.UI.Common;
using TMPro;
using Unity.Collections;
using UnityEngine;

namespace Pit.UI.Groups
{
    /// <summary>
    /// The groups window's list of the locations a group can be sent to, a button for each. It makes its buttons on demand
    /// and reuses them. It decides nothing.
    /// </summary>
    public sealed class LocationListView : MonoBehaviour
    {
        public TextButton BackButton = null!;
        [Tooltip("Says which group is sent.")]
        public TMP_Text Title = null!;
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive button; the list makes its buttons from it.")]
        public TextButton Template = null!;

        private readonly List<TextButton> _buttons = new List<TextButton>();
        // The locations as drawn.
        private readonly List<SendableLocation> _drawn = new List<SendableLocation>();
        private FixedString32Bytes _group;
        private UiConfig _config = null!;

        /// <summary>Every button made so far; those past the locations are hidden.</summary>
        public IReadOnlyList<TextButton> Buttons => _buttons;

        public Action? BackAsked { get; set; }

        public Action<ContentId>? Chosen { get; set; }

        /// <summary>Once, before the first draw.</summary>
        public void Attach(UiConfig config)
        {
            _config = config;
            Template.gameObject.SetActive(false);
            Title.color = config.TextColor;
            BackButton.Attach(config);
            BackButton.onClick.AddListener(() => BackAsked?.Invoke());
        }

        /// <summary>For a pooled window's next opening: no group or location drawn, at its top.</summary>
        public void Forget()
        {
            _group = default;
            BackAsked = null;
            Chosen = null;
            for (int i = 0; i < _buttons.Count; i++)
            {
                _drawn[i] = default;
                _buttons[i].gameObject.SetActive(false);
            }

            Scroll.Rewind();
        }

        public void Draw(in FixedString32Bytes group, IReadOnlyList<SendableLocation> locations)
        {
            if (group != _group)
            {
                _group = group;
                Title.SetText($"Send {group} to");
            }

            for (int i = 0; i < locations.Count; i++)
            {
                Show(i, locations[i]);
            }

            for (int i = locations.Count; i < _buttons.Count; i++)
            {
                _buttons[i].gameObject.SetActive(false);
            }
        }

        private void Show(int index, in SendableLocation location)
        {
            if (index == _buttons.Count)
            {
                MakeButton();
            }

            _buttons[index].gameObject.SetActive(true);
            if (location.DisplayName != _drawn[index].DisplayName)
            {
                _buttons[index].Label.SetText(location.DisplayName);
            }

            _drawn[index] = location;
        }

        private void MakeButton()
        {
            int index = _buttons.Count;
            var button = Instantiate(Template, Template.transform.parent, false);
            button.Attach(_config);
            button.onClick.AddListener(() => Chosen?.Invoke(_drawn[index].Id));
            _buttons.Add(button);
            _drawn.Add(default);
        }
    }
}
