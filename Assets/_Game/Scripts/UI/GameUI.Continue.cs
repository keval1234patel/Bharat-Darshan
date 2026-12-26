using System;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // "Continue?" after a crash (the rest of GameUI is in GameUI.cs and GameUI.Journey.cs):
    //  - the crash card offers two buttons: CONTINUE (watch an ad) and START AGAIN
    //  - CONTINUE plays a rewarded ad; when it has finished, the runner gets up and the run goes on
    //  - every crash offers both buttons: a run can be continued as many times as the player likes
    //
    // ABOUT THE AD: real ads need an ad network account (for example Unity LevelPlay or Google AdMob),
    // its SDK and the app's ad unit ids. Until those exist, ShowRewardedAd plays a short placeholder
    // "advertisement" screen instead. Replace the body of ShowRewardedAd with the SDK's rewarded-ad call
    // and call the same "onFinished" when the player earns the reward.
    // Because many players are children, the ad network must be set up for child-directed apps
    // (COPPA and the Google Play Families policy).
    public partial class GameUI
    {
        // ---------- Continue buttons ----------

        // Height of the two buttons and their distance from the bottom of the crash card (UI pixels)
        private const float ContinueButtonHeight = 120f;
        private const float RestartButtonHeight = 105f;
        private const float RestartButtonBottom = 45f;
        private const float ContinueButtonBottom = 170f;
        private const float CardButtonHalfWidth = 320f;

        private GameObject continueButton;   // "CONTINUE  ▶  WATCH AD"
        private Text restartLabel;           // "START AGAIN" (bigger when it is the only button)

        // ---------- Placeholder ad ----------

        // How long the placeholder ad lasts (real seconds)
        private const float PlaceholderAdSeconds = 5f;

        private GameObject adPanel;          // the full-screen placeholder ad
        private Text adCountdownText;        // "Your run continues in 5"
        private float adTimeLeft;            // seconds until the placeholder ad ends (0 = not showing)
        private Action adFinished;           // what to do when the ad has finished

        // Builds the two buttons at the bottom of the crash card
        private void BuildContinueButtons(RectTransform card)
        {
            Button continueRun = CreateButton("Continue", card, "CONTINUE  ▶  WATCH AD", Success, 44);
            SetAnchors((RectTransform)continueRun.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-CardButtonHalfWidth, ContinueButtonBottom), new Vector2(CardButtonHalfWidth, ContinueButtonBottom + ContinueButtonHeight));
            continueRun.onClick.AddListener(OnContinuePressed);
            continueButton = continueRun.gameObject;

            Button again = CreateButton("StartAgain", card, "START AGAIN", Primary, 48);
            SetAnchors((RectTransform)again.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-CardButtonHalfWidth, RestartButtonBottom), new Vector2(CardButtonHalfWidth, RestartButtonBottom + RestartButtonHeight));
            again.onClick.AddListener(() => GameManager.Instance?.Restart());
            restartLabel = again.GetComponentInChildren<Text>();
        }

        // Shows CONTINUE only while the run may still be continued
        private void RefreshContinueButtons(GameManager game)
        {
            bool canContinue = game != null && game.CanContinue;
            continueButton.SetActive(canContinue);
            restartLabel.fontSize = canContinue ? 48 : 56;
            restartLabel.text = canContinue ? "START AGAIN" : "PLAY AGAIN"; // after END TRIP there is no crash to start again from
        }

        // CONTINUE was pressed: play the ad, then continue the run
        private void OnContinuePressed()
        {
            GameManager game = GameManager.Instance;
            if (game == null || !game.CanContinue || adTimeLeft > 0f) return; // not crashed, or an ad is already playing
            ShowRewardedAd(() => GameManager.Instance?.ContinueRun());
        }

        // Plays a rewarded ad and calls onFinished when the player has watched it.
        // For now this is a placeholder screen (see the note at the top of this file).
        private void ShowRewardedAd(Action onFinished)
        {
            adFinished = onFinished;
            adTimeLeft = PlaceholderAdSeconds;
            ShowOnly(null);
            adPanel.SetActive(true);
            GameAudio.SetAdPlaying(true); // the game is silent while the ad plays
        }

        // Counts the placeholder ad down (real time: the game may be in slow motion), then finishes it
        private void UpdateAd()
        {
            if (adTimeLeft <= 0f) return;
            adTimeLeft -= Time.unscaledDeltaTime;
            adCountdownText.text = "Your run continues in " + Mathf.CeilToInt(Mathf.Max(adTimeLeft, 0f));
            if (adTimeLeft > 0f) return;

            adTimeLeft = 0f;
            adPanel.SetActive(false);
            GameAudio.SetAdPlaying(false); // sound back on
            Action finished = adFinished;
            adFinished = null;
            finished?.Invoke();
        }

        // True while the placeholder ad is on screen
        private bool AdShowing => adTimeLeft > 0f;

        // Builds the full-screen placeholder ad (hidden until needed)
        private void BuildAdPanel(RectTransform root)
        {
            adPanel = CreateRect("AdPanel", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero).gameObject;
            RectTransform panel = adPanel.GetComponent<RectTransform>();

            Image background = CreateImage("Background", panel, new Color(Dark.r, Dark.g, Dark.b, 0.97f), false);
            SetAnchors(background.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.raycastTarget = true; // the game behind cannot be tapped during the ad

            Text label = CreateText("Label", panel, "ADVERTISEMENT", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Muted);
            SetAnchors(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 300f), new Vector2(0f, 360f));

            Image box = CreateImage("AdBox", panel, Primary, true);
            SetAnchors(box.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-400f, -230f), new Vector2(400f, 270f));
            Text boxText = CreateText("AdText", box.rectTransform, "Your ad here\n\n(placeholder until an ad network is connected)",
                40, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(boxText.rectTransform, Vector2.zero, Vector2.one, new Vector2(30f, 30f), new Vector2(-30f, -30f));

            adCountdownText = CreateText("Countdown", panel, "", 40, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(adCountdownText.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -340f), new Vector2(0f, -270f));

            adPanel.SetActive(false);
        }
    }
}
