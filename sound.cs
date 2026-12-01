using System;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;

namespace TicTacToe;

public static class Sound
{
    private const int Rate = 22050;
    private static readonly string Dir = Path.Combine(Path.GetTempPath(), "TicTacToeSounds");
    private static readonly string[] Effects = { "o", "x", "win", "lose", "draw", "click" };
    private static SoundPlayer bgm;
    private static bool ready;
    private static bool enabled = true;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder ret, int retLen, IntPtr hwnd);

    public static bool Enabled => enabled;

    public static void Init()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            Save("o", Pop(500, 900, 0.14, 0.55));
            Save("x", Pop(900, 350, 0.12, 0.55));
            Save("click", Pop(600, 900, 0.06, 0.4));
            Save("win", Seq(Note(523, 0.12, 0.5), Note(659, 0.12, 0.5), Note(784, 0.12, 0.5), Note(1047, 0.4, 0.5)));
            Save("lose", Seq(Note(392, 0.18, 0.5), Note(349, 0.18, 0.5), Note(311, 0.18, 0.5), Note(262, 0.5, 0.5)));
            Save("draw", Seq(Note(523, 0.15, 0.5), Note(440, 0.35, 0.5)));
            Save("bgm", MakeMusic());

            foreach (string name in Effects)
                mciSendString($"open \"{Path.Combine(Dir, name + ".wav")}\" type waveaudio alias ttt_{name}", null, 0, IntPtr.Zero);

            ready = true;
        }
        catch
        {
            ready = false;
        }
    }

    public static void Play(string name)
    {
        if (!ready || !enabled) return;
        mciSendString($"seek ttt_{name} to start", null, 0, IntPtr.Zero);
        mciSendString($"play ttt_{name}", null, 0, IntPtr.Zero);
    }

    public static void StartMusic()
    {
        if (!ready || !enabled) return;
        try
        {
            bgm = new SoundPlayer(Path.Combine(Dir, "bgm.wav"));
            bgm.Load();
            bgm.PlayLooping();
        }
        catch
        {
        }
    }

    public static void SetEnabled(bool value)
    {
        enabled = value;
        if (value) StartMusic();
        else bgm?.Stop();
    }

    public static void Shutdown()
    {
        try
        {
            bgm?.Stop();
            foreach (string name in Effects)
                mciSendString($"close ttt_{name}", null, 0, IntPtr.Zero);
            Directory.Delete(Dir, true);
        }
        catch
        {
        }
    }

    private static float[] Pop(double f0, double f1, double dur, double vol)
    {
        int n = (int)(dur * Rate);
        var buf = new float[n];
        double phase = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)n;
            double f = f0 * Math.Pow(f1 / f0, t);
            phase += 2 * Math.PI * f / Rate;
            double env = Math.Exp(-4 * t) * Math.Min(1.0, i / 60.0);
            buf[i] = (float)(Math.Sin(phase) * env * vol);
        }
        return buf;
    }

    private static float[] Note(double freq, double dur, double vol)
    {
        int n = (int)(dur * Rate);
        var buf = new float[n];
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate;
            double env = Math.Min(1.0, t / 0.01) * Math.Exp(-3.0 * t / dur);
            double s = Math.Sin(2 * Math.PI * freq * t) + 0.25 * Math.Sin(4 * Math.PI * freq * t);
            buf[i] = (float)(s * env * vol * 0.8);
        }
        return buf;
    }

    private static float[] Seq(params float[][] parts)
    {
        int total = 0;
        foreach (var p in parts) total += p.Length;
        var buf = new float[total];
        int pos = 0;
        foreach (var p in parts)
        {
            Array.Copy(p, 0, buf, pos, p.Length);
            pos += p.Length;
        }
        return buf;
    }

    private static double Freq(int midi) => 440.0 * Math.Pow(2, (midi - 69) / 12.0);

    private static void AddNote(float[] buf, int start, double freq, double dur, double vol, double decay)
    {
        int n = (int)(dur * Rate);
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate;
            double env = Math.Min(1.0, t / 0.01) * Math.Exp(-decay * t);
            double s = Math.Sin(2 * Math.PI * freq * t) + 0.2 * Math.Sin(4 * Math.PI * freq * t);
            buf[(start + i) % buf.Length] += (float)(s * env * vol);
        }
    }

    private static float[] MakeMusic()
    {
        int[][] chords =
        {
            new[] {60, 64, 67, 72},
            new[] {57, 60, 64, 69},
            new[] {53, 57, 60, 65},
            new[] {55, 59, 62, 67}
        };
        int[] pattern = { 0, 1, 2, 3, 2, 1, 2, 1 };
        int step = (int)(0.375 * Rate);
        var buf = new float[chords.Length * pattern.Length * step];

        for (int b = 0; b < chords.Length; b++)
        {
            AddNote(buf, b * pattern.Length * step, Freq(chords[b][0] - 12), 3.0, 0.16, 1.0);
            for (int k = 0; k < pattern.Length; k++)
                AddNote(buf, (b * pattern.Length + k) * step, Freq(chords[b][pattern[k]]), 1.0, 0.12, 4.0);
        }

        float peak = 0.01f;
        foreach (float v in buf) peak = Math.Max(peak, Math.Abs(v));
        float gain = 0.6f / peak;
        for (int i = 0; i < buf.Length; i++) buf[i] *= gain;
        return buf;
    }

    private static void Save(string name, float[] samples)
    {
        using var fs = new FileStream(Path.Combine(Dir, name + ".wav"), FileMode.Create, FileAccess.Write);
        using var w = new BinaryWriter(fs);
        int dataLen = samples.Length * 2;
        w.Write(Encoding.ASCII.GetBytes("RIFF"));
        w.Write(36 + dataLen);
        w.Write(Encoding.ASCII.GetBytes("WAVE"));
        w.Write(Encoding.ASCII.GetBytes("fmt "));
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(Rate);
        w.Write(Rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data"));
        w.Write(dataLen);
        foreach (float s in samples)
        {
            float c = Math.Max(-1f, Math.Min(1f, s));
            w.Write((short)(c * 32767));
        }
    }
}