namespace Pit.Sim.Content
{
    public enum SkillTarget
    {
        Self = 0,
        Enemy = 10,
        Ally = 20,
        Group = 30,
        /// <summary>Every living enemy of the user within the skill's Range of it, edge to edge: an area hit.</summary>
        EnemiesAround = 40,
        /// <summary>
        /// Every living enemy of the user in a cone of the skill's ConeAngle toward its target, within its Range, edge to edge:
        /// an area hit.
        /// </summary>
        EnemiesInCone = 50,
        /// <summary>
        /// A fallen member of the user's own group whose body lies within the skill's Range of the user's edge
        /// (Pit.Sim.Roster.FallenReach): the skill raises it.
        /// </summary>
        FallenAlly = 60,
    }
}
