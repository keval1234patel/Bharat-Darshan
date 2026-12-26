using UnityEngine;

namespace InfiniteRoad.Audio
{
    // MusicComposer writes the background music: an original, upbeat electronic running track
    // (140 beats per minute, the energy of endless-runner games) that loops without a seam.
    // It is "played" by code into a list of samples:
    //  - drums : a punchy kick on every beat, a clap on beats 2 and 4, hi-hats in between
    //  - bass  : bouncing octave bass on every half beat, "pumping" with the kick
    //  - pad   : soft held chords underneath
    //  - arp   : quick sparkling chord notes (an arpeggio)
    //  - lead  : the catchy tune, in two parts: a melody and a short repeating "hook"
    // The chords are the classic happy pop progression C - G - Am - F, one per bar.
    // Song shape (16 bars): 4 bars groove, 8 bars melody, 4 bars hook with a drum roll back to the start.
    // Only plain C# maths is used, so it can be built on a background thread while the game starts.
    public static class MusicComposer
    {
        // Speed of the music in beats per minute
        private const float BeatsPerMinute = 140f;

        // Each step of the patterns is a quarter of a beat (a sixteenth note)
        private const float StepSeconds = 60f / BeatsPerMinute / 4f;
        private const int StepsPerBeat = 4;
        private const int StepsPerBar = 16;
        private const int BarCount = 16;

        // Where the song's parts begin (in bars)
        private const int MelodyStartBar = 4;
        private const int HookStartBar = 12;

        // A rest in a tune (no new note)
        private const int R = -1;

        // The four chords, one per bar, repeating: C, G, Am, F.
        // Bass roots and three chord notes, as MIDI note numbers (60 = middle C).
        private static readonly int[] BassRoots = { 48, 43, 45, 41 };
        private static readonly int[][] ChordNotes =
        {
            new[] { 60, 64, 67 },   // C
            new[] { 59, 62, 67 },   // G (with B at the bottom, so the chords move smoothly)
            new[] { 57, 60, 64 },   // Am
            new[] { 57, 60, 65 },   // F (with A at the bottom)
        };

        // The melody: 8 bars, one number per half beat (MIDI notes, R = rest)
        private static readonly int[][] MelodyBars =
        {
            new[] { 76, R, 79, R, 84, R, 79, 76 },
            new[] { 74, R, 79, R, 83, R, 81, 79 },
            new[] { 84, R, 83, 81, 76, R, 81, R },
            new[] { 81, 79, 77, R, 72, R, 77, 79 },
            new[] { 76, R, 79, R, 84, R, 86, 88 },
            new[] { 86, R, 83, R, 79, R, 81, 83 },
            new[] { 84, R, 88, R, 86, 84, 83, 81 },
            new[] { 81, R, 79, R, 77, 76, 74, R },
        };

        // The hook: 4 bars of a short, punchy repeating riff
        private static readonly int[][] HookBars =
        {
            new[] { 84, 84, R, 79, R, 81, R, 79 },
            new[] { 83, 83, R, 79, R, 81, R, 79 },
            new[] { 84, 84, R, 81, R, 83, R, 84 },
            new[] { 81, R, 79, R, 77, R, 76, R },
        };

        // Loudness of each part in the mix (before the final level is set)
        private const float KickGain = 0.9f;
        private const float ClapGain = 0.45f;
        private const float HatGain = 0.16f;
        private const float BassGain = 0.32f;
        private const float PadGain = 0.05f;
        private const float ArpGain = 0.07f;
        private const float LeadGain = 0.2f;

        // "Pumping": right after each kick the bass, pad and arp dip by this much and swell back
        private const float PumpDepth = 0.55f;
        private const float PumpAttackSeconds = 0.01f;   // how fast they dip (fast, but not a click)
        private const float PumpReleaseSeconds = 0.09f;  // how fast they come back

        // Loudest sample of the finished music (leaves a little headroom)
        private const float MusicPeak = 0.9f;

        // Sound recipes (harmonic loudness lists)
        private static readonly float[] Saw = { 1f, 0.55f, 0.4f, 0.3f, 0.22f, 0.16f, 0.12f };   // bright, buzzy lead
        private static readonly float[] BassSaw = { 1f, 0.5f, 0.33f, 0.25f, 0.2f, 0.16f };
        private static readonly float[] PadTone = { 1f, 0.4f, 0.2f, 0.1f };
        private static readonly float[] SquareTone = { 1f, 0f, 0.33f, 0f, 0.2f };              // hollow, for the arp
        private static readonly float[] PureTone = { 1f };

        // Length of the whole loop in seconds
        public static float LoopSeconds => BarCount * StepsPerBar * StepSeconds;

        // Builds the whole music loop and returns its samples
        public static float[] Compose()
        {
            float[] drums = SoundSynth.NewBuffer(LoopSeconds);
            float[] bed = SoundSynth.NewBuffer(LoopSeconds);    // bass, pad, arp: these "pump" with the kick
            float[] lead = SoundSynth.NewBuffer(LoopSeconds);
            System.Random random = new System.Random(140);       // fixed seed: the same music every time

            AddDrums(drums, random);
            AddBass(bed);
            AddPad(bed);
            AddArp(bed);
            AddLead(lead);
            ApplyPump(bed);

            // Mix the three parts together
            for (int i = 0; i < drums.Length; i++) drums[i] += bed[i] + lead[i];
            SoundSynth.Normalize(drums, MusicPeak);
            return drums;
        }

        // Kick on every beat, clap on beats 2 and 4, hi-hats on the off-beats (and every sixteenth in the hook),
        // and a clap roll at the very end that leads back into the start
        private static void AddDrums(float[] music, System.Random random)
        {
            for (int bar = 0; bar < BarCount; bar++)
            {
                bool hook = bar >= HookStartBar;
                bool lastBar = bar == BarCount - 1;
                for (int step = 0; step < StepsPerBar; step++)
                {
                    float time = StepTime(bar, step);
                    bool onBeat = step % StepsPerBeat == 0;
                    bool offBeat = step % StepsPerBeat == 2;
                    bool clapBeat = step == 4 || step == 12;
                    bool rollStep = lastBar && step >= 12; // the roll: four claps in the last beat

                    if (onBeat) AddKick(music, time, random);
                    if (clapBeat || rollStep) AddClap(music, time, rollStep && !clapBeat ? 0.6f : 1f, random);
                    if (offBeat) AddHat(music, time, 1f, random);
                    else if (hook && !onBeat) AddHat(music, time, 0.45f, random); // busier hats in the hook
                }
            }
        }

        // A punchy kick drum: a deep tone that drops quickly in pitch, plus a tiny click at the front
        private static void AddKick(float[] music, float time, System.Random random)
        {
            SoundSynth.AddSweep(music, time, 150f, 48f, KickGain, 0.24f, PureTone, 1.2f, 0.001f);
            SoundSynth.AddNoise(music, time, 0.006f, KickGain * 0.3f, 300f, 0.6f, 0f, random, 0.0005f, true);
        }

        // A hand clap: three quick bursts of noise (several hands), a short tail and a little drum body
        private static void AddClap(float[] music, float time, float loudness, System.Random random)
        {
            float gain = ClapGain * loudness;
            const float burstGap = 0.009f; // seconds between the bursts
            for (int i = 0; i < 3; i++)
            {
                SoundSynth.AddNoise(music, time + i * burstGap, 0.02f, gain * 0.8f, 180f, 0.55f, 0.5f, random, 0.0005f, true);
            }
            SoundSynth.AddNoise(music, time + 3 * burstGap, 0.16f, gain, 22f, 0.5f, 0.5f, random, 0.001f, true);
            SoundSynth.AddPartial(music, time, 190f, gain * 0.35f, 0.12f, 30f, 0.001f, true);
        }

        // A closed hi-hat: a very short, bright "ts"
        private static void AddHat(float[] music, float time, float loudness, System.Random random)
        {
            SoundSynth.AddNoise(music, time, 0.05f, HatGain * loudness, 70f, 1f, 0.9f, random, 0.0005f, true);
        }

        // Octave bass: the chord's root on every half beat, jumping up an octave on the off-beats
        private static void AddBass(float[] bed)
        {
            const float noteSeconds = 0.2f;
            const float noteDecay = 6f;
            for (int bar = 0; bar < BarCount; bar++)
            {
                int root = BassRoots[bar % BassRoots.Length];
                for (int step = 0; step < StepsPerBar; step += 2)
                {
                    bool high = step % StepsPerBeat == 2;
                    SoundSynth.AddTone(bed, StepTime(bar, step), MidiToHz(root + (high ? 12 : 0)), BassGain,
                        noteSeconds, noteDecay, BassSaw, 0.7f, 0.003f, true);
                }
            }
        }

        // Soft held chords: each chord note twice, very slightly out of tune with itself, for a wide, warm sound
        private static void AddPad(float[] bed)
        {
            const float pairDetune = 1.004f;
            float barSeconds = StepsPerBar * StepSeconds;
            for (int bar = 0; bar < BarCount; bar++)
            {
                foreach (int note in ChordNotes[bar % ChordNotes.Length])
                {
                    float frequency = MidiToHz(note);
                    SoundSynth.AddTone(bed, StepTime(bar, 0), frequency, PadGain, barSeconds, 0.4f, PadTone, 0.5f, 0.08f, true);
                    SoundSynth.AddTone(bed, StepTime(bar, 0), frequency * pairDetune, PadGain, barSeconds, 0.4f, PadTone, 0.5f, 0.08f, true);
                }
            }
        }

        // The arpeggio: the chord's notes one after another, every sixteenth, an octave up (sparkly)
        private static void AddArp(float[] bed)
        {
            const float noteSeconds = 0.12f;
            const float noteDecay = 18f;
            for (int bar = 0; bar < BarCount; bar++)
            {
                int[] chord = ChordNotes[bar % ChordNotes.Length];
                int[] pattern = { chord[0], chord[1], chord[2], chord[0] + 12 }; // up the chord and to the octave
                for (int step = 0; step < StepsPerBar; step++)
                {
                    int note = pattern[step % pattern.Length] + 12;
                    SoundSynth.AddTone(bed, StepTime(bar, step), MidiToHz(note), ArpGain, noteSeconds, noteDecay, SquareTone, 0.5f, 0.002f, true);
                }
            }
        }

        // The lead tune: the melody (bars 4-11) and the hook (bars 12-15). Each note is a bright buzzy tone,
        // doubled slightly out of tune (wider) with a soft octave above (brighter).
        private static void AddLead(float[] lead)
        {
            for (int i = 0; i < MelodyBars.Length; i++) AddLeadBar(lead, MelodyStartBar + i, MelodyBars[i]);
            for (int i = 0; i < HookBars.Length; i++) AddLeadBar(lead, HookStartBar + i, HookBars[i]);
        }

        // Plays one bar of the lead tune (8 half-beat slots). A note lasts until the next one (at most 1.5 beats).
        private static void AddLeadBar(float[] lead, int bar, int[] notes)
        {
            const int stepsPerSlot = 2;          // a slot is half a beat = 2 sixteenths
            const int longestSlots = 3;          // the longest a note may last
            const float gapSeconds = 0.02f;      // a tiny gap between notes, so repeated notes are heard as two
            const float pairDetune = 1.006f;

            for (int slot = 0; slot < notes.Length; slot++)
            {
                if (notes[slot] == R) continue;

                // How long until the next note (or the end of the bar)
                int length = 1;
                while (slot + length < notes.Length && notes[slot + length] == R && length < longestSlots) length++;
                float seconds = length * stepsPerSlot * StepSeconds - gapSeconds;

                float time = StepTime(bar, slot * stepsPerSlot);
                float frequency = MidiToHz(notes[slot]);
                SoundSynth.AddTone(lead, time, frequency, LeadGain, seconds, 2.5f, Saw, 0.5f, 0.005f, true);
                SoundSynth.AddTone(lead, time, frequency * pairDetune, LeadGain * 0.6f, seconds, 2.5f, Saw, 0.5f, 0.005f, true);
                SoundSynth.AddPartial(lead, time, frequency * 2f, LeadGain * 0.15f, seconds, 3f, 0.005f, true);
            }
        }

        // Makes the bass, pad and arp dip right after every kick and swell back: the "pumping" dance-music feel
        private static void ApplyPump(float[] bed)
        {
            float beatSeconds = StepsPerBeat * StepSeconds;
            for (int i = 0; i < bed.Length; i++)
            {
                float sinceBeat = (i / (float)SoundSynth.SampleRate) % beatSeconds;
                float dip = sinceBeat < PumpAttackSeconds
                    ? sinceBeat / PumpAttackSeconds                                        // dipping down quickly
                    : Mathf.Exp(-(sinceBeat - PumpAttackSeconds) / PumpReleaseSeconds);   // coming back up
                bed[i] *= 1f - PumpDepth * dip;
            }
        }

        // The time (seconds from the start of the loop) of a step in a bar
        private static float StepTime(int bar, int step)
        {
            return (bar * StepsPerBar + step) * StepSeconds;
        }

        // Converts a MIDI note number to a frequency in Hz (69 = A4 = 440 Hz)
        private static float MidiToHz(int note)
        {
            return 440f * Mathf.Pow(2f, (note - 69) / 12f);
        }
    }
}
