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

        private readonly Label _progress = new Label();
        private readonly Label _health = new Label();
        private readonly Label _inventory = new Label();

        public CharacterView(Entity entity)
        {
            Entity = entity;
            Root.AddToClassList(Class);
            Root.Add(_progress);
            Root.Add(_health);
            var buttons = new VisualElement();
            buttons.AddToClassList(PanelLayout.RowClass);
            buttons.Add(Mode);
            buttons.Add(Select);
            buttons.Add(Unload);
            Root.Add(buttons);
            Root.Add(Draft);
            Root.Add(_inventory);
        }

        public Entity Entity { get; }

        public Foldout Root { get; } = new Foldout { value = false };

        public Button Mode { get; } = new Button { name = ModeName };

        public Button Select { get; } = new Button { name = SelectName };

        public Button Unload { get; } = new Button { text = "Unload", name = UnloadName };

        public Toggle Draft { get; } = new Toggle("For new group") { name = DraftName };

        /// <summary>The mode as of the last refresh; the mode button switches to the other one.</summary>
        public ControlMode CurrentMode { get; private set; }

        public void Show(CharacterRow row, bool isSelectable, bool isSelected, bool isDrafted)
        {
            CurrentMode = row.Mode;
            Root.text = $"{row.Name} · {row.ClassKey} · Lv {row.Level} · {row.Place}{(row.IsFallen ? " · fallen" : string.Empty)}";
            _progress.text = $"XP {row.Xp} / {row.XpToNext}";
            _health.text = row.MaxHealth > 0 ? $"HP {row.Health} / {row.MaxHealth}" : "HP: not in a location";
            Mode.text = row.Mode == ControlMode.Auto ? "Autobattle → manual" : "Manual → autobattle";
            Select.text = isSelected ? "Selected" : "Select";
            Select.SetEnabled(isSelectable && !isSelected);
            Draft.style.display = row.IsInPool ? DisplayStyle.Flex : DisplayStyle.None;
            Draft.SetValueWithoutNotify(isDrafted);
            _inventory.text = row.Inventory.Count > 0 ? string.Join("\n", row.Inventory) : "Inventory empty";
        }
    }
}
