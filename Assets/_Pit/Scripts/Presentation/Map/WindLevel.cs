using System;
using Pit.Presentation.Settings;
using UnityEngine;
using Random = Unity.Mathematics.Random;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// How hard the wind blows: as the settings choose (<see cref="GameSettings.Wind"/>), with Changing in light and strong
    /// spells by turns. It eases from one level to the next, so neither the strength nor the gusts' speed jumps.
    /// <see cref="Wind"/> moves it on each frame and draws it.
    /// </summary>
    public sealed class WindLevel
    {
        private readonly PresentationConfig _config;
        private readonly GameSettings _settings;
        // The spells' lengths; the simulation's random is never touched.
        private Random _random;
        // The setting as last read.
        private WindChoice _choice;
        // With Changing: the spell that blows, and the seconds it has left.
        private bool _isStrongSpell;
        private double _spellLeft;
        // Whether the last change was the wind's own, not the player's.
        private bool _isOwnChange;
        private double _strength;

        /// <param name="seed">The spells' own randomness: another one at each start of the game.</param>
        public WindLevel(PresentationConfig config, GameSettings settings, uint seed)
        {
            _config = config;
            _settings = settings;
            // Hashed: the first lengths of a plain small seed are nearly the shortest. The one index it refuses is moved.
            _random = Random.CreateFromIndex(seed == uint.MaxValue ? seed - 1 : seed);
            CheckConfig();
            Choose(settings.Wind);
            (_strength, GustSpeed) = Wanted();
        }

        /// <summary>0 in the calm, 1 the strongest the sway masks have room for; on its way to the wanted level or on it.</summary>
        public float Strength => (float)_strength;

        /// <summary>How fast the gusts travel now, in tiles per second.</summary>
        public double GustSpeed { get; private set; }

        /// <summary>Moves it on by the wind's seconds. Allocates nothing.</summary>
        public void Advance(double step)
        {
            Follow(step);
            Ease(step);
        }

        /// <summary>The player's choice when it is a new one; else, with Changing, the next spell when this one is over.</summary>
        private void Follow(double step)
        {
            if (_settings.Wind != _choice)
            {
                Choose(_settings.Wind);
                return;
            }

            if (_choice != WindChoice.Changing)
            {
                return;
            }

            _spellLeft -= step;
            if (_spellLeft <= 0)
            {
                _isOwnChange = true;
                StartSpell(!_isStrongSpell);
            }
        }

        private void Choose(WindChoice choice)
        {
            _choice = choice;
            _isOwnChange = false;
            if (choice == WindChoice.Changing)
            {
                StartSpell(false);
            }
        }

        private void StartSpell(bool isStrong)
        {
            _isStrongSpell = isStrong;
            float min = isStrong ? _config.StrongSpellSecondsMin : _config.LightSpellSecondsMin;
            float max = isStrong ? _config.StrongSpellSecondsMax : _config.LightSpellSecondsMax;
            _spellLeft = _random.NextFloat(min, Math.Max(min, max));
        }

        /// <summary>Brings the strength nearer to the wanted one, and the gusts' speed by the same share of its way, so both arrive together, to the bit.</summary>
        private void Ease(double step)
        {
            var (strength, gustSpeed) = Wanted();
            double most = step * (_isOwnChange ? _config.ChangingWindEase : _config.ChosenWindEase);
            double left = Math.Abs(strength - _strength);
            if (left <= most)
            {
                _strength = strength;
                GustSpeed = gustSpeed;
                return;
            }

            _strength += (strength - _strength) * most / left;
            GustSpeed += (gustSpeed - GustSpeed) * most / left;
        }

        private (float Strength, float GustSpeed) Wanted()
        {
            if (_choice == WindChoice.Calm)
            {
                return (0f, 0f);
            }

            return _choice == WindChoice.Strong || (_choice == WindChoice.Changing && _isStrongSpell)
                ? (_config.StrongWindStrength, _config.StrongGustSpeed)
                : (_config.LightWindStrength, _config.LightGustSpeed);
        }

        /// <summary>A longest spell shorter than the shortest is logged; such a spell lasts its shortest.</summary>
        private void CheckConfig()
        {
            if (_config.LightSpellSecondsMax < _config.LightSpellSecondsMin || _config.StrongSpellSecondsMax < _config.StrongSpellSecondsMin)
            {
                Debug.LogError("PresentationConfig: LightSpellSecondsMax and StrongSpellSecondsMax must be at least their Min; such a spell lasts its Min.");
            }
        }
    }
}
