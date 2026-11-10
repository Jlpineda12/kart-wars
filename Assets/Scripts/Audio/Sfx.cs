using System.Collections.Generic;
using UnityEngine;

/// Small synthesized UI / game sounds (no audio files needed): item roulette
/// tick, item get, boost pad, overtake, lap. Rendered once on first use.
public static class Sfx
{
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    static AudioSource source;

    static readonly Dictionary<string, (int[] notes, float step, MusicSynth.Wave wave)> defs =
        new Dictionary<string, (int[], float, MusicSynth.Wave)>
    {
        { "RouletteTick", (new[] { 88 }, 0.025f, MusicSynth.Wave.Square) },
        { "ItemGet",      (new[] { 79, 84, 91 }, 0.06f, MusicSynth.Wave.Bell) },
        { "BoostPad",     (new[] { 60, 67, 72, 79, 84 }, 0.035f, MusicSynth.Wave.Saw) },
        { "Overtake",     (new[] { 76, 83 }, 0.07f, MusicSynth.Wave.Pulse) },
        { "Lap",          (new[] { 72, 76, 79 }, 0.08f, MusicSynth.Wave.Square) },
        { "Fire",         (new[] { 84, 76, 67 }, 0.03f, MusicSynth.Wave.Saw) },
        { "Throw",        (new[] { 64, 71 }, 0.06f, MusicSynth.Wave.Square) },
        { "Hit",          (new[] { 72, 66, 60, 54 }, 0.06f, MusicSynth.Wave.Square) },
        { "ShieldPop",    (new[] { 88, 93 }, 0.04f, MusicSynth.Wave.Bell) },
        { "Star",         (new[] { 72, 76, 79, 84, 79, 84, 88, 91 }, 0.05f, MusicSynth.Wave.Pulse) },
    };

    /// Low rumbling noise burst (explosion).
    static float[] Noise(float seconds, out int len)
    {
        len = (int)(seconds * MusicSynth.SampleRate);
        var o = new float[len * 2];
        var rng = new System.Random(3);
        float lp = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)MusicSynth.SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            lp += (n - lp) * Mathf.Lerp(0.5f, 0.04f, t / seconds);
            float boom = Mathf.Sin(2f * Mathf.PI * (60f - 30f * t) * t) * Mathf.Exp(-t * 6f);
            float v = (lp * 1.6f + boom * 0.8f) * Mathf.Exp(-t * 3.5f);
            o[i * 2] = o[i * 2 + 1] = Mathf.Clamp(v, -1f, 1f);
        }
        return o;
    }

    /// F1 team radio: a crackle of static and the two-tone "beep beep".
    static float[] Radio(bool on, out int len)
    {
        float seconds = on ? 0.32f : 0.22f;
        len = (int)(seconds * MusicSynth.SampleRate);
        var o = new float[len * 2];
        var rng = new System.Random(on ? 11 : 12);
        float hp = 0f, prev = 0f;
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)MusicSynth.SampleRate;
            float n = (float)(rng.NextDouble() * 2 - 1);
            hp = 0.85f * (hp + n - prev); prev = n;                       // crude high-pass static
            float staticEnv = t < 0.09f ? 0.35f * (1f - t / 0.09f) : 0f;
            float beep = 0f;
            if (on)
            {
                if (t > 0.08f && t < 0.17f) beep = Mathf.Sin(2f * Mathf.PI * 1250f * t);
                else if (t > 0.2f && t < 0.3f) beep = Mathf.Sin(2f * Mathf.PI * 940f * t);
            }
            else if (t > 0.07f && t < 0.18f) beep = Mathf.Sin(2f * Mathf.PI * 940f * t);
            float v = hp * staticEnv + Mathf.Sign(beep) * Mathf.Abs(beep) * 0.32f;
            o[i * 2] = o[i * 2 + 1] = Mathf.Clamp(v, -1f, 1f);
        }
        return o;
    }

    /// Effects bus gain (GameAudio).
    public static float Volume = 1f;

    public static void Play(string key, float volume = 1f)
    {
        if (!clips.TryGetValue(key, out var clip) || clip == null)
        {
            float[] data; int len;
            if (key == "Explosion") data = Noise(0.9f, out len);
            else if (key == "RadioOn" || key == "RadioOff") data = Radio(key == "RadioOn", out len);
            else
            {
                if (!defs.TryGetValue(key, out var d)) return;
                data = MusicSynth.Jingle(d.notes, d.step, d.wave, 0.35f, out len);
            }
            clip = AudioClip.Create("Sfx_" + key, len, 2, MusicSynth.SampleRate, false);
            clip.SetData(data, 0);
            clips[key] = clip;
        }
        if (source == null)
        {
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        source.PlayOneShot(clip, volume * Volume);
    }
}
