#ifndef PIT_GROUND_MARK_INCLUDED
#define PIT_GROUND_MARK_INCLUDED

// How the tall grass, drawn later and over what lies on the ground, leaves it out. Nothing else in the 2D renderer writes or
// needs depth: everything is sorted, at the depth of the camera's plane, far before these two. A mark writes its own at the
// pixels it draws, close to the far end, and the grass (Plant.shader) stands behind that, so it fails the depth test there and
// nowhere else. A depth is a value, not a render state: a stencil with a number of its own for the grass did the same and broke
// the batches between the strips and the units among them (docs/architecture/measurements.md).
#define MARK_DEPTH 0.002
#define UNDER_MARKS_DEPTH 0.001

// The clip position at this share of the way from the camera's far end to its near one.
float4 AtDepth(float4 positionCS, float share)
{
    positionCS.z = lerp(UNITY_RAW_FAR_CLIP_VALUE, UNITY_NEAR_CLIP_VALUE, share) * positionCS.w;
    return positionCS;
}

#endif
