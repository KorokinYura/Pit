using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>The shipped wiki window over the group panel's test world.</summary>
    public sealed class WikiWindowStage : IDisposable
    {
        /// <param name="content">The simulation's content; null for the test content.</param>
        /// <param name="startLocation">Where a new game begins, the only open location; null for every location open.</param>
        /// <param name="catalog">What the interface shows; null for the shipped catalog.</param>
        public WikiWindowStage(ContentDefinitions? content = null, string? startLocation = null, ContentCatalog? catalog = null)
        {
            Panel = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content, startLocation: startLocation);
            Player = new TestDiscoveries(Panel.Sim);
        }

        public GroupPanelStage Panel { get; }

        /// <summary>What the player has met and found.</summary>
        public TestDiscoveries Player { get; }

        /// <summary>The open window's view.</summary>
        public WikiView View => Panel.Ui.Canvas.GetComponentsInChildren<WikiView>().Single();

        public WikiRowView[] Rows => Shown<WikiRowView>();

        /// <summary>What the list says from its top.</summary>
        public string[] Names => Rows.Select(row => row.Name.text).ToArray();

        /// <summary>The page's headers from its top, each with its right side.</summary>
        public (string Label, string Right)[] Headers => Shown<WikiHeaderView>().Select(header => (header.Label.text, header.Right.text)).ToArray();

        /// <summary>The page's lines from its top; no drop's name.</summary>
        public LinkView[] Lines => Shown<LinkView>().Where(line => line.GetComponentInParent<DropRowView>() == null).ToArray();

        public DropRowView[] Drops => Shown<DropRowView>();

        /// <summary>The rare lists' slots; no drop's and no list row's.</summary>
        public WikiSlotView[] RareSlots => Shown<WikiSlotView>().Where(slot => slot.GetComponentInParent<DropRowView>() == null && slot.GetComponentInParent<WikiRowView>() == null).ToArray();

        public void Refresh()
        {
            Panel.Refresh();
        }

        /// <summary>The window, opened and drawn.</summary>
        public WikiView Open()
        {
            Panel.Refresh();
            Panel.Windows.Open(WindowId.Wiki);
            Panel.Refresh();
            return View;
        }

        /// <summary>The window's controller, the window opened first when it is closed.</summary>
        public WikiController OpenController()
        {
            return (WikiController)Panel.Windows.Open(WindowId.Wiki);
        }

        /// <summary>The page's lines between this header and the next.</summary>
        public LinkView[] LinesUnder(string label)
        {
            var headers = Shown<WikiHeaderView>();
            int index = Array.FindIndex(headers, header => header.Label.text == label);
            Assert.That(index, Is.GreaterThanOrEqualTo(0), label);
            float top = headers[index].transform.position.y;
            float bottom = index + 1 < headers.Length ? headers[index + 1].transform.position.y : float.NegativeInfinity;
            return Lines.Where(line => line.transform.position.y < top && line.transform.position.y > bottom).ToArray();
        }

        /// <summary>What these lines say: each name with its value.</summary>
        public (string Name, string Value)[] TextsUnder(string label)
        {
            return LinesUnder(label).Select(line => (line.Text.text, line.GetComponentInParent<WikiLineView>().Value.text)).ToArray();
        }

        public void ShowTab(WikiTab tab)
        {
            Panel.Click(View.Tabs[tab == WikiTab.Items ? 1 : 0]);
            Refresh();
        }

        /// <summary>The window, opened on the items' tab with this item chosen in its list.</summary>
        public WikiView OpenOnItem(string item)
        {
            Open();
            ShowTab(WikiTab.Items);
            // Found alone, so it has a row without scrolling.
            View.Items.Search.Field.text = Panel.Assets.ItemName(new ContentId(item));
            Refresh();
            Choose(item);
            View.Items.Search.Field.text = "";
            Refresh();
            return View;
        }

        /// <summary>The window, opened with this enemy chosen in its list.</summary>
        public WikiView OpenOn(string enemy)
        {
            Open();
            Choose(enemy);
            return View;
        }

        public void Choose(string entry)
        {
            Panel.Click(Rows.Single(row => row.Entry == new ContentId(entry)).Button);
            Refresh();
        }

        public void Dispose()
        {
            Panel.Dispose();
        }

        private T[] Shown<T>() where T : Component
        {
            IEnumerable<T> parts = View.GetComponentsInChildren<T>();
            return parts.OrderByDescending(part => part.transform.position.y).ThenBy(part => part.transform.position.x).ToArray();
        }
    }
}
