using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Presentation.Roster;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Groups;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shipped groups window.</summary>
    public sealed class GroupsWindowViewTests
    {
        private GroupsWindowStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new GroupsWindowStage();
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        [Test]
        public void Tiles_PoolFirst_AddLast_FollowSnapshot()
        {
            var first = _stage.Panel.CreateGroup(2);
            var second = _stage.Panel.CreateGroup(3);
            _stage.HirePool("lone");
            _stage.Open();

            var tiles = _stage.Tiles;
            Assert.That(tiles.Select(tile => tile.Group), Is.EqualTo(new[] { first, second }));
            Assert.That(tiles.Select(tile => tile.Name.text), Is.EqualTo(new[] { "Group 1", "Group 2" }));
            Assert.That(tiles.Select(tile => tile.Place.text), Has.All.EqualTo("Village"));
            Assert.That(tiles.Select(tile => tile.Count.text), Is.EqualTo(new[] { "×2", "×3" }));
            Assert.That(_stage.View.PoolTile.Name.text, Is.EqualTo("Pool"));
            Assert.That(_stage.View.PoolTile.Count.text, Is.EqualTo("×1"));
            AssertOrder();

            _stage.Sim.Disband(first);
            _stage.Panel.Refresh();
            Assert.That(_stage.Tiles, Is.EqualTo(new[] { tiles[0] }), "the first tile shows the other group");
            Assert.That(tiles[0].Group, Is.EqualTo(second));
            Assert.That(tiles[0].Name.text, Is.EqualTo("Group 2"));
            Assert.That(tiles[0].Count.text, Is.EqualTo("×3"));
            Assert.That(_stage.View.PoolTile.Count.text, Is.EqualTo("×3"));

            _stage.Panel.CreateGroup(1);
            _stage.Panel.CreateGroup(1);
            _stage.Panel.Refresh();
            Assert.That(_stage.Tiles, Has.Length.EqualTo(3));
            Assert.That(_stage.Tiles.Take(2), Is.EqualTo(tiles), "both again, none made anew");
            AssertOrder();
        }

        [Test]
        public void Tile_PlaceCombatAndDead()
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            _stage.Open();
            var tile = _stage.Tiles[0];
            Assert.That(tile.Place.text, Is.Not.Empty.And.Not.EqualTo("Village"));
            Assert.That(tile.Combat.enabled, Is.False);
            Assert.That(tile.Dead.enabled, Is.False);

            var rat = _stage.Sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));
            _stage.Sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = _stage.Panel.Member(group, 0) });
            _stage.Sim.RequestDamage(_stage.Panel.Member(group, 1), 100000);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();

            Assert.That(tile.Combat.enabled, Is.True);
            Assert.That(tile.Dead.enabled, Is.True);

            _stage.Sim.Recall(group);
            _stage.Panel.Refresh();
            Assert.That(tile.Combat.enabled, Is.False);
            Assert.That(tile.Dead.enabled, Is.False);
            Assert.That(tile.Place.text, Is.EqualTo("Village"));
        }

        /// <summary>A place too long for the tile is whole in the tooltip, under the group's name, also when it changes under the pointer.</summary>
        [Test]
        public void Tile_PlaceCut_WholeInTheTooltip()
        {
            const string longPlace = "Pack leader's den";
            var group = _stage.Panel.CreateGroup(1);
            _stage.Open();
            LayOut();
            var tile = _stage.Tiles[0];
            var tooltip = _stage.Panel.Tooltip;
            _stage.Panel.Hover(tile);
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "precondition: nothing is cut");
            var row = new RosterGroup(group, 1, "Group 1", new ContentId("den"), longPlace, true, false, GroupTargetMode.Focus, false, 0, 1);

            tile.Show(row, false);

            Assert.That((tooltip.gameObject.activeSelf, tooltip.Name.text, tooltip.Description.text), Is.EqualTo((true, "Group 1", $"<noparse>{longPlace}</noparse>")));
        }

        [Test]
        public void Rows_NameLevelClass()
        {
            var lone = _stage.HirePool("lone");
            _stage.Sim.SetLevel(lone, 3);
            _stage.Open();

            var row = _stage.PoolRow(lone);
            Assert.That(row.Name.text, Is.EqualTo("lone"));
            Assert.That(row.Class.text, Is.EqualTo($"Level 3, {row.Drawn.ClassName}"));
            Assert.That(row.Drawn.ClassName, Is.Not.Empty);
        }

        /// <summary>
        /// "Level 1, Elemental mage" is not cut (Yura, 2026-12-23); the builder's: neither is any shipped class at a two-digit
        /// level, in each of the four lists, beside any name from the content's lists, the leader's too.
        /// </summary>
        [Test]
        public void Rows_EveryShippedClassWhole_AtTwoDigitLevel()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.HirePool("lone");
            _stage.Open();
            AssertClassesWhole(_stage.View.Pool);

            _stage.OpenCreate();
            _stage.Click(_stage.Shown(_stage.View.Create.Candidates)[0]);
            _stage.Panel.Refresh();
            AssertClassesWhole(_stage.View.Create.Candidates);
            AssertClassesWhole(_stage.View.Create.Members);

            _stage.OpenSettings(group);
            AssertClassesWhole(_stage.View.Settings.Members);
        }

        /// <summary>The name takes the room a short class leaves: an 11-letter leader's name beside "Level 50, Warrior" is whole.</summary>
        [Test]
        public void Rows_LeaderNameWhole_BesideShortClass()
        {
            const string name = "Christopher";
            _stage.OpenSettings(_stage.Panel.CreateGroup(1));
            var row = _stage.Shown(_stage.View.Settings.Members)[0];

            row.Show(Described(row, name, _stage.Panel.Assets.ClassName(new ContentId("warrior")), 50, isLeader: true), isChosen: false);
            LayOut();

            Assert.That(row.GetComponent<LeaderName>().Crown.enabled, Is.True, "precondition: the crown takes its room");
            Assert.That(row.Name.text, Is.EqualTo(name));
            Assert.That(row.Name.preferredWidth, Is.LessThanOrEqualTo(row.Name.rectTransform.rect.width));
            Assert.That(row.Name.isTextTruncated, Is.False);
            Assert.That(row.Class.isTextTruncated, Is.False);
            Assert.That(Bounds(row.Name).xMax, Is.LessThan(ClassStart(row)));
        }

        /// <summary>A row reused for another class: the name's end follows the class drawn now, whatever was drawn before.</summary>
        [Test]
        public void Row_ReusedForAnotherClass_NameEndsAtItsText()
        {
            var assets = _stage.Panel.Assets;
            string mage = assets.ClassName(new ContentId(MageContent.Mage));
            string warrior = assets.ClassName(new ContentId("warrior"));
            _stage.HirePool("lone");
            _stage.Open();
            var row = _stage.Shown(_stage.View.Pool)[0];

            float besideMage = NameEnd(row, mage);
            float besideWarrior = NameEnd(row, warrior);
            float besideMageAgain = NameEnd(row, mage);

            Assert.That(besideWarrior, Is.GreaterThan(besideMage), "a shorter text leaves the name more");
            Assert.That(besideMageAgain, Is.EqualTo(besideMage).Within(0.01f));
        }

        /// <summary>
        /// A class name too long for the row at level 99 in each of the four lists: the level is seen, the class is cut and
        /// whole in the row's tooltip.
        /// </summary>
        [Test]
        public void Rows_TooLongClass_LevelSeen_WholeInTooltip()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.HirePool("lone");
            _stage.Open();
            AssertTooLongClass(_stage.View.Pool);

            _stage.OpenCreate();
            _stage.Click(_stage.Shown(_stage.View.Create.Candidates)[0]);
            _stage.Panel.Refresh();
            AssertTooLongClass(_stage.View.Create.Candidates);
            AssertTooLongClass(_stage.View.Create.Members);

            _stage.OpenSettings(group);
            AssertTooLongClass(_stage.View.Settings.Members);
        }

        [Test]
        public void Rows_ReusedNotRebuilt_NoAllocationSteadyState()
        {
            var away = _stage.Panel.CreateGroup(4, "arena");
            var pooled = Enumerable.Range(0, 5).Select(i => _stage.HirePool($"pooled{i}")).ToArray();
            _stage.Open();
            var rows = _stage.Shown(_stage.View.Pool);
            Assert.That(rows.Select(row => row.Drawn.Character), Is.EqualTo(pooled));

            _stage.Sim.EntityManager.DestroyEntity(pooled[0]);
            _stage.Panel.Refresh();
            Assert.That(_stage.Shown(_stage.View.Pool), Is.EqualTo(rows.Take(4)), "the same rows show the rest");
            Assert.That(rows.Take(4).Select(row => row.Name.text), Is.EqualTo(new[] { "pooled1", "pooled2", "pooled3", "pooled4" }));
            _stage.HirePool("pooled5");
            _stage.Panel.Refresh();
            Assert.That(_stage.Shown(_stage.View.Pool), Is.EqualTo(rows), "none made anew");

            var hurt = _stage.Panel.Member(away, 1);
            RefreshFrames(hurt, 60);
            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory(), "the pool view");

            _stage.Click(_stage.View.AddTile.Control);
            _stage.Panel.Refresh();
            _stage.Click(_stage.Shown(_stage.View.Create.Candidates)[0]);
            RefreshFrames(hurt, 60);
            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory(), "the create view");
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            var lone = _stage.HirePool("lone");
            _stage.Open();
            var tile = _stage.Tiles[0];
            var row = _stage.PoolRow(lone);
            // Marks any write would undo.
            var texts = new[] { tile.Name, tile.Place, tile.Count, _stage.View.PoolTile.Count, _stage.View.Active, row.Name, row.Class };
            foreach (var text in texts)
            {
                text.text = "mark";
            }

            tile.Combat.enabled = true;
            tile.Dead.enabled = true;

            _stage.Panel.Refresh();
            _stage.Sim.RequestDamage(_stage.Panel.Member(group, 0), 7);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();

            Assert.That(texts.Select(text => text.text), Has.All.EqualTo("mark"));
            Assert.That(tile.Combat.enabled, Is.True);
            Assert.That(tile.Dead.enabled, Is.True);
        }

        [Test]
        public void FitsAt1366x768()
        {
            var canvas = (RectTransform)_stage.Panel.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(1366f, 768f);
            for (int i = 0; i < 12; i++)
            {
                _stage.Panel.CreateGroup(1);
            }

            for (int i = 0; i < 40; i++)
            {
                _stage.HirePool($"pooled{i}");
            }

            _stage.Open();
            LayOut();
            var view = _stage.View;
            var window = Bounds(view);
            Assert.That(Holds(Bounds(canvas), window), Is.True, "the window is on the screen");
            Assert.That(window.xMin, Is.EqualTo(Mathf.Round(window.xMin)), "on whole pixels");
            Assert.That(window.yMin, Is.EqualTo(Mathf.Round(window.yMin)));
            AssertInside(window, view.PoolTile, view.TilesScroll.viewport, view.AddTile, view.TilesScroll.horizontalScrollbar, view.Active, view.Pool);
            AssertApart(new Component[] { view.PoolTile, view.TilesScroll.viewport, view.AddTile, view.TilesScroll.horizontalScrollbar, view.Active, view.Body });
            AssertScrolls(view.Pool);
            AssertTextsInside(view.Pool.Rows[0], view.Pool.Rows[0].Name, view.Pool.Rows[0].Class);

            _stage.Click(view.AddTile.Control);
            _stage.Panel.Refresh();
            for (int i = 0; i < 20; i++)
            {
                _stage.Click(view.Create.Candidates.Rows[i]);
            }

            _stage.Panel.Refresh();
            LayOut();
            var create = view.Create;
            AssertInside(window, create.Candidates, create.Members, create.Name, create.Modes, create.CreateButton);
            AssertScrolls(create.Candidates);
            AssertScrolls(create.Members);
            AssertInside(Bounds(create.CreateButton), create.CreateButton.Label);
            AssertInside(Bounds(create), create.Modes.Name);
            AssertApart(new Component[] { create.Candidates, create.Members, create.Name, create.Modes, create.CreateButton });
        }

        [Test]
        public void LongTexts_StayInTheirBoxes()
        {
            var group = _stage.Panel.CreateGroup(1, "arena");
            _stage.Sim.Rename(group, "The long and winding name");
            var lone = _stage.HirePool("A hero with a name far too long for any row of it");
            _stage.Open();
            LayOut();
            var tile = _stage.Tiles[0];
            var row = _stage.PoolRow(lone);

            AssertTextsInside(tile, tile.Name, tile.Place, tile.Count);
            AssertTextsInside(row, row.Name, row.Class);
            Assert.That(Bounds(row.Name).xMax, Is.LessThan(ClassStart(row)));
            Assert.That(Bounds(tile.Count).Overlaps(Bounds(tile.Combat)), Is.False);
            Assert.That(Bounds(tile.Combat).Overlaps(Bounds(tile.Dead)), Is.False);
            foreach (var text in new[] { tile.Name, tile.Place, row.Name, row.Class, _stage.Panel.Parts.DragIcon.Name })
            {
                Assert.That(text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), text.name);
                Assert.That(text.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap), text.name);
                Assert.That(text.richText, Is.False, text.name);
            }

            row.Name.ForceMeshUpdate();
            Assert.That(row.Name.textInfo.characterInfo.Take(row.Name.textInfo.characterCount).Select(info => info.character), Does.Contain('…'));
            // The typed name scrolls inside its field.
            var field = _stage.View.Create.Name.Field;
            Assert.That(field.textViewport.GetComponent<RectMask2D>(), Is.Not.Null);
            Assert.That(field.richText, Is.False);
            Assert.That(field.lineType, Is.EqualTo(TMP_InputField.LineType.SingleLine));
        }

        /// <summary>The wheel over the tiles: down goes on to the right, as down the page does, on whole units.</summary>
        [Test]
        public void WheelOverTiles_ScrollsSideways()
        {
            for (int i = 0; i < 12; i++)
            {
                _stage.Panel.CreateGroup(1);
            }

            _stage.Open();
            LayOut();
            var scroll = _stage.View.TilesScroll;
            Wheel(scroll, -1.3f);
            float x = scroll.content.anchoredPosition.x;
            Assert.That(x, Is.LessThan(0f));
            Assert.That(x, Is.EqualTo(Mathf.Round(x)));

            Wheel(scroll, 1.3f);
            Assert.That(scroll.content.anchoredPosition.x, Is.Zero);
        }

        [Test]
        public void AddTile_PinnedRight_TilesScroll()
        {
            _stage.Panel.CreateGroup(1);
            _stage.Open();
            LayOut();
            var view = _stage.View;
            var scroll = view.TilesScroll;
            var add = Bounds(view.AddTile);
            var pool = Bounds(view.PoolTile);
            Assert.That(scroll.horizontalScrollbarVisibility, Is.EqualTo(ScrollRect.ScrollbarVisibility.AutoHide), "shown only when they don't fit");
            Assert.That(scroll.content.rect.width, Is.LessThan(scroll.viewport.rect.width), "one tile fits");

            for (int i = 0; i < 12; i++)
            {
                _stage.Panel.CreateGroup(1);
            }

            _stage.Panel.Refresh();
            LayOut();
            var viewport = Bounds(scroll.viewport);
            Assert.That(scroll.horizontalScrollbar.gameObject.activeInHierarchy, Is.True);
            Assert.That(Holds(viewport, Bounds(_stage.Tiles[0])), Is.True, "the first tile shows");
            scroll.horizontalScrollbar.value = 1f;
            Assert.That(Holds(viewport, Bounds(_stage.Tiles.Last())), Is.True, "the scroll bar reaches the last tile");
            Assert.That(Bounds(view.AddTile), Is.EqualTo(add), "pinned");
            Assert.That(Bounds(view.PoolTile), Is.EqualTo(pool));
            Assert.That(pool.xMax, Is.LessThan(viewport.xMin));
            Assert.That(viewport.xMax, Is.LessThan(add.xMin));
            Assert.That(add.xMax, Is.EqualTo(Bounds(view.Body).xMax), "at the right end");
            scroll.horizontalScrollbar.value = 0f;
            Assert.That(Holds(viewport, Bounds(_stage.Tiles[0])), Is.True, "and back");
        }

        [Test]
        public void Settings_CrownOnTheLeader()
        {
            var group = _stage.Panel.CreateGroup(3, "arena");
            _stage.OpenSettings(group);
            var rows = _stage.Shown(_stage.View.Settings.Members);
            var crowns = rows.Select(row => row.GetComponent<LeaderName>()).ToArray();
            Assert.That(crowns.Select(crown => crown != null), Has.All.True);
            Assert.That(_stage.View.Settings.MembersTitle.text, Is.EqualTo("Members"), "the crown says who leads");
            Assert.That(crowns.Select(crown => crown.Crown.enabled), Is.EqualTo(new[] { true, false, false }));
            LayOut();
            Assert.That(Bounds(crowns[0].Crown).Overlaps(Bounds(crowns[0].Name)), Is.False);
            Assert.That(Holds(Bounds(rows[0]), Bounds(crowns[0].Crown)), Is.True);

            _stage.Sim.RequestDamage(_stage.Panel.Member(group, 0), 100000);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();
            Assert.That(crowns.Select(crown => crown.Crown.enabled), Is.EqualTo(new[] { false, true, false }), "the first one is dead");
        }

        [Test]
        public void ActiveLine_ThreeDigitsFit()
        {
            _stage.Open();
            LayOut();
            var view = _stage.View;
            view.Active.SetText("Active: 888 / 888");

            Assert.That(view.Active.preferredWidth, Is.LessThanOrEqualTo(view.Active.rectTransform.rect.width));
            AssertTextsInside(view, view.Active);
            AssertApart(new Component[] { view.Active, view.TilesScroll.horizontalScrollbar, view.AddTile, view.Body });
        }

        [Test]
        public void FocusTip_SaysMembersStayNear()
        {
            _stage.OpenSettings(_stage.Panel.CreateGroup(1));

            _stage.Panel.Hover(_stage.View.Settings.Modes.Focus);

            Assert.That(_stage.Panel.Tooltip.Description.text, Does.Contain("near the leader"));
        }

        [Test]
        public void ModeButtons_SayWhatTheyDo()
        {
            var group = _stage.Panel.CreateGroup(1);
            _stage.OpenSettings(group);
            AssertTips(_stage.View.Settings.Modes);

            _stage.Click(_stage.View.AddTile.Control);
            _stage.Panel.Refresh();
            AssertTips(_stage.View.Create.Modes);
        }

        /// <summary>The caret stays between the field's rims, and the whole text out of the 2 units in which the mask fades a text out.</summary>
        [Test]
        public void NameField_CaretInside_TextNotMasked()
        {
            const float Rim = 2f;
            const float Fade = 2f;
            // Round each glyph in the font's texture.
            const float GlyphPadding = 1f;
            var group = _stage.Panel.CreateGroup(1);
            _stage.Open();
            foreach (var name in new[] { _stage.View.Create.Name, _stage.View.Settings.Name })
            {
                _stage.Click(name == _stage.View.Create.Name ? _stage.View.AddTile.Control : _stage.Tile(group).Control);
                _stage.Panel.Refresh();
                LayOut();
                string where = name.transform.parent.name;
                var text = name.Field.textComponent;
                var inside = Shrink(Bounds(name.Frame), Rim);
                var mask = name.Field.textViewport.GetComponent<RectMask2D>();
                var shown = Bounds(name.Field.textViewport);
                shown = Rect.MinMaxRect(shown.xMin + mask.padding.x, shown.yMin + mask.padding.y, shown.xMax - mask.padding.z, shown.yMax - mask.padding.w);
                // Else TextMeshPro centers the caret on the text's pivot.
                Assert.That(text.verticalAlignment, Is.Not.EqualTo(VerticalAlignmentOptions.Geometry), where);
                Assert.That(name.Hint.alignment, Is.EqualTo(text.alignment), where);
                foreach (string typed in new[] { "qwe", "Aljy", "" })
                {
                    name.Field.text = typed;
                    text.ForceMeshUpdate(true);
                    // The field adds an empty last one.
                    Assert.That(text.textInfo.characterCount, Is.EqualTo(typed.Length + 1), where);
                    for (int i = 0; i < text.textInfo.characterCount; i++)
                    {
                        var letter = text.textInfo.characterInfo[i];
                        var whole = In(text, letter.origin, letter.descender, letter.origin + 1f, letter.ascender);
                        var caret = Rect.MinMaxRect(whole.xMin, Mathf.Max(whole.yMin, shown.yMin), whole.xMax, Mathf.Min(whole.yMax, shown.yMax));
                        Assert.That(caret.height, Is.GreaterThan(letter.pointSize), $"{where}: as tall as the letters");
                        Assert.That(Holds(inside, caret), Is.True, $"{where}: the caret at {i} of {typed}: {caret} in {inside}");
                        var off = caret.min - Bounds(name.Frame).min;
                        Assert.That(off, Is.EqualTo(new Vector2(Mathf.Round(off.x), Mathf.Round(off.y))), $"{where}: on whole units");
                        if (letter.isVisible)
                        {
                            var glyph = Shrink(In(text, letter.vertex_BL.position.x, letter.vertex_BL.position.y, letter.vertex_TR.position.x, letter.vertex_TR.position.y), GlyphPadding);
                            Assert.That(Holds(Shrink(shown, Fade), glyph), Is.True, $"{where}: {letter.character} of {typed}: {glyph} in {shown}");
                        }
                    }
                }
            }
        }

        [Test]
        public void NameField_FocusFrameAndHint()
        {
            using var input = new EditModeInput();
            _stage.OpenCreate();
            var name = _stage.View.Create.Name;
            Assert.That(name.Frame.sprite, Is.SameAs(name.Plain));

            input.Focus(name.Field);
            Assert.That(name.Frame.sprite, Is.SameAs(name.Focused));

            // As Enter does.
            name.Field.DeactivateInputField();
            Assert.That(name.Frame.sprite, Is.SameAs(name.Plain));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.Null, "Enter there again is the game's");
        }

        [Test]
        public void DragInTheList_ShowsWhereItLands()
        {
            var pooled = Enumerable.Range(0, 3).Select(i => _stage.HirePool($"pooled{i}")).ToArray();
            _stage.OpenCreate();
            foreach (var character in pooled)
            {
                _stage.Click(_stage.Row(_stage.View.Create.Candidates, character));
                _stage.Panel.Refresh();
            }

            LayOut();
            var list = _stage.View.Create.Members;
            var rows = _stage.Shown(list);
            Assert.That(list.DropLine.gameObject.activeSelf, Is.False);

            _stage.BeginDrag(rows[0]);
            var point = new Vector2(Bounds(rows[1]).center.x, Bounds(rows[1]).yMin);
            Move(rows[0], point);

            Assert.That(list.DropLine.gameObject.activeSelf, Is.True);
            Assert.That(Bounds(list.DropLine).center.y, Is.EqualTo((Bounds(rows[1]).yMin + Bounds(rows[2]).yMax) / 2f).Within(1f), "between the second and the third");
            Move(rows[0], new Vector2(-400f, 0f));
            Assert.That(list.DropLine.gameObject.activeSelf, Is.False, "off the list");
            Move(rows[0], point);
            _stage.DropOn(rows[0], _stage.View.PoolTile);
            Assert.That(list.DropLine.gameObject.activeSelf, Is.False);
        }

        /// <summary>A pool character that isn't chosen lands nowhere in the list, so nothing says it would.</summary>
        [Test]
        public void DragOfOneNotChosen_ShowsNoDropLine()
        {
            var chosen = _stage.HirePool("chosen");
            var other = _stage.HirePool("other");
            _stage.OpenCreate();
            var create = _stage.View.Create;
            _stage.Click(_stage.Row(create.Candidates, chosen));
            _stage.Panel.Refresh();
            LayOut();
            var point = Bounds(_stage.Row(create.Members, chosen)).center;

            var row = _stage.Row(create.Candidates, other);
            _stage.BeginDrag(row);
            Move(row, point);
            Assert.That(create.Members.DropLine.gameObject.activeSelf, Is.False);
            _stage.DropOn(row, _stage.View.AddTile);

            // One chosen already may be dragged from there too.
            row = _stage.Row(create.Candidates, chosen);
            _stage.BeginDrag(row);
            Move(row, point);
            Assert.That(create.Members.DropLine.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void DropLine_AtTheEndOfALongList_IsWhole()
        {
            for (int i = 0; i < 12; i++)
            {
                _stage.HirePool($"pooled{i:00}");
            }

            _stage.OpenCreate();
            var create = _stage.View.Create;
            foreach (var candidate in _stage.Shown(create.Candidates))
            {
                _stage.Click(candidate);
            }

            _stage.Panel.Refresh();
            LayOut();
            var list = create.Members;
            list.Scroll.verticalNormalizedPosition = 0f;
            LayOut();
            var viewport = Bounds(list.Scroll.viewport);
            var rows = _stage.Shown(list);

            _stage.BeginDrag(rows[0]);
            Move(rows[0], new Vector2(viewport.center.x, viewport.yMin + 1f));

            Assert.That(list.DropLine.gameObject.activeSelf, Is.True, "precondition: over the list");
            Assert.That(Bounds(list.DropLine).yMin, Is.GreaterThanOrEqualTo(viewport.yMin - 0.01f));
            Assert.That(Bounds(list.DropLine).center.y, Is.LessThan(Bounds(rows[11]).center.y), "at the last place");
        }

        /// <summary>A row says the right click only while the inventory is there, also when it comes under the pointer.</summary>
        [Test]
        public void Row_InventoryHint_ComesWithTheInventory()
        {
            _stage.Panel.Ui.Training.Hidden.Add(WindowId.Inventory);
            var brief = _stage.HirePool("brief");
            _stage.Open();
            LayOut();
            var tooltip = _stage.Panel.Tooltip;
            _stage.Panel.Hover(_stage.PoolRow(brief));
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "nothing is cut and there is nothing to say");

            _stage.Panel.Ui.Training.Hidden.Clear();
            _stage.Panel.Refresh();

            Assert.That((tooltip.gameObject.activeSelf, tooltip.Description.text), Is.EqualTo((true, "Right click: inventory")));
        }

        [Test]
        public void CutName_ShownInFullByTheTooltip()
        {
            const string Long = "A hero with a name far too long for any row of it";
            var group = _stage.Panel.CreateGroup(1);
            _stage.Sim.Rename(group, "The long and winding name");
            var lone = _stage.HirePool(Long);
            var brief = _stage.HirePool("brief");
            _stage.Open();
            LayOut();
            var tooltip = _stage.Panel.Tooltip;

            _stage.Panel.Hover(_stage.PoolRow(brief));
            Assert.That((tooltip.Name.text, tooltip.Description.text), Is.EqualTo(("brief", "Right click: inventory")));
            Assert.That(Bounds(tooltip).xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.View).xMax), "beside the window, off the other rows");
            _stage.Panel.Leave(_stage.PoolRow(brief));

            _stage.Panel.Hover(_stage.Tiles[0]);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("The long and winding name"));
            Assert.That(tooltip.transform.GetSiblingIndex(), Is.EqualTo(tooltip.transform.parent.childCount - 1), "over the window");
            _stage.Sim.Rename(group, "Short");
            _stage.Panel.Refresh();
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "renamed under the pointer");
            _stage.Panel.Leave(_stage.Tiles[0]);

            _stage.Panel.Hover(_stage.PoolRow(lone));
            Assert.That(tooltip.Name.text, Is.EqualTo(Long));
            _stage.BeginDrag(_stage.PoolRow(lone));
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "dragged away");
            _stage.DropOn(_stage.PoolRow(lone), _stage.View.AddTile);

            _stage.Panel.Hover(_stage.PoolRow(lone));
            var row = _stage.PoolRow(lone);
            _stage.Panel.Leave(row);
            Assert.That(tooltip.gameObject.activeSelf, Is.False, "left");
            _stage.Panel.Hover(row);
            _stage.Sim.EntityManager.DestroyEntity(lone);
            _stage.Panel.Refresh();
            Assert.That(tooltip.Name.text, Is.EqualTo("brief"), "gone, and the next one came under the pointer");
        }

        [Test]
        public void GroupsWindow_MovedByItsTitle()
        {
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["window"]!["titleBand"]!;
            _stage.Sim.Rename(_stage.Panel.CreateGroup(1), "The long and winding name");
            _stage.Open();
            LayOut();
            var frame = _stage.View.GetComponent<WindowView>();
            var window = Bounds(frame);
            var band = Bounds(frame.TitleBand);
            Assert.That(window.yMax - band.yMax, Is.EqualTo((float)manifest["y"]!).Within(0.01f));
            Assert.That(band.height, Is.EqualTo((float)manifest["h"]!).Within(0.01f));
            Assert.That(Holds(window, band), Is.True);
            Assert.That(band.Overlaps(Bounds(frame.Content)), Is.False, "nothing but the title");
            Assert.That(frame.TitleBand.GetComponent<Graphic>(), Is.Not.Null, "the pointer finds it");
            Assert.That(frame.TitleBand.GetComponent<Graphic>().raycastTarget, Is.True);
            Assert.That(frame.CloseButton.transform.IsChildOf(frame.TitleBand), Is.False, "a drag of the button is none of the title");
            Assert.That(frame.CloseButton.transform.GetSiblingIndex(), Is.GreaterThan(frame.TitleBand.GetSiblingIndex()), "the button is over it");
            var view = _stage.View;
            var parts = new Component[] { frame, view.PoolTile, view.Pool, view.AddTile };
            var before = parts.Select(Bounds).ToArray();

            _stage.Panel.Ui.DragTitle(frame, new Vector2(40f, -60f));

            var moved = new Vector2(40f, -60f) / UiStage.Scale;
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(Vector2.Distance(Bounds(parts[i]).min, before[i].min + moved), Is.Zero.Within(0.01f), parts[i].name);
            }

            var tile = _stage.Tiles[0];
            _stage.Panel.Hover(tile);
            var tooltip = Bounds(_stage.Panel.Tooltip);
            Assert.That(tooltip.xMin, Is.EqualTo(Bounds(tile).xMin).Within(1f), "its tooltip is over it there");
            Assert.That(tooltip.yMin, Is.EqualTo(Bounds(tile).yMax + _stage.Panel.Ui.Config.TooltipGap).Within(1f));
        }

        /// <summary>Whatever takes the pointer in the window, only a drag of the title moves it.</summary>
        [Test]
        public void BodyDrag_DoesNotMoveTheWindow()
        {
            var group = _stage.Panel.CreateGroup(2);
            _stage.HirePool("one");
            _stage.Open();
            var view = _stage.View;
            Assert.That(view.Pool.isActiveAndEnabled, Is.True);
            AssertBodyDragMovesNothing();

            _stage.Click(view.AddTile.Control);
            _stage.Panel.Refresh();
            _stage.Click(view.Create.Candidates.Rows[0]);
            _stage.Panel.Refresh();
            Assert.That(_stage.Shown(view.Create.Members), Is.Not.Empty, "the create view with a chosen one");
            AssertBodyDragMovesNothing();

            _stage.Click(_stage.Tile(group));
            _stage.Panel.Refresh();
            Assert.That(view.Settings.isActiveAndEnabled, Is.True);
            AssertBodyDragMovesNothing();

            _stage.Click(view.Settings.SendButton);
            _stage.Panel.Refresh();
            Assert.That(view.Locations.isActiveAndEnabled, Is.True);
            AssertBodyDragMovesNothing();
        }

        /// <summary>Drags each shown thing that takes the pointer, except the title.</summary>
        private void AssertBodyDragMovesNothing()
        {
            var frame = _stage.View.GetComponent<WindowView>();
            var position = frame.Rect.anchoredPosition;
            foreach (var graphic in frame.GetComponentsInChildren<Graphic>().Where(graphic => graphic.raycastTarget && graphic.transform != frame.TitleBand))
            {
                var pointer = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
                var dragged = ExecuteEvents.GetEventHandler<IDragHandler>(graphic.gameObject);
                Assert.That(dragged != frame.TitleBand.gameObject, Is.True, graphic.name);
                if (dragged == null)
                {
                    continue;
                }

                ExecuteEvents.Execute(dragged, pointer, ExecuteEvents.beginDragHandler);
                pointer.position = new Vector2(40f, -60f);
                ExecuteEvents.Execute(dragged, pointer, ExecuteEvents.dragHandler);
                ExecuteEvents.Execute(dragged, pointer, ExecuteEvents.endDragHandler);
                Assert.That(frame.Rect.anchoredPosition, Is.EqualTo(position), graphic.name);
            }
        }

        /// <summary>The sizes the art manifest's groups window block says.</summary>
        [Test]
        public void Layout_AsTheManifestSays()
        {
            var manifest = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"));
            var layout = manifest["groupsWindow"]!;
            var frame = manifest["window"]!;
            _stage.Panel.CreateGroup(1);
            _stage.HirePool("one");
            _stage.HirePool("two");
            _stage.HirePool("three");
            _stage.Open();
            LayOut();
            var view = _stage.View;
            var window = Bounds(view);
            var content = Bounds(view.GetComponent<WindowView>().Content);
            Assert.That(window.size, Is.EqualTo(new Vector2((float)layout["w"]!, (float)layout["h"]!)));
            Assert.That(content.xMin - window.xMin, Is.EqualTo((float)frame["content"]!["inset"]!).Within(0.01f));
            Assert.That(window.yMax - content.yMax, Is.EqualTo((float)frame["content"]!["top"]!).Within(0.01f));

            var tile = Bounds(_stage.Tiles[0]);
            var pool = Bounds(view.PoolTile);
            Assert.That(pool.size, Is.EqualTo(new Vector2((float)layout["tiles"]!["w"]!, (float)layout["tiles"]!["h"]!)));
            Assert.That(tile.xMin - pool.xMax, Is.EqualTo((float)layout["tiles"]!["gap"]!).Within(0.01f));
            Assert.That(content.yMax - pool.yMax, Is.EqualTo((float)layout["tiles"]!["y"]!).Within(0.01f));
            Assert.That(content.yMax - Bounds(view.Body).yMax, Is.EqualTo((float)layout["body"]!["y"]!).Within(0.01f));
            var rows = _stage.Shown(view.Pool);
            Assert.That(Bounds(rows[0]).height, Is.EqualTo((float)layout["row"]!["h"]!).Within(0.01f));
            Assert.That(Bounds(rows[1]).xMin - Bounds(rows[0]).xMax, Is.EqualTo((float)layout["row"]!["gap"]!).Within(0.01f));
            Assert.That(Bounds(rows[0]).yMin - Bounds(rows[2]).yMax, Is.EqualTo((float)layout["row"]!["gap"]!).Within(0.01f));
            Assert.That(Bounds(rows[2]).xMin, Is.EqualTo(Bounds(rows[0]).xMin), "two columns");
        }

        [Test]
        public void Settings_RowsShowHealthAndDead()
        {
            var group = _stage.Panel.CreateGroup(3, "arena");
            _stage.OpenSettings(group);
            var rows = _stage.Shown(_stage.View.Settings.Members);
            var health = rows.Select(row => row.GetComponent<CharacterHealthView>()).ToArray();
            Assert.That(health, Has.Length.EqualTo(3));
            Assert.That(health.Select(view => view.Fill.fillAmount), Has.All.EqualTo(1f));
            Assert.That(health.Select(view => view.Dead.enabled), Has.All.False);

            _stage.Sim.EntityManager.SetHealth(rows[1].Drawn.Character, rows[1].Drawn.MaxHealth / 2);
            _stage.Sim.RequestDamage(rows[2].Drawn.Character, 100000);
            _stage.Sim.Tick();
            _stage.Panel.Refresh();

            Assert.That(health[0].Fill.fillAmount, Is.EqualTo(1f));
            Assert.That(health[1].Fill.fillAmount, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(health[2].Fill.fillAmount, Is.Zero);
            Assert.That(health.Select(view => view.Dead.enabled), Is.EqualTo(new[] { false, false, true }));
        }

        [Test]
        public void Settings_UnchangedWritesNothing_NoAllocation()
        {
            var group = _stage.Panel.CreateGroup(2, "arena");
            _stage.OpenSettings(group);
            var settings = _stage.View.Settings;
            var row = _stage.Shown(settings.Members)[1];
            var dead = row.GetComponent<CharacterHealthView>().Dead;
            var texts = new[] { settings.Place, settings.Modes.Name, row.Name, row.Class };
            foreach (var text in texts)
            {
                text.text = "mark";
            }

            settings.Name.Field.SetTextWithoutNotify("mark");
            dead.enabled = true;
            var hurt = _stage.Panel.Member(group, 0);
            RefreshFrames(hurt, 60);

            Assert.That(texts.Select(text => text.text), Has.All.EqualTo("mark"));
            Assert.That(settings.Name.Text, Is.EqualTo("mark"));
            Assert.That(dead.enabled, Is.True);
            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Locations_RowsReused_NoAllocation()
        {
            var away = _stage.Panel.CreateGroup(1, "arena");
            _stage.OpenSettings(_stage.Panel.CreateGroup(1));
            _stage.Click(_stage.View.Settings.SendButton);
            _stage.Panel.Refresh();
            var rows = _stage.View.Locations.Rows.ToArray();
            Assert.That(rows, Has.Length.EqualTo(_stage.Panel.Locations.All.Count));
            var hurt = _stage.Panel.Member(away, 0);
            RefreshFrames(hurt, 60);

            Assert.That(() => RefreshFrames(hurt, 40), Is.Not.AllocatingGCMemory());
            Assert.That(_stage.View.Locations.Rows, Is.EqualTo(rows));
        }

        [Test]
        public void SettingsAndLocations_FitAt1366x768()
        {
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = new Vector2(1366f, 768f);
            var group = _stage.Panel.CreateGroup(20);
            _stage.Sim.Rename(group, "The long and winding name");
            _stage.OpenSettings(group);
            LayOut();
            var settings = _stage.View.Settings;
            var parts = new Component[]
            {
                settings.BackButton, settings.Name, settings.Place, settings.Members, settings.Modes, settings.Modes.Name,
                settings.SendButton, settings.RecallButton, settings.RejoinButton, settings.DisbandButton,
            };
            AssertInside(Bounds(_stage.View.Body), parts);
            AssertApart(parts);
            AssertScrolls(settings.Members);
            var row = _stage.Shown(settings.Members)[0];
            var health = row.GetComponent<CharacterHealthView>();
            var inRow = new Component[] { row.Name, row.Class, health.Fill, health.Dead };
            AssertInside(Bounds(row), inRow);
            // The name reaches into the class's column, up to its text.
            AssertApart(new Component[] { row.Name, health.Fill, health.Dead });
            AssertApart(new Component[] { row.Class, health.Fill, health.Dead });
            Assert.That(Bounds(row.Name).xMax, Is.LessThan(ClassStart(row)));
            foreach (var button in new[] { settings.BackButton, settings.SendButton, settings.RecallButton, settings.RejoinButton, settings.DisbandButton })
            {
                AssertLabelFits(button);
            }

            Assert.That(settings.Place.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
            Assert.That(settings.Place.richText, Is.False);
            _stage.Click(settings.SendButton);
            _stage.Panel.Refresh();
            LayOut();
            var locations = _stage.View.Locations;
            parts = new Component[] { locations.BackButton, locations.Title, locations.Scroll };
            AssertInside(Bounds(_stage.View.Body), parts);
            AssertApart(parts);
            Assert.That(locations.Rows, Is.Not.Empty);
            foreach (var location in locations.Rows)
            {
                AssertInside(Bounds(locations.Scroll.viewport), location);
                AssertLabelFits(location.Control);
            }
        }

        [Test]
        public void Settings_AsTheManifestSays()
        {
            var layout = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["groupsWindow"]!;
            _stage.OpenSettings(_stage.Panel.CreateGroup(2));
            LayOut();
            var settings = _stage.View.Settings;
            float buttonHeight = (float)layout["settings"]!["buttonH"]!;
            var buttons = new[] { settings.SendButton, settings.RecallButton, settings.RejoinButton, settings.DisbandButton };
            Assert.That(buttons.Select(button => Bounds(button).height), Has.All.EqualTo(buttonHeight).Within(0.01f));
            Assert.That(buttons.Select(button => button.Label.text), Is.EqualTo(layout["settings"]!["buttons"]!.Select(name => (string)name!)));
            Assert.That(Bounds(settings.Modes.Defend).xMin - Bounds(settings.Modes.Focus).xMin, Is.EqualTo((float)layout["settings"]!["modePitch"]!).Within(0.01f));
            Assert.That(Bounds(settings.Name).height, Is.EqualTo(16f).Within(0.01f));
            var rows = _stage.Shown(settings.Members);
            Assert.That(Bounds(rows[0]).height, Is.EqualTo((float)layout["row"]!["h"]!).Within(0.01f));
            Assert.That(Bounds(rows[0]).yMin - Bounds(rows[1]).yMax, Is.EqualTo((float)layout["row"]!["gap"]!).Within(0.01f), "one under another");
            Assert.That(Bounds(rows[0].GetComponent<CharacterHealthView>().Fill.transform.parent).width, Is.EqualTo(60f).Within(0.01f));
        }

        [Test]
        public void DragInTheSettings_ShowsWhereItLands()
        {
            _stage.OpenSettings(_stage.Panel.CreateGroup(3));
            LayOut();
            var list = _stage.View.Settings.Members;
            var rows = _stage.Shown(list);

            _stage.BeginDrag(rows[0]);
            Move(rows[0], new Vector2(Bounds(rows[1]).center.x, Bounds(rows[1]).yMin));
            Assert.That(list.DropLine.gameObject.activeSelf, Is.True);
            Assert.That(_stage.View.Create.Members.DropLine.gameObject.activeSelf, Is.False);

            _stage.DropOn(rows[0], _stage.View.PoolTile);
            Assert.That(list.DropLine.gameObject.activeSelf, Is.False);
        }

        private void AssertLabelFits(TextButton button)
        {
            button.Label.ForceMeshUpdate();
            Assert.That(button.Label.preferredWidth, Is.LessThan(Bounds(button).width), button.Label.text);
        }

        /// <summary>Nothing lies over anything else.</summary>
        private void AssertApart(Component[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                for (int k = 0; k < i; k++)
                {
                    Assert.That(Bounds(parts[i]).Overlaps(Bounds(parts[k])), Is.False, $"{parts[i].name} and {parts[k].name}");
                }
            }
        }

        /// <summary>Measured by the texts' preferred widths against the columns the shipped prefab gives them.</summary>
        private void AssertClassesWhole(CharacterListView list)
        {
            var assets = _stage.Panel.Assets;
            var names = assets.MaleNames.Concat(assets.FemaleNames).ToArray();
            Assert.That(assets.ClassIds, Is.Not.Empty);
            Assert.That(names, Is.Not.Empty);
            var row = _stage.Shown(list)[0];
            bool hasCrown = row.GetComponent<LeaderName>() != null;
            foreach (string className in assets.ClassIds.Select(assets.ClassName))
            {
                row.Show(Described(row, "hero", className, 50, hasCrown), isChosen: false);
                LayOut();
                Assert.That(row.Class.text, Is.EqualTo($"Level 50, {className}"));
                Assert.That(row.Class.preferredWidth, Is.LessThanOrEqualTo(row.Class.rectTransform.rect.width), $"{list.name}: {row.Class.text}");
                Assert.That(row.Class.isTextTruncated, Is.False, $"{list.name}: {row.Class.text}");
                Assert.That(Bounds(row.Name).xMax, Is.LessThan(ClassStart(row)), $"{list.name}: the name clear of {row.Class.text}");
                foreach (string name in names)
                {
                    row.Name.SetText(name);
                    row.Name.ForceMeshUpdate();
                    Assert.That(row.Name.preferredWidth, Is.LessThanOrEqualTo(row.Name.rectTransform.rect.width), $"{list.name}: {name} beside {row.Class.text}");
                }
            }
        }

        /// <summary>Where the row's level and class begin: right aligned in their column, cut at its width.</summary>
        private float ClassStart(CharacterRowView row)
        {
            return Bounds(row.Class).xMax - Mathf.Min(row.Class.preferredWidth, row.Class.rectTransform.rect.width);
        }

        /// <summary>The right end of the row's name once it shows this class at level 50.</summary>
        private float NameEnd(CharacterRowView row, string className)
        {
            row.Show(Described(row, "hero", className, 50, isLeader: false), isChosen: false);
            LayOut();
            float end = Bounds(row.Name).xMax;
            Assert.That(end, Is.LessThan(ClassStart(row)), className);
            Assert.That(ClassStart(row) - end, Is.LessThan(6f), $"{className}: no more than the gap between them");
            return end;
        }

        /// <summary>The row's character described otherwise.</summary>
        private RosterCharacter Described(CharacterRowView row, string name, string className, int level, bool isLeader)
        {
            return new RosterCharacter(row.Drawn.Character, row.Drawn.Id, name, default, className, level, 0, 1, 1, 1, isHealthFull: true, 1, 1, isDead: false, isLeader, isByHand: false, isAttacked: false, 0, 0);
        }

        private void AssertTooLongClass(CharacterListView list)
        {
            const string longest = "Stormcaller of the Northern Wastes";
            var row = _stage.Shown(list)[0];
            LayOut();
            float width = row.Class.rectTransform.rect.width;
            row.Class.SetText("Level 99, …");
            row.Class.ForceMeshUpdate();
            Assert.That(row.Class.preferredWidth, Is.LessThanOrEqualTo(width), $"{list.name}: the level is seen");

            row.Show(Described(row, "hero", longest, 99, isLeader: false), isChosen: false);
            LayOut();
            Assert.That(row.Class.text, Is.EqualTo($"Level 99, {longest}"), list.name);
            Assert.That(row.Class.preferredWidth, Is.GreaterThan(width), $"precondition: {list.name} cuts the class");
            Assert.That(ClassStart(row) - Bounds(row.Name).xMax, Is.GreaterThan(0f).And.LessThan(6f), $"{list.name}: the name ends at the column, not at the whole text");
            _stage.Panel.Hover(row);
            Assert.That(default(DrawnText).Of(_stage.Panel.Tooltip.Description), Is.EqualTo($"Level 99, {longest}\nRight click: inventory"), list.name);
            _stage.Panel.Leave(row);
        }

        private void AssertOrder()
        {
            var order = _stage.View.TilesScroll.content.Cast<Transform>().Where(tile => tile.gameObject.activeSelf);
            Assert.That(order, Is.EqualTo(_stage.Tiles.Select(tile => tile.transform)));
            LayOut();
            foreach (var tile in _stage.Tiles)
            {
                Assert.That(Bounds(_stage.View.PoolTile).xMax, Is.LessThan(Bounds(tile).xMin));
                Assert.That(Bounds(_stage.View.AddTile).xMin, Is.GreaterThan(Bounds(tile).xMax));
            }
        }

        private void AssertTips(TargetModeView modes)
        {
            foreach (var (button, name) in new[] { (modes.Focus, "Focus"), (modes.Defend, "Defend"), (modes.Spread, "Spread") })
            {
                _stage.Panel.Hover(button);
                Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.True, name);
                Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(name));
                Assert.That(_stage.Panel.Tooltip.Description.text, Is.Not.Empty, name);
                _stage.Panel.Leave(button);
                Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False, name);
            }
        }

        private Rect Shrink(Rect rect, float by)
        {
            return Rect.MinMaxRect(rect.xMin + by, rect.yMin + by, rect.xMax - by, rect.yMax - by);
        }

        /// <summary>A rect in a text's own space, as <see cref="Bounds"/> gives one.</summary>
        private Rect In(TMP_Text text, float left, float bottom, float right, float top)
        {
            var min = text.transform.TransformPoint(new Vector3(left, bottom));
            var max = text.transform.TransformPoint(new Vector3(right, top));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void AssertScrolls(CharacterListView list)
        {
            Assert.That(list.Scroll.content.rect.height, Is.GreaterThan(list.Scroll.viewport.rect.height), list.name);
            Assert.That(list.Scroll.verticalScrollbar.gameObject.activeInHierarchy, Is.True, list.name);
            var view = Bounds(list.Scroll.viewport);
            foreach (var row in _stage.Shown(list))
            {
                Assert.That(Bounds(row).xMin, Is.GreaterThanOrEqualTo(view.xMin - 0.01f), list.name);
                Assert.That(Bounds(row).xMax, Is.LessThanOrEqualTo(view.xMax + 0.01f), list.name);
            }
        }

        private void AssertTextsInside(Component box, params TMP_Text[] texts)
        {
            AssertInside(Bounds(box), texts);
        }

        private void AssertInside(Rect box, params Component[] parts)
        {
            foreach (var part in parts)
            {
                Assert.That(Holds(box, Bounds(part)), Is.True, part.name);
            }
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }

        private void Wheel(Component target, float turn)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null) { scrollDelta = new Vector2(0f, turn) }, ExecuteEvents.scrollHandler);
        }

        private void Move(CharacterRowView row, Vector2 point)
        {
            ExecuteEvents.Execute(row.gameObject, new PointerEventData(null) { button = PointerEventData.InputButton.Left, position = point }, ExecuteEvents.dragHandler);
        }

        /// <summary>Frames in which one member's health changes.</summary>
        private void RefreshFrames(Entity member, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _stage.Sim.EntityManager.SetHealth(member, 1 + i % 10);
                _stage.Panel.Refresh();
            }
        }

        private void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in _stage.View.GetComponentsInChildren<ScrollRect>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }

            Canvas.ForceUpdateCanvases();
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
