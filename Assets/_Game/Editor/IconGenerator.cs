using System.IO;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace InfiniteRoad.EditorTools
{
    // IconGenerator paints the app icon of "Bharat Darshan" in code (like every other picture in the game)
    // and sets it as the Android launcher icon.
    //
    // The picture: a saffron sunset sky, a big golden sun with the Taj Mahal standing in front of it as a deep
    // purple silhouette, green fields, and the game's road running straight to the horizon.
    //
    // Two versions are saved:
    //  - AppIcon.png: the full picture, used as the normal (legacy and round) icon
    //  - AppIconAdaptive.png: the same picture drawn smaller, for Android's "adaptive" icons. The phone cuts
    //    adaptive icons into a circle, squircle or rounded square and only shows the middle two thirds,
    //    so everything important must sit well inside the middle.
    //
    // Menu: Bharat Darshan > Make App Icon. GameBuilder and AndroidBuilder also call Apply().
    public static class IconGenerator
    {
        // Where the icon pictures are saved (inside Assets so Unity can use them as icons)
        private const string IconFolder = "Assets/_Game/Art/Icon";
        private const string IconPath = IconFolder + "/AppIcon.png";
        private const string AdaptiveIconPath = IconFolder + "/AppIconAdaptive.png";
        private const string EmptyLayerPath = IconFolder + "/AppIconEmptyLayer.png";

        // Size of the painted icon (pixels). Android's biggest launcher icon is 432 px; 1024 keeps it crisp.
        private const int IconSize = 1024;

        // Each pixel is the average of SuperSamples x SuperSamples points, which gives smooth (anti-aliased) edges
        private const int SuperSamples = 4;

        // How much smaller the adaptive picture is drawn, so its subject fits the middle part the phone shows
        private const float AdaptiveZoom = 1.35f;

        // ---------- Colours (Indian flag saffron and green, with the game's palette) ----------
        private static readonly Color SkyTop = Hex(0xE8590C);        // deep saffron at the top of the sky
        private static readonly Color SkyHorizon = Hex(0xFFC56B);    // warm gold near the horizon
        private static readonly Color SunColor = Hex(0xFFF1C9);      // the pale golden sun
        private static readonly Color SunGlow = Hex(0xFFDF8A);       // the soft ring of light around the sun
        private static readonly Color TajColor = Hex(0x3A1F5D);      // deep purple silhouette of the Taj Mahal
        private static readonly Color FieldNear = Hex(0x0B6B12);     // dark green fields at the bottom
        private static readonly Color FieldFar = Hex(0x2E9B2E);      // lighter green fields near the horizon
        private static readonly Color RoadColor = Hex(0x2B2D31);     // asphalt
        private static readonly Color LineColor = Hex(0xF8F9FA);     // white road markings

        // ---------- Layout, in "design" coordinates: x and y from -1 to 1, y up, (0, 0) is the middle ----------
        private const float HorizonY = -0.12f;          // where the sky meets the fields
        private const float SunCenterY = 0.14f;         // the sun sits just above the horizon, behind the Taj
        private const float SunRadius = 0.50f;
        private const float SunGlowWidth = 0.10f;       // how far the sun's glow reaches beyond its edge
        private const float RoadHalfWidthNear = 0.62f;  // half the road's width at the bottom edge
        private const float RoadHalfWidthFar = 0.015f;  // half its width at the horizon

        // Menu item: paints the icon and sets it on the app
        [MenuItem("Bharat Darshan/Make App Icon", priority = 10)]
        public static void MakeIconMenu()
        {
            Apply();
            EditorUtility.RevealInFinder(Path.GetFullPath(IconPath));
        }

        // Command line: paints the icon, sets it, and also copies it to Previews/ to look at, then closes Unity
        public static void MakeFromCommandLine()
        {
            try
            {
                Apply();
                Directory.CreateDirectory("Previews");
                File.Copy(IconPath, "Previews/27_app_icon.png", true);
                File.Copy(AdaptiveIconPath, "Previews/27_app_icon_adaptive.png", true);
                EditorApplication.Exit(0);
            }
            catch (System.Exception error)
            {
                // A disk or import problem: log it so it shows in the log file
                Debug.LogException(error);
                EditorApplication.Exit(1);
            }
        }

        // Paints both icon pictures (if needed), imports them and sets them as the app's icons
        public static void Apply()
        {
            Directory.CreateDirectory(IconFolder);
            SavePng(IconPath, Paint(1f));
            SavePng(AdaptiveIconPath, Paint(AdaptiveZoom));
            SavePng(EmptyLayerPath, EmptyPicture());

            Texture2D icon = ImportIcon(IconPath);
            Texture2D adaptive = ImportIcon(AdaptiveIconPath);
            Texture2D empty = ImportIcon(EmptyLayerPath);
            if (icon == null || adaptive == null || empty == null)
            {
                // The pictures did not import: keep the old icon rather than leave the app with none
                Debug.LogWarning("Bharat Darshan: the icon pictures could not be imported, icon not changed.");
                return;
            }

            // The default icon (used by every platform that has no icon of its own, and by the editor)
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            SetAndroidIcons(icon, adaptive, empty);
            AssetDatabase.SaveAssets();
        }

        // Fills every Android icon slot: adaptive icons get the smaller picture as their background layer
        // (with an empty foreground layer); round and legacy icons get the full picture
        private static void SetAndroidIcons(Texture2D icon, Texture2D adaptive, Texture2D empty)
        {
            NamedBuildTarget android = NamedBuildTarget.Android;
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(android, kind);
                bool isAdaptive = kind == AndroidPlatformIconKind.Adaptive;
                foreach (PlatformIcon slot in icons)
                {
                    if (isAdaptive)
                    {
                        slot.SetTexture(adaptive, 0); // layer 0: background
                        slot.SetTexture(empty, 1);    // layer 1: foreground (nothing on top)
                    }
                    else
                    {
                        slot.SetTexture(icon, 0);
                    }
                }
                PlayerSettings.SetPlatformIcons(android, kind, icons);
            }
        }

        // ------------------------------------------------------------------
        // Painting
        // ------------------------------------------------------------------

        // Paints the whole icon
        //   zoom - 1 draws the picture to fill the icon; bigger numbers draw it smaller (for adaptive icons)
        private static Texture2D Paint(float zoom)
        {
            Texture2D picture = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[IconSize * IconSize];
            float step = 1f / SuperSamples;

            for (int py = 0; py < IconSize; py++)
            {
                for (int px = 0; px < IconSize; px++)
                {
                    // Average several points inside this pixel for smooth edges
                    Color sum = Color.black;
                    for (int sy = 0; sy < SuperSamples; sy++)
                    {
                        for (int sx = 0; sx < SuperSamples; sx++)
                        {
                            float x = ((px + (sx + 0.5f) * step) / IconSize * 2f - 1f) * zoom;
                            float y = ((py + (sy + 0.5f) * step) / IconSize * 2f - 1f) * zoom;
                            sum += ColorAt(x, y);
                        }
                    }
                    Color average = sum / (SuperSamples * SuperSamples);
                    average.a = 1f; // the icon is fully solid; the phone cuts its own shape
                    pixels[py * IconSize + px] = average;
                }
            }
            picture.SetPixels(pixels);
            picture.Apply();
            return picture;
        }

        // A fully see-through picture (the empty foreground layer of the adaptive icon)
        private static Texture2D EmptyPicture()
        {
            const int emptySize = 432; // Android's adaptive layer size
            Texture2D picture = new Texture2D(emptySize, emptySize, TextureFormat.RGBA32, false);
            Color[] pixels = new Color[emptySize * emptySize]; // all (0, 0, 0, 0) = see-through
            picture.SetPixels(pixels);
            picture.Apply();
            return picture;
        }

        // The colour of the picture at one design point, painted back to front: sky, sun, Taj, fields, road
        private static Color ColorAt(float x, float y)
        {
            if (y >= HorizonY)
            {
                Color color = SkyColor(y);
                color = SunOver(color, x, y);
                if (InsideTaj(x, y)) color = TajColor;
                return color;
            }
            return GroundColor(x, y);
        }

        // The sunset sky: saffron at the top, gold at the horizon
        private static Color SkyColor(float y)
        {
            float t = Mathf.InverseLerp(HorizonY, 1f, y);
            return Color.Lerp(SkyHorizon, SkyTop, Mathf.SmoothStep(0f, 1f, t));
        }

        // Adds the sun and its soft glow on top of the sky
        private static Color SunOver(Color sky, float x, float y)
        {
            float distance = Mathf.Sqrt(x * x + (y - SunCenterY) * (y - SunCenterY));
            if (distance <= SunRadius) return SunColor;
            float glow = 1f - Mathf.Clamp01((distance - SunRadius) / SunGlowWidth);
            return Color.Lerp(sky, SunGlow, glow * glow * 0.8f);
        }

        // True when the point is part of the Taj Mahal silhouette, which stands on the horizon:
        // a wide base, a tall drum with the big onion dome and its spire, two small side domes and two minarets
        private static bool InsideTaj(float x, float y)
        {
            float ax = Mathf.Abs(x); // the Taj is the same on both sides
            float baseTop = HorizonY + 0.20f;

            // Platform and main hall
            if (ax <= 0.34f && y <= baseTop) return true;
            // Drum under the big dome
            if (ax <= 0.13f && y <= baseTop + 0.08f) return true;
            // Big onion dome: a circle, plus a narrowing point on top
            float domeY = baseTop + 0.19f;
            if (InCircle(x, y, 0f, domeY, 0.15f)) return true;
            if (y > domeY && y <= domeY + 0.24f && ax <= 0.15f * (1f - (y - domeY) / 0.24f) * 0.9f) return true;
            // Spire on top of the dome
            if (ax <= 0.010f && y <= domeY + 0.33f) return true;
            // Two small domes on the corners of the hall
            if (InCircle(ax, y, 0.24f, baseTop + 0.035f, 0.055f)) return true;
            // Two minarets, each with a small cap
            if (ax >= 0.43f && ax <= 0.47f && y <= baseTop + 0.25f) return true;
            if (InCircle(ax, y, 0.45f, baseTop + 0.27f, 0.032f)) return true;
            return false;
        }

        // Green fields below the horizon, darker towards the viewer, with the road on top
        private static Color GroundColor(float x, float y)
        {
            // depth: 0 at the horizon, 1 at the bottom edge of the design area (more below it, in the adaptive icon)
            float depth = (HorizonY - y) / (HorizonY + 1f);
            Color color = Color.Lerp(FieldFar, FieldNear, Mathf.Clamp01(depth));

            // The road gets narrower towards the horizon, as in perspective (and keeps widening below the design area)
            float halfWidth = Mathf.LerpUnclamped(RoadHalfWidthFar, RoadHalfWidthNear, depth);
            float across = Mathf.Abs(x) / halfWidth; // 0 in the middle of the road, 1 at its edge
            if (across > 1f) return color;

            color = RoadColor;
            // White edge lines
            if (across > 0.86f && across < 0.94f) return LineColor;
            // Dashed centre line: dashes get shorter towards the horizon (1 / distance, like a real road)
            float distanceAlong = 1f / (HorizonY - y + 0.06f);
            bool dash = Mathf.Repeat(distanceAlong * 0.9f, 1f) < 0.5f;
            if (dash && across < 0.05f) return LineColor;
            return color;
        }

        // True when (x, y) lies inside the circle at (cx, cy) with radius r
        private static bool InCircle(float x, float y, float cx, float cy, float r)
        {
            float dx = x - cx, dy = y - cy;
            return dx * dx + dy * dy <= r * r;
        }

        // ------------------------------------------------------------------
        // Saving and importing
        // ------------------------------------------------------------------

        // Writes a picture as a PNG file
        private static void SavePng(string path, Texture2D picture)
        {
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture); // only the file is needed now
        }

        // Imports a saved PNG as an uncompressed, full-quality picture that Unity can use as an icon
        private static Texture2D ImportIcon(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.maxTextureSize = IconSize;
                importer.isReadable = true; // Unity reads the pixels to make each icon size
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // Turns a hex colour like 0xE8590C into a Unity Color
        private static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }
    }
}
