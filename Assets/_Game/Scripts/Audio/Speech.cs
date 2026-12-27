using System;
using System.Collections.Generic;
using UnityEngine;

namespace InfiniteRoad.Audio
{
    // Speech reads the game's facts aloud with the phone's own text-to-speech voice (Android's TextToSpeech),
    // so children who cannot read well yet still hear about each city, river, animal and treasure.
    //  - No sound files and no internet: Android's built-in voice is used (Indian English when the phone has it)
    //  - Sentences wait in a queue and are said one after another: a new card never cuts off the one being read
    //  - Each sentence can carry a tag (the card it belongs to): swiping that card away skips just its sentences
    //  - While the voice talks, GameAudio turns the music and effects down (IsSpeaking)
    //  - The VOICE switch (GameAudio.VoiceOn) turns it off
    //  - In the editor and on other platforms it does nothing
    public static class Speech
    {
        // Tags for the cards that speak (so a swiped card's sentences can be skipped)
        public const string CityTag = "city";
        public const string StateTag = "state";
        public const string InfoTag = "info";   // famous places, rivers, treasures, animals
        public const string QuizTag = "quiz";

        // Android's TextToSpeech constants
        private const int QueueFlush = 0;        // TextToSpeech.QUEUE_FLUSH: say this now (our own queue decides the order)
        private const int InitSuccess = 0;       // TextToSpeech.SUCCESS

        // A little slower than normal, easier for children to follow (1 = normal speed)
        private const float SpeechRate = 0.92f;

        // The voice's language: English as spoken in India (falls back to the phone's default English)
        private const string LanguageCode = "en";
        private const string CountryCode = "IN";

        // An id for each sentence (Android asks for one)
        private const string UtteranceId = "bharat_darshan";

        // Queue limits: a sentence that waited longer than this is no longer about what is on screen (seconds),
        // and at most this many sentences wait (the oldest is dropped)
        private const float MaxWaitSeconds = 40f;
        private const int MaxQueued = 5;

        // The engine needs a moment before it reports "speaking" after being asked (seconds)
        private const float StartGraceSeconds = 0.6f;

        // How often to ask the engine whether it is still speaking (seconds; asking costs a little)
        private const float PollSeconds = 0.15f;

        // One sentence waiting to be said
        private struct Line
        {
            public string text;     // what to say
            public string tag;      // the card it belongs to (may be null)
            public float askedAt;   // when it was asked for (real time)
        }

        private static readonly List<Line> queue = new List<Line>(); // waiting sentences, oldest first
        private static string currentTag;                           // tag of the sentence being said now
        private static bool talking;                                // true while a sentence is being said
        private static float spokeAt = -100f;                        // when the current sentence was started
        private static float nextPollAt;                             // when to ask the engine again

#if UNITY_ANDROID && !UNITY_EDITOR
        private static AndroidJavaObject textToSpeech;  // Android's speech engine (null until created)
        private static volatile bool ready;             // true once the engine has started and has a language
        private static volatile bool failed;            // true if the phone has no working speech engine
        private static bool starting;                   // true while the engine is being created
#endif

        // True while the voice is talking (GameAudio lowers the game's sound meanwhile)
        public static bool IsSpeaking => talking;

        // Puts a sentence in the queue (if the VOICE switch is on). It is said after the ones before it.
        //   tag - the card it belongs to (CityTag, StateTag, InfoTag, QuizTag), so swiping the card can skip it
        public static void Speak(string text, string tag = null)
        {
            if (!GameAudio.VoiceOn || string.IsNullOrEmpty(text)) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (failed) return;
            foreach (Line waiting in queue) if (waiting.text == text) return; // already waiting
            if (queue.Count >= MaxQueued) queue.RemoveAt(0);
            queue.Add(new Line { text = text, tag = tag, askedAt = Time.unscaledTime });
            if (!ready) StartEngine(); // said once the engine is ready
#endif
        }

        // Skips the sentences of one card (it was swiped away): stops it if it is being said, drops it if waiting
        public static void Skip(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return;
            queue.RemoveAll(line => line.tag == tag);
            if (talking && currentTag == tag) StopEngine();
        }

        // Stops speaking and forgets everything waiting (pause, end of the trip, voice switched off)
        public static void Stop()
        {
            queue.Clear();
            StopEngine();
        }

        // Starts the speech engine early (at start-up), so the first card is spoken without delay
        public static void Prepare()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (GameAudio.VoiceOn && !ready && !failed) StartEngine();
#endif
        }

        // Called every frame by GameAudio: notices when a sentence has finished and starts the next one
        public static void Tick()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!ready || failed) return;
            float now = Time.unscaledTime;
            if (talking)
            {
                if (now < spokeAt + StartGraceSeconds || now < nextPollAt) return;
                nextPollAt = now + PollSeconds;
                if (EngineSpeaking()) return;
                talking = false; // finished
                currentTag = null;
            }

            // Next sentence, skipping any that waited too long
            while (queue.Count > 0)
            {
                Line line = queue[0];
                queue.RemoveAt(0);
                if (now - line.askedAt > MaxWaitSeconds) continue;
                SayNow(line);
                return;
            }
#endif
        }

        // Stops the engine's current sentence (the queue is left as it is)
        private static void StopEngine()
        {
            talking = false;
            currentTag = null;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!ready) return;
            try
            {
                textToSpeech.Call<int>("stop");
            }
            catch (Exception error)
            {
                Debug.LogWarning("Bharat Darshan: could not stop speaking: " + error.Message);
            }
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Hands one sentence to the engine
        private static void SayNow(Line line)
        {
            try
            {
                textToSpeech.Call<int>("speak", line.text, QueueFlush, null, UtteranceId);
                talking = true;
                currentTag = line.tag;
                spokeAt = Time.unscaledTime;
                nextPollAt = spokeAt + StartGraceSeconds;
            }
            catch (Exception error)
            {
                // The engine stopped working (it was updated or removed): give up quietly
                failed = true;
                Debug.LogWarning("Bharat Darshan: could not speak: " + error.Message);
            }
        }

        // Asks the engine whether it is still talking
        private static bool EngineSpeaking()
        {
            try
            {
                return textToSpeech.Call<bool>("isSpeaking");
            }
            catch (Exception error)
            {
                Debug.LogWarning("Bharat Darshan: could not ask the voice: " + error.Message);
                return false;
            }
        }

        // Creates Android's TextToSpeech on the app's main (UI) thread; it calls back onInit when it is ready
        private static void StartEngine()
        {
            if (starting || ready || failed) return;
            starting = true;
            try
            {
                AndroidJavaObject activity = new AndroidJavaClass("com.unity3d.player.UnityPlayer").GetStatic<AndroidJavaObject>("currentActivity");
                activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                {
                    try
                    {
                        textToSpeech = new AndroidJavaObject("android.speech.tts.TextToSpeech", activity, new InitListener());
                    }
                    catch (Exception error)
                    {
                        // No speech engine on this phone
                        failed = true;
                        Debug.LogWarning("Bharat Darshan: no text-to-speech on this phone: " + error.Message);
                    }
                }));
            }
            catch (Exception error)
            {
                failed = true;
                Debug.LogWarning("Bharat Darshan: could not start text-to-speech: " + error.Message);
            }
        }

        // Android calls onInit when the speech engine has started (or failed to)
        private class InitListener : AndroidJavaProxy
        {
            public InitListener() : base("android.speech.tts.TextToSpeech$OnInitListener") { }

            // status is TextToSpeech.SUCCESS (0) when the engine is ready. The queue is started by Tick (main thread).
            public void onInit(int status)
            {
                starting = false;
                if (status != InitSuccess || textToSpeech == null)
                {
                    failed = true;
                    Debug.LogWarning("Bharat Darshan: text-to-speech did not start (status " + status + ").");
                    return;
                }
                try
                {
                    // Indian English if the phone has it; if not, the phone keeps its default voice
                    using (AndroidJavaObject locale = new AndroidJavaObject("java.util.Locale", LanguageCode, CountryCode))
                    {
                        textToSpeech.Call<int>("setLanguage", locale);
                    }
                    textToSpeech.Call<int>("setSpeechRate", SpeechRate);
                    ready = true;
                }
                catch (Exception error)
                {
                    failed = true;
                    Debug.LogWarning("Bharat Darshan: could not set up text-to-speech: " + error.Message);
                }
            }
        }
#endif
    }
}
