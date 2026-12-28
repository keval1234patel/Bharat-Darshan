using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Animals, nights and badges (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - an animal by the road shows an "ANIMAL SPOTTED" card with a fact (once per kind in a run), and the voice reads it
    //  - running through a night, crossing bridges, quiz answers and kilometres are counted for the badges
    //  - a new badge shows a "NEW BADGE!" banner with a chime
    //  - MY INDIA has a BADGES page: a gold star for each badge earned, "3/5" on the ones still to earn
    public partial class GameUI
    {
        // The page number of BADGES in MY INDIA (the fifth tab)
        private const int BadgesPage = 4;

        // Badges page: 3 tiles across
        private const int BadgeColumns = 3;
        private const float BadgeTileHeight = 195f;
        private const float BadgeTileGapY = 14f;
        private const float BadgeMedalSize = 74f;

        // An animal waits this long for a free spot on screen, then is forgotten (seconds of running)
        private const float AnimalCardWaitLimit = 8f;

        private readonly HashSet<AnimalKind> animalsShownThisRun = new HashSet<AnimalKind>(); // one card per kind per run
        private AnimalKind? animalWaiting;   // an animal seen while another card was showing
        private float animalWaitingSince;    // when it was seen (run time)
        private int kilometresCounted;       // whole km of this run already added to the "km" counter

        // Starts listening: animals, nights and new badges. Badges already reached (older saves) are earned quietly.
        private void SubscribeBadges()
        {
            Badges.CheckAll(true);
            IndiaProgress.Changed += Badges.CheckAll;
            Badges.Earned += OnBadgeEarned;
            TrackManager.AnimalPassed += OnAnimalPassed;
            DayNightCycle.NightReached += OnNightReached;
        }

        // Stops listening
        private void UnsubscribeBadges()
        {
            IndiaProgress.Changed -= Badges.CheckAll;
            Badges.Earned -= OnBadgeEarned;
            TrackManager.AnimalPassed -= OnAnimalPassed;
            DayNightCycle.NightReached -= OnNightReached;
        }

        // A new run: every animal is news again, and the km count starts from zero
        private void OnBadgeRunStarted()
        {
            animalsShownThisRun.Clear();
            animalWaiting = null;
            kilometresCounted = 0;
        }

        // Every frame: adds the kilometres run to the total, and shows a waiting animal when the screen is free
        private void UpdateBadgeCounters(GameManager game)
        {
            if (game.State != GameState.Running) return;

            JourneyManager journey = JourneyManager.Instance;
            if (journey != null)
            {
                int kilometres = Mathf.FloorToInt(journey.KmTravelled);
                if (kilometres > kilometresCounted)
                {
                    IndiaProgress.AddCount(Badges.KilometresCounter, kilometres - kilometresCounted); // towards LONG ROAD
                    kilometresCounted = kilometres;
                }
            }

            if (animalWaiting == null) return;
            if (game.RunTime - animalWaitingSince > AnimalCardWaitLimit)
            {
                animalWaiting = null; // far behind now
                return;
            }
            if (FamousScreenBusy()) return;
            ShowAnimalCard(animalWaiting.Value);
            animalWaiting = null;
        }

        // The runner passed an animal: remember it (MY INDIA) and show its card, once per kind in a run
        private void OnAnimalPassed(AnimalKind kind)
        {
            bool firstEver = !IndiaProgress.HasAnimal(Animals.Id(kind));
            IndiaProgress.AddAnimal(Animals.Id(kind));
            if (!animalsShownThisRun.Add(kind)) return; // seen this run already: no card again

            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Running) return;
            if (FamousScreenBusy())
            {
                animalWaiting = kind; // show it as soon as the screen is free
                animalWaitingSince = game.RunTime;
                return;
            }
            ShowAnimalCard(kind, firstEver);
        }

        // Shows the "ANIMAL SPOTTED" card and reads it out ("Look, a peacock! ...")
        private void ShowAnimalCard(AnimalKind kind, bool firstEver = false)
        {
            string name = Animals.Name(kind);
            GameAudio.Play(Sfx.FamousChime);
            ShowInfoCard(firstEver ? "ANIMAL SPOTTED  ·  NEW!" : "ANIMAL SPOTTED", name, Animals.Fact(kind),
                "Look, " + WithArticle(name.ToLowerInvariant()) + "! " + Animals.Fact(kind));
        }

        // "a peacock", "an elephant"
        private static string WithArticle(string word)
        {
            if (string.IsNullOrEmpty(word)) return word;
            return ("aeiou".IndexOf(word[0]) >= 0 ? "an " : "a ") + word;
        }

        // The sky turned to night during the run: counts for the NIGHT RUNNER badge
        private void OnNightReached()
        {
            IndiaProgress.AddCount(Badges.NightsCounter, 1);
        }

        // A badge was earned: a banner and a chime (the voice says it too if the banner shows straight away)
        private void OnBadgeEarned(BadgeInfo badge)
        {
            GameAudio.Play(Sfx.CityChime);
            ShowBanner("NEW BADGE!  " + badge.title, badge.description, ExplorerColor);
            if (toastTimer > 0f && !bannerWaiting) Speech.Speak("You earned a new badge: " + badge.title + "!");
        }

        // ------------------------------------------------------------------
        // MY INDIA: the BADGES page
        // ------------------------------------------------------------------

        // One tile per badge: a gold medal with a star when earned, a grey medal with "3/5" when not.
        // Tap a badge to see what counts towards it. "page" is the scrolling content of the BADGES page.
        private void BuildBadgePage(RectTransform page)
        {
            ClearChildren(page);
            IReadOnlyList<BadgeInfo> badges = Badges.All;
            int rowCount = (badges.Count + BadgeColumns - 1) / BadgeColumns;
            page.sizeDelta = new Vector2(0f, rowCount * (BadgeTileHeight + BadgeTileGapY));
            page.anchoredPosition = Vector2.zero; // opens at the top
            float tileWidth = (IndiaPageWidth - (BadgeColumns - 1) * TileGap) / BadgeColumns;
            for (int i = 0; i < badges.Count; i++)
            {
                BadgeInfo badge = badges[i];
                bool earned = Badges.HasBadge(badge.id);
                int column = i % BadgeColumns, row = i / BadgeColumns;

                Image tile = CreateImage("Badge " + badge.id, page, earned ? Color.white : WithAlpha(CardMuted, 0.15f), true);
                PlaceInCard(tile.rectTransform, column * (tileWidth + TileGap), -row * (BadgeTileHeight + BadgeTileGapY), tileWidth, BadgeTileHeight);
                BadgeInfo tappedBadge = badge; // a copy for the tap handler
                MakeTappable(tile, () => ShowBadgeDetails(tappedBadge)); // tap: progress and what counted

                // The medal, at the top in the middle
                Image medal = CreateImage("Medal", tile.rectTransform, earned ? Warning : WithAlpha(CardMuted, 0.35f), true);
                SetAnchors(medal.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-BadgeMedalSize * 0.5f, -12f - BadgeMedalSize), new Vector2(BadgeMedalSize * 0.5f, -12f));
                string mark = earned ? "★" : badge.ProgressClamped + "/" + Mathf.Max(1, badge.target());
                Text markText = CreateText("Mark", medal.rectTransform, mark, earned ? 46 : 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                    earned ? Color.white : CardMuted);
                SetAnchors(markText.rectTransform, Vector2.zero, Vector2.one, new Vector2(2f, 0f), new Vector2(-2f, 0f));
                markText.resizeTextForBestFit = true; // "12/20" must fit the medal
                markText.resizeTextMinSize = 14;
                markText.resizeTextMaxSize = earned ? 46 : 24;

                Text titleText = CreateText("Title", tile.rectTransform, badge.title, 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                    earned ? Dark : CardMuted);
                SetAnchors(titleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(8f, -132f), new Vector2(-8f, -92f));
                titleText.resizeTextForBestFit = true; // "POSTCARD COLLECTOR" is long
                titleText.resizeTextMinSize = 14;
                titleText.resizeTextMaxSize = 24;

                Text descriptionText = CreateText("Description", tile.rectTransform, badge.description, 20, FontStyle.Normal, TextAnchor.UpperCenter,
                    earned ? Dark : CardMuted);
                SetAnchors(descriptionText.rectTransform, Vector2.zero, Vector2.one, new Vector2(8f, 6f), new Vector2(-8f, -134f));
                descriptionText.resizeTextForBestFit = true;
                descriptionText.resizeTextMinSize = 13;
                descriptionText.resizeTextMaxSize = 20;

                if (!earned) NoShadow(markText);
                NoShadow(titleText);
                NoShadow(descriptionText);
            }
        }

        // ------------------------------------------------------------------
        // Editor previews
        // ------------------------------------------------------------------

        // Shows the animal card for one kind, fully visible (screenshot)
        public void PreviewAnimalCard(AnimalKind kind)
        {
            CloseCityList();
            ShowOnly(null);
            hudRoot.SetActive(true);
            cityCardTimer = 0f;
            if (cityCardGroup != null) cityCardGroup.gameObject.SetActive(false);
            if (stateCardGroup != null) stateCardGroup.gameObject.SetActive(false);
            if (forkPrompt != null) forkPrompt.SetActive(false);
            if (quizBox != null) quizBox.SetActive(false);
            ShowInfoCard("ANIMAL SPOTTED  ·  NEW!", Animals.Name(kind), Animals.Fact(kind));
            famousGroup.gameObject.SetActive(true);
            famousGroup.alpha = 1f;
            famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop);
            Canvas.ForceUpdateCanvases();
        }
    }
}
