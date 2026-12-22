using System;
using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Physics;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// Shows a number for every hit, heal and mana restore in the watched location: the damage of each
    /// <see cref="HitEvent"/> (a crit bigger), the HP each <see cref="HealEvent"/> and the mana each
    /// <see cref="ManaEvent"/> restored (what regenerated too, by a switch of its own), colored by who was hit, heals and
    /// mana each in their own color (<see cref="PresentationConfig"/>).
    /// Events are read once, on the frame that first sees a new tick; when several ticks ran in one frame only the newest
    /// tick's events still exist, so the numbers of the skipped ones are lost. A number starts
    /// <see cref="PresentationConfig.NumberStartHeight"/> above its target's drawn position (where the hit was, when the
    /// target has no view: a killed enemy), a mana one <see cref="PresentationConfig.ManaNumberStartHeight"/>, so it never
    /// covers the health that came back in the same tick; it rises over <see cref="PresentationConfig.NumberSeconds"/>, then goes back to
    /// the pool. It keeps its color's alpha for <see cref="PresentationConfig.NumberHoldShare"/> of that time and fades
    /// evenly to nothing over the rest; a number's text is laid out once, when it appears, and the fade rewrites only
    /// the alphas of its mesh. The font is a pixel one: at every zoom a font pixel is drawn as whole screen pixels, the
    /// number nearest to the config's size, and a number moves by whole pixels (<see cref="ScreenPixels"/>). Every
    /// number is drawn with one material of this class's own, which gives it the config's outline. A change of the
    /// watched location releases every number. A kind whose <see cref="GameSettings"/> switch is off shows no numbers,
    /// and switching it off releases its numbers on screen. Reads the world only through read-only queries.
    /// </summary>
    public sealed class HitNumbers : IDisposable
    {
        // TextMeshPro (the scene text, not the UI one) draws an em of fontSize / 10 world units: this size is one unit,
        // and the view's scale makes it about NumberSize screen tiles.
        private const float UnitFontSize = 10f;
        private const string HitFormat = "{0}";
        private const string HealFormat = "+{0}";
        private const string OutlineColorProperty = "_OutlineColor";
        private const string OutlineWidthProperty = "_OutlineWidth";

        private readonly WatchedLocation _watched;
        private readonly TickClock _clock;
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        private readonly EntityQuery _hitQuery;
        private readonly EntityQuery _healQuery;
        private readonly EntityQuery _manaQuery;
        private readonly ViewDestroyer _destroyer;
        private readonly Material _material;
        private readonly ViewPool<HitNumberView> _pool;
        private readonly List<HitNumberView> _active = new List<HitNumberView>();
        private bool _showDamage;
        private bool _showHeal;
        private bool _showRegen;
        // The outline last written to the material.
        private Color _outlineColor;
        private float _outlineWidth;

        public HitNumbers(World world, WatchedLocation watched, TickClock clock, UnitViews units, IsoProjection projection, PresentationScene scene, PresentationConfig config, GameSettings settings, ViewDestroyer destroyer)
        {
            _watched = watched;
            _clock = clock;
            _units = units;
            _projection = projection;
            _scene = scene;
            _config = config;
            _settings = settings;
            _showDamage = settings.ShowDamageNumbers;
            _showHeal = settings.ShowHealNumbers;
            _showRegen = settings.ShowRegenNumbers;
            // Owned by the world and disposed with it.
            _hitQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            _healQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HealEvent>());
            _manaQuery = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ManaEvent>());
            _destroyer = destroyer;
            // One for every number, whatever its size and color: the shader finds the size of a font pixel itself.
            _material = new Material(config.NumberShader) { name = "HitNumbers", mainTexture = config.NumberFont.atlasTexture };
            WriteOutline();
            _pool = new ViewPool<HitNumberView>(Create, destroyer);
        }

        /// <summary>The numbers on screen now.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Call after <see cref="UnitViews.Sync"/> of the same frame, so a number starts where its target is drawn.</summary>
        public void Sync(float now)
        {
            if (_watched.Changed)
            {
                ReleaseAll();
            }

            FollowSettings();
            if (_watched.IsLocation && _clock.IsNewTick)
            {
                // Most ticks have no hit, heal or mana restore: then nothing is copied.
                if (_showDamage && !_hitQuery.IsEmptyIgnoreFilter)
                {
                    ShowHits(now);
                }

                if ((_showHeal || _showRegen) && !_healQuery.IsEmptyIgnoreFilter)
                {
                    ShowHeals(now);
                }

                if ((_showHeal || _showRegen) && !_manaQuery.IsEmptyIgnoreFilter)
                {
                    ShowMana(now);
                }
            }

            Animate(now);
        }

        /// <summary>Destroys every number view and their material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _active.Clear();
            _pool.Dispose();
            _destroyer.Destroy(_material);
        }

        private void ShowHits(float now)
        {
            using var hits = _hitQuery.ToComponentDataArray<HitEvent>(Allocator.Temp);
            foreach (var hit in hits)
            {
                if (hit.LocationIndex != _watched.Index)
                {
                    continue;
                }

                var color = hit.TargetTeam == TeamKind.Players ? _config.CharacterHitColor
                    : hit.IsCritical ? _config.EnemyCritColor
                    : _config.EnemyHitColor;
                Show(hit.Target, hit.Position, color, hit.IsCritical ? NumberKind.CritDamage : NumberKind.Damage, hit.Amount, now);
            }
        }

        private void ShowHeals(float now)
        {
            using var heals = _healQuery.ToComponentDataArray<HealEvent>(Allocator.Temp);
            foreach (var heal in heals)
            {
                var kind = heal.IsRegeneration ? NumberKind.Regeneration : NumberKind.Heal;
                // Asked before Show: a number switched off costs no text layout.
                if (heal.LocationIndex == _watched.Index && IsShown(kind))
                {
                    Show(heal.Target, heal.Position, _config.HealColor, kind, heal.Amount, now);
                }
            }
        }

        private void ShowMana(float now)
        {
            using var restores = _manaQuery.ToComponentDataArray<ManaEvent>(Allocator.Temp);
            foreach (var restore in restores)
            {
                var kind = restore.IsRegeneration ? NumberKind.ManaRegeneration : NumberKind.Mana;
                if (restore.LocationIndex == _watched.Index && IsShown(kind))
                {
                    Show(restore.Target, restore.Position, _config.ManaColor, kind, restore.Amount, now);
                }
            }
        }

        /// <param name="position">World position of the target at the event, used when the target has no view.</param>
        private void Show(Entity target, float2 position, Color color, NumberKind kind, int amount, float now)
        {
            var view = _pool.Get();
            float tile = _scene.Grid.cellSize.x;
            var feet = _units.TryGetViewPosition(target, out var drawn) ? drawn : _projection.ToView(position - _watched.Origin);
            float height = kind is NumberKind.Mana or NumberKind.ManaRegeneration ? _config.ManaNumberStartHeight : _config.NumberStartHeight;
            var start = feet + new Vector3(0f, height * tile, 0f);
            view.Text.color = color;
            // Before the mesh is built: TextMeshPro uploads a built one again when its scale changes.
            Resize(view, ScaleOf(kind, new ScreenPixels(_scene.Camera, _scene.ViewRoot)));
            // No string allocated per number. The mesh is built now, once: the fade then only rewrites its vertex alphas.
            view.Text.SetText(kind is NumberKind.Damage or NumberKind.CritDamage ? HitFormat : HealFormat, amount);
            view.Text.ForceMeshUpdate();
            view.Start = start;
            view.StartTime = now;
            view.Alpha = color.a;
            view.Kind = kind;
            _active.Add(view);
        }

        /// <summary>
        /// Moves every number up and, after its hold, fades it by how far it is into its life, at the size the zoom gives
        /// it now; releases the ones whose life is over.
        /// </summary>
        private void Animate(float now)
        {
            if (_active.Count == 0)
            {
                return;
            }

            if (_outlineColor != _config.NumberOutlineColor || _outlineWidth != _config.NumberOutlineWidth)
            {
                WriteOutline();
            }

            float hold = _config.NumberHoldShare;
            float tile = _scene.Grid.cellSize.x;
            float rise = _config.NumberRise * tile;
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            float scale = ScaleOf(NumberKind.Damage, screen);
            float critScale = ScaleOf(NumberKind.CritDamage, screen);
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var view = _active[i];
                float progress = _config.NumberSeconds > 0f ? (now - view.StartTime) / _config.NumberSeconds : 1f;
                if (progress >= 1f)
                {
                    ReleaseAt(i);
                    continue;
                }

                view.Root.transform.localPosition = screen.Settle(view.Start + new Vector3(0f, rise * progress, 0f));
                Resize(view, view.Kind == NumberKind.CritDamage ? critScale : scale);
                // During the hold the mesh keeps the alpha Show built it with.
                if (progress > hold)
                {
                    Fade(view.Text, view.Alpha * (1f - progress) / (1f - hold));
                }
            }
        }

        private void WriteOutline()
        {
            _outlineColor = _config.NumberOutlineColor;
            _outlineWidth = _config.NumberOutlineWidth;
            _material.SetColor(OutlineColorProperty, _outlineColor);
            _material.SetFloat(OutlineWidthProperty, _outlineWidth);
        }

        /// <summary>The scale nearest to the config's size at which a font pixel is whole screen pixels.</summary>
        private float ScaleOf(NumberKind kind, ScreenPixels screen)
        {
            float fontPixels = _config.NumberFont.faceInfo.pointSize;
            float wanted = screen.Count(_config.NumberSize * _scene.Grid.cellSize.x) / fontPixels;
            int pixels = Mathf.Max(1, Mathf.RoundToInt(wanted));
            if (kind == NumberKind.CritDamage)
            {
                // Far zoomed out both may round to the same: a crit stays the bigger one.
                pixels = Mathf.Max(pixels + 1, Mathf.RoundToInt(wanted * _config.CritNumberScale));
            }

            return screen.Length(pixels * fontPixels);
        }

        private void Resize(HitNumberView view, float scale)
        {
            if (view.Scale == scale)
            {
                return;
            }

            view.Scale = scale;
            view.Root.transform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>
        /// Writes the alpha into the built mesh's vertex colors and uploads only those. Setting the text's alpha (or color)
        /// instead would parse and lay the text out again every frame.
        /// </summary>
        private void Fade(TextMeshPro text, float alpha)
        {
            byte vertexAlpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f);
            var textInfo = text.textInfo;
            for (int i = 0; i < textInfo.materialCount; i++)
            {
                var meshInfo = textInfo.meshInfo[i];
                var colors = meshInfo.colors32;
                for (int vertex = 0; vertex < meshInfo.vertexCount; vertex++)
                {
                    colors[vertex].a = vertexAlpha;
                }
            }

            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
        }

        /// <summary>Takes the switches as they are this frame; a kind just switched off loses its numbers on screen.</summary>
        private void FollowSettings()
        {
            bool isAnyOff = (_showDamage && !_settings.ShowDamageNumbers)
                || (_showHeal && !_settings.ShowHealNumbers)
                || (_showRegen && !_settings.ShowRegenNumbers);
            _showDamage = _settings.ShowDamageNumbers;
            _showHeal = _settings.ShowHealNumbers;
            _showRegen = _settings.ShowRegenNumbers;
            if (!isAnyOff)
            {
                return;
            }

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (!IsShown(_active[i].Kind))
                {
                    ReleaseAt(i);
                }
            }
        }

        private bool IsShown(NumberKind kind)
        {
            return kind switch
            {
                NumberKind.Heal or NumberKind.Mana => _showHeal,
                NumberKind.Regeneration or NumberKind.ManaRegeneration => _showRegen,
                _ => _showDamage,
            };
        }

        /// <summary>Releases the active number at <paramref name="index"/>; the last one takes its place (order doesn't matter).</summary>
        private void ReleaseAt(int index)
        {
            _pool.Release(_active[index]);
            int last = _active.Count - 1;
            _active[index] = _active[last];
            _active.RemoveAt(last);
        }

        private void ReleaseAll()
        {
            foreach (var view in _active)
            {
                _pool.Release(view);
            }

            _active.Clear();
        }

        /// <summary>A text on the overlay layer, centered on its start point and standing on it, never wrapped.</summary>
        private HitNumberView Create()
        {
            var root = new GameObject("HitNumber");
            root.transform.SetParent(_scene.ViewRoot, false);
            var text = root.AddComponent<TextMeshPro>();
            text.font = _config.NumberFont;
            // After the font, which brings its own material.
            text.fontSharedMaterial = _material;
            text.fontSize = UnitFontSize;
            text.alignment = TextAlignmentOptions.Bottom;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = Vector2.zero;
            text.renderer.sortingLayerName = _config.OverlayLayer;
            text.renderer.sortingOrder = _config.NumberOrder;
            return new HitNumberView(root, text);
        }
    }
}
