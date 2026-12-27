using InfiniteRoad.Util;
using UnityEngine;

namespace InfiniteRoad.World
{
    // The farm fields beside the road (the rest of HighwayBuilder is in the other HighwayBuilder.*.cs files).
    // To look like real Indian farmland instead of flat painted strips:
    //   - the plots nearest the road have real rows: green crops (wheat, paddy), tall yellow mustard,
    //     ridged ploughed earth, short dry stubble; some rows run along the road, some across it
    //   - neighbouring plots differ a little in shade (one green is deeper, one dry field paler)
    //   - straw haystacks stand in some fields, as after every harvest in the Indian countryside
    public static partial class HighwayBuilder
    {
        // ---------- Extra ground slots (0-6 are in HighwayBuilder.cs) ----------

        // A deeper green crop and a paler dry field, so side-by-side plots are not the same shade
        private const int GroundGreenDeep = 7, GroundDryPale = 8;

        // Number of material slots of the ground mesh (see GroundMaterials)
        private const int GroundSlotCount = 10; // slot 9 is Ladakh's gravel (HighwayBuilder.Mountains.cs)

        // Colours of the two extra field shades (multiplied with the field texture)
        private static readonly Color DeepGreenFieldTint = new Color(0.78f, 0.88f, 0.72f);
        private static readonly Color PaleDryFieldTint = new Color(1.12f, 1.06f, 0.9f);

        // Chance that a green or dry plot uses its other shade
        private const double OtherShadeChance = 0.4;

        // ---------- Crop rows ----------

        // Rows are kept this far inside a plot, off its ridges (meters)
        private const float RowEdgeGap = 0.4f;

        // Chance that a plot's rows run across the land (towards the horizon) instead of along the road
        private const double RowsAcrossChance = 0.5;

        // ---------- Haystacks ----------

        // Chance of haystacks on a side of a chunk (not in the desert), and how far from the road they stand (meters)
        private const double HaystackChance = 0.35;
        private const float HaystackMinX = 18f, HaystackMaxX = 60f;

        // The ground materials made for a theme (made once, then shared by every chunk)
        private static WorldTheme groundPaletteTheme;
        private static Material[] groundPalette;

        // The materials of the ground mesh, in slot order (an older theme without the regional materials falls back to similar ones)
        private static Material[] GroundMaterials(WorldTheme theme)
        {
            if (groundPalette != null && groundPaletteTheme == theme) return groundPalette; // already made
            groundPalette = new[]
            {
                theme.shoulder, theme.grassVerge, theme.fieldGreen, theme.fieldDry, theme.fieldPloughed,
                theme.sand != null ? theme.sand : theme.fieldDry,
                theme.mustard != null ? theme.mustard : theme.fieldDry,
                TintedCopy(theme.fieldGreen, DeepGreenFieldTint, "FieldGreenDeep", false),
                TintedCopy(theme.fieldDry, PaleDryFieldTint, "FieldDryPale", false),
                TintedCopy(theme.sand != null ? theme.sand : theme.fieldDry, BarrenGroundTint, "GroundBarren", false)
            };
            groundPaletteTheme = theme;
            return groundPalette;
        }

        // Now and then swaps a green or dry plot for its other shade
        private static int VaryFieldShade(System.Random random, int slot)
        {
            if (random.NextDouble() >= OtherShadeChance) return slot;
            if (slot == GroundGreen) return GroundGreenDeep;
            if (slot == GroundDry) return GroundDryPale;
            return slot;
        }

        // Adds the rows of a plot: crops, ploughed ridges or stubble, depending on what the plot is.
        //   innerX / outerX - the plot's distance from the road centre (both positive); z0 / z1 - its ends along the road
        private static void AddCropRows(MeshBuilder builder, System.Random random, float side, float innerX, float outerX,
            float z0, float z1, int slot)
        {
            // How tall and how far apart the rows are, by what grows in the plot
            float height, spacing, width;
            switch (slot)
            {
                case GroundGreen:
                case GroundGreenDeep: height = RandomRange(random, 0.3f, 0.45f); spacing = 0.7f; width = 0.5f; break;  // wheat, paddy
                case GroundMustard: height = RandomRange(random, 0.5f, 0.65f); spacing = 0.8f; width = 0.6f; break;     // tall mustard
                case GroundPloughed: height = 0.14f; spacing = 0.55f; width = 0.45f; break;                              // ploughed ridges
                case GroundDry:
                case GroundDryPale:
                    if (random.NextDouble() < 0.5) return; // a bare, harvested field
                    height = 0.1f; spacing = 0.5f; width = 0.3f; break;                                                  // short stubble
                default: return; // sand and anything else: no rows
            }

            // A row's cross-section: a low ridge, wide at the bottom and narrow at the top
            Vector2[] ridge =
            {
                new Vector2(-width * 0.5f, 0f), new Vector2(width * 0.5f, 0f),
                new Vector2(width * 0.18f, height), new Vector2(-width * 0.18f, height)
            };
            float groundY = FieldTop - 0.02f; // sunk a touch so no gap shows under the row

            float xFrom = innerX + RowEdgeGap, xTo = outerX - RowEdgeGap;
            float zFrom = z0 + RowEdgeGap, zTo = z1 - RowEdgeGap;
            if (xTo <= xFrom || zTo <= zFrom) return; // the plot is too small for rows

            if (random.NextDouble() < RowsAcrossChance)
            {
                // Rows across the land, running away from the road towards the horizon
                for (float z = zFrom + spacing * 0.5f; z < zTo; z += spacing)
                {
                    // Turned a quarter: the extrusion's length (local Z) now runs across the land (world X)
                    builder.SetTransform(new Vector3(0f, groundY, z), Quaternion.Euler(0f, 90f, 0f));
                    float a = side * xFrom, b = side * xTo;
                    builder.AddExtrusion(ridge, Mathf.Min(a, b), Mathf.Max(a, b), slot, 6f);
                }
            }
            else
            {
                // Rows along the road
                for (float x = xFrom + spacing * 0.5f; x < xTo; x += spacing)
                {
                    builder.SetTransform(new Vector3(side * x, groundY, 0f), Quaternion.identity);
                    builder.AddExtrusion(ridge, zFrom, zTo, slot, 6f);
                }
            }
            builder.ResetTransform();
        }

        // Straw haystacks standing in the fields: a rounded stack, sometimes with a smaller one beside it
        private static void AddHaystacks(MeshBuilder builder, System.Random random, float side, float length, ScenicRegion region)
        {
            // No haystacks in the deserts, nor on the terraces (they would sink into the steps)
            if (region == ScenicRegion.Desert || IsHillRegion(region) || random.NextDouble() >= HaystackChance) return;
            Vector3 ground = new Vector3(side * RandomRange(random, HaystackMinX, HaystackMaxX), FieldTop, RandomRange(random, 3f, length - 3f));
            AddHaystack(builder, random, ground, RandomRange(random, 0.9f, 1.3f));
            if (random.NextDouble() < 0.5)
            {
                Vector3 beside = ground + new Vector3(RandomRange(random, -3f, 3f), 0f, RandomRange(random, 2.5f, 4f));
                AddHaystack(builder, random, beside, RandomRange(random, 0.6f, 0.85f));
            }
        }

        // One haystack: straw piled in a slightly bulging drum with a rounded, lumpy top
        private static void AddHaystack(MeshBuilder builder, System.Random random, Vector3 ground, float scale)
        {
            float radius = 1.3f * scale;
            float drumHeight = RandomRange(random, 1.2f, 1.7f) * scale;
            builder.AddTaperedCylinder(ground + Vector3.down * 0.05f, radius, radius * 0.88f, drumHeight, 12, TreeLeavesDry);
            builder.AddEllipsoid(ground + Vector3.up * drumHeight, new Vector3(radius * 0.92f, radius * 0.85f, radius * 0.92f),
                ClumpRings, 12, TreeLeavesDry, 0.1f, random.Next(), LeafUvTile);
        }
    }
}
