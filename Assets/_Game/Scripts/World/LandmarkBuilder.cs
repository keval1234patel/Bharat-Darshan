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
            "Stadium", "Statue", "Dam", "Caves", "Observatory", "Stepwell", "Gate", "Truss",
            "Monastery", "Gurdwara", "Church", "Dome", "Waterfall", "Tunnel", "Pass"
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
                case "Monastery": BuildMonastery(builder); break;
                case "Gurdwara": BuildGurdwara(builder); break;
                case "Church": BuildChurch(builder); break;
                case "Dome": BuildDome(builder); break;
                case "Waterfall": BuildWaterfall(builder); break;
                case "Tunnel": BuildTunnel(builder); break;
                case "Pass": BuildPass(builder); break;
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

            // The sanctum and its tower (shikhara): one smooth, curving spire with eight ribbed sides, narrowing
            // towards the top like a bud, with thin bands of the second colour where the stone courses are.
            // Four smaller spires (urushringas) lean against its lower part, as on real Nagara-style temples.
            // On top sit the round ribbed stone (amalaka) and the gold pot (kalasha).
            Block(b, 0f, 2f, 5f, 11f, 7f, 11f, Main);
            float top = AddShikhara(b, new Vector3(0f, 9f, 5f), 6.5f, 20f, 8);
            const float miniHeight = 9f, miniRadius = 2.4f, miniOffset = 4.6f;
            foreach (Vector2 corner in new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) })
            {
                Vector3 miniBase = new Vector3(corner.x * miniOffset, 9f, 5f + corner.y * miniOffset);
                float miniTop = AddShikhara(b, miniBase, miniRadius, miniHeight, 6);
                b.AddEllipsoid(new Vector3(miniBase.x, miniTop + 0.3f, miniBase.z), new Vector3(0.9f, 0.35f, 0.9f), 5, 10, Accent);
            }
            b.AddEllipsoid(new Vector3(0f, top + 0.6f, 5f), new Vector3(2.4f, 0.9f, 2.4f), 6, 12, Accent);
            Finial(b, new Vector3(0f, top + 1.3f, 5f), 3f);

            // A flag on a thin pole
            b.AddCylinder(new Vector3(0.4f, top + 1.3f, 5f), 0.08f, 5f, 6, Main);
            Block(b, 1.4f, top + 4.8f, 5f, 2f, 1.2f, 0.1f, Accent);
        }

        // One curved temple spire (shikhara) standing on "basePoint". It is made of short sections whose radius
        // follows a bud-like curve, each section's top matching the next one's bottom, so the outline is one
        // smooth line instead of a stack of rings. "sides" gives the ribbed look of carved stone (8 = octagonal).
        // Returns the height where the spire ends (for the amalaka on top).
        private static float AddShikhara(MeshBuilder b, Vector3 basePoint, float baseRadius, float height, int sides)
        {
            const int sections = 12;         // more sections = a smoother curve
            const float topShare = 0.25f;    // the top is this share of the base width
            const float curvePower = 1.8f;   // >1: straight-sided low down, curving in near the top
            const int bandEvery = 3;         // a thin band in the second colour every few sections
            float sectionHeight = height / sections;
            for (int i = 0; i < sections; i++)
            {
                float t0 = i / (float)sections, t1 = (i + 1) / (float)sections;
                float r0 = baseRadius * (1f - Mathf.Pow(t0, curvePower) * (1f - topShare));
                float r1 = baseRadius * (1f - Mathf.Pow(t1, curvePower) * (1f - topShare));
                Vector3 sectionBase = basePoint + Vector3.up * (i * sectionHeight);
                b.AddTaperedCylinder(sectionBase, r0, r1, sectionHeight, sides, Main);
                if (i % bandEvery == bandEvery - 1)
                {
                    // A thin, slightly wider band of the second colour (a stone course)
                    b.AddCylinder(sectionBase + Vector3.up * (sectionHeight - 0.2f), r1 * 1.04f, 0.25f, sides, Accent);
                }
            }
            return basePoint.y + height;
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

        // A Himalayan Buddhist monastery (gompa), like Thiksey or Tawang: white buildings climbing up a hillside in
        // terraces, each with a deep red band under its flat roof and rows of small dark windows, a red prayer hall
        // on top with a golden roof, and a row of white chortens (small stupas) in front.
        // Main = the white walls, Accent = the deep red bands and hall.
        private static void BuildMonastery(MeshBuilder b)
        {
            const int tiers = 4;                 // terraces climbing up the hill
            const float tierHeight = 4.5f;       // how tall each terrace is
            const float tierDepth = 9f;          // how deep each terrace is, front to back
            const float firstWidth = 36f;        // the widest, lowest terrace
            const float widthStep = 7f;          // each terrace up is this much narrower
            const float tierStepBack = 4f;       // and this much further back (so the roofs below show as steps)
            const float bandHeight = 0.9f;       // the red band under each roof
            const float windowSpacing = 3f;      // the gap between windows
            for (int i = 0; i < tiers; i++)
            {
                float width = firstWidth - i * widthStep;
                float bottom = i * tierHeight;
                float z = i * tierStepBack;
                Block(b, 0f, bottom, z, width, tierHeight, tierDepth, Main);
                Block(b, 0f, bottom + tierHeight - bandHeight, z, width + 0.4f, bandHeight, tierDepth + 0.4f, Accent);
                float front = z - tierDepth * 0.5f - 0.1f; // just in front of the wall
                for (float x = -width * 0.5f + 2.5f; x <= width * 0.5f - 2.5f; x += windowSpacing)
                {
                    Block(b, x, bottom + 1.2f, front, 1f, 1.6f, 0.3f, Dark); // a small dark window
                }
            }

            // The prayer hall on the very top: deep red walls and a golden roof
            float hallBottom = tiers * tierHeight - 0.01f;
            float hallZ = (tiers - 1) * tierStepBack;
            Block(b, 0f, hallBottom, hallZ, 10f, 5f, 7f, Accent);
            ArchFront(b, 0f, hallBottom, hallZ - 3.6f, 2.2f, 3.2f);
            Block(b, 0f, hallBottom + 5f, hallZ, 11.5f, 0.6f, 8.5f, Gold);
            for (int i = 0; i < 3; i++)
            {
                float size = 7f - i * 2.2f;
                Block(b, 0f, hallBottom + 5.6f + i * 0.9f, hallZ, size, 0.9f, size * 0.8f, Gold); // the golden roof, step by step
            }
            Finial(b, new Vector3(0f, hallBottom + 8.3f, hallZ), 2.5f);

            // White chortens in a row in front: a round base, a round body and a gold spire
            const int chortens = 5;
            const float chortenGap = 7f, chortenZ = -8f;
            for (int i = 0; i < chortens; i++)
            {
                float x = (i - (chortens - 1) * 0.5f) * chortenGap;
                b.AddCylinder(new Vector3(x, 0f, chortenZ), 1.4f, 1.5f, 12, Main);
                b.AddEllipsoid(new Vector3(x, 2.4f, chortenZ), new Vector3(1.2f, 1.1f, 1.2f), 6, 12, Main);
                b.AddCylinder(new Vector3(x, 3.3f, chortenZ), 0.3f, 1.8f, 6, Gold);
                Finial(b, new Vector3(x, 5f, chortenZ), 1f);
            }
        }

        // A Gurdwara like the Golden Temple (Harmandir Sahib): a two-storey temple of white marble below and gold
        // above, with a big golden dome and four small domed pavilions, standing in a square pool of water with a
        // causeway leading to it, and the tall Nishan Sahib flag pole beside it.
        // Main = the white marble, Accent = the gold-coloured upper storey and the flag.
        private static void BuildGurdwara(MeshBuilder b)
        {
            const float poolSize = 26f, poolDepth = 0.25f, walkWidth = 2.5f, walkHeight = 0.5f;
            Block(b, 0f, 0f, 0f, poolSize, poolDepth, poolSize, Dark); // the dark water of the pool
            float edge = poolSize * 0.5f;
            Block(b, 0f, 0f, -edge, poolSize + walkWidth * 2f, walkHeight, walkWidth, Main); // marble walkway around the pool
            Block(b, 0f, 0f, edge, poolSize + walkWidth * 2f, walkHeight, walkWidth, Main);
            Block(b, -edge, 0f, 0f, walkWidth, walkHeight, poolSize, Main);
            Block(b, edge, 0f, 0f, walkWidth, walkHeight, poolSize, Main);
            Block(b, 0f, 0f, -edge * 0.5f - 2.2f, 2.5f, 0.6f, edge - 4.4f, Main); // the causeway to the temple

            // The temple: white below, gold above, with arched doorways
            const float lowerHeight = 5f, upperHeight = 4f, templeSize = 9f;
            Block(b, 0f, poolDepth, 0f, templeSize, lowerHeight, templeSize, Main);
            ArchesAllRound(b, templeSize * 0.5f, poolDepth, 2.2f, 3.6f);
            float upperBottom = poolDepth + lowerHeight;
            Block(b, 0f, upperBottom, 0f, templeSize - 1f, upperHeight, templeSize - 1f, Accent);
            float roof = upperBottom + upperHeight;
            Block(b, 0f, roof, 0f, templeSize, 0.5f, templeSize, Gold); // the gold parapet
            OnionDome(b, new Vector3(0f, roof + 0.5f, 0f), 2.8f, Gold); // the big golden dome
            float corner = templeSize * 0.5f - 0.8f;
            foreach (Vector2 spot in new[] { new Vector2(-corner, -corner), new Vector2(corner, -corner), new Vector2(-corner, corner), new Vector2(corner, corner) })
            {
                Chhatri(b, new Vector3(spot.x, roof + 0.5f, spot.y), 1.6f, Accent, Gold);
            }

            // The Nishan Sahib: a tall pole with a triangular flag near the top
            const float poleHeight = 16f;
            Vector3 poleBase = new Vector3(edge + walkWidth, 0f, -edge);
            b.AddCylinder(poleBase, 0.18f, poleHeight, 6, Main);
            Block(b, poleBase.x + 1.3f, poleHeight - 2.6f, poleBase.z, 2.6f, 1.8f, 0.1f, Accent);
            Finial(b, poleBase + Vector3.up * poleHeight, 1.2f);
        }

        // A big old church, like the Basilica of Bom Jesus in Goa: a tall front wall with a stepped gable and a
        // cross, an arched door and windows, two square bell towers and a long hall (nave) behind with a sloping roof.
        // Main = the walls, Accent = the roof and tower tops.
        private static void BuildChurch(MeshBuilder b)
        {
            const float naveWidth = 12f, naveHeight = 10f, naveLength = 22f, naveZ = 6f;
            Block(b, 0f, 0f, naveZ, naveWidth, naveHeight, naveLength, Main);
            for (int i = 0; i < 4; i++)
            {
                // The sloping roof, made of slabs that get narrower towards the ridge
                Block(b, 0f, naveHeight + i * 0.8f, naveZ, naveWidth + 0.6f - i * 3.2f, 0.8f, naveLength + 0.4f, Accent);
            }

            // The front wall with its stepped gable and the cross on top
            const float frontZ = -5.5f, frontWidth = 16f, frontHeight = 15f, frontDepth = 1.5f;
            Block(b, 0f, 0f, frontZ, frontWidth, frontHeight, frontDepth, Main);
            Block(b, 0f, frontHeight, frontZ, 9f, 3f, frontDepth, Main);
            Block(b, 0f, frontHeight + 3f, frontZ, 4f, 2f, frontDepth, Main);
            float crossBottom = frontHeight + 5f;
            Block(b, 0f, crossBottom, frontZ, 0.4f, 3f, 0.4f, Gold);
            Block(b, 0f, crossBottom + 1.8f, frontZ, 1.8f, 0.4f, 0.4f, Gold);

            float face = frontZ - frontDepth * 0.5f;
            ArchFront(b, 0f, 0f, face, 3.5f, 6f); // the great door
            foreach (float x in new[] { -5f, 5f }) ArchFront(b, x, 1.5f, face, 1.8f, 3.6f);
            foreach (float x in new[] { -3.5f, 0f, 3.5f }) ArchFront(b, x, 8.5f, face, 1.5f, 3f);
            ArchFront(b, 0f, frontHeight + 0.6f, face, 1.4f, 2f);

            // Two bell towers at the front corners, with pointed tops
            const float towerSize = 4f, towerHeight = 18f;
            foreach (float x in new[] { -9.5f, 9.5f })
            {
                Block(b, x, 0f, frontZ + 1f, towerSize, towerHeight, towerSize, Main);
                ArchFront(b, x, towerHeight - 4f, frontZ + 1f - towerSize * 0.5f, 1.4f, 2.6f); // the bell opening
                for (int i = 0; i < 3; i++)
                {
                    float size = towerSize + 0.4f - i * 1.4f;
                    Block(b, x, towerHeight + i * 1f, frontZ + 1f, size, 1f, size, Accent);
                }
                Finial(b, new Vector3(x, towerHeight + 3f, frontZ + 1f), 1.5f);
            }
        }

        // A planetarium or science centre: a big white dome on a round base, with an entrance hall in front
        // Main = the dome, Accent = the base, the band and the entrance.
        private static void BuildDome(MeshBuilder b)
        {
            const float radius = 10f, baseHeight = 5f;
            b.AddCylinder(Vector3.zero, radius, baseHeight, 24, Accent);
            b.AddEllipsoid(new Vector3(0f, baseHeight, 0f), new Vector3(radius, radius * 0.9f, radius), 10, 24, Main);
            b.AddCylinder(new Vector3(0f, baseHeight - 0.3f, 0f), radius + 0.3f, 0.6f, 24, Accent); // the band where the dome sits
            Block(b, 0f, 0f, -radius, 7f, 4f, 5f, Accent);                                         // the entrance hall
            ArchFront(b, 0f, 0f, -radius - 2.5f, 3f, 3.2f);
            Block(b, 0f, 4f, -radius, 7.6f, 0.5f, 5.6f, Main);                                     // its flat roof
        }

        // A waterfall: a tall, rough rock cliff with white water pouring down its front in two falls, a round
        // pool at the bottom with spray rising from it, and boulders around the pool.
        // Main = the rock, Accent = the water and spray.
        private static void BuildWaterfall(MeshBuilder b)
        {
            const float cliffHeight = 24f, cliffWidth = 30f, cliffDepth = 12f;
            const float rockLumps = 0.18f;             // how rough the rock is
            const int rockSeed = 31;
            // How far in front of the cliff the falling water hangs, so the rock never hides it
            const float WaterFrontZ = -3.4f;
            // The cliff: a few big, rough rock masses side by side, the middle one tallest
            b.AddEllipsoid(new Vector3(0f, cliffHeight * 0.5f, 4f), new Vector3(cliffWidth * 0.32f, cliffHeight * 0.55f, cliffDepth * 0.5f), 8, 14, Main, rockLumps, rockSeed);
            b.AddEllipsoid(new Vector3(-10f, cliffHeight * 0.38f, 5f), new Vector3(9f, cliffHeight * 0.42f, cliffDepth * 0.55f), 8, 14, Main, rockLumps, rockSeed + 1);
            b.AddEllipsoid(new Vector3(10f, cliffHeight * 0.4f, 5f), new Vector3(9f, cliffHeight * 0.44f, cliffDepth * 0.55f), 8, 14, Main, rockLumps, rockSeed + 2);

            // The falling water: a tall, thin sheet down the cliff front, wider at the bottom, and a smaller second fall
            for (int i = 0; i < 6; i++)
            {
                float y = cliffHeight * (1f - i / 6f);
                float width = 3.2f + i * 0.45f;
                Block(b, 0f, y - cliffHeight / 6f, WaterFrontZ + i * 0.05f, width, cliffHeight / 6f + 0.2f, 0.6f, Accent);
            }
            Block(b, -7f, 2f, WaterFrontZ + 0.8f, 1.6f, 11f, 0.5f, Accent);

            // The pool and the white spray where the water lands
            b.AddEllipsoid(new Vector3(0f, 0.1f, -5f), new Vector3(11f, 0.4f, 6f), 5, 18, Accent);
            for (int i = 0; i < 5; i++)
            {
                float x = (i - 2) * 1.6f;
                b.AddEllipsoid(new Vector3(x, 1.2f + (i % 2) * 0.6f, WaterFrontZ - 1f), new Vector3(1.6f, 1.3f, 1.2f), 5, 10, Accent, 0.2f, 40 + i);
            }

            // Boulders around the pool
            Vector3[] boulders = { new Vector3(-9f, 0.8f, -9f), new Vector3(8f, 1f, -10f), new Vector3(-12f, 1.2f, -4f), new Vector3(12f, 0.9f, -5f) };
            for (int i = 0; i < boulders.Length; i++)
            {
                b.AddEllipsoid(boulders[i], new Vector3(1.8f, 1.2f, 1.5f), 5, 10, Main, 0.2f, 50 + i);
            }
        }

        // A mountain road tunnel, like the Atal Tunnel: a big, rough mountainside with a concrete portal in front,
        // its dark arched opening, the road running into it and lamps over the entrance.
        // Main = the mountain rock, Accent = the concrete portal.
        private static void BuildTunnel(MeshBuilder b)
        {
            // The mountain behind and above the entrance
            b.AddEllipsoid(new Vector3(0f, 6f, 14f), new Vector3(26f, 20f, 16f), 10, 18, Main, 0.15f, 61);
            b.AddEllipsoid(new Vector3(-16f, 4f, 10f), new Vector3(12f, 12f, 10f), 8, 14, Main, 0.15f, 62);
            b.AddEllipsoid(new Vector3(16f, 4f, 10f), new Vector3(12f, 13f, 10f), 8, 14, Main, 0.15f, 63);

            // The portal: a thick concrete front wall with a hood over the opening
            const float portalWidth = 18f, portalHeight = 11f, portalZ = -1f;
            Block(b, 0f, 0f, portalZ, portalWidth, portalHeight, 3f, Accent);
            Block(b, 0f, portalHeight, portalZ - 0.5f, portalWidth + 1f, 1.2f, 4f, Accent);         // the hood
            ArchFront(b, 0f, 0f, portalZ - 1.5f, 10f, 8.5f);                                         // the dark opening
            foreach (float x in new[] { -6.5f, 6.5f })
            {
                Block(b, x, 0f, portalZ - 2f, 1.2f, portalHeight, 1.2f, Accent);                    // side pillars
            }
            // Lamps over the entrance (gold dots that look lit)
            for (int i = 0; i < 4; i++)
            {
                b.AddEllipsoid(new Vector3(-3f + i * 2f, 9.3f, portalZ - 1.7f), Vector3.one * 0.35f, 4, 8, Gold);
            }
            // The road running into the tunnel
            Block(b, 0f, 0f, portalZ - 9f, 9f, 0.15f, 16f, Dark);
        }

        // A high mountain pass, like Baralacha La or Tanglang La: two snowy peaks with the pass between them,
        // a stone marker, a small white chorten, and strings of colourful prayer flags across the pass.
        // Main = the rock, Accent = the snow.
        private static void BuildPass(MeshBuilder b)
        {
            // Two peaks either side of the pass, each with a cap of snow
            Vector3[] peaks = { new Vector3(-13f, 0f, 6f), new Vector3(14f, 0f, 8f) };
            float[] heights = { 22f, 26f };
            for (int i = 0; i < peaks.Length; i++)
            {
                b.AddTaperedCylinder(peaks[i], 13f, 1.5f, heights[i], 9, Main);
                b.AddTaperedCylinder(peaks[i] + Vector3.up * (heights[i] * 0.6f), 13f * 0.42f + 0.3f, 1.4f, heights[i] * 0.42f, 9, Accent, true); // capped, so no hole shows at the tip
            }
            // The saddle of the pass, a low snowy ridge between them
            b.AddEllipsoid(new Vector3(0f, 2f, 8f), new Vector3(12f, 5f, 8f), 6, 14, Main, 0.12f, 71);
            b.AddEllipsoid(new Vector3(0f, 4.6f, 8f), new Vector3(10f, 2.2f, 6.5f), 5, 14, Accent, 0.1f, 72);

            // The stone marker with the pass's name (a tall, flat stone), and a small chorten beside it
            Block(b, -2.5f, 0f, -4f, 2.6f, 3.6f, 0.6f, Accent);
            b.AddCylinder(new Vector3(3f, 0f, -4f), 1.2f, 1.2f, 10, Accent);
            b.AddEllipsoid(new Vector3(3f, 1.9f, -4f), new Vector3(1f, 0.9f, 1f), 5, 10, Accent);
            Finial(b, new Vector3(3f, 2.7f, -4f), 1.2f);

            // Prayer flags: two poles with lines of small square flags between them (gold dots on the poles)
            Vector3 poleA = new Vector3(-9f, 0f, -2f), poleB = new Vector3(9f, 0f, -1f);
            const float poleHeight = 6f;
            foreach (Vector3 pole in new[] { poleA, poleB })
            {
                b.AddCylinder(pole, 0.12f, poleHeight, 6, Dark);
                Finial(b, pole + Vector3.up * poleHeight, 0.8f);
            }
            const int flags = 14;
            for (int line = 0; line < 2; line++)
            {
                for (int i = 1; i < flags; i++)
                {
                    float t = i / (float)flags;
                    Vector3 spot = Vector3.Lerp(poleA, poleB, t) + Vector3.up * (poleHeight - 0.4f - line * 1.1f - Mathf.Sin(t * Mathf.PI) * 1.2f);
                    int slot = (i + line) % 3 == 0 ? Gold : ((i + line) % 3 == 1 ? Accent : Main);
                    Block(b, spot.x, spot.y - 0.5f, spot.z, 0.7f, 0.5f, 0.05f, slot);
                }
            }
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
