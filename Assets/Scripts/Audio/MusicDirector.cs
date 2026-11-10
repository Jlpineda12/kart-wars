using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

/// Plays the right procedural song for each moment: menu, each circuit's theme,
/// results. Crossfades between songs, ducks during the countdown and pause,
/// speeds the music up on the final lap (Mario Kart style) and plays stings.
/// Songs are rendered on background threads the first time they are needed.
public class MusicDirector : MonoBehaviour
{
    public static MusicDirector Instance;
    public static float Volume = 0.5f;

    AudioSource a, b, sting;
    bool aActive = true;
    string currentKey;
    float pitch = 1f;
    bool finalLapPlayed, finishPlayed;

    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, Task<(float[] data, int len)>> pending = new Dictionary<string, Task<(float[], int)>>();
    AudioClip finalLapClip, finishClip;
    readonly Dictionary<string, float> requestedAt = new Dictionary<string, float>();

    public string DebugState
    {
        get
        {
            var sb = new System.Text.StringBuilder($"key={currentKey} clips={clips.Count} pending={pending.Count}: ");
            foreach (var kv in pending) sb.Append($"{kv.Key}={kv.Value.Status} ");
            return sb.ToString();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null || FindAnyObjectByType<RaceManager>() == null) return;
        new GameObject("MusicDirector").AddComponent<MusicDirector>();
    }

    void Awake()
    {
        Instance = this;
        a = NewSource(); b = NewSource();
        sting = gameObject.AddComponent<AudioSource>();
        sting.playOnAwake = false; sting.spatialBlend = 0f;

        Request("Menu");
        foreach (var k in new[] { "Canyon", "Beach", "Jungle", "Snow", "NeonCity", "Oval", "Results" }) Request(k);

        finalLapClip = MakeJingle("FinalLap", new[] { 72, 76, 79, 84, 79, 84, 88 }, 0.09f, MusicSynth.Wave.Square);
        finishClip   = MakeJingle("Finish",   new[] { 67, 72, 76, 79, 76, 79, 84 }, 0.13f, MusicSynth.Wave.Pulse);
    }

    AudioSource NewSource()
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.loop = true; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f;
        s.ignoreListenerPause = true;
        return s;
    }

    void Request(string key)
    {
        if (clips.ContainsKey(key) || pending.ContainsKey(key)) return;
        var style = MusicSynth.ForTheme(key);
        requestedAt[key] = Time.realtimeSinceStartup;
        pending[key] = Task.Run(() => { var d = MusicSynth.Render(style, out int len); return (d, len); });
    }

    static AudioClip MakeJingle(string name, int[] notes, float step, MusicSynth.Wave wave)
    {
        var data = MusicSynth.Jingle(notes, step, wave, 0.35f, out int len);
        var clip = AudioClip.Create(name, len, 2, MusicSynth.SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void CollectFinished()
    {
        List<string> done = null;
        foreach (var kv in pending)
        {
            if (!kv.Value.IsCompleted) continue;
            (done ??= new List<string>()).Add(kv.Key);
            if (kv.Value.IsFaulted) { Debug.LogWarning("[Music] render failed: " + kv.Value.Exception?.GetBaseException().Message); continue; }
            var (data, len) = kv.Value.Result;
            var clip = AudioClip.Create("Music_" + kv.Key, len, 2, MusicSynth.SampleRate, false);
            clip.SetData(data, 0);
            clips[kv.Key] = clip;
        }
        if (done != null) foreach (var k in done) pending.Remove(k);
    }

    string WantedKey(out bool finalLap, out bool finished)
    {
        finalLap = finished = false;
        var gm = KartGameModeManager.Instance;
        if (gm == null || gm.InMenu) return "Menu";
        var rm = RaceManager.Instance;
        foreach (var id in KartIdentity.All)
        {
            if (!id.IsLocalHuman || id.Lap == null) continue;
            if (id.Lap.finished) finished = true;
            else if (rm != null && id.Lap.currentLap == rm.totalLaps - 1 && rm.state == RaceState.Racing) finalLap = true;
        }
        if (finished && !finalLap) return "Results";
        var t = TrackSelector.Active;
        return t != null ? t.theme.ToString() : "Oval";
    }

    void Update()
    {
        CollectFinished();
        string key = WantedKey(out bool finalLap, out bool finished);

        // Safety net: if the background render is late, render the needed song right here
        if (!clips.ContainsKey(key) && (!requestedAt.TryGetValue(key, out float at) || Time.realtimeSinceStartup - at > 2.5f))
        {
            var data = MusicSynth.Render(MusicSynth.ForTheme(key), out int len);
            var c = AudioClip.Create("Music_" + key, len, 2, MusicSynth.SampleRate, false);
            c.SetData(data, 0);
            clips[key] = c;
            pending.Remove(key);
        }

        if (key != currentKey && clips.TryGetValue(key, out var clip))
        {
            currentKey = key;
            aActive = !aActive;
            var next = aActive ? a : b;
            next.clip = clip;
            next.time = 0f;
            next.volume = 0f;
            next.Play();
            finalLapPlayed = false;
            if (key != "Results") finishPlayed = false;
        }

        // Stings
        if (finalLap && !finalLapPlayed && finalLapClip != null) { finalLapPlayed = true; sting.PlayOneShot(finalLapClip, Volume * 1.4f); }
        if (finished && !finishPlayed && finishClip != null) { finishPlayed = true; sting.PlayOneShot(finishClip, Volume * 1.4f); }

        // Mix: crossfade, duck on countdown / pause / stings, speed up on the final lap
        var rm = RaceManager.Instance;
        float duck = 1f;
        if (rm != null && rm.state == RaceState.Countdown) duck = 0.45f;
        if (Time.timeScale == 0f) duck = 0.35f;
        if (sting.isPlaying) duck *= 0.35f;
        float target = Volume * duck;

        var on = aActive ? a : b; var off = aActive ? b : a;
        float dt = Time.unscaledDeltaTime;
        on.volume  = Mathf.MoveTowards(on.volume, target, dt * 0.8f);
        off.volume = Mathf.MoveTowards(off.volume, 0f, dt * 0.8f);
        if (off.volume <= 0f && off.isPlaying) off.Stop();

        pitch = Mathf.MoveTowards(pitch, finalLap ? 1.08f : 1f, dt * 0.25f);
        on.pitch = pitch;
    }
}
