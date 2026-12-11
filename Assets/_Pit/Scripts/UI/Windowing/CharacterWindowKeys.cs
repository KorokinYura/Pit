using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Unity.Entities;
using UnityEngine.InputSystem;

namespace Pit.UI.Windowing
{
    /// <summary>The keys of the selected character's windows.</summary>
    public sealed class CharacterWindowKeys
    {
        private readonly Controls _controls;
        private readonly Selection _selection;
        private readonly WindowStack _windows;

        public CharacterWindowKeys(Controls controls, Selection selection, WindowStack windows)
        {
            _controls = controls;
            _selection = selection;
            _windows = windows;
        }

        /// <summary>Every frame.</summary>
        public void Read()
        {
            if (_controls.Actions != null)
            {
                var keys = _controls.Actions.Ui;
                Read(keys.OpenInventory, WindowId.Inventory);
                Read(keys.OpenSkills, WindowId.Skills);
                Read(keys.OpenStats, WindowId.Stats);
            }
        }

        private void Read(InputAction key, WindowId id)
        {
            if (_controls.IsPressed(key) && _selection.Selected != Entity.Null && _windows.CanOpen(id))
            {
                _windows.Toggle(id, _selection.Selected);
            }
        }
    }
}
