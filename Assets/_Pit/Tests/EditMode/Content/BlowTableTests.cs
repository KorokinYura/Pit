using System.Globalization;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped numbers side by side: a new hire of every class in its starting gear, at levels 1 and 10, trades basic attacks
    /// with a rat, a wolf, a looter, a bandit and the rat king, by the shipped config, without spread and crits. The table is printed into the test's output.
    /// </summary>
    public sealed class BlowTableTests
    {
        private const int Starter = 1;
        private const int Grown = 10;

        /// <summary>
        /// In starting gear only: a blow of MinDamage alone would mean that neither attack nor defense matters in that fight. Better
        /// gear may still bring a weak enemy's blow down to it.
        /// </summary>
        [Test]
        public void NewHires_InStartingGear_NoBlowIsMinDamageAlone()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>(), decisions: false, ticks: 1);
            sim.Gold = 1_000_000;
            // The first hire has to be of a starter class.
            sim.Hire("starter", "warrior");
            var skillKeys = new ShippedContent().LoadCatalog().Assets.OfType<SkillAsset>().Select(skill => skill.name).ToArray();
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            var table = new StringBuilder();
            table.AppendLine("In starting gear no blow is the lowest possible damage (1 point).").AppendLine();

            foreach (string enemyKey in new[] { "rat", "wolf", "looter", "bandit", "rat_king" })
            {
                table.AppendLine($"## Against a {enemyKey}").AppendLine();
                table.AppendLine("| Class | Level | Attack | Magic attack | Defense | Magic defense | Max health | Basic attack | Its damage | Blows to kill | Seconds to kill | Enemy's damage | Share of max health |");
                table.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|---|");
                for (int i = 0; i < content.Classes.Length; i++)
                {
                    foreach (int level in new[] { Starter, Grown })
                    {
                        AppendRow(table, sim, ref content, enemyKey, content.Classes[i].Key.ToString(), level, skillKeys);
                    }
                }

                table.AppendLine();
            }

            TestContext.WriteLine(table.ToString());
            Assert.That(table.ToString(), Does.Contain("| guardian | 1 |").And.Contain("| guardian | 10 |"), "the tank too");
        }

        /// <summary>
        /// The warrior's blows with a weapon they need, each by itself: a grown warrior's damage to a bandit with one use, all its
        /// hits together, on every level of the blow. The percents are the trial numbers.
        /// </summary>
        [Test]
        public void WarriorsBlows_EveryLevel()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1);
            var hero = sim.Hire("hero", "warrior");
            sim.SetLevel(hero, Grown);
            var bandit = sim.SpawnEnemy("bandit", "field", new float2(5f, 5f));
            var table = new StringBuilder();
            table.AppendLine("| Blow | With | Percent a hit, by level | Damage of a use, by level |").AppendLine("|---|---|---|---|");
            foreach (var (blow, weapon, percents) in new[]
                     {
                         ("double_strike", "militia_sword", new[] { 100, 120, 140 }),
                         ("cleave", "militia_axe", new[] { 100, 115, 130 }),
                         ("rend", "militia_axe", new[] { 70, 77, 84 }),
                         ("whirlwind", "militia_great_axe", new[] { 250, 285, 320, 360, 400 }),
                         ("blade_storm", "militia_greatsword", new[] { 80, 95, 110 }),
                         ("charge", "militia_greatsword", new[] { 100, 100, 100 }),
                     })
            {
                sim.Equip(hero, weapon, 0);
                sim.Tick(2);
                var rules = sim.GetSingleton<CombatRules>();
                var user = sim.EntityManager.GetComponentData<FinalStats>(hero).Value;
                var target = sim.EntityManager.GetComponentData<FinalStats>(bandit).Value;
                ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
                int index = content.FindSkill(new ContentId(blow));
                Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{blow} ships");
                ref var skill = ref content.Skills[index];
                var shipped = new int[skill.MaxLevel];
                var damage = new string[skill.MaxLevel];
                for (int level = 1; level <= skill.MaxLevel; level++)
                {
                    shipped[level - 1] = skill.AtLevel(level).DamagePercent;
                    damage[level - 1] = Points(skill.HitCount * rules.CalculateDamage(user.Attack, shipped[level - 1], target.Defense, user.MagicAttack, 0, target.MagicDefense));
                }

                table.AppendLine(RowOf(blow, weapon, string.Join(", ", shipped), string.Join(", ", damage)));
                Assert.That(shipped, Is.EqualTo(percents), blow);
                Assert.That(sim.AreRequirementsMet(hero, blow), Is.True, $"{blow} with {weapon}");
            }

            TestContext.WriteLine(table.ToString());
        }

        private void AppendRow(StringBuilder table, SimTestWorld sim, ref ContentBlob content, string enemyKey, string classKey, int level, string[] skillKeys)
        {
            string name = $"{enemyKey} {classKey} {level}";
            var hero = sim.Hire(name, classKey);
            Assert.That(hero, Is.Not.EqualTo(Entity.Null), $"precondition: hired {name}");
            sim.SetLevel(hero, level);
            var enemy = sim.SpawnEnemy(enemyKey, "field", new float2(5f, 5f));
            sim.Tick(2);

            var rules = sim.GetSingleton<CombatRules>();
            var heroStats = sim.EntityManager.GetComponentData<FinalStats>(hero).Value;
            var enemyStats = sim.EntityManager.GetComponentData<FinalStats>(enemy).Value;
            var heroSkillId = default(WeaponAttack).Of(new ContentId(classKey), sim.EntityManager.GetBuffer<EquipmentSlot>(hero), ref content);
            ref var heroSkill = ref content.Skills[content.FindSkill(heroSkillId)];
            ref var enemySkill = ref content.Skills[content.FindSkill(content.Enemies[content.FindEnemy(new ContentId(enemyKey))].BasicAttackSkillId)];

            int dealt = DamageOf(rules, heroStats, enemyStats, ref heroSkill);
            int taken = DamageOf(rules, enemyStats, heroStats, ref enemySkill);
            int blows = (enemyStats.MaxHp + dealt - 1) / dealt;
            int cooldown = rules.CalculateCooldownTicks(heroSkill.AtLevel(1).CooldownTicks, true, heroStats.AttackSpeed);
            int impact = rules.CalculateImpactTicks(heroSkill.ImpactTicks, rules.SwingSpeedOf(heroStats, true, heroSkill.Kind));
            // The next swing starts once both the cooldown and the swing before it are over.
            float seconds = (((blows - 1) * math.max(cooldown, impact)) + impact) / (float)sim.GetSingleton<SimConfig>().TicksPerSecond;
            string basicAttack = skillKeys.Single(key => new ContentId(key) == heroSkillId);
            table.AppendLine(RowOf(classKey, level.ToString(), Points(heroStats.Attack), Points(heroStats.MagicAttack), Points(heroStats.Defense), Points(heroStats.MagicDefense), Points(heroStats.MaxHp), basicAttack, Points(dealt), blows.ToString(), Rounded(seconds), Points(taken), Rounded(100f * taken / heroStats.MaxHp) + "%"));

            Assert.That(dealt, Is.GreaterThan(rules.MinDamage), $"{name}: its blow");
            Assert.That(taken, Is.GreaterThan(rules.MinDamage), $"{name}: the blow it takes");
            sim.EntityManager.DestroyEntity(enemy);
        }

        /// <summary>A basic attack's hit without spread and crit, as the simulation sums it.</summary>
        private int DamageOf(in CombatRules rules, in StatBlock user, in StatBlock target, ref SkillBlob skill)
        {
            ref var level = ref skill.AtLevel(1);
            int magicPercent = level.MagicDamagePercent + (skill.IsShot ? user.ShotMagic : 0);
            int damage = rules.CalculateDamage(user.Attack, level.DamagePercent, target.Defense, user.MagicAttack, magicPercent, target.MagicDefense);
            return rules.ApplyDamageDealt(damage, user.DamageDealt);
        }

        private string RowOf(params string[] cells)
        {
            return $"| {string.Join(" | ", cells)} |";
        }

        private string Points(int hundredths)
        {
            return (hundredths / (float)StatRules.Point).ToString("0.##", CultureInfo.InvariantCulture);
        }

        private string Rounded(float value)
        {
            return value.ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}
