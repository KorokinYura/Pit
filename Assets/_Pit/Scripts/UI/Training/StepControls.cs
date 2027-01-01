using System;
using System.Collections.Generic;

namespace Pit.UI.Training
{
    /// <summary>
    /// The quest plate's controls for one step: those that do something now. On autobattle those that need manual control give way,
    /// at the first one's place, to how to end it, unless the step names that itself.
    /// </summary>
    public sealed class StepControls
    {
        private readonly TrainingControl[] _controls;
        private readonly TrainingControl _autobattleOff;
        // By which of the controls are left, a bit each, and whether some of them give way to autobattle; made when first asked for.
        private readonly Dictionary<(int Left, bool IsAuto), TrainingControl[]> _lists = new Dictionary<(int Left, bool IsAuto), TrainingControl[]>();

        public StepControls(TrainingControl[] controls, TrainingControl autobattleOff)
        {
            _controls = controls;
            _autobattleOff = autobattleOff;
            NeedsMaterials = Array.Exists(controls, control => control.UntilMaterialsStored);
        }

        /// <summary>Some of them bring into the stash what the quest before gave.</summary>
        public bool NeedsMaterials { get; }

        /// <summary>The same list every time for the same controls.</summary>
        /// <param name="isSelected">A character is selected.</param>
        /// <param name="isThere">The watched group is in the objective's location.</param>
        /// <param name="isInVillage">A living character is in the village.</param>
        /// <param name="areMaterialsStored">The stash holds what the quest before gave.</param>
        /// <param name="isGroupOut">One of the player's groups is in a location, watched or not, also with nobody alive.</param>
        /// <param name="met">The quest's objectives that are met, a bit each from the first.</param>
        public TrainingControl[] While(bool isSelected, bool isAuto, bool isThere, bool isInVillage, bool areMaterialsStored, bool isGroupOut, int met)
        {
            int left = 0;
            bool givesWay = false;
            for (int i = 0; i < _controls.Length; i++)
            {
                if (IsLeft(_controls[i], isSelected, isThere, isInVillage, areMaterialsStored, isGroupOut, met))
                {
                    left |= 1 << i;
                    givesWay |= isAuto && _controls[i].NeedsManual;
                }
            }

            if (!_lists.TryGetValue((left, givesWay), out var list))
            {
                list = Make(left, givesWay);
                _lists.Add((left, givesWay), list);
            }

            return list;
        }

        private bool IsLeft(TrainingControl control, bool isSelected, bool isThere, bool isInVillage, bool areMaterialsStored, bool isGroupOut, int met)
        {
            return !(control.NeedsSelected && !isSelected)
                && !(control.UntilSelected && isSelected)
                && !(control.LeadsToObjective && isThere)
                && !(control.LeadsToVillage && isInVillage)
                && !(control.WorksInVillage && !isInVillage)
                && !(control.UntilMaterialsStored && areMaterialsStored)
                && !(control.WhileGroupIsOut && !isGroupOut)
                && !(control.Objective > 0 && (met & (1 << (control.Objective - 1))) != 0);
        }

        private TrainingControl[] Make(int left, bool givesWay)
        {
            var list = new List<TrainingControl>();
            for (int i = 0; i < _controls.Length; i++)
            {
                if ((left & (1 << i)) != 0)
                {
                    list.Add(_controls[i]);
                }
            }

            return givesWay ? OnAutobattle(list) : list.ToArray();
        }

        private TrainingControl[] OnAutobattle(List<TrainingControl> controls)
        {
            bool isOffNamed = controls.Exists(control => control.Action == _autobattleOff.Action);
            var left = new List<TrainingControl>();
            foreach (var control in controls)
            {
                if (!control.NeedsManual)
                {
                    left.Add(control);
                }
                else if (!isOffNamed)
                {
                    left.Add(_autobattleOff);
                    isOffNamed = true;
                }
            }

            return left.ToArray();
        }
    }
}
