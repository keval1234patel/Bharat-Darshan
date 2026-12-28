using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace InfiniteRoad.EditorTools
{
    // TextureGenerator paints every texture the game needs, using code instead of image files.
    // Each surface gets:
    //   - an albedo map  (its colour)
    //   - a normal map   (small bumps and grooves that catch the light: mortar lines, tile seams)
    //   - a mask map     (how shiny each part is: glass is very shiny, brick is dull)
    // All textures tile seamlessly, so they repeat along the endless highway without visible edges.
    // It also paints an HDR golden-hour sky with clouds, used for the skybox AND for reflections.
    public static class TextureGenerator
    {
        // Size of most textures in pixels (512 keeps memory low on phones and still looks sharp)
        private const int Size = 512;

        // Where the textures are saved
        public const string Folder = "Assets/_Game/Art/Textures";

        // The direction towards the sun (also used to aim the sun light so the sky and shadows match).
        // Low in the sky (about 15 degrees) for long golden-hour shadows. It sits behind and to the left
        // of the runner, so obstacles ahead are lit from the front (easy to read) and shadows stretch ahead.
        public static readonly Vector3 SunDirection = new Vector3(-0.72f, 0.25f, -0.65f).normalized;

        // ------------------------------------------------------------------
        // Results
        // ------------------------------------------------------------------

        // A set of maps for one surface
        public class SurfaceMaps
        {
            public Texture2D albedo;   // colour
            public Texture2D normal;   // bumps
            public Texture2D mask;     // shininess (alpha) and metal (red)
        }

        // Every texture made by GenerateAll
        public class Results
        {
            public SurfaceMaps asphalt, concrete;                                          // road and concrete
            public SurfaceMaps soil, grass, fieldGreen, fieldDry, ploughed;                  // the countryside
            public SurfaceMaps bark, leaves;                                                 // trees
            public SurfaceMaps houseWall, rawBrick, shutter, shopOpen, corrugated;           // Indian buildings
            public SurfaceMaps water;                                                        // rivers
            public SurfaceMaps sand, rock, mustard;                                          // regional scenery
            public SurfaceMaps stone;                                                        // famous monuments
            public Texture2D stripesRedWhite, hazardStripes, shopSign;
            public Texture2D leafCard;                                                       // see-through spray of leaves for tree crowns
            public Cubemap sky;
        }

        // Paints, saves and imports every texture
        public static Results GenerateAll()
        {
            Directory.CreateDirectory(Folder);
            Results results = new Results
            {
                asphalt = SaveSurface("Asphalt", PaintAsphalt, 1.8f),
                concrete = SaveSurface("Concrete", PaintConcrete, 1.6f),
                soil = SaveSurface("Soil", PaintSoil, 2f),
                grass = SaveSurface("GrassVerge", PaintGrass, 2f),
                fieldGreen = SaveSurface("FieldGreen", (u, v) => PaintField(u, v, GreenCrop, 111), 2.5f),
                fieldDry = SaveSurface("FieldDry", (u, v) => PaintField(u, v, RipeCrop, 112), 2.5f),
                ploughed = SaveSurface("FieldPloughed", PaintPloughed, 3f),
                bark = SaveSurface("Bark", PaintBark, 3f),
                leaves = SaveSurface("Leaves", PaintLeaves, 2.5f),
                houseWall = SaveSurface("HouseWall", PaintHouseWall, 2f),
                rawBrick = SaveSurface("RawBrick", PaintRawBrick, 3f),
                shutter = SaveSurface("Shutter", PaintShutter, 3f),
                shopOpen = SaveSurface("ShopOpen", PaintShopOpen, 1.5f),
                corrugated = SaveSurface("TinSheet", PaintCorrugated, 4f),
                water = SaveSurface("RiverWater", PaintWater, 0.8f),
                sand = SaveSurface("DesertSand", PaintSand, 1.6f),
                rock = SaveSurface("GraniteRock", PaintRock, 2.4f),
                mustard = SaveSurface("FieldMustard", (u, v) => PaintField(u, v, MustardFlower, 113), 2.5f),
                stone = SaveSurface("MonumentStone", PaintStone, 1.4f),
                shopSign = SaveAlbedoOnly("ShopSign", 512, 128, PaintShopSign),
                stripesRedWhite = SaveAlbedoOnly("StripesRedWhite", 256, 256, (u, v) => DiagonalStripes(u, v, new Color(0.78f, 0.07f, 0.05f), new Color(0.93f, 0.93f, 0.91f))),
                hazardStripes = SaveAlbedoOnly("HazardStripes", 256, 256, (u, v) => DiagonalStripes(u, v, new Color(0.96f, 0.74f, 0.04f), new Color(0.06f, 0.06f, 0.06f))),
                leafCard = SaveLeafCard("LeafCard"),
                sky = SaveSky("SkyGoldenHour")
            };
            return results;
        }

        // ------------------------------------------------------------------
        // Seamless noise
        // ------------------------------------------------------------------

        // A repeatable pseudo-random number between 0 and 1 for a grid point
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)int.MaxValue;
            }
        }

        // Smooth "value noise" that wraps around every 'period' cells, so it tiles perfectly
        private static float TileNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int y0 = Mathf.FloorToInt(y);
            float fx = x - x0;
            float fy = y - y0;

            // Wrap grid coordinates so the right edge matches the left edge
            int ax = Mod(x0, period), bx = Mod(x0 + 1, period);
            int ay = Mod(y0, period), by = Mod(y0 + 1, period);

            // Smooth interpolation curve
            float sx = fx * fx * (3f - 2f * fx);
            float sy = fy * fy * (3f - 2f * fy);

            float top = Mathf.Lerp(Hash(ax, ay, seed), Hash(bx, ay, seed), sx);
            float bottom = Mathf.Lerp(Hash(ax, by, seed), Hash(bx, by, seed), sx);
            return Mathf.Lerp(top, bottom, sy);
        }

        // Layered noise ("fractal"): big soft blotches plus smaller and smaller detail.
        // u and v go from 0 to 1 across the texture; basePeriod is how many blotches fit across.
        private static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f;
            int period = basePeriod;
            for (int i = 0; i < octaves; i++)
            {
                sum += amplitude * TileNoise(u * period, v * period, period, seed + i * 31);
                total += amplitude;
                amplitude *= 0.5f;
                period *= 2;
            }
            return sum / total;
        }

        // A modulo that also works for negative numbers
        private static int Mod(int value, int period)
        {
            int r = value % period;
            return r < 0 ? r + period : r;
        }

        // True when (u, v) is inside the rectangle [uMin..uMax] x [vMin..vMax]
        private static bool Inside(float u, float v, float uMin, float uMax, float vMin, float vMax)
        {
            return u >= uMin && u <= uMax && v >= vMin && v <= vMax;
        }

        // Multiplies a colour's brightness (keeps alpha)
        private static Color Shade(Color color, float amount)
        {
            return new Color(color.r * amount, color.g * amount, color.b * amount, color.a);
        }

        // ------------------------------------------------------------------
        // Surface painters. Each one returns (colour, height 0..1, smoothness 0..1) for a pixel.
        // ------------------------------------------------------------------

        // Describes one pixel of a surface
        private struct SurfacePixel
        {
            public Color color;      // albedo colour
            public float height;     // used to make the normal map (higher = sticks out)
            public float smoothness; // 0 = matte, 1 = mirror
            public float metallic;   // 0 = non-metal, 1 = metal
        }

        // Worn city asphalt: dark grey with light and dark stones and soft stains
        private static SurfacePixel PaintAsphalt(float u, float v)
        {
            float large = Fbm(u, v, 3, 4, 11);          // big patches of older/newer asphalt
            float grain = Fbm(u, v, 64, 3, 12);         // fine gritty texture
            float stone = Hash((int)(u * Size), (int)(v * Size), 13); // individual stones

            // A sun-bleached, slightly dusty mid grey, like a real Indian highway in daylight (not near-black)
            Color baseColor = new Color(0.34f, 0.335f, 0.33f);
            float brightness = 0.82f + (large - 0.5f) * 0.35f + (grain - 0.5f) * 0.35f;
            float height = grain * 0.7f;

            // A few light-coloured stones and a few dark ones
            if (stone > 0.965f) { brightness += 0.45f; height += 0.4f; }
            else if (stone < 0.03f) { brightness -= 0.3f; height -= 0.2f; }

            // Dark oil stains, a little shinier than the rest
            float stain = Mathf.SmoothStep(0.62f, 0.75f, Fbm(u + 0.37f, v, 4, 4, 14));
            brightness *= 1f - stain * 0.35f;

            return new SurfacePixel
            {
                color = Shade(baseColor, brightness),
                height = height,
                smoothness = 0.1f + stain * 0.16f + grain * 0.04f // dry and matt; only the oil stains shine a little
            };
        }

        // Plain poured concrete with soft blotches and tiny air bubbles
        private static SurfacePixel PaintConcrete(float u, float v)
        {
            float blotch = Fbm(u, v, 4, 5, 31);
            float pores = Hash((int)(u * Size), (int)(v * Size), 32);
            Color baseColor = new Color(0.64f, 0.63f, 0.60f);
            float brightness = 0.85f + (blotch - 0.5f) * 0.35f;
            float height = blotch * 0.4f;
            if (pores > 0.985f) { brightness -= 0.25f; height -= 0.4f; } // small bubble holes

            return new SurfacePixel
            {
                color = Shade(baseColor, brightness),
                height = height,
                smoothness = 0.14f + blotch * 0.06f
            };
        }

        // ------------------------------------------------------------------
        // Countryside
        // ------------------------------------------------------------------

        // Colour of growing green crops (soybean, cotton, rice ...) and of ripe golden crops (wheat, millet)
        private static readonly Color GreenCrop = new Color(0.25f, 0.45f, 0.13f);
        private static readonly Color RipeCrop = new Color(0.74f, 0.6f, 0.3f);

        // Bright yellow mustard flowers (the winter fields of the north Indian plains)
        private static readonly Color MustardFlower = new Color(0.93f, 0.78f, 0.12f);

        // Colour of the dark earth in furrows
        private static readonly Color FurrowSoil = new Color(0.36f, 0.25f, 0.17f);

        // Red-brown murram soil, the dusty earth beside Indian roads, with small stones
        private static SurfacePixel PaintSoil(float u, float v)
        {
            float large = Fbm(u, v, 4, 4, 101);
            float grain = Fbm(u, v, 48, 3, 102);
            float pebble = Hash((int)(u * Size), (int)(v * Size), 103);

            Color baseColor = Color.Lerp(new Color(0.55f, 0.36f, 0.25f), new Color(0.7f, 0.54f, 0.4f), large);
            float brightness = 0.85f + (grain - 0.5f) * 0.35f;
            float height = grain * 0.6f;

            // Scattered light stones
            if (pebble > 0.975f)
            {
                baseColor = Color.Lerp(baseColor, new Color(0.7f, 0.68f, 0.64f), 0.7f);
                height += 0.4f;
            }
            return new SurfacePixel { color = Shade(baseColor, brightness), height = height, smoothness = 0.05f };
        }

        // Dry, scrubby roadside grass: olive green mixed with straw-coloured tufts and patches of bare soil
        private static SurfacePixel PaintGrass(float u, float v)
        {
            float mix = Fbm(u, v, 6, 4, 121);
            float tufts = Fbm(u, v, 64, 3, 122);
            float bare = Fbm(u, v, 5, 3, 123);

            Color grass = Color.Lerp(new Color(0.36f, 0.42f, 0.18f), new Color(0.64f, 0.56f, 0.32f), mix);
            if (bare < 0.36f) grass = Color.Lerp(grass, new Color(0.58f, 0.43f, 0.3f), Mathf.InverseLerp(0.36f, 0.25f, bare));
            return new SurfacePixel
            {
                color = Shade(grass, 0.78f + tufts * 0.4f),
                height = tufts,
                smoothness = 0.06f
            };
        }

        // A crop field: rows of plants (running along the road) with dark furrows between them.
        // Eight rows fit in one texture repeat.
        private static SurfacePixel PaintField(float u, float v, Color cropColor, int seed)
        {
            const float rowsPerTile = 8f;
            float row = Mathf.Repeat(u * rowsPerTile, 1f);
            float distanceFromRowCentre = Mathf.Abs(row - 0.5f);
            float clumps = Fbm(u, v, 32, 3, seed);

            // Gaps in the rows where a plant is missing
            int plant = Mathf.FloorToInt(v * 64f);
            bool missing = Hash(Mathf.FloorToInt(u * rowsPerTile), plant, seed + 1) < 0.12f;

            if (distanceFromRowCentre > 0.3f || missing)
            {
                float soilNoise = Fbm(u, v, 24, 3, seed + 2);
                return new SurfacePixel { color = Shade(FurrowSoil, 0.8f + soilNoise * 0.35f), height = 0.15f, smoothness = 0.05f };
            }

            // Plants: rounder (higher) in the middle of the row, with lighter and darker leaves
            float roundness = 1f - distanceFromRowCentre / 0.3f;
            return new SurfacePixel
            {
                color = Shade(cropColor, 0.7f + clumps * 0.5f),
                height = 0.4f + roundness * 0.5f + clumps * 0.1f,
                smoothness = 0.12f
            };
        }

        // Freshly ploughed earth: dark brown ridges and furrows
        private static SurfacePixel PaintPloughed(float u, float v)
        {
            const int ridges = 10;
            float wave = Mathf.Sin((u * ridges + Fbm(u, v, 4, 2, 131) * 0.4f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float clods = Fbm(u, v, 48, 3, 132);
            Color earth = Color.Lerp(new Color(0.3f, 0.21f, 0.15f), new Color(0.47f, 0.35f, 0.25f), wave);
            return new SurfacePixel
            {
                color = Shade(earth, 0.8f + clods * 0.35f),
                height = wave * 0.7f + clods * 0.3f,
                smoothness = 0.04f
            };
        }

        // ------------------------------------------------------------------
        // Trees
        // ------------------------------------------------------------------

        // Tree bark: grey-brown with deep vertical cracks
        private static SurfacePixel PaintBark(float u, float v)
        {
            const int cracks = 8; // whole number, so the texture tiles around the trunk
            float wobble = Fbm(u, v, 4, 3, 141) * 0.6f;
            float crack = Mathf.Abs(Mathf.Sin((u * cracks + wobble) * Mathf.PI));
            float grain = Fbm(u, v, 64, 2, 142);
            Color barkColor = Color.Lerp(new Color(0.18f, 0.15f, 0.12f), new Color(0.42f, 0.36f, 0.3f), crack);
            return new SurfacePixel
            {
                color = Shade(barkColor, 0.85f + grain * 0.3f),
                height = crack * 0.8f + grain * 0.2f,
                smoothness = 0.08f
            };
        }

        // A dense mass of leaves: bright leaf clusters with dark gaps between them
        private static SurfacePixel PaintLeaves(float u, float v)
        {
            float clusters = Fbm(u, v, 16, 3, 151);
            float leaf = Fbm(u, v, 64, 2, 152);
            float value = clusters * 0.65f + leaf * 0.35f;
            // Leaves in shade are dark, sunlit leaves a fresh mid green: brighter than before, so crowns look alive, not black
            Color leafColor = Color.Lerp(new Color(0.1f, 0.18f, 0.06f), new Color(0.42f, 0.6f, 0.24f), Mathf.SmoothStep(0.3f, 0.7f, value));
            return new SurfacePixel { color = leafColor, height = value, smoothness = 0.1f }; // leaves are matt, never plastic-shiny
        }

        // ------------------------------------------------------------------
        // Indian buildings
        // ------------------------------------------------------------------

        // One window bay (3 m wide, 3.2 m tall) of a plastered Indian house. The plaster is nearly white,
        // so each house material can tint it pink, turquoise, yellow ... The window has an iron grille,
        // and dirty rain streaks run down the wall below the sill, as on real houses after the monsoon.
        private static SurfacePixel PaintHouseWall(float u, float v)
        {
            const float windowLeft = 0.33f, windowRight = 0.67f, windowBottom = 0.3f, windowTop = 0.78f;

            if (Inside(u, v, windowLeft, windowRight, windowBottom, windowTop))
            {
                SurfacePixel window = PaintWindow(u, v, windowLeft, windowRight, windowBottom, windowTop, new Color(0.3f, 0.42f, 0.36f), 0.03f, true, 161);

                // Iron grille: vertical bars and two cross bars in front of the glass
                float wu = Mathf.InverseLerp(windowLeft, windowRight, u);
                float wv = Mathf.InverseLerp(windowBottom, windowTop, v);
                bool bar = Mathf.Repeat(wu * 9f, 1f) < 0.12f || Mathf.Abs(wv - 0.33f) < 0.012f || Mathf.Abs(wv - 0.66f) < 0.012f;
                if (bar) return new SurfacePixel { color = new Color(0.1f, 0.1f, 0.1f), height = 0.9f, smoothness = 0.3f, metallic = 0.4f };
                return window;
            }

            // Concrete sill below the window
            if (Inside(u, v, windowLeft - 0.02f, windowRight + 0.02f, windowBottom - 0.025f, windowBottom))
            {
                return new SurfacePixel { color = new Color(0.78f, 0.76f, 0.72f), height = 1f, smoothness = 0.15f };
            }

            // Plaster with soft blotches
            float noise = Fbm(u, v, 6, 5, 162);
            float fine = Fbm(u, v, 128, 2, 163);
            float brightness = 0.86f + (noise - 0.5f) * 0.22f + (fine - 0.5f) * 0.06f;

            // Grey rain streaks below the sill, fading out further down
            if (u > windowLeft && u < windowRight && v < windowBottom)
            {
                float streaks = Fbm(u, v * 0.25f, 24, 2, 164);
                float fade = Mathf.InverseLerp(windowBottom - 0.28f, windowBottom, v);
                brightness -= Mathf.SmoothStep(0.45f, 0.7f, streaks) * fade * 0.22f;
            }

            // A dirty band along the bottom of each floor (dust and splashes)
            brightness -= Mathf.InverseLerp(0.06f, 0f, v) * 0.12f;

            return new SurfacePixel
            {
                color = Shade(new Color(0.96f, 0.94f, 0.9f), brightness),
                height = 0.6f + fine * 0.15f,
                smoothness = 0.1f
            };
        }

        // Bare red bricks with thick, uneven grey mortar (1.5 m per texture repeat)
        private static SurfacePixel PaintRawBrick(float u, float v)
        {
            const int rows = 20;          // brick courses per repeat
            const int bricksPerRow = 6;   // bricks per course
            float rowF = v * rows;
            int row = Mathf.FloorToInt(rowF);
            float brickF = u * bricksPerRow + (row % 2) * 0.5f; // every other row is offset by half a brick
            int brick = Mathf.FloorToInt(brickF);
            float inRow = rowF - row;
            float inBrick = brickF - brick;

            // Mortar joints, slightly wobbly because the work is rough
            float wobble = (Fbm(u, v, 32, 2, 171) - 0.5f) * 0.08f;
            if (inRow < 0.17f + wobble || inBrick < 0.06f + wobble)
            {
                float n = Fbm(u, v, 48, 2, 172);
                return new SurfacePixel { color = Shade(new Color(0.58f, 0.56f, 0.52f), 0.8f + n * 0.25f), height = 0.35f, smoothness = 0.04f };
            }

            float tone = Hash(Mod(brick, bricksPerRow), row, 173);
            Color brickColor = Color.Lerp(new Color(0.66f, 0.33f, 0.2f), new Color(0.48f, 0.22f, 0.14f), tone);
            float grain = Fbm(u, v, 64, 2, 174);
            return new SurfacePixel { color = Shade(brickColor, 0.82f + grain * 0.32f), height = 0.75f + grain * 0.15f, smoothness = 0.06f };
        }

        // A rolled-down steel shop shutter: horizontal ribs, dusty patches, side guides and a bottom bar
        private static SurfacePixel PaintShutter(float u, float v)
        {
            const float ribsPerTile = 34f;
            float rib = Mathf.Repeat(v * ribsPerTile, 1f);
            float ribShade = 0.75f + Mathf.Sin(rib * Mathf.PI) * 0.3f;
            float dust = Fbm(u, v, 6, 4, 181);
            Color steel = Color.Lerp(new Color(0.58f, 0.59f, 0.6f), new Color(0.52f, 0.44f, 0.36f), Mathf.SmoothStep(0.55f, 0.75f, dust));

            // Side guide rails and the heavy bottom bar with its handle
            bool guide = u < 0.025f || u > 0.975f;
            bool bottomBar = v < 0.05f;
            bool handle = bottomBar && Mathf.Abs(u - 0.5f) < 0.04f && v > 0.015f;
            if (guide || bottomBar)
            {
                Color dark = handle ? new Color(0.7f, 0.7f, 0.68f) : new Color(0.2f, 0.2f, 0.21f);
                return new SurfacePixel { color = dark, height = 0.9f, smoothness = 0.35f, metallic = 0.6f };
            }
            return new SurfacePixel
            {
                color = Shade(steel, ribShade),
                height = Mathf.Sin(rib * Mathf.PI),
                smoothness = 0.35f - dust * 0.15f,
                metallic = 0.55f
            };
        }

        // An open shop: shelves of colourful goods inside, and strings of snack packets hanging at the top
        private static SurfacePixel PaintShopOpen(float u, float v)
        {
            // Dark metal frame at the sides
            if (u < 0.02f || u > 0.98f)
            {
                return new SurfacePixel { color = new Color(0.12f, 0.12f, 0.13f), height = 0.9f, smoothness = 0.4f, metallic = 0.5f };
            }

            // Strings of shiny snack packets hanging from the top of the shop front
            if (v > 0.78f)
            {
                const float strings = 18f;
                int column = Mathf.FloorToInt(u * strings);
                float inColumn = Mathf.Repeat(u * strings, 1f);
                int packet = Mathf.FloorToInt(v * 26f);
                if (Hash(column, 0, 191) < 0.45f && inColumn > 0.15f && inColumn < 0.85f && Mathf.Repeat(v * 26f, 1f) > 0.12f)
                {
                    Color packetColor = Color.HSVToRGB(Hash(column, packet, 192), 0.55f, 0.7f);
                    return new SurfacePixel { color = packetColor, height = 0.8f, smoothness = 0.7f };
                }
            }

            return new SurfacePixel { color = ShopInterior(u, Mathf.Min(v, 0.78f) / 0.78f), height = 0.2f, smoothness = 0.3f };
        }

        // Desert sand (Rajasthan): pale golden, with soft wind ripples and a few darker grains
        private static SurfacePixel PaintSand(float u, float v)
        {
            const int rippleCount = 14;                        // wind ripples across the tile (whole number = seamless)
            float wobble = Fbm(u, v, 3, 3, 141);               // bends the ripples
            float ripple = Mathf.Sin((v * rippleCount + wobble * 3f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float patches = Fbm(u, v, 4, 4, 142);              // large lighter and darker patches
            float grain = Hash((int)(u * Size), (int)(v * Size), 143);
            Color baseColor = Color.Lerp(new Color(0.84f, 0.69f, 0.46f), new Color(0.93f, 0.8f, 0.58f), patches);
            float brightness = 0.9f + ripple * 0.1f + (grain > 0.97f ? -0.15f : 0f);
            return new SurfacePixel { color = Shade(baseColor, brightness), height = ripple * 0.5f + patches * 0.2f, smoothness = 0.08f };
        }

        // Grey-pink granite (the boulders of the Deccan): speckled with dark and light crystals and some cracks
        private static SurfacePixel PaintRock(float u, float v)
        {
            float large = Fbm(u, v, 4, 4, 151);
            float speckle = Hash((int)(u * Size), (int)(v * Size), 152);
            float cracks = Mathf.Abs(Fbm(u, v, 6, 3, 153) - 0.5f);
            Color baseColor = Color.Lerp(new Color(0.52f, 0.48f, 0.46f), new Color(0.7f, 0.64f, 0.6f), large);
            if (speckle > 0.93f) baseColor = Color.Lerp(baseColor, new Color(0.2f, 0.19f, 0.19f), 0.6f);   // dark crystals
            else if (speckle < 0.05f) baseColor = Color.Lerp(baseColor, new Color(0.9f, 0.88f, 0.86f), 0.5f); // light crystals
            float height = large * 0.6f;
            if (cracks < 0.02f) { baseColor *= 0.6f; height -= 0.4f; }
            return new SurfacePixel { color = baseColor, height = height, smoothness = 0.18f };
        }

        // Carved monument stone: nearly white blocks with fine joints, so a tint gives marble, red sandstone or grey granite
        private static SurfacePixel PaintStone(float u, float v)
        {
            const int courses = 4;                             // rows of blocks in one tile
            const int blocksPerCourse = 3;
            const float joint = 0.025f;                        // joint width (fraction of a block)
            float row = v * courses;
            float shift = Mathf.Floor(row) % 2f * 0.5f;        // every other row is shifted half a block, like real masonry
            float column = u * blocksPerCourse + shift;
            bool inJoint = Mathf.Repeat(row, 1f) < joint || Mathf.Repeat(column, 1f) < joint * 0.6f;
            float veins = Fbm(u, v, 5, 4, 161);
            float brightness = inJoint ? 0.72f : 0.9f + (veins - 0.5f) * 0.14f;
            return new SurfacePixel
            {
                color = Shade(new Color(0.97f, 0.96f, 0.94f), brightness),
                height = inJoint ? 0f : 0.6f + veins * 0.2f,
                smoothness = 0.25f
            };
        }

        // River water: muddy green-blue with soft ripples running across, very shiny (it reflects the sky)
        private static SurfacePixel PaintWater(float u, float v)
        {
            const int rippleCount = 9;                         // ripples across the tile (a whole number keeps it seamless)
            float wobble = Fbm(u, v, 3, 3, 77);                // bends the ripples so they are not straight lines
            float ripple = Mathf.Sin((v * rippleCount + wobble * 2.5f) * Mathf.PI * 2f) * 0.5f + 0.5f;
            float murk = Fbm(u, v, 2, 4, 78);                  // large lighter and darker patches
            Color baseColor = new Color(0.17f, 0.33f, 0.34f);
            return new SurfacePixel
            {
                color = Shade(baseColor, 0.85f + murk * 0.3f + ripple * 0.06f),
                height = ripple * 0.6f + murk * 0.2f,
                smoothness = 0.9f
            };
        }

        // Corrugated tin sheet: wavy ridges and patches of rust
        private static SurfacePixel PaintCorrugated(float u, float v)
        {
            const int ridges = 12;
            float wave = Mathf.Sin(u * ridges * Mathf.PI * 2f) * 0.5f + 0.5f;
            float rust = Mathf.SmoothStep(0.58f, 0.72f, Fbm(u, v, 5, 4, 201));
            Color tin = Color.Lerp(new Color(0.66f, 0.67f, 0.68f), new Color(0.5f, 0.3f, 0.18f), rust);
            return new SurfacePixel
            {
                color = Shade(tin, 0.75f + wave * 0.35f),
                height = wave,
                smoothness = Mathf.Lerp(0.45f, 0.1f, rust),
                metallic = Mathf.Lerp(0.6f, 0f, rust)
            };
        }

        // A painted shop sign: a nearly white board (each sign material tints it a different colour),
        // a dark border, a round logo, a big line of Hindi-style lettering (letters hanging from a
        // headline, like Devanagari) and a small line underneath, like a phone number.
        private static Color PaintShopSign(float u, float v)
        {
            Color board = Shade(new Color(0.96f, 0.95f, 0.92f), 0.94f + Fbm(u, v, 8, 3, 211) * 0.08f);
            Color ink = new Color(0.22f, 0.03f, 0.03f);   // deep red-brown paint, reads dark on every board colour
            const float aspect = 4f;                       // the texture is 4 times wider than tall

            // Border
            if (u < 0.008f || u > 0.992f || v < 0.04f || v > 0.96f) return ink;

            // Round logo on the left
            Vector2 logo = new Vector2((u - 0.07f) * aspect, v - 0.5f);
            if (logo.magnitude < 0.3f) return logo.magnitude < 0.18f ? board : new Color(0.8f, 0.1f, 0.08f);

            // Big lettering between u 0.14 and 0.95: three words, each a run of letters under one headline
            const float textLeft = 0.14f, textRight = 0.95f;
            const float headlineBottom = 0.68f, headlineTop = 0.75f, letterBottom = 0.3f;
            if (u > textLeft && u < textRight)
            {
                float t = Mathf.InverseLerp(textLeft, textRight, u);
                const int words = 3;
                float wordF = t * words;
                float inWord = Mathf.Repeat(wordF, 1f);
                bool inWordArea = inWord > 0.04f && inWord < 0.92f; // small gaps between words

                if (inWordArea)
                {
                    // The headline (shirorekha) joins all the letters of a word
                    if (v > headlineBottom && v < headlineTop) return ink;

                    // Letters hang below the headline
                    if (v > letterBottom && v <= headlineBottom)
                    {
                        const float lettersPerWord = 5f;
                        float letterF = inWord * lettersPerWord;
                        int letter = Mathf.FloorToInt(letterF) + Mathf.FloorToInt(wordF) * 10;
                        float gu = Mathf.Repeat(letterF, 1f);                                // 0..1 across the letter
                        float gv = Mathf.InverseLerp(letterBottom, headlineBottom, v);        // 0..1 up the letter
                        if (GlyphStroke(gu, gv, letter)) return ink;
                    }

                    // An occasional vowel sign curling above the headline
                    if (v >= headlineTop && v < 0.86f)
                    {
                        float letterF = inWord * 5f;
                        int letter = Mathf.FloorToInt(letterF) + Mathf.FloorToInt(wordF) * 10;
                        float gu = Mathf.Repeat(letterF, 1f);
                        if (Hash(letter, 7, 212) < 0.25f && Mathf.Abs(gu - 0.75f - (v - headlineTop) * 1.5f) < 0.07f) return ink;
                    }
                }
            }

            // Small line of text underneath (like a phone number)
            if (v > 0.1f && v < 0.21f && u > 0.3f && u < 0.8f)
            {
                float cell = u * 90f;
                bool gap = Mathf.Repeat(cell, 1f) < 0.25f || Hash(Mathf.FloorToInt(cell), 3, 213) < 0.2f;
                if (!gap) return ink;
            }

            return board;
        }

        // Decides whether a point inside one letter cell is part of the letter's strokes.
        // Most Devanagari letters have a vertical stem on the right plus a curve or bar on the left,
        // so mixing those pieces at random gives convincing "Hindi-looking" lettering from a distance.
        private static bool GlyphStroke(float gu, float gv, int letter)
        {
            const float stroke = 0.13f; // stroke thickness (in letter units)
            float shape = Hash(letter, 1, 214);

            // Right-hand vertical stem (most letters have one)
            bool stem = shape < 0.8f && gu > 0.66f && gu < 0.66f + stroke * 1.3f;

            // A round loop on the left
            float dx = (gu - 0.36f) * 1.4f, dy = gv - 0.42f;
            float radius = Mathf.Sqrt(dx * dx + dy * dy);
            bool loop = Hash(letter, 2, 214) < 0.55f && Mathf.Abs(radius - 0.26f) < stroke * 0.5f && !(dy > 0.1f && dx > 0f);

            // A short bar joining the loop to the stem
            bool bar = Hash(letter, 3, 214) < 0.5f && Mathf.Abs(gv - 0.55f) < stroke * 0.45f && gu > 0.3f && gu < 0.7f;

            // A tail curling down at the bottom
            bool tail = Hash(letter, 4, 214) < 0.3f && gv < 0.2f && Mathf.Abs(gu - 0.45f + gv) < stroke * 0.5f;

            return stem || loop || bar || tail;
        }

        // Paints what you see through a shop window: warm light, shelves with goods, and a sky reflection
        private static Color ShopInterior(float wu, float wv)
        {
            // Warm interior light, brighter near the ceiling lights
            Color interior = Color.Lerp(new Color(0.16f, 0.12f, 0.09f), new Color(0.5f, 0.4f, 0.28f), Mathf.SmoothStep(0.2f, 1f, wv));

            // Three shelves with rows of products in different colours
            float shelfRow = wv * 4f;
            int shelf = Mathf.FloorToInt(shelfRow);
            float inShelf = shelfRow - shelf;
            if (shelf >= 1 && shelf <= 3)
            {
                if (inShelf < 0.08f)
                {
                    interior = new Color(0.32f, 0.28f, 0.24f); // the shelf board
                }
                else if (inShelf < 0.6f)
                {
                    int item = Mathf.FloorToInt(wu * 26f);
                    float hue = Hash(item, shelf, 74);
                    Color product = Color.HSVToRGB(hue, 0.35f, 0.45f);
                    interior = Color.Lerp(interior, product, 0.75f);
                }
            }

            // Reflection of the bright street on the glass, strongest at the top
            float reflection = Mathf.SmoothStep(0.3f, 1f, wv) * 0.35f;
            return Color.Lerp(interior, new Color(0.55f, 0.6f, 0.66f), reflection);
        }

        // Paints a window: a frame, glass with sky reflection, a centre bar and (optionally) a blind behind it
        private static SurfacePixel PaintWindow(float u, float v, float uMin, float uMax, float vMin, float vMax,
            Color frameColor, float frameWidth, bool hasBlind, int seed)
        {
            // Position inside the window, 0..1 on both axes
            float wu = Mathf.InverseLerp(uMin, uMax, u);
            float wv = Mathf.InverseLerp(vMin, vMax, v);

            // Frame width measured in window space (wider windows get relatively thinner frames)
            float frameU = frameWidth / (uMax - uMin);
            float frameV = frameWidth / (vMax - vMin);

            bool isFrame = wu < frameU || wu > 1f - frameU || wv < frameV || wv > 1f - frameV;
            bool isCentreBar = Mathf.Abs(wu - 0.5f) < frameU * 0.45f;
            bool isTransom = hasBlind && Mathf.Abs(wv - 0.72f) < frameV * 0.4f;

            if (isFrame || isCentreBar || isTransom)
            {
                return new SurfacePixel { color = frameColor, height = 0.55f, smoothness = 0.45f };
            }

            // Glass: darker at the bottom, picking up a soft sky reflection towards the top
            float reflection = Mathf.SmoothStep(0f, 1f, wv) * 0.6f + Fbm(u, v, 4, 3, seed) * 0.25f;
            Color glass = Color.Lerp(new Color(0.06f, 0.07f, 0.09f), new Color(0.3f, 0.36f, 0.42f), reflection);

            // A pulled-down blind in the top part of the window
            if (hasBlind && wv > 0.76f)
            {
                glass = Color.Lerp(glass, new Color(0.62f, 0.57f, 0.48f), 0.65f);
            }

            return new SurfacePixel { color = glass, height = 0.1f, smoothness = 0.93f };
        }

        // Diagonal warning stripes in two colours, with light grime
        private static Color DiagonalStripes(float u, float v, Color colorA, Color colorB)
        {
            const float stripePairs = 2f; // two pairs of stripes per texture
            bool first = Mathf.Repeat((u + v) * stripePairs, 1f) < 0.5f;
            float grime = Fbm(u, v, 8, 3, 81);
            return Shade(first ? colorA : colorB, 0.85f + grime * 0.2f);
        }

        // ------------------------------------------------------------------
        // Sky
        // ------------------------------------------------------------------

        // Paints a golden-hour sky as an HDR panorama, saves it, and imports it as a cubemap
        private static Cubemap SaveSky(string fileName)
        {
            const int width = 1024;
            const int height = 512;
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBAHalf, false, true);
            Color[] pixels = new Color[width * height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Turn the pixel position into a direction, using the same layout as Unity's panoramas
                    float u = (x + 0.5f) / width;
                    float v = (y + 0.5f) / height;
                    float longitude = (0.5f - u) * Mathf.PI * 2f;
                    float latitude = (1f - v) * Mathf.PI;
                    Vector3 direction = new Vector3(
                        Mathf.Sin(latitude) * Mathf.Cos(longitude),
                        Mathf.Cos(latitude),
                        Mathf.Sin(latitude) * Mathf.Sin(longitude));

                    pixels[y * width + x] = SkyColor(direction);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();

            string path = Folder + "/" + fileName + ".exr";
            File.WriteAllBytes(path, texture.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            UnityEngine.Object.DestroyImmediate(texture);

            // Import the panorama as a cubemap so Unity can use it for the skybox and for reflections
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureShape = TextureImporterShape.TextureCube;
            importer.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            importer.mipmapEnabled = true;
            importer.sRGBTexture = false;
            // Not compressed: compression turns the smooth sky gradient into visible stripes (colour bands).
            // The sky is only one small cubemap, so the extra memory is small (about 4 MB).
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        }

        // The colour of the sky in one direction (linear HDR values)
        private static Color SkyColor(Vector3 direction)
        {
            float up = direction.y;

            // Base gradient: deep blue overhead, warm hazy glow near the horizon
            Color zenith = new Color(0.16f, 0.30f, 0.62f);
            Color horizon = new Color(0.98f, 0.70f, 0.48f);
            Color ground = new Color(0.32f, 0.28f, 0.25f);

            Color sky;
            if (up >= 0f)
            {
                float t = Mathf.Pow(1f - up, 4f);
                sky = Color.Lerp(zenith, horizon, t);
            }
            else
            {
                // Below the horizon: fade from the horizon haze into a dim ground colour
                sky = Color.Lerp(horizon, ground, Mathf.Clamp01(-up * 6f));
            }

            // Warm glow around the sun, plus the bright sun disk (values above 1 make it glow with bloom)
            float sunDot = Mathf.Max(0f, Vector3.Dot(direction, SunDirection));
            sky += new Color(1.0f, 0.55f, 0.25f) * (Mathf.Pow(sunDot, 6f) * 0.55f + Mathf.Pow(sunDot, 64f) * 0.8f);
            sky += new Color(1.0f, 0.85f, 0.65f) * (Mathf.Pow(sunDot, 2400f) * 60f);

            // Clouds: projected onto a flat layer above, thinning out towards the horizon
            if (up > 0.02f)
            {
                float scale = 1f / (up + 0.12f);
                float cu = direction.x * scale * 0.35f + 10f;
                float cv = direction.z * scale * 0.35f + 10f;
                float density = CloudNoise(cu, cv);
                float coverage = Mathf.SmoothStep(0.48f, 0.78f, density) * Mathf.SmoothStep(0.02f, 0.25f, up);

                // Clouds facing the sun are lit golden; the rest stay soft pink-grey
                float lit = Mathf.Pow(sunDot, 3f);
                Color cloud = Color.Lerp(new Color(0.75f, 0.62f, 0.62f), new Color(1.35f, 0.95f, 0.65f), lit);
                sky = Color.Lerp(sky, cloud, coverage * 0.85f);
            }

            sky.a = 1f;
            return sky;
        }

        // Soft, wispy cloud shapes (normal Perlin noise is fine here, the sky does not need to tile)
        private static float CloudNoise(float x, float y)
        {
            float sum = 0f, amplitude = 0.5f, total = 0f, frequency = 1f;
            for (int i = 0; i < 5; i++)
            {
                // Stretch sideways for long streaky evening clouds
                sum += amplitude * Mathf.PerlinNoise(x * frequency * 0.6f, y * frequency * 1.8f);
                total += amplitude;
                amplitude *= 0.5f;
                frequency *= 2.1f;
            }
            return sum / total;
        }

        // ------------------------------------------------------------------
        // Saving
        // ------------------------------------------------------------------

        // Paints a surface's three maps, saves them as PNG files and imports them with the right settings
        private static SurfaceMaps SaveSurface(string fileName, Func<float, float, SurfacePixel> painter, float bumpStrength)
        {
            Color[] albedo = new Color[Size * Size];
            Color[] mask = new Color[Size * Size];
            float[] height = new float[Size * Size];

            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    SurfacePixel pixel = painter((x + 0.5f) / Size, (y + 0.5f) / Size);
                    int i = y * Size + x;
                    albedo[i] = new Color(pixel.color.r, pixel.color.g, pixel.color.b, 1f);
                    mask[i] = new Color(pixel.metallic, 0f, 0f, Mathf.Clamp01(pixel.smoothness));
                    height[i] = pixel.height;
                }
            }

            SurfaceMaps maps = new SurfaceMaps
            {
                albedo = WriteTexture(fileName + "_Albedo", albedo, Size, Size, TextureKind.Color),
                mask = WriteTexture(fileName + "_Mask", mask, Size, Size, TextureKind.Data),
                normal = WriteTexture(fileName + "_Normal", HeightToNormal(height, Size, bumpStrength), Size, Size, TextureKind.Normal)
            };
            return maps;
        }

        // Paints and saves a colour-only texture
        private static Texture2D SaveAlbedoOnly(string fileName, int width, int height, Func<float, float, Color> painter)
        {
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Color c = painter((x + 0.5f) / width, (y + 0.5f) / height);
                    pixels[y * width + x] = new Color(c.r, c.g, c.b, 1f);
                }
            }
            return WriteTexture(fileName, pixels, width, height, TextureKind.Color);
        }

        // Turns a height map into a normal map by looking at how steeply the height changes
        private static Color[] HeightToNormal(float[] height, int size, float strength)
        {
            Color[] normals = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Neighbouring heights (wrapping around the edges so the result tiles)
                    float left = height[y * size + Mod(x - 1, size)];
                    float right = height[y * size + Mod(x + 1, size)];
                    float down = height[Mod(y - 1, size) * size + x];
                    float up = height[Mod(y + 1, size) * size + x];

                    Vector3 normal = new Vector3((left - right) * strength, (down - up) * strength, 1f).normalized;
                    normals[y * size + x] = new Color(normal.x * 0.5f + 0.5f, normal.y * 0.5f + 0.5f, normal.z * 0.5f + 0.5f, 1f);
                }
            }
            return normals;
        }

        // What a texture is used for; decides its import settings.
        // ColorCutout = a colour texture whose alpha says where it is see-through (leaf cards)
        private enum TextureKind { Color, Data, Normal, ColorCutout }

        // ---------- Leaf card ----------
        private const int LeafCardSize = 256;            // pixels on each side
        private const int LeafCardLeaves = 200;          // single leaves painted on the card
        private const float LeafCardSpread = 0.44f;      // the leaves fill a circle this big (share of the card)
        private const float LeafMinLength = 0.075f;       // leaf length, as a share of the card
        private const float LeafMaxLength = 0.12f;
        private const float LeafWidthShare = 0.36f;      // a leaf is this wide compared with its length
        private const int LeafCardSeed = 171;
        public const float LeafCardCutoff = 0.45f;       // alpha below this is see-through (also used by the material)

        // One painted leaf: where it is, which way it points, its size and shade
        private struct CardLeaf
        {
            public Vector2 start;      // the stalk end
            public Vector2 direction;  // unit vector from stalk to tip
            public float length, width;
            public Color color;
        }

        // A spray of single pointed leaves on a see-through background. Tree crowns are covered in small
        // cards with this picture, so their edges look leafy and natural instead of like smooth balls
        // (the way leaves are made in most good-looking mobile games).
        private static Texture2D SaveLeafCard(string fileName)
        {
            System.Random random = new System.Random(LeafCardSeed);
            CardLeaf[] leaves = new CardLeaf[LeafCardLeaves];
            for (int i = 0; i < leaves.Length; i++)
            {
                // Somewhere in the circle (more leaves towards the middle), pointing roughly outwards
                float angle = (float)random.NextDouble() * Mathf.PI * 2f;
                float reach = Mathf.Sqrt((float)random.NextDouble()) * LeafCardSpread;
                Vector2 spot = new Vector2(0.5f + Mathf.Cos(angle) * reach, 0.5f + Mathf.Sin(angle) * reach);
                float turn = angle + ((float)random.NextDouble() - 0.5f) * 1.6f;
                float length = Mathf.Lerp(LeafMinLength, LeafMaxLength, (float)random.NextDouble());

                // Upper leaves catch more sun; every leaf is a slightly different green
                float sun = Mathf.Clamp01(0.35f + spot.y * 0.6f + ((float)random.NextDouble() - 0.5f) * 0.35f);
                Color shade = Color.Lerp(new Color(0.16f, 0.3f, 0.08f), new Color(0.52f, 0.7f, 0.26f), sun);
                leaves[i] = new CardLeaf
                {
                    start = spot,
                    direction = new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)),
                    length = length,
                    width = length * LeafWidthShare,
                    color = shade
                };
            }

            // The average leaf colour fills the see-through pixels, so their edges never show a dark or white rim
            Color background = new Color(0.3f, 0.45f, 0.16f, 0f);
            Color[] pixels = new Color[LeafCardSize * LeafCardSize];
            for (int y = 0; y < LeafCardSize; y++)
            {
                for (int x = 0; x < LeafCardSize; x++)
                {
                    Vector2 point = new Vector2((x + 0.5f) / LeafCardSize, (y + 0.5f) / LeafCardSize);
                    Color color = background;
                    // The last leaf painted is on top, so look from the last one back
                    for (int i = leaves.Length - 1; i >= 0; i--)
                    {
                        if (LeafPixel(leaves[i], point, out Color leafColor))
                        {
                            color = leafColor;
                            break;
                        }
                    }
                    pixels[y * LeafCardSize + x] = color;
                }
            }
            return WriteTexture(fileName, pixels, LeafCardSize, LeafCardSize, TextureKind.ColorCutout);
        }

        // True when a point is on a leaf; gives the leaf's colour there (a darker midrib down the middle,
        // the edges a little darker than the middle)
        private static bool LeafPixel(CardLeaf leaf, Vector2 point, out Color color)
        {
            color = Color.clear;
            Vector2 offset = point - leaf.start;
            float along = Vector2.Dot(offset, leaf.direction) / leaf.length;           // 0 at the stalk, 1 at the tip
            if (along < 0f || along > 1f) return false;
            float across = Vector2.Dot(offset, new Vector2(-leaf.direction.y, leaf.direction.x));
            float halfWidth = leaf.width * 0.5f * Mathf.Pow(Mathf.Sin(along * Mathf.PI), 0.75f); // pointed at both ends
            if (Mathf.Abs(across) > halfWidth) return false;

            float side = halfWidth > 0f ? Mathf.Abs(across) / halfWidth : 1f;         // 0 on the midrib, 1 at the edge
            float shade = side < 0.12f ? 0.78f : Mathf.Lerp(1.08f, 0.86f, side);
            color = new Color(leaf.color.r * shade, leaf.color.g * shade, leaf.color.b * shade, 1f);
            return true;
        }

        // Saves pixels as a PNG in the project and imports it with the right settings
        private static Texture2D WriteTexture(string fileName, Color[] pixels, int width, int height, TextureKind kind)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, kind != TextureKind.Color && kind != TextureKind.ColorCutout);
            texture.SetPixels(pixels);
            texture.Apply();

            string path = Folder + "/" + fileName + ".png";
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = kind == TextureKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool keepsAlpha = kind == TextureKind.Data || kind == TextureKind.ColorCutout;
            importer.alphaSource = keepsAlpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.sRGBTexture = kind == TextureKind.Color || kind == TextureKind.ColorCutout; // colour textures are in sRGB, data is linear
            if (kind == TextureKind.ColorCutout)
            {
                // Leaf cards: keep the leaves just as full when the picture gets small far away (mipmaps),
                // and never repeat the picture at the card's edges
                importer.alphaIsTransparency = true;
                importer.mipMapsPreserveCoverage = true;
                importer.alphaTestReferenceValue = LeafCardCutoff;
            }
            importer.mipmapEnabled = true;
            importer.wrapMode = kind == TextureKind.ColorCutout ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; // textures repeat along the street
            importer.anisoLevel = 8;                                    // keeps the road sharp at low viewing angles
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
