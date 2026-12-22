// Builds crowd sounds out of many individual "people": voices shaped like vowels,
// hand claps and whistles, scattered across the stereo field and echoed around a stadium.
// All results are interleaved stereo at Rate samples per second.
using System;

namespace Baseball
{
    public sealed class CrowdSynth
    {
        public const int Rate = 22050;

        // The two main resonances (formants) of some vowels, in Hz.
        static readonly float[][] Vowels =
        {
            new[] { 730f, 1090f },  // ah
            new[] { 570f, 840f },   // aw
            new[] { 530f, 1840f },  // eh
            new[] { 300f, 870f },   // oo
            new[] { 270f, 2290f },  // ee
            new[] { 660f, 1720f }   // ae
        };

        readonly Random random = new Random(11);
        float[] left, right;

        float Range(float a, float b) { return a + (float)random.NextDouble() * (b - a); }
        float Signed() { return (float)random.NextDouble() * 2f - 1f; }

        void Begin(float seconds)
        {
            left = new float[(int)(seconds * Rate)];
            right = new float[left.Length];
        }

        /// <summary>Adds a sample, wrapping around the end so that loops have no seam.</summary>
        void Put(int index, float value, float pan)
        {
            index %= left.Length;
            left[index] += value * (1f - pan);
            right[index] += value * pan;
        }

        /// <summary>A two-pole band-pass filter.</summary>
        struct Band
        {
            float b, a1, a2, x1, x2, y1, y2;

            public Band(float frequency, float q)
            {
                double w = 2 * Math.PI * frequency / Rate, alpha = Math.Sin(w) / (2 * q), a0 = 1 + alpha;
                b = (float)(alpha / a0);
                a1 = (float)(-2 * Math.Cos(w) / a0);
                a2 = (float)((1 - alpha) / a0);
                x1 = x2 = y1 = y2 = 0f;
            }

            public float Next(float x)
            {
                float y = b * (x - x2) - a1 * y1 - a2 * y2;
                x2 = x1; x1 = x; y2 = y1; y1 = y;
                return y;
            }
        }

        /// <summary>One person calling out. Pitch glides from f0 to peak a third of the way in, then to end.</summary>
        void Voice(float start, float length, float f0, float peak, float end, int vowel, float volume, float attack)
        {
            int count = (int)(length * Rate), first = (int)(start * Rate);
            float size = Range(0.88f, 1.18f);   // bigger and smaller throats
            var one = new Band(Vowels[vowel][0] * size, 5f);
            var two = new Band(Vowels[vowel][1] * size, 8f);
            float pan = Range(0.1f, 0.9f), phase = (float)random.NextDouble(), jitter = 0f;
            float vibrato = Range(4f, 7f), depth = Range(0.005f, 0.03f);
            for (int i = 0; i < count; i++)
            {
                float u = (float)i / count;
                float pitch = u < 0.33f ? f0 + (peak - f0) * u * 3f : peak + (end - peak) * (u - 0.33f) * 1.5f;
                jitter = jitter * 0.995f + Signed() * 0.002f;
                phase += pitch * (1f + jitter + depth * (float)Math.Sin(i * vibrato * 2 * Math.PI / Rate)) / Rate;
                phase -= (float)Math.Floor(phase);
                // A buzzing voice plus a little breath.
                float source = 1f - 2f * phase + Signed() * 0.35f;
                float envelope = Math.Min(1f, i / (attack * Rate)) * Math.Min(1f, (count - i) / (0.4f * count));
                Put(first + i, (one.Next(source) + 0.7f * two.Next(source)) * envelope * volume, pan);
            }
        }

        void Clap(float start, float volume)
        {
            var band = new Band(Range(900f, 2600f), 1.3f);
            float pan = Range(0f, 1f);
            int first = (int)(start * Rate), count = Rate / 40;
            for (int i = 0; i < count; i++)
                Put(first + i, band.Next(Signed()) * (float)Math.Exp(-i * 300.0 / Rate) * volume, pan);
        }

        void Whistle(float start, float length, float volume)
        {
            float pitch = Range(2100f, 3200f), pan = Range(0.1f, 0.9f);
            int first = (int)(start * Rate), count = (int)(length * Rate);
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double u = (double)i / count;
                phase += 2 * Math.PI * pitch * (0.85 + 0.3 * Math.Sin(Math.PI * u)) / Rate;
                Put(first + i, (float)(Math.Sin(phase) * Math.Sin(Math.PI * u)) * volume, pan);
            }
        }

        /// <summary>The far-off wash of thousands of people, too distant to pick apart.</summary>
        void Wash(float volume, Func<float, float> shape)
        {
            foreach (var channel in new[] { left, right })
            {
                var low = new Band(420f, 0.8f);
                var high = new Band(1300f, 1f);
                for (int i = 0; i < channel.Length; i++)
                {
                    float white = Signed();
                    channel[i] += (low.Next(white) + 0.5f * high.Next(white)) * volume * shape((float)i / Rate);
                }
            }
        }

        /// <summary>Echoes off the stands, then interleaves the channels and sets the peak level.</summary>
        float[] Finish(float peak, bool loop)
        {
            Echo(left, new[] { 0.043f, 0.067f, 0.097f, 0.151f }, loop);
            Echo(right, new[] { 0.051f, 0.073f, 0.109f, 0.163f }, loop);
            var data = new float[left.Length * 2];
            float max = 0.0001f;
            for (int i = 0; i < left.Length; i++)
                max = Math.Max(max, Math.Max(Math.Abs(left[i]), Math.Abs(right[i])));
            // A one-shot sound fades out at the end rather than stopping dead.
            int tail = loop ? 0 : Rate / 2;
            for (int i = 0; i < left.Length; i++)
            {
                float gain = peak / max * (loop ? 1f : Math.Min(1f, (float)(left.Length - i) / tail));
                data[i * 2] = left[i] * gain;
                data[i * 2 + 1] = right[i] * gain;
            }
            return data;
        }

        static void Echo(float[] data, float[] delays, bool loop)
        {
            var dry = (float[])data.Clone();
            foreach (float delay in delays)
            {
                var line = new float[(int)(delay * Rate)];
                float smooth = 0f;
                // A loop is run through once beforehand so the echo of its end is heard at its start.
                for (int pass = loop ? 0 : 1; pass < 2; pass++)
                    for (int i = 0; i < data.Length; i++)
                    {
                        int at = i % line.Length;
                        float echo = line[at];
                        smooth += 0.45f * (echo - smooth);   // distance dulls each bounce
                        line[at] = dry[i] + smooth * 0.6f;
                        if (pass == 1) data[i] += echo * 0.18f;
                    }
            }
        }

        /// <summary>Chatter between plays; loops seamlessly.</summary>
        public float[] Murmur()
        {
            const float length = 12f;
            Begin(length);
            // Conversation: short syllables at talking pitch.
            for (int i = 0; i < 1100; i++)
            {
                float f0 = Range(95f, 270f);
                Voice(Range(0f, length), Range(0.1f, 0.35f), f0, f0 * Range(0.9f, 1.2f), f0 * Range(0.8f, 1.05f),
                      random.Next(Vowels.Length), Range(0.1f, 0.5f), 0.03f);
            }
            // Now and then someone shouts, whistles or claps.
            for (int i = 0; i < 14; i++)
            {
                float f0 = Range(180f, 380f);
                Voice(Range(0f, length), Range(0.4f, 1f), f0, f0 * 1.35f, f0 * 0.9f, random.Next(3), Range(0.4f, 0.8f), 0.06f);
            }
            for (int i = 0; i < 90; i++) Clap(Range(0f, length), Range(0.1f, 0.5f));
            Whistle(Range(1f, 5f), 0.5f, 0.05f);
            Wash(0.35f, t => 0.85f + 0.15f * (float)Math.Sin(t * 2 * Math.PI * 2 / length));
            return Finish(0.7f, true);
        }

        /// <summary>The stands coming to their feet. size runs from 0 (polite) to 1 (home run).</summary>
        public float[] Cheer(float length, float size)
        {
            Begin(length);
            int people = (int)(140 + 260 * size);
            for (int i = 0; i < people; i++)
            {
                // Most join almost at once; a few are late.
                float start = (float)Math.Pow(random.NextDouble(), 2) * length * 0.45f;
                float f0 = Range(170f, 420f);
                int vowel = random.Next(4) == 0 ? 2 : random.Next(3) == 0 ? 3 : 0;
                Voice(start, Math.Min(length - start, Range(0.6f, 1.2f + 1.6f * size)), f0, f0 * Range(1.15f, 1.5f),
                      f0 * Range(0.85f, 1.1f), vowel, Range(0.2f, 1f), 0.12f);
            }
            int claps = (int)(length * (90 + 160 * size));
            for (int i = 0; i < claps; i++)
            {
                float start = Range(0.15f, length - 0.1f);
                Clap(start, Range(0.2f, 1.4f) * (1f - start / length));
            }
            for (int i = 0; i < 2 + (int)(6 * size); i++) Whistle(Range(0.1f, length * 0.6f), Range(0.3f, 0.9f), 0.12f);
            Wash(1.6f + size, t => Math.Min(1f, t / 0.5f) * Math.Max(0f, 1f - t / length));
            return Finish(0.6f + 0.35f * size, false);
        }

        /// <summary>A reaction on one vowel whose pitch moves together, such as "aww" or "ooh".</summary>
        float[] Together(float length, int vowel, float peak, float end, float volume)
        {
            Begin(length);
            for (int i = 0; i < 260; i++)
            {
                float start = Range(0f, 0.22f), f0 = Range(110f, 260f);
                Voice(start, (length - start) * Range(0.65f, 1f), f0, f0 * peak, f0 * end, vowel, Range(0.2f, 1f), 0.18f);
            }
            Wash(0.5f, t => Math.Min(1f, t / 0.3f) * Math.Max(0f, 1f - t / length));
            return Finish(volume, false);
        }

        public float[] Groan() { return Together(1.8f, 1, 1.08f, 0.68f, 0.6f); }

        public float[] Ooh() { return Together(1.4f, 3, 1.35f, 0.95f, 0.5f); }
    }
}
