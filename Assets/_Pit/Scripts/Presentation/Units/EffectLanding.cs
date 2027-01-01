using Pit.Sim.Content;

namespace Pit.Presentation.Units
{
    /// <summary>An effect that landed in the newest tick, or started anew in it, on a unit that is drawn and alive.</summary>
    public readonly struct EffectLanding
    {
        public readonly UnitView View;
        public readonly ContentId EffectId;

        public EffectLanding(UnitView view, ContentId effectId)
        {
            View = view;
            EffectId = effectId;
        }
    }
}
