using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Presentation;
using Pit.Tests.UI;
using Pit.UI;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A UI built in code: a canvas of <see cref="ScreenSize"/> canvas units at <see cref="Scale"/> (world space, so its
    /// size doesn't follow the batchmode screen), the shipped config with one window prefab per id of <see cref="Add"/> instead of its own, and a world.
    /// A throw while building disposes what was built.
    /// </summary>
    public sealed class UiStage : IDisposable
    {
        public const string ConfigPath = "Assets/_Pit/Presentation/UiConfig.asset";
        public const float Scale = 2f;
        public const float TitleBandHeight = 12f;
        /// <summary>At the title's right end.</summary>
        public const float CloseWidth = 14f;

        private readonly Vector2 _windowSize = new Vector2(200f, 100f);
        private readonly List<Object> _created = new List<Object>();
        private readonly List<TestWindowFactory> _factories = new List<TestWindowFactory>();
        private readonly WindowPrefab[] _shippedWindows = Array.Empty<WindowPrefab>();
        private readonly List<WindowPrefab> _prefabs = new List<WindowPrefab>();
        private readonly bool _ownsWorld;

        /// <param name="world">The windows' world, which outlives the stage; none: one of its own.</param>
        public UiStage(World? world = null)
        {
            _ownsWorld = world == null;
            World = world ?? new World("UI");
            try
            {
                Canvas = CreateObject("UiCanvas").AddComponent<Canvas>();
                Canvas.renderMode = RenderMode.WorldSpace;
                Canvas.scaleFactor = Scale;
                Scaler = Canvas.gameObject.AddComponent<CanvasScaler>();
                Scaler.dynamicPixelsPerUnit = Scale;
                // As in Main.unity, or every frame is drawn too thick.
                Scaler.referencePixelsPerUnit = UiArtImportTests.PixelsPerUnit;
                Canvas.referencePixelsPerUnit = UiArtImportTests.PixelsPerUnit;
                ((RectTransform)Canvas.transform).sizeDelta = ScreenSize;
                // The shipped look, bar and tooltip with no window: a copy, so a test changes it freely.
                Config = Object.Instantiate(AssetDatabase.LoadAssetAtPath<UiConfig>(ConfigPath));
                _created.Add(Config);
                _shippedWindows = Config.WindowPrefabs;
                Config.WindowPrefabs = Array.Empty<WindowPrefab>();
                Config.ReferenceHeight = 540;
                Training = new TestTrainingWindows(Config);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public Vector2 ScreenSize { get; } = new Vector2(1000f, 600f);

        public World World { get; }

        public Canvas Canvas { get; } = null!;

        public CanvasScaler Scaler { get; } = null!;

        public UiConfig Config { get; } = null!;

        /// <summary>What the stacks of <see cref="CreateStack"/> ask which windows are there.</summary>
        public TestTrainingWindows Training { get; } = null!;

        public IReadOnlyList<TestWindowFactory> Factories => _factories;

        /// <summary>A window id with its prefab and the factory that makes its test windows.</summary>
        public WindowId Add(int value, WindowKind kind)
        {
            var id = AddFactory(value, kind).Id;
            _prefabs.Add(new WindowPrefab { Id = id, Prefab = CreatePrefab() });
            Config.WindowPrefabs = _prefabs.ToArray();
            return id;
        }

        /// <summary>A window id with a factory and no prefab.</summary>
        public TestWindowFactory AddFactory(int value, WindowKind kind)
        {
            var factory = new TestWindowFactory((WindowId)value, kind);
            _factories.Add(factory);
            return factory;
        }

        /// <summary>The config's windows are the shipped ones and those added so far.</summary>
        public void UseShippedWindows()
        {
            Config.WindowPrefabs = _shippedWindows.Concat(_prefabs).ToArray();
        }

        /// <summary>The stack over every window added so far and these.</summary>
        public WindowStack CreateStack(params IWindowFactory[] more)
        {
            return new WindowStack(World, Config, Canvas, new ViewDestroyer(), Training, _factories.Concat(more));
        }

        /// <summary>Drags a window by its title over this many screen pixels.</summary>
        public void DragTitle(WindowView window, Vector2 screenDelta, PointerEventData.InputButton button = PointerEventData.InputButton.Left)
        {
            var pointer = new PointerEventData(null) { button = button, pressPosition = new Vector2(5f, 5f), position = new Vector2(5f, 5f) };
            ExecuteEvents.Execute(window.TitleBand.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position += screenDelta;
            ExecuteEvents.Execute(window.TitleBand.gameObject, pointer, ExecuteEvents.dragHandler);
        }

        public void Dispose()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null)
                {
                    Object.DestroyImmediate(_created[i]);
                }
            }

            if (_ownsWorld)
            {
                World.Dispose();
            }
        }

        private WindowView CreatePrefab()
        {
            var root = CreateObject("Window");
            ((RectTransform)root.transform).sizeDelta = _windowSize;
            var view = root.AddComponent<WindowView>();
            view.TitleBand = CreateChild("TitleBand", root.transform);
            view.TitleBand.anchorMin = new Vector2(0f, 1f);
            view.TitleBand.anchorMax = Vector2.one;
            view.TitleBand.pivot = new Vector2(0.5f, 1f);
            view.TitleBand.sizeDelta = new Vector2(0f, TitleBandHeight);
            view.Content = CreateChild("Content", root.transform);
            view.Title = CreateChild("Title", view.TitleBand).gameObject.AddComponent<TextMeshProUGUI>();
            view.CloseButton = CreateChild("Close", root.transform).gameObject.AddComponent<Button>();
            var close = (RectTransform)view.CloseButton.transform;
            close.anchorMin = Vector2.one;
            close.anchorMax = Vector2.one;
            close.pivot = Vector2.one;
            close.sizeDelta = new Vector2(CloseWidth, TitleBandHeight);
            return view;
        }

        private RectTransform CreateChild(string name, Transform parent)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent, false);
            return (RectTransform)child.transform;
        }

        private GameObject CreateObject(string name)
        {
            var created = new GameObject(name, typeof(RectTransform));
            _created.Add(created);
            return created;
        }
    }
}
