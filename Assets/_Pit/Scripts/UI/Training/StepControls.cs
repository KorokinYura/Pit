using System;
using System.Collections.Generic;

namespace Pit.UI.Training
{
    /// <summary>
    /// The quest plate's controls for one step: all of them by hand; on autobattle those that need manual control give way, at the
    /// first one's place, to how to end it, unless the step names that itself. In the objective's location those that only lead
    /// there are left out.
    /// </summary>
    public sealed class StepControls
    {
        private readonly TrainingControl[] _byHand;
        private readonly TrainingControl[] _onAutobattle;
        private readonly TrainingControl[] _byHandThere;
        private readonly TrainingControl[] _onAutobattleThere;

        public StepControls(TrainingControl[] controls, TrainingControl autobattleOff)
        {
            _byHand = controls;
            _onAutobattle = OnAutobattle(controls, autobattleOff);
            _byHandThere = Array.FindAll(controls, control => !control.LeadsToObjective);
            _onAutobattleThere = OnAutobattle(_byHandThere, autobattleOff);
        }

        /// <summary>The same list every time.</summary>
        /// <param name="isThere">In the objective's location.</param>
        public TrainingControl[] While(bool isAuto, bool isThere)
        {
            if (isThere)
            {
                return isAuto ? _onAutobattleThere : _byHandThere;
            }

            return isAuto ? _onAutobattle : _byHand;
        }

        private TrainingControl[] OnAutobattle(TrainingControl[] controls, TrainingControl autobattleOff)
        {
            bool isOffNamed = Array.Exists(controls, control => control.Action == autobattleOff.Action);
            var left = new List<TrainingControl>();
            foreach (var control in controls)
            {
                if (!control.NeedsManual)
                {
                    left.Add(control);
                }
                else if (!isOffNamed)
                {
                    left.Add(autobattleOff);
                    isOffNamed = true;
                }
            }

            return left.ToArray();
        }
    }
}
