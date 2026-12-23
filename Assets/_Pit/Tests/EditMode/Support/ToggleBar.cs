using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Makes a <see cref="BottomBarStage"/> with <see cref="ToggleContent"/>, whose hero, in the watched arena on autobattle,
    /// knows both stances: berserker in slot 0, guard in slot 1, both off. A test adds what else it needs.
    /// </summary>
    public sealed class ToggleBar
    {
        /// <param name="content">The toggle content with more in it; that content alone by default.</param>
        public BottomBarStage Create(ContentDefinitions? content = null)
        {
            var stage = new BottomBarStage(content: content ?? new ToggleContent().Create());
            try
            {
                string[] stances = { ToggleContent.Berserker, ToggleContent.Guard };
                for (int i = 0; i < stances.Length; i++)
                {
                    stage.Sim.SetKnownLevel(stage.Hero, stances[i], 1);
                    stage.SetSlot(stage.Hero, i, skillKey: stances[i]);
                }
            }
            catch
            {
                stage.Dispose();
                throw;
            }

            return stage;
        }
    }
}
