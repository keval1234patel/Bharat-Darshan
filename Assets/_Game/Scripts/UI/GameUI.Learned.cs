using System.Collections.Generic;
using InfiniteRoad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The LEARNED page of the MY INDIA book (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // every fact card the player has ever seen on the road, grouped by state, so it can be read again later.
    public partial class GameUI
    {
        // The page number of LEARNED in the MY INDIA tabs
        private const int LearnedPage = 5;

        // Sizes on the page (UI pixels)
        private const float LearnedHeaderHeight = 70f;   // the state's name bar
        private const float LearnedCardHeight = 150f;    // one learned fact
        private const float LearnedGap = 12f;            // space between rows
        private const float LearnedGroupGap = 26f;       // extra space before the next state

        private RectTransform learnedContent;            // the scrolling list on the LEARNED page

        // Fills the LEARNED page: a bar per state (in the order they were first visited), then its facts
        private void BuildLearnedPage()
        {
            if (learnedContent == null) return;
            ClearChildren(learnedContent);
            IReadOnlyList<LearnedFact> album = LearnedFacts.Album;

            if (album.Count == 0)
            {
                Text empty = CreateText("Empty", learnedContent, "Nothing here yet!\nRun on India's roads: every famous thing, word and person " +
                    "you see on the way is kept here to read again.", 32, FontStyle.Normal, TextAnchor.UpperCenter, CardMuted);
                PlaceInCard(empty.rectTransform, 0f, -40f, IndiaPageWidth, 300f);
                NoShadow(empty);
                learnedContent.sizeDelta = new Vector2(0f, 340f);
                return;
            }

            // Group by state, keeping the order in which the states were first seen
            List<string> stateOrder = new List<string>();
            Dictionary<string, List<LearnedFact>> byState = new Dictionary<string, List<LearnedFact>>();
            foreach (LearnedFact fact in album)
            {
                string state = string.IsNullOrEmpty(fact.state) ? "India" : fact.state;
                if (!byState.TryGetValue(state, out List<LearnedFact> list))
                {
                    list = new List<LearnedFact>();
                    byState[state] = list;
                    stateOrder.Add(state);
                }
                list.Add(fact);
            }

            float top = 0f;
            foreach (string state in stateOrder)
            {
                List<LearnedFact> facts = byState[state];
                Image header = CreateImage("State " + state, learnedContent, Primary, true);
                PlaceInCard(header.rectTransform, 0f, -top, IndiaPageWidth, LearnedHeaderHeight);
                Text headerText = CreateText("Name", header.rectTransform, state.ToUpperInvariant() + "  ·  " + facts.Count, 32,
                    FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
                SetAnchors(headerText.rectTransform, Vector2.zero, Vector2.one, new Vector2(24f, 0f), new Vector2(-24f, 0f));
                top += LearnedHeaderHeight + LearnedGap;

                foreach (LearnedFact fact in facts)
                {
                    BuildLearnedCard(fact, top);
                    top += LearnedCardHeight + LearnedGap;
                }
                top += LearnedGroupGap;
            }
            learnedContent.sizeDelta = new Vector2(0f, top);
            learnedContent.anchoredPosition = Vector2.zero; // back to the top
        }

        // One white card: a small coloured line saying what it is, the name, and the fact
        private void BuildLearnedCard(LearnedFact fact, float top)
        {
            Image card = CreateImage("Learned " + fact.title, learnedContent, Color.white, true);
            PlaceInCard(card.rectTransform, 0f, -top, IndiaPageWidth, LearnedCardHeight);

            Color kindColor = LearnedKindColor(fact.kind);
            Image stripe = CreateImage("Stripe", card.rectTransform, kindColor, false);
            SetAnchors(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 12f), new Vector2(PostcardStripeWidth, -12f));

            Text kindText = CreateText("Kind", card.rectTransform, LearnedKindLabel(fact), 22, FontStyle.Bold, TextAnchor.MiddleLeft, kindColor);
            SetAnchors(kindText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -40f), new Vector2(-20f, -8f));

            Text titleText = CreateText("Title", card.rectTransform, fact.title, 32, FontStyle.Bold, TextAnchor.MiddleLeft, Dark);
            SetAnchors(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -82f), new Vector2(-20f, -38f));
            titleText.resizeTextForBestFit = true;
            titleText.resizeTextMinSize = 20;
            titleText.resizeTextMaxSize = 32;

            string factLine = fact.kind == LearnedKind.Word ? "It means: " + fact.fact : fact.fact;
            Text factText = CreateText("Fact", card.rectTransform, factLine, 24, FontStyle.Normal, TextAnchor.UpperLeft, Dark);
            SetAnchors(factText.rectTransform, Vector2.zero, Vector2.one, new Vector2(34f, 8f), new Vector2(-20f, -84f));
            factText.resizeTextForBestFit = true; // a long fact shrinks to fit its card
            factText.resizeTextMinSize = 16;
            factText.resizeTextMaxSize = 24;

            NoShadow(kindText);
            NoShadow(titleText);
            NoShadow(factText);
        }

        // The small line on a learned card, e.g. "FAMOUS IN JAIPUR", "BORN IN KOLKATA", "WORD  ·  GUJARATI"
        private static string LearnedKindLabel(LearnedFact fact)
        {
            string place = string.IsNullOrEmpty(fact.place) ? "" : fact.place.ToUpperInvariant();
            switch (fact.kind)
            {
                case LearnedKind.Person: return "BORN IN " + place;
                case LearnedKind.Word: return "WORD  ·  " + place;
                case LearnedKind.Place: return "FAMOUS PLACE ON THE ROAD";
                default: return "FAMOUS IN " + place;
            }
        }

        // Each kind of fact has its own colour (from the game's palette)
        private static Color LearnedKindColor(LearnedKind kind)
        {
            switch (kind)
            {
                case LearnedKind.Person: return Success;
                case LearnedKind.Word: return Danger;
                case LearnedKind.Place: return Primary;
                default: return CardMuted;
            }
        }
    }
}
