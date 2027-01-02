using System.Linq;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Passages between the test locations: a door from the arena to the cellar that is found by walking, the stairs back, and the
    /// arena's road to the hub. The entries of both are (1.5, 1.5).
    /// </summary>
    public sealed class PassageContent
    {
        public const string Arena = "arena";
        public const string Cellar = "cellar";
        public const string Hub = "hub";
        public static readonly float2 Door = new float2(6.5f, 1.5f);
        public static readonly float2 Road = new float2(1.5f, 8.5f);
        public static readonly float2 Stairs = new float2(10.5f, 1.5f);
        /// <summary>The arena's way into the den, in <see cref="CreateWithDen"/>.</summary>
        public static readonly float2 Burrow = new float2(8.5f, 8.5f);
        /// <summary>Where the door is drawn: more than a cell from its place.</summary>
        public static readonly PassageArea DoorArea = new PassageArea { Min = new float2(8f, 3f), Size = new float2(2f, 2f) };
        private static readonly PassageArea RoadArea = new PassageArea { Min = new float2(1f, 8f), Size = new float2(1f, 1f) };
        private static readonly PassageArea BurrowArea = new PassageArea { Min = new float2(8f, 8f), Size = new float2(1f, 1f) };
        /// <summary>Past the cellar's edge.</summary>
        private static readonly PassageArea StairsArea = new PassageArea { Min = new float2(12f, 1f), Size = new float2(2f, 2f) };

        public ContentDefinitions Create()
        {
            return Add(new TestContent().Create());
        }

        /// <summary>Adds the passages to any content with the test locations.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            var arena = content.Locations.Find(location => location.Key == Arena);
            arena.Passages.Add(new PassageDefinition { Position = Road, Area = RoadArea, Target = Hub });
            arena.Passages.Add(new PassageDefinition { Position = Door, Area = DoorArea, Target = Cellar, IsFoundByWalking = true });
            content.Locations.Find(location => location.Key == Cellar).Passages.Add(new PassageDefinition { Position = Stairs, Area = StairsArea, Target = Arena });
            return content;
        }

        /// <summary>With the den of <see cref="TestContent.AddDen"/> and the arena's passage to it, the arena's last.</summary>
        public ContentDefinitions CreateWithDen()
        {
            var content = Add(new TestContent().CreateWithDen());
            content.Locations.Find(location => location.Key == Arena).Passages.Add(new PassageDefinition { Position = Burrow, Area = BurrowArea, Target = TestContent.Den });
            return content;
        }

        /// <summary>The passage that leads to the location.</summary>
        public Entity Find(SimTestWorld sim, string target)
        {
            using var query = sim.EntityManager.CreateEntityQuery(typeof(Passage));
            using var passages = query.ToEntityArray(Allocator.Temp);
            return passages.ToArray().Single(passage => sim.EntityManager.GetComponentData<Passage>(passage).Target == new ContentId(target));
        }
    }
}
