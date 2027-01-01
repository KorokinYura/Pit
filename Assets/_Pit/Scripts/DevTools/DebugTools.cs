using System;
using Pit.Presentation.Input;
using Pit.UI.GroupPanel;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using UnityEngine;
using VContainer.Unity;

namespace Pit.DevTools
{
    /// <summary>
    /// The dev tools in the game: at the start they add the Debug window to the game's windows and show its wrench in the
    /// group panel, offer the wiki's "Show all", and in a build the version in the corner; every frame, before its ticks, they open or close the window
    /// on its key, advance Quick start and keep the rejected commands, whether the window is open or not. UiLoop refreshes
    /// the window itself, as any other.
    /// </summary>
    public sealed class DebugTools : IStartable, ITickable, IDisposable
    {
        private readonly WindowStack _windows;
        private readonly GroupPanelController _panel;
        private readonly Controls _controls;
        private readonly DebugWindowFactory _factory;
        private readonly DevToolsConfig _config;
        private readonly QuickStart _quickStart;
        private readonly RejectionLog _rejections;
        private readonly VersionLabel _version;
        private readonly WikiKnowledge _wiki;

        public DebugTools(WindowStack windows, GroupPanelController panel, Controls controls, DebugWindowFactory factory, DevToolsConfig config, QuickStart quickStart, RejectionLog rejections, VersionLabel version, WikiKnowledge wiki)
        {
            _windows = windows;
            _panel = panel;
            _controls = controls;
            _factory = factory;
            _config = config;
            _quickStart = quickStart;
            _rejections = rejections;
            _version = version;
            _wiki = wiki;
        }

        public void Start()
        {
            _windows.Add(_factory, _config.DebugWindowPrefab);
            _panel.ShowTool(Toggle);
            _wiki.CanShowAll = true;
            // In the editor the version has no build's number.
            if (!Application.isEditor)
            {
                _version.Show(Application.version);
            }
        }

        public void Tick()
        {
            _rejections.Collect();
            if (_controls.Actions != null && _controls.IsPressedOverScreen(_controls.Actions.Ui.OpenDebug))
            {
                Toggle();
            }

            _quickStart.Advance();
        }

        public void Dispose()
        {
            _windows.Remove(_factory.Id);
            _wiki.CanShowAll = false;
        }

        private void Toggle()
        {
            // The wrench stays when only this scope is gone.
            if (_windows.CanOpen(_factory.Id))
            {
                _windows.Toggle(_factory.Id);
            }
        }
    }
}
