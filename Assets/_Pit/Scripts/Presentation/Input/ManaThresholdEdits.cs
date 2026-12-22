using Pit.Commands;

namespace Pit.Presentation.Input
{
    /// <summary>The mana thresholds, in percent, that sliders asked for.</summary>
    public sealed class ManaThresholdEdits : SliderEdits<int>
    {
        public ManaThresholdEdits(ICharacterCommandSender commands) : base(commands.SetManaThreshold)
        {
        }
    }
}
