namespace Pit.Core.Content
{
    public enum SkillTarget { Self, Enemy, Ally, Group }

    public sealed class SkillDef
    {
        public string Id { get; init; } = "";
        public SkillTarget Target { get; init; }
        public int Range { get; init; }
        public int CooldownTicks { get; init; }
        public int DamagePercent { get; init; }
        public string? EffectId { get; init; }
        public int EffectChancePermille { get; init; } = 1000;
    }
}
