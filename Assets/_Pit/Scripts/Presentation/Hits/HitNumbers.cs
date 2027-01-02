using System;
using System.Collections.Generic;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Settings;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Physics;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// Shows a number for every hit, heal and mana restore in the watched location: the damage of each
    /// <see cref="HitEvent"/> (a crit bigger, a blocked one after the word, of a parried one the word alone), the HP each <see cref="HealEvent"/> and the mana each
    /// <see cref="ManaEvent"/> restored (what regenerated too, by a switch of its own), colored by who was hit, blocks and parries, heals and
    /// mana each in their own color (<see cref="PresentationConfig"/>).
    /// The events are this frame's <see cref="CombatEvents"/>; when several ticks ran in one frame only the newest tick's
    /// are there, so the numbers of the skipped ones are lost. A number starts
    /// <see cref="PresentationConfig.NumberStartHeight"/> above where its target is drawn, one that fell in the same tick as
    /// its corpse or body too (where the event says, when it isn't drawn), as <see cref="HitEffects"/> are; a mana one
    /// <see cref="PresentationConfig.ManaNumberStartHeight"/>, so it never covers the health that came back in the same tick, a blocked
    /// and a parried one <see cref="PresentationConfig.BlockNumberStartHeight"/>, over the health bar;
    /// it rises over <see cref="PresentationConfig.NumberSeconds"/>, then goes back to the pool. It keeps its color's alpha
    /// for <see cref="PresentationConfig.NumberHoldShare"/> of that time and fades evenly to nothing over the rest; a
    /// number's text is laid out once, when it appears, and the fade rewrites only the alphas of its mesh. The font is a
    /// pixel one: at every zoom a font pixel is drawn as whole screen pixels, the number nearest to the config's size, and a
    /// number moves by whole pixels (<see cref="ScreenPixels"/>). Every number is drawn with one material of this class's
    /// own, which gives it the config's outline. A change of the watched location releases every number. A kind whose
    /// <see cref="GameSettings"/> switch is off shows no numbers, and switching it off releases its numbers on screen.
    /// </summary>
    public sealed class HitNumbers : IDisposable
    {
        private const string HitFormat = "{0}";
        private const string HealFormat = "+{0}";
        private const string BlockFormat = "Block {0}";
        private const string ParryFormat = "Parry";

        private readonly CombatEvents _events;
        private readonly WatchedLocation _watched;
        private readonly UnitViews _units;
        private readonly IsoProjection _projection;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        private readonly PixelTextFactory _texts;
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

        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HitNumbers.Sync");

        public HitNumbers(CombatEvents events, WatchedLocation watched, UnitViews units, IsoProjection projection, PresentationScene scene, PresentationConfig config, GameSettings settings, PixelTextFactory texts, ViewDestroyer destroyer)
        {
            _events = events;
            _watched = watched;
            _units = units;
            _projection = projection;
            _scene = scene;
            _config = config;
            _settings = settings;
            _texts = texts;
            _showDamage = settings.ShowDamageNumbers;
            _showHeal = settings.ShowHealNumbers;
            _showRegen = settings.ShowRegenNumbers;
            _destroyer = destroyer;
            // One for every number.
            _material = texts.CreateOutlined("HitNumbers");
            (_outlineColor, _outlineWidth) = (config.NumberOutlineColor, config.NumberOutlineWidth);
            _pool = new ViewPool<HitNumberView>(Create, destroyer);
        }

        /// <summary>The numbers drawn now in the watched location, on the screen or not.</summary>
        public int ActiveCount => _active.Count;

        /// <summary>
        /// Makes <see cref="PresentationConfig.HitNumberPrewarm"/> hidden numbers and lays each out twice: with the longest text,
        /// so that its mesh has room for any other, then in the kinds' sizes and texts by turns and with every digit among them.
        /// So the first hits pay neither for the objects nor for the first use of TextMeshPro's code, which costs most
        /// (<see cref="HitPrewarm"/>). The font is static: no layout fills its atlas.
        /// </summary>
        public void Prewarm()
        {
            int count = _config.HitNumberPrewarm;
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            var kinds = (NumberKind[])Enum.GetValues(typeof(NumberKind));
            // Together every digit.
            var amounts = new[] { 12345, 67890 };
            // All taken before the first goes back, or the pool would hand out the same one again. A text is laid out only
            // while its object is active; when this returns, before anything is drawn, none is.
            var views = new HitNumberView[count];
            for (int i = 0; i < count; i++)
            {
                views[i] = _pool.Get();
                LayOut(views[i], _config.EnemyHitColor, NumberKind.CritBlock, amounts[0], screen);
                LayOut(views[i], _config.EnemyHitColor, kinds[i % kinds.Length], amounts[i % amounts.Length], screen);
            }

            foreach (var view in views)
            {
                _pool.Release(view);
            }
        }

        /// <summary>Call after <see cref="CombatEvents.Sync"/> and <see cref="UnitViews.Sync"/> of the same frame, so a number starts where its target is drawn.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                ReleaseAll();
            }

            FollowSettings();
            if (_showDamage)
            {
                ShowHits(now);
            }

            ShowHeals(now);
            ShowMana(now);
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
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                var color = hit.IsBlocked || hit.IsParried ? _config.BlockColor
                    : hit.TargetTeam == TeamKind.Players ? _config.CharacterHitColor
                    : hit.IsCritical ? _config.EnemyCritColor
                    : _config.EnemyHitColor;
                Show(hit.Target, hit.Position, color, KindOf(hit), default(ShownPoints).Amount(hit.Amount), now);
            }
        }

        private NumberKind KindOf(in HitEvent hit)
        {
            if (hit.IsParried)
            {
                return NumberKind.Parry;
            }

            if (hit.IsBlocked)
            {
                return hit.IsCritical ? NumberKind.CritBlock : NumberKind.Block;
            }

            return hit.IsCritical ? NumberKind.CritDamage : NumberKind.Damage;
        }

        private void ShowHeals(float now)
        {
            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                var kind = heal.IsRegeneration ? NumberKind.Regeneration : NumberKind.Heal;
                int points = default(ShownPoints).Amount(heal.Amount);
                // Asked before Show: a number switched off costs no text layout. A heal that found next to nothing missing has none.
                if (points > 0 && IsShown(kind))
                {
                    Show(heal.Target, heal.Position, _config.HealColor, kind, points, now);
                }
            }
        }

        private void ShowMana(float now)
        {
            var restores = _events.Restores;
            for (int i = 0; i < restores.Count; i++)
            {
                var restore = restores[i];
                var kind = restore.IsRegeneration ? NumberKind.ManaRegeneration : NumberKind.Mana;
                if (IsShown(kind))
                {
                    Show(restore.Target, restore.Position, _config.ManaColor, kind, restore.Amount, now);
                }
            }
        }

        /// <param name="position">World position of the target at the event, used when the target isn't drawn.</param>
        /// <param name="amount">In whole points.</param>
        private void Show(Entity target, float2 position, Color color, NumberKind kind, int amount, float now)
        {
            var view = _pool.Get();
            float tile = _scene.Grid.cellSize.x;
            var feet = _units.TryGetDrawn(target, out var drawn) ? drawn.Position : _projection.ToView(position - _watched.Origin);
            var start = feet + new Vector3(0f, StartHeightOf(kind) * tile, 0f);
            LayOut(view, color, kind, amount, new ScreenPixels(_scene.Camera, _scene.ViewRoot));
            view.Start = start;
            view.StartTime = now;
            view.Alpha = color.a;
            view.Kind = kind;
            _active.Add(view);
        }

        /// <summary>Writes the number and builds its mesh; its object is active.</summary>
        private void LayOut(HitNumberView view, Color color, NumberKind kind, int amount, ScreenPixels screen)
        {
            view.Text.Mesh.color = color;
            // Before the mesh is built: TextMeshPro uploads a built one again when its scale changes.
            view.Text.Resize(ScaleOf(kind, screen));
            // No string allocated per number. The mesh is built now, once: the fade then only rewrites its vertex alphas.
            view.Text.Mesh.SetText(FormatOf(kind), amount);
            view.Text.Mesh.ForceMeshUpdate();
        }

        /// <summary>Above the target's feet, in screen tiles.</summary>
        private float StartHeightOf(NumberKind kind)
        {
            return kind switch
            {
                NumberKind.Mana or NumberKind.ManaRegeneration => _config.ManaNumberStartHeight,
                NumberKind.Block or NumberKind.CritBlock or NumberKind.Parry => _config.BlockNumberStartHeight,
                _ => _config.NumberStartHeight,
            };
        }

        private string FormatOf(NumberKind kind)
        {
            return kind switch
            {
                NumberKind.Damage or NumberKind.CritDamage => HitFormat,
                NumberKind.Block or NumberKind.CritBlock => BlockFormat,
                NumberKind.Parry => ParryFormat,
                _ => HealFormat,
            };
        }

        private bool IsCrit(NumberKind kind) => kind is NumberKind.CritDamage or NumberKind.CritBlock;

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
                view.Text.Resize(IsCrit(view.Kind) ? critScale : scale);
                // During the hold the mesh keeps the alpha Show built it with.
                if (progress > hold)
                {
                    Fade(view.Text.Mesh, view.Alpha * (1f - progress) / (1f - hold));
                }
            }
        }

        private void WriteOutline()
        {
            _outlineColor = _config.NumberOutlineColor;
            _outlineWidth = _config.NumberOutlineWidth;
            _texts.WriteOutline(_material);
        }

        /// <summary>The scale nearest to the config's size at which a font pixel is whole screen pixels.</summary>
        private float ScaleOf(NumberKind kind, ScreenPixels screen)
        {
            float fontPixels = _config.FieldFont.faceInfo.pointSize;
            float size = _config.NumberSize * _scene.Grid.cellSize.x;
            int pixels = screen.PerFontPixel(size, fontPixels);
            if (IsCrit(kind))
            {
                // Far zoomed out both may round to the same: a crit stays the bigger one.
                pixels = Mathf.Max(pixels + 1, screen.PerFontPixel(size * _config.CritNumberScale, fontPixels));
            }

            return screen.Length(pixels * fontPixels);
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

        /// <summary>A text at the numbers' order, centered on its start point and standing on it.</summary>
        private HitNumberView Create()
        {
            var root = new GameObject("HitNumber");
            root.transform.SetParent(_scene.ViewRoot, false);
            var text = _texts.Create(root, root, _config.NumberOrder);
            // Instead of the one its font brings.
            text.Mesh.fontSharedMaterial = _material;
            text.Mesh.wordSpacing = _config.NumberWordSpacing;
            return new HitNumberView(root, text);
        }
    }
}
