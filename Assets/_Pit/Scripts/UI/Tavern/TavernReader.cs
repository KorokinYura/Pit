using System.Collections.Generic;
using Pit.Presentation;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.UI.Common;
using Unity.Collections;
using Unity.Entities;

namespace Pit.UI.Tavern
{
    /// <summary>
    /// Reads the tavern window's part of the world, read-only, while the window is open (made with each opening by
    /// <see cref="TavernWindowFactory"/>, its queries built once there), and what a new game's creation screen shows. The classes (in the catalog's order, those the
    /// content has) and the look options are copied from the content blob only when the blob changed; the economy's rules
    /// are compared each frame; the counts, the gold and the free hires are the roster's (<see cref="RosterSnapshot"/>), never read a
    /// second time. The read changes only with what is in it, so a steady frame allocates nothing. A hire is checked by the
    /// simulation's own <see cref="HireRule"/>, so the window offers only what the simulation takes (decision 52). On
    /// Looks only (decision 53) it lists the living characters in the hub in the roster's order, listed again only when the
    /// roster changed, and reads their looks and equipment only from the chunks whose <see cref="Appearance"/> or
    /// <see cref="EquipmentSlot"/> changed since its last read (the village walkers' precedent).
    /// </summary>
    public sealed class TavernReader
    {
        private const string LevelOne = ", level 1";

        private readonly RosterReader _roster;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly EntityQuery _economy;
        private readonly EntityQuery _leveling;
        private readonly EntityQuery _statRules;
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _characters;
        private readonly List<HubCharacter> _hub = new List<HubCharacter>();
        private readonly Dictionary<Entity, HubCharacter> _byCharacter = new Dictionary<Entity, HubCharacter>();
        private readonly List<Entity> _gone = new List<Entity>();
        private readonly List<RosterCharacter> _living = new List<RosterCharacter>();
        private BlobAssetReference<ContentBlob> _readContent;
        // The classes' numbers are by these.
        private StatRules _readRules;
        private uint _rosterVersion;
        private bool _isListed;
        private uint _seen;
        private uint _lookVersion;

        /// <param name="content">Of ContentDatabase.</param>
        /// <param name="economy">Of <see cref="EconomyRules"/>.</param>
        /// <param name="leveling">Of <see cref="LevelingRules"/>.</param>
        /// <param name="statRules">Of <see cref="StatRules"/>.</param>
        /// <param name="characters">Of Character, Appearance and EquipmentSlot, read-only.</param>
        public TavernReader(World world, RosterReader roster, ContentAssetIndex assets, EntityQuery content, EntityQuery economy, EntityQuery leveling, EntityQuery statRules, EntityQuery characters)
        {
            _entityManager = world.EntityManager;
            _characters = characters;
            _roster = roster;
            _assets = assets;
            _content = content;
            _economy = economy;
            _leveling = leveling;
            _statRules = statRules;
        }

        /// <summary>With queries of its own, for one reader a game (a new game's); they are owned by the world and disposed with it.</summary>
        public TavernReader(World world, RosterReader roster, ContentAssetIndex assets)
            : this(
                world,
                roster,
                assets,
                world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>()),
                world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EconomyRules>()),
                world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<LevelingRules>()),
                world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<StatRules>()),
                world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>(), ComponentType.ReadOnly<Appearance>(), ComponentType.ReadOnly<EquipmentSlot>()))
        {
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<TavernSnapshot> Snapshot { get; } = new ObservableData<TavernSnapshot>(new TavernSnapshot());

        /// <summary>The content's look options, copied with the classes.</summary>
        public LookOptions Options { get; } = new LookOptions();

        /// <summary>The living characters in the hub, in the roster's order, as last read by <see cref="ReadHub"/>.</summary>
        public IReadOnlyList<HubCharacter> Hub => _hub;

        /// <summary>Grows when the list or a character in it changed.</summary>
        public uint HubVersion { get; private set; }

        /// <summary>Whether the content has been read: before it, no class is listed and nothing can be hired.</summary>
        public bool HasContent => _readContent.IsCreated;

        /// <summary>The classes and the options when the content changed, the classes when the stat rules did too, the rules and the roster's count and wallet when they did.</summary>
        public void Read()
        {
            var snapshot = Snapshot.Value;
            bool isChanged = false;
            if (_content.TryGetSingleton<ContentDatabase>(out var content) && content.Blob.IsCreated
                && _leveling.TryGetSingleton<LevelingRules>(out var leveling)
                && _statRules.TryGetSingleton<StatRules>(out var statRules)
                && (content.Blob != _readContent || !statRules.Equals(_readRules)))
            {
                if (content.Blob != _readContent)
                {
                    _readContent = content.Blob;
                    Options.Read(ref content.Blob.Value.Appearance);
                }

                _readRules = statRules;
                ReadClasses(ref content.Blob.Value, leveling, statRules);
                isChanged = true;
            }

            if (_economy.TryGetSingleton<EconomyRules>(out var economy) && (!snapshot.HasEconomy || !economy.Equals(snapshot.Economy)))
            {
                snapshot.Economy = economy;
                snapshot.HasEconomy = true;
                isChanged = true;
            }

            var roster = _roster.Snapshot.Value;
            if (roster.CharacterCount != snapshot.CharacterCount || roster.CharacterLimit != snapshot.CharacterLimit || roster.HiredCount != snapshot.HiredCount
                || roster.Gold != snapshot.Gold || roster.FreeHires != snapshot.FreeHires)
            {
                snapshot.CharacterCount = roster.CharacterCount;
                snapshot.CharacterLimit = roster.CharacterLimit;
                snapshot.HiredCount = roster.HiredCount;
                snapshot.Gold = roster.Gold;
                snapshot.FreeHires = roster.FreeHires;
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

            var wallet = new PlayerWallet { Gold = snapshot.Gold, FreeHires = snapshot.FreeHires, HiredCount = snapshot.HiredCount };
            return new HireRule(snapshot.CharacterLimit).Check(name, classId, true, look, ref _readContent.Value, snapshot.Economy, snapshot.CharacterCount, wallet, out _);
        }

        /// <summary>A random valid look from a seed, as the content's options roll one; the default look before the content is read.</summary>
        public Appearance Roll(uint seed)
        {
            return HasContent ? _readContent.Value.Appearance.Roll(seed) : default;
        }

        /// <summary>A random valid look with this body from a seed (a hired character's: its body never changes); the default look before the content is read.</summary>
        public Appearance Roll(uint seed, BodyType body)
        {
            return HasContent ? _readContent.Value.Appearance.Roll(seed, body) : default;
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

        /// <summary>Looks' read: the hub's characters listed again when the roster changed, their looks and equipment where their chunks changed.</summary>
        public void ReadHub()
        {
            var roster = _roster.Snapshot;
            if (!_isListed || roster.Version != _rosterVersion)
            {
                _isListed = true;
                _rosterVersion = roster.Version;
                List(roster.Value);
            }

            ReadLooks();
        }

        /// <summary>A character's look now, read-only; false for one that is gone or has none.</summary>
        public bool TryLookOf(Entity character, out Appearance look)
        {
            bool has = _entityManager.Exists(character) && _entityManager.HasComponent<Appearance>(character);
            look = has ? _entityManager.GetComponentData<Appearance>(character) : default;
            return has;
        }

        /// <summary>The roster's living characters in the hub, each kept from the last listing when it was there.</summary>
        private void List(RosterSnapshot roster)
        {
            _seen++;
            int count = 0;
            bool isChanged = false;
            roster.LivingInHub(_living);
            for (int i = 0; i < _living.Count; i++)
            {
                isChanged |= List(_living[i], ref count);
            }

            if (_hub.Count > count)
            {
                _hub.RemoveRange(count, _hub.Count - count);
                isChanged = true;
            }

            foreach (var pair in _byCharacter)
            {
                if (pair.Value.SeenAt != _seen)
                {
                    _gone.Add(pair.Key);
                }
            }

            foreach (var character in _gone)
            {
                _byCharacter.Remove(character);
            }

            _gone.Clear();
            if (isChanged)
            {
                HubVersion++;
            }
        }

        /// <summary>One character at the list's next place, unless it has no look.</summary>
        private bool List(in RosterCharacter member, ref int count)
        {
            bool isChanged = false;
            if (!_byCharacter.TryGetValue(member.Character, out var listed))
            {
                if (!_entityManager.HasComponent<Appearance>(member.Character) || !_entityManager.HasBuffer<EquipmentSlot>(member.Character))
                {
                    return false;
                }

                listed = new HubCharacter(member.Character, default(EquipmentLayout).Count);
                _byCharacter.Add(member.Character, listed);
                Copy(listed, _entityManager.GetComponentData<Appearance>(member.Character), _entityManager.GetBuffer<EquipmentSlot>(member.Character, true));
                isChanged = true;
            }

            listed.SeenAt = _seen;
            if (member.Name != listed.ReadName)
            {
                listed.ReadName = member.Name;
                listed.Name = member.Name.ToString();
                isChanged = true;
            }

            if (!string.Equals(member.ClassName, listed.ReadClassName, System.StringComparison.Ordinal) || member.Level != listed.ReadLevel || member.ClassId != listed.ClassId)
            {
                listed.ReadClassName = member.ClassName;
                listed.ReadLevel = member.Level;
                listed.ClassId = member.ClassId;
                listed.ClassLine = member.DescribeLevelFirst();
                isChanged = true;
            }

            if (isChanged)
            {
                listed.Version++;
            }

            if (count < _hub.Count)
            {
                if (_hub[count] != listed)
                {
                    _hub[count] = listed;
                    isChanged = true;
                }
            }
            else
            {
                _hub.Add(listed);
                isChanged = true;
            }

            count++;
            return isChanged;
        }

        /// <summary>The listed characters' looks and equipment, only in the chunks where either changed since the last read.</summary>
        private void ReadLooks()
        {
            uint lastVersion = _lookVersion;
            _lookVersion = _entityManager.GlobalSystemVersion;
            if (_byCharacter.Count == 0)
            {
                return;
            }

            // Read-only access on the main thread after the simulation: finish any job still writing what is read.
            _characters.CompleteDependency();
            var entityHandle = _entityManager.GetEntityTypeHandle();
            var equipmentHandle = _entityManager.GetBufferTypeHandle<EquipmentSlot>(true);
            var appearanceHandle = _entityManager.GetComponentTypeHandle<Appearance>(true);
            using var chunks = _characters.ToArchetypeChunkArray(Allocator.Temp);
            bool isChanged = false;
            foreach (var chunk in chunks)
            {
                // Whole-chunk granularity: true when any system wrote (or could write) them since the last read.
                if (!chunk.DidChange(ref equipmentHandle, lastVersion) && !chunk.DidChange(ref appearanceHandle, lastVersion))
                {
                    continue;
                }

                var entities = chunk.GetNativeArray(entityHandle);
                var appearances = chunk.GetNativeArray(ref appearanceHandle);
                var equipment = chunk.GetBufferAccessorRO(ref equipmentHandle);
                for (int i = 0; i < chunk.Count; i++)
                {
                    if (_byCharacter.TryGetValue(entities[i], out var listed) && Copy(listed, appearances[i], equipment[i]))
                    {
                        listed.Version++;
                        isChanged = true;
                    }
                }
            }

            if (isChanged)
            {
                HubVersion++;
            }
        }

        /// <summary>Whether the look or what is worn differed from what was kept.</summary>
        private bool Copy(HubCharacter listed, in Appearance look, DynamicBuffer<EquipmentSlot> worn)
        {
            bool isChanged = !listed.Look.Equals(look);
            listed.Look = look;
            var slots = listed.WornSlots;
            for (int i = 0; i < slots.Length; i++)
            {
                var slot = i < worn.Length ? worn[i] : default;
                if (slot.Kind != slots[i].Kind || slot.ItemId != slots[i].ItemId)
                {
                    slots[i] = slot;
                    isChanged = true;
                }
            }

            return isChanged;
        }

        private void ReadClasses(ref ContentBlob content, in LevelingRules leveling, in StatRules statRules)
        {
            var classes = Snapshot.Value.ClassList;
            classes.Clear();
            var layout = default(EquipmentLayout);
            int helmet = layout.SlotOf(EquipmentSlotKind.Helmet);
            var worn = new NativeArray<EquipmentSlot>(layout.Count, Allocator.Temp);
            foreach (var id in _assets.ClassIds)
            {
                int index = content.FindClass(id);
                if (index < 0)
                {
                    continue;
                }

                ref var entry = ref content.Classes[index];
                var hire = new HireStats(ref entry, ref content, leveling, statRules);
                var stats = new ShownStats(hire.Final, hire.BaseStats);
                var wearing = new List<string>(entry.StartingGear.Length);
                for (int g = 0; g < entry.StartingGear.Length; g++)
                {
                    wearing.Add(_assets.ItemName(entry.StartingGear[g].ItemId));
                }

                default(StartingGear).Wear(ref entry, worn);
                var user = new SkillUser(default(SkillRequirements).GearOf(worn, ref content), hire.Final.ShotRange, default);
                var skills = new List<ContentId>(entry.SkillIds.Length);
                for (int k = 0; k < entry.SkillIds.Length; k++)
                {
                    if (entry.SkillIds[k] != entry.BasicAttackSkillId)
                    {
                        skills.Add(entry.SkillIds[k]);
                    }
                }

                var equipment = worn.ToArray();
                // A helmet or a hood hides the hair, and the hair is what the editor changes (decision 46).
                equipment[helmet].ItemId = default;
                string name = _assets.ClassName(id);
                classes.Add(new ClassFacts(id, name, _assets.ClassIcon(id), entry.IsStarter, name + LevelOne, stats, wearing, equipment, _assets.ClassLines(id), skills, user));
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
