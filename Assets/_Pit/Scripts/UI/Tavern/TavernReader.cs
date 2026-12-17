using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// Reads the tavern window's part of the world, read-only, while the window is open (made with each opening by
    /// <see cref="TavernWindowFactory"/>, its queries built once there). The classes (in the catalog's order, those the
    /// content has) and the look options are copied from the content blob only when the blob changed; the economy's rules
    /// are compared each frame; the hired count and the gold are the roster's (<see cref="RosterSnapshot"/>), never read a
    /// second time. The read changes only with what is in it, so a steady frame allocates nothing. A hire is checked by the
    /// simulation's own <see cref="HireRule"/>, so the window offers only what the simulation takes (decision 52).
    /// </summary>
    public sealed class TavernReader
    {
        private const string LevelOne = ", level 1";

        private readonly RosterReader _roster;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _leveling;
        private BlobAssetReference<ContentBlob> _readContent;

        /// <param name="content">Of ContentDatabase.</param>
        /// <param name="economy">Of <see cref="EconomyRules"/>.</param>
        /// <param name="leveling">Of <see cref="LevelingRules"/>.</param>
        public TavernReader(RosterReader roster, ContentAssetIndex assets, EntityQuery content, EntityQuery economy, EntityQuery leveling)
        {
            _roster = roster;
            _assets = assets;
            _content = content;
            _economy = economy;
            _leveling = leveling;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<TavernSnapshot> Snapshot { get; } = new ObservableData<TavernSnapshot>(new TavernSnapshot());

        /// <summary>The content's look options, copied with the classes.</summary>
        public LookOptions Options { get; } = new LookOptions();

        /// <summary>Whether the content has been read: before it, no class is listed and nothing can be hired.</summary>
        public bool HasContent => _readContent.IsCreated;

        /// <summary>The classes and the options when the content changed, the rules and the roster's count and gold when they did.</summary>
        public void Read()
        {
            var snapshot = Snapshot.Value;
            bool isChanged = false;
            if (_content.TryGetSingleton<ContentDatabase>(out var content) && content.Blob.IsCreated && content.Blob != _readContent
                && _leveling.TryGetSingleton<LevelingRules>(out var leveling))
            {
                _readContent = content.Blob;
                ReadClasses(ref content.Blob.Value, leveling);
                Options.Read(ref content.Blob.Value.Appearance);
                isChanged = true;
            }

            if (_economy.TryGetSingleton<EconomyRules>(out var economy) && (!snapshot.HasEconomy || !economy.Equals(snapshot.Economy)))
            {
                snapshot.Economy = economy;
                snapshot.HasEconomy = true;
                isChanged = true;
            }

            var roster = _roster.Snapshot.Value;
            if (roster.CharacterCount != snapshot.HiredCount || roster.Gold != snapshot.Gold)
            {
                snapshot.HiredCount = roster.CharacterCount;
                snapshot.Gold = roster.Gold;
                isChanged = true;
            }

            if (isChanged)
            {
                Snapshot.Set(snapshot);
            }
        }

        /// <summary>
        /// What the simulation would answer a hire of this name, class and chosen look now, as HireCharacterSystem asks
        /// <see cref="HireRule"/>; an unknown class before the content and the rules are read.
        /// </summary>
        public HireCheck Check(in FixedString64Bytes name, ContentId classId, in Appearance look)
        {
            var snapshot = Snapshot.Value;
            if (!HasContent || !snapshot.HasEconomy)
            {
                return HireCheck.UnknownClass;
            }

            return new HireRule().Check(name, classId, true, look, ref _readContent.Value, snapshot.Economy, snapshot.HiredCount, snapshot.Gold, out _);
        }

        /// <summary>A random valid look from a seed, as the content's options roll one; the default look before the content is read.</summary>
        public Appearance Roll(uint seed)
        {
            return HasContent ? _readContent.Value.Appearance.Roll(seed) : default;
        }

        /// <summary>The highest PersistentId of a character now; 0 for none.</summary>
        public ulong HighestId()
        {
            var roster = _roster.Snapshot.Value;
            ulong highest = 0;
            highest = Highest(roster.Members, highest);
            return Highest(roster.Pool, highest);
        }

        /// <summary>Whether a character with this name and a PersistentId above <paramref name="after"/> exists: one hired since.</summary>
        public bool IsHired(ulong after, in FixedString64Bytes name)
        {
            var roster = _roster.Snapshot.Value;
            return IsIn(roster.Members, after, name) || IsIn(roster.Pool, after, name);
        }

        private void ReadClasses(ref ContentBlob content, in LevelingRules leveling)
        {
            var classes = Snapshot.Value.ClassList;
            classes.Clear();
            var layout = default(EquipmentLayout);
            int helmet = layout.SlotOf(EquipmentSlotKind.Helmet);
            foreach (var id in _assets.ClassIds)
            {
                int index = content.FindClass(id);
                if (index < 0)
                {
                    continue;
                }

                ref var entry = ref content.Classes[index];
                var stats = leveling.CalculateBaseStats(entry.BaseStats, entry.GrowthPerLevel, 1);
                var wearing = new List<string>(entry.StartingGear.Length);
                var equipment = new EquipmentSlot[layout.Count];
                for (int slot = 0; slot < equipment.Length; slot++)
                {
                    equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot) };
                }

                for (int g = 0; g < entry.StartingGear.Length; g++)
                {
                    var gear = entry.StartingGear[g];
                    wearing.Add(_assets.ItemName(gear.ItemId));
                    // A helmet or a hood hides the hair, and the hair is what the editor changes (decision 46).
                    if (gear.Slot != helmet && gear.Slot >= 0 && gear.Slot < equipment.Length)
                    {
                        equipment[gear.Slot].ItemId = gear.ItemId;
                    }
                }

                string name = _assets.ClassName(id);
                classes.Add(new ClassFacts(id, name, _assets.ClassIcon(id), entry.IsStarter, name + LevelOne, stats.MaxHp, stats.Attack, stats.Defense, wearing, equipment));
            }
        }

        private ulong Highest(IReadOnlyList<RosterCharacter> characters, ulong highest)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i].Id > highest)
                {
                    highest = characters[i].Id;
                }
            }

            return highest;
        }

        private bool IsIn(IReadOnlyList<RosterCharacter> characters, ulong after, in FixedString64Bytes name)
        {
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters[i].Id > after && characters[i].Name == name)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
