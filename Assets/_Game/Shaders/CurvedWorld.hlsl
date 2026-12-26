// CurvedWorld.hlsl - bends the world so the road ahead looks like it turns left or right.
//
// The game itself is played on a perfectly straight road (that keeps lanes and obstacles simple and fair).
// To show the real turns of the highway, every vertex is pushed sideways by an amount that grows with the
// square of its distance in front of the runner: nothing moves near the runner, and the far end of the road
// swings left or right. The same bend is used in every pass (colour, shadows, depth), so everything matches.
//
// The two values below are set every frame by the CurvedWorld script (C#) with Shader.SetGlobalVector.

#ifndef INFINITE_WORLD_CURVED_WORLD_INCLUDED
#define INFINITE_WORLD_CURVED_WORLD_INCLUDED

// xyz = the point where bending starts (the runner's position); w is not used
float4 _CurveOrigin;

// x = sideways bend (meters of sideways shift per meter-squared ahead; positive = the road turns right)
// y = vertical bend (positive = the road climbs a hill ahead); z and w are not used
float4 _CurveAmount;

// Returns the bent position of a vertex, given and returned in object space
float3 CurveObjectPosition(float3 positionOS)
{
    float3 positionWS = TransformObjectToWorld(positionOS);

    // Only things in front of the runner bend; things behind stay where they are
    float ahead = max(0.0, positionWS.z - _CurveOrigin.z);
    float bend = ahead * ahead;

    positionWS.x += _CurveAmount.x * bend;
    positionWS.y += _CurveAmount.y * bend;
    return TransformWorldToObject(positionWS);
}

#endif
