using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A borderless topmost window that shows one picture. Click-through ones never take focus or clicks.
public class Overlay : Form {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    // Back to the top of the always-on-top pile, without taking focus.
    public void Raise() { if (IsHandleCreated && !IsDisposed) SetWindowPos(Handle, (IntPtr)(-1), 0, 0, 0, 0, 0x13); }
    [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
    readonly bool through; Bitmap pic;
    public Action<int, Point> Pointer;   // 0 down, 1 move, 2 up; screen position
    public bool ClickThrough { get { return through; } }
    public Bitmap Picture { get { return pic; } }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            CreateParams c = base.CreateParams; c.ExStyle |= 0x8 | 0x80;   // topmost, tool window (no taskbar button)
            if (through) c.ExStyle |= 0x80000 | 0x20 | 0x08000000;           // layered, transparent to clicks, never activated
            return c;
        }
    }
    public Overlay(Rectangle at, bool clickThrough) {
        through = clickThrough; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black; DoubleBuffered = true; Bounds = at; KeyPreview = true;
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        if (through) SetLayeredWindowAttributes(Handle, 0, 255, 2);
    }
    // Takes ownership of the picture.
    // A smaller picture is stretched to fill the window: blocky for the budget looks, smooth otherwise.
    public void Present(Bitmap b) { Present(b, false); }
    public void Present(Bitmap b, bool blocky) {
        Bitmap old = pic; pic = b; pixelated = blocky; if (old != null && old != b) old.Dispose();
        if (IsDisposed) return;
        if (!Visible) Show();
        Invalidate(); Update();
    }
    bool pixelated;
    protected override void OnPaintBackground(PaintEventArgs e) { if (pic == null) base.OnPaintBackground(e); }
    protected override void OnPaint(PaintEventArgs e) {
        if (pic == null) return;
        Graphics g = e.Graphics; g.CompositingMode = CompositingMode.SourceCopy;
        Rectangle to = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
        if (pic.Size == to.Size) { g.InterpolationMode = InterpolationMode.NearestNeighbor; g.DrawImage(pic, to); return; }
        g.InterpolationMode = pixelated ? InterpolationMode.NearestNeighbor : InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(pic, to, 0, 0, pic.Width, pic.Height, GraphicsUnit.Pixel);
    }
    protected override void OnMouseDown(MouseEventArgs e) { if (Pointer != null) Pointer(0, PointToScreen(e.Location)); }
    protected override void OnMouseMove(MouseEventArgs e) { if (Pointer != null) Pointer(1, PointToScreen(e.Location)); }
    protected override void OnMouseUp(MouseEventArgs e) { if (Pointer != null) Pointer(2, PointToScreen(e.Location)); }
    public Action<Keys> KeyDownTo; public Action<char> KeyCharTo;
    protected override void OnKeyDown(KeyEventArgs e) { if (KeyDownTo != null) { KeyDownTo(e.KeyCode); e.Handled = true; } }
    protected override void OnKeyPress(KeyPressEventArgs e) { if (KeyCharTo != null) { KeyCharTo(e.KeyChar); e.Handled = true; } }
    protected override void Dispose(bool d) { if (d && pic != null) { pic.Dispose(); pic = null; } base.Dispose(d); }
}

public static class Pictures {
    static readonly Color Paper = Color.FromArgb(245, 238, 214), InkC = Color.FromArgb(40, 36, 30), Rule = Color.FromArgb(150, 130, 100);
    public static Bitmap Notice(string title, string body, float scale) {
        int w = (int)(360 * scale), pad = (int)(14 * scale);
        using (Font tf = new Font("Arial", 12f * scale, FontStyle.Bold, GraphicsUnit.Pixel))
        using (Font bf = new Font("Georgia", 14f * scale, GraphicsUnit.Pixel)) {
            Size tz, bz;
            using (Bitmap t = new Bitmap(1, 1)) using (Graphics g = Graphics.FromImage(t)) {
                tz = Size.Ceiling(g.MeasureString(title, tf, w - pad * 2)); bz = Size.Ceiling(g.MeasureString(body, bf, w - pad * 2));
            }
            int h = pad * 3 + tz.Height + bz.Height + (int)(6 * scale);
            Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) {
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Paper);
                using (Pen p = new Pen(Rule, Math.Max(1, scale))) { g.DrawRectangle(p, 0, 0, w - 1, h - 1); g.DrawRectangle(p, 3, 3, w - 7, h - 7); }
                using (SolidBrush k = new SolidBrush(Color.FromArgb(120, 30, 20))) g.DrawString(title, tf, k, new RectangleF(pad, pad, w - pad * 2, tz.Height + 2));
                using (Pen p = new Pen(Rule, 1)) g.DrawLine(p, pad, pad + tz.Height + 4 * scale, w - pad, pad + tz.Height + 4 * scale);
                using (SolidBrush k = new SolidBrush(InkC)) g.DrawString(body, bf, k, new RectangleF(pad, pad * 2 + tz.Height, w - pad * 2, bz.Height + 2));
            }
            return b;
        }
    }
    // The tray icon: a small monitor, upside down.
    public static Icon TrayIcon() {
        using (Bitmap b = new Bitmap(16, 16)) {
            using (Graphics g = Graphics.FromImage(b)) {
                g.Clear(Color.Transparent);
                g.FillRectangle(Brushes.DimGray, 6, 0, 4, 2); g.FillRectangle(Brushes.DimGray, 7, 2, 2, 2);   // stand, on top
                g.FillRectangle(Brushes.Black, 0, 4, 16, 11); g.FillRectangle(Brushes.SteelBlue, 2, 6, 12, 7);
                g.FillRectangle(Brushes.White, 3, 10, 4, 2);
            }
            IntPtr h = b.GetHicon();
            try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
        }
    }
    // An arrow pointer turned upside down, tip at (0,0) of the returned offset.
    public static void Pointer(Graphics g, Point tip, float scale) {
        PointF[] a = { new PointF(0, 0), new PointF(0, 17), new PointF(4, 13), new PointF(7, 20), new PointF(10, 19), new PointF(7, 12), new PointF(12, 12) };
        for (int i = 0; i < a.Length; i++) a[i] = new PointF(tip.X - a[i].X * scale, tip.Y - a[i].Y * scale);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.FillPolygon(Brushes.White, a);
        using (Pen p = new Pen(Color.Black, Math.Max(1, scale))) g.DrawPolygon(p, a);
    }
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr CreateCursor(IntPtr inst, int x, int y, int w, int h, byte[] and, byte[] xor);
    static Cursor blank;
    // A see-through mouse pointer for our own windows only. Nothing system-wide changes.
    public static Cursor Blank {
        get {
            if (blank == null) {
                byte[] and = new byte[128], xor = new byte[128];
                for (int i = 0; i < and.Length; i++) and[i] = 0xFF;
                IntPtr h = CreateCursor(IntPtr.Zero, 0, 0, 32, 32, and, xor);
                blank = h == IntPtr.Zero ? Cursors.Default : new Cursor(h);
            }
            return blank;
        }
    }
}
