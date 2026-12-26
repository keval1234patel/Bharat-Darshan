using System.Collections.Generic;
using InfiniteRoad.Journey;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // LandmarkBuilder makes the 3D models of India's famous monuments that stand beside the road when the
    // runner passes them (the Taj Mahal, the Red Fort, Charminar ...). They are built from simple shapes
    // in code, in the monument's own colours, and big enough to be seen from far away.
    //
    // Each model type ("Taj", "Fort", "Temple" ...) is built once and shared; the colours come from the
    // famous place (famous_places.json), so the same fort model is red for the Red Fort and grey for Golconda.
    // Every model is built facing local -Z, standing on y = 0, centred on its middle.
    public static class LandmarkBuilder
    {
        // ---------- Material slots ----------
        private const int Main = 0;    // the monument's main stone colour
        private const int Accent = 1;  // its second colour (domes, trims, pavilions)
        private const int Gold = 2;    // gold finials on top of domes
        private const int Dark = 3;    // deep arches, windows and doorways
        private const int SlotCount = 4;

        // Round shapes: enough detail to look smooth from a distance, low enough for phones
        private const int Rings = 8;
        private const int Segments = 16;

        // One mesh per model type, shared by every monument of that type
        private static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();

        // Re-used colour settings (the shared material is never changed)
        private static MaterialPropertyBlock paintBlock;

        // Creates the monument of a famous place under "parent".
        //   localPosition - where it stands (relative to the parent)
        //   yaw           - how it is turned (degrees), so its front faces the road and the runner
        //   scale         - 1 = normal size; monuments far from the road are made bigger so they can still be seen
        // Returns null if the place has no model.
        public static GameObject Create(Transform parent, WorldTheme theme, FamousPlace place, Vector3 localPosition, float yaw, float scale)
        {
            if (place == null || !place.HasModel) return null;
            Mesh mesh = MeshFor(place.model);
            if (mesh == null) return null; // an unknown model name in the data file: nothing is built

            GameObject monument = new GameObject("Monument " + place.title);
            monument.transform.SetParent(parent, false);
            monument.transform.localPosition = localPosition;
            monument.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            monument.transform.localScale = Vector3.one * scale;

            monument.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer meshRenderer = monument.AddComponent<MeshRenderer>();
            Material stone = theme.landmarkStone != null ? theme.landmarkStone : theme.concrete;
            Material gold = theme.coinGold != null ? theme.coinGold : theme.autoCanopy;
            meshRenderer.sharedMaterials = new[] { stone, stone, gold, theme.darkMetal };
            Paint(meshRenderer, Main, place.MainColor);
            Paint(meshRenderer, Accent, place.AccentColor);
            return monument;
        }

        // The model names this builder knows (for the editor screenshots)
        public static readonly string[] ModelNames =
        {
            "Taj", "Tomb", "Fort", "Minar", "Charminar", "Temple", "Stupa", "Palace",
            "Stadium", "Statue", "Dam", "Caves", "Observatory", "Stepwell", "Gate", "Truss"
        };

        // Colours one material slot
        private static void Paint(MeshRenderer meshRenderer, int slot, Color color)
        {
            if (paintBlock == null) paintBlock = new MaterialPropertyBlock();
            paintBlock.Clear();
            paintBlock.SetColor("_BaseColor", color);
            meshRenderer.SetPropertyBlock(paintBlock, slot);
        }

        // The mesh of a model type, from the cache or built now (null for an unknown name)
        private static Mesh MeshFor(string model)
        {
            if (meshes.TryGetValue(model, out Mesh cached) && cached != null) return cached;

            MeshBuilder builder = new MeshBuilder(SlotCount);
            switch (model)
            {
                case "Taj": BuildTaj(builder); break;
                case "Tomb": BuildTomb(builder); break;
                case "Fort": BuildFort(builder); break;
                case "Minar": BuildMinar(builder); break;
                case "Charminar": BuildCharminar(builder); break;
                case "Temple": BuildTemple(builder); break;
                case "Stupa": BuildStupa(builder); break;
                case "Palace": BuildPalace(builder); break;
                case "Stadium": BuildStadium(builder); break;
                case "Statue": BuildStatue(builder); break;
                case "Dam": BuildDam(builder); break;
                case "Caves": BuildCaves(builder); break;
                case "Observatory": BuildObservatory(builder); break;
                case "Stepwell": BuildStepwell(builder); break;
                case "Gate": BuildGate(builder); break;
                case "Truss": BuildTruss(builder); break;
                default:
                    Debug.LogWarning("Bharat Darshan: unknown monument model '" + model + "' in famous_places.json.");
                    return null;
            }
            Mesh mesh = builder.Build("Monument " + model);
            meshes[model] = mesh;
            return mesh;
        }

        // ------------------------------------------------------------------
        // Shared pieces
        // ------------------------------------------------------------------

        // A box given by its bottom-centre point (easier to stack things)
        private static void Block(MeshBuilder b, float x, float bottom, float z, float width, float height, float depth, int slot)
        {
            b.AddBox(new Vector3(x, bottom + height * 0.5f, z), new Vector3(width, height, depth), slot, 4f);
        }

        // An onion dome: a swelling bulb, a narrower top and a gold finial.
        //   baseY - where the dome sits; radius - its widest point
        private static void OnionDome(MeshBuilder b, Vector3 basePoint, float radius, int slot)
        {
            b.AddEllipsoid(basePoint + Vector3.up * (radius * 0.75f), new Vector3(radius, radius * 0.95f, radius), Rings, Segments, slot);
            b.AddEllipsoid(basePoint + Vector3.up * (radius * 1.55f), new Vector3(radius * 0.45f, radius * 0.6f, radius * 0.45f), 6, 12, slot);
            Finial(b, basePoint + Vector3.up * (radius * 2.05f), radius * 0.35f);
        }

        // A round, low dome with a finial (stupa-like or Mughal style)
        private static void RoundDome(MeshBuilder b, Vector3 basePoint, float radius, int slot)
        {
            b.AddEllipsoid(basePoint, new Vector3(radius, radius * 0.9f, radius), Rings, Segments, slot);
            Finial(b, basePoint + Vector3.up * (radius * 0.88f), radius * 0.3f);
        }

        // A gold spike with a little ball, on top of a dome
        private static void Finial(MeshBuilder b, Vector3 basePoint, float height)
        {
            b.AddCylinder(basePoint, height * 0.08f, height, 6, Gold);
            b.AddEllipsoid(basePoint + Vector3.up * (height * 0.55f), Vector3.one * (height * 0.16f), 4, 8, Gold);
        }

        // A chhatri: a small domed pavilion on four pillars (found on the roofs of forts, palaces and tombs)
        private static void Chhatri(MeshBuilder b, Vector3 basePoint, float size, int pillarSlot, int domeSlot)
        {
            float half = size * 0.4f;
            float pillarHeight = size * 0.9f;
            foreach (Vector2 corner in new[] { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(-half, half), new Vector2(half, half) })
            {
                b.AddCylinder(basePoint + new Vector3(corner.x, 0f, corner.y), size * 0.07f, pillarHeight, 6, pillarSlot);
            }
            Block(b, basePoint.x, basePoint.y + pillarHeight, basePoint.z, size * 1.1f, size * 0.12f, size * 1.1f, pillarSlot);
            OnionDome(b, basePoint + Vector3.up * (pillarHeight + size * 0.12f), size * 0.45f, domeSlot);
        }

        // A minaret: a tall round tower in stages with balconies, topped by a chhatri
        private static void Minaret(MeshBuilder b, Vector3 basePoint, float height, float radius, int slot, int balconySlot, int stages)
        {
            float stageHeight = height / stages;
            for (int i = 0; i < stages; i++)
            {
                float r = radius * (1f - i * 0.1f);
                Vector3 stageBase = basePoint + Vector3.up * (i * stageHeight);
                b.AddCylinder(stageBase, r, stageHeight, 12, slot);
                b.AddCylinder(stageBase + Vector3.up * (stageHeight - 0.5f), r * 1.35f, 0.5f, 12, balconySlot); // balcony
            }
            Chhatri(b, basePoint + Vector3.up * height, radius * 1.8f, balconySlot, balconySlot);
        }

        // A deep doorway or window in a wall that faces -Z: a dark slot with a rounded (arched) top.
        //   x, bottom, z - the middle of its bottom edge, on the wall's surface
        private static void ArchFront(MeshBuilder b, float x, float bottom, float z, float width, float height)
        {
            float straight = height - width * 0.5f;
            Block(b, x, bottom, z - 0.05f, width, straight, 0.3f, Dark);
            b.AddEllipsoid(new Vector3(x, bottom + straight, z - 0.05f), new Vector3(width * 0.5f, width * 0.55f, 0.15f), 5, 10, Dark);
        }

        // The same arch on a wall that faces sideways (-X or +X, given by "facing")
        private static void ArchSide(MeshBuilder b, float x, float bottom, float z, float width, float height, float facing)
        {
            float straight = height - width * 0.5f;
            Block(b, x + facing * 0.05f, bottom, z, 0.3f, straight, width, Dark);
            b.AddEllipsoid(new Vector3(x + facing * 0.05f, bottom + straight, z), new Vector3(0.15f, width * 0.55f, width * 0.5f), 5, 10, Dark);
        }

        // Arches on all four faces of a square block (front, back, left, right)
        private static void ArchesAllRound(MeshBuilder b, float halfSize, float bottom, float width, float height, float offset = 0f)
        {
            ArchFront(b, offset, bottom, -halfSize, width, height);
            ArchFront(b, offset, bottom, halfSize + 0.1f, width, height);
            ArchSide(b, -halfSize, bottom, offset, width, height, -1f);
            ArchSide(b, halfSize, bottom, offset, width, height, 1f);
        }

        // A row of battlements (merlons) along the top of a wall running along X
        private static void MerlonsAlongX(MeshBuilder b, float fromX, float toX, float top, float z, float depth, int slot)
        {
            const float merlonWidth = 1.2f, merlonGap = 1f, merlonHeight = 1.2f;
            for (float x = fromX + merlonWidth * 0.5f; x < toX; x += merlonWidth + merlonGap)
            {
                Block(b, x, top, z, merlonWidth, merlonHeight, depth, slot);
            }
        }

        // The same along Z
        private static void MerlonsAlongZ(MeshBuilder b, float fromZ, float toZ, float top, float x, float width, int slot)
        {
            const float merlonWidth = 1.2f, merlonGap = 1f, merlonHeight = 1.2f;
            for (float z = fromZ + merlonWidth * 0.5f; z < toZ; z += merlonWidth + merlonGap)
            {
                Block(b, x, top, z, width, merlonHeight, merlonWidth, slot);
            }
        }

        // ------------------------------------------------------------------
        // The monuments
        // ------------------------------------------------------------------

        // The Taj Mahal: white marble on a wide plinth, a great onion dome, four small domes and four minarets
        private static void BuildTaj(MeshBuilder b)
        {
            const float plinthHalf = 22f, plinthHeight = 3f;
            const float bodyHalf = 13f, bodyHeight = 16f;
            Block(b, 0f, 0f, 0f, plinthHalf * 2f, plinthHeight, plinthHalf * 2f, Main);
            Block(b, 0f, plinthHeight, 0f, bodyHalf * 2f, bodyHeight, bodyHalf * 2f, Main);

            // The great arched doorway (iwan) in the middle of each face, and two rows of smaller arches beside it
            ArchesAllRound(b, bodyHalf, plinthHeight + 1f, 8f, 13f);
            foreach (float side in new[] { -8.5f, 8.5f })
            {
                ArchesAllRound(b, bodyHalf, plinthHeight + 1f, 3.2f, 5.5f, side);
                ArchesAllRound(b, bodyHalf, plinthHeight + 8.5f, 3.2f, 5.5f, side);
            }

            // Drum and dome
            float roof = plinthHeight + bodyHeight;
            b.AddCylinder(new Vector3(0f, roof, 0f), 8f, 4f, Segments, Accent);
            OnionDome(b, new Vector3(0f, roof + 4f, 0f), 10f, Accent);

            // Four small domed pavilions on the roof corners
            foreach (float x in new[] { -9.5f, 9.5f })
            {
                foreach (float z in new[] { -9.5f, 9.5f }) Chhatri(b, new Vector3(x, roof, z), 4f, Accent, Accent);
            }

            // Four minarets at the corners of the plinth
            foreach (float x in new[] { -plinthHalf + 1.8f, plinthHalf - 1.8f })
            {
                foreach (float z in new[] { -plinthHalf + 1.8f, plinthHalf - 1.8f })
                {
                    Minaret(b, new Vector3(x, plinthHeight, z), 26f, 1.4f, Main, Accent, 3);
                }
            }
        }

        // A Mughal tomb like Humayun's Tomb: red sandstone on an arcaded platform, white marble dome and pavilions
        private static void BuildTomb(MeshBuilder b)
        {
            const float platformHalf = 24f, platformHeight = 5f;
            const float bodyHalf = 14f, bodyHeight = 14f;
            Block(b, 0f, 0f, 0f, platformHalf * 2f, platformHeight, platformHalf * 2f, Main);
            // A row of small arches all along the platform
            for (float x = -platformHalf + 3f; x < platformHalf - 2f; x += 4f)
            {
                ArchFront(b, x, 0.6f, -platformHalf, 2.2f, 3.6f);
                ArchSide(b, -platformHalf, 0.6f, x, 2.2f, 3.6f, -1f);
            }

            Block(b, 0f, platformHeight, 0f, bodyHalf * 2f, bodyHeight, bodyHalf * 2f, Main);
            ArchesAllRound(b, bodyHalf, platformHeight + 1f, 7f, 11f);
            // White marble frames around the great arches
            Block(b, 0f, platformHeight + 0.5f, -bodyHalf - 0.1f, 9f, 0.6f, 0.2f, Accent);
            Block(b, 0f, platformHeight + 12.2f, -bodyHalf - 0.1f, 9f, 0.6f, 0.2f, Accent);

            float roof = platformHeight + bodyHeight;
            b.AddCylinder(new Vector3(0f, roof, 0f), 8.5f, 3f, Segments, Main);
            RoundDome(b, new Vector3(0f, roof + 3f, 0f), 9f, Accent);
            foreach (float x in new[] { -10f, 10f })
            {
                foreach (float z in new[] { -10f, 10f }) Chhatri(b, new Vector3(x, roof, z), 4f, Main, Accent);
            }
        }

        // A great fort (Red Fort, Gwalior, Golconda ...): a long battlemented wall with round bastions,
        // a tall gateway crowned by pavilions, and palace buildings rising behind
        private static void BuildFort(MeshBuilder b)
        {
            const float wallHalf = 36f, wallHeight = 12f, wallDepth = 3f, depthBack = 30f;
            // Front wall and the two side walls going back
            Block(b, 0f, 0f, 0f, wallHalf * 2f, wallHeight, wallDepth, Main);
            MerlonsAlongX(b, -wallHalf, wallHalf, wallHeight, -wallDepth * 0.3f, 1f, Main);
            foreach (float side in new[] { -1f, 1f })
            {
                Block(b, side * wallHalf, 0f, depthBack * 0.5f, wallDepth, wallHeight, depthBack, Main);
                MerlonsAlongZ(b, 0f, depthBack, wallHeight, side * (wallHalf + 0.3f), 1f, Main);
            }

            // Round bastions along the front
            foreach (float x in new[] { -wallHalf, -wallHalf * 0.45f, wallHalf * 0.45f, wallHalf })
            {
                b.AddCylinder(new Vector3(x, 0f, -0.5f), 4f, wallHeight + 2f, Segments, Main);
                Chhatri(b, new Vector3(x, wallHeight + 2f, -0.5f), 3.2f, Accent, Accent);
            }

            // The gateway: a tall block with a deep arch and two pavilions on top
            const float gateHalf = 7f, gateHeight = 19f;
            Block(b, 0f, 0f, -1f, gateHalf * 2f, gateHeight, 6f, Main);
            ArchFront(b, 0f, 0f, -4f, 5f, 10f);
            Block(b, 0f, gateHeight, -1f, gateHalf * 2f + 1f, 0.8f, 7f, Accent);
            Chhatri(b, new Vector3(-3.5f, gateHeight + 0.8f, -2f), 3.5f, Accent, Accent);
            Chhatri(b, new Vector3(3.5f, gateHeight + 0.8f, -2f), 3.5f, Accent, Accent);
            // Small windows in a row along the gate
            for (float x = -5f; x <= 5f; x += 2.5f) ArchFront(b, x, 13.5f, -4f, 1.2f, 2.4f);

            // Palace buildings inside, with their own pavilions
            Block(b, -12f, 0f, 16f, 24f, 20f, 14f, Main);
            Block(b, 14f, 0f, 18f, 18f, 16f, 12f, Accent);
            for (float x = -22f; x <= -2f; x += 4f) ArchFront(b, x, 14f, 8.9f, 1.6f, 3f);
            Chhatri(b, new Vector3(-18f, 20f, 12f), 4f, Accent, Accent);
            Chhatri(b, new Vector3(-6f, 20f, 12f), 4f, Accent, Accent);
            RoundDome(b, new Vector3(14f, 16f, 18f), 4.5f, Accent);
        }

        // Qutub Minar: a tall, fluted tower in five stages, each with a balcony
        private static void BuildMinar(MeshBuilder b)
        {
            float[] radii = { 4.2f, 3.5f, 2.9f, 2.4f, 2f };
            float[] heights = { 14f, 10f, 8f, 6f, 5f };
            float y = 0f;
            Block(b, 0f, 0f, 0f, 12f, 1.2f, 12f, Accent); // a stone platform
            y = 1.2f;
            for (int i = 0; i < radii.Length; i++)
            {
                b.AddCylinder(new Vector3(0f, y, 0f), radii[i], heights[i], Segments, Main);
                // Flutes (ribs) running up the lower stages
                if (i < 3)
                {
                    const int flutes = 12;
                    for (int f = 0; f < flutes; f++)
                    {
                        float angle = f * Mathf.PI * 2f / flutes;
                        Vector3 rib = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radii[i];
                        b.AddCylinder(new Vector3(rib.x, y, rib.z), radii[i] * 0.12f, heights[i], 6, Main);
                    }
                }
                y += heights[i];
                b.AddCylinder(new Vector3(0f, y - 0.7f, 0f), radii[i] * 1.3f, 0.7f, Segments, Accent); // balcony
            }
            Chhatri(b, new Vector3(0f, y, 0f), 3f, Accent, Accent);

            // Ruined arches of the old mosque beside it
            Block(b, -14f, 0f, 4f, 3f, 9f, 2f, Accent);
            Block(b, -8f, 0f, 4f, 3f, 9f, 2f, Accent);
            Block(b, -11f, 9f, 4f, 9f, 1.5f, 2f, Accent);
        }

        // Charminar: a square monument with a great arch on each side and a tall minaret at each corner
        private static void BuildCharminar(MeshBuilder b)
        {
            const float half = 10f, bodyHeight = 15f;
            Block(b, 0f, 0f, 0f, half * 2f, bodyHeight, half * 2f, Main);
            ArchesAllRound(b, half, 0f, 9f, 12f);
            // Upper gallery with a row of small arches, and a little dome on top
            Block(b, 0f, bodyHeight, 0f, half * 2f, 5f, half * 2f, Accent);
            for (float x = -7f; x <= 7f; x += 3.5f) ArchFront(b, x, bodyHeight + 1f, -half, 1.6f, 3f);
            RoundDome(b, new Vector3(0f, bodyHeight + 5f, 0f), 3f, Accent);
            // Four corner minarets, much taller than the body
            foreach (float x in new[] { -half, half })
            {
                foreach (float z in new[] { -half, half })
                {
                    Minaret(b, new Vector3(x, 0f, z), 33f, 1.8f, Main, Accent, 4);
                }
            }
        }

        // A Hindu temple in the northern (Nagara) style: a porch with a stepped roof and a tall curved tower (shikhara)
        private static void BuildTemple(MeshBuilder b)
        {
            Block(b, 0f, 0f, 0f, 18f, 2f, 28f, Accent); // the raised platform

            // The porch (mandapa) at the front, with a pyramid of shrinking slabs as its roof
            Block(b, 0f, 2f, -7f, 11f, 6f, 9f, Main);
            ArchFront(b, 0f, 2f, -11.5f, 3.5f, 5f);
            for (int i = 0; i < 4; i++)
            {
                float size = 12f - i * 2.6f;
                Block(b, 0f, 8f + i * 1.3f, -7f, size, 1.3f, size * 0.85f, Main);
            }

            // The sanctum and its tower: octagonal rings narrowing in a gentle curve, then the round
            // stone (amalaka) and the gold pot (kalasha) on top
            Block(b, 0f, 2f, 5f, 11f, 7f, 11f, Main);
            const int rings = 10;
            const float towerBase = 9f, ringHeight = 2f, baseRadius = 6.5f;
            for (int i = 0; i < rings; i++)
            {
                float t = i / (float)rings;
                float radius = baseRadius * (1f - Mathf.Pow(t, 1.8f) * 0.75f);
                b.AddCylinder(new Vector3(0f, towerBase + i * ringHeight, 5f), radius, ringHeight + 0.05f, 8, i % 2 == 0 ? Main : Accent);
            }
            float top = towerBase + rings * ringHeight;
            b.AddEllipsoid(new Vector3(0f, top + 0.6f, 5f), new Vector3(2.4f, 0.9f, 2.4f), 6, 12, Accent);
            Finial(b, new Vector3(0f, top + 1.3f, 5f), 3f);

            // A flag on a thin pole
            b.AddCylinder(new Vector3(0.4f, top + 1.3f, 5f), 0.08f, 5f, 6, Main);
            Block(b, 1.4f, top + 4.8f, 5f, 2f, 1.2f, 0.1f, Accent);
        }

        // The Great Stupa at Sanchi: a big stone hemisphere on a round base, a railing all around,
        // a square top with a three-tiered umbrella, and a carved gateway (torana)
        private static void BuildStupa(MeshBuilder b)
        {
            const float baseRadius = 16f, baseHeight = 3f;
            b.AddCylinder(Vector3.zero, baseRadius, baseHeight, 24, Accent);
            b.AddEllipsoid(new Vector3(0f, baseHeight, 0f), new Vector3(14.5f, 11f, 14.5f), 10, 24, Main);

            // The square railing on top (harmika) and the umbrella (chattra)
            float top = baseHeight + 10.8f;
            Block(b, 0f, top, 0f, 4f, 1.8f, 4f, Accent);
            b.AddCylinder(new Vector3(0f, top + 1.8f, 0f), 0.25f, 4.5f, 6, Accent);
            for (int i = 0; i < 3; i++)
            {
                b.AddCylinder(new Vector3(0f, top + 3f + i * 1.1f, 0f), 2.2f - i * 0.55f, 0.3f, 12, Accent);
            }

            // The stone railing around the base: posts and a top rail
            const float railRadius = 19f, railHeight = 2.6f;
            const int posts = 48;
            for (int i = 0; i < posts; i++)
            {
                float angle = i * Mathf.PI * 2f / posts;
                b.AddCylinder(new Vector3(Mathf.Cos(angle) * railRadius, 0f, Mathf.Sin(angle) * railRadius), 0.3f, railHeight, 6, Accent);
            }
            b.AddCylinder(new Vector3(0f, railHeight, 0f), railRadius + 0.3f, 0.5f, 32, Accent, false, false);

            // The gateway in front: two posts and three curved crossbeams
            const float gateZ = -railRadius - 1.5f;
            foreach (float x in new[] { -2.8f, 2.8f }) Block(b, x, 0f, gateZ, 0.9f, 8.5f, 0.9f, Main);
            for (int i = 0; i < 3; i++) Block(b, 0f, 6f + i * 1.3f, gateZ, 8.5f, 0.55f, 0.6f, Main);
        }

        // A royal palace: a long building with rows of windows, an upper storey, a grand gate and corner towers
        private static void BuildPalace(MeshBuilder b)
        {
            const float half = 22f, groundHeight = 12f, depth = 16f;
            Block(b, 0f, 0f, 0f, half * 2f, groundHeight, depth, Main);
            Block(b, 0f, groundHeight, 0f, half * 1.6f, 7f, depth - 2f, Accent);  // the upper storey
            Block(b, 0f, groundHeight + 7f, 0f, half * 1.7f, 0.6f, depth - 1f, Main); // its roof edge
            ArchFront(b, 0f, 0f, -depth * 0.5f, 5f, 9f);                          // the grand gate

            // Windows: two rows below, one row in the upper storey
            for (float x = -half + 3f; x <= half - 3f; x += 3.5f)
            {
                if (Mathf.Abs(x) < 4f) continue; // the gate is here
                ArchFront(b, x, 2f, -depth * 0.5f, 1.4f, 2.6f);
                ArchFront(b, x, 7f, -depth * 0.5f, 1.4f, 2.6f);
            }
            for (float x = -half * 0.75f; x <= half * 0.75f; x += 3f) ArchFront(b, x, groundHeight + 2f, -depth * 0.5f + 1f, 1.2f, 2.4f);

            // Corner towers with pointed tops, and pavilions along the roof
            foreach (float x in new[] { -half, half })
            {
                b.AddCylinder(new Vector3(x, 0f, -depth * 0.5f), 3f, groundHeight + 10f, Segments, Main);
                for (int i = 0; i < 4; i++)
                {
                    b.AddCylinder(new Vector3(x, groundHeight + 10f + i * 1.4f, -depth * 0.5f), 3.2f - i * 0.8f, 1.4f, Segments, Accent);
                }
                Finial(b, new Vector3(x, groundHeight + 15.6f, -depth * 0.5f), 2.5f);
            }
            Chhatri(b, new Vector3(-8f, groundHeight + 7.6f, -2f), 3.5f, Main, Accent);
            Chhatri(b, new Vector3(8f, groundHeight + 7.6f, -2f), 3.5f, Main, Accent);
        }

        // A huge cricket stadium: an oval bowl of tilted stands, a blue roof ring and four floodlight towers
        private static void BuildStadium(MeshBuilder b)
        {
            const int pieces = 36;
            const float radiusX = 50f, radiusZ = 40f, standHeight = 16f, standDepth = 14f;
            for (int i = 0; i < pieces; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI * 2f / pieces;
                Vector3 direction = new Vector3(Mathf.Cos(angle) * radiusX, 0f, Mathf.Sin(angle) * radiusZ);
                float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                float arc = 2f * Mathf.PI * Mathf.Sqrt((radiusX * radiusX + radiusZ * radiusZ) * 0.5f) / pieces + 0.6f;
                // Each stand leans outwards like the seating of a bowl
                b.SetTransform(direction, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(28f, 0f, 0f));
                b.AddBox(new Vector3(0f, standHeight * 0.5f, 0f), new Vector3(arc, standHeight, standDepth * 0.4f), Main);
                b.SetTransform(direction + direction.normalized * 6f + Vector3.up * (standHeight + 1f), Quaternion.Euler(0f, yaw, 0f));
                b.AddBox(Vector3.zero, new Vector3(arc + 1f, 1.2f, standDepth), Accent); // the roof ring
            }
            b.ResetTransform();

            // Floodlight towers
            foreach (float x in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -1f, 1f })
                {
                    Vector3 basePoint = new Vector3(x * radiusX * 0.95f, 0f, z * radiusZ * 0.95f);
                    b.AddCylinder(basePoint, 0.8f, 42f, 8, Accent);
                    Block(b, basePoint.x, 42f, basePoint.z, 6f, 3f, 1.2f, Gold);
                }
            }
        }

        // A giant bronze statue on a tall stone pedestal (the Kempegowda statue holds a sword up high)
        private static void BuildStatue(MeshBuilder b)
        {
            Block(b, 0f, 0f, 0f, 12f, 5f, 12f, Accent);
            Block(b, 0f, 5f, 0f, 8f, 5f, 8f, Accent);
            const float feet = 10f;
            foreach (float x in new[] { -1f, 1f })
            {
                b.AddCylinder(new Vector3(x, feet, 0f), 0.9f, 8f, 10, Main);   // legs
            }
            b.AddEllipsoid(new Vector3(0f, feet + 11.5f, 0f), new Vector3(2.4f, 4.2f, 1.8f), Rings, Segments, Main); // body
            b.AddEllipsoid(new Vector3(0f, feet + 8.2f, 0f), new Vector3(2.6f, 1.6f, 2f), 6, 12, Main);             // a robe at the hips
            b.AddEllipsoid(new Vector3(0f, feet + 17f, 0f), new Vector3(1.3f, 1.5f, 1.3f), 6, 12, Main);            // head
            b.AddEllipsoid(new Vector3(0f, feet + 18.4f, 0f), new Vector3(1.6f, 0.9f, 1.6f), 6, 12, Main);          // turban

            // Left arm down, right arm raised with a sword
            b.SetTransform(new Vector3(-2.2f, feet + 14.5f, 0f), Quaternion.Euler(0f, 0f, -170f));
            b.AddCylinder(Vector3.zero, 0.6f, 6f, 8, Main);
            b.SetTransform(new Vector3(2.2f, feet + 14.5f, 0f), Quaternion.Euler(0f, 0f, -30f));
            b.AddCylinder(Vector3.zero, 0.6f, 6f, 8, Main);
            b.SetTransform(new Vector3(5.2f, feet + 19.6f, 0f), Quaternion.Euler(0f, 0f, -15f));
            b.AddBox(new Vector3(0f, 4f, 0f), new Vector3(0.35f, 8f, 0.8f), Main);
            b.ResetTransform();
        }

        // A big river dam: a long concrete wall with rows of sluice gates and a lake behind it
        private static void BuildDam(MeshBuilder b)
        {
            const float half = 60f, height = 20f, thickness = 8f;
            Block(b, 0f, 0f, 0f, half * 2f, height, thickness, Main);
            for (float x = -half + 6f; x <= half - 6f; x += 8f)
            {
                Block(b, x, 6f, -thickness * 0.5f - 0.1f, 5f, 7f, 0.3f, Dark);    // gate
                Block(b, x + 4f, 0f, -thickness * 0.5f - 1f, 1.5f, height + 2f, 2f, Main); // pier between gates
            }
            Block(b, 0f, height, 0f, half * 2f, 1f, thickness + 1f, Accent); // the road along the top
            Block(b, 0f, height - 3f, thickness * 0.5f + 30f, half * 2f, 0.5f, 60f, Accent); // the lake (seen over the wall)
        }

        // Rock-cut caves: a rocky hill with a carved cliff face holding three floors of pillared caves
        private static void BuildCaves(MeshBuilder b)
        {
            b.AddEllipsoid(new Vector3(0f, 0f, 10f), new Vector3(30f, 17f, 18f), 7, 14, Main, 0.08f, 7, 6f);
            Block(b, 0f, 0f, -6f, 32f, 14f, 3f, Main);
            for (int floor = 0; floor < 3; floor++)
            {
                float bottom = 1f + floor * 4.4f;
                for (float x = -12f; x <= 12f; x += 4f)
                {
                    Block(b, x, bottom, -7.6f, 3f, 3.2f, 0.4f, Dark);     // cave opening
                    Block(b, x + 2f, bottom, -7.8f, 0.6f, 3.2f, 0.6f, Accent); // pillar between openings
                }
            }
        }

        // Jantar Mantar: a giant sundial (a huge sloping wall with a staircase) between two curved quarter-circle walls
        private static void BuildObservatory(MeshBuilder b)
        {
            // The sloping wall (gnomon): a triangle 22 m high, built as an extrusion turned to run front to back
            Vector2[] triangle = { new Vector2(-14f, 0f), new Vector2(14f, 0f), new Vector2(14f, 22f) };
            b.SetTransform(Vector3.zero, Quaternion.Euler(0f, -90f, 0f));
            b.AddExtrusion(triangle, -1.6f, 1.6f, Main, 4f);
            b.ResetTransform();
            // The staircase up its slope (white edge stripes)
            for (int i = 0; i < 12; i++)
            {
                float t = i / 12f;
                Block(b, 0f, t * 22f - 0.2f, -14f + t * 28f, 3.4f, 0.4f, 1f, Accent);
            }

            // Two quarter-circle walls on each side, where the shadow tells the time
            const int pieces = 10;
            const float radius = 12f;
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < pieces; i++)
                {
                    float angle = (i + 0.5f) / pieces * Mathf.PI * 0.5f;
                    float z = -Mathf.Cos(angle) * radius + 2f;
                    float height = 2f + Mathf.Sin(angle) * radius;
                    Block(b, side * 6f, 0f, z, 3f, height, radius * Mathf.PI * 0.5f / pieces + 0.1f, Main);
                    Block(b, side * 6f, height, z, 3.2f, 0.3f, radius * Mathf.PI * 0.5f / pieces + 0.1f, Accent);
                }
            }
            // A small round instrument in front
            b.AddCylinder(new Vector3(-12f, 0f, -12f), 4f, 2.5f, Segments, Main);
            b.AddCylinder(new Vector3(-12f, 2.5f, -12f), 4.2f, 0.3f, Segments, Accent);
        }

        // A stepwell (baori): a raised square well with a criss-cross pattern of steps on its walls
        // and a pillared pavilion along the back
        private static void BuildStepwell(MeshBuilder b)
        {
            const float half = 16f, height = 5f;
            Block(b, 0f, 0f, 0f, half * 2f, height, half * 2f, Main);
            // The famous zig-zag steps, shown on the front and side walls as rows of little stepped triangles
            for (int row = 0; row < 4; row++)
            {
                for (float x = -half + 2f; x < half - 1f; x += 4f)
                {
                    for (int step = 0; step <= row % 2 + 1; step++)
                    {
                        Block(b, x, 0.4f + row * 1.1f, -half - 0.15f, 3f - step * 1f, 0.5f, 0.3f, Accent);
                        Block(b, -half - 0.15f, 0.4f + row * 1.1f, x, 0.3f, 0.5f, 3f - step * 1f, Accent);
                    }
                }
            }
            // The pavilion: three floors of arches along the back
            Block(b, 0f, height, half - 3f, half * 2f, 12f, 6f, Main);
            for (int floor = 0; floor < 3; floor++)
            {
                for (float x = -half + 3f; x <= half - 3f; x += 4f) ArchFront(b, x, height + 0.6f + floor * 4f, half - 6f, 2f, 3.2f);
            }
            Chhatri(b, new Vector3(-10f, height + 12f, half - 3f), 3.5f, Accent, Accent);
            Chhatri(b, new Vector3(10f, height + 12f, half - 3f), 3.5f, Accent, Accent);
        }

        // A giant gateway like the Buland Darwaza at Fatehpur Sikri: a huge arch, a crown of little pavilions,
        // wings on both sides and a grand flight of steps in front
        private static void BuildGate(MeshBuilder b)
        {
            const float half = 15f, height = 38f, depth = 12f;
            for (int i = 0; i < 6; i++) Block(b, 0f, i * 0.8f, -depth * 0.5f - 7f + i * 1.2f, half * 2f + 6f - i, 0.8f, 6f, Accent); // steps
            float floor = 4.8f;
            Block(b, 0f, floor, 0f, half * 2f, height, depth, Main);
            ArchFront(b, 0f, floor, -depth * 0.5f, 12f, 26f);
            // White marble border around the arch
            Block(b, 0f, floor + 27f, -depth * 0.5f - 0.1f, 15f, 0.8f, 0.2f, Accent);
            foreach (float x in new[] { -7.5f, 7.5f }) Block(b, x, floor, -depth * 0.5f - 0.1f, 0.8f, 27f, 0.2f, Accent);
            // A crown of little pavilions along the top
            for (float x = -half + 2f; x <= half - 2f; x += 4.3f) Chhatri(b, new Vector3(x, floor + height, -2f), 2.6f, Accent, Accent);
            // Wings on both sides
            foreach (float side in new[] { -1f, 1f })
            {
                Block(b, side * (half + 10f), floor, 2f, 20f, 15f, depth - 2f, Main);
                for (float x = 3f; x <= 17f; x += 4f) ArchFront(b, side * (half + x), floor + 2f, 2f - (depth - 2f) * 0.5f, 2.2f, 5f);
            }
        }

        // A great steel bridge like the Howrah Bridge: two lattice towers, a deck between them and a top chord
        // that dips from the towers to the middle, with diagonal girders
        private static void BuildTruss(MeshBuilder b)
        {
            const float towerX = 40f, towerHeight = 60f, deckY = 9f, deckHalf = 70f;
            Block(b, 0f, deckY, 0f, deckHalf * 2f, 1.5f, 14f, Accent); // the deck
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float z in new[] { -6f, 6f })
                {
                    Block(b, side * towerX, 0f, z, 3f, towerHeight, 3f, Main); // tower legs
                }
                Block(b, side * towerX, towerHeight - 3f, 0f, 3f, 3f, 14f, Main); // tower top
                Block(b, side * (deckHalf - 2f), 0f, 0f, 4f, deckY, 14f, Accent); // the end piers
            }

            // The top chords and the diagonals, on both sides of the deck
            const int panels = 16;
            foreach (float z in new[] { -6f, 6f })
            {
                Vector3 previous = Vector3.zero;
                for (int i = 0; i <= panels; i++)
                {
                    float x = Mathf.Lerp(-deckHalf, deckHalf, i / (float)panels);
                    // Highest over the towers, dipping in the middle and at the ends
                    float distance = Mathf.Min(Mathf.Abs(Mathf.Abs(x) - towerX), towerX);
                    float y = towerHeight - 4f - distance * 0.85f;
                    Vector3 point = new Vector3(x, Mathf.Max(y, deckY + 4f), z);
                    if (i > 0)
                    {
                        Girder(b, previous, point, 1.2f, Main);                                   // the top chord
                        Girder(b, new Vector3(previous.x, deckY + 1f, z), point, 0.7f, Main);     // a diagonal
                    }
                    Girder(b, new Vector3(x, deckY + 1f, z), point, 0.6f, Main);                  // an upright
                    previous = point;
                }
            }
        }

        // A straight steel beam from one point to another
        private static void Girder(MeshBuilder b, Vector3 from, Vector3 to, float thickness, int slot)
        {
            Vector3 span = to - from;
            if (span.sqrMagnitude < 0.01f) return;
            b.SetTransform((from + to) * 0.5f, Quaternion.FromToRotation(Vector3.up, span.normalized));
            b.AddBox(Vector3.zero, new Vector3(thickness, span.magnitude, thickness), slot);
            b.ResetTransform();
        }
    }
}
