using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Input;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.UI.Common;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.UI.BottomBar
{
    /// <summary>
    /// Reads the selected character into the bar's snapshot once per frame: read-only, with no allocation once warm.
    /// While the baked content is missing it keeps the last snapshot.
    /// </summary>
    public sealed class BottomBarReader
    {
        private readonly EntityManager _entityManager;
        private readonly Selection _selection;
        private readonly CharacterOrders _orders;
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _clock;
        private readonly EntityQuery _content;
        private readonly EntityQuery _rules;
        // Filled every frame; changes places with the shown one when it differs.
        private BottomBarSnapshot _next = new BottomBarSnapshot();

        public BottomBarReader(World world, Selection selection, CharacterOrders orders, ContentAssetIndex assets)
        {
            _entityManager = world.EntityManager;
            _selection = selection;
            _orders = orders;
            _assets = assets;
            // Owned by the world and disposed with it.
            _clock = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            _rules = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<CombatRules>());
        }

        public ObservableData<BottomBarSnapshot> Snapshot { get; } = new ObservableData<BottomBarSnapshot>(new BottomBarSnapshot());

        public void Read()
        {
            _next.Clear();
            var character = _selection.Selected;
            if (IsReadable(character))
            {
                if (!_clock.TryGetSingleton<SimClock>(out var clock)
                    || !_content.TryGetSingleton<ContentDatabase>(out var content)
                    || !_rules.TryGetSingleton<CombatRules>(out var rules))
                {
                    return;
                }

                Fill(character, clock.Tick, content.Blob, rules);
            }

            if (_next.IsSameAs(Snapshot.Value))
            {
                return;
            }

            var previous = Snapshot.Value;
            Snapshot.Set(_next);
            _next = previous;
        }

        /// <summary>Whether it still exists and has everything the bar shows.</summary>
        private bool IsReadable(Entity character)
        {
            return _entityManager.Exists(character)
                && _entityManager.HasComponent<PersistentId>(character)
                && _entityManager.HasComponent<CharacterName>(character)
                && _entityManager.HasComponent<Health>(character)
                && _entityManager.HasComponent<FinalStats>(character)
                && _entityManager.HasComponent<Control>(character)
                && _entityManager.HasBuffer<SkillBarSlot>(character)
                && _entityManager.HasBuffer<SkillCooldown>(character)
                && _entityManager.HasBuffer<InventorySlot>(character);
        }

        private void Fill(Entity character, uint tick, BlobAssetReference<ContentBlob> content, in CombatRules rules)
        {
            var stats = _entityManager.GetComponentData<FinalStats>(character).Value;
            _next.Character = character;
            _next.Id = _entityManager.GetComponentData<PersistentId>(character).Value;
            _next.Name = _entityManager.GetComponentData<CharacterName>(character).Value;
            _next.Health = _entityManager.GetComponentData<Health>(character).Current;
            _next.MaxHealth = stats.MaxHp;
            _next.Mode = _entityManager.GetComponentData<Control>(character).Mode;

            bool takesOrders = _orders.TakesOrders(character);
            var bar = _entityManager.GetBuffer<SkillBarSlot>(character, true);
            var cooldowns = new SkillCooldownEditor(_entityManager.GetBuffer<SkillCooldown>(character, true));
            var inventory = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(character, true), content);
            for (int i = 0; i < bar.Length; i++)
            {
                var slot = bar[i];
                bool isItem = !slot.ItemId.IsNone;
                int count = isItem ? inventory.CountOf(slot.ItemId) : 0;
                bool isUsable = takesOrders && (isItem ? count > 0 : !slot.SkillId.IsNone);
                var usedSkill = isItem ? UseSkillOf(slot.ItemId, content) : slot.SkillId;
                float cooldownLeft = CooldownLeft(usedSkill, cooldowns, tick, content, rules, stats);
                _next.Slots.Add(new BottomBarSlot(slot.SkillId, slot.ItemId, slot.IsLooped, RoleOf(slot.SkillId), cooldownLeft, count, isUsable));
            }
        }

        private ContentId UseSkillOf(ContentId itemId, BlobAssetReference<ContentBlob> content)
        {
            int item = content.Value.FindItem(itemId);
            return item >= 0 ? content.Value.Items[item].UseSkillId : default;
        }

        private float CooldownLeft(ContentId skillId, SkillCooldownEditor cooldowns, uint tick, BlobAssetReference<ContentBlob> content, in CombatRules rules, in StatBlock stats)
        {
            uint readyTick = cooldowns.GetReadyTick(skillId);
            int skill = readyTick > tick ? content.Value.FindSkill(skillId) : -1;
            if (skill < 0)
            {
                return 0f;
            }

            // Never the basic attack: it can't be put on the bar.
            int length = rules.CalculateCooldownTicks(content.Value.Skills[skill].CooldownTicks, false, stats.AttackSpeed);
            return length > 0 ? math.saturate((float)(readyTick - tick) / length) : 0f;
        }

        private SkillRole RoleOf(ContentId skillId)
        {
            if (!_assets.TryGetSkill(skillId, out var skill))
            {
                return SkillRole.None;
            }

            if (skill.IsPassive)
            {
                return SkillRole.Passive;
            }

            return skill.Target switch
            {
                SkillTarget.Enemy => SkillRole.Attack,
                SkillTarget.Ally => SkillRole.Support,
                _ => SkillRole.Buff,
            };
        }
    }
}
