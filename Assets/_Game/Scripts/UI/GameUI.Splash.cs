using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The start-up screen (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // the app opens on the game's own icon and name (instead of an engine logo), which then fade away
    // to show the start screen.
    //  - The icon picture is the app icon, copied into Resources/Splash by IconGenerator
    //  - It covers everything and catches taps while it is showing, so a tap cannot start a run underneath
    public partial class GameUI
    {
        // How long the screen stays, then how long it takes to fade out (seconds)
        private const float SplashHoldSeconds = 3.5f;
        private const float SplashFadeSeconds = 0.7f;

        // The first frames after opening can take long (the game is still loading); a frame counts for at most
        // this long, so loading time does not eat into the time the screen is seen (seconds)
        private const float SplashMaxFrameSeconds = 0.05f;

        // Sizes (UI pixels)
        private const float SplashIconSize = 420f;
        private const float SplashIconY = 120f;        // the icon's middle, above the screen's middle
        private const int SplashTitleSize = 84;
        private const int SplashTaglineSize = 36;

        // Where the icon picture is (inside a Resources folder)
        private const string SplashIconResource = "Splash/AppIconSplash";

        // The words under the icon
        private const string SplashTitle = "BHARAT DARSHAN";
        private const string SplashTagline = "A journey across India";

        private CanvasGroup splashGroup;   // the whole screen (faded out at the end); null once it is gone
        private float splashElapsed;       // seconds since the app opened

        // Builds the start-up screen on top of everything else
        private void BuildSplash()
        {
            RectTransform root = (RectTransform)canvas.transform;
            RectTransform splash = CreateRect("Splash", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            splashGroup = splash.gameObject.AddComponent<CanvasGroup>();

            Image background = CreateImage("Background", splash, Dark, false);
            SetAnchors(background.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.raycastTarget = true; // catches taps while the screen shows

            // The icon, with rounded corners (a rounded box masks the square picture)
            Texture2D iconPicture = Resources.Load<Texture2D>(SplashIconResource);
            if (iconPicture != null)
            {
                Image frame = CreateImage("IconFrame", splash, Color.white, true);
                RectTransform frameRect = frame.rectTransform;
                frameRect.anchorMin = frameRect.anchorMax = new Vector2(0.5f, 0.5f);
                frameRect.sizeDelta = new Vector2(SplashIconSize, SplashIconSize);
                frameRect.anchoredPosition = new Vector2(0f, SplashIconY);
                frame.gameObject.AddComponent<Mask>().showMaskGraphic = false;

                GameObject pictureObject = new GameObject("Icon", typeof(RectTransform));
                pictureObject.transform.SetParent(frameRect, false);
                RawImage picture = pictureObject.AddComponent<RawImage>();
                picture.texture = iconPicture;
                picture.raycastTarget = false;
                SetAnchors(picture.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            }
            else
            {
                // The picture is missing (an old build): the name alone still makes a fine start-up screen
                Debug.LogWarning("Bharat Darshan: splash icon not found in Resources/" + SplashIconResource);
            }

            float textTop = SplashIconY - SplashIconSize * 0.5f - 40f;
            Text title = CreateText("Title", splash, SplashTitle, SplashTitleSize, FontStyle.Bold, TextAnchor.MiddleCenter, Surface);
            SetAnchors(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(30f, textTop - 110f), new Vector2(-30f, textTop));
            title.resizeTextForBestFit = true; // narrow phones
            title.resizeTextMinSize = 48;
            title.resizeTextMaxSize = SplashTitleSize;

            Text tagline = CreateText("Tagline", splash, SplashTagline, SplashTaglineSize, FontStyle.Normal, TextAnchor.MiddleCenter, Warning);
            SetAnchors(tagline.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(30f, textTop - 170f), new Vector2(-30f, textTop - 110f));
            NoShadow(tagline);

            splash.SetAsLastSibling();
            splashElapsed = 0f;
        }

        // Every frame: holds the screen, fades it out, then removes it
        private void UpdateSplash()
        {
            if (splashGroup == null) return;
            splashElapsed += Mathf.Min(Time.unscaledDeltaTime, SplashMaxFrameSeconds);
            float fade = Mathf.Clamp01((splashElapsed - SplashHoldSeconds) / SplashFadeSeconds);
            splashGroup.alpha = 1f - fade;
            if (fade < 1f) return;
            Destroy(splashGroup.gameObject); // gone for good: the start screen is underneath
            splashGroup = null;
        }
    }
}
