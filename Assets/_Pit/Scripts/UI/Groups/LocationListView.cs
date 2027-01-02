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
    /// The groups window's list of the locations a group can be sent to, a row for each. It makes its rows on demand
    /// and reuses them. It decides nothing.
    /// </summary>
    public sealed class LocationListView : MonoBehaviour
    {
        public TextButton BackButton = null!;
        [Tooltip("Says which group is sent.")]
        public TMP_Text Title = null!;
        public PixelScroll Scroll = null!;
        [Tooltip("An inactive row; the list makes its rows from it.")]
        public LocationRowView Template = null!;

        private readonly List<LocationRowView> _rows = new List<LocationRowView>();
        private FixedString32Bytes _group;
        private UiConfig _config = null!;
        private Tooltip _tooltip = null!;
        private RectTransform _beside = null!;

        /// <summary>Every row made so far; those past the locations are hidden.</summary>
        public IReadOnlyList<LocationRowView> Rows => _rows;

        public Action? BackAsked { get; set; }

        public Action<ContentId>? Chosen { get; set; }

        /// <summary>Once, before the first draw.</summary>
        /// <param name="beside">The rect a row's tooltip stands right of.</param>
        public void Attach(UiConfig config, Tooltip tooltip, RectTransform beside)
        {
            _config = config;
            _tooltip = tooltip;
            _beside = beside;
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
            for (int i = 0; i < _rows.Count; i++)
            {
                _rows[i].Forget();
            }

            Scroll.Rewind();
        }

        /// <param name="keys">Read for the group.</param>
        public void Draw(in FixedString32Bytes group, IReadOnlyList<SendableLocation> locations, KeyCounts keys)
        {
            if (group != _group)
            {
                _group = group;
                Title.SetText($"Send {group} to");
            }

            for (int i = 0; i < locations.Count; i++)
            {
                if (i == _rows.Count)
                {
                    MakeRow();
                }

                _rows[i].Show(locations[i], keys.Of(locations[i].KeyId));
            }

            for (int i = locations.Count; i < _rows.Count; i++)
            {
                _rows[i].gameObject.SetActive(false);
            }
        }

        private void MakeRow()
        {
            var row = Instantiate(Template, Template.transform.parent, false);
            row.Attach(_config, _tooltip, _beside);
            row.Control.onClick.AddListener(() => Chosen?.Invoke(row.Location.Id));
            _rows.Add(row);
        }
    }
}
