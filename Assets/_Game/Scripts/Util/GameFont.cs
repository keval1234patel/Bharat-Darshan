using UnityEngine;

namespace InfiniteRoad.Util
{
    // GameFont gives every part of the game the same clean font: the HUD and menus, and the
    // lettering on the roadside boards. The font is picked once and then shared.
    public static class GameFont
    {
        // Size the system font is loaded at (big enough to stay sharp on large phone screens)
        private const int LoadSize = 64;

        // The font, once it has been picked
        private static Font cached;

        // Returns the game's font: a good-looking system font, or Unity's built-in font as a fallback
        public static Font Get()
        {
            if (cached != null) return cached;
            try
            {
                // Try good-looking fonts available on Windows, Android, Mac and iOS
                cached = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Roboto", "Helvetica Neue", "Arial" }, LoadSize);
            }
            catch (System.Exception exception)
            {
                // Some platforms (for example WebGL) have no system fonts; use the built-in font instead
                Debug.LogWarning("System font not available, using built-in font: " + exception.Message);
            }
            if (cached == null) cached = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return cached;
        }
    }
}
