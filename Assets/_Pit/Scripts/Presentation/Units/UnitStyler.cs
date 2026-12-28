using System;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Unity.Entities;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// Styles a unit view for what it draws, the one place living units' views (<see cref="UnitViews"/>) and fallen
    /// characters' bodies (<see cref="Bodies"/>) are styled, the hub's walkers and the NPCs (<see cref="NpcViews"/>): a character's body (its appearance's, or
    /// its class look without an appearance) with the clips of what it holds (<see cref="HeldSet"/>), tinted with its skin tone, its
    /// gear, hair and beard; a villager's put together
    /// the same way from its own keys and outfit; an enemy's look with no layers. With them comes the trail the unit's swing
    /// leaves (<see cref="UnitView.Trail"/>). Writes
    /// only what changed (<see cref="UnitViewFactory.Apply"/>, <see cref="UnitLayers.Apply"/>), so it is called again
    /// whenever the equipment or the appearance may have changed.
    /// </summary>
    public sealed class UnitStyler
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;
        private readonly UnitLooks _looks;
        private readonly UnitLayers _layers;
        private readonly HeldSet _held;

        public UnitStyler(ContentAssetIndex assets, UnitViewFactory factory, UnitLooks looks, UnitLayers layers, HeldSet held)
        {
            _assets = assets;
            _factory = factory;
            _looks = looks;
            _layers = layers;
            _held = held;
        }

        /// <summary>
        /// Whether a character styled now wears its helmet on screen (<see cref="UnitLayers.ShowsHelmets"/>): a drawer
        /// restyles its characters when it changed.
        /// </summary>
        public bool ShowsHelmets => _layers.ShowsHelmets;

        /// <summary>
        /// A character: its body, skin tone, gear, hair and beard (<paramref name="appearance"/> null for a character
        /// without one). Without an equipment buffer (<paramref name="equipment"/> not created, <c>default</c>) it draws no
        /// layer.
        /// </summary>
        public void StyleCharacter(UnitView view, ContentId classId, Appearance? appearance, DynamicBuffer<EquipmentSlot> equipment)
        {
            // Noted as read, so a body is restyled only when its character's look really changes.
            view.Appearance = appearance;
            var look = ChooseCharacter(classId, appearance, equipment.IsCreated ? equipment.AsNativeArray().AsReadOnlySpan() : default);
            _factory.Apply(view, look.Body, look.Tint);
            if (equipment.IsCreated)
            {
                _layers.Apply(view, look.Gear);
                view.Trail = _layers.TrailOf(look.Gear);
            }
            else
            {
                _layers.Clear(view);
                view.Trail = SwingTrail.None;
            }
        }

        /// <summary>
        /// How a character is drawn, wherever it is. Content without an appearance asset ignores the appearance: the one
        /// place that rule is decided, so the looks and the layers see only "an appearance or none".
        /// </summary>
        public CharacterLook ChooseCharacter(ContentId classId, Appearance? appearance, ReadOnlySpan<EquipmentSlot> equipment)
        {
            var drawn = _assets.Appearance != null ? appearance : null;
            var body = _looks.ForCharacter(classId, drawn, _held.Of(equipment));
            return new CharacterLook(body.Look, _looks.TintOf(body.Look, drawn), _layers.Choose(body, equipment, drawn));
        }

        /// <summary>
        /// A villager of the hub's village: put together from the character art, its body, skin tone, hair and beard (by
        /// their keys in the appearance asset; no beard key is no beard) and its outfit's pieces on their slots' layers, a
        /// headwear hiding the hair as a helmet does. Content without an appearance asset draws the fallback look bare.
        /// </summary>
        public void StyleVillager(UnitView view, VillagerAsset villager)
        {
            if (_assets.Appearance == null)
            {
                StyleBare(view, _looks.Fallback);
                return;
            }

            var appearance = new Appearance
            {
                Body = villager.Body,
                Hair = IdOf(villager.Hair),
                Beard = IdOf(villager.Beard),
                Skin = IdOf(villager.Skin),
            };
            view.Appearance = appearance;
            var body = _looks.ForCharacter(default, appearance, WeaponSet.OneHanded);
            _factory.Apply(view, body.Look, _looks.TintOf(body.Look, appearance));
            _layers.Apply(view, _layers.Choose(body.Look, villager, appearance));
            view.Trail = SwingTrail.None;
        }

        /// <summary>An enemy: the look its entity's index picks and its tint, no layers (a pooled view may have shown a character's).</summary>
        public void StyleEnemy(UnitView view, ContentId definitionId, int entityIndex)
        {
            StyleBare(view, _looks.ForEnemy(definitionId, entityIndex));
        }

        /// <summary>An NPC of a location: its look and tint, no layers.</summary>
        public void StyleNpc(UnitView view, ContentId npcId)
        {
            StyleBare(view, _looks.ForNpc(npcId));
        }

        /// <summary>A unit that is neither a character nor an enemy: the fallback look, no layers.</summary>
        public void StyleFallback(UnitView view)
        {
            StyleBare(view, _looks.Fallback);
        }

        /// <summary>An appearance option's id from its key; none for an empty key.</summary>
        private ContentId IdOf(string key)
        {
            return string.IsNullOrEmpty(key) ? default : new ContentId(key);
        }

        private void StyleBare(UnitView view, BodyLook look)
        {
            _factory.Apply(view, look, look.Tint);
            view.Appearance = null;
            view.Trail = look.Trail;
            _layers.Clear(view);
        }
    }
}
