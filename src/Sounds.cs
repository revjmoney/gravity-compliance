using System;
using System.IO;

// Every sound is made here from arithmetic. Short and quiet.
public static class Sounds {
    const int Rate = 22050;
    static byte[] Wav(double[] mix, double gain) {
        MemoryStream s = new MemoryStream(); BinaryWriter w = new BinaryWriter(s); int n = mix.Length;
        w.Write("RIFF".ToCharArray()); w.Write(36 + n * 2); w.Write("WAVEfmt ".ToCharArray());
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(n * 2);
        for (int i = 0; i < n; i++) w.Write((short)(Math.Tanh(mix[i]) * gain));
        w.Flush(); return s.ToArray();
    }
    // The monitor turning over: a slow wooden groan that bends in pitch.
    public static byte[] Creak() {
        int n = (int)(1.4 * Rate); double[] m = new double[n]; double ph = 0; Random r = new Random(3);
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate, f = 70 + 40 * Math.Sin(t * 2.1) + 18 * Math.Sin(t * 13);
            ph += f / Rate; double saw = (ph % 1) * 2 - 1, env = Math.Min(1, t / 0.1) * Math.Min(1, (1.4 - t) / 0.3);
            m[i] = (saw * 0.6 + (r.NextDouble() * 2 - 1) * 0.15 * (Math.Sin(t * 90) > 0.7 ? 1 : 0)) * env;
        }
        return Wav(m, 9000);
    }
    public static byte[] Thud() {
        int n = (int)(0.25 * Rate); double[] m = new double[n]; Random r = new Random(5);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate, env = Math.Exp(-t * 22); m[i] = (Math.Sin(2 * Math.PI * (55 + 40 * Math.Exp(-t * 40)) * t) + (r.NextDouble() - 0.5) * 0.4 * Math.Exp(-t * 80)) * env * 1.4; }
        return Wav(m, 14000);
    }
    // Everything landing back where it belongs.
    public static byte[] Crash() {
        int n = (int)(1.1 * Rate); double[] m = new double[n]; Random r = new Random(9); double lp = 0;
        for (int i = 0; i < n; i++) {
            double t = i / (double)Rate; lp = lp * 0.7 + (r.NextDouble() * 2 - 1) * 0.3;
            m[i] = lp * 1.6 * Math.Exp(-t * 4) + Math.Sin(2 * Math.PI * 48 * t) * Math.Exp(-t * 9) * 1.2;
            foreach (double at in new[] { 0.18, 0.34, 0.47 }) if (t > at) m[i] += Math.Sin(2 * Math.PI * 70 * (t - at)) * Math.Exp(-(t - at) * 25) * 0.8;
        }
        return Wav(m, 12000);
    }
    public static byte[] Hiss(double seconds) {
        int n = (int)(Math.Max(0.2, Math.Min(4, seconds)) * Rate); double[] m = new double[n]; Random r = new Random(11); double lp = 0;
        for (int i = 0; i < n; i++) { double t = i / (double)n; lp = lp * 0.35 + (r.NextDouble() * 2 - 1) * 0.65; m[i] = lp * Math.Min(1, t * 12) * Math.Min(1, (1 - t) * 8); }
        return Wav(m, 4500);
    }
    // Modem-ish beeps for digital trouble.
    public static byte[] Chirp(int seed) {
        Random r = new Random(seed); int n = (int)(0.45 * Rate); double[] m = new double[n]; double ph = 0;
        double f0 = 600 + r.Next(1200), f1 = 300 + r.Next(2400);
        for (int i = 0; i < n; i++) {
            double t = i / (double)n, f = (i / (Rate / 20)) % 2 == 0 ? f0 + (f1 - f0) * t : f1;
            ph += f / Rate; m[i] = ((ph % 1) < 0.5 ? 0.5 : -0.5) * Math.Min(1, (1 - t) * 6);
        }
        return Wav(m, 3500);
    }
    // Doris's rubber stamp.
    public static byte[] Stamp() {
        int n = (int)(0.18 * Rate); double[] m = new double[n]; Random r = new Random(13);
        for (int i = 0; i < n; i++) { double t = i / (double)Rate; m[i] = ((r.NextDouble() * 2 - 1) * Math.Exp(-t * 120) + Math.Sin(2 * Math.PI * 110 * t) * Math.Exp(-t * 35)) * 1.5; }
        return Wav(m, 13000);
    }
}
