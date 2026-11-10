using UnityEngine;

/// Volume settings (RACE SETTINGS > AUDIO): MASTER, MUSIC, EFFECTS, ENGINES.
/// Sliders go 0..10 and map to decibels (-40 dB .. 0 dB), so every step sounds like the same
/// change (a linear slider did almost nothing at the top and everything at the bottom).
/// Saved in PlayerPrefs (kw_vol_*) and applied to: AudioListener (master), MusicDirector,
/// Sfx (effects: items, roulette, crashes, UI) and KartAudio (engines + tyre squeal).
public static class GameAudio
{
    public enum Bus { Master, Music, Effects, Engines }
    public const int Steps = 10;
    const float MinDb = -40f;

    static readonly int[] defaults = { 10, 8, 10, 9 };
    static int[] level;

    static int[] Levels
    {
        get
        {
            if (level != null) return level;
            level = new int[4];
            for (int i = 0; i < 4; i++) level[i] = Mathf.Clamp(PlayerPrefs.GetInt("kw_vol_" + (Bus)i, defaults[i]), 0, Steps);
            return level;
        }
    }

    public static int Level(Bus b) => Levels[(int)b];
    public static float Db(Bus b) => Level(b) <= 0 ? -80f : Mathf.Lerp(MinDb, 0f, Level(b) / (float)Steps);
    /// Linear gain for an AudioSource / listener.
    public static float Gain(Bus b) => Level(b) <= 0 ? 0f : Mathf.Pow(10f, Db(b) / 20f);

    public static void Step(Bus b, int d)
    {
        Levels[(int)b] = Mathf.Clamp(Levels[(int)b] + d, 0, Steps);
        PlayerPrefs.SetInt("kw_vol_" + b, Levels[(int)b]);
        Apply();
    }

    /// Cycles 0..10 and wraps (menu rows step with left / right, A cycles).
    public static void Cycle(Bus b, int d)
    {
        int n = Levels[(int)b] + d;
        if (n > Steps) n = 0; else if (n < 0) n = Steps;
        Levels[(int)b] = n;
        PlayerPrefs.SetInt("kw_vol_" + b, n);
        Apply();
    }

    public static string Label(Bus b) => Level(b) <= 0 ? "OFF" : $"{Level(b) * 10}%  <size=70%><color=#FFFFFF88>{Db(b):0} dB</color></size>";

    public static void Apply()
    {
        AudioListener.volume = Gain(Bus.Master);
        MusicDirector.Volume = Gain(Bus.Music);
        Sfx.Volume = Gain(Bus.Effects);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot() => Apply();
}
