using System.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class SlotLooksTests
    {
        private readonly ContentId _cry = new ContentId("battle_cry");
        private readonly ContentId _potion = new ContentId("rage_potion");
        private UiStage _stage = null!;
        private ContentAssetIndex _assets = null!;
        private SlotLooks _looks = null!;

        private UiConfig Config => _stage.Config;

        [SetUp]
        public void SetUp()
        {
            _stage = new UiStage();
            _assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            _looks = new SlotLooks(_assets, Config, new KnownRecipes(_stage.World));
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [TestCase("battle_cry", SkillRole.Buff)]
        [TestCase("whirlwind", SkillRole.Attack)]
        [TestCase("blade_storm", SkillRole.Attack)]
        [TestCase("cleave", SkillRole.Attack)]
        [TestCase("double_strike", SkillRole.Attack)]
        [TestCase("taunt", SkillRole.Attack)]
        [TestCase("ice_spikes", SkillRole.Buff)]
        [TestCase("force_wave", SkillRole.Attack)]
        [TestCase("ring_of_frost", SkillRole.Attack)]
        [TestCase("meteor", SkillRole.Attack)]
        [TestCase("charge", SkillRole.Attack)]
        [TestCase("resurrection", SkillRole.Support)]
        [TestCase("no_such_skill", SkillRole.None)]
        public void RoleOf_BySkillsTarget(string skill, SkillRole role)
        {
            Assert.That(_looks.RoleOf(new ContentId(skill)), Is.EqualTo(role));
        }

        [Test]
        public void Skill_OnItsRole_Item_OnItsRarity()
        {
            var skill = _looks.LookOf(_cry, default, count: 2, cooldownLeft: 0.5f, isDimmed: true, isLocked: true);
            Assert.That(skill.Icon, Is.SameAs(_assets.SkillIcon(_cry)));
            Assert.That(skill.Back, Is.EqualTo(Config.SkillRoleColors.Of(SkillRole.Buff)));
            Assert.That((skill.Count, skill.CooldownLeft, skill.IsDimmed, skill.IsLocked), Is.EqualTo((2, 0.5f, true, true)));

            var item = _looks.LookOf(default, _potion);
            Assert.That(_assets.TryGetItem(_potion, out var potion), Is.True);
            Assert.That(item.Icon, Is.SameAs(potion!.Icon));
            Assert.That(item.Back, Is.EqualTo(Config.RarityColors[(int)potion.Rarity / 10]));
            Assert.That((item.Count, item.IsLocked), Is.EqualTo((SlotLook.NoCount, false)));
        }

        [Test]
        public void Empty_DrawsItsSilhouette_LockAndLit_ArePartsOfTheSlot()
        {
            var prefab = Config.BottomBarPrefab.GetComponentInChildren<SlotView>(true);
            var slot = Object.Instantiate(prefab, _stage.Canvas.transform, false);
            slot.Attach(Config);
            var silhouette = _assets.ItemIcon(_potion);

            slot.Show(_looks.Empty());
            Assert.That(slot.Back.color, Is.EqualTo(Config.EmptySlotColor));
            Assert.That(new[] { slot.Icon, slot.Lock, slot.Lit }.Select(part => part.enabled), Has.All.False);
            slot.Show(_looks.Empty(silhouette));
            Assert.That(slot.Icon.enabled, Is.True);
            Assert.That(slot.Icon.sprite, Is.SameAs(silhouette));

            slot.Show(_looks.LookOf(default, _potion, isLocked: true));
            slot.ShowLit(true);
            Assert.That(new[] { slot.Icon, slot.Lock, slot.Lit }.Select(part => part.enabled), Has.All.True);
            Assert.That(slot.Lock.sprite.name, Is.EqualTo("slot_lock"));
            Assert.That(slot.Lit.sprite.name, Is.EqualTo("slot_selected"));
        }
    }
}
