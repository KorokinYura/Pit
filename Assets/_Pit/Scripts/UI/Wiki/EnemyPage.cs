using System;
using System.Text;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.UI.Common;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Pit.UI.Wiki
{
    /// <summary>
    /// An open enemy's entry, its head on the prefab and the rest in the window's column: the picture, name, kind, kills and
    /// numbers, then its behavior, who helps it, where it lives, its drops and its rare lists. A part with nothing to say is left
    /// out with its header.
    /// </summary>
    public sealed class EnemyPage : WikiPage
    {
        private const string AttacksFirst = "Aggressive: attacks anyone who comes near.";
        private const string AttacksBack = "Passive: never attacks first.";
        private const string FightsAlone = " Fights alone.";

        [Tooltip("In the picture's frame, which cuts it: Look.Idle's first frame at 1x.")]
        public Image Picture = null!;
        [Tooltip("How far under the frame's top its lowest row stands (manifest wiki.enemyHead.picture.floor).")]
        public float Floor;
        [Tooltip("The lines the picture takes (manifest wiki.enemyHead.lines); more numbers than that make the head longer.")]
        public int HeadLines;
        [Tooltip("The line the numbers start on.")]
        public int FirstStatLine;
        public TMP_Text Name = null!;
        public TMP_Text Kind = null!;
        public TMP_Text Killed = null!;
        [Tooltip("One under the other, as many as an enemy may have.")]
        public TMP_Text[] StatLabels = Array.Empty<TMP_Text>();
        [Tooltip("Each label's value, right aligned.")]
        public TMP_Text[] StatValues = Array.Empty<TMP_Text>();
        [Tooltip("Wrapped on the column's lines; no markup.")]
        public TMP_Text Behavior = null!;

        private readonly StringBuilder _text = new StringBuilder();
        private readonly ChanceText _chances = new ChanceText();
        private UiConfig _config = null!;
        private ContentAssetIndex _assets = null!;
        private WikiFacts _facts = null!;
        private WikiKnowledge _knowledge = null!;
        private EnemyNumbersReader _numbers = null!;
        private ContentId _enemy;
        // As drawn; -1 for not yet.
        private int _kills = -1;

        /// <summary>Once, when the view is made.</summary>
        public void Attach(UiConfig config, ContentAssetIndex assets, WikiFacts facts, WikiKnowledge knowledge, EnemyNumbersReader numbers)
        {
            _config = config;
            _assets = assets;
            _facts = facts;
            _knowledge = knowledge;
            _numbers = numbers;
            Name.color = config.TitleColor;
            Kind.color = config.ItemKindColor;
            Killed.color = config.SuccessColor;
            Behavior.color = config.TextColor;
            foreach (var label in StatLabels)
            {
                label.color = config.TextColor;
            }

            foreach (var value in StatValues)
            {
                value.color = config.DigitColor;
            }
        }

        public override void Show(ContentId enemy)
        {
            _enemy = enemy;
            var numbers = _numbers.Of(enemy);
            Name.SetText(_assets.EnemyName(enemy));
            DrawLook(enemy);
            Column.Begin(Math.Max(HeadLines, FirstStatLine + DrawStats(numbers)));
            AddBehavior(enemy, numbers.AttacksFirst);
            AddPlaces(enemy);
            AddDrops(enemy);
            AddRareLists(enemy);
            Column.End();
        }

        /// <summary>The kills' line.</summary>
        public override void Refresh()
        {
            int kills = _knowledge.KillsOf(_enemy);
            if (kills == _kills)
            {
                return;
            }

            _kills = kills;
            Killed.SetText(default(NumberText).AppendGrouped(_text.Clear().Append("Killed: "), kills));
        }

        private void DrawLook(ContentId enemy)
        {
            Picture.enabled = false;
            if (!_assets.TryGetEnemy(enemy, out var asset))
            {
                Kind.SetText("");
                return;
            }

            Kind.SetText(asset.Kind == CreatureKind.Beast ? "Beast" : "Humanoid");
            var idle = asset.Look.Idle;
            if (!idle.IsComplete)
            {
                return;
            }

            var sprite = idle.Frames[0];
            var size = sprite.rect.size;
            var frame = ((RectTransform)Picture.transform.parent).rect;
            Picture.enabled = true;
            Picture.sprite = sprite;
            Picture.color = asset.Look.Tint;
            Picture.rectTransform.sizeDelta = size;
            // On whole units, a pixel to each.
            Picture.rectTransform.anchoredPosition = new Vector2(Mathf.Floor((frame.width - size.x) / 2f), size.y - Floor);
        }

        /// <summary>The numbers it has, one under the other; returns how many.</summary>
        private int DrawStats(in EnemyNumbers numbers)
        {
            int count = 0;
            // Not the stats window's "Max health": what an enemy has is its health.
            DrawStat(ref count, "Health", numbers.Health);
            if (numbers.Attack > 0)
            {
                DrawStat(ref count, _config.NameOf(StatType.Attack), numbers.Attack);
            }

            if (numbers.MagicAttack > 0)
            {
                DrawStat(ref count, _config.NameOf(StatType.MagicAttack), numbers.MagicAttack);
            }

            DrawStat(ref count, _config.NameOf(StatType.Defense), numbers.Defense);
            DrawStat(ref count, _config.NameOf(StatType.MagicDefense), numbers.MagicDefense);
            DrawStat(ref count, "Experience", numbers.Experience);
            if (numbers.GoldMax > 0)
            {
                DrawStat(ref count, "Gold", numbers.GoldMin, numbers.GoldMax);
            }

            for (int i = count; i < StatLabels.Length; i++)
            {
                StatLabels[i].gameObject.SetActive(false);
                StatValues[i].gameObject.SetActive(false);
            }

            return count;
        }

        private void DrawStat(ref int place, string label, int value)
        {
            DrawStat(ref place, label, value, value);
        }

        private void DrawStat(ref int place, string label, int min, int max)
        {
            StatLabels[place].gameObject.SetActive(true);
            StatLabels[place].SetText(label);
            StatValues[place].gameObject.SetActive(true);
            StatValues[place].SetText(AppendRange(_text.Clear(), min, max));
            place++;
        }

        private StringBuilder AppendRange(StringBuilder text, int min, int max)
        {
            default(NumberText).AppendGrouped(text, min);
            return min == max ? text : default(NumberText).AppendGrouped(text.Append('-'), max);
        }

        private void AddBehavior(ContentId enemy, bool attacksFirst)
        {
            var clan = _facts.ClanOf(enemy);
            bool isHelped = false;
            for (int i = 0; i < clan.Count; i++)
            {
                isHelped |= _knowledge.IsListed(clan[i]);
            }

            Column.AddHeader("Behavior");
            Behavior.SetText((attacksFirst ? AttacksFirst : AttacksBack) + (isHelped ? "" : FightsAlone));
            Column.AddText(Behavior);
            if (!isHelped)
            {
                return;
            }

            Column.AddHeader("Helped by");
            for (int i = 0; i < clan.Count; i++)
            {
                if (!_knowledge.IsListed(clan[i]))
                {
                    continue;
                }

                var line = Column.AddLine();
                if (clan[i] == enemy)
                {
                    // Its own page: a link would lead nowhere.
                    line.ShowPlain(_assets.EnemyName(enemy));
                }
                else if (_knowledge.IsMet(clan[i]))
                {
                    line.ShowLink(_assets.EnemyName(clan[i]), clan[i], WikiTab.Enemies);
                }
                else
                {
                    line.ShowClosed("");
                }
            }
        }

        private void AddPlaces(ContentId enemy)
        {
            var places = _facts.PlacesOf(enemy);
            bool hasHeader = false;
            for (int i = 0; i < places.Count; i++)
            {
                if (!_knowledge.IsPlaceListed(places[i]))
                {
                    continue;
                }

                if (!hasHeader)
                {
                    hasHeader = true;
                    Column.AddHeader("Found in");
                }

                var line = Column.AddLine();
                if (_knowledge.IsPlaceOpen(places[i]))
                {
                    line.ShowPlain(_assets.LocationName(places[i]));
                }
                else
                {
                    line.ShowClosed("");
                }
            }
        }

        /// <summary>The open ones in the table's order, then the closed ones: a table goes from likely to rare, so a closed drop's place would tell its chance.</summary>
        private void AddDrops(ContentId enemy)
        {
            var drops = _facts.DropsOf(enemy);
            if (drops.Count == 0)
            {
                return;
            }

            Column.AddHeader("Drops", "Chance per kill");
            int closed = 0;
            for (int i = 0; i < drops.Count; i++)
            {
                var drop = drops[i];
                if (_knowledge.IsDropOpen(enemy, drop.ItemId))
                {
                    Column.AddDrop().Show(drop.ItemId, _assets.ItemName(drop.ItemId), ValueOf(drop));
                }
                else
                {
                    closed++;
                }
            }

            for (int i = 0; i < closed; i++)
            {
                Column.AddDrop().ShowClosed();
            }
        }

        /// <summary>"30%"; "x1-2  30%" for a count that can be more than one.</summary>
        private string ValueOf(in DropFact drop)
        {
            string chance = _chances.Of(drop.Chance);
            return drop.Max > 1 ? AppendRange(_text.Clear().Append('x'), drop.Min, drop.Max).Append("  ").Append(chance).ToString() : chance;
        }

        private void AddRareLists(ContentId enemy)
        {
            var lists = _facts.RareListsOf(enemy);
            for (int i = 0; i < lists.Count; i++)
            {
                var items = lists[i].Items;
                bool isAnyOpen = false;
                for (int j = 0; j < items.Count; j++)
                {
                    isAnyOpen |= _knowledge.IsDropOpen(enemy, items[j]);
                }

                Column.AddHeader("One of these, rarely", isAnyOpen ? _chances.Of(lists[i].Chance) : WikiEntry.ClosedValue);
                for (int j = 0; j < items.Count; j++)
                {
                    var slot = Column.AddSlot();
                    if (_knowledge.IsDropOpen(enemy, items[j]))
                    {
                        slot.Show(items[j]);
                    }
                    else
                    {
                        slot.ShowClosed();
                    }
                }
            }
        }
    }
}
