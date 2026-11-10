using System;
using System.Collections.Generic;

/// Procedural chiptune / synthwave composer + synthesizer. Pure C# (thread-safe,
/// no Unity calls) so songs can be rendered on a background thread.
/// Each style defines tempo, key, scale, chord progression, instruments and
/// drum groove; the melody is composed from a seed (motif + variations), so every
/// circuit has its own song and every machine renders the same song.
public static class MusicSynth
{
    public const int SampleRate = 32000;

    public enum Wave { Square, Pulse, Saw, Triangle, Sine, Pluck, Bell, Marimba }

    public class Style
    {
        public string name;
        public float bpm = 140f;
        public int root = 50;                 // MIDI note of the key (D3 = 50)
        public int[] scale = Major;
        public int[] progression = { 0, 4, 5, 3 }; // scale degrees per 2 bars
        public Wave lead = Wave.Pulse, bass = Wave.Square, arp = Wave.Pluck, pad = Wave.Saw;
        public bool useArp = true, usePad = true, offbeatChords = false, octaveBass = false;
        public string kick  = "x...x...x...x...";
        public string snare = "....x.......x...";
        public string hat   = "..x...x...x...x.";
        public string tom   = "................";
        public float leadVolume = 0.22f, bassVolume = 0.28f, arpVolume = 0.09f, padVolume = 0.07f, drumVolume = 0.5f;
        public float swing = 0f;
        public float echo = 0.28f;
        public int seed = 1;
    }

    public static readonly int[] Major      = { 0, 2, 4, 5, 7, 9, 11 };
    public static readonly int[] Minor      = { 0, 2, 3, 5, 7, 8, 10 };
    public static readonly int[] Dorian     = { 0, 2, 3, 5, 7, 9, 10 };
    public static readonly int[] Mixolydian = { 0, 2, 4, 5, 7, 9, 10 };

    struct Note { public double start, dur; public float freq, vol, pan; public Wave wave; public float attack, release, cutoff; }

    // ════════════════════════════════════════════════════════════
    public static float[] Render(Style st, out int lengthSamples)
    {
        var rng = new Random(st.seed);
        double beat = 60.0 / st.bpm;
        double bar = beat * 4;
        const int barsPerSection = 8;
        string[] form = { "A", "A2", "B", "A3" };
        int totalBars = barsPerSection * form.Length;
        double total = totalBars * bar;
        lengthSamples = (int)(total * SampleRate);

        var notes = new List<Note>();
        var drums = new List<(double t, int kind, float vol)>();

        // Motifs: rhythm + contour per section type
        var motifA = MakeMotif(rng, 16);
        var motifB = MakeMotif(rng, 16);

        for (int b = 0; b < totalBars; b++)
        {
            string section = form[b / barsPerSection];
            int barInSection = b % barsPerSection;
            int chordDegree = st.progression[(barInSection / 2) % st.progression.Length];
            if (section == "B") chordDegree = st.progression[(barInSection / 2 + 2) % st.progression.Length];
            double t0 = b * bar;
            int[] chord = Triad(st, chordDegree);

            // Bass
            for (int s = 0; s < 8; s++)
            {
                if (!st.octaveBass && s % 2 == 1 && rng.NextDouble() < 0.6) continue;
                int n = chord[0] - 12 + (st.octaveBass && s % 2 == 1 ? 12 : 0);
                if (!st.octaveBass && s == 6 && rng.NextDouble() < 0.5) n = chord[2] - 12;
                notes.Add(new Note { start = t0 + s * beat * 0.5, dur = beat * 0.45, freq = Hz(n), vol = st.bassVolume, pan = 0f, wave = st.bass, attack = 0.005f, release = 0.05f, cutoff = 0.25f });
            }

            // Pad / chords
            if (st.usePad)
            {
                if (st.offbeatChords)
                {
                    for (int s = 0; s < 4; s++)
                        foreach (int cn in chord)
                            notes.Add(new Note { start = t0 + s * beat + beat * 0.5, dur = beat * 0.22, freq = Hz(cn), vol = st.padVolume * 1.6f, pan = 0.25f, wave = Wave.Pluck, attack = 0.003f, release = 0.05f, cutoff = 0.6f });
                }
                else
                {
                    foreach (int cn in chord)
                        notes.Add(new Note { start = t0, dur = bar * 0.98, freq = Hz(cn), vol = st.padVolume, pan = -0.3f + (float)rng.NextDouble() * 0.6f, wave = st.pad, attack = 0.15f, release = 0.3f, cutoff = 0.12f });
                }
            }

            // Arpeggio (16ths)
            if (st.useArp && section != "A")
            {
                int[] pattern = { 0, 1, 2, 1, 0, 2, 1, 2 };
                for (int s = 0; s < 16; s++)
                {
                    int n = chord[pattern[s % pattern.Length]] + 12;
                    notes.Add(new Note { start = t0 + s * beat * 0.25, dur = beat * 0.2, freq = Hz(n), vol = st.arpVolume, pan = (s % 2 == 0 ? -0.35f : 0.35f), wave = st.arp, attack = 0.002f, release = 0.04f, cutoff = 0.5f });
                }
            }

            // Lead melody from the motif (+ variation)
            bool isB = section == "B";
            var motif = isB ? motifB : motifA;
            bool restBar = section == "A" && barInSection < 2;     // intro breathing room
            if (!restBar)
            {
                int half = barInSection % 2;
                for (int s = 0; s < 8; s++)
                {
                    var m = motif[half * 8 + s];
                    if (m.rest) continue;
                    if (section == "A3" && barInSection >= 6 && rng.NextDouble() < 0.3) continue;
                    int degree = chordDegree + m.step + (section == "A2" && barInSection >= 4 ? 2 : 0);
                    int n = ScaleNote(st, degree) + 12;
                    double sw = (s % 2 == 1) ? st.swing * beat * 0.5 : 0.0;
                    notes.Add(new Note { start = t0 + s * beat * 0.5 + sw, dur = beat * 0.5 * m.len * 0.92, freq = Hz(n), vol = st.leadVolume, pan = 0.1f, wave = st.lead, attack = 0.01f, release = 0.08f, cutoff = 0.7f });
                }
            }

            // Drums (16 steps)
            bool fill = barInSection == barsPerSection - 1;
            for (int s = 0; s < 16; s++)
            {
                double t = t0 + s * beat * 0.25 + ((s % 2 == 1) ? st.swing * beat * 0.25 : 0);
                if (Hit(st.kick, s)) drums.Add((t, 0, 1f));
                if (Hit(st.snare, s) || (fill && s >= 12 && s % 1 == 0 && rng.NextDouble() < 0.7)) drums.Add((t, 1, fill && s >= 12 ? 0.7f : 1f));
                if (Hit(st.hat, s) && !(section == "A" && barInSection < 1)) drums.Add((t, 2, 0.6f + (float)rng.NextDouble() * 0.3f));
                if (Hit(st.tom, s)) drums.Add((t, 3, 0.8f));
            }
            if (barInSection == 0) drums.Add((t0, 4, 0.7f));   // crash at each phrase
        }

        // ── Synthesis ──
        var L = new float[lengthSamples];
        var R = new float[lengthSamples];
        foreach (var n in notes) RenderNote(n, L, R);
        var noise = new Random(st.seed * 7 + 3);
        foreach (var d in drums) RenderDrum(d.t, d.kind, d.vol * st.drumVolume, L, R, noise);

        // Ping-pong echo (adds space)
        int delay = (int)(beat * 0.75 * SampleRate);
        if (st.echo > 0f)
            for (int i = delay; i < lengthSamples; i++)
            {
                float l = L[i - delay], r = R[i - delay];
                L[i] += r * st.echo;
                R[i] += l * st.echo;
            }

        // Soft clip + normalise
        float peak = 0.0001f;
        for (int i = 0; i < lengthSamples; i++) { L[i] = (float)Math.Tanh(L[i] * 1.2); R[i] = (float)Math.Tanh(R[i] * 1.2); peak = Math.Max(peak, Math.Max(Math.Abs(L[i]), Math.Abs(R[i]))); }
        float g = 0.85f / peak;
        var interleaved = new float[lengthSamples * 2];
        for (int i = 0; i < lengthSamples; i++) { interleaved[i * 2] = L[i] * g; interleaved[i * 2 + 1] = R[i] * g; }

        // Crossfade the loop seam (avoids a click)
        int fade = SampleRate / 50;
        for (int i = 0; i < fade; i++)
        {
            float a = i / (float)fade;
            interleaved[i * 2] *= a; interleaved[i * 2 + 1] *= a;
            int j = lengthSamples - 1 - i;
            interleaved[j * 2] *= a; interleaved[j * 2 + 1] *= a;
        }
        return interleaved;
    }

    // ── Composition helpers ────────────────────────────────────
    struct MotifNote { public int step; public float len; public bool rest; }

    static MotifNote[] MakeMotif(Random rng, int count)
    {
        var m = new MotifNote[count];
        int step = 0;
        for (int i = 0; i < count; i++)
        {
            bool rest = rng.NextDouble() < (i % 4 == 3 ? 0.45 : 0.18);
            int move = rng.Next(-2, 3);
            if (rng.NextDouble() < 0.15) move *= 2;
            step = Math.Max(-3, Math.Min(7, step + move));
            if (i % 8 == 0) step = rng.Next(0, 3) * 2;          // phrase starts on a chord tone
            m[i] = new MotifNote { step = step, len = rng.NextDouble() < 0.25 ? 2f : 1f, rest = rest };
        }
        // Mirror the first half rhythmically in the second for a catchy hook
        for (int i = 8; i < count; i++) if (rng.NextDouble() < 0.6) { m[i].rest = m[i - 8].rest; m[i].len = m[i - 8].len; }
        return m;
    }

    static int ScaleNote(Style st, int degree)
    {
        int len = st.scale.Length;
        int oct = (int)Math.Floor(degree / (double)len);
        int idx = ((degree % len) + len) % len;
        return st.root + oct * 12 + st.scale[idx];
    }

    static int[] Triad(Style st, int degree) => new[] { ScaleNote(st, degree), ScaleNote(st, degree + 2), ScaleNote(st, degree + 4) };

    static bool Hit(string pattern, int step) => pattern != null && step < pattern.Length && pattern[step] == 'x';

    static float Hz(int midi) => 440f * (float)Math.Pow(2.0, (midi - 69) / 12.0);

    // ── Synthesis helpers ──────────────────────────────────────
    static void RenderNote(Note n, float[] L, float[] R)
    {
        int s0 = (int)(n.start * SampleRate);
        int len = (int)((n.dur + n.release) * SampleRate);
        int max = L.Length;
        double phase = 0, inc = n.freq / SampleRate;
        float lp = 0f;
        float gl = (1f - n.pan) * 0.5f, gr = (1f + n.pan) * 0.5f;
        float durS = (float)n.dur;
        for (int i = 0; i < len; i++)
        {
            int k = s0 + i;
            if (k >= max) break;
            float t = i / (float)SampleRate;
            float env = t < n.attack ? t / n.attack : t < durS ? 1f : Math.Max(0f, 1f - (t - durS) / n.release);
            float vib = 1f + (float)Math.Sin(t * 34.0) * (t > 0.15f ? 0.004f : 0f);
            phase += inc * vib;
            double p = phase - Math.Floor(phase);
            float x;
            switch (n.wave)
            {
                case Wave.Square:   x = p < 0.5 ? 0.8f : -0.8f; break;
                case Wave.Pulse:    x = p < 0.25 ? 0.8f : -0.8f; break;
                case Wave.Saw:      x = (float)(2 * p - 1) * 0.7f; break;
                case Wave.Triangle: x = (float)(p < 0.5 ? 4 * p - 1 : 3 - 4 * p); break;
                case Wave.Sine:     x = (float)Math.Sin(2 * Math.PI * p); break;
                case Wave.Pluck:    x = (float)(Math.Sin(2 * Math.PI * p) + 0.5 * Math.Sin(4 * Math.PI * p) * Math.Exp(-t * 12)) * (float)Math.Exp(-t * 6); break;
                case Wave.Marimba:  x = (float)(Math.Sin(2 * Math.PI * p) + 0.3 * Math.Sin(8 * Math.PI * p) * Math.Exp(-t * 30)) * (float)Math.Exp(-t * 9); break;
                case Wave.Bell:     x = (float)(Math.Sin(2 * Math.PI * p) + 0.4 * Math.Sin(2 * Math.PI * p * 2.76) * Math.Exp(-t * 4) + 0.2 * Math.Sin(2 * Math.PI * p * 5.4) * Math.Exp(-t * 8)) * (float)Math.Exp(-t * 3); break;
                default:            x = 0f; break;
            }
            lp += (x - lp) * n.cutoff;               // one-pole low-pass (softens harsh waves)
            float v = lp * env * n.vol;
            L[k] += v * gl;
            R[k] += v * gr;
        }
    }

    static void RenderDrum(double time, int kind, float vol, float[] L, float[] R, Random noise)
    {
        int s0 = (int)(time * SampleRate);
        float dur = kind == 0 ? 0.28f : kind == 1 ? 0.2f : kind == 2 ? 0.05f : kind == 3 ? 0.25f : 0.9f;
        int len = (int)(dur * SampleRate);
        double phase = 0;
        float prev = 0f, hp = 0f;
        float pan = kind == 2 ? 0.3f : kind == 3 ? -0.3f : 0f;
        float gl = (1f - pan) * 0.5f, gr = (1f + pan) * 0.5f;
        for (int i = 0; i < len; i++)
        {
            int k = s0 + i;
            if (k >= L.Length) break;
            float t = i / (float)SampleRate;
            float x;
            switch (kind)
            {
                case 0: // kick: pitch sweep
                    double f = 45 + 110 * Math.Exp(-t * 35);
                    phase += f / SampleRate;
                    x = (float)Math.Sin(2 * Math.PI * phase) * (float)Math.Exp(-t * 11) * 1.4f;
                    break;
                case 1: // snare: tone + noise
                    phase += 185.0 / SampleRate;
                    float nz = (float)(noise.NextDouble() * 2 - 1);
                    x = ((float)Math.Sin(2 * Math.PI * phase) * 0.5f * (float)Math.Exp(-t * 30) + nz * 0.7f * (float)Math.Exp(-t * 18));
                    break;
                case 2: // hat: high-passed noise
                    float w = (float)(noise.NextDouble() * 2 - 1);
                    hp = w - prev; prev = w;
                    x = hp * 0.35f * (float)Math.Exp(-t * 60);
                    break;
                case 3: // tom
                    double ft = 90 + 80 * Math.Exp(-t * 20);
                    phase += ft / SampleRate;
                    x = (float)Math.Sin(2 * Math.PI * phase) * (float)Math.Exp(-t * 9);
                    break;
                default: // crash
                    float c = (float)(noise.NextDouble() * 2 - 1);
                    hp = c - prev; prev = c;
                    x = hp * 0.18f * (float)Math.Exp(-t * 3.5);
                    break;
            }
            L[k] += x * vol * gl;
            R[k] += x * vol * gr;
        }
    }

    /// Short melodic sting (final lap, finish, cup win).
    public static float[] Jingle(int[] midi, float step, Wave wave, float vol, out int lengthSamples)
    {
        float total = midi.Length * step + 0.6f;
        lengthSamples = (int)(total * SampleRate);
        var L = new float[lengthSamples]; var R = new float[lengthSamples];
        for (int i = 0; i < midi.Length; i++)
        {
            RenderNote(new Note { start = i * step, dur = i == midi.Length - 1 ? 0.45f : step * 0.9f, freq = Hz(midi[i]), vol = vol, pan = 0f, wave = wave, attack = 0.004f, release = 0.15f, cutoff = 0.7f }, L, R);
            RenderNote(new Note { start = i * step, dur = i == midi.Length - 1 ? 0.45f : step * 0.9f, freq = Hz(midi[i] - 12), vol = vol * 0.5f, pan = 0f, wave = Wave.Triangle, attack = 0.004f, release = 0.15f, cutoff = 0.5f }, L, R);
        }
        var o = new float[lengthSamples * 2];
        for (int i = 0; i < lengthSamples; i++) { o[i * 2] = (float)Math.Tanh(L[i]); o[i * 2 + 1] = (float)Math.Tanh(R[i]); }
        return o;
    }

    // ════════════════════════════════════════════════════════════
    //  Styles
    // ════════════════════════════════════════════════════════════
    public static Style ForTheme(string key)
    {
        switch (key)
        {
            case "Menu":
                return new Style { name = key, bpm = 112, root = 48, scale = Major, progression = new[] { 0, 4, 5, 3 }, lead = Wave.Triangle, bass = Wave.Triangle, arp = Wave.Bell, pad = Wave.Saw,
                                   kick = "x.......x.......", snare = "....x.......x...", hat = "..x...x...x...x.", leadVolume = 0.16f, drumVolume = 0.35f, seed = 11 };
            case "Results":
                return new Style { name = key, bpm = 100, root = 53, scale = Major, progression = new[] { 0, 3, 4, 0 }, lead = Wave.Bell, bass = Wave.Sine, arp = Wave.Pluck,
                                   kick = "x.......x.......", snare = "........x.......", hat = "....x.......x...", leadVolume = 0.14f, drumVolume = 0.3f, seed = 5 };
            case "Canyon":
                return new Style { name = key, bpm = 142, root = 50, scale = Mixolydian, progression = new[] { 0, 6, 3, 0 }, lead = Wave.Pulse, bass = Wave.Square, arp = Wave.Pluck, pad = Wave.Saw,
                                   kick = "x...x...x...x.x.", snare = "....x.......x...", hat = "x.x.x.x.x.x.x.x.", seed = 21 };
            case "Beach":
                return new Style { name = key, bpm = 126, root = 53, scale = Major, progression = new[] { 0, 5, 3, 4 }, lead = Wave.Marimba, bass = Wave.Sine, arp = Wave.Marimba,
                                   offbeatChords = true, kick = "x.....x.x.......", snare = "....x.......x...", hat = "..x...x...x...x.", swing = 0.25f, leadVolume = 0.3f, seed = 34 };
            case "Jungle":
                return new Style { name = key, bpm = 132, root = 45, scale = Dorian, progression = new[] { 0, 3, 0, 6 }, lead = Wave.Sine, bass = Wave.Square, arp = Wave.Marimba, pad = Wave.Triangle,
                                   kick = "x..x..x...x..x..", snare = "....x.......x...", hat = "x.xx.x.xx.x.x.xx", tom = "..........x..x.x", leadVolume = 0.24f, seed = 47 };
            case "Snow":
                return new Style { name = key, bpm = 150, root = 52, scale = Minor, progression = new[] { 0, 5, 2, 6 }, lead = Wave.Pulse, bass = Wave.Triangle, arp = Wave.Bell, pad = Wave.Saw,
                                   kick = "x...x...x...x...", snare = "....x.......x...", hat = "xxxxxxxxxxxxxxxx", arpVolume = 0.12f, seed = 58 };
            case "NeonCity":
                return new Style { name = key, bpm = 160, root = 45, scale = Minor, progression = new[] { 0, 5, 2, 6 }, lead = Wave.Saw, bass = Wave.Saw, arp = Wave.Square, pad = Wave.Saw,
                                   octaveBass = true, kick = "x...x...x...x...", snare = "....x.......x...", hat = "..x...x...x...x.", echo = 0.35f, leadVolume = 0.2f, bassVolume = 0.24f, seed = 69 };
            default: // Oval
                return new Style { name = key, bpm = 146, root = 48, scale = Major, progression = new[] { 0, 3, 4, 0 }, lead = Wave.Square, bass = Wave.Square, arp = Wave.Pluck,
                                   kick = "x...x...x...x...", snare = "....x.......x...", hat = "x.x.x.x.x.x.x.x.", seed = 77 };
        }
    }
}
