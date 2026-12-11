using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Entities;
using UnityEngine.UIElements;

namespace Pit.DevTools
{
    /// <summary>One character's foldout in the debug panel. Elements only; <see cref="DebugPanel"/> wires the buttons.</summary>
    public sealed class CharacterView : IEntityRow
    {
        public const string Class = "pit-debug-character";
        public const string ModeName = "mode";
        public const string SelectName = "select";
        public const string UnloadName = "unload";
        public const string DraftName = "draft";
        public const string SearchRadiusName = "search-radius";
        public const string BodyName = "body";
        public const string HairName = "hair";
        public const string BeardName = "beard";
        public const string SkinName = "skin";
        /// <summary>The beard picker's choice for no beard: the key content may not give an option.</summary>
        public const string NoBeard = AppearanceOptions.ReservedKey;

        private readonly Label _progress = new Label();
        private readonly Label _health = new Label();
        private readonly Label _inventory = new Label();
        private bool _isLookUnsent;
        private bool _isLookSent;
        private uint _lookSentTick;

        /// <summary>The search distance slider covers <paramref name="minSearchRadius"/>…<paramref name="maxSearchRadius"/>.</summary>
        public CharacterView(Entity entity, float minSearchRadius, float maxSearchRadius)
        {
            Entity = entity;
            // The range is set once here: changing it later clamps the value and would send it as a change.
            // The label is given here too, so its element exists before the panel turns focus off in the whole subtree.
            SearchRadius = new Slider("Search", minSearchRadius, maxSearchRadius) { name = SearchRadiusName };
            Root.AddToClassList(Class);
            Root.Add(_progress);
            Root.Add(_health);
            var buttons = new VisualElement();
            buttons.AddToClassList(PanelLayout.RowClass);
            buttons.Add(Mode);
            buttons.Add(Select);
            buttons.Add(Unload);
            Root.Add(buttons);
            Root.Add(SearchRadius);
            Root.Add(Body);
            Root.Add(Hair);
            Root.Add(Beard);
            Root.Add(Skin);
            Root.Add(Draft);
            Root.Add(_inventory);
        }

        public Entity Entity { get; }

        public Foldout Root { get; } = new Foldout { value = false };

        public Button Mode { get; } = new Button { name = ModeName };

        public Button Select { get; } = new Button { name = SelectName };

        public Button Unload { get; } = new Button { text = "Unload", name = UnloadName };

        public Toggle Draft { get; } = new Toggle("For new group") { name = DraftName };

        /// <summary>
        /// The autobattle search distance; <see cref="DebugPanel"/> hands each change to <see cref="SearchRadiusEdits"/>
        /// (until Plan 05 Task 14b: the stats window has it).
        /// </summary>
        public Slider SearchRadius { get; }

        /// <summary>The body picker: the body types by name.</summary>
        public DropdownField Body { get; } = new DropdownField("Body") { name = BodyName, choices = new List<string>(Enum.GetNames(typeof(BodyType))) };

        /// <summary>The look pickers; <see cref="DebugPanel"/> sets their choices and sends each pick (until Plan 05's character editor).</summary>
        public DropdownField Hair { get; } = new DropdownField("Hair") { name = HairName };

        /// <summary><see cref="NoBeard"/> and the beards.</summary>
        public DropdownField Beard { get; } = new DropdownField("Beard") { name = BeardName };

        public DropdownField Skin { get; } = new DropdownField("Skin") { name = SkinName };

        /// <summary>
        /// The look as of the last refresh or the last pick sent since; a pick sends it with the picked part changed, so a
        /// second pick keeps the first one. Until the world shows a sent look, a refresh leaves the pickers and this look
        /// alone (as <see cref="SearchRadiusEdits"/> does the slider); after that a refresh shows the world's look again
        /// (a rejected pick reverts there).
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

        /// <summary>The mode as of the last refresh; the mode button switches to the other one.</summary>
        public ControlMode CurrentMode { get; private set; }

        /// <param name="showsSearchRadius">False while the slider holds a value the world does not show yet.</param>
        /// <param name="showsLook">False while the pickers hold a look the world does not show yet.</param>
        public void Show(CharacterRow row, bool isSelectable, bool isSelected, bool isDrafted, bool showsSearchRadius, bool showsLook)
        {
            CurrentMode = row.Mode;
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
            Mode.text = row.Mode == ControlMode.Auto ? "Autobattle → manual" : "Manual → autobattle";
            Select.text = isSelected ? "Selected" : "Select";
            Select.SetEnabled(isSelectable && !isSelected);
            SearchRadius.label = "Search " + row.SearchRadius.ToString("0.#", CultureInfo.InvariantCulture);
            if (showsSearchRadius)
            {
                SearchRadius.SetValueWithoutNotify(row.SearchRadius);
            }

            Draft.style.display = row.IsInPool ? DisplayStyle.Flex : DisplayStyle.None;
            Draft.SetValueWithoutNotify(isDrafted);
            _inventory.text = row.Inventory.Count > 0 ? string.Join("\n", row.Inventory) : "Inventory empty";
        }
    }
}
