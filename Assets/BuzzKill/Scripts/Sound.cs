using System;
using System.Collections.Generic;
using UnityEngine;

namespace BuzzKill
{
    // Every clip is synthesised here, so the project ships no third-party audio.
    public static class Sound
    {
        const int Rate = 22050;
        static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        static readonly System.Random rng = new System.Random(7);
        static AudioSource sfx, music;

        public static float SfxVolume => SaveSystem.Data.settings.sfx;

        public static void Init(GameObject host)
        {
            sfx = host.AddComponent<AudioSource>();
            music = host.AddComponent<AudioSource>();
            sfx.playOnAwake = music.playOnAwake = false;

            Make("slap", .16f, (t, d) => Noise() * Fade(t, d, 6) * .9f + Sine(120, t) * Fade(t, d, 4) * .5f);
            Make("whoosh", .18f, (t, d) => Noise() * Mathf.Sin(Mathf.PI * t / d) * .14f);
            Make("crit", .35f, (t, d) => Noise() * Fade(t, d, 8) * .7f + Sine(880 + 900 * t, t) * Fade(t, d, 2) * .4f);
            Make("clap", .22f, (t, d) => Noise() * Fade(t, d, 9));
            Make("squish", .2f, (t, d) => (Noise() * .4f + Sine(260 - 450 * t, t)) * Fade(t, d, 3) * .6f);
            Make("zap", .28f, (t, d) => Mathf.Sign(Sine(95, t)) * (Noise() * .5f + .5f) * Fade(t, d, 2) * .45f);
            Make("spray", .14f, (t, d) => Noise() * .2f);
            Make("bite", .2f, (t, d) => Sine(1500 - 1500 * t, t) * Fade(t, d, 3) * .5f);
            Make("hurt", .3f, (t, d) => Sine(180 - 100 * t, t) * Fade(t, d, 2) * .7f);
            Make("cough", .5f, (t, d) => Noise() * (Pulse(t, .02f, .1f) + Pulse(t, .22f, .14f)) * .45f);
            Make("click", .05f, (t, d) => Sine(900, t) * Fade(t, d, 4) * .4f);
            Make("deny", .22f, (t, d) => Mathf.Sign(Sine(140, t)) * Fade(t, d, 1) * .2f);
            Make("buy", .25f, (t, d) => Sine(t < .1f ? 990 : 1320, t) * Fade(t, d, 2) * .35f);
            Make("watch", .18f, (t, d) => Sine(t < .08f ? 1200 : 1600, t) * Fade(t, d, 2) * .25f);
            Make("level", .6f, (t, d) => Sine(new[] { 523f, 659f, 784f, 1047f }[Mathf.Min(3, (int)(t / .15f))], t) * .35f);
            Make("achieve", .5f, (t, d) => (Sine(784, t) + Sine(1175, t)) * Fade(t, d, 2) * .22f);
            Make("over", 1.4f, (t, d) => Sine(300 - 80 * t, t) * Fade(t, d, 1) * .5f);
            Make("splash", .3f, (t, d) => Noise() * Fade(t, d, 3) * .35f + Sine(500 + 300 * t, t) * Fade(t, d, 4) * .2f);

            // Looping buzzes use whole periods per second so they loop without clicks.
            Make("buzz_mosquito", 1f, (t, d) => (Saw(590, t) * .35f + Saw(603, t) * .2f) * (.8f + .2f * Sine(7, t)));
            Make("buzz_fly", 1f, (t, d) => (Saw(190, t) * .4f + Saw(196, t) * .25f) * (.7f + .3f * Sine(23, t)));
            Make("buzz_boss", 1f, (t, d) => (Saw(85, t) * .5f + Saw(171, t) * .3f) * (.75f + .25f * Sine(11, t)));

            float[] tune = { 262, 330, 392, 330, 294, 349, 440, 349, 247, 294, 392, 294, 262, 330, 392, 523 };
            Make("music", 8f, (t, d) =>
            {
                int step = (int)(t * 4) % 32;
                float inStep = (t * 4) % 1;
                float lead = step % 2 == 0 ? Sine(tune[(step / 2) % 16], t) * Mathf.Exp(-inStep * 3) * .22f : 0;
                float bass = Sine(tune[(step / 8) * 4] / 2, t) * .12f;
                return lead + bass;
            });
            music.clip = clips["music"];
            music.loop = true;
            music.Play();
            Apply();
        }

        public static void Apply()
        {
            var s = SaveSystem.Data.settings;
            AudioListener.volume = s.master;
            if (music != null) music.volume = s.music * .45f;
        }

        public static void Play(string name, float volume = 1f)
        {
            if (sfx != null && clips.TryGetValue(name, out var c)) sfx.PlayOneShot(c, volume * SfxVolume);
        }

        public static AudioClip Clip(string name) => clips.TryGetValue(name, out var c) ? c : null;

        static void Make(string name, float seconds, Func<float, float, float> wave)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(wave(i / (float)Rate, seconds), -1, 1);
            var c = AudioClip.Create(name, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            clips[name] = c;
        }

        static float Noise() => (float)rng.NextDouble() * 2 - 1;
        static float Sine(float hz, float t) => Mathf.Sin(2 * Mathf.PI * hz * t);
        static float Saw(float hz, float t) => 2 * ((hz * t) % 1) - 1;
        static float Fade(float t, float d, float k) => Mathf.Pow(Mathf.Clamp01(1 - t / d), k);
        static float Pulse(float t, float start, float len) => t >= start && t < start + len ? 1 - (t - start) / len : 0;
    }
}
