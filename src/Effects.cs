using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public enum Kind { Snow, RollingBar, VHold, Bleed, CrtOff, BlockShift, RgbSplit, Tear, Smear, EightBit, SixteenBit, Flip }

// Pure picture functions. A screenshot goes in, a new picture of the same size comes out.
// Nothing here touches the screen, a file or the network.
public static class Effects {
    public static readonly Color[] Ega = {
        Color.FromArgb(0, 0, 0), Color.FromArgb(0, 0, 170), Color.FromArgb(0, 170, 0), Color.FromArgb(0, 170, 170),
        Color.FromArgb(170, 0, 0), Color.FromArgb(170, 0, 170), Color.FromArgb(170, 85, 0), Color.FromArgb(170, 170, 170),
        Color.FromArgb(85, 85, 85), Color.FromArgb(85, 85, 255), Color.FromArgb(85, 255, 85), Color.FromArgb(85, 255, 255),
        Color.FromArgb(255, 85, 85), Color.FromArgb(255, 85, 255), Color.FromArgb(255, 255, 85), Color.FromArgb(255, 255, 255) };
    static readonly int[] Bayer = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

    public static bool IsGlitch(Kind k) { return k <= Kind.Smear; }
    public static bool IsAnalog(Kind k) { return k <= Kind.CrtOff; }

    public static int[] Read(Bitmap b) {
        BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        int[] p = new int[b.Width * b.Height];
        try { for (int y = 0; y < b.Height; y++) Marshal.Copy(d.Scan0 + y * d.Stride, p, y * b.Width, b.Width); } finally { b.UnlockBits(d); }
        for (int i = 0; i < p.Length; i++) p[i] |= unchecked((int)0xFF000000);   // screen grabs can come back with no alpha
        return p;
    }
    public static Bitmap Write(int[] p, int w, int h) {
        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        try { for (int y = 0; y < h; y++) Marshal.Copy(p, y * w, d.Scan0 + y * d.Stride, w); } finally { b.UnlockBits(d); }
        return b;
    }

    // Small fast random numbers for noise, so a frame is the same every time for the same seed.
    struct Rng {
        uint s; public Rng(int seed) { s = (uint)seed * 2654435761u + 0x9E3779B9u; if (s == 0) s = 1; }
        public uint Next() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return s; }
        public int Below(int n) { return n <= 0 ? 0 : (int)(Next() % (uint)n); }
    }
    static double Env(double t) { return Math.Sin(Math.PI * Math.Max(0, Math.Min(1, t))); }
    static int Px(int r, int g, int b) { return unchecked((int)0xFF000000) | (Clamp(r) << 16) | (Clamp(g) << 8) | Clamp(b); }
    static int Clamp(int v) { return v < 0 ? 0 : v > 255 ? 255 : v; }
    static int R(int c) { return (c >> 16) & 255; }
    static int G(int c) { return (c >> 8) & 255; }
    static int B(int c) { return c & 255; }

    public static Bitmap Apply(Kind k, Bitmap src, Bitmap stuck, double t, int seed) {
        int w = src.Width, h = src.Height;
        if (k == Kind.CrtOff) return CrtOff(src, t);
        if (k == Kind.Flip) return Rotate180(src);
        int[] s = Read(src), o;
        switch (k) {
            case Kind.Snow: o = Snow(s, w, h, t, seed); break;
            case Kind.RollingBar: o = RollingBar(s, w, h, t, seed); break;
            case Kind.VHold: o = VHold(s, w, h, t); break;
            case Kind.Bleed: o = Bleed(s, w, h, t); break;
            case Kind.BlockShift: o = BlockShift(s, w, h, t, seed); break;
            case Kind.RgbSplit: o = RgbSplit(s, w, h, t); break;
            case Kind.Tear: o = Tear(s, w, h, t, seed); break;
            case Kind.Smear: o = Smear(s, stuck == null || stuck.Size != src.Size ? s : Stuck(stuck), w, h, t, seed); break;
            case Kind.EightBit: o = Blocky(src, true); break;
            case Kind.SixteenBit: o = Blocky(src, false); break;
            default: o = s; break;
        }
        return Write(o, w, h);
    }

    static Bitmap stuckKey; static int[] stuckPx;   // the frozen frame is read once, not every frame
    public static void Forget() { stuckKey = null; stuckPx = null; }
    static int[] Stuck(Bitmap b) { if (b != stuckKey) { stuckKey = b; stuckPx = Read(b); } return stuckPx; }
    static int[] Snow(int[] s, int w, int h, double t, int seed) {
        int[] o = new int[s.Length]; Rng r = new Rng(seed); double a = 0.25 + 0.65 * Env(t);
        for (int y = 0; y < h; y++) {
            int jitter = r.Below(9) == 0 ? r.Below(7) - 3 : 0;
            for (int x = 0; x < w; x++) {
                int c = s[y * w + Math.Max(0, Math.Min(w - 1, x + jitter))], n = (int)(r.Next() & 255);
                o[y * w + x] = Px((int)(R(c) * (1 - a) + n * a), (int)(G(c) * (1 - a) + n * a), (int)(B(c) * (1 - a) + n * a));
            }
        }
        return o;
    }
    static int[] RollingBar(int[] s, int w, int h, double t, int seed) {
        int[] o = new int[s.Length]; int band = Math.Max(1, h / 5), top = (int)((t * 1.6 % 1.0) * (h + band)) - band; Rng r = new Rng(seed);
        for (int y = 0; y < h; y++) {
            int d = y - top; double k = d >= 0 && d < band ? 0.45 + 0.55 * Math.Abs(d - band / 2.0) / (band / 2.0) : 1.0;
            for (int x = 0; x < w; x++) {
                int c = s[y * w + x], n = (int)(r.Next() & 31) - 16;
                o[y * w + x] = Px((int)(R(c) * k) + n, (int)(G(c) * k) + n, (int)(B(c) * k) + n);
            }
        }
        return o;
    }
    static int[] VHold(int[] s, int w, int h, double t) {
        int[] o = new int[s.Length]; int off = (int)(h * ((t * 2.3) % 1.0)), bar = Math.Max(1, h / 60);
        for (int y = 0; y < h; y++) {
            int sy = (y + off) % h;
            if (sy < bar) { for (int x = 0; x < w; x++) o[y * w + x] = unchecked((int)0xFF000000); continue; }
            Array.Copy(s, sy * w, o, y * w, w);
        }
        return o;
    }
    static int[] Bleed(int[] s, int w, int h, double t) {
        int[] o = new int[s.Length]; double a = Env(t); int dr = (int)(3 + 7 * a), db = (int)(2 + 4 * a), ghost = (int)(10 + 16 * a);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int i = y * w, c = s[i + x], cr = s[i + Math.Max(0, x - dr)], cb = s[i + Math.Min(w - 1, x + db)], g = s[i + Math.Max(0, x - ghost)];
            o[i + x] = Px((int)(R(cr) * 0.75 + R(g) * 0.25 + 10 * a), (int)(G(c) * 0.75 + G(g) * 0.25), (int)(B(cb) * 0.75 + B(g) * 0.25));
        }
        return o;
    }
    static void ShiftRow(int[] s, int[] o, int w, int y, int dx) {
        for (int x = 0; x < w; x++) { int sx = ((x - dx) % w + w) % w; o[y * w + x] = s[y * w + sx]; }
    }
    static int[] BlockShift(int[] s, int w, int h, double t, int seed) {
        int[] o = (int[])s.Clone(); Rng r = new Rng(seed); int n = 3 + (int)(12 * Env(t));
        for (int k = 0; k < n; k++) {
            int y0 = r.Below(h), bh = 4 + r.Below(Math.Max(1, h / 14)), dx = r.Below(Math.Max(1, w / 3)) - w / 6, tint = r.Below(3);
            for (int y = y0; y < Math.Min(h, y0 + bh); y++) {
                ShiftRow(s, o, w, y, dx);
                for (int x = 0; x < w; x++) { int c = o[y * w + x]; o[y * w + x] = tint == 0 ? Px(R(c) + 60, G(c), B(c)) : tint == 1 ? Px(R(c), G(c) + 50, B(c)) : c; }
            }
        }
        return o;
    }
    static int[] RgbSplit(int[] s, int w, int h, double t) {
        int[] o = new int[s.Length]; double a = Env(t); int dx = (int)(4 + 18 * a), dy = (int)(2 * a);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            int cr = s[y * w + Math.Max(0, x - dx)], cg = s[y * w + x], cb = s[Math.Min(h - 1, y + dy) * w + Math.Min(w - 1, x + dx)];
            o[y * w + x] = Px(R(cr), G(cg), B(cb));
        }
        return o;
    }
    static int[] Tear(int[] s, int w, int h, double t, int seed) {
        int[] o = new int[s.Length]; Rng r = new Rng(seed); int cuts = 2 + r.Below(3), dx = 0, next = h / (cuts + 1);
        for (int y = 0; y < h; y++) {
            if (y == next) { dx += (int)((r.Below(81) - 40) * (0.4 + Env(t))); next += 1 + r.Below(Math.Max(1, 2 * h / (cuts + 1))); }
            ShiftRow(s, o, w, y, dx);
        }
        return o;
    }
    static int[] Smear(int[] s, int[] stuck, int w, int h, double t, int seed) {
        int[] o = (int[])stuck.Clone(); const int bs = 16; Rng r = new Rng(seed / 1000 + 77);
        int bw = (w + bs - 1) / bs; int[] vx = new int[bw], vy = new int[bw];
        for (int i = 0; i < bw; i++) { vx[i] = r.Below(7) - 3; vy[i] = r.Below(5) - 1; }
        double grab = Math.Min(1, t * 1.3); Rng pick = new Rng(seed / 1000 + 5);
        for (int by = 0; by < h; by += bs) for (int bx = 0; bx < w; bx += bs) {
            if ((pick.Next() & 1023) / 1023.0 > grab) continue;
            int c = bx / bs, mx = (int)(vx[c] * t * 40), my = (int)(vy[c] * t * 40);
            for (int y = by; y < Math.Min(h, by + bs); y++) for (int x = bx; x < Math.Min(w, bx + bs); x++) {
                int sx = Math.Max(0, Math.Min(w - 1, x - mx)), sy = Math.Max(0, Math.Min(h - 1, y - my));
                o[y * w + x] = s[sy * w + sx];
            }
        }
        return o;
    }
    static readonly int[] EgaR = new int[16], EgaG = new int[16], EgaB = new int[16], EgaPx = new int[16];
    static Effects() { for (int i = 0; i < 16; i++) { EgaR[i] = Ega[i].R; EgaG[i] = Ega[i].G; EgaB[i] = Ega[i].B; EgaPx[i] = Ega[i].ToArgb(); } }
    // The budget looks at one pixel per block (16 colors in 4x4 blocks, or 252 colors in 2x2 blocks).
    // The overlay stretches the small picture back up with hard edges, which is much cheaper than drawing every pixel.
    public static Bitmap Budget(Bitmap src, bool eight) {
        int bs = eight ? 4 : 2, w = src.Width, h = src.Height, sw = (w + bs - 1) / bs, sh = (h + bs - 1) / bs;
        int[] s = Read(src), o = new int[sw * sh];
        for (int by = 0; by < sh; by++) for (int bx = 0; bx < sw; bx++) {
            int sr = 0, sg = 0, sb = 0, n = 0, y1 = Math.Min(h, by * bs + bs), x1 = Math.Min(w, bx * bs + bs);
            for (int y = by * bs; y < y1; y++) for (int x = bx * bs; x < x1; x++) { int c = s[y * w + x]; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; n++; }
            int bay = Bayer[(by & 3) * 4 + (bx & 3)];
            if (eight) {
                int d = (bay - 8) * 5, r = sr / n + d, g = sg / n + d, b = sb / n + d, best = 0, bestD = int.MaxValue;
                for (int i = 0; i < 16; i++) {
                    int er = r - EgaR[i], eg = g - EgaG[i], eb = b - EgaB[i], e = er * er * 3 + eg * eg * 4 + eb * eb * 2;
                    if (e < bestD) { bestD = e; best = i; }
                }
                o[by * sw + bx] = EgaPx[best];
            } else {
                double d = (bay - 7.5) / 16.0;
                o[by * sw + bx] = Px(Level(sr / n, 5, d), Level(sg / n, 6, d), Level(sb / n, 5, d));
            }
        }
        return Write(o, sw, sh);
    }
    static int[] Blocky(Bitmap src, bool eight) {
        int bs = eight ? 4 : 2, w = src.Width, h = src.Height;
        using (Bitmap small = Budget(src, eight)) {
            int[] p = Read(small), o = new int[w * h]; int sw = small.Width;
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) o[y * w + x] = p[(y / bs) * sw + x / bs];
            return o;
        }
    }
    static int Level(int v, int steps, double d) { int l = (int)Math.Floor(v / 255.0 * steps + 0.5 + d * 0.9); l = Math.Max(0, Math.Min(steps, l)); return l * 255 / steps; }

    // The old tube switching off: squash to a line, shrink to a dot, fade.
    static Bitmap CrtOff(Bitmap src, double t) {
        int w = src.Width, h = src.Height; Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) {
            g.Clear(Color.Black);
            if (t < 0.4) {
                double k = 1 - t / 0.4; int lh = Math.Max(2, (int)(h * k * k));
                g.DrawImage(src, new Rectangle(0, (h - lh) / 2, w, lh));
                using (SolidBrush glow = new SolidBrush(Color.FromArgb((int)(170 * (1 - k)), 255, 255, 255))) g.FillRectangle(glow, 0, (h - lh) / 2, w, lh);
            } else if (t < 0.7) {
                double k = 1 - (t - 0.4) / 0.3; int lw = Math.Max(3, (int)(w * k * k)), lh = Math.Max(2, h / 300 + 1);
                g.FillRectangle(Brushes.White, (w - lw) / 2, (h - lh) / 2, lw, lh);
            } else {
                int a = (int)(255 * Math.Max(0, 1 - (t - 0.7) / 0.3)), r = Math.Max(2, Math.Min(w, h) / 200 + 2);
                using (SolidBrush dot = new SolidBrush(Color.FromArgb(a, 255, 255, 255))) g.FillEllipse(dot, w / 2 - r, h / 2 - r, r * 2, r * 2);
            }
        }
        return b;
    }

    public static Bitmap Rotate180(Bitmap src) {
        int[] s = Read(src); Array.Reverse(s); return Write(s, src.Width, src.Height);
    }
    // Turn the picture about its center. Corners outside it are black.
    public static Bitmap Rotate(Bitmap src, double degrees) {
        int w = src.Width, h = src.Height; Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) {
            g.Clear(Color.Black); g.InterpolationMode = InterpolationMode.Bilinear;
            g.TranslateTransform(w / 2f, h / 2f); g.RotateTransform((float)degrees); g.TranslateTransform(-w / 2f, -h / 2f);
            g.DrawImage(src, 0, 0, w, h);
        }
        return b;
    }
}
