using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.UI.Skills
{
    /// <summary>
    /// A character's skills window: it learns skills and raises known ones' levels, and a known active one is dragged from
    /// it onto the skill bar. An order to learn or raise holds that skill's button until a tick has handled it, so a double
    /// click sends one.
    /// </summary>
    public sealed class SkillsController : IWindow, IDragSource
    {
        private readonly SkillsView _view;
        private readonly SkillsReader _skills;
        private readonly ICharacterCommandSender _commands;
        private readonly ContentAssetIndex _assets;
        private readonly UiDrag _drag;
        // The skills an order went out for in the newest tick.
        private readonly TickHold<ContentId> _sent;
        private bool _isClosed;

        public SkillsController(SkillsView view, Entity character, SkillsReader skills, TickClock clock, ICharacterCommandSender commands, ContentAssetIndex assets, UiDrag drag)
        {
            _view = view;
            Character = character;
            _skills = skills;
            _commands = commands;
            _sent = new TickHold<ContentId>(clock);
            _assets = assets;
            _drag = drag;
            view.LearnClicked = Learn;
            view.RaiseClicked = Raise;
            view.DragStarted = StartDrag;
            view.DragMoved = drag.MoveTo;
            view.DragEnded = drag.Release;
            Draw();
        }

        public WindowId Id => WindowId.Skills;

        public WindowKind Kind => WindowKind.Character;

        public Entity Character { get; }

        public bool IsStillValid => !_isClosed && IsUsable(_drag.Payload.SkillId);

        public void Refresh(float now)
        {
            Draw();
        }

        public void Close()
        {
            _isClosed = true;
        }

        public bool IsOver(GameObject hovered)
        {
            return hovered.transform.IsChildOf(_view.transform);
        }

        public void Ended(in DragPayload payload, DragEnd end)
        {
        }

        private void Draw()
        {
            _skills.Read();
            _view.Draw(_skills.Snapshot, _sent);
        }

        private void Learn(ContentId skill)
        {
            _sent.Hold(skill);
            _commands.LearnSkill(Character, skill);
            _view.Draw(_skills.Snapshot, _sent);
        }

        private void Raise(ContentId skill)
        {
            _sent.Hold(skill);
            _commands.RaiseSkill(Character, skill);
            _view.Draw(_skills.Snapshot, _sent);
        }

        private void StartDrag(ContentId skill, SlotView slot)
        {
            _drag.Start(this, slot.gameObject, new DragPayload(Character, skill), _assets.SkillIcon(skill));
        }

        private bool IsUsable(ContentId skill)
        {
            var rows = _skills.Snapshot.Value.Rows;
            for (int i = 0; i < rows.Count; i++)
            {
                if (rows[i].Skill == skill)
                {
                    return rows[i].IsUsable;
                }
            }

            return false;
        }
    }
}
