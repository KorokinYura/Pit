using Pit.Presentation.Input;
using Pit.Presentation.Settings;
using Pit.UI.Common;
using UnityEngine;
using VContainer.Unity;

namespace Pit.UI.Menu
{
    /// <summary>Drives the main menu once per frame: the window's mode and the scale, where the frames stand, Esc, then what is drawn.</summary>
    public sealed class MenuLoop : IStartable, ILateTickable
    {
        private readonly MenuController _menu;
        private readonly ScreenMode _screen;
        private readonly UiScale _scale;
        private readonly MenuPlaces _places;
        private readonly Controls _controls;

        public MenuLoop(MenuController menu, ScreenMode screen, UiScale scale, MenuPlaces places, Controls controls)
        {
            _menu = menu;
            _screen = screen;
            _scale = scale;
            _places = places;
            _controls = controls;
        }

        public void Start()
        {
            _menu.Open();
        }

        public void LateTick()
        {
            _screen.Sync();
            _scale.Sync(Screen.height);
            _places.Sync();
            if (_controls.Actions != null && _controls.Actions.Ui.CloseWindow.WasPerformedThisFrame())
            {
                _menu.TryGoBack();
            }

            _menu.Refresh(Time.unscaledTime);
        }
    }
}
