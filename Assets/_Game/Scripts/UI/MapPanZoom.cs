using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace InfiniteRoad.UI
{
    // MapPanZoom lets the player move around the big route map with their fingers:
    //   - one finger dragging moves the map
    //   - two fingers pinching in or out zoom (around the point between the fingers)
    //   - a mouse wheel zooms too (handy in the editor)
    // It sits on a see-through panel over the map, which catches the touches, and moves the RouteMapGraphic's view.
    // It works with Unity's UI events, so it does not care which input system the game uses.
    public class MapPanZoom : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IScrollHandler
    {
        // How much one notch of the mouse wheel zooms
        private const float WheelZoomStep = 1.15f;

        // The map this panel moves (set by GameUI when it builds the pop-up)
        public RouteMapGraphic Map { get; set; }

        // Where each finger currently touching the panel is (screen pixels), by finger id
        private readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();

        // A finger touched the panel: remember it
        public void OnPointerDown(PointerEventData eventData)
        {
            fingers[eventData.pointerId] = eventData.position;
        }

        // A finger left the panel: forget it
        public void OnPointerUp(PointerEventData eventData)
        {
            fingers.Remove(eventData.pointerId);
        }

        // A finger moved: one finger pans; with two fingers, the pinch zooms and the middle point pans
        public void OnDrag(PointerEventData eventData)
        {
            if (Map == null) return; // not set up yet: nothing to move
            if (!fingers.ContainsKey(eventData.pointerId)) fingers[eventData.pointerId] = eventData.position - eventData.delta;

            if (fingers.Count >= 2)
            {
                // Where both fingers were before this move, and where they are now
                Vector2 otherFinger = Vector2.zero;
                foreach (KeyValuePair<int, Vector2> finger in fingers)
                {
                    if (finger.Key != eventData.pointerId) { otherFinger = finger.Value; break; }
                }
                Vector2 before = fingers[eventData.pointerId];
                Vector2 after = eventData.position;

                float distanceBefore = Vector2.Distance(before, otherFinger);
                float distanceAfter = Vector2.Distance(after, otherFinger);
                if (distanceBefore > 1f && distanceAfter > 1f)
                {
                    // Fingers moving apart zoom in, moving together zoom out, around the point between them
                    Map.ZoomAtScreenPoint((after + otherFinger) * 0.5f, distanceAfter / distanceBefore, eventData.pressEventCamera);
                }
                // The middle point moved half as far as this finger did
                Map.PanByScreenPixels(eventData.delta * 0.5f, eventData.pressEventCamera);
            }
            else
            {
                Map.PanByScreenPixels(eventData.delta, eventData.pressEventCamera);
            }
            fingers[eventData.pointerId] = eventData.position;
        }

        // The mouse wheel zooms around the mouse pointer
        public void OnScroll(PointerEventData eventData)
        {
            if (Map == null) return;
            float factor = eventData.scrollDelta.y > 0f ? WheelZoomStep : 1f / WheelZoomStep;
            Map.ZoomAtScreenPoint(eventData.position, factor, eventData.enterEventCamera);
        }

        // The panel was hidden (pop-up closed): forget any fingers still down
        private void OnDisable()
        {
            fingers.Clear();
        }
    }
}
