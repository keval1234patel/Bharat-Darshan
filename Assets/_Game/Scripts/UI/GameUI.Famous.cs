using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Famous place notifications (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - when the runner passes a truly famous place (only those in famous_places.json, e.g. the Taj Mahal),
    //    a card slides down at the top: "WORLD HERITAGE SITE · 3 km →", the name, and one short fact
    //  - kept rare on purpose: at least a minute between two cards (two minutes before a river),
    //    each place only once per run, and never while something more important is on screen
    //    (the road choice, the big city card, a banner or a lane warning) - then it waits a few seconds or is dropped
    public partial class GameUI
    {
        // ---------- Timing ----------

        // How long the card stays (long enough to read the fact calmly; swipe up closes it sooner),
        // and how long it slides in and out (seconds)
        private const float FamousCardDuration = 11f;
        private const float FamousCardSlideTime = 0.35f;

        // Running time (seconds) needed since the last card before a new one may show: a monument, a river
        private const float FamousPlaceGap = 60f;
        private const float FamousRiverGap = 120f;

        // A card that cannot show yet (something else is on screen) waits at most this long (running seconds)
        private const float FamousWaitLimit = 15f;

        // After a road split, places this close to the city (km) were already seen on the road before: skip them
        private const float FamousSkipAfterJunctionKm = 3f;

        // ---------- Look ----------

        // Where the card sits (measured down from the top of the screen), its size, and how far it slides (UI pixels)
        private const float FamousCardTop = 300f;
        private const float FamousCardHeight = 250f;
        private const float FamousCardHalfWidth = 490f;
        private const float FamousCardSlideDistance = 90f;

        // Width of the yellow stripe down the left edge of the card (UI pixels)
        private const float FamousStripeWidth = 14f;

        private CanvasGroup famousGroup;    // used to fade the card
        private RectTransform famousRect;   // moved to slide the card down
        private Text famousKindText;        // "WORLD HERITAGE SITE  ·  3 km →"
        private Text famousTitleText;       // "TAJ MAHAL"
        private Text famousFactText;        // the fact
        private float famousTimer;          // seconds the card has left on screen (0 = hidden)

        // ---------- State ----------

        private JourneyLeg famousLeg;                 // the leg whose landmarks are being watched
        private int famousNextIndex;                  // the next landmark of that leg to check
        private float famousLastShownRunTime = float.NegativeInfinity; // run time when the last card appeared
        private readonly HashSet<string> famousShown = new HashSet<string>(); // places already shown in this run

        // A place that was passed while the screen was busy, waiting to be shown (null = none)
        private FamousPlace famousWaiting;
        private LandmarkData famousWaitingLandmark;
        private float famousWaitingSince;

        // Every frame during a run: checks for famous places passed, then shows or animates the card
        private void UpdateFamousPlaces(GameManager game)
        {
            JourneyManager journey = JourneyManager.Instance;
            if (journey != null && journey.HasNetwork && game.State == GameState.Running)
            {
                CheckFamousPlacesPassed(journey, game);
                TryShowWaitingFamousPlace(game);
            }
            AnimateFamousCard(game);
        }

        // Looks at the landmarks of the current road that the runner has just passed
        private void CheckFamousPlacesPassed(JourneyManager journey, GameManager game)
        {
            JourneyLeg leg = journey.CurrentLeg;
            if (leg == null || leg.landmarks == null) return;

            // A new road: start watching its landmarks, skipping any already behind the runner
            if (leg != famousLeg)
            {
                famousLeg = leg;
                famousNextIndex = 0;
                while (famousNextIndex < leg.landmarks.Length && leg.landmarks[famousNextIndex].km < journey.LegKm) famousNextIndex++;
            }

            bool afterJunction = journey.Legs.Count > 0 && leg != journey.Legs[0];
            while (famousNextIndex < leg.landmarks.Length && leg.landmarks[famousNextIndex].km <= journey.LegKm)
            {
                LandmarkData landmark = leg.landmarks[famousNextIndex];
                famousNextIndex++;
                if (afterJunction && landmark.km < FamousSkipAfterJunctionKm) continue; // the city's own place, seen before

                FamousPlace place = FamousPlaces.Find(landmark.name);
                if (place == null || famousShown.Contains(place.title)) continue; // not famous enough, or already shown

                // Keep them rare: a river needs a longer quiet time than a monument
                float gap = place.river ? FamousRiverGap : FamousPlaceGap;
                if (game.RunTime - famousLastShownRunTime < gap) continue;

                famousWaiting = place;
                famousWaitingLandmark = landmark;
                famousWaitingSince = game.RunTime;
            }
        }

        // Shows the waiting place as soon as nothing more important is on screen (or forgets it after a while)
        private void TryShowWaitingFamousPlace(GameManager game)
        {
            if (famousWaiting == null) return;
            if (game.RunTime - famousWaitingSince > FamousWaitLimit)
            {
                famousWaiting = null; // waited too long: the place is far behind now
                return;
            }
            if (FamousScreenBusy()) return;

            ShowFamousCard(famousWaiting, famousWaitingLandmark);
            famousShown.Add(famousWaiting.title);
            famousLastShownRunTime = game.RunTime;
            famousWaiting = null;
        }

        // ---------- A city's or town's famous things, shown one after another while passing through it ----------
        private const float CityHighlightGap = 2f;          // seconds of free screen between two of them
        private const float CityHighlightTimeLimit = 150f;  // after this long (seconds of running) the rest are skipped (room for all 5)

        // One card waiting to be shown while passing through a place: a famous thing, the word of the state,
        // or a famous person born there
        private class QueuedFact
        {
            public LearnedKind kind;   // Famous, Word or Person
            public string header;      // the small yellow line, e.g. "FAMOUS IN JAIPUR"
            public string title;       // the big name, e.g. "Hawa Mahal"
            public string fact;        // the short fact shown under it
            public string spoken;      // what the voice says
            public string learnedPlace; // the place (or, for a word, the language) remembered for the quiz and album
            public string learnedFact;  // the fact remembered (for a word: its meaning)
        }

        private readonly Queue<QueuedFact> cityHighlightsWaiting = new Queue<QueuedFact>(); // still to show
        private string cityHighlightsState;         // the state of the place they belong to ("Rajasthan")
        private float cityHighlightsSince;          // run time when the city was reached
        private float cityHighlightLastShown;       // real time the last one went away (or was shown)
        private readonly HashSet<string> wordsShownThisRun = new HashSet<string>(); // each state's word once per run

        // A city or town was reached: its cards will follow its welcome card or banner, one by one:
        // the word of a newly entered state first, then the place's famous things, then a famous person born there.
        // (a place with none of these clears any cards still waiting from the place before)
        //   wordState - the state just entered (its word is taught), or null
        private void QueueHighlights(string placeName, string stateName, CityHighlight[] highlights, CityHighlight bornHere, string wordState)
        {
            cityHighlightsWaiting.Clear();
            QueueStateWord(wordState);
            string upperName = placeName.ToUpperInvariant();
            foreach (CityHighlight highlight in highlights)
            {
                if (highlight == null || string.IsNullOrEmpty(highlight.name)) continue; // a broken entry
                cityHighlightsWaiting.Enqueue(new QueuedFact
                {
                    kind = LearnedKind.Famous,
                    header = "FAMOUS IN " + upperName,
                    title = highlight.name,
                    fact = highlight.fact,
                    spoken = placeName + " is famous for " + highlight.name + ". " + highlight.fact,
                    learnedPlace = placeName,
                    learnedFact = highlight.fact
                });
            }
            if (bornHere != null && !string.IsNullOrEmpty(bornHere.name))
            {
                cityHighlightsWaiting.Enqueue(new QueuedFact
                {
                    kind = LearnedKind.Person,
                    header = "BORN IN " + upperName,
                    title = bornHere.name,
                    fact = bornHere.fact,
                    spoken = bornHere.name + " was born in " + placeName + ". " + bornHere.fact,
                    learnedPlace = placeName,
                    learnedFact = bornHere.fact
                });
            }
            cityHighlightsState = stateName ?? "";
            GameManager game = GameManager.Instance;
            cityHighlightsSince = game != null ? game.RunTime : 0f;
            cityHighlightLastShown = Time.unscaledTime;
        }

        // Every frame: shows the next famous thing of the city when the screen is free
        private void UpdateCityHighlights(GameManager game)
        {
            if (cityHighlightsWaiting.Count == 0 || game.State != GameState.Running) return;
            if (game.RunTime - cityHighlightsSince > CityHighlightTimeLimit)
            {
                cityHighlightsWaiting.Clear(); // the city is far behind now
                return;
            }
            if (FamousScreenBusy())
            {
                cityHighlightLastShown = Time.unscaledTime; // the gap counts from when the screen became free
                return;
            }
            if (Time.unscaledTime - cityHighlightLastShown < CityHighlightGap) return;

            QueuedFact next = cityHighlightsWaiting.Dequeue();
            if (next.kind == LearnedKind.Famous && famousShown.Contains(next.title)) return; // it already flew in as a 3D famous place on this run
            GameAudio.Play(Sfx.FamousChime);
            ShowInfoCard(next.header, next.title, next.fact, next.spoken);
            LearnedFacts.Learn(next.kind, cityHighlightsState, next.learnedPlace, next.title, next.learnedFact);
            cityHighlightLastShown = Time.unscaledTime;
        }

        // Puts the "word of the state" card first in the queue (once per state per run).
        // e.g. "WORD OF GUJARAT  ·  GUJARATI" - "AAVJO" - "It means: Goodbye. It really means 'please come again'!"
        private void QueueStateWord(string stateName)
        {
            StateFacts facts = IndiaFacts.State(stateName);
            if (facts == null || string.IsNullOrEmpty(facts.word) || string.IsNullOrEmpty(facts.wordMeaning)) return;
            if (!wordsShownThisRun.Add(facts.name)) return; // already taught on this run
            string language = string.IsNullOrEmpty(facts.wordLanguage) ? FirstLanguage(facts.language) : facts.wordLanguage;
            string note = string.IsNullOrEmpty(facts.wordNote) ? "" : " " + facts.wordNote;
            cityHighlightsWaiting.Enqueue(new QueuedFact
            {
                kind = LearnedKind.Word,
                header = "WORD OF " + facts.name.ToUpperInvariant() + "  ·  " + language.ToUpperInvariant(),
                title = facts.word,
                fact = "It means: " + facts.wordMeaning + "." + note,
                spoken = "Word of " + facts.name + "! In " + language + ", " + facts.word + " means " + facts.wordMeaning + "." + note,
                learnedPlace = language,
                learnedFact = facts.wordMeaning
            });
        }

        // A new run: every state's word may be taught again
        private void ResetStateWords()
        {
            wordsShownThisRun.Clear();
        }

        // True while something more important is on screen: the road choice, the city card, a banner or a lane warning
        private bool FamousScreenBusy()
        {
            if (famousTimer > 0f) return true;
            if (StateShowcase.Playing) return true; // a famous thing is flying in: let it finish first
            if (stateCardTimer > 0f || stateWaiting != null) return true; // a state card is showing or about to
            if (forkPrompt != null && forkPrompt.activeSelf) return true;
            if (cityCardTimer > 0f || toastTimer > 0f) return true;
            foreach (RectTransform alert in laneAlerts)
            {
                if (alert != null && alert.gameObject.activeSelf) return true;
            }
            return false;
        }

        // Fills in the card and starts its slide-in
        private void ShowFamousCard(FamousPlace place, LandmarkData landmark)
        {
            if (famousGroup == null) return; // HUD not built yet
            IndiaProgress.AddPlace(place.title); // a new postcard for the album (MY INDIA)
            GameAudio.Play(Sfx.FamousChime); // a soft chime so the player looks up at the card
            string kind = place.kind.ToUpperInvariant();
            if (landmark != null && landmark.offKm > 0)
            {
                // How far off the road it is, and on which side
                kind += "  ·  " + landmark.offKm + " km " + (landmark.side == "R" ? "→" : "←");
            }
            ShowInfoCard(kind, place.title, place.fact);
            // Remembered for the trip quiz and the album, with the state it is in
            JourneyManager journey = JourneyManager.Instance;
            TownData lastTown = journey != null ? journey.LastReached : null;
            LearnedFacts.Learn(LearnedKind.Place, lastTown != null ? lastTown.state : "", lastTown != null ? lastTown.state : "",
                place.title, place.fact);
            // Its model (or animal) flies down and floats in front of the runner, unless a road split is about to
            // ask "choose your road": that box and the quiz would hide it, so then only the card is shown
            if (!ForkPromptDueDuringShowcase()) StateShowcase.PlayPlace(place);
        }

        // Shows the dark card with a small yellow kind line, a big title and a short fact.
        // Used for famous places, rivers being crossed, new treasures and animals.
        // The voice reads it out: "spoken" if given, otherwise the title and the fact.
        private void ShowInfoCard(string kind, string title, string fact, string spoken = null)
        {
            if (famousGroup == null) return; // HUD not built yet
            famousKindText.text = kind;
            famousTitleText.text = title.ToUpperInvariant();
            FitOneLine(famousKindText, 28, 18);   // "FAMOUS IN PANDIT DEEN DAYAL UPADHYAYA NAGAR" is long
            FitOneLine(famousTitleText, 58, 28);
            famousFactText.text = fact ?? "";
            famousTimer = FamousCardDuration;
            toastTimer = 0f; // the small banner would sit on top of the card
            Speech.Speak(spoken ?? (title + ". " + (fact ?? "")), Speech.InfoTag);
        }

        // Slides the card in, holds it, slides it out. A big city card or the road choice push it away at once.
        private void AnimateFamousCard(GameManager game)
        {
            if (famousGroup == null) return;
            bool pushedAway = cityCardTimer > 0f || (forkPrompt != null && forkPrompt.activeSelf);
            if (famousTimer <= 0f || pushedAway)
            {
                famousTimer = 0f;
                if (famousGroup.gameObject.activeSelf) famousGroup.gameObject.SetActive(false);
                return;
            }

            // Paused: hold the card as it is
            if (game.State == GameState.Paused) return;

            famousTimer -= Time.unscaledDeltaTime;
            if (!famousGroup.gameObject.activeSelf) famousGroup.gameObject.SetActive(true);

            float shown = FamousCardDuration - famousTimer; // seconds since it appeared
            float slideIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shown / FamousCardSlideTime));
            float slideOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(famousTimer / FamousCardSlideTime));
            float visible = Mathf.Min(slideIn, slideOut);
            famousGroup.alpha = visible;
            famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop + FamousCardSlideDistance * (1f - visible));
        }

        // Hides the card and forgets a waiting place (game over)
        private void HideFamousCard()
        {
            famousTimer = 0f;
            famousWaiting = null;
            if (famousGroup != null) famousGroup.gameObject.SetActive(false);
        }

        // Builds the card: dark, with a yellow stripe, the kind of place, its name and the fact (hidden until needed)
        private void BuildFamousCard(RectTransform hud)
        {
            Image background = CreateImage("FamousPlaceCard", hud, WithAlpha(Dark, 0.93f), true);
            famousRect = background.rectTransform;
            famousRect.anchorMin = new Vector2(0.5f, 1f);
            famousRect.anchorMax = new Vector2(0.5f, 1f);
            famousRect.pivot = new Vector2(0.5f, 1f); // positioned by its top edge
            famousRect.sizeDelta = new Vector2(FamousCardHalfWidth * 2f, FamousCardHeight);
            famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop);

            famousGroup = background.gameObject.AddComponent<CanvasGroup>();
            famousGroup.blocksRaycasts = false; // never catch taps meant for the game

            // A yellow stripe down the left edge, like a highlighter: "this one is special"
            Image stripe = CreateImage("Stripe", famousRect, Warning, false);
            SetAnchors(stripe.rectTransform, Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 18f), new Vector2(FamousStripeWidth, -18f));

            float left = FamousStripeWidth + 26f; // text starts a little right of the stripe
            famousKindText = CreateText("Kind", famousRect, "", 28, FontStyle.Bold, TextAnchor.MiddleLeft, Warning);
            SetAnchors(famousKindText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(left, -56f), new Vector2(-26f, -14f));

            famousTitleText = CreateText("Title", famousRect, "", 58, FontStyle.Bold, TextAnchor.MiddleLeft, Color.white);
            SetAnchors(famousTitleText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(left, -126f), new Vector2(-26f, -56f));
            famousTitleText.resizeTextForBestFit = true; // "DAKSHINESWAR KALI TEMPLE" is long
            famousTitleText.resizeTextMinSize = 32;
            famousTitleText.resizeTextMaxSize = 58;

            famousFactText = CreateText("Fact", famousRect, "", 30, FontStyle.Normal, TextAnchor.UpperLeft, Surface);
            SetAnchors(famousFactText.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(left, 14f), new Vector2(-26f, 120f));
            famousFactText.horizontalOverflow = HorizontalWrapMode.Wrap; // the fact wraps onto two or three lines
            famousFactText.resizeTextForBestFit = true;
            famousFactText.resizeTextMinSize = 22;
            famousFactText.resizeTextMaxSize = 30;
            AddSwipeHandle(famousRect);

            famousGroup.gameObject.SetActive(false);
        }

        // Editor preview only: the running HUD with a famous place card fully shown
        public void PreviewFamousCard()
        {
            CloseCityList();
            ShowOnly(null);
            hudRoot.SetActive(true);
            cityCardTimer = 0f;
            if (cityCardGroup != null) cityCardGroup.gameObject.SetActive(false);
            FamousPlace place = FamousPlaces.Find("taj mahal") ?? new FamousPlace
            {
                title = "Taj Mahal", kind = "World Heritage Site", fact = "(famous_places.json is missing)"
            };
            ShowFamousCard(place, new LandmarkData { name = "Taj Mahal", offKm = 3, side = "R" });
            famousGroup.gameObject.SetActive(true);
            famousGroup.alpha = 1f;
            famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop);
            Canvas.ForceUpdateCanvases();
        }
    }
}
