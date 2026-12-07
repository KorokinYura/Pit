namespace Pit.Sim.Content
{
    /// <summary>Which crit stats a damaging skill uses and which speed times its hit (AttackSpeed for physical, CastSpeed for magic); a unit's basic attack always uses the basic attack crit stats and AttackSpeed.</summary>
    public enum SkillKind
    {
        Physical = 0,
        Magic = 10,
    }
}
