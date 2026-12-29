using UnityEngine;

namespace InfiniteRoad.Audio
{
    // SoundSynth: small "sound painting" helpers. Like the textures and meshes of this game, every sound
    // is made by code instead of being loaded from a file. A sound is a list of numbers (samples)
    // between -1 and 1; these helpers ADD shapes into such a list:
    //  - tones made of harmonics (plucked strings, bells, horns)
    //  - frequency sweeps (a rising "whoop" for a jump)
    //  - filtered noise (whooshes, thuds, engine puffs)
    // "wrap" means a sound that runs past the end continues at the start: used for loops
    // (music, engines) so they repeat without a click.
    public static class SoundSynth
    {
        // Samples per second. 22,050 is plenty for game sounds and keeps memory small on phones.
        public const int SampleRate = 22050;

        // The short fade at the end of every tone, so it never stops with a click (seconds)
        private const float ReleaseSeconds = 0.012f;

        // Envelopes below this level are silent enough to stop computing
        private const float SilentLevel = 0.0005f;

        // Highest frequency allowed, a little under half the sample rate (higher ones would sound wrong)
        private const float MaxFrequency = SampleRate * 0.45f;

        // Makes an empty sound of the given length
        public static float[] NewBuffer(float seconds)
        {
            return new float[Mathf.Max(1, Mathf.CeilToInt(seconds * SampleRate))];
        }

        // Converts seconds to a number of samples
        public static int ToSamples(float seconds)
        {
            return Mathf.RoundToInt(seconds * SampleRate);
        }

        // Adds a tone made of harmonics: harmonics[0] is the loudness of the base note, harmonics[1] of
        // twice its frequency, and so on. decayPerSecond makes it fade like a plucked string (0 = steady,
        // like a horn); higher harmonics fade faster by "harmonicDecayGrowth", which sounds natural.
        public static void AddTone(float[] buffer, float startSeconds, float frequency, float gain, float durationSeconds,
            float decayPerSecond, float[] harmonics, float harmonicDecayGrowth = 0.6f, float attackSeconds = 0.004f, bool wrap = false)
        {
            for (int h = 0; h < harmonics.Length; h++)
            {
                float partialDecay = decayPerSecond * (1f + harmonicDecayGrowth * h);
                AddPartial(buffer, startSeconds, frequency * (h + 1), gain * harmonics[h], durationSeconds, partialDecay, attackSeconds, wrap);
            }
        }

        // Adds a bell or metal sound: partials at any frequency ratios (not only whole numbers)
        public static void AddBell(float[] buffer, float startSeconds, float frequency, float gain, float durationSeconds,
            float decayPerSecond, float[] ratios, float[] amplitudes, bool wrap = false)
        {
            for (int i = 0; i < ratios.Length && i < amplitudes.Length; i++)
            {
                // Higher partials of a bell ring shorter
                AddPartial(buffer, startSeconds, frequency * ratios[i], gain * amplitudes[i], durationSeconds,
                    decayPerSecond * (1f + 0.5f * i), 0.002f, wrap);
            }
        }

        // Adds one pure sine wave with a fade-in, an exponential fade-out and a click-free end.
        // It uses a fast "rotating" sine (two multiplications per sample) so long music builds quickly.
        public static void AddPartial(float[] buffer, float startSeconds, float frequency, float amplitude, float durationSeconds,
            float decayPerSecond, float attackSeconds, bool wrap)
        {
            if (frequency <= 0f || frequency >= MaxFrequency || amplitude == 0f) return; // inaudible or invalid

            int start = ToSamples(startSeconds);
            int length = ToSamples(durationSeconds);
            int attack = Mathf.Max(1, ToSamples(attackSeconds));
            int release = Mathf.Min(length / 2, ToSamples(ReleaseSeconds));

            // Sine recursion: y[n] = 2cos(w) * y[n-1] - y[n-2], started so the wave begins at zero
            double step = 2.0 * Mathf.PI * frequency / SampleRate;
            double factor = 2.0 * System.Math.Cos(step);
            double previous = System.Math.Sin(-step);
            double beforePrevious = System.Math.Sin(-2.0 * step);

            float envelope = 1f;
            float envelopeStep = Mathf.Exp(-decayPerSecond / SampleRate); // multiply every sample = exponential fade

            for (int n = 0; n < length; n++)
            {
                double value = factor * previous - beforePrevious;
                beforePrevious = previous;
                previous = value;

                float shape = envelope;
                if (n < attack) shape *= (float)n / attack;                         // soft start
                if (n > length - release) shape *= (float)(length - n) / release;   // soft end
                Write(buffer, start + n, (float)value * shape * amplitude, wrap);

                envelope *= envelopeStep;
                if (envelope < SilentLevel) break; // faded out: nothing more to hear
            }
        }

        // Adds a tone whose pitch slides from one frequency to another (exponentially, which sounds even).
        // fadePower shapes the fade-out: 1 = straight line, 2 = fades faster at first.
        public static void AddSweep(float[] buffer, float startSeconds, float fromHz, float toHz, float gain, float durationSeconds,
            float[] harmonics, float fadePower = 1.5f, float attackSeconds = 0.005f)
        {
            int start = ToSamples(startSeconds);
            int length = Mathf.Max(1, ToSamples(durationSeconds));
            int attack = Mathf.Max(1, ToSamples(attackSeconds));
            double phase = 0.0; // how far through the wave we are (in cycles)

            for (int n = 0; n < length; n++)
            {
                float t = (float)n / length;                                    // 0 at the start, 1 at the end
                float frequency = fromHz * Mathf.Pow(toHz / fromHz, t);        // exponential slide
                phase += frequency / SampleRate;

                float sample = 0f;
                for (int h = 0; h < harmonics.Length; h++)
                {
                    if (frequency * (h + 1) >= MaxFrequency) break;
                    sample += harmonics[h] * Mathf.Sin((float)(2.0 * System.Math.PI * phase * (h + 1)));
                }

                float shape = Mathf.Pow(1f - t, fadePower);
                if (n < attack) shape *= (float)n / attack;
                Write(buffer, start + n, sample * shape * gain, false);
            }
        }

        // Adds a held, wobbling note (vibrato), like a trombone or a voice: it swells in over attackSeconds,
        // wobbles in pitch by vibratoDepth (0.02 = 2 %) vibratoHz times a second, and fades out over its last fadeSeconds.
        // bendTo slides the pitch during the note (1 = no slide, 0.97 = droops 3 % by the end: sounds sad).
        public static void AddVibratoTone(float[] buffer, float startSeconds, float frequency, float gain, float durationSeconds,
            float[] harmonics, float vibratoDepth, float vibratoHz, float attackSeconds, float fadeSeconds, float bendTo = 1f)
        {
            int start = ToSamples(startSeconds);
            int length = Mathf.Max(1, ToSamples(durationSeconds));
            int attack = Mathf.Max(1, ToSamples(attackSeconds));
            int fade = Mathf.Clamp(ToSamples(fadeSeconds), 1, length);
            double phase = 0.0; // how far through the wave we are (in cycles)

            for (int n = 0; n < length; n++)
            {
                float t = (float)n / SampleRate;
                float progress = (float)n / length;
                float wobble = 1f + vibratoDepth * Mathf.Sin(2f * Mathf.PI * vibratoHz * t);
                float bend = Mathf.Lerp(1f, bendTo, progress);
                float current = frequency * wobble * bend;
                phase += current / SampleRate;

                float sample = 0f;
                for (int h = 0; h < harmonics.Length; h++)
                {
                    if (current * (h + 1) >= MaxFrequency) break;
                    sample += harmonics[h] * Mathf.Sin((float)(2.0 * System.Math.PI * phase * (h + 1)));
                }

                float shape = 1f;
                if (n < attack) shape *= (float)n / attack;                  // swell in ("wah")
                if (n > length - fade) shape *= (float)(length - n) / fade;  // die away
                Write(buffer, start + n, sample * shape * gain, false);
            }
        }

        // Adds noise (a hiss) shaped by filters:
        //  - lowpass 0..1: small values keep only the low rumble, 1 keeps everything
        //  - highpass 0..1: removes rumble below roughly that much of the lowpass (0 = keep the rumble)
        // decayPerSecond fades it out (a thud or a puff); attackSeconds fades it in.
        public static void AddNoise(float[] buffer, float startSeconds, float durationSeconds, float gain, float decayPerSecond,
            float lowpass, float highpass, System.Random random, float attackSeconds = 0.002f, bool wrap = false)
        {
            int start = ToSamples(startSeconds);
            int length = ToSamples(durationSeconds);
            int attack = Mathf.Max(1, ToSamples(attackSeconds));
            int release = Mathf.Min(length / 2, ToSamples(ReleaseSeconds));
            float envelope = 1f;
            float envelopeStep = Mathf.Exp(-decayPerSecond / SampleRate);
            float low = 0f;      // the low-passed signal
            float rumble = 0f;   // an even slower copy, removed again for the high-pass

            for (int n = 0; n < length; n++)
            {
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += lowpass * (white - low);
                rumble += highpass * lowpass * (low - rumble);
                float filtered = highpass > 0f ? low - rumble : low;

                float shape = envelope;
                if (n < attack) shape *= (float)n / attack;
                if (n > length - release) shape *= (float)(length - n) / release;
                Write(buffer, start + n, filtered * shape * gain, wrap);

                envelope *= envelopeStep;
                if (envelope < SilentLevel) break;
            }
        }

        // Adds a "whoosh": noise that swells up and dies away while its brightness slides
        // from one lowpass value to another (bright to dull sounds like something passing by)
        public static void AddWhoosh(float[] buffer, float startSeconds, float durationSeconds, float gain,
            float fromLowpass, float toLowpass, System.Random random)
        {
            int start = ToSamples(startSeconds);
            int length = Mathf.Max(1, ToSamples(durationSeconds));
            float low = 0f;

            for (int n = 0; n < length; n++)
            {
                float t = (float)n / length;
                float lowpass = Mathf.Lerp(fromLowpass, toLowpass, t);
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low += lowpass * (white - low);
                float swell = Mathf.Sin(t * Mathf.PI); // rises and falls smoothly
                Write(buffer, start + n, low * swell * gain, false);
            }
        }

        // Scales the whole sound so its loudest sample reaches "peak" (keeps every sound at a known level)
        public static void Normalize(float[] buffer, float peak)
        {
            float loudest = 0f;
            for (int i = 0; i < buffer.Length; i++) loudest = Mathf.Max(loudest, Mathf.Abs(buffer[i]));
            if (loudest < 1e-6f) return; // silent: nothing to scale

            float scale = peak / loudest;
            for (int i = 0; i < buffer.Length; i++) buffer[i] *= scale;
        }

        // Turns the numbers into a Unity AudioClip (must be called on the main thread)
        public static AudioClip ToClip(string clipName, float[] buffer)
        {
            AudioClip clip = AudioClip.Create(clipName, buffer.Length, 1, SampleRate, false);
            clip.SetData(buffer, 0);
            return clip;
        }

        // ------------------------------------------------------------------
        // Animal voices
        // ------------------------------------------------------------------

        // How an animal's call is shaped. A real call is made like a voice: the throat buzzes (a pitch with
        // MANY harmonics), the mouth and nose make some of those harmonics loud ("formants", which give the
        // vowel: "ooo", "aaa", "eee"), and there is always some breath and some unsteadiness in it.
        // Plain sine tones with none of this sound like electronic beeps ("tiu tiu"), which is why calls use this.
        public struct VoiceShape
        {
            public float startHz;      // pitch at the start of the call
            public float peakHz;       // pitch at its highest (or lowest) point
            public float endHz;        // pitch at the end
            public float peakAt;       // where in the call (0..1) the peak pitch comes
            public float formant1Hz;   // the first mouth resonance (low = "ooo", high = "aaa")
            public float formant2Hz;   // the second mouth resonance (low = "ooo", high = "eee")
            public float breathiness;  // 0 = a clean voice, 1 = mostly breath (a snort or a hiss)
            public float jitter;       // natural pitch unsteadiness (0.02 = 2 %): real throats are never steady
            public float growlHz;      // speed of a rough "rrr" in the voice (0 = none)
            public float growlDepth;   // strength of that roughness (0..1)
            public float attackSeconds;  // how long the call takes to swell in
            public float releaseSeconds; // how long it takes to die away at the end
        }

        // Width of each mouth resonance (Hz): narrow sounds whistly, wide sounds natural
        private const float FormantWidthHz = 260f;

        // How loud harmonics far from both resonances still are (so the voice never turns into a pure whistle)
        private const float FormantFloor = 0.06f;

        // At most this many harmonics are added (enough for a rich voice, cheap enough to build on a phone)
        private const int VoiceHarmonics = 28;

        // How fast the natural pitch unsteadiness drifts (per second): slow, like a real voice
        private const float JitterDriftRate = 9f;

        // The breath's brightness (0..1 for a one-pole filter): softer than plain hiss
        private const float BreathBrightness = 0.35f;

        // Adds one animal call shaped by a VoiceShape (see above), "durationSeconds" long
        public static void AddVoice(float[] buffer, float startSeconds, float durationSeconds, float gain, VoiceShape voice, System.Random random)
        {
            int start = ToSamples(startSeconds);
            int length = Mathf.Max(1, ToSamples(durationSeconds));
            int attack = Mathf.Max(1, ToSamples(voice.attackSeconds));
            int release = Mathf.Clamp(ToSamples(voice.releaseSeconds), 1, length);
            double phase = 0.0;         // how far through the throat's wave we are (in cycles)
            float drift = 0f;           // the slowly wandering pitch unsteadiness
            float driftTarget = 0f;     // where the unsteadiness is wandering to
            float breath = 0f;          // the softened breath noise
            float driftStep = JitterDriftRate / SampleRate;

            for (int n = 0; n < length; n++)
            {
                float t = (float)n / length; // 0 at the start of the call, 1 at the end

                // The pitch: start -> peak -> end, sliding smoothly (eased) between them
                float pitch;
                if (t < voice.peakAt)
                {
                    float u = voice.peakAt > 0f ? t / voice.peakAt : 1f;
                    pitch = Mathf.Lerp(voice.startHz, voice.peakHz, u * u * (3f - 2f * u));
                }
                else
                {
                    float u = voice.peakAt < 1f ? (t - voice.peakAt) / (1f - voice.peakAt) : 1f;
                    pitch = Mathf.Lerp(voice.peakHz, voice.endHz, u * u * (3f - 2f * u));
                }

                // Natural unsteadiness: every so often pick a new random target and drift towards it
                if (random.NextDouble() < driftStep) driftTarget = (float)(random.NextDouble() * 2.0 - 1.0);
                drift += (driftTarget - drift) * 0.0015f;
                pitch *= 1f + voice.jitter * drift;
                phase += pitch / SampleRate;

                // The throat's buzz, with each harmonic made louder or softer by the mouth's resonances
                float sample = 0f;
                for (int h = 1; h <= VoiceHarmonics; h++)
                {
                    float frequency = pitch * h;
                    if (frequency >= MaxFrequency) break;
                    float near1 = (frequency - voice.formant1Hz) / FormantWidthHz;
                    float near2 = (frequency - voice.formant2Hz) / FormantWidthHz;
                    float loudness = 1f / (1f + near1 * near1) + 0.7f / (1f + near2 * near2) + FormantFloor;
                    sample += loudness / h * Mathf.Sin((float)(2.0 * System.Math.PI * phase * h)) * 2f;
                }

                // Breath: soft noise mixed in
                breath += BreathBrightness * ((float)(random.NextDouble() * 2.0 - 1.0) - breath);
                sample = sample * (1f - voice.breathiness) + breath * voice.breathiness * 2.5f;

                // Growl: a fast, rough wobble in loudness ("rrr")
                if (voice.growlHz > 0f)
                {
                    float growl = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * voice.growlHz * n / SampleRate);
                    sample *= 1f - voice.growlDepth * growl;
                }

                // Swell in, and die away smoothly
                float shape = 1f;
                if (n < attack) shape *= (float)n / attack;
                if (n > length - release) shape *= (float)(length - n) / release;
                Write(buffer, start + n, sample * shape * gain, false);
            }
        }

        // Adds one sample at a position; loops round to the start when "wrap" is on, otherwise ignores the overflow
        private static void Write(float[] buffer, int position, float value, bool wrap)
        {
            if (wrap) position = ((position % buffer.Length) + buffer.Length) % buffer.Length;
            else if (position < 0 || position >= buffer.Length) return;
            buffer[position] += value;
        }
    }
}
