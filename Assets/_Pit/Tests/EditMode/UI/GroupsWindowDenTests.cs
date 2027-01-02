using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Groups;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The groups window about a boss location, "Old den", whose key is the "Wolf lure": the send with a key and a group in the den.</summary>
    public sealed class GroupsWindowDenTests
    {
        private const string Den = TestContent.Den;
        private const string Key = TestContent.DenKey;

        private readonly List<Object> _created = new List<Object>();
        private GroupsWindowStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            var catalog = Create<ContentCatalog>("catalog");
            catalog.Assets.AddRange(new ShippedContent().LoadCatalog().Assets);
            var key = Create<ItemAsset>(Key);
            key.DisplayName = "Wolf lure";
            key.Kind = ItemKind.BossKey;
            var den = Create<LocationAsset>(Den);
            den.DisplayName = "Old den";
            den.KeyItem = key;
            catalog.Assets.Add(key);
            catalog.Assets.Add(den);
            _stage = new GroupsWindowStage(catalog, new TestContent().CreateWithDen());
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        /// <summary>The count is what an entry would take from: the group's bags and the stash, whatever is locked, and no other group's.</summary>
        [Test]
        public void KeyLine_CountFollowsThePickedUpKeys()
        {
            var group = _stage.Panel.CreateGroup(2);
            var other = _stage.Panel.CreateGroup(1);
            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            OpenLocations(group);
            AssertKeys(group, 1);
            Assert.That(Row(Den).Control.Label.text, Is.EqualTo("Old den"));
            uint version = _stage.Panel.Roster.Snapshot.Version;

            _stage.Sim.Give(_stage.Panel.Member(group, 1), Key, 2);
            _stage.Panel.Refresh();
            AssertKeys(group, 3);

            _stage.Sim.Give(_stage.Panel.Member(other, 0), Key, 5);
            _stage.Panel.Refresh();
            AssertKeys(group, 3);

            var bag = _stage.Sim.EntityManager.GetBuffer<Pit.Sim.Items.InventorySlot>(_stage.Panel.Member(group, 1));
            var slot = bag[0];
            slot.IsLocked = true;
            bag[0] = slot;
            _stage.Panel.Refresh();
            AssertKeys(group, 3);
            Assert.That(_stage.Panel.Roster.Snapshot.Version, Is.EqualTo(version), "precondition: nothing new in the roster");

            OpenLocations(other);
            AssertKeys(other, 6);
        }

        /// <summary>A loaded group may have its dead along in the village: their bags are out of reach.</summary>
        [Test]
        public void KeyLine_TheBagsOfTheDeadDontCount()
        {
            var group = _stage.Panel.CreateGroup(2);
            var second = _stage.Panel.Member(group, 1);
            _stage.Sim.Give(second, Key, 1);
            OpenLocations(group);
            AssertKeys(group, 1);

            _stage.Sim.EntityManager.SetComponentEnabled<Fallen>(second, true);
            _stage.Panel.Refresh();

            AssertKeys(group, 0);
        }

        [Test]
        public void NoKey_RowOffWithReason_OnAgainWithOne()
        {
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            var row = Row(Den);
            _stage.Panel.Hover(row);
            var tooltip = _stage.Panel.Tooltip;
            AssertKeys(group, 0);
            Assert.That(row.Control.interactable, Is.False);
            Assert.That((tooltip.gameObject.activeSelf, tooltip.Name.text, tooltip.Description.text), Is.EqualTo((true, "Old den", LocationRefusals.NoKey)));
            Assert.That(Bounds(tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.View).xMax), "beside the window, over no row");
            _stage.Click(row.Control);
            Assert.That(_stage.Panel.Orders.Sent, Is.Empty);

            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            _stage.Panel.Refresh();
            Assert.That((row.Control.interactable, tooltip.gameObject.activeSelf), Is.EqualTo((true, false)));
            _stage.Click(row.Control);

            var sent = _stage.Panel.Orders.Sent.Single();
            Assert.That((sent.Kind, sent.Target, sent.LocationId), Is.EqualTo((SentCommandKind.SendGroup, group, new ContentId(Den))));
        }

        /// <summary>The key's line is as readable as the name over it.</summary>
        [Test]
        public void KeyLine_ColorOfTheName_DimmedOnlyWhileTheRowIsOff()
        {
            var config = _stage.Panel.Ui.Config;
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            var row = Row(Den);
            Assert.That((row.Key.color, row.Control.Label.color), Is.EqualTo((config.DisabledTextColor, config.DisabledTextColor)), "without a key");

            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            _stage.Panel.Refresh();

            Assert.That((row.Key.color, row.Control.Label.color), Is.EqualTo((config.TextColor, config.TextColor)), "with one");
        }

        [Test]
        public void OrdinaryLocations_NoKeyLine_AlwaysOn()
        {
            OpenLocations(_stage.Panel.CreateGroup(1));

            var rows = _stage.View.Locations.Rows.Where(row => !row.Location.NeedsKey).ToArray();

            Assert.That(rows, Has.Length.EqualTo(_stage.Panel.Locations.All.Count - 1).And.Length.GreaterThan(1));
            Assert.That(rows.Select(row => row.Key.gameObject.activeSelf), Has.All.False);
            Assert.That(rows.Select(row => row.Control.interactable), Has.All.True);
            _stage.Panel.Hover(rows[0]);
            Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>Only what changed is written, and a frame without a change makes no garbage.</summary>
        [Test]
        public void KeyLine_Unchanged_NotWritten_NoAllocation()
        {
            OpenLocations(_stage.Panel.CreateGroup(2));
            var away = _stage.Panel.Member(_stage.Panel.CreateGroup(1, "arena"), 0);
            Frames(60);
            var key = Row(Den).Key;
            key.text = "mark";

            Assert.That(() => Frames(40), Is.Not.AllocatingGCMemory());
            Assert.That(key.text, Is.EqualTo("mark"));

            void Frames(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    _stage.Sim.EntityManager.SetHealth(away, 1 + i % 10);
                    _stage.Panel.Refresh();
                }
            }
        }

        /// <summary>The sizes the art manifest says; both lines are inside the row, one under the other, as far from its edges as an ordinary row's name.</summary>
        [Test]
        public void Rows_AsTheManifestSays()
        {
            var layout = Layout();
            OpenLocations(_stage.Panel.CreateGroup(1));
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_stage.View.Locations.Scroll.content);
            Canvas.ForceUpdateCanvases();

            var rows = _stage.View.Locations.Rows;
            foreach (var row in rows)
            {
                Assert.That(Bounds(row).height, Is.EqualTo((float)layout[row.Location.NeedsKey ? "keyButtonH" : "buttonH"]!).Within(0.01f), row.Location.DisplayName);
            }

            for (int i = 1; i < rows.Count; i++)
            {
                Assert.That(Bounds(rows[i - 1]).yMin - Bounds(rows[i]).yMax, Is.EqualTo((float)layout["gap"]!).Within(0.01f));
            }

            var den = Row(Den);
            var (box, name, key) = (Bounds(den), Bounds(den.Control.Label), Bounds(den.Key));
            Assert.That(name.yMin, Is.EqualTo(key.yMax).Within(0.01f));
            Assert.That((name.yMax, key.yMin), Is.EqualTo((box.yMax, box.yMin)));
            den.Key.ForceMeshUpdate();
            den.Control.Label.ForceMeshUpdate();
            Assert.That((den.Control.Label.isTextTruncated, den.Key.isTextTruncated), Is.EqualTo((false, false)));
            Assert.That(den.Key.preferredWidth, Is.LessThan(box.width));
            Assert.That((name.height, key.height), Is.EqualTo(((float)layout["buttonH"]!, (float)layout["buttonH"]!)), "each line as high as an ordinary row");
            Assert.That(den.Key.preferredHeight, Is.LessThanOrEqualTo(key.height));
        }

        /// <summary>A list longer than its viewport, its rows of both heights, scrolls to its last row and no further.</summary>
        [Test]
        public void LongList_ScrollsToItsEnd()
        {
            OpenLocations(_stage.Panel.CreateGroup(1));
            var list = _stage.View.Locations;
            var shown = Enumerable.Range(0, 40).Select(i => _stage.Panel.Locations.All[i % _stage.Panel.Locations.All.Count]).ToArray();
            Assert.That(shown.Count(location => location.NeedsKey), Is.InRange(2, 38), "precondition: both heights");

            list.Draw("long", shown, new KeyCounts(_stage.Sim.World, _stage.Panel.Locations));
            Canvas.ForceUpdateCanvases();
            var rows = list.Rows;
            var view = Bounds(list.Scroll.viewport);
            Assert.That(list.Scroll.content.rect.height, Is.EqualTo(rows.Sum(row => Bounds(row).height) + (rows.Count - 1) * (float)Layout()["gap"]!).Within(0.01f));
            Assert.That(list.Scroll.content.rect.height, Is.GreaterThan(view.height));
            Assert.That(list.Scroll.verticalScrollbar.gameObject.activeInHierarchy, Is.True);
            Assert.That(Bounds(rows[0]).yMax, Is.EqualTo(view.yMax).Within(0.01f));
            Assert.That(Bounds(rows[rows.Count - 1]).yMax, Is.LessThan(view.yMin));

            list.Scroll.verticalNormalizedPosition = 0f;

            Assert.That(Bounds(rows[rows.Count - 1]).yMin, Is.EqualTo(view.yMin).Within(1f));
            Assert.That(Bounds(rows[0]).yMin, Is.GreaterThan(view.yMax));
        }

        /// <summary>A window taken from the pool draws its rows anew.</summary>
        [Test]
        public void Reopened_KeyLineThere()
        {
            var group = _stage.Panel.CreateGroup(1);
            OpenLocations(group);
            _stage.Panel.Windows.TryCloseFocused();

            OpenLocations(group);

            AssertKeys(group, 0);
            Assert.That(Row(Den).Control.Label.text, Is.EqualTo("Old den"));
        }

        /// <summary>Only a resurrection raises the dead there: off for the whole run, whoever is dead and however long.</summary>
        [Test]
        public void Rejoin_InTheDen_OffWithReason()
        {
            var config = _stage.Sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 3;
            _stage.Sim.SetSingleton(config);
            var group = _stage.Panel.CreateGroup(2);
            _stage.OpenSettings(group);
            var button = _stage.View.Settings.RejoinButton;
            _stage.Panel.Hover(button);
            var tooltip = _stage.Panel.Tooltip;
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "precondition: nothing to say in the village");

            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            _stage.Sim.SendGroup(group, Den);
            _stage.Panel.Refresh();
            Assert.That((button.interactable, tooltip.gameObject.activeSelf), Is.EqualTo((false, true)));
            Assert.That((tooltip.Name.text, tooltip.Description.text), Is.EqualTo(("Rejoin", LocationRefusals.NoRejoinInDen)));

            _stage.Sim.RequestDamage(_stage.Panel.Member(group, 1), 100_000);
            _stage.Sim.Tick(6);
            _stage.Panel.Refresh();
            Assert.That(button.interactable, Is.False, "past the delay");

            _stage.Sim.Recall(group);
            _stage.Panel.Refresh();
            Assert.That(tooltip.gameObject.activeSelf, Is.False);
        }

        /// <summary>The group's health changes all through a fight: the tooltip that says the same is not laid out anew.</summary>
        [Test]
        public void RejoinTooltip_RosterChanges_NotWrittenAgain()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            _stage.Sim.SendGroup(group, Den);
            _stage.OpenSettings(group);
            _stage.Panel.Hover(_stage.View.Settings.RejoinButton);
            var tooltip = _stage.Panel.Tooltip;
            Assert.That(tooltip.Description.text, Is.EqualTo(LocationRefusals.NoRejoinInDen), "precondition");
            uint version = _stage.Panel.Roster.Snapshot.Version;
            tooltip.Description.text = "mark";

            _stage.HirePool("hired");
            _stage.Panel.Refresh();

            Assert.That(_stage.Panel.Roster.Snapshot.Version, Is.Not.EqualTo(version), "precondition: drawn again");
            Assert.That((tooltip.gameObject.activeSelf, tooltip.Description.text), Is.EqualTo((true, "mark")));
        }

        /// <summary>As on any other tile: it takes the drop, and the simulation's refusal says why.</summary>
        [Test]
        public void DropOnTheTileOfAGroupInTheDen_Refused()
        {
            var group = _stage.Panel.CreateGroup(1);
            var hired = _stage.HirePool("hired");
            _stage.Sim.Give(_stage.Sim.Stash, Key, 1);
            _stage.Sim.SendGroup(group, Den);
            _stage.Open();

            _stage.Drag(_stage.PoolRow(hired), _stage.Tile(group));

            Assert.That(_stage.Panel.GroupOrders.Moves.Single(), Is.EqualTo((hired, group)));
            _stage.Sim.MoveMember(hired, group);
            Assert.That(_stage.Sim.RejectionReasons(), Is.EqualTo(new[] { LocationRefusals.NoJoinInDen }));
        }

        private T Create<T>(string key)
            where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = key;
            _created.Add(asset);
            return asset;
        }

        /// <summary>The list's sizes in the art manifest.</summary>
        private JToken Layout()
        {
            return JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupsWindow"]!["locations"]!;
        }

        private void OpenLocations(Entity group)
        {
            _stage.OpenSettings(group);
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
        }

        private LocationRowView Row(string key)
        {
            return _stage.View.Locations.Rows.Single(row => row.gameObject.activeSelf && row.Location.Id == new ContentId(key));
        }

        /// <summary>The den's row says this count, and an entry counts the same.</summary>
        private void AssertKeys(Entity group, int count)
        {
            Assert.That((Row(Den).Key.gameObject.activeInHierarchy, Row(Den).Key.text), Is.EqualTo((true, $"Wolf lure: {count}")));
            Assert.That(new BossKeys(_stage.Sim.EntityManager, _stage.Sim.Stash).CountFor(group, new ContentId(Key)), Is.EqualTo(count));
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
