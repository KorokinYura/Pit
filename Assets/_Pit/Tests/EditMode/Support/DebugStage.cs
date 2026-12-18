using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Pit.DevTools;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.GroupPanel;
using Pit.UI.Windowing;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using VContainer;
using VContainer.Unity;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The game's container with the dev tools installed, over a test world where nobody decides anything: the shipped
    /// windows, the shipped dev tools config (a copy, so a test changes it freely) with the shipped Debug window.
    /// <see cref="Start"/> starts it as the player loop does, <see cref="Frame"/> runs one frame. A throw while building
    /// disposes what was built.
    /// </summary>
    public sealed class DebugStage : IDisposable
    {
        public const string ConfigPath = "Assets/_Pit/Presentation/DevTools/DevToolsConfig.asset";

        private PresentationLoop _loop = null!;
        private UiLoop _uiLoop = null!;

        public DebugStage()
        {
            Sim = new SimTestWorld(decisions: false, ticks: 1);
            try
            {
                Rig = new PresentationRig();
                Ui = new UiStage();
                Ui.UseShippedWindows();
                Config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DevToolsConfig>(ConfigPath));
                Game = new GameContainer(Sim, Rig, Ui);
                new DevToolsInstaller(Config).Install(Game.Builder);
                // The later registration wins. A write of Time.timeScale in edit mode would change the project's settings.
                Game.Builder.RegisterInstance<ITimeScale>(TimeScale);
                Container = Game.Builder.Build();
                var loops = Container.Resolve<IReadOnlyList<ILateTickable>>();
                _loop = loops.OfType<PresentationLoop>().Single();
                _uiLoop = loops.OfType<UiLoop>().Single();
                Tools = Container.Resolve<IReadOnlyList<ITickable>>().OfType<DebugTools>().Single();
                Windows = Container.Resolve<WindowStack>();
                Panel = Container.Resolve<GroupPanelView>();
                Controls = Container.Resolve<Controls>();
                Tooltip = Container.Resolve<Tooltip>();
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public SimTestWorld Sim { get; }

        public PresentationRig Rig { get; } = null!;

        public UiStage Ui { get; } = null!;

        public DevToolsConfig Config { get; } = null!;

        /// <summary>What the dev tools wrote instead of the engine's time scale.</summary>
        public RecordingTimeScale TimeScale { get; } = new RecordingTimeScale();

        public GameContainer Game { get; } = null!;

        public IObjectResolver Container { get; } = null!;

        public DebugTools Tools { get; } = null!;

        public WindowStack Windows { get; } = null!;

        public GroupPanelView Panel { get; } = null!;

        public Controls Controls { get; } = null!;

        public Tooltip Tooltip { get; } = null!;

        /// <summary>The Debug window's one view, hidden while it is closed; after <see cref="Start"/>.</summary>
        public DebugView View => Windows.Layer.GetComponentInChildren<DebugView>(true);

        /// <summary>The input, the UI and then, in their own scope later, the dev tools; and the first frame.</summary>
        public void Start()
        {
            Controls.Start();
            _uiLoop.Start();
            Tools.Start();
            Frame();
        }

        /// <summary>One frame: the dev tools in Update, before the frame's ticks (the caller's), then the presentation and the UI.</summary>
        public void Frame(int ticks = 0)
        {
            Tools.Tick();
            if (ticks > 0)
            {
                Sim.Tick(ticks);
            }

            _loop.LateTick();
            _uiLoop.LateTick();
        }

        /// <summary>The Debug window opened and drawn.</summary>
        public DebugView Open()
        {
            Windows.Open(WindowId.Debug);
            Frame();
            return View;
        }

        public void Click(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
        }

        public void Hover(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
        }

        public void Leave(Component target)
        {
            ExecuteEvents.Execute(target.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
        }

        public void Dispose()
        {
            if (Controls?.Actions != null)
            {
                // The generated Dispose destroys its asset as in play mode.
                LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            }

            Container?.Dispose();
            if (Config != null)
            {
                Object.DestroyImmediate(Config);
            }

            Ui?.Dispose();
            Rig?.Dispose();
            Sim.Dispose();
        }
    }
}
