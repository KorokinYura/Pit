using System;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// What a <see cref="CharacterPortrait"/> draws: the character as the world draws it, standing idle, dimmed and marked
    /// when it is dead. One per portrait, made with its window's view. Its look is chosen again only when its equipment or
    /// its appearance changed, or the helmet setting (<see cref="UnitStyler.ShowsHelmets"/>).
    /// </summary>
    public sealed class PortraitLook : IViewReset
    {
        private readonly UnitStyler _styler;
        private readonly CharacterPortrait _portrait;
        private readonly Color _dim;
        private BodyLook? _body;
        private Color _tint;
        private WornGear[] _gear = Array.Empty<WornGear>();
        // What the look was chosen for.
        private ContentId _classId;
        private Appearance? _appearance;
        private EquipmentSlot[] _equipment = Array.Empty<EquipmentSlot>();
        private bool _showsHelmets;
        // What is drawn.
        private int _frame = -1;
        private bool _isDead;

        public PortraitLook(UnitStyler styler, PresentationConfig look, UiConfig config, CharacterPortrait portrait)
        {
            _styler = styler;
            _portrait = portrait;
            _dim = config.DimColor;
            portrait.Attach(look.LayerOrder);
        }

        /// <summary>
        /// Whether the helmet setting changed since the look was chosen: a caller that shows it only when its character
        /// changes shows it again then. False while no look is chosen.
        /// </summary>
        public bool IsHelmetSwitched => _body != null && _showsHelmets != _styler.ShowsHelmets;

        /// <summary>For a pooled window's next opening: no look chosen, nothing drawn.</summary>
        public void Forget()
        {
            _body = null;
            _gear = Array.Empty<WornGear>();
            _classId = default;
            _appearance = null;
            _equipment = Array.Empty<EquipmentSlot>();
            _frame = -1;
            _isDead = false;
            _portrait.Forget();
        }

        /// <summary>Every frame while the portrait is open.</summary>
        public void Show(ContentId classId, Appearance? appearance, ReadOnlySpan<EquipmentSlot> equipment, bool isDead, float unscaledTime)
        {
            if (_body == null || IsHelmetSwitched || IsOther(classId, appearance, equipment))
            {
                Choose(classId, appearance, equipment);
            }

            var idle = _body!.Idle;
            int frame = default(ClipPlayer).LoopFrame(idle.Frames.Length, idle.FramesPerSecond, unscaledTime);
            if (frame == _frame && isDead == _isDead)
            {
                return;
            }

            _frame = frame;
            _isDead = isDead;
            Draw();
        }

        private bool IsOther(ContentId classId, Appearance? appearance, ReadOnlySpan<EquipmentSlot> equipment)
        {
            if (classId != _classId || appearance.HasValue != _appearance.HasValue || equipment.Length != _equipment.Length)
            {
                return true;
            }

            if (appearance.HasValue && !appearance.Value.Equals(_appearance.GetValueOrDefault()))
            {
                return true;
            }

            for (int i = 0; i < equipment.Length; i++)
            {
                if (equipment[i].Kind != _equipment[i].Kind || equipment[i].ItemId != _equipment[i].ItemId)
                {
                    return true;
                }
            }

            return false;
        }

        private void Choose(ContentId classId, Appearance? appearance, ReadOnlySpan<EquipmentSlot> equipment)
        {
            _classId = classId;
            _appearance = appearance;
            _equipment = equipment.ToArray();
            _showsHelmets = _styler.ShowsHelmets;
            var look = _styler.ChooseCharacter(classId, appearance, equipment);
            _body = look.Body;
            _tint = look.Tint;
            _gear = look.Gear.ToArray();
            _frame = -1;
        }

        private void Draw()
        {
            _portrait.Show(UnitLayer.Body, _body!.Idle.Frames[_frame], Shade(_tint));
            for (int i = 0; i < _gear.Length; i++)
            {
                if (i != (int)UnitLayer.Body)
                {
                    // Gear that is drawn has as many frames as the body.
                    _portrait.Show((UnitLayer)i, _gear[i].Clips?.Idle.Frames[_frame], Shade(_gear[i].Tint));
                }
            }

            _portrait.ShowDead(_isDead);
        }

        /// <summary>A dead character's colors, as under the dimming.</summary>
        private Color Shade(Color color)
        {
            return _isDead ? Color.Lerp(color, new Color(_dim.r, _dim.g, _dim.b, color.a), _dim.a) : color;
        }
    }
}
