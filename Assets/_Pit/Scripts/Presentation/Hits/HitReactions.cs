using System.Collections.Generic;
using Pit.Presentation.Units;
using Pit.Sim.Combat;
using Pit.Sim.Physics;
using Unity.Profiling;
using UnityEngine;

namespace Pit.Presentation.Hits
{
    /// <summary>
    /// What a hit or a heal does to the drawn unit: it flashes (an enemy that is hit, a character that is hit and a healed
    /// unit each in their own color), and a standing enemy that is hit slides away from its attacker's drawn feet and back,
    /// farther for a crit. Damage over time and regeneration show nothing here. Of one tick's events on a unit a hit wins
    /// over a heal and a crit over a plain hit; a new one starts the flash again and the recoil anew from where the unit is, but
    /// one that has no recoil of its own (a heal, a hit without a drawn attacker) lets the one playing finish.
    /// Drawing only: it moves the sprite layers and changes their material (<see cref="UnitViewFactory"/>). The state is on
    /// the <see cref="UnitView"/>, and whoever gives a view back clears it (<see cref="UnitViewFactory.ResetReaction"/>);
    /// this class only walks the views it started.
    /// </summary>
    public sealed class HitReactions
    {
        private readonly CombatEvents _events;
        private readonly UnitViews _units;
        private readonly UnitViewFactory _factory;
        private readonly FlashMaterials _materials;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly List<UnitView> _active = new List<UnitView>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.HitReactions.Sync");

        public HitReactions(CombatEvents events, UnitViews units, UnitViewFactory factory, FlashMaterials materials, PresentationScene scene, PresentationConfig config)
        {
            _events = events;
            _units = units;
            _factory = factory;
            _materials = materials;
            _scene = scene;
            _config = config;
        }

        /// <summary>The views that flash or recoil now (for tests).</summary>
        public int ActiveCount => _active.Count;

        /// <summary>Call after <see cref="CombatEvents.Sync"/> and <see cref="UnitViews.Sync"/> of the same frame, on scaled time.</summary>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            // The later one wins on a unit that has several.
            ShowHeals(now);
            ShowHits(isCritical: false, now);
            ShowHits(isCritical: true, now);
            Animate(now);
        }

        private void ShowHeals(float now)
        {
            var heals = _events.Heals;
            for (int i = 0; i < heals.Count; i++)
            {
                var heal = heals[i];
                // Only the living: one healed and then killed by its poison in the same tick just falls.
                if (!heal.IsRegeneration && _units.TryGetView(heal.Target, out var view))
                {
                    Flash(view, FlashKind.Heal, now);
                }
            }
        }

        private void ShowHits(bool isCritical, float now)
        {
            var hits = _events.Hits;
            for (int i = 0; i < hits.Count; i++)
            {
                var hit = hits[i];
                if (hit.IsCritical != isCritical || hit.IsOverTime || !_units.TryGetDrawn(hit.Target, out var view))
                {
                    continue;
                }

                bool isCharacter = hit.TargetTeam == TeamKind.Players;
                Flash(view, isCharacter ? FlashKind.Character : FlashKind.Enemy, now);
                // A fallen one is falling already.
                if (!isCharacter && view.Clip != UnitClip.Die)
                {
                    Recoil(view, hit, now);
                }
            }
        }

        private void Flash(UnitView view, FlashKind kind, float now)
        {
            view.Flash = kind;
            view.FlashStart = now;
            if (!view.IsReacting)
            {
                view.IsReacting = true;
                _active.Add(view);
            }
        }

        /// <summary>
        /// On from where the enemy is now, away from where the attacker is drawn, no farther than a crit alone goes; none when
        /// the attacker isn't drawn, or stands at the same spot.
        /// </summary>
        private void Recoil(UnitView view, in HitEvent hit, float now)
        {
            if (!_units.TryGetDrawn(hit.Source, out var attacker))
            {
                return;
            }

            // Zero for two at one spot.
            var away = ((Vector2)(view.Position - attacker.Position)).normalized;
            if (away == Vector2.zero)
            {
                return;
            }

            float distance = _config.RecoilDistance * _scene.Grid.cellSize.x;
            float critDistance = distance * _config.CritRecoilScale;
            view.IsRecoiling = true;
            view.RecoilStart = now;
            view.RecoilFrom = view.RecoilPlace;
            view.RecoilPeak = Vector2.ClampMagnitude(view.RecoilPlace + (away * (hit.IsCritical ? critDistance : distance)), critDistance);
        }

        private void Animate(float now)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var view = _active[i];
                AnimateFlash(view, now);
                AnimateRecoil(view, now);
                // Over, or the view was given back in the meantime.
                if (view.Flash == null && !view.IsRecoiling)
                {
                    view.IsReacting = false;
                    int last = _active.Count - 1;
                    _active[i] = _active[last];
                    _active.RemoveAt(last);
                }
            }
        }

        private void AnimateFlash(UnitView view, float now)
        {
            if (view.Flash is not { } kind)
            {
                return;
            }

            // Compared before the cast: a step of no length is over at once.
            float step = (now - view.FlashStart) / _config.FlashStepSeconds;
            if (step < _materials.StepCountOf(kind))
            {
                _factory.ShowMaterial(view, _materials.Of(kind, (int)step));
                return;
            }

            view.Flash = null;
            _factory.ShowMaterial(view, view.OwnMaterial);
        }

        /// <summary>
        /// Out to the peak and back to the feet along half a sine wave, on whole pixels of the unit's sheet, so its pixels
        /// stay on their grid. The way out is from where the recoil started, so it never leaves the reach of its two ends.
        /// </summary>
        private void AnimateRecoil(UnitView view, float now)
        {
            if (!view.IsRecoiling)
            {
                return;
            }

            float progress = (now - view.RecoilStart) / _config.RecoilSeconds;
            if (!(progress < 1f))
            {
                view.IsRecoiling = false;
                view.RecoilPlace = Vector2.zero;
                _factory.ShowOffset(view, Vector2.zero);
                return;
            }

            var from = progress < 0.5f ? view.RecoilFrom : Vector2.zero;
            view.RecoilPlace = from + ((view.RecoilPeak - from) * Mathf.Sin(progress * Mathf.PI));
            float pixels = view.Look!.Idle.Frames[0].pixelsPerUnit;
            var settled = view.RecoilPlace * pixels;
            _factory.ShowOffset(view, new Vector2(Mathf.Round(settled.x), Mathf.Round(settled.y)) / pixels);
        }
    }
}
