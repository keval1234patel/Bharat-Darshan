using UnityEngine;

namespace InfiniteRoad.Audio
{
    // Every short sound effect the game can play
    public enum Sfx
    {
        Jump,        // a rising "whoop" when the runner takes off
        Land,        // a soft thud on landing
        Slide,       // a scraping swoosh when sliding
        Lane,        // a small whoosh when changing lane
        Coin,        // the bright "ding" of a coin
        Point,       // a soft bell for +1 point (jumped over or slid under an obstacle)
        Stumble,     // a "bonk" when bumping something from the side
        Crash,       // the crash
        Shield,      // a shimmer when the shield saves the runner
        Warning,     // an auto-rickshaw style "paa-paa" horn when a sudden obstacle is coming
        CityChime,   // a happy plucked arpeggio for "WELCOME TO <city>"
        FamousChime, // a softer chime for a famous place card
        RoadChosen,  // a whoosh and two notes when a road is chosen at a split
        Click,       // a tiny tick for every button
        Buy,         // coins pouring out when something is bought
        Denied,      // a low "uh-uh" when there are not enough coins
        GameOver,    // a "disappointed" sad-trombone tune when the runner crashes ("wah-wah-wah-waaah")
        Go,          // a short rising tune when a run starts or continues
        River,       // flowing, bubbling water while crossing a river bridge (about 10 seconds)
        // The animals' own calls, heard as the runner passes them (the game sounds go quieter meanwhile)
        AnimalCow,       // a long, low "moo"
        AnimalPeacock,   // the peacock's loud "may-awe" cry
        AnimalCamel,     // a grumbly camel groan
        AnimalElephant,  // the elephant's trumpet
        AnimalDeer,      // a deer's hoarse bark
        AnimalMonkey,    // a monkey's loud "whoop"
        AnimalYak,       // the yak's deep grunts
        AnimalRhino,     // the rhino's snorts
        AnimalTiger      // the tiger's deep, rumbling roar (when a tiger flies in for a tiger reserve or zoo)
    }

    // The three kinds of engine sound for vehicles on the road
    public enum VehicleVoice
    {
        Auto,   // two-stroke auto-rickshaw: a rattly "putt-putt"
        Tempo,  // diesel goods carrier: a slow, heavy "chug-chug"
        Bike    // 100 cc motorbike: a quicker, smoother buzz
    }

    // SoundEffects builds every effect, engine loop and horn with SoundSynth.
    // The notes are tuned to the music (D pentatonic) so effects never clash with it.
    public static class SoundEffects
    {
        // Loudest sample of a finished effect
        private const float EffectPeak = 0.9f;

        // Length of one engine loop (seconds). Whole numbers of puffs fit in it, so it loops seamlessly.
        private const float EngineLoopSeconds = 1f;

        // Frequencies of notes used by the effects (Hz), from the D major pentatonic scale
        private const float D4 = 293.66f, Fs4 = 369.99f, A4 = 440f, B4 = 493.88f;
        private const float D5 = 587.33f, Fs5 = 739.99f, A5 = 880f, B5 = 987.77f;
        private const float D6 = 1174.66f, E6 = 1318.51f, Fs6 = 1479.98f, A6 = 1760f;

        // Sound recipes (harmonic loudness lists)
        private static readonly float[] Pure = { 1f };
        private static readonly float[] Soft = { 1f, 0.3f, 0.1f };
        private static readonly float[] Pluck = { 1f, 0.5f, 0.3f, 0.18f, 0.1f };
        private static readonly float[] Square = { 1f, 0f, 0.33f, 0f, 0.2f, 0f, 0.14f };       // odd harmonics: buzzy
        private static readonly float[] Horn = { 1f, 0.35f, 0.45f, 0.2f, 0.25f, 0.1f, 0.12f };  // brassy, a little nasal
        private static readonly float[] BellRatios = { 1f, 2f, 2.76f, 5.4f };
        private static readonly float[] BellAmplitudes = { 1f, 0.4f, 0.25f, 0.1f };
        private static readonly float[] MetalRatios = { 1f, 2.76f, 5.73f };
        private static readonly float[] MetalAmplitudes = { 1f, 0.6f, 0.3f };

        // How loud each effect plays (0..1), so rare effects stand out and frequent ones stay gentle
        public static float Volume(Sfx sfx)
        {
            switch (sfx)
            {
                case Sfx.Land: return 0.35f;
                case Sfx.Lane: return 0.3f;
                case Sfx.Click: return 0.45f;
                case Sfx.Slide: return 0.5f;
                case Sfx.Coin: return 0.32f;    // softer: coins come often, so a quieter ding is less tiring
                case Sfx.Point: return 0.5f;
                case Sfx.Crash: return 0.9f;
                case Sfx.Denied: return 0.4f;   // a buzzy sound: kept soft so it never feels like a telling-off
                case Sfx.River: return 0.9f;    // the game's music and engines go quieter, so the water is clearly heard
                case Sfx.AnimalPeacock: return 0.45f; // a high call carries well: softer than the others
                case Sfx.AnimalMonkey: return 0.4f;   // the monkey recording is a busy, noisy whoop: kept softest
                case Sfx.AnimalCow:
                case Sfx.AnimalCamel:
                case Sfx.AnimalElephant:
                case Sfx.AnimalDeer:
                case Sfx.AnimalYak:
                case Sfx.AnimalRhino:
                case Sfx.AnimalTiger: return 0.7f; // the animal is the star for a moment (the rest goes quieter), but never loud
                default: return 0.65f;
            }
        }

        // The folder in Resources that holds the real animal recordings (public-domain / CC0 sounds,
        // each cut to its best 1-2 seconds and set to the same loudness)
        private const string RecordingsFolder = "AnimalCalls/";

        // The Resources path of an effect's real recording, or null when the effect is always built.
        // The built animal calls below stay as a fallback in case a recording is missing.
        public static string RecordingPath(Sfx sfx)
        {
            switch (sfx)
            {
                case Sfx.AnimalCow: return RecordingsFolder + "cow";
                case Sfx.AnimalPeacock: return RecordingsFolder + "peacock";
                case Sfx.AnimalCamel: return RecordingsFolder + "camel";
                case Sfx.AnimalElephant: return RecordingsFolder + "elephant";
                case Sfx.AnimalDeer: return RecordingsFolder + "deer";
                case Sfx.AnimalMonkey: return RecordingsFolder + "monkey";
                case Sfx.AnimalYak: return RecordingsFolder + "yak";
                case Sfx.AnimalRhino: return RecordingsFolder + "rhino";
                case Sfx.AnimalTiger: return RecordingsFolder + "tiger";
                default: return null;
            }
        }

        // Builds the samples of one effect
        public static float[] Build(Sfx sfx)
        {
            System.Random random = new System.Random((int)sfx + 11); // fixed seed: the same sound every time
            float[] sound;
            switch (sfx)
            {
                case Sfx.Jump:
                    sound = SoundSynth.NewBuffer(0.2f);
                    SoundSynth.AddSweep(sound, 0f, 330f, 760f, 0.6f, 0.18f, Soft);
                    break;

                case Sfx.Land:
                    sound = SoundSynth.NewBuffer(0.15f);
                    SoundSynth.AddSweep(sound, 0f, 120f, 55f, 0.8f, 0.12f, Pure, 2f);
                    SoundSynth.AddNoise(sound, 0f, 0.06f, 0.5f, 60f, 0.1f, 0f, random);
                    break;

                case Sfx.Slide:
                    sound = SoundSynth.NewBuffer(0.4f);
                    SoundSynth.AddWhoosh(sound, 0f, 0.38f, 1f, 0.7f, 0.12f, random);
                    break;

                case Sfx.Lane:
                    sound = SoundSynth.NewBuffer(0.16f);
                    SoundSynth.AddWhoosh(sound, 0f, 0.14f, 1f, 0.25f, 0.5f, random);
                    break;

                case Sfx.Coin:
                    // Two quick bright notes, like a coin on a counter
                    sound = SoundSynth.NewBuffer(0.35f);
                    SoundSynth.AddTone(sound, 0f, B5, 0.5f, 0.08f, 6f, Soft);
                    SoundSynth.AddTone(sound, 0.06f, E6, 0.6f, 0.28f, 10f, Soft);
                    break;

                case Sfx.Point:
                    sound = SoundSynth.NewBuffer(0.4f);
                    SoundSynth.AddBell(sound, 0f, A5, 0.6f, 0.38f, 9f, BellRatios, BellAmplitudes);
                    break;

                case Sfx.Stumble:
                    sound = SoundSynth.NewBuffer(0.2f);
                    SoundSynth.AddSweep(sound, 0f, 220f, 140f, 0.6f, 0.16f, Square, 2f);
                    SoundSynth.AddNoise(sound, 0f, 0.03f, 0.5f, 150f, 0.5f, 0f, random);
                    break;

                case Sfx.Crash:
                    sound = SoundSynth.NewBuffer(0.8f);
                    SoundSynth.AddNoise(sound, 0f, 0.6f, 0.9f, 7f, 0.35f, 0f, random, 0.001f);   // the bang
                    SoundSynth.AddSweep(sound, 0f, 95f, 38f, 0.9f, 0.45f, Soft, 1.5f);           // the thump
                    SoundSynth.AddBell(sound, 0.01f, 410f, 0.3f, 0.5f, 10f, MetalRatios, MetalAmplitudes); // metal clang
                    SoundSynth.AddBell(sound, 0.05f, 1130f, 0.18f, 0.4f, 14f, MetalRatios, MetalAmplitudes);
                    break;

                case Sfx.Shield:
                    // A quick sparkle of high bells going up
                    sound = SoundSynth.NewBuffer(0.8f);
                    float[] sparkle = { D6, Fs6, A6, D6 * 2f };
                    for (int i = 0; i < sparkle.Length; i++)
                    {
                        SoundSynth.AddBell(sound, i * 0.045f, sparkle[i], 0.35f, 0.6f, 6f, BellRatios, BellAmplitudes);
                    }
                    SoundSynth.AddWhoosh(sound, 0f, 0.4f, 0.4f, 0.4f, 0.9f, random);
                    break;

                case Sfx.Warning:
                    // "Paa-paa!": two short honks of a two-tone horn
                    sound = SoundSynth.NewBuffer(0.45f);
                    AddHonk(sound, 0f, 0.14f, 415f, 495f);
                    AddHonk(sound, 0.21f, 0.16f, 415f, 495f);
                    break;

                case Sfx.CityChime:
                    // Sa-Ga-Pa-high Sa, plucked, the last note ringing on, plus a small cymbal
                    sound = SoundSynth.NewBuffer(1.4f);
                    AddArpeggio(sound, new[] { D5, Fs5, A5, D6 }, 0.085f, 0.45f, 1.2f, 3f);
                    SoundSynth.AddBell(sound, 0.255f, 2400f, 0.08f, 1f, 5f, BellRatios, BellAmplitudes);
                    break;

                case Sfx.FamousChime:
                    // A slower, softer phrase: Pa-Dha-high Sa
                    sound = SoundSynth.NewBuffer(1.3f);
                    AddArpeggio(sound, new[] { A4, B4, D5 }, 0.14f, 0.4f, 1.1f, 3f);
                    SoundSynth.AddBell(sound, 0.28f, D6, 0.12f, 1f, 4f, BellRatios, BellAmplitudes);
                    break;

                case Sfx.RoadChosen:
                    sound = SoundSynth.NewBuffer(0.8f);
                    SoundSynth.AddWhoosh(sound, 0f, 0.45f, 0.6f, 0.15f, 0.6f, random);
                    AddArpeggio(sound, new[] { A5, D6 }, 0.12f, 0.35f, 0.6f, 5f);
                    break;

                case Sfx.Click:
                    sound = SoundSynth.NewBuffer(0.05f);
                    SoundSynth.AddPartial(sound, 0f, 1800f, 0.6f, 0.04f, 120f, 0.0005f, false);
                    SoundSynth.AddNoise(sound, 0f, 0.01f, 0.3f, 400f, 0.6f, 0.5f, random, 0.0005f);
                    break;

                case Sfx.Buy:
                    // Five coin dings going up, then a bright bell
                    sound = SoundSynth.NewBuffer(0.9f);
                    float[] pour = { B5, D6, E6, Fs6, A6 };
                    for (int i = 0; i < pour.Length; i++)
                    {
                        SoundSynth.AddTone(sound, i * 0.05f, pour[i], 0.35f, 0.2f, 14f, Soft);
                    }
                    SoundSynth.AddBell(sound, 0.27f, D6, 0.4f, 0.6f, 6f, BellRatios, BellAmplitudes);
                    break;

                case Sfx.Denied:
                    sound = SoundSynth.NewBuffer(0.35f);
                    SoundSynth.AddTone(sound, 0f, 220f, 0.4f, 0.12f, 4f, Square);
                    SoundSynth.AddTone(sound, 0.15f, 185f, 0.4f, 0.16f, 4f, Square);
                    break;

                case Sfx.GameOver:
                    // The classic "disappointed" sad trombone: three short notes stepping down, then a long
                    // drooping, wobbling last note. Funny-sad, never scary (the game is for kids).
                    sound = SoundSynth.NewBuffer(2.4f);
                    float[] sadNotes = { 392f, 370f, 349.23f };   // G4, F#4, F4
                    const float sadNoteSeconds = 0.36f;            // each short note
                    const float sadGap = 0.42f;                    // from one note to the next
                    for (int i = 0; i < sadNotes.Length; i++)
                    {
                        SoundSynth.AddVibratoTone(sound, i * sadGap, sadNotes[i], 0.5f, sadNoteSeconds, Horn, 0.012f, 5f, 0.07f, 0.12f, 0.985f);
                    }
                    // The long last note: E4, wobbling more and drooping down
                    SoundSynth.AddVibratoTone(sound, sadNotes.Length * sadGap, 329.63f, 0.55f, 1.1f, Horn, 0.03f, 6f, 0.08f, 0.5f, 0.94f);
                    break;

                case Sfx.River:
                    sound = BuildRiver(random);
                    break;

                // ----- The animals -----
                // Every call is a VOICE (SoundSynth.AddVoice): a buzzing throat shaped by the mouth's resonances,
                // with breath and natural unsteadiness. The old calls were plain sliding tones, which players
                // heard as electronic beeps ("tiu tiu") and a siren. Pitches and vowels follow the real animals.
                //   Voice(start Hz, peak Hz, end Hz, where the peak is 0..1, mouth resonance 1 and 2 (Hz),
                //         breathiness, unsteadiness, growl speed (Hz), growl strength, swell-in s, die-away s)

                case Sfx.AnimalCow:
                    // "Mmmooo": one long, low call on an "ooo" vowel that lifts a little, then sinks as it fades
                    sound = SoundSynth.NewBuffer(1.6f);
                    SoundSynth.AddVoice(sound, 0f, 1.45f, 0.9f, Voice(108f, 126f, 96f, 0.25f, 380f, 800f, 0.12f, 0.02f, 0f, 0f, 0.18f, 0.5f), random);
                    break;

                case Sfx.AnimalPeacock:
                    // A gentle "mee-aaw" twice, the second one quieter like an echo. Kept soft on purpose: the old
                    // loud, raspy call with a big leap in pitch sounded like a siren to players.
                    sound = SoundSynth.NewBuffer(1.5f);
                    SoundSynth.AddVoice(sound, 0f, 0.55f, 0.8f, Voice(600f, 780f, 620f, 0.35f, 850f, 1700f, 0.2f, 0.02f, 0f, 0f, 0.07f, 0.25f), random);
                    SoundSynth.AddVoice(sound, 0.75f, 0.55f, 0.5f, Voice(580f, 740f, 600f, 0.35f, 850f, 1700f, 0.22f, 0.02f, 0f, 0f, 0.07f, 0.25f), random);
                    break;

                case Sfx.AnimalCamel:
                    // A long gargling groan: low, rough and breathy
                    sound = SoundSynth.NewBuffer(1.25f);
                    SoundSynth.AddVoice(sound, 0f, 1.2f, 0.9f, Voice(95f, 110f, 80f, 0.3f, 550f, 1100f, 0.35f, 0.06f, 22f, 0.6f, 0.1f, 0.4f), random);
                    break;

                case Sfx.AnimalElephant:
                    // The trumpet: a rush of air, then a bright, brassy blast that rises and holds
                    sound = SoundSynth.NewBuffer(1.4f);
                    SoundSynth.AddNoise(sound, 0f, 0.5f, 0.25f, 4f, 0.6f, 0.3f, random, 0.03f);
                    SoundSynth.AddVoice(sound, 0.05f, 1.2f, 0.85f, Voice(420f, 760f, 600f, 0.2f, 1300f, 2700f, 0.25f, 0.03f, 60f, 0.2f, 0.04f, 0.45f), random);
                    break;

                case Sfx.AnimalDeer:
                    // The chital's alarm: two short, hoarse "aow!" barks (breathy, not a clean whistle)
                    sound = SoundSynth.NewBuffer(1f);
                    for (int bark = 0; bark < 2; bark++)
                    {
                        SoundSynth.AddVoice(sound, bark * 0.55f, 0.22f, 0.85f, Voice(700f, 760f, 480f, 0.15f, 900f, 1600f, 0.45f, 0.04f, 0f, 0f, 0.01f, 0.15f), random);
                    }
                    break;

                case Sfx.AnimalMonkey:
                    // "Whoop-whoop-whoop-whoop": hooting calls on an "ooo", each rising, each a little higher
                    sound = SoundSynth.NewBuffer(1.15f);
                    for (int hoot = 0; hoot < 4; hoot++)
                    {
                        float low = 260f + hoot * 25f;
                        SoundSynth.AddVoice(sound, hoot * 0.26f, 0.22f, 0.8f, Voice(low, low * 1.6f, low * 1.5f, 0.7f, 500f, 950f, 0.2f, 0.03f, 0f, 0f, 0.03f, 0.1f), random);
                    }
                    break;

                case Sfx.AnimalYak:
                    // Two deep, rough grunts
                    sound = SoundSynth.NewBuffer(1.1f);
                    for (int grunt = 0; grunt < 2; grunt++)
                    {
                        SoundSynth.AddVoice(sound, grunt * 0.5f, 0.38f, 0.9f, Voice(82f, 90f, 70f, 0.2f, 420f, 900f, 0.45f, 0.08f, 18f, 0.5f, 0.03f, 0.2f), random);
                    }
                    break;

                case Sfx.AnimalRhino:
                    // Two heavy snorts: a puff of air through the nose with a low, breathy grunt under it
                    sound = SoundSynth.NewBuffer(1.1f);
                    for (int snort = 0; snort < 2; snort++)
                    {
                        float at = snort * 0.45f;
                        SoundSynth.AddNoise(sound, at, 0.35f, 0.9f, 7f, 0.18f, 0.15f, random, 0.01f);
                        SoundSynth.AddVoice(sound, at, 0.3f, 0.6f, Voice(120f, 120f, 70f, 0.1f, 350f, 800f, 0.7f, 0.05f, 0f, 0f, 0.01f, 0.2f), random);
                    }
                    break;

                case Sfx.AnimalTiger:
                    // A roar that is friendly rather than scary: a deep, rough "aaar" that swells and falls
                    sound = SoundSynth.NewBuffer(1.6f);
                    SoundSynth.AddVoice(sound, 0f, 1.5f, 0.9f, Voice(120f, 165f, 85f, 0.3f, 600f, 1150f, 0.4f, 0.06f, 28f, 0.55f, 0.2f, 0.6f), random);
                    break;

                default: // Sfx.Go
                    sound = SoundSynth.NewBuffer(0.8f);
                    AddArpeggio(sound, new[] { D5, Fs5, A5 }, 0.07f, 0.4f, 0.6f, 5f);
                    break;
            }

            SoundSynth.Normalize(sound, EffectPeak);
            return sound;
        }

        // ---------- River water ----------
        private const float RiverSeconds = 10f;        // about as long as a bridge takes to cross
        private const float RiverFadeInSeconds = 1f;   // swells in as the bridge starts
        private const float RiverFadeOutSeconds = 2f;  // dies away after the bridge
        private const int RiverBubbles = 80;           // little "blub" sounds over the whole length

        // Flowing water: a deep steady rush, a brighter splashy layer, and little rising "blub" bubbles,
        // fading in and out so it never starts or stops suddenly
        private static float[] BuildRiver(System.Random random)
        {
            float[] sound = SoundSynth.NewBuffer(RiverSeconds);
            SoundSynth.AddNoise(sound, 0f, RiverSeconds, 0.9f, 0f, 0.06f, 0f, random);    // the deep rush of the current
            SoundSynth.AddNoise(sound, 0f, RiverSeconds, 0.35f, 0f, 0.45f, 0.35f, random); // splashing over stones
            for (int i = 0; i < RiverBubbles; i++)
            {
                float start = (float)random.NextDouble() * (RiverSeconds - 0.2f);
                float pitch = 300f + (float)random.NextDouble() * 500f;
                SoundSynth.AddSweep(sound, start, pitch, pitch * 1.9f, 0.18f, 0.045f + (float)random.NextDouble() * 0.04f, Pure);
            }

            // Fade in and out (the rush also gently rises and falls, like moving water)
            int fadeIn = SoundSynth.ToSamples(RiverFadeInSeconds);
            int fadeOut = SoundSynth.ToSamples(RiverFadeOutSeconds);
            for (int n = 0; n < sound.Length; n++)
            {
                float shape = Mathf.Min(1f, (float)n / fadeIn) * Mathf.Min(1f, (float)(sound.Length - n) / fadeOut);
                float swell = 0.85f + 0.15f * Mathf.Sin(n * 2f * Mathf.PI / SoundSynth.SampleRate * 0.6f);
                sound[n] *= shape * swell;
            }
            return sound;
        }

        // Builds a 1-second engine loop for a vehicle. An engine sound is a fast row of "puffs"
        // (one per firing of the cylinder); the puff rate and colour decide what kind of vehicle it sounds like.
        public static float[] BuildEngine(VehicleVoice voice)
        {
            System.Random random = new System.Random(100 + (int)voice);
            float[] loop = SoundSynth.NewBuffer(EngineLoopSeconds);

            // The recipe of each engine
            int puffsPerSecond;   // firing rate (a whole number, so the loop is seamless)
            float puffHz;         // the low tone of each puff
            float puffDecay;      // how quickly a puff dies (bigger = tighter, "tuk")
            float noiseAmount;    // how much hiss/air is in each puff
            float rattleAmount;   // loose metal rattling (autos rattle a lot!)
            float knockAmount;    // the sharp diesel "knock"
            switch (voice)
            {
                case VehicleVoice.Tempo:
                    puffsPerSecond = 16; puffHz = 55f; puffDecay = 28f; noiseAmount = 0.5f; rattleAmount = 0.15f; knockAmount = 0.35f;
                    break;
                case VehicleVoice.Bike:
                    puffsPerSecond = 38; puffHz = 110f; puffDecay = 55f; noiseAmount = 0.25f; rattleAmount = 0.03f; knockAmount = 0f;
                    break;
                default: // Auto
                    puffsPerSecond = 25; puffHz = 78f; puffDecay = 40f; noiseAmount = 0.45f; rattleAmount = 0.3f; knockAmount = 0f;
                    break;
            }

            float puffSpacing = EngineLoopSeconds / puffsPerSecond;
            float[] puffHarmonics = { 1f, 0.6f, 0.4f, 0.3f, 0.15f };
            for (int i = 0; i < puffsPerSecond; i++)
            {
                // Real engines are a little uneven: small changes in timing and strength
                float time = i * puffSpacing + (float)(random.NextDouble() - 0.5) * puffSpacing * 0.12f;
                float strength = 0.75f + (float)random.NextDouble() * 0.25f;

                SoundSynth.AddTone(loop, time, puffHz, 0.5f * strength, puffSpacing * 2f, puffDecay, puffHarmonics, 0.8f, 0.002f, true);
                SoundSynth.AddNoise(loop, time, puffSpacing * 1.5f, noiseAmount * strength, puffDecay * 1.2f, 0.12f, 0f, random, 0.001f, true);
                if (knockAmount > 0f)
                {
                    SoundSynth.AddPartial(loop, time, 1700f, knockAmount * strength * 0.3f, 0.02f, 250f, 0.0005f, true);
                }
            }

            // Rattles: little random metal taps all through the loop
            int rattles = Mathf.RoundToInt(rattleAmount * 160f);
            for (int i = 0; i < rattles; i++)
            {
                float time = (float)random.NextDouble() * EngineLoopSeconds;
                SoundSynth.AddNoise(loop, time, 0.012f, rattleAmount * (float)random.NextDouble(), 300f, 0.7f, 0.6f, random, 0.0005f, true);
            }

            SoundSynth.Normalize(loop, EffectPeak);
            return loop;
        }

        // Packs the numbers of one animal call into a VoiceShape (see SoundSynth.AddVoice for what each one does)
        private static SoundSynth.VoiceShape Voice(float startHz, float peakHz, float endHz, float peakAt,
            float formant1Hz, float formant2Hz, float breathiness, float jitter, float growlHz, float growlDepth,
            float attackSeconds, float releaseSeconds)
        {
            return new SoundSynth.VoiceShape
            {
                startHz = startHz, peakHz = peakHz, endHz = endHz, peakAt = peakAt,
                formant1Hz = formant1Hz, formant2Hz = formant2Hz,
                breathiness = breathiness, jitter = jitter, growlHz = growlHz, growlDepth = growlDepth,
                attackSeconds = attackSeconds, releaseSeconds = releaseSeconds
            };
        }

        // Builds a vehicle's horn: autos and tempos go "paa-paa", bikes go a higher "peep-peep"
        public static float[] BuildHorn(VehicleVoice voice)
        {
            float[] horn = SoundSynth.NewBuffer(0.5f);
            if (voice == VehicleVoice.Bike)
            {
                AddHonk(horn, 0f, 0.1f, 560f, 700f);
                AddHonk(horn, 0.16f, 0.12f, 560f, 700f);
            }
            else
            {
                AddHonk(horn, 0f, 0.15f, 415f, 495f);
                AddHonk(horn, 0.22f, 0.18f, 415f, 495f);
            }
            SoundSynth.Normalize(horn, EffectPeak);
            return horn;
        }

        // One honk of a two-tone horn (two steady, slightly clashing notes, which is what horns really do)
        private static void AddHonk(float[] sound, float start, float length, float lowHz, float highHz)
        {
            SoundSynth.AddTone(sound, start, lowHz, 0.5f, length, 0f, Horn, 0f, 0.01f);
            SoundSynth.AddTone(sound, start, highHz, 0.4f, length, 0f, Horn, 0f, 0.01f);
        }

        // Plucks notes one after another; the last note rings longer
        private static void AddArpeggio(float[] sound, float[] notes, float gap, float gain, float lastRing, float decay)
        {
            for (int i = 0; i < notes.Length; i++)
            {
                bool last = i == notes.Length - 1;
                SoundSynth.AddTone(sound, i * gap, notes[i], gain, last ? lastRing : gap * 3f, decay, Pluck, 0.8f, 0.003f);
            }
        }
    }
}
