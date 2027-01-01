using System.Collections.Generic;
using System.Text;
using Pit.Commands;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Roster;
using Pit.UI.Common;
using Pit.UI.Windowing;
using Unity.Entities;

namespace Pit.DevTools
{
    /// <summary>
    /// An open Debug window: every frame it draws the tick, the speed, the rejected commands, the selected character with
    /// its bag, the items to give and which tools can be used now, from what the presentation read; a click acts through
    /// Quick start, the game's speed and the dev command sender, when the tool can still be used. Each opening starts on
    /// every item, with no search.
    /// </summary>
    public sealed class DebugController : IWindow
    {
        // Why a control is off, as its tooltip says it; On while it is not.
        private const string On = "";
        private const string Running = "Running.";
        private const string AlreadyOut = "The watched group is already out.";
        private const string NoLocation = "Watch a location.";
        private const string NoEnemies = "No enemies here.";
        private const string NobodySelected = "Select a character.";
        private const string GivesWord = "Left click: give ";
        private const string NoBag = "No character selected.";
        private const string EmptyBag = "The bag is empty.";

        private readonly DebugView _view;
        private readonly QuickStart _quickStart;
        private readonly GameSpeed _speed;
        private readonly RejectionLog _rejections;
        private readonly TickClock _clock;
        private readonly WatchedLocation _watched;
        private readonly Selection _selection;
        private readonly UnitViews _units;
        private readonly RosterReader _roster;
        private readonly IDevCommandSender _commands;
        private readonly DevItems _items;
        private readonly BagLines _bag;
        // Whose missing experience was sent and may not be in the roster yet.
        private readonly TickHold<Entity> _raised;
        // The items the grid shows, found anew when the category or the search changes.
        private readonly List<ContentId> _found = new List<ContentId>();
        private uint _foundVersion;
        private ItemCategory _category = ItemCategory.All;
        private string _search = "";
        // Whose bag was drawn last.
        private Entity _bagOwner;

        /// <param name="bag">This opening's own, so the bag is read anew.</param>
        public DebugController(DebugView view, DevToolsConfig config, QuickStart quickStart, GameSpeed speed, RejectionLog rejections, TickClock clock, WatchedLocation watched, Selection selection, UnitViews units, RosterReader roster, IDevCommandSender commands, DevItems items, BagLines bag)
        {
            _view = view;
            _quickStart = quickStart;
            _speed = speed;
            _rejections = rejections;
            _clock = clock;
            _watched = watched;
            _selection = selection;
            _units = units;
            _roster = roster;
            _commands = commands;
            _items = items;
            _bag = bag;
            _raised = new TickHold<Entity>(clock);
            view.QuickStartAsked = StartQuickly;
            view.TrainingAsked = _commands.CompleteTraining;
            view.SpeedChosen = index => _speed.Choose(config.Speeds[index]);
            view.GoldAsked = _commands.GiveGold;
            view.KillAsked = KillEnemies;
            view.HealAsked = HealGroup;
            view.XpAsked = GiveXp;
            view.NextLevelAsked = RaiseLevel;
            view.ItemAsked = GiveItem;
            view.ItemTips = new TipLines(WriteItemTip);
            view.FilterClicked = Filter;
            view.Search.Changed = Find;
            view.Count.Changed = _ => view.RefreshItemTips();
            FindItems();
        }

        public WindowId Id => WindowId.Debug;

        public WindowKind Kind => WindowKind.Free;

        public Entity Character => Entity.Null;

        public void Refresh(float now)
        {
            _view.DrawTick(_clock.Tick);
            _view.DrawQuickStart(WhyNoQuickStart());
            _view.DrawSpeed(_speed.Chosen);
            _view.DrawKill(WhyNoKill());
            _view.DrawHeal(WhyNoHeal(out _));
            _view.DrawRejections(_rejections.Lines, _rejections.Version);
            DrawCharacterPart();
        }

        public void Close()
        {
        }

        private void StartQuickly()
        {
            _quickStart.Start();
            // Off at once, not only at the next refresh.
            _view.DrawQuickStart(WhyNoQuickStart());
        }

        /// <summary>The kills are the selected character's; nobody's when none is selected, or a dead one, whom the simulation gives no credit.</summary>
        private void KillEnemies()
        {
            if (WhyNoKill() == On)
            {
                _commands.KillEnemies(_watched.Group, _selection.Selected);
            }
        }

        private void HealGroup()
        {
            if (WhyNoHeal(out var group) == On)
            {
                _commands.HealGroup(group);
            }
        }

        private void DrawCharacterPart()
        {
            bool isSelected = TryFindSelected(out var character);
            if (isSelected)
            {
                _view.DrawCharacter(character);
            }
            else
            {
                _view.DrawNobody();
            }

            _view.DrawXpControls(isSelected ? On : NobodySelected);
            _view.DrawFilter(_category);
            _view.DrawItems(_found, _foundVersion, isSelected, _search.Length > 0 ? ListTexts.NothingFound : ListTexts.NoneInCategory);
            if (character.Character != _bagOwner)
            {
                _bagOwner = character.Character;
                _view.RewindBag();
            }

            _bag.Read(_bagOwner);
            _view.DrawBag(_bag.Lines, _bag.Version, isSelected ? EmptyBag : NoBag);
        }

        /// <summary>The selected character as the roster has it; default when nobody is.</summary>
        private bool TryFindSelected(out RosterCharacter character)
        {
            return _roster.Snapshot.Value.TryFindCharacter(_selection.Selected, out character);
        }

        private void GiveXp(int amount)
        {
            if (TryFindSelected(out var character))
            {
                _commands.GiveXp(character.Character, amount);
            }
        }

        /// <summary>
        /// What the level still takes; above GiveXpRules.MaxAmount the simulation refuses it. Once a tick for a character:
        /// until then the roster has the old experience, and a repeat would give it twice.
        /// </summary>
        private void RaiseLevel()
        {
            if (TryFindSelected(out var character) && !_raised.IsHeld(character.Character))
            {
                _raised.Hold(character.Character);
                _commands.GiveXp(character.Character, character.XpToNext - character.Xp);
            }
        }

        private void GiveItem(ContentId item)
        {
            if (TryFindSelected(out var character))
            {
                _commands.GiveItem(character.Character, item, _view.Count.Value);
            }
        }

        private void WriteItemTip(int view, StringBuilder text)
        {
            if (TryFindSelected(out _))
            {
                default(NumberText).AppendWhole(text.Append(GivesWord), _view.Count.Value);
            }
            else
            {
                text.Append(NobodySelected);
            }
        }

        /// <summary>As the shop's: the search field released, its text kept, and a new category's items from their top; the chosen one clicked again keeps the scroll.</summary>
        private void Filter(ItemCategory category)
        {
            _view.Search.Release();
            if (category != _category)
            {
                _category = category;
                FindItems();
            }
        }

        private void Find(string search)
        {
            _search = search;
            FindItems();
        }

        private void FindItems()
        {
            _items.Find(_category, _search, _found);
            _foundVersion++;
            _view.RewindItems();
        }

        private string WhyNoQuickStart()
        {
            return _quickStart.IsRunning ? Running : _watched.IsLocation ? AlreadyOut : On;
        }

        private string WhyNoKill()
        {
            return !_watched.IsLocation ? NoLocation : HasEnemies() ? On : NoEnemies;
        }

        /// <summary>
        /// The group to heal is the selected character's; in a location nobody is selected only when the whole watched group
        /// has fallen and the player picked none of it, and then it is that group.
        /// </summary>
        private string WhyNoHeal(out Entity group)
        {
            group = Entity.Null;
            var selected = _selection.Selected;
            if (selected == Entity.Null && !_watched.IsLocation)
            {
                return NobodySelected;
            }

            var roster = _roster.Snapshot.Value;
            RosterGroup found;
            bool isFound = selected != Entity.Null ? roster.TryFindMember(selected, out found, out _) : roster.TryFindGroup(_watched.Group, out found);
            if (!isFound || found.IsInHub)
            {
                return TestToolRefusals.GroupInVillage;
            }

            group = found.Group;
            return IsWhole(roster, found) ? TestToolRefusals.EveryoneWhole : On;
        }

        private bool HasEnemies()
        {
            var visible = _units.Visible;
            for (int i = 0; i < visible.Count; i++)
            {
                if (visible[i].Team == TeamKind.Enemies)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsWhole(RosterSnapshot roster, in RosterGroup group)
        {
            for (int i = 0; i < group.MemberCount; i++)
            {
                var member = roster.MemberOf(group, i);
                if (!member.IsHealthFull || member.Mana < member.MaxMana)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
