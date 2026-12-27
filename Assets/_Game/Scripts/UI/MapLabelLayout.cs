using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // MapLabelLayout keeps city names on a map readable when many cities sit close together
    // (the northeast has eight capitals within a few hundred km). The most important names are placed
    // first; a name that would cover one already placed is hidden. Zooming in on the big map spreads the
    // cities apart, so the hidden names come back on their own.
    public static class MapLabelLayout
    {
        // Text lines are about this much taller than the font size
        private const float LineHeightShare = 1.15f;

        // Labels may come this close to each other before one is hidden (UI pixels)
        private const float Margin = 3f;

        // A letter is about this share of the font size wide (an estimate: the maps run this every frame,
        // so the exact text measuring, which is slow, is not used)
        private const float LetterWidthShare = 0.58f;

        // Shown labels, reused between calls so nothing new is made every frame
        private static readonly List<Rect> placed = new List<Rect>();
        private static readonly List<int> order = new List<int>();

        // Shows or hides each label.
        //   labels   - the name labels (already moved next to their dots, with their final font size)
        //   priority - one number per label: a bigger number is placed first (the city ahead, cities reached ...)
        public static void Declutter(IList<Text> labels, IList<int> priority)
        {
            placed.Clear();
            order.Clear();
            for (int i = 0; i < labels.Count; i++) order.Add(i);
            // Highest priority first; equal priorities keep the file order (stable: compare the index too)
            order.Sort((a, b) => priority[a] != priority[b] ? priority[b].CompareTo(priority[a]) : a.CompareTo(b));

            foreach (int index in order)
            {
                Text label = labels[index];
                if (label == null) continue;
                Rect area = TextArea(label);
                bool free = true;
                foreach (Rect other in placed)
                {
                    if (area.Overlaps(other)) { free = false; break; }
                }
                label.enabled = free;
                if (free) placed.Add(area);
            }
        }

        // The area a label's text covers, in its parent's space (the label is anchored to one point)
        private static Rect TextArea(Text label)
        {
            RectTransform rect = label.rectTransform;
            float width = (label.text != null ? label.text.Length : 0) * label.fontSize * LetterWidthShare + Margin * 2f;
            float height = label.fontSize * LineHeightShare + Margin * 2f;
            Vector2 position = rect.anchoredPosition;
            return new Rect(position.x - rect.pivot.x * width, position.y - rect.pivot.y * height, width, height);
        }
    }
}
