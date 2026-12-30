using System.Collections.Generic;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The "MY INDIA" book (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // a green button on the start screen opens a card with five pages, filled by running:
    //  - MAP       : India with the game's highways; cities reached are green. Below: the states visited.
    //  - PASSPORT  : a stamp for every big city reached (grey "?" for the ones still to find)
    //  - POSTCARDS : every famous place passed, with its fact (a scrolling list; unfound ones are hidden)
    //  - TREASURES : every state's treasure (built in GameUI.Treasures.cs)
    //  - BADGES    : the travel badges, earned and still to earn (built in GameUI.Badges.cs)
    //  - LEARNED   : every fact card seen on the road, grouped by state (built in GameUI.Learned.cs)
    public partial class GameUI
    {
        // Size of the card and the space below it (UI pixels); it shrinks on short screens
        private const float IndiaCardWidth = 1000f;
        private const float IndiaCardHeight = 1500f;
        private const float IndiaCardBottom = 40f;

        // The page area inside the card (UI pixels, from the card's top-left corner)
        private const float IndiaPageLeft = 40f;
        private const float IndiaPageTop = -290f;
        private const float IndiaPageWidth = 920f;
        private const float IndiaPageHeight = 1050f;

        // Tabs: six across the page width (their labels shrink to fit)
        private const float IndiaTabHeight = 90f;
        private const int IndiaTabFontSize = 30;
        private const int IndiaTabMinFontSize = 18;
        private static readonly string[] IndiaTabNames = { "MAP", "PASSPORT", "POSTCARDS", "TREASURES", "BADGES", "LEARNED" };
        private const int TreasuresPage = 3; // the page number of TREASURES

        // Map page
        // The map is a little shorter than before, so the chips of all 34 states and union territories fit under it
        private const float IndiaMapHeight = 640f;
        private const int StateChipColumns = 5;
        private const float StateChipHeight = 44f;
        private const float StateChipGapY = 8f;

        // Passport page: 4 stamps across
        private const int StampColumns = 4;
        private const float StampHeight = 195f;
        private const float StampGapY = 18f;
        private const float StampMaxTilt = 6f; // stamps are put in slightly crooked, like real ones (degrees)

        // Postcards page
        private const float PostcardHeight = 170f;
        private const float PostcardGap = 14f;
        private const float PostcardStripeWidth = 12f;


        private RectTransform indiaPanel;                  // dim background + card
        private RectTransform indiaCard;                   // the card
        private Text indiaSummaryText;                     // "Cities 5 / 20  ·  States 3 / 16  ·  Postcards 4 / 36"
        private readonly RectTransform[] indiaPages = new RectTransform[IndiaTabNames.Length];
        private readonly Image[] indiaTabs = new Image[IndiaTabNames.Length];
        private IndiaMapGraphic indiaMap;                  // the map on the MAP page
        private RectTransform stateChipsArea;              // where the state chips go on the MAP page
        private RectTransform postcardContent;             // the scrolling list of postcards
        private RectTransform stampContent;                // the scrolling sheet of city stamps
        private RectTransform treasureContent;             // the scrolling grid of treasures (34: taller than the page)
        private RectTransform badgeContent;                // the scrolling grid of badges
        private int indiaPageShown;                        // which page is open

        // The green "MY INDIA" button under the shop button on the start screen
        private void BuildIndiaButton(RectTransform startPanelRect)
        {
            Button button = CreateButton("MyIndiaButton", startPanelRect, "MY INDIA", Success, 40);
            SetAnchors((RectTransform)button.transform, Vector2.one, Vector2.one, new Vector2(-470f, -290f), new Vector2(-40f, -180f));
            button.onClick.AddListener(OpenIndia);
            BuildIndiaPanel(startPanelRect);
        }

        // Builds the card with its title, summary, tabs, three pages and close button (hidden until opened)
        private void BuildIndiaPanel(RectTransform startPanelRect)
        {
            indiaPanel = CreateRect("MyIndia", startPanelRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Button background = CreateButton("Background", indiaPanel, "", new Color(0f, 0f, 0f, 0.5f), 10);
            SetAnchors((RectTransform)background.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().sprite = null; // square corners: covers the whole screen
            background.onClick.AddListener(CloseIndia);

            Image card = CreateImage("Card", indiaPanel, Surface, true);
            card.raycastTarget = true; // taps on the card must not close it
            indiaCard = card.rectTransform;
            indiaCard.anchorMin = indiaCard.anchorMax = new Vector2(0.5f, 0f);
            indiaCard.pivot = new Vector2(0.5f, 0f);
            indiaCard.sizeDelta = new Vector2(IndiaCardWidth, IndiaCardHeight);
            indiaCard.anchoredPosition = new Vector2(0f, IndiaCardBottom);

            Text title = IndiaText(indiaCard, "Title", "MY INDIA", 60, FontStyle.Bold, TextAnchor.MiddleLeft, Dark, 40f, -30f, 600f, 90f);
            indiaSummaryText = IndiaText(indiaCard, "Summary", "", 30, FontStyle.Bold, TextAnchor.MiddleLeft, CardMuted, 40f, -120f, 920f, 50f);
            indiaSummaryText.resizeTextForBestFit = true; // four counts in one line: shrink to fit
            indiaSummaryText.resizeTextMinSize = 18;
            indiaSummaryText.resizeTextMaxSize = 30;

            // Tabs, spread over the page width
            int tabCount = IndiaTabNames.Length;
            float tabWidth = (IndiaPageWidth - (tabCount - 1) * TileGap) / tabCount;
            for (int i = 0; i < tabCount; i++)
            {
                int page = i; // a copy for the click handler
                Button tab = CreateButton("Tab " + IndiaTabNames[i], indiaCard, IndiaTabNames[i], Primary, IndiaTabFontSize);
                PlaceInCard((RectTransform)tab.transform, IndiaPageLeft + i * (tabWidth + TileGap), -180f, tabWidth, IndiaTabHeight);
                tab.onClick.AddListener(() => ShowIndiaPage(page));
                Text tabLabel = tab.GetComponentInChildren<Text>();
                tabLabel.resizeTextForBestFit = true; // "TREASURES" in a fifth of the width
                tabLabel.resizeTextMinSize = IndiaTabMinFontSize;
                tabLabel.resizeTextMaxSize = IndiaTabFontSize;
                tabLabel.rectTransform.offsetMin = new Vector2(6f, 0f);
                tabLabel.rectTransform.offsetMax = new Vector2(-6f, 0f);
                ColorBlock colors = tab.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                tab.colors = colors;
                indiaTabs[i] = tab.GetComponent<Image>();
            }

            // The pages, all in the same place (only one is shown)
            for (int i = 0; i < indiaPages.Length; i++)
            {
                indiaPages[i] = CreateRect("Page " + IndiaTabNames[i], indiaCard, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(IndiaPageLeft, IndiaPageTop - IndiaPageHeight), new Vector2(IndiaPageLeft + IndiaPageWidth, IndiaPageTop));
            }
            BuildMapPage(indiaPages[0]);
            stampContent = BuildPageScroller(indiaPages[1]);   // 46 city stamps: more than one page, so it scrolls
            postcardContent = BuildPageScroller(indiaPages[2]);
            treasureContent = BuildPageScroller(indiaPages[TreasuresPage]); // 34 treasures: more than one page
            badgeContent = BuildPageScroller(indiaPages[BadgesPage]);
            learnedContent = BuildPageScroller(indiaPages[LearnedPage]); // every fact seen: a long list, so it scrolls

            Button close = CreateButton("Close", indiaCard, "CLOSE", Primary, 44);
            PlaceInCard((RectTransform)close.transform, (IndiaCardWidth - 520f) * 0.5f, -1370f, 520f, 100f);
            close.onClick.AddListener(CloseIndia);

            NoShadow(title);
            NoShadow(indiaSummaryText);
            BuildDetailsCard(indiaPanel); // the card that opens when a chip, stamp, postcard, treasure or badge is tapped
            indiaPanel.gameObject.SetActive(false);
        }

        // The MAP page: a white box with the map, and a place for the state chips under it
        private void BuildMapPage(RectTransform page)
        {
            Image mapBox = CreateImage("MapBox", page, Color.white, true);
            PlaceInCard(mapBox.rectTransform, 0f, 0f, IndiaPageWidth, IndiaMapHeight);

            GameObject mapObject = new GameObject("IndiaMap", typeof(RectTransform));
            mapObject.transform.SetParent(mapBox.rectTransform, false);
            mapObject.AddComponent<CanvasRenderer>();
            indiaMap = mapObject.AddComponent<IndiaMapGraphic>();
            indiaMap.LabelFont = font;
            indiaMap.raycastTarget = false;
            SetAnchors(indiaMap.rectTransform, Vector2.zero, Vector2.one, new Vector2(10f, 10f), new Vector2(-10f, -10f));

            Text heading = IndiaText(page, "StatesHeading", "STATES YOU HAVE VISITED", 28, FontStyle.Bold, TextAnchor.MiddleLeft, CardMuted,
                0f, -IndiaMapHeight - 12f, IndiaPageWidth, 40f);
            NoShadow(heading);
            stateChipsArea = CreateRect("StateChips", page, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, -IndiaPageHeight), new Vector2(IndiaPageWidth, -IndiaMapHeight - 60f));
        }

        // Makes a page scroll up and down (the STAMPS and POSTCARDS pages) and returns the part that moves
        private RectTransform BuildPageScroller(RectTransform page)
        {
            page.gameObject.AddComponent<RectMask2D>(); // hides what is scrolled out of the page
            Image catcher = page.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0f);   // invisible, but catches drags anywhere on the page

            RectTransform content = CreateRect("Content", page, new Vector2(0f, 1f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);

            ScrollRect scroller = page.gameObject.AddComponent<ScrollRect>();
            scroller.content = content;
            scroller.viewport = page;
            scroller.horizontal = false;
            scroller.vertical = true;
            scroller.movementType = ScrollRect.MovementType.Elastic;
            scroller.scrollSensitivity = 40f;
            return content;
        }

        // Opens the book (fresh numbers and pages every time)
        private void OpenIndia()
        {
            if (indiaPanel == null) return;
            CloseCityList();
            CloseShop();
            CloseMissions();
            indiaPanel.gameObject.SetActive(true);
            indiaPanel.SetAsLastSibling();
            FitIndiaCard();
            RefreshIndia();
            ShowIndiaPage(indiaPageShown);
        }

        // Closes the book
        private void CloseIndia()
        {
            CloseDetails();
            if (indiaPanel != null) indiaPanel.gameObject.SetActive(false);
        }

        // Shows one page and lights up its tab
        private void ShowIndiaPage(int page)
        {
            indiaPageShown = page;
            for (int i = 0; i < indiaPages.Length; i++)
            {
                indiaPages[i].gameObject.SetActive(i == page);
                indiaTabs[i].color = i == page ? Primary : CardMuted;
            }
        }

        // Shrinks the card when the screen is too short for it
        private void FitIndiaCard()
        {
            RectTransform root = (RectTransform)canvas.transform;
            float available = root.rect.height - IndiaCardBottom * 2f;
            float scale = Mathf.Min(1f, available / IndiaCardHeight);
            indiaCard.localScale = new Vector3(scale, scale, 1f);
        }

        // Fills in the summary, the map, the state chips, the stamps and the postcards
        private void RefreshIndia()
        {
            NetworkDatabase database = IndiaDatabase();
            int cityTotal = database != null && database.cities != null ? database.cities.Length : 0;
            int stateTotal = IndiaFacts.StateNames.Count;
            int postcardTotal = FamousPlaces.All.Count;
            int treasureTotal = Treasures.All.Count;
            indiaSummaryText.text = "Cities " + IndiaProgress.CityCount + "/" + cityTotal +
                                    "  ·  States " + IndiaProgress.StateCount + "/" + stateTotal +
                                    "  ·  Postcards " + IndiaProgress.PlaceCount + "/" + postcardTotal +
                                    "  ·  Treasures " + IndiaProgress.TreasureCount + "/" + treasureTotal +
                                    "  ·  Learned " + LearnedFacts.Album.Count;

            if (database != null) indiaMap.Show(database);
            BuildStateChips();
            BuildStamps(database);
            BuildPostcards();
            BuildTreasurePage(treasureContent);
            BuildBadgePage(badgeContent);
            BuildLearnedPage();
        }

        // The road network (from the journey, or read from the file in the editor)
        private static NetworkDatabase IndiaDatabase()
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null && journey.Database != null) return journey.Database;
            return NetworkDatabase.Load();
        }

        // One chip per state on the roads: green with a tick when visited, grey when not
        private void BuildStateChips()
        {
            ClearChildren(stateChipsArea);
            IReadOnlyList<string> states = IndiaFacts.StateNames;
            float chipWidth = (IndiaPageWidth - (StateChipColumns - 1) * TileGap * 0.6f) / StateChipColumns;
            for (int i = 0; i < states.Count; i++)
            {
                bool visited = IndiaProgress.HasState(states[i]);
                int column = i % StateChipColumns, row = i / StateChipColumns;
                Image chip = CreateImage("State " + states[i], stateChipsArea, visited ? Success : WithAlpha(CardMuted, 0.25f), true);
                PlaceInCard(chip.rectTransform, column * (chipWidth + TileGap * 0.6f), -row * (StateChipHeight + StateChipGapY), chipWidth, StateChipHeight);
                string tappedState = states[i]; // a copy for the tap handler
                MakeTappable(chip, () => ShowStateDetails(tappedState)); // tap: the state's facts
                Text label = CreateText("Label", chip.rectTransform, ChipName(states[i]), 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                    visited ? Color.white : CardMuted);
                SetAnchors(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(6f, 0f), new Vector2(-6f, 0f));
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 12; // two-word names ("Arunachal Pradesh") shrink onto two small lines
                label.resizeTextMaxSize = 24;
                if (!visited) NoShadow(label);
            }
        }

        // The name written on a state chip: the full name, except for the one too long for a small chip
        private static string ChipName(string state)
        {
            const string longestName = "Dadra and Nagar Haveli and Daman and Diu";
            return state == longestName ? "Daman, Diu & DNH" : state;
        }

        // One stamp per big city: a coloured, slightly crooked stamp when reached; a grey "?" when not
        private void BuildStamps(NetworkDatabase database)
        {
            RectTransform page = stampContent;
            ClearChildren(page);
            if (database == null || database.cities == null) return;
            // The colour key on top, then the stamps; the sheet is as tall as both, and opens at the top
            BuildZoneKey(page);
            int stampRows = (database.cities.Length + StampColumns - 1) / StampColumns;
            page.sizeDelta = new Vector2(0f, ZoneKeyHeight + stampRows * (StampHeight + StampGapY) + StampMaxTilt * 4f);
            page.anchoredPosition = Vector2.zero;

            float stampWidth = (IndiaPageWidth - (StampColumns - 1) * TileGap * 0.8f) / StampColumns;
            for (int i = 0; i < database.cities.Length; i++)
            {
                CityData city = database.cities[i];
                bool visited = IndiaProgress.HasCity(city.id);
                int column = i % StampColumns, row = i / StampColumns;
                // A reached city's stamp has the colour of its part of India (see the key); the others are grey
                Color color = visited ? ZoneColor(IndiaZones.Of(city.state)) : WithAlpha(CardMuted, 0.18f);

                Image stamp = CreateImage("Stamp " + city.name, page, color, true);
                PlaceInCard(stamp.rectTransform, column * (stampWidth + TileGap * 0.8f), -ZoneKeyHeight - row * (StampHeight + StampGapY), stampWidth, StampHeight);
                CityData tappedCity = city; // a copy for the tap handler
                MakeTappable(stamp, () => ShowCityDetails(tappedCity)); // tap: the city's facts

                if (visited)
                {
                    // A white inner border and a little tilt make it look like a real rubber stamp
                    Outline border = stamp.gameObject.AddComponent<Outline>();
                    border.effectColor = new Color(1f, 1f, 1f, 0.85f);
                    border.effectDistance = new Vector2(4f, -4f);
                    float tilt = Mathf.Lerp(-StampMaxTilt, StampMaxTilt, Mathf.Repeat(i * 0.618f, 1f)); // fixed, varied tilts
                    stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, tilt);
                }

                Text mark = CreateText("Mark", stamp.rectTransform, visited ? "★" : "?", visited ? 40 : 64, FontStyle.Bold, TextAnchor.MiddleCenter,
                    visited ? Warning : CardMuted);
                SetAnchors(mark.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -70f), new Vector2(0f, -8f));

                Text name = CreateText("City", stamp.rectTransform, city.name.ToUpperInvariant(), 28, FontStyle.Bold, TextAnchor.MiddleCenter,
                    visited ? Color.white : CardMuted);
                SetAnchors(name.rectTransform, new Vector2(0f, 0f), Vector2.one, new Vector2(8f, 56f), new Vector2(-8f, -72f));
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 16;
                name.resizeTextMaxSize = 28;

                Text state = CreateText("State", stamp.rectTransform, city.state, 20, FontStyle.Normal, TextAnchor.MiddleCenter,
                    visited ? Color.white : CardMuted);
                SetAnchors(state.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(8f, 14f), new Vector2(-8f, 54f));
                state.resizeTextForBestFit = true;
                state.resizeTextMinSize = 14;
                state.resizeTextMaxSize = 20;

                if (!visited)
                {
                    NoShadow(mark);
                    NoShadow(name);
                    NoShadow(state);
                }
            }
        }

        // One postcard per famous place: found ones show their fact; the others are a mystery to find
        private void BuildPostcards()
        {
            ClearChildren(postcardContent);
            IReadOnlyList<FamousPlace> places = FamousPlaces.All;

            // Found postcards first, so the album opens on what the player has collected
            List<FamousPlace> ordered = new List<FamousPlace>();
            foreach (FamousPlace place in places) if (IndiaProgress.HasPlace(place.title)) ordered.Add(place);
            foreach (FamousPlace place in places) if (!IndiaProgress.HasPlace(place.title)) ordered.Add(place);

            for (int i = 0; i < ordered.Count; i++)
            {
                FamousPlace place = ordered[i];
                bool found = IndiaProgress.HasPlace(place.title);
                float top = -i * (PostcardHeight + PostcardGap);

                Image card = CreateImage("Postcard " + place.title, postcardContent, found ? Color.white : WithAlpha(CardMuted, 0.15f), true);
                PlaceInCard(card.rectTransform, 0f, top, IndiaPageWidth, PostcardHeight);
                FamousPlace tappedPlace = place; // a copy for the tap handler
                MakeTappable(card, () => ShowPlaceDetails(tappedPlace)); // tap: the whole fact, bigger

                Image stripe = CreateImage("Stripe", card.rectTransform, found ? Primary : WithAlpha(CardMuted, 0.4f), false);
                SetAnchors(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 12f), new Vector2(PostcardStripeWidth, -12f));

                string kind = string.IsNullOrEmpty(place.kind) ? "" : place.kind.ToUpperInvariant();
                Text kindText = CreateText("Kind", card.rectTransform, kind, 22, FontStyle.Bold, TextAnchor.MiddleLeft, found ? Primary : CardMuted);
                SetAnchors(kindText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -44f), new Vector2(-20f, -10f));

                Text titleText = CreateText("Title", card.rectTransform, found ? place.title : "? ? ?", 34, FontStyle.Bold, TextAnchor.MiddleLeft,
                    found ? Dark : CardMuted);
                SetAnchors(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(34f, -90f), new Vector2(-20f, -42f));

                Text factText = CreateText("Fact", card.rectTransform, found ? place.fact : "Keep running to find this place on India's roads!",
                    24, FontStyle.Normal, TextAnchor.UpperLeft, found ? Dark : CardMuted);
                SetAnchors(factText.rectTransform, Vector2.zero, Vector2.one, new Vector2(34f, 10f), new Vector2(-20f, -92f));
                factText.resizeTextForBestFit = true;
                factText.resizeTextMinSize = 16;
                factText.resizeTextMaxSize = 24;

                NoShadow(kindText);
                NoShadow(titleText);
                NoShadow(factText);
            }
            postcardContent.sizeDelta = new Vector2(0f, ordered.Count * (PostcardHeight + PostcardGap));
            postcardContent.anchoredPosition = Vector2.zero; // back to the top
        }

        // A text placed by its top-left corner inside a parent (positions measured down from the parent's top)
        private Text IndiaText(RectTransform parent, string objectName, string content, int size, FontStyle style, TextAnchor alignment,
            Color color, float left, float top, float width, float height)
        {
            Text text = CreateText(objectName, parent, content, size, style, alignment, color);
            PlaceInCard(text.rectTransform, left, top, width, height);
            return text;
        }

        // Removes everything inside a container (before building it again)
        private static void ClearChildren(Transform container)
        {
            for (int i = container.childCount - 1; i >= 0; i--)
            {
                GameObject child = container.GetChild(i).gameObject;
                // Outside play mode (editor screenshots) objects must be destroyed immediately
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        // Editor screenshot: the book open on a page, with some sample discoveries shown
        public void PreviewIndia(int page)
        {
            startPanel.SetActive(true);                       // the book is opened from the start screen
            if (forkPrompt != null) forkPrompt.SetActive(false); // hide run-only boxes left by earlier previews
            if (quizBox != null) quizBox.SetActive(false);
            CloseMissions();
            OpenIndia();
            ShowIndiaPage(page);
        }
    }
}
