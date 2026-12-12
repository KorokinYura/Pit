using Pit.Commands;

namespace Pit.Presentation.Input
{
    /// <summary>The search distances that sliders asked for, the debug panel's too.</summary>
    public sealed class SearchRadiusEdits : SliderEdits<float>
    {
        public SearchRadiusEdits(ICharacterCommandSender commands) : base(commands.SetSearchRadius)
        {
        }
    }
}
