using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.UI.Common;
using TMPro;
using UnityEngine;

namespace Pit.UI.Menu
{
    /// <summary>The main menu's page of credits (manifest menu.credits): a scrolled list, a row per work, each as high as its texts.</summary>
    public sealed class CreditsView : MonoBehaviour
    {
        public TMP_Text Title = null!;
        public PixelScroll List = null!;
        [Tooltip("An inactive row in the list's content; one per work is made from it.")]
        public CreditRowView RowTemplate = null!;
        [Tooltip("Between two rows.")]
        public float RowGap;
        public TextButton Back = null!;

        private readonly List<CreditRowView> _rows = new List<CreditRowView>();

        /// <summary>The first at the top; after <see cref="Draw"/>.</summary>
        public IReadOnlyList<CreditRowView> Rows => _rows;

        /// <summary>Once, before it is shown.</summary>
        public void Attach(UiConfig config)
        {
            Title.color = config.TitleColor;
            RowTemplate.gameObject.SetActive(false);
            Back.Attach(config);
        }

        /// <summary>Once, while it is shown: a hidden text has no height yet.</summary>
        /// <param name="opened">Gets the address of a clicked link.</param>
        public void Draw(IReadOnlyList<CreditEntry> credits, UiConfig config, Tooltip tooltip, Action<string> opened)
        {
            float bottom = 0f;
            foreach (var credit in credits)
            {
                var row = Instantiate(RowTemplate, RowTemplate.transform.parent, false);
                row.name = $"Credit{_rows.Count}";
                row.gameObject.SetActive(true);
                float top = _rows.Count > 0 ? bottom + RowGap : 0f;
                ((RectTransform)row.transform).anchoredPosition = new Vector2(0f, -top);
                bottom = top + row.Draw(credit, config, tooltip, opened);
                _rows.Add(row);
            }

            List.content.sizeDelta = new Vector2(List.content.sizeDelta.x, bottom);
        }
    }
}
