using UnityEngine;

/// Frame-rate settings (RACE SETTINGS > FRAME RATE, pref kw_fps2): AUTO (default), V-SYNC, 60, 120,
/// 144 or UNLIMITED. Menus never render faster than 60 fps (the GPU used to run flat out behind a
/// static menu). Applied every frame by KartGameModeManager (cheap: only on change).
///
/// AUTO = an even cadence: a fixed cap that divides the screen's refresh (60 on 60 / 120 / 180 /
/// 240 Hz, 72 on 144 Hz) with V-Sync off. Measured on a 180 Hz Mac (Oct 2026): plain V-Sync gave
/// ~75 fps made of 11 / 17 / 22 ms frames (1 frame in 5 late = the race "moving in blocks"),
/// vSyncCount 3 is not honoured by Metal (33 ms frames); the fixed 60 cap had 2 late frames in 1200.
public static class GameVideo
{
    public static readonly string[] Names = { "AUTO (SMOOTH)", "V-SYNC", "60 FPS", "120 FPS", "144 FPS", "UNLIMITED" };
    static readonly int[] caps = { -2, -1, 60, 120, 144, 0 };
    static int mode = -1;
    static int applied = int.MinValue;
    static bool appliedMenu;

    public static int Mode
    {
        get { if (mode < 0) mode = Mathf.Clamp(PlayerPrefs.GetInt("kw_fps2", 0), 0, Names.Length - 1); return mode; }
        set { mode = ((value % Names.Length) + Names.Length) % Names.Length; PlayerPrefs.SetInt("kw_fps2", mode); applied = int.MinValue; }
    }

    public static string Label => Mode == 0 ? $"AUTO  {AutoCap()} FPS" : Names[Mode];

    /// Test flags (-kwfps n / -kwvsync n): override without touching the saved setting.
    public static int TestMode = -1, TestVSync = -1;

    /// The highest cap of about 60 that divides the refresh rate evenly (every frame on screen equally long).
    public static int AutoCap()
    {
        double hz = Screen.currentResolution.refreshRateRatio.value;
        if (hz < 30 || double.IsNaN(hz)) return 60;
        int div = Mathf.Max(1, Mathf.RoundToInt((float)(hz / 60.0)));
        return Mathf.RoundToInt((float)(hz / div));
    }

    public static void Tick(bool inMenu)
    {
        if (TestVSync >= 0) { QualitySettings.vSyncCount = TestVSync; Application.targetFrameRate = TestVSync == 0 ? 60 : -1; return; }
        if (TestMode >= 0 && mode != TestMode) { mode = TestMode; applied = int.MinValue; }
        if (applied == Mode && appliedMenu == inMenu) return;
        applied = Mode; appliedMenu = inMenu;
        int cap = caps[Mode];
        if (cap == -2) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = AutoCap(); }
        else if (cap < 0) { QualitySettings.vSyncCount = 1; Application.targetFrameRate = -1; }
        else { QualitySettings.vSyncCount = 0; Application.targetFrameRate = cap == 0 ? -1 : cap; }
        if (inMenu && (cap == 0 || cap > 60)) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60; }
    }
}
