using System;
using Pit.Presentation.Follow;
using Pit.Presentation.Hits;
using Pit.Presentation.Input;
using Pit.Presentation.Loot;
using Pit.Presentation.PixelFont;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Shows whom the key of a slot that raises would raise: the dead member's body under the cursor is drawn mixed toward a
    /// warm light and its name stands over it, while the selected character could raise it (<see cref="RaiseReach"/>). The
    /// body is the one the key itself names (<see cref="Aiming.TryPickFallen"/>). The light is one material for the whole
    /// view, gear too; a hit's flash wins while it plays, since only a view without one gets the light, in every frame.
    /// A view that goes back to its pool has its own material again already (<see cref="UnitViewFactory.ResetReaction"/>).
    /// Reads the world only.
    /// </summary>
    public sealed class RaiseHighlight : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly Aiming _aiming;
        private readonly Selection _selection;
        private readonly RaiseReach _reach;
        private readonly Bodies _bodies;
        private readonly SpriteFigures _figures;
        private readonly UnitViewFactory _factory;
        private readonly FieldLabelFactory _labels;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IItemNameColors _colors;
        private readonly ViewDestroyer _destroyer;
        private readonly Material _material;
        // The view shown last; it may be in its pool or another body's by now.
        private UnitView? _view;
        // Made when the first body is shown.
        private FieldLabelView? _label;
        // The name the label's text was written for.
        private FixedString64Bytes _written;

        public RaiseHighlight(World world, Aiming aiming, Selection selection, RaiseReach reach, Bodies bodies, SpriteFigures figures, UnitViewFactory factory, FieldLabelFactory labels, PresentationScene scene, PresentationConfig config, IItemNameColors colors, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _aiming = aiming;
            _selection = selection;
            _reach = reach;
            _bodies = bodies;
            _figures = figures;
            _factory = factory;
            _labels = labels;
            _scene = scene;
            _config = config;
            _colors = colors;
            _destroyer = destroyer;
            _material = new Material(config.FlashShader) { name = "RaiseHighlight" };
            _material.SetColor(FlashMaterials.ColorProperty, config.RaiseHighlightColor);
            _material.SetFloat(FlashMaterials.ShareProperty, config.RaiseHighlightShare);
        }

        /// <summary>The dead member whose body is lit and named; <see cref="Entity.Null"/> for none.</summary>
        public Entity Shown { get; private set; }

        /// <summary>Call after <see cref="UnitViews.Sync"/>, <see cref="HitReactions.Sync"/> and <see cref="Selection.Sync"/> of the same frame.</summary>
        public void Sync()
        {
            // Most of the game no body is drawn.
            if (_bodies.Count == 0 && Shown == Entity.Null)
            {
                return;
            }

            if (_aiming.TryPickFallen(out var member)
                && _reach.WouldRaise(_selection.Selected, member)
                && _bodies.TryGetViewOf(member, out var view))
            {
                Show(member, view);
            }
            else
            {
                Hide();
            }
        }

        /// <summary>Destroys the light's material and the label; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(_material);
            if (_label != null)
            {
                _destroyer.Destroy(_label.Root);
            }
        }

        private void Show(Entity member, UnitView view)
        {
            if (!ReferenceEquals(_view, view))
            {
                TakeLight();
                _view = view;
            }

            Shown = member;
            if (view.Flash == null)
            {
                _factory.ShowMaterial(view, _material);
            }

            ShowName(member, view);
        }

        private void Hide()
        {
            if (Shown == Entity.Null)
            {
                return;
            }

            TakeLight();
            _view = null;
            Shown = Entity.Null;
            _label!.Root.SetActive(false);
        }

        /// <summary>The last view's own material back, unless a flash or its way to the pool took the light already.</summary>
        private void TakeLight()
        {
            if (_view != null && ReferenceEquals(_view.Material, _material))
            {
                _factory.ShowMaterial(_view, _view.OwnMaterial);
            }
        }

        private void ShowName(Entity member, UnitView view)
        {
            _label ??= _labels.Create(_config.RaiseNameOrder);
            if (!_label.Root.activeSelf)
            {
                _label.Root.SetActive(true);
            }

            float tile = _scene.Grid.cellSize.x;
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            float pointSize = _config.FieldFont.faceInfo.pointSize;
            // Before the text is written, which builds its mesh. As the loot's names, a font pixel is whole screen pixels.
            _label.Text.Resize(screen.Length(screen.PerFontPixel(_config.LootLabelSize * tile, pointSize)) * pointSize);
            var name = _entityManager.GetComponentData<CharacterName>(member).Value;
            if (name != _written)
            {
                _written = name;
                _labels.Write(_label, name.ToString(), _colors.NameColorOf(ItemRarity.Common));
            }

            // Over the figure as it will lie, so the name keeps its place while the body still falls.
            var fall = view.Look!.Die.Frames;
            float top = view.Position.y + _figures.TopOf(fall[fall.Length - 1]) + (_config.RaiseNameOffset * tile);
            var place = screen.Settle(new Vector3(view.Position.x, top, 0f));
            if (!_label.Position.Equals(place))
            {
                _label.Position = place;
                _label.Root.transform.localPosition = place;
            }
        }
    }
}
