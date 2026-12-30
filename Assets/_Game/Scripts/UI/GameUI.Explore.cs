using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using InfiniteRoad.Journey;
using InfiniteRoad.World;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // Learning about India while running (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - State card: entering a state (or starting a run in one) slides down a green card with how people
    //    say hello there, its capital, language, a famous food, dance and festival, and one fact
    //  - Road quiz: as a road split comes up, a yellow box asks a question about one of the two cities
    //    ("Where is the Taj Mahal?"). Taking the right road gives bonus coins; either way the answer is shown.
    //  - River bridges: crossing a river shows its name
    //  - Discoveries (cities, states, famous places) are saved for the passport and the My India map
    public partial class GameUI
    {
        // ---------- State card ----------

        // How long the state card stays (long enough to read it calmly; swipe up closes it sooner) and how long it slides (seconds)
        private const float StateCardDuration = 14f;
        private const float StateCardSlideTime = 0.35f;

        // At the start of a run, the start state's card comes after this many seconds (let the run get going)
        private const float StartStateCardDelay = 2.5f;

        // Where the card sits (measured down from the top of the screen), its size and slide distance (UI pixels)
        private const float StateCardTop = 300f;
        private const float StateCardHeight = 470f;
        private const float StateCardHalfWidth = 490f;
        private const float StateCardSlideDistance = 90f;

        private CanvasGroup stateCardGroup;      // used to fade the card
        private RectTransform stateCardRect;     // moved to slide the card down
        private Text stateCardName;              // "GUJARAT"
        private Text stateCardGreeting;          // "Kem cho!  ·  hello in Gujarati"
        private Text stateCardFacts;             // capital, food, dance, festival
        private Text stateCardFact;              // the one fact
        private float stateCardTimer;            // seconds the card has left on screen (0 = hidden)

        private StateFacts stateWaiting;         // a state card waiting for the screen to be free (null = none)
        private float stateWaitingFrom;          // it may not show before this time (real seconds)
        private StateFacts showcaseStartedFor;   // the state whose famous thing already flew in (the card follows it)
        private StateFacts showcaseLaterFor;     // a state entered just before a road split: its famous thing flies in after the split
        private readonly HashSet<string> statesShownThisRun = new HashSet<string>(); // each state's card once per run

        // ---------- Road quiz ----------

        // Coins for taking the right road
        private const int QuizBonusCoins = 20;

        // The quiz box sits under the "choose your road" panel (UI pixels)
        private const float QuizBoxGap = 14f;
        private const float QuizBoxHeight = 300f;

        // The two answer buttons at the bottom of the quiz box (UI pixels)
        private const float QuizAnswerHeight = 100f;
        private const float QuizAnswerBottom = 20f;
        private const float QuizAnswerSideGap = 20f;
        private const int QuizAnswerFontSize = 40;

        // How see-through the answer that was not picked becomes once the question is answered
        private const float QuizUnpickedAlpha = 0.45f;

        // The label at the top of the box before the question is answered
        private const string QuizAskLabel = "QUIZ  ·  TAP THE ANSWER  ·  +20 ●";

        // Once answered, the box slides up and fades out over this long (seconds), this far (UI pixels)
        private const float QuizCloseSeconds = 0.4f;
        private const float QuizCloseRise = 140f;
        private const float QuizResultPopSeconds = 1.6f; // "RIGHT! +20" floats above the runner this long

        private GameObject quizBox;              // the yellow question box
        private CanvasGroup quizGroup;           // fades the box out when it closes
        private Vector2 quizBoxRestPosition;     // where the box sits when open
        private float quizCloseElapsed = -1f;    // seconds since the box started closing (negative = not closing)
        private Text quizLabelText;              // "QUIZ · TAP THE ANSWER", then "RIGHT! +20 ●" or "GOOD TRY!"
        private Text quizQuestionText;           // "Where is the Taj Mahal?", then the answer sentence
        private string quizForkKey;              // which split the current question belongs to
        private CityQuiz quizCurrent;            // the question (null = no quiz at this split)
        private bool quizAnswered;               // true once one of the two answers was tapped
        private readonly Image[] quizAnswerBoxes = new Image[2];   // the two answer buttons (0 = left city, 1 = right city)
        private readonly Text[] quizAnswerLabels = new Text[2];    // their city names
        private readonly string[] quizAnswerIds = new string[2];   // the city id each button stands for

        // Every frame: shows a waiting state card when the screen is free, animates it, and runs the quiz box
        private void UpdateExplore(GameManager game, JourneyManager journey)
        {
            TryShowWaitingStateCard();
            TryPlayLaterShowcase();
            AnimateStateCard(game);
            UpdateQuiz(game, journey);
            UpdateMissionKm(game, journey);
        }

        // ------------------------------------------------------------------
        // Discoveries
        // ------------------------------------------------------------------

        // A run started (not a continue): the start city and its state are discovered, and the state card is queued
        private void OnExploreRunStarted()
        {
            statesShownThisRun.Clear();
            showcaseLaterFor = null;
            ResetStateWords();
            LearnedFacts.StartTrip(); // the trip quiz asks only about this run's cards
            ResetTripQuiz();
            CityData start = CurrentStartCity();
            OnMissionsRunStarted(start != null ? start.state : null); // one-run missions start again
            if (start == null) return;
            IndiaProgress.AddCity(start.id);
            IndiaProgress.AddState(start.state);
            QueueStateCard(start.state, StartStateCardDelay);
            // The starting state's word follows its card (no famous things: the player chose this city)
            QueueHighlights(start.name, start.state, new CityHighlight[0], null, start.state);
        }

        // A town was passed: record its state (and a city's passport stamp). Returns true if the city is a NEW stamp.
        private bool RecordTownDiscovery(TownData town)
        {
            IndiaProgress.AddState(town.state);
            CountStateThisRun(town.state); // "visit N states in one run"
            JourneyManager journey = JourneyManager.Instance;
            if (!town.isCity || journey == null || journey.CurrentLeg == null) return false;
            CityData city = journey.CurrentLeg.to;
            if (city == null || city.name != town.name) return false;
            Missions.AddProgress(MissionKind.CitiesTotal); // "reach N big cities"
            return IndiaProgress.AddCity(city.id);
        }

        // ------------------------------------------------------------------
        // State card
        // ------------------------------------------------------------------

        // Remembers a state's card to show as soon as the screen is free (once per state per run)
        private void QueueStateCard(string stateName, float delaySeconds)
        {
            StateFacts facts = IndiaFacts.State(stateName);
            if (facts == null || statesShownThisRun.Contains(facts.name)) return; // no facts, or already shown
            statesShownThisRun.Add(facts.name);
            stateWaiting = facts;
            stateWaitingFrom = Time.unscaledTime + delaySeconds;
        }

        // Shows the waiting state card when nothing more important is on screen
        private void TryShowWaitingStateCard()
        {
            if (stateWaiting == null || stateCardGroup == null) return;
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Running) return;
            if (Time.unscaledTime < stateWaitingFrom) return;
            if (!StillInState(stateWaiting.name))
            {
                stateWaiting = null; // the runner has already left that state: a "welcome" now would be wrong
                return;
            }
            if (stateCardTimer > 0f || cityCardTimer > 0f || famousTimer > 0f || toastTimer > 0f) return;
            if (forkPrompt != null && forkPrompt.activeSelf) return;

            // First the state's famous thing flies down from the sky; the card comes once it has gone
            if (showcaseStartedFor != stateWaiting)
            {
                // Just before a road split the "choose your road" box and the quiz would cover the model:
                // the welcome card comes now (the player is entering the state now), and the model flies in
                // after the road has been chosen.
                showcaseStartedFor = stateWaiting;
                if (ForkPromptDueDuringShowcase()) showcaseLaterFor = stateWaiting;
                else if (StateShowcase.Play(stateWaiting.name))
                {
                    Speech.Speak("Look! The " + StateShowcase.TitleFor(stateWaiting.name) + "!", Speech.StateTag);
                    return;
                }
            }
            if (StateShowcase.Playing) return;

            FillStateCard(stateWaiting);
            Speech.Speak("Welcome to " + stateWaiting.name + "! Here people say " + stateWaiting.greeting + " " + stateWaiting.fact, Speech.StateTag);
            stateWaiting = null;
            stateCardTimer = StateCardDuration;
            GameAudio.Play(Sfx.FamousChime);
        }

        // After a road split: the famous thing of a state entered just before it flies in now
        // (only while still in that state, and when nothing else is on screen)
        private void TryPlayLaterShowcase()
        {
            if (showcaseLaterFor == null) return;
            GameManager game = GameManager.Instance;
            if (game == null || game.State != GameState.Running) return;
            if (!StillInState(showcaseLaterFor.name))
            {
                showcaseLaterFor = null; // left the state already: the model would be out of place
                return;
            }
            if (stateWaiting != null || stateCardTimer > 0f || cityCardTimer > 0f || famousTimer > 0f || toastTimer > 0f) return;
            if (StateShowcase.Playing || (forkPrompt != null && forkPrompt.activeSelf) || ForkPromptDueDuringShowcase()) return;
            if (StateShowcase.Play(showcaseLaterFor.name))
            {
                Speech.Speak("Look! The " + StateShowcase.TitleFor(showcaseLaterFor.name) + "!", Speech.StateTag);
            }
            showcaseLaterFor = null;
        }

        // True while the runner is still in a state (judged by the last town passed; true when that is unknown)
        private static bool StillInState(string stateName)
        {
            JourneyManager journey = JourneyManager.Instance;
            TownData last = journey != null ? journey.LastReached : null;
            if (last == null || string.IsNullOrEmpty(last.state)) return true;
            return string.Equals(last.state, stateName, System.StringComparison.OrdinalIgnoreCase);
        }

        // Extra meters of road kept clear after the showcase ends, before the "choose your road" box may appear
        private const float ShowcaseForkMarginMeters = 40f;

        // True when a road split's "choose your road" box (with the quiz) would appear before the state showcase
        // has finished: the model would then be hidden behind those boxes.
        private bool ForkPromptDueDuringShowcase()
        {
            JourneyManager journey = JourneyManager.Instance;
            GameManager game = GameManager.Instance;
            if (journey == null || game == null || !journey.ForkPending) return false; // no split ahead
            float metersDuringShow = game.CurrentSpeed * StateShowcase.TotalDuration + ShowcaseForkMarginMeters;
            return journey.MetersToFork - ForkPromptMeters < metersDuringShow;
        }

        // Writes a state's facts onto the card
        private void FillStateCard(StateFacts facts)
        {
            stateCardName.text = facts.name.ToUpperInvariant();
            FitOneLine(stateCardName, 78, 24); // "DADRA AND NAGAR HAVELI AND DAMAN AND DIU" shrinks instead of wrapping over the card
            stateCardGreeting.text = facts.greeting + "   ·   that's hello in " + FirstLanguage(facts.language);
            stateCardFacts.text =
                "<b>Capital:</b>  " + facts.capital + "\n" +
                "<b>Food:</b>  " + facts.food + "\n" +
                "<b>Dance:</b>  " + facts.dance + "\n" +
                "<b>Festival:</b>  " + facts.festival;
            string famousThing = StateShowcase.TitleFor(facts.name);
            if (!string.IsNullOrEmpty(famousThing)) stateCardFacts.text += "\n<b>Famous:</b>  " + famousThing;
            stateCardFact.text = facts.fact;
        }

        // The first language in a list like "Hindi, Bhojpuri and Maithili" (the greeting is in that one)
        private static string FirstLanguage(string languages)
        {
            if (string.IsNullOrEmpty(languages)) return "the local language";
            string first = languages.Split(',')[0];
            int and = first.IndexOf(" and ", System.StringComparison.Ordinal);
            return and > 0 ? first.Substring(0, and) : first;
        }

        // Slides the state card in, holds it, slides it out (held while paused, hidden on game over)
        private void AnimateStateCard(GameManager game)
        {
            if (stateCardGroup == null) return;
            if (stateCardTimer <= 0f || (game != null && game.State == GameState.GameOver))
            {
                stateCardTimer = 0f;
                if (stateCardGroup.gameObject.activeSelf) stateCardGroup.gameObject.SetActive(false);
                return;
            }
            if (game != null && game.State == GameState.Paused) return;

            stateCardTimer -= Time.unscaledDeltaTime;
            if (!stateCardGroup.gameObject.activeSelf) stateCardGroup.gameObject.SetActive(true);

            float shown = StateCardDuration - stateCardTimer;
            float slideIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shown / StateCardSlideTime));
            float slideOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(stateCardTimer / StateCardSlideTime));
            float visible = Mathf.Min(slideIn, slideOut);
            stateCardGroup.alpha = visible;
            stateCardRect.anchoredPosition = new Vector2(0f, -StateCardTop + StateCardSlideDistance * (1f - visible));
        }

        // Builds the state card (hidden until needed)
        private void BuildStateCard(RectTransform hud)
        {
            Image background = CreateImage("StateCard", hud, WithAlpha(Success, 0.95f), true);
            stateCardRect = background.rectTransform;
            stateCardRect.anchorMin = new Vector2(0.5f, 1f);
            stateCardRect.anchorMax = new Vector2(0.5f, 1f);
            stateCardRect.pivot = new Vector2(0.5f, 1f);
            stateCardRect.sizeDelta = new Vector2(StateCardHalfWidth * 2f, StateCardHeight);
            stateCardRect.anchoredPosition = new Vector2(0f, -StateCardTop);

            Outline edge = background.gameObject.AddComponent<Outline>();
            edge.effectColor = new Color(1f, 1f, 1f, 0.9f);
            edge.effectDistance = new Vector2(4f, -4f);

            stateCardGroup = background.gameObject.AddComponent<CanvasGroup>();
            stateCardGroup.blocksRaycasts = false; // never catch taps meant for the game

            Text welcome = CreateText("Welcome", stateCardRect, "WELCOME TO", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(welcome.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(20f, -54f), new Vector2(-20f, -12f));

            stateCardName = CreateText("StateName", stateCardRect, "", 78, FontStyle.Bold, TextAnchor.MiddleCenter, Color.white);
            SetAnchors(stateCardName.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(24f, -140f), new Vector2(-24f, -50f));
            stateCardName.resizeTextForBestFit = true;
            stateCardName.resizeTextMinSize = 30; // "DADRA AND NAGAR HAVELI AND DAMAN AND DIU" must still fit on one line
            stateCardName.resizeTextMaxSize = 78;

            stateCardGreeting = CreateText("Greeting", stateCardRect, "", 36, FontStyle.Bold, TextAnchor.MiddleCenter, Warning);
            SetAnchors(stateCardGreeting.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(24f, -192f), new Vector2(-24f, -142f));
            stateCardGreeting.resizeTextForBestFit = true;
            stateCardGreeting.resizeTextMinSize = 24;
            stateCardGreeting.resizeTextMaxSize = 36;

            stateCardFacts = CreateText("Facts", stateCardRect, "", 30, FontStyle.Normal, TextAnchor.UpperLeft, Color.white);
            SetAnchors(stateCardFacts.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(44f, -362f), new Vector2(-30f, -204f));
            stateCardFacts.supportRichText = true;
            stateCardFacts.resizeTextForBestFit = true;
            stateCardFacts.resizeTextMinSize = 20;
            stateCardFacts.resizeTextMaxSize = 30;

            stateCardFact = CreateText("Fact", stateCardRect, "", 28, FontStyle.Italic, TextAnchor.MiddleCenter, Surface);
            SetAnchors(stateCardFact.rectTransform, Vector2.zero, new Vector2(1f, 0f), new Vector2(30f, 14f), new Vector2(-30f, 100f));
            stateCardFact.resizeTextForBestFit = true;
            stateCardFact.resizeTextMinSize = 18;
            stateCardFact.resizeTextMaxSize = 28;
            AddSwipeHandle(stateCardRect);

            stateCardGroup.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------
        // Road quiz
        // ------------------------------------------------------------------

        // Picks a question when a split comes into view, and shows the box while the "choose your road" panel shows
        private void UpdateQuiz(GameManager game, JourneyManager journey)
        {
            if (quizBox == null) return;
            bool forkShowing = forkPrompt != null && forkPrompt.activeSelf;
            if (journey != null && forkShowing)
            {
                string key = journey.LeftOption.to.id + ">" + journey.RightOption.to.id + "@" + journey.ForkRun;
                if (key != quizForkKey)
                {
                    // A new split: ask about one of the two cities (picked at random), if there is a question for it
                    quizForkKey = key;
                    CityData first = Random.value < 0.5f ? journey.LeftOption.to : journey.RightOption.to;
                    CityData second = first == journey.LeftOption.to ? journey.RightOption.to : journey.LeftOption.to;
                    quizCurrent = NextQuizQuestion(first, second) ?? NextQuizQuestion(second, first);
                    if (quizCurrent != null) SetUpQuizAnswers(journey.LeftOption.to, journey.RightOption.to);
                }
            }
            bool show = forkShowing && quizCurrent != null && game.State == GameState.Running && !QuizClosed();
            if (quizBox.activeSelf != show) quizBox.SetActive(show);
            if (show) AnimateQuizClose();
        }

        // Saved key prefix of each city's turn in its question pool ("quiz_turn_agra" = 3)
        private const string QuizTurnKeyPrefix = "quiz_turn_";

        // The next question about a city, taking turns through all its questions (saved, so the same one
        // does not come back until all the others have been asked). Questions whose answer would also fit
        // the other road's city (both famous for "Ganga Aarti") are skipped. Null when the city has none.
        private static CityQuiz NextQuizQuestion(CityData city, CityData otherCity)
        {
            List<CityQuiz> pool = IndiaFacts.QuizPool(city.id, city.name);
            if (pool.Count == 0) return null;

            // Names the other city is also famous for (in lower case)
            HashSet<string> otherFamous = new HashSet<string>();
            foreach (CityHighlight highlight in IndiaFacts.CityHighlights(otherCity.id))
            {
                if (highlight != null && !string.IsNullOrEmpty(highlight.name)) otherFamous.Add(highlight.name.ToLowerInvariant());
            }

            string turnKey = QuizTurnKeyPrefix + city.id;
            int turn = PlayerPrefs.GetInt(turnKey, 0);
            for (int step = 0; step < pool.Count; step++)
            {
                CityQuiz candidate = pool[(turn + step) % pool.Count];
                if (!string.IsNullOrEmpty(candidate.famous) && candidate.famous.IndexOf(',') < 0 &&
                    otherFamous.Contains(candidate.famous.ToLowerInvariant())) continue; // would fit both roads
                PlayerPrefs.SetInt(turnKey, (turn + step + 1) % pool.Count); // next time: the one after this
                PlayerPrefs.Save();
                return candidate;
            }
            return null; // every question would fit both roads
        }

        // True once the answered box has finished sliding away
        private bool QuizClosed() { return quizCloseElapsed >= QuizCloseSeconds; }

        // Slides the answered box up and fades it out (nothing to do while it is open)
        private void AnimateQuizClose()
        {
            if (quizCloseElapsed < 0f) return;
            quizCloseElapsed += Time.unscaledDeltaTime;
            float amount = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(quizCloseElapsed / QuizCloseSeconds));
            quizBox.GetComponent<RectTransform>().anchoredPosition = quizBoxRestPosition + new Vector2(0f, QuizCloseRise * amount);
            quizGroup.alpha = 1f - amount;
        }

        // Puts the box back in place, fully visible (a new question)
        private void ResetQuizBox()
        {
            quizCloseElapsed = -1f;
            if (quizGroup != null) quizGroup.alpha = 1f;
            if (quizBox != null) quizBox.GetComponent<RectTransform>().anchoredPosition = quizBoxRestPosition;
        }

        // Fills in a new question: the question text and the two city names on the buttons (left road, right road)
        private void SetUpQuizAnswers(CityData leftCity, CityData rightCity)
        {
            quizAnswered = false;
            ResetQuizBox();
            quizLabelText.text = QuizAskLabel;
            quizQuestionText.text = quizCurrent.question;
            Speech.Speak("Quiz time! " + quizCurrent.question + " " + leftCity.name + ", or " + rightCity.name + "?", Speech.QuizTag);
            CityData[] cities = { leftCity, rightCity };
            for (int i = 0; i < cities.Length; i++)
            {
                quizAnswerIds[i] = cities[i].id;
                quizAnswerLabels[i].text = cities[i].name.ToUpperInvariant();
                quizAnswerBoxes[i].color = Primary;
                quizAnswerBoxes[i].raycastTarget = true; // tappable again
            }
        }

        // One of the two answers was tapped. Answering is separate from the road:
        // the runner's lane still decides which road is taken, so a player can answer right and still go the other way.
        //   index - 0 for the left button, 1 for the right one
        private void OnQuizAnswerTapped(int index)
        {
            if (quizCurrent == null || quizAnswered) return; // no question, or already answered
            quizAnswered = true;

            bool right = quizAnswerIds[index] == quizCurrent.id;
            if (right)
            {
                GameManager.Instance?.AddBonusCoins(QuizBonusCoins);
                GameAudio.Play(Sfx.Buy);
                Missions.AddProgress(MissionKind.QuizTotal);
                IndiaProgress.AddCount(Badges.QuizCounter, 1); // towards the QUIZ STAR badge
                quizLabelText.text = "RIGHT!  +" + QuizBonusCoins + " ●";
                ShowPop("RIGHT!  +" + QuizBonusCoins + " ●", Success, QuizResultPopSeconds);
            }
            else
            {
                GameAudio.Play(Sfx.Denied);
                quizLabelText.text = "GOOD TRY!";
                ShowPop("GOOD TRY!", Warning, QuizResultPopSeconds);
            }
            quizCloseElapsed = 0f; // the box closes now (slides up); the answer is said out loud and shown on the next banner
            quizQuestionText.text = quizCurrent.answer;
            Speech.Skip(Speech.QuizTag); // answered: the question need not be read (any more)
            Speech.Speak((right ? "Right! " : "Good try! ") + quizCurrent.answer);

            // The correct answer turns green; a wrong pick turns red; the one not picked fades (seen while the box slides away)
            for (int i = 0; i < quizAnswerBoxes.Length; i++)
            {
                bool correct = quizAnswerIds[i] == quizCurrent.id;
                Color color = correct ? Success : (i == index ? Danger : Primary);
                bool picked = i == index;
                quizAnswerBoxes[i].color = WithAlpha(color, picked || correct ? 1f : QuizUnpickedAlpha);
                quizAnswerBoxes[i].raycastTarget = false; // one answer per question
            }
        }

        // A road was taken: the quiz is over. The answer is shown on the "HEADING TO" banner (the box closed as soon
        // as it was answered), so the player always sees it. Returns true when that banner was shown here.
        //   title - the banner's big line, e.g. "HEADING TO AGRA" or "ONE MORE SPLIT AHEAD"
        private bool TryShowQuizResult(string title)
        {
            if (quizCurrent == null) return false;
            CityQuiz quiz = quizCurrent;
            bool answered = quizAnswered;
            quizCurrent = null;
            if (quizBox != null) quizBox.SetActive(false);
            ResetQuizBox();
            if (!answered) Speech.Speak(quiz.answer); // not answered: still say the answer

            ShowBanner(title, quiz.answer, Success);
            return true;
        }

        // Builds the quiz box under the "choose your road" panel (hidden until a split comes)
        private void BuildQuizBox(RectTransform hud)
        {
            float top = ForkPromptTop + ForkPromptHeight + QuizBoxGap;
            Image box = CreateImage("QuizBox", hud, WithAlpha(Warning, 0.95f), true);
            SetAnchors(box.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-ForkPromptHalfWidth, -top - QuizBoxHeight), new Vector2(ForkPromptHalfWidth, -top));
            quizBox = box.gameObject;
            quizBoxRestPosition = box.rectTransform.anchoredPosition;
            quizGroup = quizBox.AddComponent<CanvasGroup>();

            quizLabelText = CreateText("Label", box.rectTransform, QuizAskLabel, 28, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            SetAnchors(quizLabelText.rectTransform, new Vector2(0f, 1f), Vector2.one, new Vector2(16f, -50f), new Vector2(-16f, -8f));
            NoShadow(quizLabelText);

            // The question (and later the answer) between the label and the buttons
            float questionBottom = QuizAnswerBottom + QuizAnswerHeight + 8f;
            quizQuestionText = CreateText("Question", box.rectTransform, "", 40, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            SetAnchors(quizQuestionText.rectTransform, Vector2.zero, Vector2.one, new Vector2(20f, questionBottom), new Vector2(-20f, -50f));
            quizQuestionText.resizeTextForBestFit = true;
            quizQuestionText.resizeTextMinSize = 22;
            quizQuestionText.resizeTextMaxSize = 40;
            NoShadow(quizQuestionText);

            // Two answer buttons side by side: the left road's city and the right road's city
            for (int i = 0; i < quizAnswerBoxes.Length; i++)
            {
                int index = i; // a copy for the click handler below
                Button answer = CreateButton("Answer" + i, box.rectTransform, "", Primary, QuizAnswerFontSize);
                Vector2 anchorMin = new Vector2(i * 0.5f, 0f), anchorMax = new Vector2(i * 0.5f + 0.5f, 0f);
                float leftGap = i == 0 ? QuizAnswerSideGap : QuizAnswerSideGap * 0.5f;
                float rightGap = i == 0 ? QuizAnswerSideGap * 0.5f : QuizAnswerSideGap;
                SetAnchors((RectTransform)answer.transform, anchorMin, anchorMax,
                    new Vector2(leftGap, QuizAnswerBottom), new Vector2(-rightGap, QuizAnswerBottom + QuizAnswerHeight));
                answer.onClick.AddListener(() => OnQuizAnswerTapped(index));

                // Keep the colour exactly as set (the button would otherwise tint it)
                ColorBlock colors = answer.colors;
                colors.normalColor = Color.white;
                colors.selectedColor = Color.white;
                answer.colors = colors;

                quizAnswerBoxes[i] = answer.GetComponent<Image>();
                quizAnswerLabels[i] = answer.GetComponentInChildren<Text>();
                quizAnswerLabels[i].resizeTextForBestFit = true; // "VISAKHAPATNAM" is long
                quizAnswerLabels[i].resizeTextMinSize = 24;
                quizAnswerLabels[i].resizeTextMaxSize = QuizAnswerFontSize;
            }

            quizBox.SetActive(false);
        }

        // ------------------------------------------------------------------
        // River bridges
        // ------------------------------------------------------------------

        // The runner reached a bridge: show the river's name
        private void OnBridgeReached(string riverName)
        {
            Missions.AddProgress(MissionKind.BridgesTotal); // "cross N river bridges"
            IndiaProgress.AddCount(Badges.BridgesCounter, 1); // towards the RIVER CROSSER badge
            if (string.IsNullOrEmpty(riverName)) return;

            // Remember where: the river, its state and the last town before the bridge (shown on the badge)
            JourneyManager crossingJourney = JourneyManager.Instance;
            TownData lastTown = crossingJourney != null ? crossingJourney.LastReached : null;
            string crossingState = lastTown != null && !string.IsNullOrEmpty(lastTown.state) ? lastTown.state
                : crossingJourney != null && crossingJourney.CurrentLeg != null ? crossingJourney.CurrentLeg.from.state : "";
            IndiaProgress.AddRiverCrossing(riverName, crossingState, lastTown != null ? lastTown.name : "");

            // A famous river (in famous_places.json) gets its postcard here, and no second card later at its board
            FamousPlace place = FamousPlaces.Find(riverName);
            if (place != null)
            {
                famousShown.Add(place.title);
                IndiaProgress.AddPlace(place.title);
            }

            string fact = IndiaFacts.RiverFactFor(riverName, crossingState) ?? (place != null ? place.fact : null);
            GameAudio.Play(Sfx.FamousChime);
            GameAudio.Play(Sfx.River); // the sound of the water under the bridge
            ShowInfoCard("RIVER CROSSING  ·  ON A BRIDGE", riverName, fact, "We are crossing the " + riverName + "! " + (fact ?? ""));
        }

        // Starts / stops listening for bridges
        private void SubscribeExplore() { TrackManager.BridgeReached += OnBridgeReached; }
        private void UnsubscribeExplore() { TrackManager.BridgeReached -= OnBridgeReached; }

        // ------------------------------------------------------------------
        // Editor previews
        // ------------------------------------------------------------------

        // Shows the state card for a state, fully visible (screenshot)
        public void PreviewStateCard(string stateName)
        {
            StateFacts facts = IndiaFacts.State(stateName);
            if (facts == null || stateCardGroup == null) return;
            startPanel.SetActive(false); // during a run the start screen (and shop) is hidden
            hudRoot.SetActive(true);
            if (famousGroup != null) famousGroup.gameObject.SetActive(false);   // only this card in the picture
            if (cityCardGroup != null) cityCardGroup.gameObject.SetActive(false);
            FillStateCard(facts);
            stateCardGroup.gameObject.SetActive(true);
            stateCardGroup.alpha = 1f;
            stateCardRect.anchoredPosition = new Vector2(0f, -StateCardTop);
        }

        // Shows the river card for a bridge crossing, fully visible (screenshot)
        public void PreviewRiverCard(string riverName)
        {
            startPanel.SetActive(false);
            hudRoot.SetActive(true);
            if (stateCardGroup != null) stateCardGroup.gameObject.SetActive(false);
            if (cityCardGroup != null) cityCardGroup.gameObject.SetActive(false);
            if (quizBox != null) quizBox.SetActive(false);
            if (forkPrompt != null) forkPrompt.SetActive(false);
            cityCardTimer = 0f;
            stateCardTimer = 0f;
            OnBridgeReached(riverName);
            famousGroup.gameObject.SetActive(true);
            famousGroup.alpha = 1f;
            famousRect.anchoredPosition = new Vector2(0f, -FamousCardTop);
            Canvas.ForceUpdateCanvases();
        }

        // Shows the pause screen with its END TRIP button (screenshot)
        public void PreviewPause()
        {
            ShowOnly(pausePanel);
            hudRoot.SetActive(true);
            if (famousGroup != null) famousGroup.gameObject.SetActive(false);
            Canvas.ForceUpdateCanvases();
        }

        // Shows the quiz box with the split panel above it (screenshot)
        public void PreviewQuiz()
        {
            if (quizBox == null) return;
            startPanel.SetActive(false); // during a run the start screen (and shop) is hidden
            hudRoot.SetActive(true);
            if (stateCardGroup != null) stateCardGroup.gameObject.SetActive(false);
            forkPrompt.SetActive(true);
            forkLeftText.text = "← AGRA";
            forkRightText.text = "LUCKNOW →";
            quizCurrent = IndiaFacts.Quiz("agra") ?? new CityQuiz { id = "agra", question = "Where is the Taj Mahal?", answer = "The Taj Mahal is in Agra." };
            SetUpQuizAnswers(new CityData { id = "agra", name = "Agra" }, new CityData { id = "lucknow", name = "Lucknow" });
            quizBox.SetActive(true);
        }
    }
}
