using System.Globalization;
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

        private readonly Label _progress = new Label();
        private readonly Label _health = new Label();
        private readonly Label _inventory = new Label();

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
        /// (until Plan 05's character window).
        /// </summary>
        public Slider SearchRadius { get; }

        /// <summary>The mode as of the last refresh; the mode button switches to the other one.</summary>
        public ControlMode CurrentMode { get; private set; }

        /// <param name="showsSearchRadius">False while the slider holds a value the world does not show yet.</param>
        public void Show(CharacterRow row, bool isSelectable, bool isSelected, bool isDrafted, bool showsSearchRadius)
        {
            CurrentMode = row.Mode;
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
