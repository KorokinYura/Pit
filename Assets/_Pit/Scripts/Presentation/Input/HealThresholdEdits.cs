using Pit.Commands;

namespace Pit.Presentation.Input
{
    /// <summary>The heal thresholds, in percent, that sliders asked for.</summary>
    public sealed class HealThresholdEdits : SliderEdits<int>
    {
        public HealThresholdEdits(ICharacterCommandSender commands) : base(commands.SetHealThreshold)
        {
        }
    }
}
