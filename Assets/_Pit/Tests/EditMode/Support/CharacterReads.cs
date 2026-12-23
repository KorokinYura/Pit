using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The shared reads of a test world's characters and the readers that take them, the one place in tests the
    /// constructors of the mana's read, the roster's reader and the bar's are called from.
    /// </summary>
    public sealed class CharacterReads
    {
        private readonly World _world;
        private readonly CharacterHealth _health;
        private readonly CharacterMana _mana;

        public CharacterReads(World world)
        {
            _world = world;
            _health = new CharacterHealth(world);
            _mana = new CharacterMana(world, _health);
        }

        public RosterReader CreateRoster(ContentAssetIndex assets, TickClock clock, PresentationConfig config, LoadStatus load)
        {
            return new RosterReader(_world, assets, clock, config, _health, _mana, load);
        }

        public BottomBarReader CreateBar(Selection selection, SlotLooks looks, ContentAssetIndex assets, RosterReader roster)
        {
            return new BottomBarReader(_world, selection, looks, assets, roster, _health, _mana);
        }
    }
}
