// The wind, shared by the shaders of everything it moves: the gusts that travel over the map to the right, and how far they bend
// what stands at a place (the plants); the water takes only the noise, the clock and the strength. A shader puts
// WIND_PROPERTIES into its UnityPerMaterial and declares them in its Properties.
// Every speed is a whole number of WIND_TURN, and the gusts repeat after WIND_CELLS of their cells, so the clock can start
// again after 2 pi / WIND_TURN seconds, and the flow after WIND_CELLS * _WindGustSize.x tiles, without a jump. Wind.cs does
// that, with the same two numbers (Turn, Cells): change them in both places.
#ifndef PIT_WIND_INCLUDED
#define PIT_WIND_INCLUDED

#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Random.hlsl"

// Strength 0 (none) to 1; the clock in seconds; how far the gusts have come, in tiles; a gust's length and width in tiles.
#define WIND_PROPERTIES     \
    float _WindStrength;    \
    float _WindTime;        \
    float _WindFlow;        \
    float4 _WindGustSize;

// Radians per second.
#define WIND_TURN 0.1
// A power of two: cells are wrapped by their lowest bits, which works below zero too.
#define WIND_CELLS 256

// The gusts: noise scaled and lowered, so there are calm places between them; at most 1.25.
static const float GustScale = 1.7;
static const float GustFloor = 0.45;
// The bend: the push of a gust, and two slow sways on top of it, the first one running along x. At strength 1 it stays
// within the 2 to the right and 0.6 to the left that the sway masks are drawn for (BEND_RIGHT, BEND_LEFT in art/field/wind.py).
// MeadowFinder.MostBend, by which the grass strips' bounds make room for the lean, is the larger of the two: change it with them.
static const float GustPush = 1.15;
static const float QuickSway = 0.28;
static const float QuickTurns = 23;
static const float QuickAlongX = 2.9;
static const float SlowSway = 0.25;
static const float SlowTurns = 13;

float WindLattice(int2 cell)
{
    return GenerateHashedRandomFloat(asuint(cell) & (WIND_CELLS - 1u));
}

// Smooth noise, 0 to 1.
float WindNoise(float2 place)
{
    float2 corner = floor(place);
    float2 share = place - corner;
    share = share * share * (3 - 2 * share);
    int2 cell = int2(corner);
    float low = lerp(WindLattice(cell), WindLattice(cell + int2(1, 0)), share.x);
    float high = lerp(WindLattice(cell + int2(0, 1)), WindLattice(cell + int2(1, 1)), share.x);
    return lerp(low, high, share.y);
}

// How strong the gust at a place of the world is, 0 in the calm.
float WindGust(float2 place, float flow, float2 gustSize)
{
    return max(0, WindNoise(float2(place.x - flow, place.y) / gustSize) * GustScale - GustFloor);
}

// How far what stands at a place bends, to the right above 0; phase (radians) sets it apart from its neighbors.
float WindBend(float2 place, float gust, float phase, float time, float strength)
{
    float turn = time * WIND_TURN;
    float sway = QuickSway * sin(QuickTurns * turn + QuickAlongX * place.x + phase) + SlowSway * sin(SlowTurns * turn + phase);
    return strength * (gust * GustPush + sway);
}

#endif
