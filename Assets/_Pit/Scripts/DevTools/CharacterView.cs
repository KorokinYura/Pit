using System;
using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>
    /// One character's foldout in the debug panel: its read-only texts, the look pickers and the test tool that puts items
    /// into its inventory. Elements only; <see cref="DebugPanel"/> wires them. The character's commands (its control mode,
    /// selecting it, unloading, its search distance) are the game UI's.
    /// </summary>
    public sealed class CharacterView : IEntityRow
    {
        public const string Class = "pit-debug-character";
        public const string BodyName = "body";
        public const string HairName = "hair";
        public const string BeardName = "beard";
        public const string SkinName = "skin";
        public const string ItemName = "item";
        public const string CountName = "count";
        public const string AddItemName = "add-item";
        /// <summary>The beard picker's choice for no beard: the key content may not give an option.</summary>
        public const string NoBeard = AppearanceOptions.ReservedKey;

        private readonly Label _progress = new Label();
        private readonly Label _health = new Label();
        private readonly Label _inventory = new Label();
        private bool _isLookUnsent;
        private bool _isLookSent;
        private uint _lookSentTick;

        public CharacterView(Entity entity)
        {
            Entity = entity;
            Root.AddToClassList(Class);
            Root.Add(_progress);
            Root.Add(_health);
            Root.Add(Body);
            Root.Add(Hair);
            Root.Add(Beard);
            Root.Add(Skin);
            var give = new VisualElement();
            give.AddToClassList(PanelLayout.RowClass);
            Count.AddToClassList(PanelLayout.NumberClass);
            give.Add(Item);
            give.Add(Count);
            give.Add(AddItem);
            Root.Add(give);
            Root.Add(_inventory);
        }

        public Entity Entity { get; }

        public Foldout Root { get; } = new Foldout { value = false };

        /// <summary>The body picker: the body types by name.</summary>
        public DropdownField Body { get; } = new DropdownField("Body") { name = BodyName, choices = new List<string>(Enum.GetNames(typeof(BodyType))) };

        /// <summary>The look pickers; <see cref="DebugPanel"/> sets their choices and sends each pick (until Plan 05's character editor).</summary>
        public DropdownField Hair { get; } = new DropdownField("Hair") { name = HairName };

        /// <summary><see cref="NoBeard"/> and the beards.</summary>
        public DropdownField Beard { get; } = new DropdownField("Beard") { name = BeardName };

        public DropdownField Skin { get; } = new DropdownField("Skin") { name = SkinName };

        /// <summary>The item to give: the content's items as <see cref="ItemList.Labels"/>; a pick maps by its index.</summary>
        public DropdownField Item { get; } = new DropdownField { name = ItemName };

        /// <summary>How many to give; clamped when Add item is pressed.</summary>
        public IntegerField Count { get; } = new IntegerField { name = CountName, value = 1 };

        public Button AddItem { get; } = new Button { text = "Add item", name = AddItemName };

        /// <summary>
        /// The look as of the last refresh or the last pick sent since; a pick sends it with the picked part changed, so a
        /// second pick keeps the first one. Until the world shows a sent look, a refresh leaves the pickers and this look
        /// alone; after that a refresh shows the world's look again (a rejected pick reverts there).
        /// </summary>
        public Appearance CurrentAppearance { get; private set; }

        /// <summary>A pick: the look the next pick starts from, to be sent (<see cref="TakeUnsentLook"/>).</summary>
        public void WantLook(Appearance look)
        {
            CurrentAppearance = look;
            _isLookUnsent = true;
        }

        /// <summary>
        /// The picked look, once per tick at most: the simulation rejects a second look for one character in a tick, so a
        /// pick after a send in the same tick waits for the next one.
        /// </summary>
        public bool TakeUnsentLook(uint tick, out Appearance look)
        {
            look = CurrentAppearance;
            if (!_isLookUnsent || (_isLookSent && _lookSentTick == tick))
            {
                return false;
            }

            _isLookUnsent = false;
            _isLookSent = true;
            _lookSentTick = tick;
            return true;
        }

        /// <summary>
        /// Whether a picked look is unsent, or sent but not shown by the world read at <paramref name="tick"/> yet (a request
        /// applies in the next tick).
        /// </summary>
        public bool IsLookHeld(uint tick)
        {
            return _isLookUnsent || (_isLookSent && tick <= _lookSentTick);
        }

        /// <param name="showsLook">False while the pickers hold a look the world does not show yet.</param>
        public void Show(CharacterRow row, bool showsLook)
        {
            if (showsLook)
            {
                CurrentAppearance = row.Appearance;
                Body.SetValueWithoutNotify(row.Appearance.Body.ToString());
                Hair.SetValueWithoutNotify(row.HairKey);
                Beard.SetValueWithoutNotify(row.BeardKey);
                Skin.SetValueWithoutNotify(row.SkinKey);
            }

            Root.text = $"{row.Name} · {row.ClassKey} · Lv {row.Level} · {row.Place}{(row.IsDead ? " · dead" : string.Empty)}";
            _progress.text = $"XP {row.Xp} / {row.XpToNext}";
            _health.text = row.IsDead ? "HP: dead" : row.MaxHealth > 0 ? $"HP {row.Health} / {row.MaxHealth}" : "HP: not in a location";
            _inventory.text = row.Inventory.Count > 0 ? string.Join("\n", row.Inventory) : "Inventory empty";
        }
    }
}
