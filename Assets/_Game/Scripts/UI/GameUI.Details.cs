using System.Collections.Generic;
using System.Text;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Details (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    // in the "My India" book every state chip, city stamp, postcard, treasure and badge can be tapped. A card then
    // opens on top with more about it: a state's capital, food and famous thing; a city's facts; or, for a badge,
    // what has been done so far (e.g. RIVER CROSSER lists each river crossed, with its state and the town before it).
    // The card closes with its CLOSE button, a tap outside it, or the phone's Back button.
    //
    // This file also holds the zone colours of the PASSPORT page: each city stamp is coloured by the part of India
    // the city is in (North, Central, East, West, South, North-East), with a colour key at the top of the page.
    public partial class GameUI
    {
        // ---------- Look ----------

        // Size of the details card (UI pixels)
        private const float DetailsCardWidth = 900f;
        private const float DetailsCardHeight = 1100f;
        // Space inside the card around its texts (UI pixels)
        private const float DetailsPadding = 44f;
        // Heights of the title line and the coloured line under it (UI pixels)
        private const float DetailsTitleHeight = 90f;
        private const float DetailsSubtitleHeight = 50f;
        // The CLOSE button (UI pixels)
        private const float DetailsCloseWidth = 420f;
        private const float DetailsCloseHeight = 96f;
        // Font sizes: title, subtitle, and the body (which shrinks to fit long lists)
        private const int DetailsTitleSize = 50;
        private const int DetailsSubtitleSize = 28;
        private const int DetailsBodySize = 32;
        private const int DetailsBodyMinSize = 18;
        // At most this many names are listed (e.g. postcards); the rest are counted ("and 12 more")
        private const int DetailsMaxListed = 24;

        // Zone colours of the passport stamps (Google palette, plus purple and teal for the six zones)
        private static readonly Color ZoneNorthColor = Hex(0x1A73E8);     // blue
        private static readonly Color ZoneCentralColor = Hex(0x9334E6);   // purple
        private static readonly Color ZoneEastColor = Hex(0xEA4335);      // red
        private static readonly Color ZoneWestColor = Hex(0xF29900);      // deep yellow (white text stays readable)
        private static readonly Color ZoneSouthColor = Hex(0x34A853);     // green
        private static readonly Color ZoneNorthEastColor = Hex(0x129EAF); // teal

        // The colour key above the stamps (UI pixels)
        private const float ZoneKeyHeight = 120f;
        private const float ZoneKeyDot = 26f;

        // ---------- State ----------

        private RectTransform detailsPanel;  // dim background + card (hidden until something is tapped)
        private Text detailsTitle;           // e.g. "HIMACHAL PRADESH"
        private Text detailsSubtitle;        // e.g. "VISITED  ·  NORTH INDIA"
        private Text detailsBody;            // the facts or the list

        // True while the details card is showing
        private bool DetailsOpen => detailsPanel != null && detailsPanel.gameObject.activeSelf;

        // ------------------------------------------------------------------
        // The card
        // ------------------------------------------------------------------

        // Builds the details card (hidden) on top of the "My India" book
        private void BuildDetailsCard(RectTransform parent)
        {
            detailsPanel = CreateRect("Details", parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // A tap anywhere outside the card closes it
            Button background = CreateButton("Background", detailsPanel, "", new Color(0f, 0f, 0f, 0.55f), 10);
            SetAnchors((RectTransform)background.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            background.GetComponent<Image>().sprite = null; // square corners: covers the whole screen
            background.onClick.AddListener(CloseDetails);

            Image card = CreateImage("Card", detailsPanel, Color.white, true);
            card.raycastTarget = true; // taps on the card itself must not close it
            RectTransform cardRect = card.rectTransform;
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(DetailsCardWidth, DetailsCardHeight);
            Outline edge = card.gameObject.AddComponent<Outline>();
            edge.effectColor = WithAlpha(Primary, 0.6f);
            edge.effectDistance = new Vector2(4f, -4f);

            float textWidth = DetailsCardWidth - DetailsPadding * 2f;
            detailsTitle = CreateText("Title", cardRect, "", DetailsTitleSize, FontStyle.Bold, TextAnchor.MiddleLeft, Dark);
            PlaceInCard(detailsTitle.rectTransform, DetailsPadding, -DetailsPadding * 0.6f, textWidth, DetailsTitleHeight);
            detailsTitle.resizeTextForBestFit = true; // long names shrink to one line
            detailsTitle.resizeTextMinSize = 26;
            detailsTitle.resizeTextMaxSize = DetailsTitleSize;

            detailsSubtitle = CreateText("Subtitle", cardRect, "", DetailsSubtitleSize, FontStyle.Bold, TextAnchor.MiddleLeft, Primary);
            PlaceInCard(detailsSubtitle.rectTransform, DetailsPadding, -DetailsPadding * 0.6f - DetailsTitleHeight, textWidth, DetailsSubtitleHeight);
            detailsSubtitle.resizeTextForBestFit = true;
            detailsSubtitle.resizeTextMinSize = 18;
            detailsSubtitle.resizeTextMaxSize = DetailsSubtitleSize;

            float bodyTop = DetailsPadding * 0.6f + DetailsTitleHeight + DetailsSubtitleHeight + 20f;
            float bodyBottom = DetailsCloseHeight + DetailsPadding + 24f;
            detailsBody = CreateText("Body", cardRect, "", DetailsBodySize, FontStyle.Normal, TextAnchor.UpperLeft, Dark);
            SetAnchors(detailsBody.rectTransform, Vector2.zero, Vector2.one, new Vector2(DetailsPadding, bodyBottom), new Vector2(-DetailsPadding, -bodyTop));
            detailsBody.supportRichText = true;
            detailsBody.resizeTextForBestFit = true; // a long list (many rivers or postcards) shrinks to fit
            detailsBody.resizeTextMinSize = DetailsBodyMinSize;
            detailsBody.resizeTextMaxSize = DetailsBodySize;
            detailsBody.lineSpacing = 1.1f;

            Button close = CreateButton("Close", cardRect, "CLOSE", Primary, 40);
            SetAnchors((RectTransform)close.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-DetailsCloseWidth * 0.5f, DetailsPadding), new Vector2(DetailsCloseWidth * 0.5f, DetailsPadding + DetailsCloseHeight));
            close.onClick.AddListener(CloseDetails);

            NoShadow(detailsTitle);
            NoShadow(detailsSubtitle);
            NoShadow(detailsBody);
            detailsPanel.gameObject.SetActive(false);
        }

        // Opens the card with a title, a coloured line under it, and the body text (may use <b>bold</b>)
        private void ShowDetails(string title, string subtitle, Color subtitleColor, string body)
        {
            if (detailsPanel == null) return; // not built (no "My India" book)
            detailsTitle.text = title;
            detailsSubtitle.text = subtitle;
            detailsSubtitle.color = subtitleColor;
            detailsBody.text = body;
            detailsPanel.gameObject.SetActive(true);
            detailsPanel.SetAsLastSibling(); // on top of the book's pages
        }

        // Closes the card
        private void CloseDetails()
        {
            if (detailsPanel != null) detailsPanel.gameObject.SetActive(false);
        }

        // Makes a tile (an image) open something when tapped, with the usual click sound and a slight press shade
        private static void MakeTappable(Image tile, UnityAction onTap)
        {
            tile.raycastTarget = true;
            Button button = tile.gameObject.GetComponent<Button>();
            if (button == null)
            {
                button = tile.gameObject.AddComponent<Button>();
                ColorBlock colors = button.colors;
                colors.pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
                colors.fadeDuration = 0.08f;
                button.colors = colors;
                button.onClick.AddListener(() => Audio.GameAudio.Play(Audio.Sfx.Click));
            }
            button.onClick.AddListener(onTap);
        }

        // ------------------------------------------------------------------
        // What each thing says
        // ------------------------------------------------------------------

        // A state chip: its facts, its famous thing, its cities on the roads, and whether it was visited
        private void ShowStateDetails(string stateName)
        {
            StateFacts facts = IndiaFacts.State(stateName);
            bool visited = IndiaProgress.HasState(stateName);
            string zone = IndiaZones.Name(IndiaZones.Of(stateName)) + " India";
            StringBuilder body = new StringBuilder();
            if (facts != null)
            {
                body.Append("<b>Capital:</b>  ").Append(facts.capital).Append('\n');
                body.Append("<b>Language:</b>  ").Append(facts.language).Append('\n');
                body.Append("<b>Hello:</b>  ").Append(facts.greeting).Append('\n');
                body.Append("<b>Food:</b>  ").Append(facts.food).Append('\n');
                body.Append("<b>Dance:</b>  ").Append(facts.dance).Append('\n');
                body.Append("<b>Festival:</b>  ").Append(facts.festival).Append('\n');
            }
            string famous = StateShowcase.TitleFor(stateName);
            if (!string.IsNullOrEmpty(famous)) body.Append("<b>Famous for:</b>  ").Append(famous).Append('\n');

            List<string> cities = CitiesOfState(stateName);
            if (cities.Count > 0) body.Append("<b>Cities on your roads:</b>  ").Append(string.Join(", ", cities)).Append('\n');
            if (facts != null && !string.IsNullOrEmpty(facts.fact)) body.Append('\n').Append(facts.fact).Append('\n');
            body.Append('\n').Append(visited
                ? "You have been here. Well done, explorer!"
                : "Not visited yet. Run along a road into " + stateName + " to colour it in!");
            ShowDetails(stateName.ToUpperInvariant(), (visited ? "VISITED  ·  " : "NOT VISITED YET  ·  ") + zone.ToUpperInvariant(),
                visited ? Success : CardMuted, body.ToString());
        }

        // A city stamp: its state and zone, its fact and what it is famous for
        private void ShowCityDetails(CityData city)
        {
            if (city == null) return;
            bool reached = IndiaProgress.HasCity(city.id);
            IndiaZone zone = IndiaZones.Of(city.state);
            StringBuilder body = new StringBuilder();
            body.Append("<b>State:</b>  ").Append(city.state).Append('\n');
            body.Append("<b>Part of India:</b>  ").Append(IndiaZones.Name(zone)).Append('\n');
            string famous = IndiaFacts.CityFamous(city.id);
            if (!string.IsNullOrEmpty(famous)) body.Append("<b>Famous for:</b>  ").Append(famous).Append('\n');
            string fact = IndiaFacts.CityFact(city.id);
            if (!string.IsNullOrEmpty(fact)) body.Append('\n').Append(fact).Append('\n');
            foreach (CityHighlight highlight in IndiaFacts.CityHighlights(city.id))
            {
                if (highlight == null || string.IsNullOrEmpty(highlight.name)) continue;
                body.Append("\n<b>").Append(highlight.name).Append(":</b>  ").Append(highlight.fact);
            }
            body.Append("\n\n").Append(reached
                ? "Stamp collected: you have reached " + city.name + "!"
                : "Reach " + city.name + " on a run to get this stamp.");
            ShowDetails(city.name.ToUpperInvariant(), (reached ? "STAMP COLLECTED  ·  " : "NOT REACHED YET  ·  ") + city.state.ToUpperInvariant(),
                reached ? ZoneColor(zone) : CardMuted, body.ToString());
        }

        // A postcard: the place and its fact (or a hint while it is still a mystery)
        private void ShowPlaceDetails(FamousPlace place)
        {
            if (place == null) return;
            bool found = IndiaProgress.HasPlace(place.title);
            string kind = string.IsNullOrEmpty(place.kind) ? "FAMOUS PLACE" : place.kind.ToUpperInvariant();
            if (found)
            {
                ShowDetails(place.title.ToUpperInvariant(), "POSTCARD  ·  " + kind, Primary, place.fact);
            }
            else
            {
                ShowDetails("? ? ?", "MYSTERY POSTCARD  ·  " + kind, CardMuted,
                    "This postcard is still a mystery. It is a " + kind.ToLowerInvariant() + " somewhere on India's roads.\n\n" +
                    "Keep running: when you pass it, its brown sign appears and the postcard is yours!");
            }
        }

        // A treasure: its name, state and fact (or where it hides)
        private void ShowTreasureDetails(TreasureInfo treasure)
        {
            if (treasure == null) return;
            bool found = IndiaProgress.HasTreasure(treasure.id);
            if (found)
            {
                ShowDetails(treasure.name.ToUpperInvariant(), "TREASURE OF " + treasure.state.ToUpperInvariant(), Success, treasure.fact);
            }
            else
            {
                ShowDetails("? ? ?", "TREASURE OF " + treasure.state.ToUpperInvariant(), CardMuted,
                    "This treasure hides on the roads of <b>" + treasure.state + "</b>.\n\n" +
                    "Run there and catch the glowing treasure on the road to add it to your collection!");
            }
        }

        // A badge: what it asks for, how far the player is, and the things that count towards it
        private void ShowBadgeDetails(BadgeInfo badge)
        {
            if (badge == null) return;
            bool earned = Badges.HasBadge(badge.id);
            int target = Mathf.Max(1, badge.target());
            string progress = earned ? "EARNED  ★" : "PROGRESS  " + badge.ProgressClamped + " / " + target;
            StringBuilder body = new StringBuilder();
            body.Append("<b>How to earn it:</b>  ").Append(badge.description).Append("\n\n");
            body.Append(BadgeDetailsText(badge.id));
            ShowDetails(badge.title, progress, earned ? Success : CardMuted, body.ToString());
        }

        // The list under a badge: what has counted so far
        private string BadgeDetailsText(string badgeId)
        {
            switch (badgeId)
            {
                case "explorer":
                case "traveller":
                case "grand_tour":
                    return ListOrNone("States visited", VisitedStates(), "No states yet. Start a run!");
                case "city_hopper":
                case "passport_pro":
                    return ListOrNone("Cities reached", ReachedCities(), "No cities yet. Run to the next city!");
                case "river_crosser":
                    return RiversText();
                case "animal_spotter":
                case "wildlife_friend":
                    return AnimalsText();
                case "treasure_hunter":
                case "treasure_master":
                    return ListOrNone("Treasures caught", CaughtTreasures(), "No treasures yet. Catch the glowing ones on the road!");
                case "postcards":
                    return ListOrNone("Postcards collected", CollectedPlaces(), "No postcards yet. Watch for the brown signs!");
                case "quiz_star":
                    return "<b>Right answers so far:</b>  " + IndiaProgress.Count(Badges.QuizCounter) +
                           "\n\nA quiz comes before each road split. Pick the city with the right answer!";
                case "night_runner":
                    return "<b>Nights run through:</b>  " + IndiaProgress.Count(Badges.NightsCounter) +
                           "\n\nKeep running after sunset until the sun comes up again.";
                case "long_road":
                    return "<b>Kilometres travelled in all:</b>  " + IndiaProgress.Count(Badges.KilometresCounter).ToString("N0") + " km";
                default:
                    return "";
            }
        }

        // "Rivers crossed:" with each river, its state and the town before the bridge
        private static string RiversText()
        {
            List<IndiaProgress.RiverCrossing> rivers = IndiaProgress.RiverCrossings();
            int bridges = IndiaProgress.Count(Badges.BridgesCounter);
            StringBuilder text = new StringBuilder();
            text.Append("<b>Bridges crossed:</b>  ").Append(bridges).Append('\n');
            if (rivers.Count == 0)
            {
                text.Append(bridges > 0
                    ? "\nThe names of the rivers you cross from now on will be listed here."
                    : "\nNo rivers yet. Big rivers have a bridge with their name on a sign.");
                return text.ToString();
            }
            text.Append("\n<b>Rivers crossed:</b>\n");
            int listed = 0;
            foreach (IndiaProgress.RiverCrossing river in rivers)
            {
                if (listed++ >= DetailsMaxListed) break;
                text.Append("•  <b>").Append(river.River).Append("</b>");
                bool hasState = !string.IsNullOrEmpty(river.State);
                bool hasTown = !string.IsNullOrEmpty(river.Town);
                if (hasState || hasTown)
                {
                    text.Append("  -  ");
                    if (hasState) text.Append(river.State);
                    if (hasState && hasTown) text.Append(", ");
                    if (hasTown) text.Append("near ").Append(river.Town);
                }
                text.Append('\n');
            }
            if (rivers.Count > DetailsMaxListed) text.Append("and ").Append(rivers.Count - DetailsMaxListed).Append(" more");
            return text.ToString();
        }

        // Animals spotted and still to spot
        private static string AnimalsText()
        {
            List<string> seen = new List<string>();
            List<string> notYet = new List<string>();
            foreach (AnimalKind kind in Animals.All)
            {
                if (IndiaProgress.HasAnimal(Animals.Id(kind))) seen.Add(Animals.Name(kind));
                else notYet.Add(Animals.Name(kind));
            }
            string text = ListOrNone("Animals spotted", seen, "None yet. Look out for animals beside the road!");
            if (notYet.Count > 0) text += "\n\n<b>Still to spot:</b>  " + string.Join(", ", notYet);
            return text;
        }

        // "Title: a, b, c" (at most DetailsMaxListed names), or the "none yet" line
        private static string ListOrNone(string title, List<string> names, string noneText)
        {
            if (names.Count == 0) return noneText;
            List<string> shown = names.Count > DetailsMaxListed ? names.GetRange(0, DetailsMaxListed) : names;
            string list = string.Join(", ", shown);
            if (names.Count > DetailsMaxListed) list += " and " + (names.Count - DetailsMaxListed) + " more";
            return "<b>" + title + " (" + names.Count + "):</b>  " + list;
        }

        // The visited states, with their proper names
        private static List<string> VisitedStates()
        {
            List<string> result = new List<string>();
            foreach (string state in IndiaFacts.StateNames) if (IndiaProgress.HasState(state)) result.Add(state);
            return result;
        }

        // The cities reached, A to Z
        private static List<string> ReachedCities()
        {
            List<string> result = new List<string>();
            NetworkDatabase database = IndiaDatabase();
            if (database?.cities == null) return result;
            foreach (CityData city in database.cities) if (IndiaProgress.HasCity(city.id)) result.Add(city.name);
            result.Sort(string.CompareOrdinal);
            return result;
        }

        // The cities of one state that are on the game's roads
        private static List<string> CitiesOfState(string stateName)
        {
            List<string> result = new List<string>();
            NetworkDatabase database = IndiaDatabase();
            if (database?.cities == null) return result;
            foreach (CityData city in database.cities)
            {
                if (string.Equals(city.state, stateName, System.StringComparison.OrdinalIgnoreCase)) result.Add(city.name);
            }
            return result;
        }

        // The treasures caught, with their states
        private static List<string> CaughtTreasures()
        {
            List<string> result = new List<string>();
            foreach (TreasureInfo treasure in Treasures.All)
            {
                if (IndiaProgress.HasTreasure(treasure.id)) result.Add(treasure.name + " (" + treasure.state + ")");
            }
            return result;
        }

        // The postcards collected
        private static List<string> CollectedPlaces()
        {
            List<string> result = new List<string>();
            foreach (FamousPlace place in FamousPlaces.All) if (IndiaProgress.HasPlace(place.title)) result.Add(place.title);
            return result;
        }

        // ------------------------------------------------------------------
        // Passport zone colours
        // ------------------------------------------------------------------

        // The stamp colour of a zone
        private static Color ZoneColor(IndiaZone zone)
        {
            switch (zone)
            {
                case IndiaZone.Central: return ZoneCentralColor;
                case IndiaZone.East: return ZoneEastColor;
                case IndiaZone.West: return ZoneWestColor;
                case IndiaZone.South: return ZoneSouthColor;
                case IndiaZone.NorthEast: return ZoneNorthEastColor;
                default: return ZoneNorthColor;
            }
        }

        // The colour key at the top of the PASSPORT page: "Stamp colours show the part of India:" and six coloured dots
        private void BuildZoneKey(RectTransform page)
        {
            Text heading = CreateText("KeyTitle", page, "Stamp colour = the part of India the city is in.  Grey ? = not reached yet.",
                24, FontStyle.Bold, TextAnchor.MiddleLeft, CardMuted);
            PlaceInCard(heading.rectTransform, 0f, 0f, IndiaPageWidth, 44f);
            heading.resizeTextForBestFit = true;
            heading.resizeTextMinSize = 16;
            heading.resizeTextMaxSize = 24;
            NoShadow(heading);

            int zoneCount = IndiaZones.All.Length;
            int perRow = (zoneCount + 1) / 2;           // two rows of three
            float itemWidth = IndiaPageWidth / perRow;
            for (int i = 0; i < zoneCount; i++)
            {
                IndiaZone zone = IndiaZones.All[i];
                float left = (i % perRow) * itemWidth;
                float top = -48f - (i / perRow) * 36f;
                Image dot = CreateImage("Dot " + zone, page, ZoneColor(zone), true);
                PlaceInCard(dot.rectTransform, left, top - 4f, ZoneKeyDot, ZoneKeyDot);
                Text name = CreateText("Zone " + zone, page, IndiaZones.Name(zone), 24, FontStyle.Bold, TextAnchor.MiddleLeft, Dark);
                PlaceInCard(name.rectTransform, left + ZoneKeyDot + 10f, top, itemWidth - ZoneKeyDot - 14f, 34f);
                NoShadow(name);
            }
        }
    }
}
