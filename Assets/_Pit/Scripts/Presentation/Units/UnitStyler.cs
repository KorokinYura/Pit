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
    /// characters' bodies (<see cref="Bodies"/>) are styled: a character's body (its appearance's, or its class look
    /// without an appearance) tinted with its skin tone, its gear, hair and beard; an enemy's look with no layers. Writes
    /// only what changed (<see cref="UnitViewFactory.Apply"/>, <see cref="UnitLayers.Apply"/>), so it is called again
    /// whenever the equipment or the appearance may have changed.
    /// </summary>
    public sealed class UnitStyler
    {
        private readonly ContentAssetIndex _assets;
        private readonly UnitViewFactory _factory;
        private readonly UnitLooks _looks;
        private readonly UnitLayers _layers;

        public UnitStyler(ContentAssetIndex assets, UnitViewFactory factory, UnitLooks looks, UnitLayers layers)
        {
            _assets = assets;
            _factory = factory;
            _looks = looks;
            _layers = layers;
        }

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
            }
            else
            {
                _layers.Clear(view);
            }
        }

        /// <summary>
        /// How a character is drawn, wherever it is. Content without an appearance asset ignores the appearance: the one
        /// place that rule is decided, so the looks and the layers see only "an appearance or none".
        /// </summary>
        public CharacterLook ChooseCharacter(ContentId classId, Appearance? appearance, ReadOnlySpan<EquipmentSlot> equipment)
        {
            var drawn = _assets.Appearance != null ? appearance : null;
            var body = _looks.ForCharacter(classId, drawn);
            return new CharacterLook(body, _looks.TintOf(body, drawn), _layers.Choose(body, equipment, drawn));
        }

        /// <summary>An enemy: its look and tint, no layers (a pooled view may have shown a character's).</summary>
        public void StyleEnemy(UnitView view, ContentId definitionId)
        {
            StyleBare(view, _looks.ForEnemy(definitionId));
        }

        /// <summary>A unit that is neither a character nor an enemy: the fallback look, no layers.</summary>
        public void StyleFallback(UnitView view)
        {
            StyleBare(view, _looks.Fallback);
        }

        private void StyleBare(UnitView view, BodyLook look)
        {
            _factory.Apply(view, look, look.Tint);
            view.Appearance = null;
            _layers.Clear(view);
        }
    }
}
