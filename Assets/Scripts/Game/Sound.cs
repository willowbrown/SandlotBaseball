// Crowd noise and effects. Every sound is synthesised at start-up, so there are no audio files.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Baseball
{
    public enum Sfx { Throw, Swing, Crack, Mitt, Cheer, Roar, Groan, Ooh }

    public class Sound : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource crowd, effects, voices;
        readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        System.Random random = new System.Random(7);

        public bool Muted { get; private set; }
        public int Played { get; private set; }

        public static Sound Build()
        {
            var sound = new GameObject("Sound").AddComponent<Sound>();
            sound.Construct();
            return sound;
        }

        void Construct()
        {
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            crowd = gameObject.AddComponent<AudioSource>();
            effects = gameObject.AddComponent<AudioSource>();
            voices = gameObject.AddComponent<AudioSource>();

            // Throwing and swinging: air rushing past, brighter for the bat.
            clips[Sfx.Throw] = Make("Throw", 0.3f, 0.35f, Noise(0.3f, 500, 2500, t => Bell(t, 0.3f)));
            clips[Sfx.Swing] = Make("Swing", 0.22f, 0.55f, Noise(0.22f, 900, 4500, t => Bell(t, 0.22f)));

            // Wood on leather: a click followed by a short ring.
            var crack = Noise(0.25f, 1200, 9000, t => Mathf.Exp(-t * 90f));
            Add(crack, 1100f, t => 0.7f * Mathf.Exp(-t * 35f));
            Add(crack, 2350f, t => 0.4f * Mathf.Exp(-t * 50f));
            clips[Sfx.Crack] = Make("Crack", 0.25f, 0.95f, crack);

            var mitt = Noise(0.18f, 100, 1400, t => Mathf.Exp(-t * 45f));
            Add(mitt, 140f, t => 0.8f * Mathf.Exp(-t * 30f));
            clips[Sfx.Mitt] = Make("Mitt", 0.18f, 0.7f, mitt);

            var synth = new CrowdSynth();
            clips[Sfx.Cheer] = Recorded("cheer") ?? Stereo("Cheer", synth.Cheer(3f, 0.25f));
            clips[Sfx.Roar] = Recorded("roar") ?? Stereo("Roar", synth.Cheer(5.5f, 1f));
            clips[Sfx.Groan] = Recorded("groan") ?? Stereo("Groan", synth.Groan());
            clips[Sfx.Ooh] = Recorded("ooh") ?? Stereo("Ooh", synth.Ooh());
            crowd.clip = Recorded("crowd") ?? Stereo("Crowd", synth.Murmur());
            crowd.loop = true;
            crowd.volume = 0.35f;
            crowd.Play();
        }

        /// <summary>A recording in Assets/Resources/Sounds is used in place of the generated sound.</summary>
        static AudioClip Recorded(string name) { return Resources.Load<AudioClip>("Sounds/" + name); }

        static AudioClip Stereo(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length / 2, 2, CrowdSynth.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Saves the crowd sounds as WAV files so they can be auditioned outside the game.</summary>
        public void Export(string folder)
        {
            var list = new Dictionary<string, AudioClip>
            {
                { "crowd", crowd.clip }, { "cheer", clips[Sfx.Cheer] }, { "roar", clips[Sfx.Roar] },
                { "groan", clips[Sfx.Groan] }, { "ooh", clips[Sfx.Ooh] }
            };
            foreach (var pair in list)
            {
                var clip = pair.Value;
                var data = new float[clip.samples * clip.channels];
                clip.GetData(data, 0);
                using (var w = new BinaryWriter(File.Create(Path.Combine(folder, pair.Key + ".wav"))))
                {
                    int bytes = data.Length * 2;
                    w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray());
                    w.Write(16); w.Write((short)1); w.Write((short)clip.channels); w.Write(clip.frequency);
                    w.Write(clip.frequency * clip.channels * 2); w.Write((short)(clip.channels * 2)); w.Write((short)16);
                    w.Write("data".ToCharArray()); w.Write(bytes);
                    foreach (var v in data) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767));
                }
            }
        }

        public void Play(Sfx sfx)
        {
            // Crowd reactions replace one another; short effects may overlap.
            if (sfx >= Sfx.Cheer)
            {
                voices.clip = clips[sfx];
                voices.Play();
            }
            else effects.PlayOneShot(clips[sfx]);
            Played++;
        }

        public void ToggleMute()
        {
            Muted = !Muted;
            crowd.mute = effects.mute = voices.mute = Muted;
        }

        static float Bell(float t, float length) { return Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / length)), 2f); }

        static float Swell(float t, float length, float attack)
        {
            return Mathf.Min(1f, t / attack) * Mathf.Clamp01((length - t) / (length * 0.6f));
        }

        /// <summary>White noise limited to a band of frequencies and shaped over time.</summary>
        float[] Noise(float length, float low, float high, Func<float, float> envelope)
        {
            var data = new float[(int)(length * Rate)];
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * high / Rate), b = 1f - Mathf.Exp(-2f * Mathf.PI * low / Rate);
            float upper = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float white = (float)random.NextDouble() * 2f - 1f;
                upper += a * (white - upper);
                lower += b * (upper - lower);
                data[i] = (upper - lower) * envelope((float)i / Rate);
            }
            return data;
        }

        /// <summary>Many people at once: a bed of noise plus short individual shouts. Bend slides their pitch.</summary>
        float[] Voices(float length, float low, float high, int shouts, float bend, Func<float, float> envelope)
        {
            var data = Noise(length, low, high, t => 1f);
            for (int s = 0; s < shouts; s++)
            {
                float duration = 0.15f + (float)random.NextDouble() * 0.5f;
                int start = random.Next(Math.Max(1, data.Length - (int)(duration * Rate)));
                float pitch = Mathf.Lerp(low, Mathf.Min(high, low * 4f), (float)random.NextDouble());
                double phase = 0;
                for (int i = 0; i < (int)(duration * Rate) && start + i < data.Length; i++)
                {
                    float u = i / (duration * Rate);
                    phase += 2 * Math.PI * pitch * (1f + bend * u + 0.02f * Math.Sin(u * 30)) / Rate;
                    data[start + i] += 0.07f * Bell(u, 1f) * (float)(Math.Sin(phase) + 0.5 * Math.Sin(2 * phase));
                }
            }
            for (int i = 0; i < data.Length; i++) data[i] *= envelope((float)i / Rate);
            return data;
        }

        static void Add(float[] data, float frequency, Func<float, float> envelope)
        {
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / Rate;
                data[i] += Mathf.Sin(2f * Mathf.PI * frequency * t) * envelope(t);
            }
        }

        /// <summary>Scales the samples to the wanted peak volume and wraps them in a clip.</summary>
        static AudioClip Make(string name, float length, float peak, float[] data)
        {
            float max = 0.0001f;
            foreach (var v in data) max = Mathf.Max(max, Mathf.Abs(v));
            for (int i = 0; i < data.Length; i++) data[i] *= peak / max;
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
