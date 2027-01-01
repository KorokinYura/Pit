using System.Collections.Generic;
using System.Linq;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// The health and the mana of a <see cref="CrowdRun"/>'s single group of Clerics, set before every tick, so that each search
    /// of theirs goes on for a whole <see cref="Stage"/> whatever the heals and the gifts restore. Everyone else is at full health
    /// and mana, so no caster ever waits for mana and none below its own threshold keeps its gift. Counts what landed.
    /// </summary>
    public sealed class CrowdCare
    {
        /// <summary>What the group is short of, in the order the measured ticks go through them.</summary>
        public enum Stage
        {
            /// <summary>Mana, but only those who know the gift themselves: every giver looks at all members in every tick and finds nobody.</summary>
            KnowersLow,
            /// <summary>Mana, those who don't know the gift: gifts land.</summary>
            OthersLow,
            /// <summary>One member's health: Group heal asks for two, so every caster looks at all members and doesn't cast.</summary>
            OneWounded,
            /// <summary>Everyone's health: every caster's Group heal lands on all in its range.</summary>
            ManyWounded,
        }

        public const int StageTicks = CrowdRun.MeasuredTicks / StageCount;
        private const int StageCount = 4;
        /// <summary>The first members of the group, who don't know the gift of mana.</summary>
        private const int OtherCount = 5;
        /// <summary>The members after them, who know it and are short of mana first.</summary>
        private const int LowKnowerCount = 10;
        /// <summary>Of the maximum; below both default thresholds.</summary>
        private const int LowPercent = 10;
        /// <summary>How long one member is the wounded one, so that not all of the casters' single heals land on the same: twice a Heal's cast, or none would land before the next.</summary>
        private const int WoundedTicks = 30;
        /// <summary>Instead of the shipped five minutes: cast in the warm-up, both run out once in the measured ticks, and every free caster casts them again.</summary>
        private const int BlessingTicks = 350;

        private readonly ContentId _gift = new ContentId(HealerContent.ManaTransfer);
        private readonly ContentId _groupHeal = new ContentId(HealerContent.GroupHeal);
        private readonly ContentId _warBlessing = new ContentId(HealerContent.WarBlessingEffect);
        private readonly ContentId _guardBlessing = new ContentId(HealerContent.GuardBlessingEffect);

        /// <summary>The gifts of mana that landed in each tick.</summary>
        public List<int> Gifts { get; } = new List<int>();

        /// <summary>The Group heals that landed in each tick, one a caster.</summary>
        public List<int> GroupHeals { get; } = new List<int>();

        /// <summary>
        /// The heals of every kind that restored something in each tick. While all are wounded that is every HealRequest of the tick;
        /// the requests themselves are gone when it ends.
        /// </summary>
        public List<int> Heals { get; } = new List<int>();

        /// <summary>Those of them that were healing over time.</summary>
        public List<int> HealsOverTime { get; } = new List<int>();

        /// <summary>The members who got the Blessing of war in each tick.</summary>
        public List<int> WarBlessings { get; } = new List<int>();

        public List<int> GuardBlessings { get; } = new List<int>();

        /// <summary>The members after each tick who are free to act and have the gift ready and mana to give.</summary>
        public List<int> ReadyGivers { get; } = new List<int>();

        /// <summary>The members after each tick who are free to act and have Group heal ready.</summary>
        public List<int> ReadyHealers { get; } = new List<int>();

        /// <summary>Whether the group's member of this index has the skill: all have every one but the gift of mana.</summary>
        public bool Knows(int member, string skill) => skill != HealerContent.ManaTransfer || member >= OtherCount;

        /// <summary>A measured tick's stage.</summary>
        public Stage StageOf(int tick) => (Stage)(tick / StageTicks);

        /// <summary>The measured ticks of a stage.</summary>
        public int[] TicksOf(Stage stage) => Enumerable.Range((int)stage * StageTicks, StageTicks).ToArray();

        /// <summary>Call it once the shipped skills are in the content.</summary>
        public void AddContent(ContentDefinitions content)
        {
            foreach (string blessing in new[] { HealerContent.WarBlessingEffect, HealerContent.GuardBlessingEffect })
            {
                content.Effects.Find(effect => effect.Key == blessing).DurationTicks = BlessingTicks;
            }
        }

        /// <summary>Before a tick; the ticks before the first measured one, below 0, are of its stage.</summary>
        public void Set(SimTestWorld sim, Entity[] members, int tick)
        {
            var stage = StageOf(math.max(tick, 0));
            int wounded = math.max(tick, 0) / WoundedTicks % members.Length;
            for (int i = 0; i < members.Length; i++)
            {
                // Before the group has come to the location.
                if (!sim.EntityManager.HasComponent<LocalTransform>(members[i]))
                {
                    continue;
                }

                bool knowsGift = Knows(i, HealerContent.ManaTransfer);
                bool isLow = stage == Stage.KnowersLow ? knowsGift && i < OtherCount + LowKnowerCount : stage == Stage.OthersLow && !knowsGift;
                bool isWounded = stage == Stage.ManyWounded || (stage == Stage.OneWounded && i == wounded);
                var stats = sim.EntityManager.GetComponentData<FinalStats>(members[i]).Value;
                sim.SetMana(members[i], Share(stats.MaxMana, isLow));
                sim.EntityManager.SetComponentData(members[i], new Health { Current = Share(stats.MaxHp, isWounded) });
            }
        }

        /// <summary>Call it after every measured tick.</summary>
        public void Look(SimTestWorld sim, Entity[] members)
        {
            var heals = sim.Events<HealEvent>().Where(heal => !heal.IsRegeneration).ToArray();
            Heals.Add(heals.Length);
            HealsOverTime.Add(heals.Count(heal => heal.IsOverTime));
            Gifts.Add(sim.Events<ManaEvent>().Count(gift => !gift.IsRegeneration));
            GroupHeals.Add(members.Count(member => LandedGroupHeal(sim, member)));
            WarBlessings.Add(members.Count(member => GotEffect(sim, member, _warBlessing)));
            GuardBlessings.Add(members.Count(member => GotEffect(sim, member, _guardBlessing)));
            ReadyGivers.Add(members.Where((member, i) => Knows(i, HealerContent.ManaTransfer) && IsReady(sim, member, _gift) && !IsLowOnMana(sim, member)).Count());
            ReadyHealers.Add(members.Count(member => IsReady(sim, member, _groupHeal)));
        }

        public string Describe()
        {
            return $"gifts of mana landed {Gifts.Sum()} (most in a tick {Gifts.Max()}), group heals {GroupHeals.Sum()} (most in a tick {GroupHeals.Max()}), heals over time {HealsOverTime.Sum()}, " +
                $"members blessed {WarBlessings.Sum()} (war) and {GuardBlessings.Sum()} (protection); the most heals in one tick {Heals.Max()}, in tick {Heals.IndexOf(Heals.Max())}";
        }

        /// <summary>A stage's times and who searched in it.</summary>
        public string DescribeStage(Stage stage, double[] tickMs)
        {
            int[] ticks = TicksOf(stage);
            int worst = ticks.OrderByDescending(tick => tickMs[tick]).First();
            return $"{stage} (ticks {ticks[0]} to {ticks[^1]}): {ticks.Average(tick => tickMs[tick]):F3} ms per tick (average), worst {tickMs[worst]:F3} ms in tick {worst} ({Heals[worst]} heals, {GroupHeals[worst]} group heals, {WarBlessings[worst] + GuardBlessings[worst]} blessed); " +
                $"gifts {ticks.Sum(tick => Gifts[tick])}, group heals {ticks.Sum(tick => GroupHeals[tick])}, heals {ticks.Sum(tick => Heals[tick])}, members blessed {ticks.Sum(tick => WarBlessings[tick])} (war) and {ticks.Sum(tick => GuardBlessings[tick])} (protection); free members with the gift ready {ticks.Average(tick => ReadyGivers[tick]):F1} a tick, with Group heal ready {ticks.Average(tick => ReadyHealers[tick]):F1}";
        }

        private int Share(int max, bool isLow) => isLow ? max / 100 * LowPercent : max;

        /// <summary>A disabled Swing keeps its last values.</summary>
        private bool LandedGroupHeal(SimTestWorld sim, Entity member)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(member);
            return swing.SkillId == _groupHeal && swing.ImpactTick == sim.CurrentTick;
        }

        private bool GotEffect(SimTestWorld sim, Entity member, ContentId effect)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(member, true).AsNativeArray().Any(held => held.EffectId == effect && held.AppliedTick == sim.CurrentTick);
        }

        private bool IsReady(SimTestWorld sim, Entity member, ContentId skill)
        {
            return !sim.EntityManager.IsComponentEnabled<Swing>(member)
                && new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(member, true)).IsReady(skill, sim.CurrentTick);
        }

        private bool IsLowOnMana(SimTestWorld sim, Entity member)
        {
            return sim.EntityManager.GetComponentData<Mana>(member).Current < sim.EntityManager.GetComponentData<FinalStats>(member).Value.MaxMana / 2;
        }
    }
}
