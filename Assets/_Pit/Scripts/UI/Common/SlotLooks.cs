using Pit.Presentation;
using Pit.Sim.Content;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>How a slot with a skill or an item looks, wherever it is drawn.</summary>
    public sealed class SlotLooks
    {
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly KnownRecipes _recipes;

        public SlotLooks(ContentAssetIndex assets, UiConfig config, KnownRecipes recipes)
        {
            _assets = assets;
            _config = config;
            _recipes = recipes;
        }

        /// <summary>Grows when an item may look otherwise than it did: the player learned a recipe. A grid draws its slots again then.</summary>
        public uint Version => _recipes.Version;

        /// <summary>Whether an item teaches a recipe the player knows, which its slot marks.</summary>
        public bool TeachesKnown(ContentId item)
        {
            return _recipes.TeachesKnown(item);
        }

        /// <summary>What a skill is for; None for an unknown one.</summary>
        public SkillRole RoleOf(ContentId skill)
        {
            if (!_assets.TryGetSkill(skill, out var asset))
            {
                return SkillRole.None;
            }

            if (asset.IsPassive)
            {
                return SkillRole.Passive;
            }

            return asset.Target switch
            {
                SkillTarget.Enemy or SkillTarget.EnemiesAround or SkillTarget.EnemiesInCone => SkillRole.Attack,
                SkillTarget.Ally or SkillTarget.FallenAlly => SkillRole.Support,
                _ => SkillRole.Buff,
            };
        }

        /// <summary>The icon of a skill or of an item.</summary>
        public Sprite? IconOf(ContentId skill, ContentId item)
        {
            return item.IsNone ? _assets.SkillIcon(skill) : _assets.ItemIcon(item);
        }

        /// <summary>The background of a skill (by its role) or of an item (by its rarity).</summary>
        public Color BackOf(ContentId skill, ContentId item)
        {
            if (_assets.TryGetItem(item, out var asset))
            {
                return _config.ColorOf(asset.Rarity);
            }

            var role = RoleOf(skill);
            return role == SkillRole.None ? _config.EmptySlotColor : _config.SkillRoleColors.Of(role);
        }

        /// <summary>A slot with a skill, or with an item.</summary>
        public SlotLook LookOf(ContentId skill, ContentId item, int count = SlotLook.NoCount, float cooldownLeft = 0f, bool isDimmed = false, bool isLocked = false, int level = 0, int skillLevel = 0)
        {
            return new SlotLook(IconOf(skill, item), BackOf(skill, item), count, cooldownLeft, isDimmed, isLocked, level: level, skillLevel: skillLevel, isKnown: TeachesKnown(item));
        }

        /// <param name="silhouette">What goes into the slot; null for anything.</param>
        public SlotLook Empty(Sprite? silhouette = null)
        {
            return new SlotLook(null, _config.EmptySlotColor, SlotLook.NoCount, 0f, false, false, silhouette);
        }
    }
}
