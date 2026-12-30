using System.Collections.Generic;
using InfiniteRoad.Audio;
using InfiniteRoad.Core;
using UnityEngine;
using UnityEngine.UI;

namespace InfiniteRoad.UI
{
    // The end-of-trip quiz (the rest of GameUI is in GameUI.cs and the other GameUI.*.cs files):
    //  - a yellow "TRIP QUIZ" button under the game over card (only when this trip taught enough for a question)
    //  - a card with up to 3 questions, made only from the cards seen on this trip (see Core/TripQuiz.cs)
    //  - each right answer gives coins and counts towards the QUIZ STAR badge
    public partial class GameUI
    {
        // Coins given for each right answer
        private const int TripQuizCoinsPerAnswer = 10;

        // The quiz button under the game over card (UI pixels from the screen centre)
        private const float TripQuizButtonHalfWidth = 320f;
        private const float TripQuizButtonTop = -500f;
        private const float TripQuizButtonHeight = 110f;

        // The quiz card and what is on it (UI pixels, measured from the card's top-left corner)
        private const float TripQuizCardWidth = 920f;
        private const float TripQuizCardHeight = 1240f;
        private const float TripQuizMargin = 40f;
        private const float TripQuizQuestionTop = -140f;
        private const float TripQuizQuestionHeight = 260f;
        private const float TripQuizFirstOptionTop = -430f;
        private const float TripQuizOptionHeight = 130f;
        private const float TripQuizOptionGap = 20f;
        private const float TripQuizFeedbackTop = -880f;
        private const float TripQuizFeedbackHeight = 170f;
        private const float TripQuizNextTop = -1090f;
        private const float TripQuizNextWidth = 520f;
        private const float TripQuizNextHeight = 110f;

        private GameObject tripQuizButton;            // "TRIP QUIZ" under the game over card
        private GameObject tripQuizPanel;             // the dim background and the quiz card
        private Text tripQuizProgressText;            // "QUESTION 1 OF 3"
        private Text tripQuizQuestionText;            // the question (or the final score)
        private Text tripQuizFeedbackText;            // "Right! Hawa Mahal is in Jaipur."
        private Text tripQuizNextLabel;               // "NEXT", "SEE MY SCORE" or "DONE"
        private GameObject tripQuizNextButton;        // the button under the feedback
        private readonly List<Button> tripQuizOptions = new List<Button>(); // the answer buttons
        private readonly List<Text> tripQuizOptionLabels = new List<Text>();

        private List<TripQuestion> tripQuestions;     // the questions of this quiz
        private int tripQuestionIndex;                // which question is shown
        private int tripRightAnswers;                 // how many were answered right
        private bool tripQuizAnswered;                // the current question has been answered
        private bool tripQuizTaken;                   // the quiz was already played on this trip (once per trip)

        // True while the quiz card is open (a tap or key must not start a new run behind it)
        private bool TripQuizOpen => tripQuizPanel != null && tripQuizPanel.activeSelf;

        // Builds the button and the (hidden) quiz card on the game over screen
        private void BuildTripQuiz(RectTransform gameOverRoot)
        {
            Button open = CreateButton("TripQuiz", gameOverRoot, "TRIP QUIZ  ·  WIN COINS", Warning, 44);
            SetAnchors((RectTransform)open.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-TripQuizButtonHalfWidth, TripQuizButtonTop - TripQuizButtonHeight), new Vector2(TripQuizButtonHalfWidth, TripQuizButtonTop));
            Text openLabel = open.GetComponentInChildren<Text>();
            openLabel.color = Dark; // dark text on yellow
            NoShadow(openLabel);
            open.onClick.AddListener(OpenTripQuiz);
            tripQuizButton = open.gameObject;

            // The quiz card over everything on the game over screen
            RectTransform panel = CreateRect("TripQuizPanel", gameOverRoot, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            Image dim = CreateImage("Dim", panel, new Color(0f, 0f, 0f, 0.6f), false);
            dim.raycastTarget = true; // taps on the dim background must not reach the screen behind
            SetAnchors(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            Image card = CreateImage("Card", panel, Surface, true);
            card.raycastTarget = true;
            RectTransform cardRect = card.rectTransform;
            SetAnchors(cardRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-TripQuizCardWidth * 0.5f, -TripQuizCardHeight * 0.5f), new Vector2(TripQuizCardWidth * 0.5f, TripQuizCardHeight * 0.5f));
            float innerWidth = TripQuizCardWidth - 2f * TripQuizMargin;

            Text title = CreateText("Title", cardRect, "TRIP QUIZ", 56, FontStyle.Bold, TextAnchor.MiddleLeft, Dark);
            PlaceInCard(title.rectTransform, TripQuizMargin, -30f, innerWidth * 0.5f, 90f);
            NoShadow(title);

            tripQuizProgressText = CreateText("Progress", cardRect, "", 30, FontStyle.Bold, TextAnchor.MiddleRight, CardMuted);
            PlaceInCard(tripQuizProgressText.rectTransform, TripQuizMargin + innerWidth * 0.5f, -30f, innerWidth * 0.5f, 90f);
            NoShadow(tripQuizProgressText);

            tripQuizQuestionText = CreateText("Question", cardRect, "", 46, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            PlaceInCard(tripQuizQuestionText.rectTransform, TripQuizMargin, TripQuizQuestionTop, innerWidth, TripQuizQuestionHeight);
            tripQuizQuestionText.resizeTextForBestFit = true; // a long question shrinks to fit
            tripQuizQuestionText.resizeTextMinSize = 28;
            tripQuizQuestionText.resizeTextMaxSize = 46;
            NoShadow(tripQuizQuestionText);

            tripQuizOptions.Clear();
            tripQuizOptionLabels.Clear();
            for (int i = 0; i < 3; i++)
            {
                int choice = i; // a copy for the click handler
                Button option = CreateButton("Option " + i, cardRect, "", Primary, 38);
                PlaceInCard((RectTransform)option.transform, TripQuizMargin, TripQuizFirstOptionTop - i * (TripQuizOptionHeight + TripQuizOptionGap),
                    innerWidth, TripQuizOptionHeight);
                option.onClick.AddListener(() => AnswerTripQuestion(choice));
                Text label = option.GetComponentInChildren<Text>();
                label.resizeTextForBestFit = true; // long answers ("Come on, lift it up!") shrink to fit
                label.resizeTextMinSize = 24;
                label.resizeTextMaxSize = 38;
                label.rectTransform.offsetMin = new Vector2(24f, 0f);
                label.rectTransform.offsetMax = new Vector2(-24f, 0f);
                tripQuizOptions.Add(option);
                tripQuizOptionLabels.Add(label);
            }

            tripQuizFeedbackText = CreateText("Feedback", cardRect, "", 34, FontStyle.Bold, TextAnchor.MiddleCenter, Dark);
            PlaceInCard(tripQuizFeedbackText.rectTransform, TripQuizMargin, TripQuizFeedbackTop, innerWidth, TripQuizFeedbackHeight);
            tripQuizFeedbackText.resizeTextForBestFit = true;
            tripQuizFeedbackText.resizeTextMinSize = 22;
            tripQuizFeedbackText.resizeTextMaxSize = 34;
            NoShadow(tripQuizFeedbackText);

            Button next = CreateButton("Next", cardRect, "NEXT", Success, 44);
            PlaceInCard((RectTransform)next.transform, (TripQuizCardWidth - TripQuizNextWidth) * 0.5f, TripQuizNextTop, TripQuizNextWidth, TripQuizNextHeight);
            next.onClick.AddListener(NextTripQuestion);
            tripQuizNextLabel = next.GetComponentInChildren<Text>();
            tripQuizNextButton = next.gameObject;

            tripQuizPanel = panel.gameObject;
            tripQuizPanel.SetActive(false);
            tripQuizButton.SetActive(false);
        }

        // A new trip begins: its quiz can be played again (called when a new run starts)
        private void ResetTripQuiz()
        {
            tripQuizTaken = false;
            if (tripQuizPanel != null) tripQuizPanel.SetActive(false);
        }

        // Called when the game over screen is filled in: the button shows when this trip taught enough
        private void RefreshTripQuizButton()
        {
            if (tripQuizButton == null) return;
            if (tripQuizPanel != null) tripQuizPanel.SetActive(false);
            if (tripQuizTaken)
            {
                tripQuizButton.SetActive(false);
                return;
            }
            // The questions are made now (with a fresh random order) and kept until the quiz is opened
            tripQuestions = TripQuiz.Make(LearnedFacts.ThisTrip, new System.Random());
            tripQuizButton.SetActive(tripQuestions.Count > 0);
        }

        // The TRIP QUIZ button was pressed: show the first question
        private void OpenTripQuiz()
        {
            if (tripQuestions == null || tripQuestions.Count == 0) return;
            tripQuizTaken = true; // once per trip
            tripQuizButton.SetActive(false);
            tripQuestionIndex = 0;
            tripRightAnswers = 0;
            tripQuizPanel.SetActive(true);
            tripQuizPanel.transform.SetAsLastSibling();
            ShowTripQuestion();
        }

        // Fills the card with the current question
        private void ShowTripQuestion()
        {
            TripQuestion question = tripQuestions[tripQuestionIndex];
            tripQuizAnswered = false;
            tripQuizProgressText.text = "QUESTION " + (tripQuestionIndex + 1) + " OF " + tripQuestions.Count;
            tripQuizQuestionText.text = question.question;
            tripQuizFeedbackText.text = "";
            tripQuizNextButton.SetActive(false);
            for (int i = 0; i < tripQuizOptions.Count; i++)
            {
                bool used = i < question.options.Count; // some questions have only 2 answers
                tripQuizOptions[i].gameObject.SetActive(used);
                if (!used) continue;
                tripQuizOptionLabels[i].text = question.options[i];
                tripQuizOptions[i].interactable = true;
                tripQuizOptions[i].GetComponent<Image>().color = Primary;
            }
            Speech.Speak(question.question, Speech.InfoTag);
        }

        // An answer was tapped: colour the answers, give coins for a right one, and offer the next question
        private void AnswerTripQuestion(int choice)
        {
            if (tripQuizAnswered || tripQuestions == null) return; // only the first tap counts
            tripQuizAnswered = true;
            TripQuestion question = tripQuestions[tripQuestionIndex];
            bool right = choice == question.correctIndex;

            for (int i = 0; i < question.options.Count; i++)
            {
                tripQuizOptions[i].interactable = false;
                Color color = i == question.correctIndex ? Success : i == choice ? Danger : WithAlpha(CardMuted, 0.5f);
                tripQuizOptions[i].GetComponent<Image>().color = color;
            }
            // A disabled button greys itself out: keep the answer colours bright instead
            foreach (Button option in tripQuizOptions)
            {
                ColorBlock colors = option.colors;
                colors.disabledColor = Color.white;
                option.colors = colors;
            }

            if (right)
            {
                tripRightAnswers++;
                Shop.AddCoins(TripQuizCoinsPerAnswer);
                Shop.Save();
                IndiaProgress.AddCount(Badges.QuizCounter, 1); // towards the QUIZ STAR badge
                GameAudio.Play(Sfx.CityChime);
                tripQuizFeedbackText.color = Success;
                tripQuizFeedbackText.text = "Right!  +" + TripQuizCoinsPerAnswer + " coins\n" + question.explanation;
                Speech.Speak("Right! " + question.explanation, Speech.InfoTag);
            }
            else
            {
                GameAudio.Play(Sfx.Denied);
                tripQuizFeedbackText.color = Danger;
                tripQuizFeedbackText.text = "Not quite!\n" + question.explanation;
                Speech.Speak("Not quite! " + question.explanation, Speech.InfoTag);
            }

            bool last = tripQuestionIndex >= tripQuestions.Count - 1;
            tripQuizNextLabel.text = last ? "SEE MY SCORE" : "NEXT";
            tripQuizNextButton.SetActive(true);
        }

        // NEXT: the next question, then the score, then back to the game over screen
        private void NextTripQuestion()
        {
            if (tripQuestions == null) return;
            if (!tripQuizAnswered)
            {
                // The score is showing: DONE closes the quiz
                tripQuizPanel.SetActive(false);
                return;
            }
            tripQuestionIndex++;
            if (tripQuestionIndex < tripQuestions.Count)
            {
                ShowTripQuestion();
                return;
            }
            ShowTripQuizScore();
        }

        // The last card: how many were right and the coins won
        private void ShowTripQuizScore()
        {
            tripQuizAnswered = false; // the next tap on the button closes the quiz
            foreach (Button option in tripQuizOptions) option.gameObject.SetActive(false);
            tripQuizProgressText.text = "";
            int total = tripQuestions.Count;
            tripQuizQuestionText.text = tripRightAnswers == total ? "PERFECT!  " + tripRightAnswers + " OF " + total + " RIGHT"
                : tripRightAnswers + " OF " + total + " RIGHT";
            int coins = tripRightAnswers * TripQuizCoinsPerAnswer;
            tripQuizFeedbackText.color = Dark;
            tripQuizFeedbackText.text = coins > 0 ? "You won " + coins + " coins!\nEverything you learned is in MY INDIA → LEARNED."
                : "Keep exploring! Everything you learned is in MY INDIA → LEARNED.";
            tripQuizNextLabel.text = "DONE";
            Speech.Speak("You got " + tripRightAnswers + " of " + total + " right!", Speech.InfoTag);
        }
    }
}
