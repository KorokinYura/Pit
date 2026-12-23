using System;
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
    /// While a skill is aimed at a unit, shows whom a click would use it on: the enemy, the ally or the dead member's body under the
    /// cursor, or whose entry on the group panel it is on, on the screen or off it, is outlined
    /// (<see cref="UnitOutline"/>), and over a body that is on the screen, if only in part, stands its name, whole on it; who stands is known. The same answer as the
    /// click's (<see cref="AimedUnitReader"/>). Reads the world only.
    /// </summary>
    public sealed class AimedUnitHighlight : IDisposable
    {
        private readonly EntityManager _entityManager;
        private readonly AimedUnitReader _reader;
        private readonly UnitViews _units;
        private readonly Bodies _bodies;
        private readonly SpriteFigures _figures;
        private readonly UnitOutline _outline;
        private readonly FieldLabelFactory _labels;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly IItemNameColors _colors;
        private readonly ViewDestroyer _destroyer;
        // Made when the first body is shown.
        private FieldLabelView? _label;
        // The name the label's text was written for.
        private FixedString64Bytes _written;

        public AimedUnitHighlight(World world, AimedUnitReader reader, UnitViews units, Bodies bodies, SpriteFigures figures, UnitOutline outline, FieldLabelFactory labels, PresentationScene scene, PresentationConfig config, IItemNameColors colors, ViewDestroyer destroyer)
        {
            _entityManager = world.EntityManager;
            _reader = reader;
            _units = units;
            _bodies = bodies;
            _figures = figures;
            _outline = outline;
            _labels = labels;
            _scene = scene;
            _config = config;
            _colors = colors;
            _destroyer = destroyer;
        }

        /// <summary>Who is outlined, a unit or a dead member; <see cref="Entity.Null"/> for nobody.</summary>
        public Entity Shown { get; private set; }

        /// <summary>Call after <see cref="UnitViews.Sync"/> and <see cref="Aiming.Sync"/> of the same frame.</summary>
        public void Sync()
        {
            if (!_reader.TryRead(out var unit))
            {
                Hide();
            }
            else if (_bodies.TryGetViewOf(unit, out var lying))
            {
                Show(unit, lying);
                var figure = LyingFigure(lying);
                var seen = _scene.ScreenRect();
                if (figure.Overlaps(seen))
                {
                    ShowName(unit, lying, figure, seen);
                }
                else
                {
                    // Its entry on the group panel, which the cursor is on, says it.
                    HideName();
                }
            }
            else if (_units.TryGetView(unit, out var standing))
            {
                Show(unit, standing);
                HideName();
            }
            else
            {
                Hide();
            }
        }

        /// <summary>Destroys the label; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            if (_label != null)
            {
                _destroyer.Destroy(_label.Root);
            }
        }

        private void Show(Entity unit, UnitView view)
        {
            Shown = unit;
            _outline.Show(view);
        }

        private void Hide()
        {
            if (Shown == Entity.Null)
            {
                return;
            }

            _outline.Hide();
            Shown = Entity.Null;
            HideName();
        }

        private void HideName()
        {
            if (_label != null && _label.Root.activeSelf)
            {
                _label.Root.SetActive(false);
            }
        }

        /// <summary>What the body takes up in the view root's space once it lies, so that its name keeps its place while it still falls.</summary>
        private Rect LyingFigure(UnitView view)
        {
            var fall = view.Look!.Die.Frames;
            var figure = _figures.BoundsOf(fall[fall.Length - 1]);
            // Mirrored about its feet.
            float left = view.Layers.localScale.x < 0f ? -figure.xMax : figure.xMin;
            return new Rect(view.Position.x + left, view.Position.y + figure.yMin, figure.width, figure.height);
        }

        /// <param name="figure">The body's, in the view root's space, as <paramref name="seen"/>, what the camera shows.</param>
        private void ShowName(Entity member, UnitView view, Rect figure, Rect seen)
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
            float fontPixel = screen.Length(screen.PerFontPixel(_config.LootLabelSize * tile, pointSize));
            _label.Text.Resize(fontPixel * pointSize);
            var name = _entityManager.GetComponentData<CharacterName>(member).Value;
            if (name != _written)
            {
                _written = name;
                _labels.Write(_label, name.ToString(), _colors.NameColorOf(ItemRarity.Common));
            }

            // A body at the screen's edge has its name beside or over it, whole; a pixel is left for the settling.
            float pixel = screen.Length(1f);
            float half = (_label.Width / 2f * fontPixel) + pixel;
            float middle = Mathf.Clamp(view.Position.x, seen.xMin + half, seen.xMax - half);
            float height = _labels.PlateHeight * fontPixel;
            float bottom = Mathf.Clamp(figure.yMax + (_config.RaiseNameOffset * tile), seen.yMin + pixel, seen.yMax - height - pixel);
            var place = screen.Settle(new Vector3(middle, bottom, 0f));
            if (!_label.Position.Equals(place))
            {
                _label.Position = place;
                _label.Root.transform.localPosition = place;
            }
        }
    }
}
