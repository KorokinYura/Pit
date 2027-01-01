using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// The scrolled column a page of the wiki is laid out in, one part under the other on whole lines: a page begins it under its
    /// head, adds its headers, texts, lines, drops and slots from the top down, and ends it. The parts' views are made on demand
    /// and used again by the next layout.
    /// </summary>
    public sealed class WikiColumn : MonoBehaviour, IViewReset
    {
        [Tooltip("It scrolls by whole lines (its step is LineHeight).")]
        public PixelScroll Scroll = null!;
        [Tooltip("A line, in canvas units (manifest wiki.enemies.details.step).")]
        public float LineHeight;
        [Tooltip("A text's rect starts this far above its line and ends this far below it, as a pixel text's (16 px over a 12 px line).")]
        public float TextLift;
        [Tooltip("Inactive, as every template here: where it stands in its part's first line.")]
        public WikiHeaderView HeaderTemplate = null!;
        [Tooltip("The lines a header takes (manifest wiki.header.lines).")]
        public int HeaderLines;
        public WikiLineView LineTemplate = null!;
        public DropRowView DropTemplate = null!;
        [Tooltip("Manifest wiki.drops.columns and pitchX.")]
        public int DropColumns;
        public float DropPitch;
        public WikiSlotView SlotTemplate = null!;
        [Tooltip("Manifest wiki.rare.columns and pitchX.")]
        public int SlotColumns;
        public float SlotPitch;
        [Tooltip("The lines a row of drops or of slots takes (manifest wiki.drops.lines and wiki.rare.lines).")]
        public int GridLines;

        private Parts<WikiHeaderView> _headers = null!;
        private Parts<WikiLineView> _lines = null!;
        private Parts<DropRowView> _drops = null!;
        private Parts<WikiSlotView> _slots = null!;
        // The first line under what is laid out; with cells, the grid's first.
        private int _line;
        // The open grid: what stands in it, and how many beside each other.
        private int _cells;
        private int _columns;

        /// <summary>A link was clicked: the entry and the tab it is on.</summary>
        public Action<ContentId, WikiTab>? LinkClicked { get; set; }

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, SlotLooks looks, Tooltip tooltip, ItemTooltip itemTooltip)
        {
            // A glyph at the column's left or right edge may reach a unit past it: the mask lets it.
            Scroll.viewport.GetComponent<RectMask2D>().padding = new Vector4(-TextLift, 0f, -TextLift, 0f);
            Action<ContentId, WikiTab> clicked = (entry, tab) => LinkClicked?.Invoke(entry, tab);
            _headers = new Parts<WikiHeaderView>(HeaderTemplate, header => header.Attach(config));
            _lines = new Parts<WikiLineView>(LineTemplate, line => line.Attach(config, tooltip, clicked));
            _drops = new Parts<DropRowView>(DropTemplate, drop => drop.Attach(config, looks, tooltip, itemTooltip, clicked));
            _slots = new Parts<WikiSlotView>(SlotTemplate, slot => slot.Attach(config, looks, tooltip, itemTooltip, clicked));
        }

        /// <summary>Starts a layout under a page's head.</summary>
        /// <param name="lines">The head's lines.</param>
        public void Begin(int lines)
        {
            _line = lines;
            _cells = 0;
            _headers.Begin();
            _lines.Begin();
            _drops.Begin();
            _slots.Begin();
        }

        public void AddHeader(string label, string right = "")
        {
            CloseGrid();
            _headers.Next(Down(_line)).Show(label, right);
            _line += HeaderLines;
        }

        /// <summary>The page's own wrapped text, as set, a child of a rect at the column's top left.</summary>
        public void AddText(TMP_Text text)
        {
            CloseGrid();
            text.ForceMeshUpdate();
            int lines = text.textInfo.lineCount;
            var rect = text.rectTransform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, TextLift - (_line * LineHeight));
            rect.sizeDelta = new Vector2(rect.sizeDelta.x, (lines * LineHeight) + (2f * TextLift));
            _line += lines;
        }

        /// <summary>What comes next stands on this line at the highest: a head beside the last text goes on down to it.</summary>
        public void GoDownTo(int line)
        {
            CloseGrid();
            _line = Math.Max(_line, line);
        }

        public WikiLineView AddLine()
        {
            CloseGrid();
            return _lines.Next(Down(_line++));
        }

        public DropRowView AddDrop()
        {
            return _drops.Next(NextCell(DropColumns, DropPitch));
        }

        public WikiSlotView AddSlot()
        {
            return _slots.Next(NextCell(SlotColumns, SlotPitch));
        }

        /// <summary>Hides the views the layout didn't use; the column is as long as the layout.</summary>
        public void End()
        {
            CloseGrid();
            _headers.End();
            _lines.End();
            _drops.End();
            _slots.End();
            var content = Scroll.content;
            content.sizeDelta = new Vector2(content.sizeDelta.x, _line * LineHeight);
        }

        public void Forget()
        {
            LinkClicked = null;
            Scroll.Rewind();
        }

        private Vector2 Down(int line)
        {
            return new Vector2(0f, -line * LineHeight);
        }

        private Vector2 NextCell(int columns, float pitch)
        {
            _columns = columns;
            var place = Down(_line + (_cells / columns * GridLines)) + new Vector2(_cells % columns * pitch, 0f);
            _cells++;
            return place;
        }

        /// <summary>What comes next stands under the grid's last row.</summary>
        private void CloseGrid()
        {
            if (_cells > 0)
            {
                _line += (_cells + _columns - 1) / _columns * GridLines;
                _cells = 0;
            }
        }

        /// <summary>The views of one kind of part, made from its template on demand, each layout using them from the first.</summary>
        private sealed class Parts<T> where T : MonoBehaviour
        {
            private readonly T _template;
            private readonly Vector2 _place;
            private readonly Action<T> _attach;
            private readonly List<T> _views = new List<T>();
            private int _used;

            public Parts(T template, Action<T> attach)
            {
                _template = template;
                _place = ((RectTransform)template.transform).anchoredPosition;
                _attach = attach;
                template.gameObject.SetActive(false);
            }

            public void Begin()
            {
                _used = 0;
            }

            /// <param name="by">How far from the template's own place it stands.</param>
            public T Next(Vector2 by)
            {
                if (_used == _views.Count)
                {
                    var made = Instantiate(_template, _template.transform.parent, false);
                    _attach(made);
                    _views.Add(made);
                }

                var view = _views[_used++];
                ((RectTransform)view.transform).anchoredPosition = _place + by;
                view.gameObject.SetActive(true);
                return view;
            }

            public void End()
            {
                for (int i = _used; i < _views.Count; i++)
                {
                    _views[i].gameObject.SetActive(false);
                }
            }
        }
    }
}
