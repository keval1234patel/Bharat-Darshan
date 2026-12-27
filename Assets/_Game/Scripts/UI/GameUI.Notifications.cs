using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Closing notification cards with a swipe (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - the cards (city, state, famous place / river / treasure) and the small banner now stay up longer,
    //    so there is time to read them calmly
    //  - a player who has finished reading swipes the card UP to send it away at once
    //  - a swipe up that starts on a card closes the card and does NOT make the runner jump;
    //    a swipe up anywhere else still jumps as before
    //  - each card has a small grab bar at its bottom edge, a familiar sign that it can be swiped
    public partial class GameUI
    {
        // Size of the grab bar at the bottom of each card, and its distance from the card's bottom edge (UI pixels)
        private const float SwipeHandleWidth = 90f;
        private const float SwipeHandleHeight = 7f;
        private const float SwipeHandleBottom = 6f;

        // How see-through the grab bar is (it is a hint, it should not catch the eye more than the text)
        private const float SwipeHandleAlpha = 0.55f;

        // Extra room (UI pixels) around a card that still counts as "on the card", so a swipe that starts
        // just below its edge still closes it (a finger is wide)
        private const float SwipeHitMargin = 40f;

        // Adds the small rounded grab bar at the bottom middle of a card
        private void AddSwipeHandle(RectTransform card)
        {
            Image handle = CreateImage("SwipeHandle", card, WithAlpha(Color.white, SwipeHandleAlpha), true);
            SetAnchors(handle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-SwipeHandleWidth * 0.5f, SwipeHandleBottom), new Vector2(SwipeHandleWidth * 0.5f, SwipeHandleBottom + SwipeHandleHeight));
        }

        // Called by the input reader when the player swipes up, with the screen point where the swipe started.
        // If a card is showing under that point, it starts sliding away now and true is returned (no jump).
        private bool TryCloseNotificationAt(Vector2 screenPoint)
        {
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Running) return false; // cards only matter during a run

            // Cards are checked from the top-most (drawn last) to the bottom-most
            if (CardUnderPoint(famousGroup, famousRect, famousTimer, FamousCardSlideTime, screenPoint))
            {
                famousTimer = FamousCardSlideTime; // the normal slide-out plays from here
                Speech.Skip(Speech.InfoTag); // the card is gone: skip its words (the others still follow)
                return true;
            }
            if (CardUnderPoint(stateCardGroup, stateCardRect, stateCardTimer, StateCardSlideTime, screenPoint))
            {
                stateCardTimer = StateCardSlideTime;
                Speech.Skip(Speech.StateTag);
                return true;
            }
            if (CardUnderPoint(cityCardGroup, cityCardRect, cityCardTimer, CityCardSlideTime, screenPoint))
            {
                cityCardTimer = CityCardSlideTime;
                Speech.Skip(Speech.CityTag);
                return true;
            }
            RectTransform toastRect = toastBackground != null ? toastBackground.rectTransform : null;
            if (CardUnderPoint(toastGroup, toastRect, toastTimer, ToastFadeTime, screenPoint))
            {
                toastTimer = ToastFadeTime;
                return true;
            }
            return false;
        }

        // True when a card is on screen, not already leaving, and the point is on it (or just around it)
        //   timer     - seconds the card has left on screen
        //   leaveTime - seconds its slide-out takes (a card already sliding away is left alone)
        private bool CardUnderPoint(CanvasGroup group, RectTransform rect, float timer, float leaveTime, Vector2 screenPoint)
        {
            if (group == null || rect == null || !group.gameObject.activeInHierarchy) return false;
            if (timer <= leaveTime) return false; // already on its way out

            // An overlay canvas uses no camera; a camera canvas (editor previews) uses its own
            Camera eventCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPoint, eventCamera, out Vector2 local)) return false;

            Rect area = rect.rect;
            area.xMin -= SwipeHitMargin;
            area.xMax += SwipeHitMargin;
            area.yMin -= SwipeHitMargin;
            area.yMax += SwipeHitMargin;
            return area.Contains(local);
        }
    }
}
