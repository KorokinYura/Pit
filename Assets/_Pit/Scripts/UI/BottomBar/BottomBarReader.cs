using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Roster;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.UI.Common;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// Reads the selected character into the bar's snapshot: read-only, with no allocation once warm. It is asked every frame
    /// and walks only when the roster did (a new tick, the first time, the save's load: <see cref="RosterReader.HasWalked"/>)
    /// or another character is selected, which needs no tick. While the baked content is missing it keeps the last snapshot
    /// and any walk due stays owed until it is back; its return alone makes none due.
    /// </summary>
    public sealed class BottomBarReader
    {
        private readonly EntityManager _entityManager;
        private readonly Selection _selection;
        private readonly SlotLooks _looks;
        // Only for the names upgrades give.
        private readonly ContentAssetIndex _assets;
        private readonly RosterReader _roster;
        private readonly CharacterHealth _health;
        private readonly CharacterMana _mana;
        private readonly EntityQuery _clock;
        private readonly EntityQuery _content;
        private readonly EntityQuery _rules;
        private readonly EntityQuery _config;
        // A walk is owed: the first one, and a roster walk or another selection since the last one (missing content keeps it owed).
        private bool _isWalkDue = true;
        private Entity _readCharacter;
        // Filled at every walk; changes places with the shown one when it differs.
        private BottomBarSnapshot _next = new BottomBarSnapshot();

        public BottomBarReader(World world, Selection selection, SlotLooks looks, ContentAssetIndex assets, RosterReader roster, CharacterHealth health, CharacterMana mana)
        {
            _entityManager = world.EntityManager;
            _selection = selection;
            _looks = looks;
            _assets = assets;
            _roster = roster;
            _health = health;
            _mana = mana;
            // Owned by the world and disposed with it.
            _clock = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rules = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
            _config = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
        }

        public ObservableData<BottomBarSnapshot> Snapshot { get; } = new ObservableData<BottomBarSnapshot>(new BottomBarSnapshot());

        /// <summary>Whether the last <see cref="Read"/> walked: what <see cref="TryReadItem"/> says may have changed with it.</summary>
        public bool HasWalked { get; private set; }

        /// <summary>Call after <see cref="RosterReader.Read"/> of the same frame.</summary>
        public void Read()
        {
            HasWalked = false;
            var character = _selection.Selected;
            _isWalkDue |= _roster.HasWalked || character != _readCharacter;
            if (!_isWalkDue)
            {
                return;
            }

            _next.Clear();
            if (IsReadable(character))
            {
                if (!TryReadOwner(character, out var owner))
                {
                    return;
                }

                Fill(character, owner);
            }

            HasWalked = true;
            _isWalkDue = false;
            _readCharacter = character;
            if (_next.IsSameAs(Snapshot.Value))
            {
                return;
            }

            var previous = Snapshot.Value;
            Snapshot.Set(_next);
            _next = previous;
        }

        /// <summary>
        /// One consumable as a slot of this character's bar would show it, on the bar or not, for a use from the bag; read now, whoever
        /// is selected. False when the character or the baked content is missing.
        /// </summary>
        public bool TryReadItem(Entity character, ContentId itemId, out BottomBarSlot slot)
        {
            slot = default;
            if (!IsReadable(character) || !TryReadOwner(character, out var owner))
            {
                return false;
            }

            slot = ReadSlot(new SkillBarSlot { ItemId = itemId }, owner);
            return true;
        }

        /// <summary>Whether it still exists and has everything the bar shows.</summary>
        private bool IsReadable(Entity character)
        {
            return _entityManager.Exists(character)
                && _entityManager.HasComponent<PersistentId>(character)
                && _entityManager.HasComponent<CharacterName>(character)
                && _entityManager.HasComponent<FinalStats>(character)
                && _entityManager.HasComponent<Control>(character)
                && _entityManager.HasBuffer<SkillBarSlot>(character)
                && _entityManager.HasBuffer<SkillCooldown>(character)
                && _entityManager.HasBuffer<InventorySlot>(character)
                && _entityManager.HasBuffer<KnownSkill>(character)
                && _entityManager.HasBuffer<ActiveToggle>(character);
        }

        /// <summary>What a readable character's slots are read from; false while the baked content is missing.</summary>
        private bool TryReadOwner(Entity character, out SlotOwner owner)
        {
            owner = default;
            if (!_clock.TryGetSingleton<SimClock>(out var clock)
                || !_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_rules.TryGetSingleton<CombatRules>(out var rules)
                || !_config.TryGetSingleton<SimConfig>(out var config))
            {
                return false;
            }

            owner.Tick = clock.Tick;
            owner.TicksPerSecond = config.TicksPerSecond;
            owner.Content = content.Blob;
            owner.Rules = rules;
            owner.Stats = _entityManager.GetComponentData<FinalStats>(character).Value;
            (owner.Health, owner.MaxHealth, owner.IsFallen) = _health.Read(character);
            (owner.Mana, owner.MaxMana) = _mana.Read(character);
            owner.IsStunned = default(SkillUseCheck).IsStunned(_entityManager, character);
            owner.User = default(SkillUseCheck).UserOf(_entityManager, character, _assets, ref content.Blob.Value);
            owner.Cooldowns = new SkillCooldownEditor(_entityManager.GetBuffer<SkillCooldown>(character, true));
            owner.Inventory = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(character, true), content.Blob);
            owner.Known = _entityManager.GetBuffer<KnownSkill>(character, true);
            owner.SwitchedOn = _entityManager.GetBuffer<ActiveToggle>(character, true);
            return true;
        }

        private void Fill(Entity character, in SlotOwner owner)
        {
            _next.Character = character;
            _next.Id = _entityManager.GetComponentData<PersistentId>(character).Value;
            _next.Name = _entityManager.GetComponentData<CharacterName>(character).Value;
            (_next.Health, _next.MaxHealth) = (owner.Health, owner.MaxHealth);
            (_next.Mana, _next.MaxMana) = (owner.Mana, owner.MaxMana);
            if (_roster.Snapshot.Value.TryFindCharacter(character, out var listed))
            {
                _next.Level = listed.Level;
                _next.Xp = listed.Xp;
                _next.XpToNext = listed.XpToNext;
            }

            _next.Mode = _entityManager.GetComponentData<Control>(character).Mode;
            _next.User = owner.User;
            foreach (var slot in _entityManager.GetBuffer<SkillBarSlot>(character, true))
            {
                _next.Slots.Add(ReadSlot(slot, owner));
            }
        }

        private BottomBarSlot ReadSlot(in SkillBarSlot slot, in SlotOwner owner)
        {
            ref var content = ref owner.Content.Value;
            bool isItem = !slot.ItemId.IsNone;
            int count = isItem ? owner.Inventory.CountOf(slot.ItemId) : 0;
            var usedSkill = content.UsedSkill(slot.SkillId, slot.ItemId);
            int skill = usedSkill.IsNone ? -1 : content.FindSkill(usedSkill);
            int level = LevelOf(skill, isItem, owner.Known, owner.Content);
            float cooldownLeft = CooldownLeft(usedSkill, skill, level, owner.Cooldowns, owner.Tick, owner.Content, owner.Rules, owner.Stats);
            var availability = default(SkillUseCheck).Check(ref content, usedSkill, level, slot.ItemId, count, owner.User.Gear, owner.Mana);
            bool isHeld = default(SkillUseCheck).IsHeldByStun(ref content, usedSkill, owner.IsStunned);
            return new BottomBarSlot(slot.SkillId, slot.ItemId, slot.IsLooped, _looks.RoleOf(slot.SkillId), cooldownLeft, SecondsLeft(usedSkill, owner.Cooldowns, owner.Tick, owner.TicksPerSecond), count, availability, isHeld, level, ToggleOf(skill, owner.SwitchedOn, owner.IsFallen, ref content));
        }

        /// <summary>
        /// A switched-on toggle of a dead character reads as on, though one that slept at the fall still sleeps in the simulation
        /// (ActiveToggle.IsAsleep): no mana would wake it while the character lies. In the hub none sleeps.
        /// </summary>
        /// <param name="skill">The slot's skill's index in the content; -1 for none.</param>
        private ToggleState ToggleOf(int skill, DynamicBuffer<ActiveToggle> switchedOn, bool isFallen, ref ContentBlob content)
        {
            if (skill < 0 || !content.Skills[skill].IsToggle)
            {
                return ToggleState.None;
            }

            int entry = new ActiveToggleEditor(switchedOn).IndexOf(content.Skills[skill].Id);
            if (entry < 0)
            {
                return ToggleState.Off;
            }

            return switchedOn[entry].IsAsleep && !isFallen ? ToggleState.Asleep : ToggleState.On;
        }

        private int SecondsLeft(ContentId skillId, SkillCooldownEditor cooldowns, uint tick, int ticksPerSecond)
        {
            uint readyTick = cooldowns.GetReadyTick(skillId);
            return readyTick > tick ? (int)math.ceil((float)(readyTick - tick) / ticksPerSecond) : 0;
        }

        /// <summary>
        /// The level of the slot's skill, for its tooltip and cooldown: a skill's at the level the character knows it at; a
        /// consumable's use skill's only level (1: its EffectPriority is a priority among exclusive effects, not a skill
        /// level); 0 for none.
        /// </summary>
        private int LevelOf(int skill, bool isItem, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            if (skill < 0)
            {
                return 0;
            }

            // Never the basic attack: it can't be put on the bar.
            return isItem ? 1 : default(KnownLevels).LevelIn(known, ref content.Value.Skills[skill]);
        }

        /// <summary>The share of the cooldown left, of the cooldown at the level the use counts at.</summary>
        /// <param name="skill">The used skill's index in the content; -1 for none.</param>
        private float CooldownLeft(ContentId skillId, int skill, int level, SkillCooldownEditor cooldowns, uint tick, BlobAssetReference<ContentBlob> content, in CombatRules rules, in StatBlock stats)
        {
            uint readyTick = cooldowns.GetReadyTick(skillId);
            if (skill < 0 || readyTick <= tick)
            {
                return 0f;
            }

            ref var used = ref content.Value.Skills[skill];
            int length = rules.CalculateCooldownTicks(used.AtLevel(level).CooldownTicks, false, stats.AttackSpeed);
            return length > 0 ? math.saturate((float)(readyTick - tick) / length) : 0f;
        }

        /// <summary>What every slot of one character is read from: once per character, not per slot.</summary>
        private struct SlotOwner
        {
            public uint Tick;
            public int TicksPerSecond;
            public BlobAssetReference<ContentBlob> Content;
            public CombatRules Rules;
            public StatBlock Stats;
            public int Health;
            public int MaxHealth;
            public bool IsFallen;
            public int Mana;
            public int MaxMana;
            public bool IsStunned;
            public SkillUser User;
            public SkillCooldownEditor Cooldowns;
            public InventoryEditor Inventory;
            public DynamicBuffer<KnownSkill> Known;
            public DynamicBuffer<ActiveToggle> SwitchedOn;
        }
    }
}
