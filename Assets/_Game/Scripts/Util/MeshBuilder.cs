using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace InfiniteRoad.Util
{
    // MeshBuilder collects vertices and triangles and splits them into "submeshes"
    // (one submesh per material). This lets a whole object, such as an auto-rickshaw,
    // be drawn as ONE mesh with several materials, which is much faster than
    // building it from many separate cube GameObjects.
    public class MeshBuilder
    {
        // Every vertex position that has been added so far
        private readonly List<Vector3> vertices = new List<Vector3>();

        // The surface direction (normal) of every vertex, used for lighting
        private readonly List<Vector3> normals = new List<Vector3>();

        // Texture coordinates of every vertex, used to place textures on surfaces
        private readonly List<Vector2> uvs = new List<Vector2>();

        // One triangle list per material slot
        private readonly List<List<int>> submeshTriangles = new List<List<int>>();

        // The transform applied to every shape added after SetTransform is called.
        // This makes it easy to add rotated or moved shapes.
        private Matrix4x4 currentMatrix = Matrix4x4.identity;

        // Extra room (meters) added to every mesh's bounds on each side, for the curved-world bend
        private const float CurveBoundsMargin = 90f;

        // The number of material slots this builder has
        public int SubmeshCount => submeshTriangles.Count;

        // How many vertices have been added so far (0 means nothing was added)
        public int VertexCount => vertices.Count;

        // When true (the default), the vertical texture position on box sides is measured from the
        // object's ground, so windows line up between neighbouring boxes.
        // Set it to false to map a texture exactly once onto a box side (for example a road sign).
        public bool AlignUVsToGround { get; set; } = true;

        // Creates a builder with the given number of material slots
        public MeshBuilder(int submeshCount)
        {
            // Make one empty triangle list for every material slot
            for (int i = 0; i < submeshCount; i++)
            {
                submeshTriangles.Add(new List<int>());
            }
        }

        // Sets the position/rotation/scale used for every shape added after this call
        public void SetTransform(Vector3 position, Quaternion rotation)
        {
            currentMatrix = Matrix4x4.TRS(position, rotation, Vector3.one);
        }

        // Goes back to "no transform" so shapes are added exactly where they are described
        public void ResetTransform()
        {
            currentMatrix = Matrix4x4.identity;
        }

        // Adds one vertex and returns its index.
        // The current transform is applied to the position and the normal.
        private int AddVertex(Vector3 position, Vector3 normal, Vector2 uv)
        {
            vertices.Add(currentMatrix.MultiplyPoint3x4(position)); // move/rotate the position
            normals.Add(currentMatrix.MultiplyVector(normal).normalized); // rotate the normal the same way
            uvs.Add(uv);
            return vertices.Count - 1;
        }

        // Adds one triangle and makes sure it faces the wanted direction.
        // Unity only draws the front side of a triangle, so a wrong winding order
        // would make the face invisible. Checking against the wanted normal avoids that.
        private void AddTriangleFacing(int a, int b, int c, Vector3 wantedNormal, int submesh)
        {
            // The cross product of two edges gives the direction the triangle faces
            Vector3 faceNormal = Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]);

            // Turn the wanted normal into the same (transformed) space as the vertices
            Vector3 worldWanted = currentMatrix.MultiplyVector(wantedNormal);

            List<int> triangles = submeshTriangles[submesh];
            if (Vector3.Dot(faceNormal, worldWanted) >= 0f)
            {
                // Already facing the right way
                triangles.Add(a);
                triangles.Add(b);
                triangles.Add(c);
            }
            else
            {
                // Swap two corners to flip the triangle around
                triangles.Add(a);
                triangles.Add(c);
                triangles.Add(b);
            }
        }

        // Makes a group of shapes light like one soft, round object (a tree crown made of many leaf clumps):
        // every vertex added since "fromVertex" has its normal bent towards the direction pointing out from "center".
        // Without this, each bumpy clump catches the light on its own facets and the crown looks like a pile of balls.
        //   share         - 0 = keep the clump's own normals, 1 = fully round like one big ball
        //   verticalScale - the crown's height divided by its width (tall, narrow trees get normals that point
        //                   more sideways, like a column, instead of a ball)
        public void SoftenNormals(int fromVertex, Vector3 center, float share, float verticalScale = 1f)
        {
            if (fromVertex < 0) fromVertex = 0;
            float stretch = Mathf.Max(0.01f, verticalScale); // never divide by zero
            for (int i = fromVertex; i < normals.Count; i++)
            {
                Vector3 outward = vertices[i] - center;
                outward.y /= stretch;
                if (outward.sqrMagnitude < 0.0001f) continue; // exactly at the centre: keep its own normal
                normals[i] = Vector3.Lerp(normals[i], outward.normalized, share).normalized;
            }
        }

        // Adds a flat four-cornered face (two triangles) with its own UVs
        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
            Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD, int submesh)
        {
            int ia = AddVertex(a, normal, uvA);
            int ib = AddVertex(b, normal, uvB);
            int ic = AddVertex(c, normal, uvC);
            int id = AddVertex(d, normal, uvD);
            AddTriangleFacing(ia, ib, ic, normal, submesh);
            AddTriangleFacing(ia, ic, id, normal, submesh);
        }

        // Adds a box. UVs are in real-world meters divided by uvTileSize,
        // so a texture keeps the same real size no matter how big the box is
        // (bricks do not get stretched on a tall building).
        // hideBottom skips the bottom face, which is never seen for things standing on the ground.
        public void AddBox(Vector3 center, Vector3 size, int submesh, float uvTileSize = 1f, bool hideBottom = false)
        {
            AddBox(center, size, submesh, new Vector2(uvTileSize, uvTileSize), hideBottom);
        }

        // Same as AddBox above, but with a separate horizontal and vertical texture tile size.
        // Building facades use this: one texture tile = one window bay (width x floor height).
        public void AddBox(Vector3 center, Vector3 size, int submesh, Vector2 uvTileSize, bool hideBottom = false)
        {
            // Half of the size in every direction
            Vector3 half = size * 0.5f;

            // Every face of the box is described by its outward direction and its "up" direction
            AddBoxFace(center, half, Vector3.right, Vector3.up, submesh, uvTileSize);
            AddBoxFace(center, half, Vector3.left, Vector3.up, submesh, uvTileSize);
            AddBoxFace(center, half, Vector3.forward, Vector3.up, submesh, uvTileSize);
            AddBoxFace(center, half, Vector3.back, Vector3.up, submesh, uvTileSize);
            AddBoxFace(center, half, Vector3.up, Vector3.forward, submesh, uvTileSize);
            if (!hideBottom)
            {
                AddBoxFace(center, half, Vector3.down, Vector3.back, submesh, uvTileSize);
            }
        }

        // Adds one face of a box
        private void AddBoxFace(Vector3 center, Vector3 half, Vector3 normal, Vector3 up, int submesh, Vector2 uvTileSize)
        {
            // The "right" direction of this face, as seen by someone looking at it
            Vector3 right = Vector3.Cross(up, -normal);

            // How far the face reaches in each direction (from the box's half size)
            float extentNormal = Mathf.Abs(Vector3.Dot(half, normal));
            float extentRight = Mathf.Abs(Vector3.Dot(half, right));
            float extentUp = Mathf.Abs(Vector3.Dot(half, up));

            // The middle of the face
            Vector3 faceCenter = center + normal * extentNormal;

            // The four corners: bottom-left, top-left, top-right, bottom-right
            Vector3 bottomLeft = faceCenter - right * extentRight - up * extentUp;
            Vector3 topLeft = faceCenter - right * extentRight + up * extentUp;
            Vector3 topRight = faceCenter + right * extentRight + up * extentUp;
            Vector3 bottomRight = faceCenter + right * extentRight - up * extentUp;

            // UVs measured in meters from the bottom-left corner, so patterns start cleanly at the edge
            float width = extentRight * 2f / uvTileSize.x;
            float height = extentUp * 2f / uvTileSize.y;

            // Vertical faces measure "up" from the object's own ground (y = 0),
            // so windows on neighbouring boxes line up at the same heights
            float vStart = (AlignUVsToGround && Mathf.Abs(up.y) > 0.5f) ? (bottomLeft.y / uvTileSize.y) : 0f;

            AddQuad(bottomLeft, topLeft, topRight, bottomRight, normal,
                new Vector2(0f, vStart),
                new Vector2(0f, vStart + height),
                new Vector2(width, vStart + height),
                new Vector2(width, vStart),
                submesh);
        }

        // Adds a cylinder standing along the local +Y axis, starting at baseCenter.
        // Use SetTransform to lay it down (for wheels, pipes, and so on).
        public void AddCylinder(Vector3 baseCenter, float radius, float height, int segments, int submesh,
            bool capTop = true, bool capBottom = true, float uvTileSize = 1f)
        {
            // The full distance around the cylinder, used to scale the UVs
            float circumference = 2f * Mathf.PI * radius;

            // Side wall: one quad per segment, with smooth (rounded) normals
            for (int i = 0; i < segments; i++)
            {
                // Angles of the two edges of this segment
                float angleA = (i / (float)segments) * Mathf.PI * 2f;
                float angleB = ((i + 1) / (float)segments) * Mathf.PI * 2f;

                // Outward directions at those angles
                Vector3 dirA = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA));
                Vector3 dirB = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB));

                // Bottom and top points of both edges
                Vector3 a0 = baseCenter + dirA * radius;
                Vector3 b0 = baseCenter + dirB * radius;
                Vector3 a1 = a0 + Vector3.up * height;
                Vector3 b1 = b0 + Vector3.up * height;

                // UVs wrap around the circumference
                float uA = (i / (float)segments) * circumference / uvTileSize;
                float uB = ((i + 1) / (float)segments) * circumference / uvTileSize;
                float vTop = height / uvTileSize;

                // Each corner gets its own smooth normal
                int ia0 = AddVertex(a0, dirA, new Vector2(uA, 0f));
                int ia1 = AddVertex(a1, dirA, new Vector2(uA, vTop));
                int ib1 = AddVertex(b1, dirB, new Vector2(uB, vTop));
                int ib0 = AddVertex(b0, dirB, new Vector2(uB, 0f));

                // The middle direction of the segment tells the triangles which way to face
                Vector3 middle = (dirA + dirB).normalized;
                AddTriangleFacing(ia0, ia1, ib1, middle, submesh);
                AddTriangleFacing(ia0, ib1, ib0, middle, submesh);
            }

            // Flat round caps at the top and the bottom
            if (capTop) AddDisc(baseCenter + Vector3.up * height, radius, segments, Vector3.up, submesh, uvTileSize);
            if (capBottom) AddDisc(baseCenter, radius, segments, Vector3.down, submesh, uvTileSize);
        }

        // Adds a cylinder that gets thinner (or wider) towards the top, standing along the local +Y axis.
        // Used for tree trunks and branches, which taper as they grow.
        //   bottomRadius / topRadius - the radius at the bottom and at the top
        public void AddTaperedCylinder(Vector3 baseCenter, float bottomRadius, float topRadius, float height, int segments, int submesh,
            bool capTop = false, float uvTileSize = 1f)
        {
            // The side leans in by this much for every meter up, which tilts the normals a little upwards
            float slope = (bottomRadius - topRadius) / Mathf.Max(height, 0.001f);
            float circumference = 2f * Mathf.PI * bottomRadius;

            for (int i = 0; i < segments; i++)
            {
                // Angles and outward directions of the two edges of this segment
                float angleA = (i / (float)segments) * Mathf.PI * 2f;
                float angleB = ((i + 1) / (float)segments) * Mathf.PI * 2f;
                Vector3 dirA = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA));
                Vector3 dirB = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB));

                // Bottom points use the bottom radius, top points the top radius
                Vector3 a0 = baseCenter + dirA * bottomRadius;
                Vector3 b0 = baseCenter + dirB * bottomRadius;
                Vector3 a1 = baseCenter + dirA * topRadius + Vector3.up * height;
                Vector3 b1 = baseCenter + dirB * topRadius + Vector3.up * height;

                // Smooth normals, tilted up as much as the side leans in
                Vector3 normalA = (dirA + Vector3.up * slope).normalized;
                Vector3 normalB = (dirB + Vector3.up * slope).normalized;

                float uA = (i / (float)segments) * circumference / uvTileSize;
                float uB = ((i + 1) / (float)segments) * circumference / uvTileSize;
                float vTop = height / uvTileSize;

                int ia0 = AddVertex(a0, normalA, new Vector2(uA, 0f));
                int ia1 = AddVertex(a1, normalA, new Vector2(uA, vTop));
                int ib1 = AddVertex(b1, normalB, new Vector2(uB, vTop));
                int ib0 = AddVertex(b0, normalB, new Vector2(uB, 0f));

                Vector3 middle = (normalA + normalB).normalized;
                AddTriangleFacing(ia0, ia1, ib1, middle, submesh);
                AddTriangleFacing(ia0, ib1, ib0, middle, submesh);
            }

            // The top is only closed when asked (a trunk usually ends inside a crown)
            if (capTop && topRadius > 0f) AddDisc(baseCenter + Vector3.up * height, topRadius, segments, Vector3.up, submesh, uvTileSize);
        }

        // Adds a thin leaf seen from both sides: a palm frond, a banana leaf or a blade of grass.
        // The leaf follows a line of points from its base to its tip; each point says how wide the leaf is there.
        //   spine     - points along the middle of the leaf, base first
        //   across    - at each point, the direction towards the leaf's right edge
        //   up        - at each point, the direction the top of the leaf faces
        //   halfWidth - at each point, half the leaf's width (0 = a sharp point)
        //   fold      - how far the two halves rise into a V, as a share of the half width (0 = flat)
        public void AddLeafStrip(Vector3[] spine, Vector3[] across, Vector3[] up, float[] halfWidth, float fold, int submesh,
            float uvTileSize = 1f)
        {
            int count = spine.Length;
            if (count < 2) return; // a leaf needs at least a base and a tip

            // Unity draws only the front of a triangle, so the leaf is built twice: top face, then bottom face
            for (int face = 0; face < 2; face++)
            {
                float facing = face == 0 ? 1f : -1f;
                int[] left = new int[count];
                int[] middle = new int[count];
                int[] right = new int[count];

                // Three points across the leaf at every step: left edge, middle rib, right edge
                float distance = 0f; // how far along the leaf (for the texture)
                for (int i = 0; i < count; i++)
                {
                    if (i > 0) distance += Vector3.Distance(spine[i], spine[i - 1]);
                    Vector3 lift = up[i] * (halfWidth[i] * fold); // the edges rise into a V
                    Vector3 normal = up[i] * facing;
                    float v = distance / uvTileSize;
                    float u = halfWidth[i] / uvTileSize;
                    left[i] = AddVertex(spine[i] - across[i] * halfWidth[i] + lift, normal, new Vector2(-u, v));
                    middle[i] = AddVertex(spine[i], normal, new Vector2(0f, v));
                    right[i] = AddVertex(spine[i] + across[i] * halfWidth[i] + lift, normal, new Vector2(u, v));
                }

                // Two triangles per step on each half of the leaf
                for (int i = 0; i < count - 1; i++)
                {
                    Vector3 wanted = up[i] * facing;
                    AddTriangleFacing(left[i], middle[i], middle[i + 1], wanted, submesh);
                    AddTriangleFacing(left[i], middle[i + 1], left[i + 1], wanted, submesh);
                    AddTriangleFacing(middle[i], right[i], right[i + 1], wanted, submesh);
                    AddTriangleFacing(middle[i], right[i + 1], middle[i + 1], wanted, submesh);
                }
            }
        }

        // Adds a flat round disc lying in the XZ plane, facing up or down
        public void AddDisc(Vector3 center, float radius, int segments, Vector3 normal, int submesh, float uvTileSize = 1f)
        {
            // The middle vertex of the fan of triangles
            int centerIndex = AddVertex(center, normal, new Vector2(center.x, center.z) / uvTileSize);
            for (int i = 0; i < segments; i++)
            {
                float angleA = (i / (float)segments) * Mathf.PI * 2f;
                float angleB = ((i + 1) / (float)segments) * Mathf.PI * 2f;
                Vector3 a = center + new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA)) * radius;
                Vector3 b = center + new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB)) * radius;
                int ia = AddVertex(a, normal, new Vector2(a.x, a.z) / uvTileSize);
                int ib = AddVertex(b, normal, new Vector2(b.x, b.z) / uvTileSize);
                AddTriangleFacing(centerIndex, ia, ib, normal, submesh);
            }
        }

        // Adds a flat ring (like a washer) lying on the ground and facing up.
        // Used for glowing target markers painted on the road.
        public void AddRing(Vector3 center, float innerRadius, float outerRadius, int segments, int submesh)
        {
            for (int i = 0; i < segments; i++)
            {
                float angleA = (i / (float)segments) * Mathf.PI * 2f;
                float angleB = ((i + 1) / (float)segments) * Mathf.PI * 2f;
                Vector3 dirA = new Vector3(Mathf.Cos(angleA), 0f, Mathf.Sin(angleA));
                Vector3 dirB = new Vector3(Mathf.Cos(angleB), 0f, Mathf.Sin(angleB));

                // One quad per segment, from the inner edge to the outer edge
                AddQuad(center + dirA * innerRadius, center + dirA * outerRadius,
                        center + dirB * outerRadius, center + dirB * innerRadius,
                        Vector3.up, Vector2.zero, Vector2.right, Vector2.one, Vector2.up, submesh);
            }
        }

        // Extrudes a 2D outline (in the X/Y plane) along the Z axis from zStart to zEnd.
        // Used for shapes with a special cross-section, such as concrete road barriers.
        // The outline must be "star-shaped" around its average point (true for all our shapes).
        public void AddExtrusion(Vector2[] outline, float zStart, float zEnd, int submesh, float uvTileSize = 1f)
        {
            int count = outline.Length;

            // The average point of the outline, used to work out which way is "outward"
            Vector2 centroid = Vector2.zero;
            foreach (Vector2 point in outline) centroid += point;
            centroid /= count;

            // Distance travelled along the outline, so UVs wrap nicely around the shape
            float perimeterSoFar = 0f;

            // Side walls: one flat quad for every edge of the outline (gives crisp, hard edges)
            for (int i = 0; i < count; i++)
            {
                Vector2 p0 = outline[i];
                Vector2 p1 = outline[(i + 1) % count];
                Vector2 edge = p1 - p0;

                // A direction at right angles to the edge...
                Vector2 edgeNormal2D = new Vector2(edge.y, -edge.x).normalized;

                // ...flipped if it points inward instead of outward
                Vector2 edgeMiddle = (p0 + p1) * 0.5f;
                if (Vector2.Dot(edgeNormal2D, edgeMiddle - centroid) < 0f) edgeNormal2D = -edgeNormal2D;
                Vector3 normal = new Vector3(edgeNormal2D.x, edgeNormal2D.y, 0f);

                // UV coordinates: around the outline (u) and along the length (v)
                float u0 = perimeterSoFar / uvTileSize;
                perimeterSoFar += edge.magnitude;
                float u1 = perimeterSoFar / uvTileSize;
                float v0 = zStart / uvTileSize;
                float v1 = zEnd / uvTileSize;

                AddQuad(
                    new Vector3(p0.x, p0.y, zStart), new Vector3(p0.x, p0.y, zEnd),
                    new Vector3(p1.x, p1.y, zEnd), new Vector3(p1.x, p1.y, zStart),
                    normal,
                    new Vector2(u0, v0), new Vector2(u0, v1), new Vector2(u1, v1), new Vector2(u1, v0),
                    submesh);
            }

            // Flat end caps at both ends of the extrusion
            AddOutlineCap(outline, centroid, zStart, Vector3.back, submesh, uvTileSize);
            AddOutlineCap(outline, centroid, zEnd, Vector3.forward, submesh, uvTileSize);
        }

        // Fills the outline with a fan of triangles at a given Z position
        private void AddOutlineCap(Vector2[] outline, Vector2 centroid, float z, Vector3 normal, int submesh, float uvTileSize)
        {
            int centerIndex = AddVertex(new Vector3(centroid.x, centroid.y, z), normal, centroid / uvTileSize);
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 p0 = outline[i];
                Vector2 p1 = outline[(i + 1) % outline.Length];
                int i0 = AddVertex(new Vector3(p0.x, p0.y, z), normal, p0 / uvTileSize);
                int i1 = AddVertex(new Vector3(p1.x, p1.y, z), normal, p1 / uvTileSize);
                AddTriangleFacing(centerIndex, i0, i1, normal, submesh);
            }
        }

        // Adds a rounded blob (an ellipsoid: a sphere stretched by "radii" on each axis).
        // Used for tree crowns and bushes.
        //   rings      - number of horizontal bands from bottom to top (more = rounder)
        //   segments   - number of slices around (more = rounder)
        //   lumpiness  - 0 = perfectly smooth; 0.15 = bumpy like a clump of leaves
        //   seed       - changes where the bumps are, so neighbouring blobs do not look identical
        public void AddEllipsoid(Vector3 center, Vector3 radii, int rings, int segments, int submesh,
            float lumpiness = 0f, int seed = 0, float uvTileSize = 1f)
        {
            // Builds the grid of points: ring 0 is the bottom pole, ring "rings" is the top pole
            int[,] index = new int[rings + 1, segments + 1];
            for (int ring = 0; ring <= rings; ring++)
            {
                // Angle from the bottom pole (0) to the top pole (PI)
                float polar = Mathf.PI * ring / rings;
                float ringRadius = Mathf.Sin(polar);
                float height = -Mathf.Cos(polar);

                for (int seg = 0; seg <= segments; seg++)
                {
                    float azimuth = 2f * Mathf.PI * seg / segments;

                    // Direction of this point on a unit sphere
                    Vector3 direction = new Vector3(Mathf.Cos(azimuth) * ringRadius, height, Mathf.Sin(azimuth) * ringRadius);

                    // A repeatable random bump. The last slice uses the same bump as the first so there is no seam,
                    // and the poles get no bump so they stay closed.
                    float bump = 0f;
                    if (ring > 0 && ring < rings)
                    {
                        bump = (LumpHash(seg % segments, ring, seed) - 0.5f) * 2f * lumpiness;
                    }

                    Vector3 position = center + Vector3.Scale(direction, radii) * (1f + bump);

                    // The normal of a stretched sphere: divide by the radii (then normalise)
                    Vector3 normal = new Vector3(direction.x / radii.x, direction.y / radii.y, direction.z / radii.z).normalized;

                    // Texture coordinates wrap around the blob, measured roughly in meters
                    Vector2 uv = new Vector2(seg / (float)segments * 2f * Mathf.PI * radii.x, ring / (float)rings * Mathf.PI * radii.y) / uvTileSize;
                    index[ring, seg] = AddVertex(position, normal, uv);
                }
            }

            // Connects the grid into quads (two triangles each), all facing outwards
            for (int ring = 0; ring < rings; ring++)
            {
                for (int seg = 0; seg < segments; seg++)
                {
                    int a = index[ring, seg];
                    int b = index[ring + 1, seg];
                    int c = index[ring + 1, seg + 1];
                    int d = index[ring, seg + 1];

                    // Outward direction at the middle of this quad, used to face the triangles correctly
                    Vector3 middle = (vertices[a] + vertices[c]) * 0.5f - currentMatrix.MultiplyPoint3x4(center);
                    Vector3 outward = currentMatrix.inverse.MultiplyVector(middle);
                    AddTriangleFacing(a, b, c, outward, submesh);
                    AddTriangleFacing(a, c, d, outward, submesh);
                }
            }
        }

        // A repeatable pseudo-random number between 0 and 1 for the bumps on a blob
        private static float LumpHash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 73856093 ^ y * 19349663 ^ seed * 83492791;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        // Turns everything collected so far into a real Unity Mesh
        public Mesh Build(string meshName)
        {
            Mesh mesh = new Mesh { name = meshName };

            // Big meshes need 32-bit indices (more than 65,535 vertices)
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;

            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);

            // Copy each material slot's triangles into its submesh
            mesh.subMeshCount = submeshTriangles.Count;
            for (int i = 0; i < submeshTriangles.Count; i++)
            {
                mesh.SetTriangles(submeshTriangles[i], i);
            }

            mesh.RecalculateBounds();  // needed so the camera knows when the mesh is on screen

            // The curved-world shader moves far-away things sideways and up (see CurvedWorld.hlsl), but the
            // camera decides what to draw from the unbent bounds. Making the bounds wider means nothing is
            // wrongly skipped when the road bends it into view.
            Bounds bounds = mesh.bounds;
            bounds.Expand(new Vector3(CurveBoundsMargin * 2f, CurveBoundsMargin, 0f));
            mesh.bounds = bounds;
            mesh.RecalculateTangents(); // needed for normal maps (surface bumps) to light correctly
            return mesh;
        }
    }
}
