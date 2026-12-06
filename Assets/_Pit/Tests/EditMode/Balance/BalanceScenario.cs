using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Authoring.ContentAssets;

namespace Pit.Tests.Balance
{
    /// <summary>One row of the balance report as edited in a BalanceScenarioSet: the content assets it plays with.</summary>
    [Serializable]
    public sealed class BalanceScenario
    {
        public string Name = string.Empty;
        public LocationAsset? Location;
        public ClassAsset? Class;
        public int Characters = 1;
        public int Level = 1;
        public List<ItemAsset> Gear = new List<ItemAsset>();

        /// <summary>The run's setup; content keys are the assets' names, as the content conversion uses them.</summary>
        public BalanceSetup ToSetup()
        {
            if (Location == null || Class == null)
            {
                throw new InvalidOperationException($"Balance scenario '{Name}' needs a location and a class.");
            }

            return new BalanceSetup(Name, Location.name, Class.name, Characters, Level, Gear.Select(item => item.name).ToArray());
        }
    }
}
