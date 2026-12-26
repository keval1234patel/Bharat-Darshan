using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Util
{
    // SweepMesh builds smooth, rounded, "organic" shapes such as arms, legs, a torso or a head.
    // It works like a lathe: it stacks rings of vertices along a line, and every ring can have
    // its own width (left-right) and depth (front-back). Both ends are rounded off like a capsule.
    // This gives muscle-like shapes (a calf bulge, a wide chest) without any 3D modelling tool.
    public static class SweepMesh
    {
        // How many vertices go around each ring (more = rounder, but heavier)
        private const int DefaultSegments = 20;

        // How many rings are stacked along the shape's length
        private const int DefaultRings = 22;

        // Builds the shape.
        //   length       - how long the shape is, in meters
        //   radiusAt     - for a point along the shape (0 = start, 1 = end) returns (width radius, depth radius)
        //   directionY   - -1 builds the shape downwards (limbs hang down), +1 builds it upwards (torso)
        //   centerAt     - optional: moves each ring sideways/forwards (x, z) to shape bulges, e.g. calves at the back
        //   rotation     - optional: rotates the finished shape (feet point forward instead of down)
        //   offset       - optional: moves the finished shape
        public static Mesh Build(string meshName, float length, Func<float, Vector2> radiusAt, float directionY = -1f,
            Func<float, Vector2> centerAt = null, Quaternion? rotation = null, Vector3? offset = null,
            int segments = DefaultSegments, int rings = DefaultRings, float capStart = -1f, float capEnd = -1f)
        {
            // Use "no rotation" and "no offset" when none were given
            Quaternion finalRotation = rotation ?? Quaternion.identity;
            Vector3 finalOffset = offset ?? Vector3.zero;

            // The radius at each end decides how long the rounded caps are, so the caps are true half-spheres
            Vector2 startRadius = radiusAt(0f);
            Vector2 endRadius = radiusAt(1f);
            float startCap = Mathf.Clamp(Mathf.Max(startRadius.x, startRadius.y) / length, 0.01f, 0.5f);
            float endCap = Mathf.Clamp(Mathf.Max(endRadius.x, endRadius.y) / length, 0.01f, 0.5f);

            // A caller can force each cap's size (0.5 on both ends = a perfect ellipsoid,
            // a small value = an almost flat end that hides inside the next body part)
            if (capStart > 0f) startCap = capStart;
            if (capEnd > 0f) endCap = capEnd;

            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();

            // Build every ring
            for (int ring = 0; ring <= rings; ring++)
            {
                // Spread rings with a cosine curve so there are more rings near the rounded ends
                float s = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * ring / rings);

                // Base width/depth of the shape at this point
                Vector2 radius = radiusAt(s);

                // Round off the ends: the radius shrinks along a circle curve to zero at the tips
                float roundness = 1f;
                if (s < startCap)
                {
                    float k = 1f - s / startCap; // 1 at the very tip, 0 where the cap ends
                    roundness = Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
                }
                else if (s > 1f - endCap)
                {
                    float k = 1f - (1f - s) / endCap;
                    roundness = Mathf.Sqrt(Mathf.Max(0f, 1f - k * k));
                }

                // Keep a tiny radius at the tips so lighting normals stay well-behaved
                float rx = Mathf.Max(radius.x * roundness, 0.0005f);
                float rz = Mathf.Max(radius.y * roundness, 0.0005f);

                // Optional sideways/forward shift of this ring
                Vector2 center = centerAt != null ? centerAt(s) : Vector2.zero;

                // Height of this ring along the shape
                float y = directionY * s * length;

                // Place the vertices of this ring around an ellipse
                for (int seg = 0; seg < segments; seg++)
                {
                    float angle = seg / (float)segments * Mathf.PI * 2f;
                    Vector3 local = new Vector3(Mathf.Cos(angle) * rx + center.x, y, Mathf.Sin(angle) * rz + center.y);
                    vertices.Add(finalRotation * local + finalOffset);
                }
            }

            // Connect neighbouring rings with triangles
            for (int ring = 0; ring < rings; ring++)
            {
                for (int seg = 0; seg < segments; seg++)
                {
                    int nextSeg = (seg + 1) % segments; // wrap around to close the ring

                    int a = ring * segments + seg;
                    int b = ring * segments + nextSeg;
                    int c = (ring + 1) * segments + seg;
                    int d = (ring + 1) * segments + nextSeg;

                    // The winding order depends on the build direction, so faces always point outward
                    if (directionY < 0f)
                    {
                        triangles.Add(a); triangles.Add(b); triangles.Add(c);
                        triangles.Add(b); triangles.Add(d); triangles.Add(c);
                    }
                    else
                    {
                        triangles.Add(a); triangles.Add(c); triangles.Add(b);
                        triangles.Add(b); triangles.Add(c); triangles.Add(d);
                    }
                }
            }

            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); // smooth lighting across the whole surface
            mesh.RecalculateBounds();
            return mesh;
        }

        // Shortcut for a simple shape whose width and depth change in a straight line from start to end
        public static Mesh Tapered(string meshName, float length, float widthStart, float widthEnd,
            float depthStart, float depthEnd, float directionY = -1f)
        {
            return Build(meshName, length,
                s => new Vector2(Mathf.Lerp(widthStart, widthEnd, s), Mathf.Lerp(depthStart, depthEnd, s)),
                directionY);
        }

        // Shortcut for an ellipsoid (a stretched ball), e.g. a head or a hand
        public static Mesh Ellipsoid(string meshName, float height, float width, float depth, Vector3 offset)
        {
            // An ellipsoid is a sweep whose caps take up the whole length (each cap = half)
            return Build(meshName, height, s => new Vector2(width, depth), -1f, null, null,
                offset + Vector3.up * (height * 0.5f), DefaultSegments, DefaultRings, 0.5f, 0.5f);
        }
    }
}
