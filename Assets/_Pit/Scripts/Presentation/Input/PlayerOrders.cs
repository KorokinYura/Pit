using Pit.ContentAssets;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Village;
using Pit.Sim.Physics;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Turns the player's input in the world into selection, camera moves and orders for the selected character. Reads
    /// the newest tick's state (picking); every order goes out as a request.
    /// </summary>
    public sealed class PlayerOrders
    {
        private readonly WorldPointer _pointer;
        private readonly HubPointer _hub;
        private readonly NpcPointer _npcs;
        private readonly PassagePointer _passages;
        private readonly IPointerOverUi _ui;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly CameraRig _camera;
        private readonly BuildingOpeners _openers;
        private readonly HoveredBuilding _hovered;
        private readonly HoveredPassage _hoveredPassage;
        private readonly Aiming _aiming;
        private readonly AimedStrike _strike;
        private bool _isPanning;

        public PlayerOrders(WorldPointer pointer, HubPointer hub, NpcPointer npcs, PassagePointer passages, IPointerOverUi ui, Selection selection, CharacterOrders orders, CameraRig camera, BuildingOpeners openers, HoveredBuilding hovered, HoveredPassage hoveredPassage, Aiming aiming, AimedStrike strike)
        {
            _pointer = pointer;
            _hub = hub;
            _npcs = npcs;
            _passages = passages;
            _ui = ui;
            _selection = selection;
            _orders = orders;
            _camera = camera;
            _openers = openers;
            _hovered = hovered;
            _hoveredPassage = hoveredPassage;
            _aiming = aiming;
            _strike = strike;
        }

        /// <summary>
        /// The pointer rests at a screen point this frame, sampled in Update, where "over the UI" is valid: in the hub view the
        /// building with a window under it becomes the <see cref="HoveredBuilding"/>, in a location the marked passage a right click
        /// there would order to becomes the <see cref="HoveredPassage"/> (none over the UI). A skill is aimed there, at the ground or
        /// at whom it names.
        /// </summary>
        public void Hover(Vector2 screenPosition)
        {
            bool isOverUi = _ui.IsPointerOverUi();
            _aiming.Point(screenPosition, isOverUi);
            var hit = _hub.Pick(screenPosition);
            var building = hit.Kind == PointerHitKind.Building && !isOverUi ? hit.Building : BuildingKind.None;
            _hovered.Set(building, screenPosition);
            var passage = default(VisiblePassage);
            bool isOnPassage = !isOverUi && _passages.TryPick(screenPosition, out passage) && IsFreeForPassage(screenPosition);
            _hoveredPassage.Set(isOnPassage ? passage.Target : default, screenPosition);
        }

        /// <summary>
        /// A left click while a skill is aimed strikes there, or says why it can't (<see cref="AimedStrike"/>), and
        /// does nothing else; one right after an aiming ended does nothing (<see cref="Aiming.HoldsClicks"/>). Otherwise: in the
        /// hub view a walker of the player's character is selected (the camera stays) and a building with a window opens what it
        /// opens (<see cref="BuildingOpeners"/>); in a location an own character is selected (and the camera follows it again).
        /// Anywhere else and over the UI: nothing.
        /// </summary>
        public void Click(Vector2 screenPosition)
        {
            if (_ui.IsPointerOverUi())
            {
                return;
            }

            // The aiming's own click comes first: a slot pressed after an aiming ended aims at once.
            if (_strike.TryStrike(screenPosition) || _aiming.HoldsClicks)
            {
                return;
            }

            var village = _hub.Pick(screenPosition);
            if (village.Kind == PointerHitKind.Building)
            {
                _openers.Open(village.Building);
                return;
            }

            if (village.Kind == PointerHitKind.OwnCharacter)
            {
                // The camera doesn't follow in the village; a walker whose character just left selects nothing.
                _selection.TrySelect(village.Unit);
                return;
            }

            var hit = _pointer.Pick(screenPosition);
            if (hit.Kind == PointerHitKind.OwnCharacter && _selection.TrySelect(hit.Unit))
            {
                _camera.Follow();
            }
        }

        /// <summary>
        /// A right click ends the aiming and orders the selected character: it attacks the enemy there, whoever is drawn in front
        /// of it, walks up to the NPC there that has a quest at hand (<see cref="NpcPointer"/>), goes to the marked passage
        /// there and through it with its group (<see cref="PassagePointer"/>), follows the other character of the watched group
        /// there or walks to the ground there, at the entrance of a passage not found yet to that passage's place, unless it takes
        /// no orders (<see cref="CharacterOrders"/>). It is never held back after an aiming, as a left one is.
        /// On the selected character itself, off the map but for an entrance drawn there, in the hub view or with nothing selected
        /// it orders nothing; over the UI it is the UI's (a skill-bar slot ends the aiming too).
        /// </summary>
        public void Order(Vector2 screenPosition)
        {
            if (_ui.IsPointerOverUi())
            {
                return;
            }

            _aiming.TryCancel();
            var character = _selection.Selected;
            if (character == Entity.Null)
            {
                return;
            }

            // A drawn body has empty margins: in a melee a character in front would take the click meant for an enemy.
            if (_pointer.TryPickUnit(screenPosition, TeamKind.Enemies, out var enemy))
            {
                _orders.Attack(character, enemy);
                return;
            }

            if (_npcs.TryPick(screenPosition, out var npc))
            {
                _orders.Approach(character, npc);
                return;
            }

            var hit = _pointer.Pick(screenPosition);
            if (hit.Unit == character)
            {
                return;
            }

            if (_passages.TryPick(screenPosition, out var passage))
            {
                _orders.Approach(character, passage.Entity);
            }
            else if (hit.Kind == PointerHitKind.OwnCharacter)
            {
                _orders.Follow(character, hit.Unit);
            }
            else if (_passages.TryPickUnfound(screenPosition, out var place))
            {
                _orders.MoveTo(character, place);
            }
            else if (hit.Kind == PointerHitKind.Ground)
            {
                _orders.MoveTo(character, hit.LocalPosition);
            }
        }

        /// <summary>Whether a right click at a marked passage would be the passage's: the selected character takes orders and nobody <see cref="Order"/> asks first is there.</summary>
        private bool IsFreeForPassage(Vector2 screenPosition)
        {
            var character = _selection.Selected;
            return _orders.TakesOrders(character)
                && !_pointer.TryPickUnit(screenPosition, TeamKind.Enemies, out _)
                && !_npcs.TryPick(screenPosition, out _)
                && _pointer.Pick(screenPosition).Unit != character;
        }

        /// <summary>Ends the aiming and stops the selected character, unless it takes no orders (<see cref="CharacterOrders"/>).</summary>
        public void Stop()
        {
            _aiming.TryCancel();
            var character = _selection.Selected;
            if (character == Entity.Null)
            {
                return;
            }

            _orders.Stop(character);
        }

        /// <summary>Switches the selected character between autobattle and manual control.</summary>
        public void ToggleAuto()
        {
            var character = _selection.Selected;
            if (character == Entity.Null)
            {
                return;
            }

            _orders.ToggleAuto(character);
        }

        /// <summary>One zoom step per wheel event, whatever its size: forward (positive) zooms in, back zooms out.</summary>
        public void Zoom(float scroll)
        {
            if (scroll == 0f || _ui.IsPointerOverUi())
            {
                return;
            }

            _camera.Zoom(-math.sign(scroll));
        }

        /// <summary>A middle-button drag starts: it pans unless it started over the UI, until the button is let go.</summary>
        public void BeginPan()
        {
            _isPanning = !_ui.IsPointerOverUi();
        }

        /// <summary>The pointer moved this many pixels during the drag started by the last <see cref="BeginPan"/>.</summary>
        public void Pan(Vector2 screenDelta)
        {
            if (!_isPanning || screenDelta == Vector2.zero)
            {
                return;
            }

            _camera.Pan(screenDelta);
        }

        /// <summary>The camera follows the selected character again.</summary>
        public void Follow()
        {
            _camera.Follow();
        }
    }
}
