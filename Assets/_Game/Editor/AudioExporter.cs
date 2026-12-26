using System;
using System.Diagnostics;
using System.IO;
using InfiniteRoad.Audio;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace InfiniteRoad.EditorTools
{
    // AudioExporter saves the game's code-made music and sounds as .wav files in Previews/Audio,
    // so they can be listened to on the PC (and checked) without running the game.
    public static class AudioExporter
    {
        // Where the files go (next to the screenshot previews)
        private const string AudioFolder = "Previews/Audio";

        // Menu item: Bharat Darshan > Export Sounds
        [MenuItem("Bharat Darshan/Export Sounds (wav)")]
        public static void ExportMenu()
        {
            ExportAll();
        }

        // Batch-mode entry point (used by the build scripts); exits Unity with 0 on success, 1 on error
        public static void ExportFromCommandLine()
        {
            try
            {
                ExportAll();
                EditorApplication.Exit(0);
            }
            catch (Exception error)
            {
                // Something failed while building or saving a sound: report it and fail the batch run
                Debug.LogError("Bharat Darshan: sound export failed: " + error);
                EditorApplication.Exit(1);
            }
        }

        // Builds and saves every sound, and logs how long the music took to compose and how loud each sound is
        private static void ExportAll()
        {
            Directory.CreateDirectory(AudioFolder);

            Stopwatch timer = Stopwatch.StartNew();
            float[] music = MusicComposer.Compose();
            timer.Stop();
            Save("music", music);
            Debug.Log("Bharat Darshan: music composed in " + timer.ElapsedMilliseconds + " ms, " + MusicComposer.LoopSeconds.ToString("0.0") + " s long");

            foreach (Sfx sfx in Enum.GetValues(typeof(Sfx))) Save("sfx_" + sfx, SoundEffects.Build(sfx));
            foreach (VehicleVoice voice in Enum.GetValues(typeof(VehicleVoice)))
            {
                Save("engine_" + voice, SoundEffects.BuildEngine(voice));
                Save("horn_" + voice, SoundEffects.BuildHorn(voice));
            }
            Debug.Log("Bharat Darshan: sounds exported to " + Path.GetFullPath(AudioFolder));
        }

        // Saves samples as a 16-bit mono .wav file and logs its peak and average loudness
        private static void Save(string fileName, float[] samples)
        {
            float peak = 0f;
            double sumOfSquares = 0.0;
            foreach (float sample in samples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
                sumOfSquares += sample * sample;
            }
            float rms = (float)Math.Sqrt(sumOfSquares / Math.Max(1, samples.Length));
            bool broken = float.IsNaN(peak) || float.IsNaN(rms);
            Debug.Log("Bharat Darshan: sound " + fileName + " " + (samples.Length / (float)SoundSynth.SampleRate).ToString("0.00") +
                " s, peak " + peak.ToString("0.00") + ", rms " + rms.ToString("0.000") + (broken ? "  BROKEN (NaN)" : ""));

            using (BinaryWriter writer = new BinaryWriter(File.Create(Path.Combine(AudioFolder, fileName + ".wav"))))
            {
                const int bytesPerSample = 2; // 16-bit
                int dataBytes = samples.Length * bytesPerSample;

                // The standard WAV header
                writer.Write(new[] { 'R', 'I', 'F', 'F' });
                writer.Write(36 + dataBytes);
                writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
                writer.Write(16);                                   // size of the format block
                writer.Write((short)1);                             // plain PCM
                writer.Write((short)1);                             // mono
                writer.Write(SoundSynth.SampleRate);
                writer.Write(SoundSynth.SampleRate * bytesPerSample); // bytes per second
                writer.Write((short)bytesPerSample);
                writer.Write((short)16);                            // bits per sample
                writer.Write(new[] { 'd', 'a', 't', 'a' });
                writer.Write(dataBytes);

                foreach (float sample in samples)
                {
                    writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample, -1f, 1f) * short.MaxValue));
                }
            }
        }
    }
}
