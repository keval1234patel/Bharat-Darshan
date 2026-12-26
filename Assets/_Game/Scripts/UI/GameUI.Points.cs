using InfiniteRoad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Points (the rest of GameUI is in GameUI.cs, GameUI.Journey.cs and GameUI.Continue.cs):
    //  - the runner earns +1 point for every obstacle it jumps over or slides under (see PlayerController)
    //  - the HUD shows the total ("★ 12") at the top left, next to the pause button
    //  - each point pops up as a green "+1" above the runner that floats up and fades away
    //  - the crash card shows the points of the run
    public partial class GameUI
    {
        // ---------- Points counter ----------

        // How much bigger the counter grows for a moment when a point is earned, and how fast it settles back
        private const float PointsBumpScale = 1.25f;
        private const float PointsBumpSettleSpeed = 4f;

        private Text pointsText;            // "★ 12"
        private float pointsBump;           // 0..1, how much of the "grow" is left

        // ---------- "+1" pop ----------

        // How long the "+1" stays on screen (seconds), and how far it floats up in that time (UI pixels)
        private const float PointPopDuration = 0.7f;
        private const float PointPopRise = 120f;

        // Where the "+1" starts: this far above the middle of the screen (about above the runner's head)
        private const float PointPopStartY = 60f;

        private Text pointPopText;          // the floating "+1" (also used for "SPEED RUSH!")
        private float pointPopTimer;        // seconds the pop has left (0 = hidden)
        private float pointPopLength = PointPopDuration; // how long the current pop lasts in all (seconds)
        private Color pointPopColor = Success;           // colour of the current pop

        // Builds the points counter and the "+1" pop (the pop is hidden until a point is earned)
        private void BuildPointsHud(RectTransform hud)
        {
            // Between the pause button (ends at x = 150) and the km counter in the middle (starts near x = 330);
            // the coins of the run sit just below it (see GameUI.Shop)
            pointsText = CreateText("Points", hud, PointsLabel(0), 40, FontStyle.Bold, TextAnchor.MiddleLeft, Surface);
            SetAnchors(pointsText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -114f), new Vector2(330f, -60f));
            pointsText.resizeTextForBestFit = true; // big totals like "★ 1,250" shrink instead of running into the km
            pointsText.resizeTextMinSize = 22;
            pointsText.resizeTextMaxSize = 40;
            pointsText.rectTransform.pivot = new Vector2(0f, 0.5f); // grows from its left edge when bumped
            pointsText.gameObject.SetActive(false); // no obstacles any more, so no points to count: kept hidden

            pointPopText = CreateText("PointPop", hud, "+1", 64, FontStyle.Bold, TextAnchor.MiddleCenter, Success);
            pointPopText.horizontalOverflow = HorizontalWrapMode.Overflow; // "SPEED RUSH!" stays on one line
            SetAnchors(pointPopText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -45f), new Vector2(150f, 45f));
            Outline outline = pointPopText.gameObject.AddComponent<Outline>(); // white edge: readable over the road
            outline.effectColor = new Color(1f, 1f, 1f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
            pointPopText.gameObject.SetActive(false);
        }

        // "★ 12"
        private static string PointsLabel(int points)
        {
            return "★ " + points.ToString("N0");
        }

        // A point was earned: update the counter, bump it, and pop up a "+1"
        private void OnPointScored(int total)
        {
            if (pointsText == null) return; // HUD not built yet
            pointsText.text = PointsLabel(total);
            pointsBump = 1f;
            ShowPop("+1", Success, PointPopDuration);
        }

        // Floats a short word up from above the runner, e.g. "+1" or "SPEED RUSH!"
        //   seconds - how long it stays on screen
        private void ShowPop(string word, Color color, float seconds)
        {
            if (pointPopText == null) return; // HUD not built yet
            pointPopText.text = word;
            pointPopColor = color;
            pointPopText.color = color; // right away, so the first frame is already the right colour
            pointPopLength = Mathf.Max(seconds, 0.1f); // never zero: it is divided by below
            pointPopTimer = pointPopLength;
            pointPopText.gameObject.SetActive(true);
        }

        // Animates the counter's bump and the floating "+1" (real time, so they still play during slow motion)
        private void UpdatePointPop()
        {
            if (pointsText == null) return;

            // A new run (the scene reloads) or no points yet: keep the counter in step with the game
            GameManager game = GameManager.Instance;
            if (game != null && game.Points == 0 && pointsText.text != PointsLabel(0)) pointsText.text = PointsLabel(0);

            // Counter: grow quickly, then settle back to normal size
            pointsBump = Mathf.MoveTowards(pointsBump, 0f, Time.unscaledDeltaTime * PointsBumpSettleSpeed);
            float scale = 1f + (PointsBumpScale - 1f) * pointsBump;
            pointsText.rectTransform.localScale = new Vector3(scale, scale, 1f);

            // "+1": float up and fade out
            if (pointPopTimer <= 0f) return;
            pointPopTimer -= Time.unscaledDeltaTime;
            float progress = 1f - Mathf.Clamp01(pointPopTimer / pointPopLength); // 0 = just appeared, 1 = gone
            pointPopText.rectTransform.anchoredPosition = new Vector2(0f, PointPopStartY + PointPopRise * progress);
            pointPopText.color = WithAlpha(pointPopColor, 1f - progress * progress); // stays solid at first, then fades
            if (pointPopTimer <= 0f) pointPopText.gameObject.SetActive(false);
        }

        // " · ★ 12 points · ● 48 coins" for the crash card (each part only when something was earned)
        private static string PointsSummary(GameManager game)
        {
            if (game == null) return "";
            string summary = "";
            if (game.Points > 0) summary += "  ·  ★ " + game.Points.ToString("N0") + (game.Points == 1 ? " point" : " points");
            if (game.Coins > 0) summary += "  ·  ● " + game.Coins.ToString("N0") + (game.Coins == 1 ? " coin" : " coins");
            return summary;
        }
    }
}
