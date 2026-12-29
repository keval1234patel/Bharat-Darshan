using System.Collections.Generic;
using InfiniteRoad.Journey;
using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // RoadsideSigns builds the big boards that stand beside the highway, styled like real Indian road signs:
    //   - green boards with white letters for towns ("JHANSI - WELCOME - UTTAR PRADESH") and for the
    //     distance to the destination ("DELHI - 320 km")
    //   - brown boards for famous places, as India uses for tourist sights ("Gwalior Fort - FORT - 8 km ←")
    // The lettering uses Unity's TextMesh with the "Curved Text" shader, so it bends with the road.
    public static class RoadsideSigns
    {
        // ---------- Board measurements (meters) ----------

        // Distance from the road centre to the edge of a board nearest the road. A board that is made wider
        // for a long name grows AWAY from the road from here, so it never hangs over the lanes.
        private const float BoardInnerEdgeX = 4.8f;

        // Boards are turned this much towards the road (degrees), so they face the runner and can be read
        // from further away and for longer (a board standing square to the road is seen almost edge-on at speed)
        private const float BoardTiltDegrees = 20f;

        // Height of the bottom edge of the board (well above the runner and parked vehicles)
        private const float BoardBottom = 2.6f;

        // Normal size of a town/distance board, and of a (longer) tourist board (20 % bigger than at first,
        // so the letters are easier to read while running)
        private static readonly Vector2 GreenBoardSize = new Vector2(5.3f, 2.3f);
        private static readonly Vector2 BrownBoardSize = new Vector2(6.2f, 2.4f);

        // A board for a long name may grow up to this many times its normal width, so its letters stay big
        private const float MaxWidenFactor = 1.6f;

        // A name too long even for the widest board is written on two lines; the board is then this much taller
        private const float TwoLineHeightFactor = 1.55f;

        // Share of the board's height used by the name (one line), and by the line under it
        private const float TitleHeightShare = 0.42f;
        private const float SubtitleHeightShare = 0.2f;

        // On a two-line board: the share of the height for both name lines together, and for the line under them
        private const float TwoLineTitleHeightShare = 0.6f;
        private const float TwoLineSubtitleHeightShare = 0.14f;

        // Board widths are rounded up to steps of this many metres, so boards of nearly the same size share one mesh
        private const float WidthStep = 0.25f;

        // Width of the white border around the board face
        private const float BorderWidth = 0.07f;

        // Thickness of the board
        private const float BoardDepth = 0.08f;

        // Space kept free at the sides of the lettering
        private const float TextMargin = 0.25f;

        // Font size used to build the letters (only affects sharpness; the text is scaled to fit the board)
        private const int TextFontSize = 96;

        // Colour of the lettering
        private static readonly Color TextColor = new Color(0.97f, 0.97f, 0.95f);

        // Extra room added to the text's bounds so the camera never skips it when the road bends it into view
        private const float CurveBoundsMargin = 90f;

        // Material slots of the board mesh: 0 = white border, 1 = board face colour, 2 = steel posts
        private const int SlotBorder = 0, SlotFace = 1, SlotPost = 2;

        // Shared board meshes, one per board size (width step and height), built the first time each is needed
        private static readonly Dictionary<Vector2, Mesh> boardMeshes = new Dictionary<Vector2, Mesh>();

        // The lettering material: the theme's Curved Text material, with the font's letter atlas plugged in
        private static Material textMaterial;

        // Builds one board in a road chunk.
        //   parent - the chunk it belongs to (it is removed together with the chunk)
        //   localZ - where along the chunk it stands
        public static void Create(Transform parent, WorldTheme theme, RoadSign sign, float localZ)
        {
            bool brown = sign.kind == RoadSignKind.Landmark;
            float side = sign.rightSide ? 1f : -1f;

            // Size the board for its name: wider for a long name, and two lines (a taller board) for a very long one
            string title = sign.title ?? "";
            Vector2 size = FitBoard(brown ? BrownBoardSize : GreenBoardSize, ref title, out bool twoLines);

            GameObject board = new GameObject("Board " + sign.title);
            board.transform.SetParent(parent, false);
            board.transform.localPosition = new Vector3(side * (BoardInnerEdgeX + size.x * 0.5f), 0f, localZ);
            board.transform.localRotation = Quaternion.Euler(0f, side * BoardTiltDegrees, 0f); // turned to face the runner

            // The board and its posts (one shared mesh per board size)
            if (!boardMeshes.TryGetValue(size, out Mesh mesh) || mesh == null)
            {
                mesh = BuildBoardMesh(size);
                boardMeshes[size] = mesh;
            }
            board.AddComponent<MeshFilter>().sharedMesh = mesh;
            board.AddComponent<MeshRenderer>().sharedMaterials = new[] { theme.plasticWhite, brown ? theme.signBrown : theme.signGreen, theme.galvanized };

            // The lettering, on the face of the board that looks at the runner
            float faceZ = -BoardDepth * 0.5f - 0.02f;
            float textWidth = size.x - TextMargin * 2f;
            float titleShare = twoLines ? TwoLineTitleHeightShare : TitleHeightShare;
            float subtitleShare = twoLines ? TwoLineSubtitleHeightShare : SubtitleHeightShare;
            float titleCenterY = BoardBottom + size.y * (twoLines ? 0.6f : 0.64f);
            float subtitleCenterY = BoardBottom + size.y * (twoLines ? 0.17f : 0.24f);
            AddText(board.transform, theme, title, new Vector3(0f, titleCenterY, faceZ), textWidth, size.y * titleShare, FontStyle.Bold);
            AddText(board.transform, theme, sign.subtitle, new Vector3(0f, subtitleCenterY, faceZ), textWidth, size.y * subtitleShare, FontStyle.Normal);
        }

        // Works out the size of a board for its name, so the letters stay big:
        //  1) a short name keeps the normal board;
        //  2) a longer one makes the board wider (up to MaxWidenFactor times);
        //  3) a name too long even for that is split onto two lines, on a taller board.
        //   normalSize - the board's normal size
        //   title      - the name; on return it holds a line break ("\n") when it was split
        //   twoLines   - true when the name was split
        private static Vector2 FitBoard(Vector2 normalSize, ref string title, out bool twoLines)
        {
            twoLines = false;
            float maxWidth = normalSize.x * MaxWidenFactor;
            float letterHeight = normalSize.y * TitleHeightShare;            // the height the name is meant to have
            float wanted = TextAspect(title) * letterHeight + TextMargin * 2f; // board width that gives it that height

            if (wanted > maxWidth && title.IndexOf(' ') > 0)
            {
                // Too long: split at the space nearest the middle, so both lines are about as long
                int middle = title.Length / 2;
                int split = -1;
                for (int i = 0; i < title.Length; i++)
                {
                    if (title[i] == ' ' && (split < 0 || Mathf.Abs(i - middle) < Mathf.Abs(split - middle))) split = i;
                }
                string first = title.Substring(0, split), second = title.Substring(split + 1);
                title = first + "\n" + second;
                twoLines = true;

                float tallHeight = normalSize.y * TwoLineHeightFactor;
                float lineHeight = tallHeight * TwoLineTitleHeightShare * 0.5f;
                wanted = Mathf.Max(TextAspect(first), TextAspect(second)) * lineHeight + TextMargin * 2f;
                return new Vector2(RoundWidth(Mathf.Clamp(wanted, normalSize.x, maxWidth)), tallHeight);
            }
            return new Vector2(RoundWidth(Mathf.Clamp(wanted, normalSize.x, maxWidth)), normalSize.y);
        }

        // Rounds a board width up to the next WidthStep (so similar boards share a mesh)
        private static float RoundWidth(float width)
        {
            return Mathf.Ceil(width / WidthStep) * WidthStep;
        }

        // How many times wider than tall a line of bold lettering is (from the font's letter widths)
        private static float TextAspect(string content)
        {
            if (string.IsNullOrEmpty(content)) return 0f;
            Font font = GameFont.Get();
            if (font == null) return content.Length * 0.6f; // no font (should not happen): about 0.6 of a letter height each
            font.RequestCharactersInTexture(content, TextFontSize, FontStyle.Bold);
            float width = 0f;
            foreach (char letter in content)
            {
                if (font.GetCharacterInfo(letter, out CharacterInfo info, TextFontSize, FontStyle.Bold)) width += info.advance;
            }
            return width / TextFontSize;
        }

        // Builds a board without posts, for overhead gantries: a white border and a green face centred on
        // localCenter, facing the runner, with a big title line and a smaller line under it.
        //   ownedMeshes - the board mesh is added here so its owner can free it later
        public static GameObject CreatePanel(Transform parent, WorldTheme theme, Vector3 localCenter, Vector2 size,
            string title, string subtitle, List<Mesh> ownedMeshes)
        {
            GameObject panel = new GameObject("Panel " + title);
            panel.transform.SetParent(parent, false);
            panel.transform.localPosition = localCenter;

            // White border (the whole board), then the green face just in front of it
            MeshBuilder builder = new MeshBuilder(2);
            builder.AddBox(Vector3.zero, new Vector3(size.x, size.y, BoardDepth), SlotBorder);
            builder.AddBox(new Vector3(0f, 0f, -BoardDepth * 0.5f - 0.005f),
                new Vector3(size.x - BorderWidth * 2f, size.y - BorderWidth * 2f, 0.01f), SlotFace);
            Mesh mesh = builder.Build("OverheadPanel");
            ownedMeshes?.Add(mesh);
            panel.AddComponent<MeshFilter>().sharedMesh = mesh;
            panel.AddComponent<MeshRenderer>().sharedMaterials = new[] { theme.plasticWhite, theme.signGreen };

            // Title in the upper part, the smaller line in the lower part
            float faceZ = -BoardDepth * 0.5f - 0.02f;
            float textWidth = size.x - TextMargin * 2f;
            AddText(panel.transform, theme, title, new Vector3(0f, size.y * 0.14f, faceZ), textWidth, size.y * 0.42f, FontStyle.Bold);
            AddText(panel.transform, theme, subtitle, new Vector3(0f, -size.y * 0.27f, faceZ), textWidth, size.y * 0.22f, FontStyle.Normal);
            return panel;
        }

        // Adds one line of lettering, scaled down if needed so it fits inside maxWidth x maxHeight
        private static void AddText(Transform board, WorldTheme theme, string content, Vector3 localPosition,
            float maxWidth, float maxHeight, FontStyle style)
        {
            if (string.IsNullOrEmpty(content)) return;

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(board, false);
            textObject.transform.localPosition = localPosition;

            Font font = GameFont.Get();
            TextMesh text = textObject.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = TextFontSize;
            text.fontStyle = style;
            text.characterSize = 0.1f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.color = TextColor;
            text.text = content;

            MeshRenderer textRenderer = textObject.GetComponent<MeshRenderer>();
            textRenderer.sharedMaterial = GetTextMaterial(theme, font);
            textRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Scale the text so it fills the space without spilling over the board's edges
            Vector2 textSize = MeasureText(textRenderer, font, content, style);
            if (textSize.x > 0.0001f && textSize.y > 0.0001f)
            {
                float scale = Mathf.Min(maxWidth / textSize.x, maxHeight / textSize.y);
                textObject.transform.localScale = Vector3.one * scale;
            }

            // Wider bounds, so the camera keeps drawing the text when the curved road moves it sideways
            Bounds wide = textRenderer.localBounds;
            wide.Expand(new Vector3(CurveBoundsMargin * 2f / Mathf.Max(textObject.transform.localScale.x, 0.0001f), 0f, 0f));
            textRenderer.localBounds = wide;
        }

        // The size of a line of text before scaling (in the text object's own units).
        // Uses the generated text mesh when it is ready; otherwise adds up the letter widths from the font.
        private static Vector2 MeasureText(MeshRenderer textRenderer, Font font, string content, FontStyle style)
        {
            Bounds bounds = textRenderer.localBounds;
            if (bounds.size.x > 0.0001f && bounds.size.y > 0.0001f) return new Vector2(bounds.size.x, bounds.size.y);

            // TextMesh draws one font pixel as (characterSize / 10) units
            const float unitsPerPixel = 0.1f * 0.1f;
            font.RequestCharactersInTexture(content, TextFontSize, style);
            float width = 0f;
            foreach (char letter in content)
            {
                if (font.GetCharacterInfo(letter, out CharacterInfo info, TextFontSize, style)) width += info.advance;
            }
            return new Vector2(width * unitsPerPixel, TextFontSize * unitsPerPixel);
        }

        // Returns the lettering material, created once from the theme's Curved Text material
        private static Material GetTextMaterial(WorldTheme theme, Font font)
        {
            if (textMaterial == null)
            {
                if (theme.signText == null)
                {
                    // Without the material the letters cannot be drawn correctly; use the font's own material instead
                    Debug.LogWarning("Bharat Darshan: WorldTheme has no sign text material. Run Bharat Darshan > Build Game.");
                    return font.material;
                }
                textMaterial = new Material(theme.signText) { name = "SignText (runtime)" };
                textMaterial.mainTexture = font.material.mainTexture;

                // The font's letter atlas is rebuilt (and replaced) when new letters are needed: follow it
                Font.textureRebuilt += rebuiltFont =>
                {
                    if (rebuiltFont == font && textMaterial != null) textMaterial.mainTexture = font.material.mainTexture;
                };
            }
            return textMaterial;
        }

        // Builds a board: two steel posts, a white border and the coloured face, standing on the ground at x = 0
        private static Mesh BuildBoardMesh(Vector2 size)
        {
            MeshBuilder builder = new MeshBuilder(3);
            const float postRadius = 0.07f;
            float centerY = BoardBottom + size.y * 0.5f;

            // Posts from the ground to the top of the board
            foreach (float x in new[] { -size.x * 0.32f, size.x * 0.32f })
            {
                builder.AddCylinder(new Vector3(x, -0.05f, BoardDepth), postRadius, BoardBottom + size.y + 0.05f, 10, SlotPost);
            }

            // White border (the whole board), then the coloured face just in front of it
            builder.AddBox(new Vector3(0f, centerY, 0f), new Vector3(size.x, size.y, BoardDepth), SlotBorder);
            builder.AddBox(new Vector3(0f, centerY, -BoardDepth * 0.5f - 0.005f),
                new Vector3(size.x - BorderWidth * 2f, size.y - BorderWidth * 2f, 0.01f), SlotFace);
            return builder.Build("RoadBoard");
        }
    }
}
