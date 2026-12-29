using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Pit.Presentation.Units
{
    /// <summary>
    /// What the NPCs say over their heads (<see cref="NpcAsset.Remarks"/>) as a living character of the watched group comes near: now
    /// and then by chance, one with <see cref="NpcAsset.AlwaysRemarks"/> every time; never the same words twice in a
    /// row, whoever says them. One remark is on the screen at a time, an NPC is silent for a while after its own, and none is said while the group fights or by an NPC
    /// off the screen. Whoever comes near while nothing can be said is missed, but an AlwaysRemarks NPC speaks as soon as it can, if
    /// somebody is still there. One that bars a way (<see cref="NpcAsset.Bars"/>) says nothing once that is open. The times are real, the chance is this class's own: the simulation knows nothing of remarks.
    /// Reads what is drawn and the roster; the world never.
    /// </summary>
    public sealed class NpcRemarks : IDisposable
    {
        private readonly WatchedLocation _watched;
        private readonly NpcViews _npcs;
        private readonly PassageMarks _passages;
        private readonly UnitViews _units;
        private readonly TickClock _clock;
        private readonly RosterReader _roster;
        private readonly UnitLooks _looks;
        private readonly ContentAssetIndex _assets;
        private readonly PresentationScene _scene;
        private readonly PresentationConfig _config;
        private readonly PixelTextFactory _texts;
        private readonly ViewDestroyer _destroyer;
        // Of every NPC that has something to say and was drawn once: its silence outlasts a look at another place.
        private readonly Dictionary<Entity, Speaker> _speakers = new Dictionary<Entity, Speaker>();
        private readonly ProfilerMarker _syncMarker = new ProfilerMarker("Pit.NpcRemarks.Sync");
        private Random _random;
        // Made for the first remark.
        private GameObject? _root;
        private PixelText? _text;
        private Material? _material;
        private float _width;
        private VisibleNpc _speaking;
        private float _saidAt;
        // What was said last, by any NPC; empty before the first remark.
        private string _heard = "";
        private Vector3 _drawnAt;

        /// <param name="seed">The chances' own randomness: another one at each start of the game.</param>
        public NpcRemarks(WatchedLocation watched, NpcViews npcs, PassageMarks passages, UnitViews units, TickClock clock, RosterReader roster, UnitLooks looks, ContentAssetIndex assets, PresentationScene scene, PresentationConfig config, PixelTextFactory texts, ViewDestroyer destroyer, uint seed)
        {
            _watched = watched;
            _npcs = npcs;
            _passages = passages;
            _units = units;
            _clock = clock;
            _roster = roster;
            _looks = looks;
            _assets = assets;
            _scene = scene;
            _config = config;
            _texts = texts;
            _destroyer = destroyer;
            // Hashed, as WindLevel's; the one index it refuses is moved.
            _random = Random.CreateFromIndex(seed == uint.MaxValue ? seed - 1 : seed);
        }

        /// <summary>The remark on the screen; empty for none.</summary>
        public string Shown { get; private set; } = "";

        /// <summary>Call after <see cref="NpcViews.Sync"/>, <see cref="PassageMarks.Sync"/>, <see cref="UnitViews.Sync"/> and <see cref="RosterReader.Read"/> of the same frame.</summary>
        /// <param name="now">In seconds, going on while the game is paused.</param>
        public void Sync(float now)
        {
            using var marker = _syncMarker.Auto();
            if (_watched.Changed)
            {
                Hide();
                foreach (var speaker in _speakers.Values)
                {
                    speaker.IsNear = false;
                    speaker.IsCalled = false;
                }
            }

            if (Shown.Length > 0 && now - _saidAt >= _config.RemarkSeconds)
            {
                Hide();
            }

            // Whoever walks does so in a tick.
            if (_clock.IsNewTick)
            {
                Listen(now);
            }

            if (Shown.Length > 0)
            {
                Place();
            }
        }

        /// <summary>Destroys the text and its material; the container calls it when the scope goes.</summary>
        public void Dispose()
        {
            _destroyer.Destroy(_root);
            _destroyer.Destroy(_material);
        }

        private void Listen(float now)
        {
            var visible = _npcs.Visible;
            if (visible.Count == 0)
            {
                return;
            }

            bool isFighting = _roster.Snapshot.Value.TryFindGroup(_watched.Group, out var group) && group.InCombat;
            // By index: a foreach over the interface would allocate its enumerator.
            for (int i = 0; i < visible.Count; i++)
            {
                var npc = visible[i];
                if (!_assets.TryGetNpc(npc.DefinitionId, out var asset) || asset.Remarks.Count == 0)
                {
                    continue;
                }

                if (!_speakers.TryGetValue(npc.Entity, out var speaker))
                {
                    speaker = new Speaker { Bars = asset.Bars != null ? new ContentId(asset.Bars.name) : null };
                    _speakers.Add(npc.Entity, speaker);
                }

                if (speaker.Bars is { } barred && IsOpen(barred))
                {
                    continue;
                }

                // By the distance alone: a camera that moves brings nobody.
                bool isNear = IsAnyoneNear(npc.LocalPosition);
                if (isNear && !speaker.IsNear)
                {
                    speaker.IsCalled = asset.AlwaysRemarks || _random.NextFloat() < _config.RemarkChance;
                }

                speaker.IsNear = isNear;
                bool canSpeak = speaker.IsCalled && isNear && !isFighting && Shown.Length == 0 && now >= speaker.SilentUntil;
                if (canSpeak && _scene.ScreenRect().Overlaps(FigureOf(npc)))
                {
                    Say(npc, asset, speaker, now);
                }

                speaker.IsCalled &= isNear && asset.AlwaysRemarks;
            }
        }

        /// <summary>A passage of the watched location leads to the target; none closes again in play.</summary>
        private bool IsOpen(ContentId target)
        {
            var open = _passages.Visible;
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].Target == target)
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsAnyoneNear(float2 place)
        {
            float reach = _config.RemarkDistance * _config.RemarkDistance;
            // The living only: a dead character's body is none of the units.
            var units = _units.Visible;
            for (int i = 0; i < units.Count; i++)
            {
                var unit = units[i];
                if (unit.IsCharacter && unit.Group == _watched.Group && math.distancesq(unit.LocalPosition, place) <= reach)
                {
                    return true;
                }
            }

            return false;
        }

        private void Say(in VisibleNpc npc, NpcAsset asset, Speaker speaker, float now)
        {
            speaker.Last = Pick(asset.Remarks, speaker.Last);
            _heard = speaker.Last;
            speaker.IsCalled = false;
            speaker.SilentUntil = now + _config.RemarkSilenceSeconds;
            _speaking = npc;
            _saidAt = now;
            Shown = speaker.Last;

            _text ??= CreateText();
            _texts.WriteOutline(_material!);
            var mesh = _text.Mesh;
            _root!.SetActive(true);
            // Before the text is written, which builds its mesh.
            _text.Resize(ScaleNow());
            mesh.color = _config.RemarkColor;
            _text.Write(Shown, _config.RemarkWidth);
            // Of the mesh just built: preferredWidth would lay the text out again.
            _width = mesh.textBounds.size.x;
        }

        /// <summary>Over the NPC's head at the zoom's size, its lower line there when it has two, moved in from the screen's edge while its figure is on the screen.</summary>
        private void Place()
        {
            float scale = ScaleNow();
            _text!.Resize(scale);
            var figure = FigureOf(_speaking);
            var place = new Vector2(_speaking.View.Position.x, figure.yMax + _config.RemarkOffset * _scene.Grid.cellSize.x);
            var screen = _scene.ScreenRect();
            if (screen.Overlaps(figure))
            {
                var face = _config.FieldFont.faceInfo;
                float fontPixel = scale / face.pointSize;
                float margin = _config.RemarkMargin * fontPixel;
                float aside = 0.5f * _width * scale + margin;
                float height = ((_text.Mesh.textInfo.lineCount - 1) * face.lineHeight + face.capLine - face.descentLine) * fontPixel;
                place.x = Mathf.Clamp(place.x, screen.xMin + aside, Mathf.Max(screen.xMin + aside, screen.xMax - aside));
                place.y = Mathf.Clamp(place.y, screen.yMin + margin, screen.yMax - margin - height);
            }

            var settled = new ScreenPixels(_scene.Camera, _scene.ViewRoot).Settle(place);
            if (settled != _drawnAt)
            {
                _drawnAt = settled;
                _root!.transform.localPosition = settled;
            }
        }

        /// <summary>
        /// Any but its own last one and the one heard last from anybody; when that leaves none, any but the one heard last, and the only
        /// one again.
        /// </summary>
        private string Pick(List<string> remarks, string last)
        {
            return PickBut(remarks, last, _heard) ?? PickBut(remarks, _heard, _heard) ?? remarks[0];
        }

        /// <summary>One of the remarks that are neither of the two; null for none.</summary>
        private string? PickBut(List<string> remarks, string first, string second)
        {
            int count = 0;
            for (int i = 0; i < remarks.Count; i++)
            {
                count += remarks[i] != first && remarks[i] != second ? 1 : 0;
            }

            int left = count > 0 ? _random.NextInt(count) : 0;
            for (int i = 0; i < remarks.Count; i++)
            {
                if (remarks[i] != first && remarks[i] != second && left-- == 0)
                {
                    return remarks[i];
                }
            }

            return null;
        }

        private void Hide()
        {
            Shown = "";
            if (_root != null)
            {
                _root.SetActive(false);
            }
        }

        private Rect FigureOf(in VisibleNpc npc)
        {
            return _looks.PickAreaOf(npc.View, npc.View.Position);
        }

        /// <summary>An em's height nearest to the config's at which a font pixel is whole screen pixels.</summary>
        private float ScaleNow()
        {
            var screen = new ScreenPixels(_scene.Camera, _scene.ViewRoot);
            float fontPixels = _config.FieldFont.faceInfo.pointSize;
            return screen.Length(screen.PerFontPixel(_config.RemarkSize * _scene.Grid.cellSize.x, fontPixels) * fontPixels);
        }

        private PixelText CreateText()
        {
            _root = new GameObject("NpcRemark");
            _root.transform.SetParent(_scene.ViewRoot, false);
            var text = _texts.Create(_root, _root, _config.RemarkOrder);
            // Shown as written.
            text.Mesh.richText = false;
            _material = _texts.CreateOutlined("NpcRemark");
            // Instead of the one its font brings.
            text.Mesh.fontSharedMaterial = _material;
            return text;
        }

        /// <summary>What is remembered of an NPC that speaks.</summary>
        private sealed class Speaker
        {
            /// <summary>Somebody was near at the last look.</summary>
            public bool IsNear;
            /// <summary>The location whose way it bars; null for none.</summary>
            public ContentId? Bars;
            /// <summary>It is to speak as soon as it can.</summary>
            public bool IsCalled;
            public float SilentUntil = float.MinValue;
            /// <summary>The remark it said last; empty for none.</summary>
            public string Last = "";
        }
    }
}
