using System;
using System.Collections.Generic;

namespace InfiniteRoad.Core
{
    // One question of the end-of-trip quiz
    public class TripQuestion
    {
        public string question;        // e.g. "Which place is famous for the Hawa Mahal?"
        public List<string> options;   // 2 or 3 answers, already mixed up
        public int correctIndex;       // which option is right
        public string explanation;     // shown after answering, e.g. "Hawa Mahal is in Jaipur."
    }

    // TripQuiz makes the questions of the end-of-trip quiz.
    // Every question, and every wrong answer, comes only from the cards the player saw on THIS trip
    // (LearnedFacts.ThisTrip): nothing from places the player has not been to.
    public static class TripQuiz
    {
        // How many questions a quiz has at most, and how many answers each question offers at most
        public const int MaxQuestions = 3;
        private const int MaxOptions = 3;

        // A wrong answer must exist: a question with only the right answer is not asked
        private const int MinOptions = 2;

        // Makes up to MaxQuestions questions from this trip's cards (an empty list when the trip taught too little)
        //   random - decides which questions are picked and the order of the answers
        public static List<TripQuestion> Make(IReadOnlyList<LearnedFact> trip, Random random)
        {
            List<TripQuestion> picked = new List<TripQuestion>();
            if (trip == null || trip.Count == 0) return picked;

            // Every fact gives one candidate question (if a wrong answer can be found for it on this trip)
            List<TripQuestion> candidates = new List<TripQuestion>();
            List<LearnedKind> candidateKinds = new List<LearnedKind>();
            foreach (LearnedFact fact in trip)
            {
                TripQuestion question = QuestionFor(fact, trip, random);
                if (question == null) continue;
                candidates.Add(question);
                candidateKinds.Add(fact.kind);
            }
            if (candidates.Count == 0) return picked;

            // Mix them up, then take one of each kind first (a word, a person, a place ...) for variety
            List<int> order = new List<int>();
            for (int i = 0; i < candidates.Count; i++) order.Add(i);
            Shuffle(order, random);
            HashSet<LearnedKind> kindsUsed = new HashSet<LearnedKind>();
            HashSet<int> used = new HashSet<int>();
            foreach (int i in order)
            {
                if (picked.Count >= MaxQuestions) break;
                if (!kindsUsed.Add(candidateKinds[i])) continue;
                picked.Add(candidates[i]);
                used.Add(i);
            }
            foreach (int i in order)
            {
                if (picked.Count >= MaxQuestions) break;
                if (used.Contains(i)) continue;
                picked.Add(candidates[i]);
            }
            return picked;
        }

        // The question for one fact, or null when this trip has no wrong answer to offer for it
        private static TripQuestion QuestionFor(LearnedFact fact, IReadOnlyList<LearnedFact> trip, Random random)
        {
            switch (fact.kind)
            {
                case LearnedKind.Famous:
                    // Half the time "which place?", otherwise "what is this place famous for?"
                    if (random.Next(2) == 0)
                    {
                        return Build("Which place is famous for " + fact.title + "?", fact.place,
                            OtherValues(trip, fact, f => f.kind == LearnedKind.Famous || f.kind == LearnedKind.Person, f => f.place),
                            fact.title + " is in " + fact.place + ".", random)
                            ?? Build("What is " + fact.place + " famous for?", fact.title,
                                OtherValues(trip, fact, f => f.kind == LearnedKind.Famous && !Same(f.place, fact.place), f => f.title),
                                fact.place + " is famous for " + fact.title + ".", random);
                    }
                    return Build("What is " + fact.place + " famous for?", fact.title,
                        OtherValues(trip, fact, f => f.kind == LearnedKind.Famous && !Same(f.place, fact.place), f => f.title),
                        fact.place + " is famous for " + fact.title + ".", random)
                        ?? Build("Which place is famous for " + fact.title + "?", fact.place,
                            OtherValues(trip, fact, f => f.kind == LearnedKind.Famous || f.kind == LearnedKind.Person, f => f.place),
                            fact.title + " is in " + fact.place + ".", random);

                case LearnedKind.Place:
                    return Build("In which state did you pass " + fact.title + "?", fact.state,
                        OtherValues(trip, fact, f => !string.IsNullOrEmpty(f.state), f => f.state),
                        fact.title + " is in " + fact.state + ".", random);

                case LearnedKind.Person:
                    return Build("Who was born in " + fact.place + "?", fact.title,
                        OtherValues(trip, fact, f => f.kind == LearnedKind.Person, f => f.title),
                        fact.title + " was born in " + fact.place + ".", random)
                        ?? Build("Where was " + fact.title + " born?", fact.place,
                            OtherValues(trip, fact, f => f.kind == LearnedKind.Famous || f.kind == LearnedKind.Person, f => f.place),
                            fact.title + " was born in " + fact.place + ".", random);

                case LearnedKind.Word:
                    return Build("What does \"" + fact.title + "\" mean in " + fact.place + "?", fact.fact,
                        OtherValues(trip, fact, f => f.kind == LearnedKind.Word, f => f.fact),
                        "In " + fact.place + ", \"" + fact.title + "\" means " + fact.fact + ".", random)
                        ?? Build("Which language is the word \"" + fact.title + "\" from?", fact.place,
                            OtherValues(trip, fact, f => f.kind == LearnedKind.Word, f => f.place),
                            "\"" + fact.title + "\" is a " + fact.place + " word.", random);

                default:
                    return null;
            }
        }

        // The different values (place names, titles ...) of the other facts of this trip that pass a test,
        // leaving out anything equal to the right answer's own value
        private static List<string> OtherValues(IReadOnlyList<LearnedFact> trip, LearnedFact self,
            Func<LearnedFact, bool> include, Func<LearnedFact, string> value)
        {
            string own = value(self);
            List<string> values = new List<string>();
            foreach (LearnedFact other in trip)
            {
                if (other == self || !include(other)) continue;
                string candidate = value(other);
                if (string.IsNullOrEmpty(candidate) || Same(candidate, own)) continue;
                bool already = false;
                foreach (string v in values) if (Same(v, candidate)) { already = true; break; }
                if (!already) values.Add(candidate);
            }
            return values;
        }

        // A question with the right answer and up to two wrong ones, mixed up; null when there is no wrong answer
        private static TripQuestion Build(string question, string answer, List<string> wrongAnswers, string explanation, Random random)
        {
            if (string.IsNullOrEmpty(answer) || wrongAnswers.Count + 1 < MinOptions) return null;
            Shuffle(wrongAnswers, random);
            List<string> options = new List<string> { answer };
            for (int i = 0; i < wrongAnswers.Count && options.Count < MaxOptions; i++) options.Add(wrongAnswers[i]);
            Shuffle(options, random);
            return new TripQuestion
            {
                question = question,
                options = options,
                correctIndex = options.IndexOf(answer),
                explanation = explanation
            };
        }

        // True when two texts are the same, ignoring upper/lower case
        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        // Mixes a list into a random order
        private static void Shuffle<T>(List<T> list, Random random)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
