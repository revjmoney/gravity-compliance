using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

// Form 180-G. A plain model with its own drawing, so the upside-down mouse is only arithmetic.
// Nothing typed or drawn here is saved or read by anything, except to choose which reason Doris gives.
public class CertForm {
    public static readonly string[] Downs = { "Toward the floor", "Toward the ceiling", "Other (specify)" };
    public static readonly string[] Generic = {
        "Latitude was certified in pencil.",
        "Form 180-G must be submitted in triplicate. This was the original.",
        "Your signature leans north.",
        "The Department does not accept forms on Tuesdays. It is not Tuesday. The Department checked.",
        "Section 3 lists items that have not finished falling.",
        "Doris could not read this form because it was right side up.",
        "Please allow 6 to 8 weeks. Thank you for allowing them.",
        "The latitude given is in a hemisphere we do not currently serve.",
        "Your drain direction was certified by the drain, not by you." };
    public const string FloorReason = "Down is no longer toward the floor in your hemisphere.",
        UnsignedReason = "Unsigned forms are filed under Unsigned. Please sign.",
        EquatorReason = "The Equator is not a hemisphere. Please pick a side.",
        DrainReason = "Section 4 is mandatory. So is Clockwise.",
        OtherReason = "Other is not a direction.",
        Approval = "APPROVED. Gravity will be restored shortly. Please hold on to something.",
        Corrected = "Counterclockwise is not available south of the Equator. Corrected to Clockwise.",
        Processing = "Processing. Doris is reading it upside down.";

    readonly float s; readonly Random rnd; readonly List<string> used = new List<string>();
    public int Latitude, Drain, RejectionsLeft, Reviews;   // Drain: 0 none, 1 clockwise
    public readonly bool[] Down = new bool[3];
    public string Fallen = "", Verdict = "Complete all sections. Doris is waiting.", Stamp;
    public bool Submitted, Approved, TextFocus;
    public readonly List<List<Point>> Signature = new List<List<Point>>();
    int drag;   // 0 none, 1 slider, 2 signature

    public CertForm(float scale, int rejections, Random r) { s = scale; RejectionsLeft = Math.Max(1, rejections); rnd = r; }
    Rectangle R(int x, int y, int w, int h) { return new Rectangle((int)(x * s), (int)(y * s), (int)(w * s), (int)(h * s)); }
    public Size Size { get { return new Size((int)(520 * s), (int)(660 * s)); } }
    public Rectangle SliderRect { get { return R(40, 122, 360, 24); } }
    public Rectangle CheckRect(int i) { return R(40, 182 + i * 26, 260, 22); }
    public Rectangle TextRect { get { return R(40, 298, 440, 28); } }
    public Rectangle CwRect { get { return R(40, 366, 160, 22); } }
    public Rectangle CcwRect { get { return R(216, 366, 220, 22); } }
    public Rectangle SigRect { get { return R(40, 428, 440, 90); } }
    public Rectangle SubmitRect { get { return R(160, 586, 200, 40); } }

    public void Press(Point p) {
        if (Submitted || Approved) return;
        TextFocus = false;
        if (SliderRect.Contains(p)) { drag = 1; Slide(p); return; }
        for (int i = 0; i < 3; i++) if (CheckRect(i).Contains(p)) { Down[i] = !Down[i]; return; }
        if (TextRect.Contains(p)) { TextFocus = true; return; }
        if (CwRect.Contains(p)) { Drain = 1; return; }
        if (CcwRect.Contains(p)) { Drain = 1; Verdict = Corrected; return; }
        if (SigRect.Contains(p)) { drag = 2; Signature.Add(new List<Point> { p }); return; }
        if (SubmitRect.Contains(p)) Submit();
    }
    public void Move(Point p) {
        if (drag == 1) Slide(p);
        else if (drag == 2 && Signature.Count > 0 && Signature[Signature.Count - 1].Count < 2000) {
            Rectangle g = SigRect; Signature[Signature.Count - 1].Add(new Point(Math.Max(g.Left, Math.Min(g.Right, p.X)), Math.Max(g.Top, Math.Min(g.Bottom, p.Y))));
        }
    }
    public void Release(Point p) { Move(p); drag = 0; }
    void Slide(Point p) { Rectangle t = SliderRect; Latitude = Math.Max(0, Math.Min(90, (int)Math.Round((p.X - t.Left) * 90.0 / Math.Max(1, t.Width)))); }
    public void Key(char c) {
        if (Submitted || Approved) return;
        if (c == '\r') { Submit(); return; }
        if (!TextFocus) return;
        if (c == '\b') { if (Fallen.Length > 0) Fallen = Fallen.Substring(0, Fallen.Length - 1); }
        else if (c >= ' ' && Fallen.Length < 60) Fallen += c;
    }
    public void Submit() { if (!Submitted && !Approved) { Submitted = true; Verdict = Processing; Stamp = null; } }
    // Doris decides. Answers only pick the reason. After the set number of rejections she approves whatever it says.
    public bool Review() {
        Submitted = false; Reviews++;
        if (RejectionsLeft <= 0) { Approved = true; Verdict = Approval; Stamp = "APPROVED"; return true; }
        RejectionsLeft--;
        string why = null;
        if (Down[0] && !used.Contains(FloorReason)) why = FloorReason;
        else if (Signature.Count == 0 && !used.Contains(UnsignedReason)) why = UnsignedReason;
        else if (Latitude == 0 && !used.Contains(EquatorReason)) why = EquatorReason;
        else if (Drain == 0 && !used.Contains(DrainReason)) why = DrainReason;
        else if (Down[2] && !used.Contains(OtherReason)) why = OtherReason;
        if (why == null) { List<string> left = new List<string>(); foreach (string g in Generic) if (!used.Contains(g)) left.Add(g); why = left.Count == 0 ? Generic[0] : left[rnd.Next(left.Count)]; }
        used.Add(why); Verdict = "REJECTED. " + why; Stamp = "REJECTED";
        return false;
    }

    public Bitmap Render() {
        Size z = Size; Bitmap b = new Bitmap(z.Width, z.Height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b))
        using (Font big = new Font("Arial", 22 * s, FontStyle.Bold, GraphicsUnit.Pixel)) using (Font small = new Font("Arial", 12 * s, GraphicsUnit.Pixel))
        using (Font q = new Font("Arial", 13 * s, FontStyle.Bold, GraphicsUnit.Pixel)) using (Font body = new Font("Georgia", 14 * s, GraphicsUnit.Pixel))
        using (Font type = new Font("Courier New", 14 * s, GraphicsUnit.Pixel)) using (Font ital = new Font("Georgia", 13 * s, FontStyle.Italic, GraphicsUnit.Pixel))
        using (SolidBrush ink = new SolidBrush(Color.FromArgb(35, 32, 28))) using (Pen rule = new Pen(Color.FromArgb(140, 120, 90), Math.Max(1, s)))
        using (SolidBrush red = new SolidBrush(Color.FromArgb(170, 25, 20))) using (SolidBrush white = new SolidBrush(Color.FromArgb(255, 253, 245))) {
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.FromArgb(244, 236, 212));
            g.DrawRectangle(rule, 0, 0, z.Width - 1, z.Height - 1); g.DrawRectangle(rule, 4 * s, 4 * s, z.Width - 9 * s, z.Height - 9 * s);
            g.DrawString("FORM 180-G", big, ink, 20 * s, 14 * s);
            g.DrawString("Rev. 1995", small, ink, 400 * s, 22 * s);
            g.DrawString("Certification of Hemispheric Orientation\r\nDepartment of Gravity, Southern Division", small, ink, 20 * s, 44 * s);
            g.DrawLine(rule, 20 * s, 84 * s, 500 * s, 84 * s);
            g.DrawString("1. Certify your latitude.", q, ink, 20 * s, 96 * s);
            Rectangle t = SliderRect; g.FillRectangle(white, t.X, t.Y + t.Height / 2 - 3 * s, t.Width, 6 * s); g.DrawRectangle(rule, t.X, t.Y + t.Height / 2 - 3 * s, t.Width, 6 * s);
            float kx = t.X + t.Width * Latitude / 90f; g.FillRectangle(ink, kx - 5 * s, t.Y, 10 * s, t.Height);
            g.DrawString(Latitude + "° S", body, ink, 412 * s, 124 * s);
            g.DrawString("North is not available in your region.", ital, ink, 40 * s, 148 * s);
            g.DrawString("2. Which way is down?", q, ink, 20 * s, 164 * s);
            for (int i = 0; i < 3; i++) {
                Rectangle c = CheckRect(i); Rectangle box = new Rectangle(c.X, c.Y + (int)(3 * s), (int)(16 * s), (int)(16 * s));
                g.FillRectangle(white, box); g.DrawRectangle(rule, box);
                if (Down[i]) g.DrawString("X", q, ink, box.X + 2 * s, box.Y);
                g.DrawString(Downs[i], body, ink, c.X + 24 * s, c.Y + 2 * s);
            }
            g.DrawString("3. Has anything fallen off your desk since 9:00 AM? Itemize.", q, ink, 20 * s, 272 * s);
            Rectangle tx = TextRect; g.FillRectangle(white, tx); g.DrawRectangle(rule, tx);
            g.DrawString(Fallen + (TextFocus ? "_" : ""), type, ink, tx.X + 6 * s, tx.Y + 6 * s);
            g.DrawString("4. In which direction does your sink drain?", q, ink, 20 * s, 340 * s);
            Radio(g, CwRect, "Clockwise", Drain == 1, ink, rule, white, body);
            Radio(g, CcwRect, "Counterclockwise", false, ink, rule, white, body);
            g.DrawString("5. Signature (sign with the mouse provided).", q, ink, 20 * s, 402 * s);
            Rectangle sg = SigRect; g.FillRectangle(white, sg); g.DrawRectangle(rule, sg);
            using (Pen pen = new Pen(Color.FromArgb(20, 30, 110), 2 * s)) foreach (List<Point> st in Signature) if (st.Count > 1) g.DrawLines(pen, st.ToArray()); else if (st.Count == 1) g.FillEllipse(Brushes.Navy, st[0].X - s, st[0].Y - s, 2 * s, 2 * s);
            g.DrawString(Verdict, ital, Stamp == "REJECTED" ? red : ink, new RectangleF(20 * s, 528 * s, 480 * s, 54 * s));
            Rectangle sb = SubmitRect; g.FillRectangle(Submitted ? Brushes.Gainsboro : Brushes.LightGray, sb); g.DrawRectangle(Pens.Black, sb);
            using (StringFormat ctr = new StringFormat()) { ctr.Alignment = ctr.LineAlignment = StringAlignment.Center; g.DrawString("Submit to the Department", q, ink, sb, ctr); }
            g.DrawString("Doris, Front Desk. Window 3. Please take a number.", small, ink, 20 * s, 636 * s);
            if (Stamp != null) {
                GraphicsState st = g.Save();
                g.TranslateTransform(330 * s, 470 * s); g.RotateTransform(-14);
                Color sc = Stamp == "APPROVED" ? Color.FromArgb(190, 20, 120, 40) : Color.FromArgb(190, 180, 20, 20);
                using (Font sf = new Font("Arial Black", 30 * s, FontStyle.Bold, GraphicsUnit.Pixel)) using (SolidBrush sbr = new SolidBrush(sc)) using (Pen sp = new Pen(sc, 4 * s)) {
                    SizeF m = g.MeasureString(Stamp, sf); g.DrawRectangle(sp, -m.Width / 2 - 8 * s, -m.Height / 2 - 4 * s, m.Width + 16 * s, m.Height + 8 * s);
                    g.DrawString(Stamp, sf, sbr, -m.Width / 2, -m.Height / 2);
                }
                g.Restore(st);
            }
        }
        return b;
    }
    void Radio(Graphics g, Rectangle r, string text, bool on, Brush ink, Pen rule, Brush white, Font f) {
        RectangleF c = new RectangleF(r.X, r.Y + 3 * s, 16 * s, 16 * s);
        g.FillEllipse(white, c); g.DrawEllipse(rule, c);
        if (on) g.FillEllipse(ink, c.X + 4 * s, c.Y + 4 * s, 8 * s, 8 * s);
        g.DrawString(text, f, ink, r.X + 24 * s, r.Y + 2 * s);
    }
}

public class Piece { public Bitmap Pic; public RectangleF At, Home; public float Vy; public bool Landed; }

// One monitor during a flip: the frozen screenshot, turned over, with the windows falling off it.
public class Scene : IDisposable {
    public readonly Monitor M; public readonly Bitmap Shot, Rot, Bg, HalfShot, HalfRot; Bitmap settled; public readonly List<Piece> Pieces = new List<Piece>();
    public int W { get { return Shot.Width; } }
    public int H { get { return Shot.Height; } }
    public Scene(Monitor m, Bitmap shot, List<Rectangle> windows) {
        M = m; Shot = shot; Rot = Effects.Rotate180(shot); Bg = Copy(Rot);
        HalfShot = Half(Shot); HalfRot = Half(Rot);   // the turning animation runs at half size, stretched
        using (Graphics g = Graphics.FromImage(Bg)) using (SolidBrush slate = new SolidBrush(Color.FromArgb(38, 44, 50)))
        using (Pen chalk = new Pen(Color.FromArgb(225, 235, 235, 225), Math.Max(2, 2 * m.Scale))) {
            chalk.DashStyle = DashStyle.Dash;
            List<Rectangle> homes = new List<Rectangle>(), seen = new List<Rectangle>();
            foreach (Rectangle w in windows ?? new List<Rectangle>()) {
                if (Pieces.Count >= 12) break;
                Rectangle l = Rectangle.Intersect(new Rectangle(w.X - m.Bounds.X, w.Y - m.Bounds.Y, w.Width, w.Height), new Rectangle(0, 0, W, H));
                if (l.Width < 8 || l.Height < 8) continue;
                // Windows come front to back. One hidden behind a nearer window is not in the screenshot, so it cannot fall.
                if (seen.Exists(delegate(Rectangle n) { return n.Contains(l); })) continue;
                seen.Add(l);
                Rectangle r = new Rectangle(W - l.Right, H - l.Bottom, l.Width, l.Height);
                Piece p = new Piece(); p.Home = r; p.Pic = Rot.Clone(r, PixelFormat.Format32bppPArgb);
                float f = Math.Min(1f, Math.Min(0.6f * W / r.Width, 0.6f * H / r.Height));
                p.At = new RectangleF(r.X + r.Width * (1 - f) / 2, r.Y + r.Height * (1 - f) / 2, r.Width * f, r.Height * f);
                Pieces.Add(p); homes.Add(r);
            }
            foreach (Rectangle r in homes) g.FillRectangle(slate, r);   // what was behind them is not known, so: a chalk outline
            foreach (Rectangle r in homes) g.DrawRectangle(chalk, r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
        }
    }
    static Bitmap Copy(Bitmap s) {
        Bitmap b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) { g.CompositingMode = CompositingMode.SourceCopy; g.DrawImage(s, new Rectangle(0, 0, s.Width, s.Height)); }
        return b;
    }
    static Bitmap Half(Bitmap s) {
        Bitmap b = new Bitmap(Math.Max(1, s.Width / 2), Math.Max(1, s.Height / 2), PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.Bilinear; g.DrawImage(s, new Rectangle(0, 0, b.Width, b.Height)); }
        return b;
    }
    // The landed scene, drawn once. Callers get their own copy.
    public Bitmap Settled() { if (settled == null) settled = Frame(0); return Copy(settled); }
    float Floor(Piece p) {
        float f = 0;
        foreach (Piece o in Pieces) if (o != p && o.Landed && o.At.Right > p.At.Left + 1 && o.At.Left < p.At.Right - 1) f = Math.Max(f, o.At.Bottom);
        return f;
    }
    // "Down" is now the top of the glass. Returns true once everything has landed.
    public bool Fall(double seconds, Action thud) {
        float g = 2600f * M.Scale, bounce = 350f * M.Scale;
        for (double left = seconds; left > 1e-6; left -= 1 / 60.0) {
            float dt = (float)Math.Min(1 / 60.0, left);
            List<Piece> order = new List<Piece>(Pieces); order.Sort(delegate(Piece a, Piece b) { return a.At.Top.CompareTo(b.At.Top); });
            foreach (Piece p in order) {
                if (p.Landed) continue;
                p.Vy -= g * dt; p.At.Y += p.Vy * dt;
                float fl = Floor(p);
                if (p.At.Top <= fl) {
                    p.At.Y = fl;
                    if (Math.Abs(p.Vy) > bounce) { p.Vy = -p.Vy * 0.35f; if (thud != null) thud(); }
                    else { p.Vy = 0; p.Landed = true; }
                }
                Keep(p);
            }
        }
        return Pieces.TrueForAll(delegate(Piece p) { return p.Landed; });
    }
    void Keep(Piece p) {
        p.At.X = Math.Max(0, Math.Min(W - p.At.Width, p.At.X));
        if (p.At.Bottom > H) { p.At.Y = H - p.At.Height; }
        if (p.At.Y < 0) p.At.Y = 0;
    }
    public void Settle() {
        List<Piece> order = new List<Piece>(Pieces); order.Sort(delegate(Piece a, Piece b) { return a.At.Top.CompareTo(b.At.Top); });
        foreach (Piece p in order) if (!p.Landed) { p.At.Y = Floor(p); p.Vy = 0; p.Landed = true; Keep(p); }
    }
    // The fallen scene. back = 0..1 moves pieces back home (for restoring).
    public Bitmap Frame(double back) {
        Bitmap b = Copy(Bg);
        using (Graphics g = Graphics.FromImage(b)) {
            g.InterpolationMode = InterpolationMode.Bilinear;
            double u = back <= 0 ? 0 : 1 - Math.Pow(1 - Math.Min(1, back), 2);
            for (int i = Pieces.Count - 1; i >= 0; i--) {
                Piece p = Pieces[i]; RectangleF h = p.Home, a = p.At;
                RectangleF d = new RectangleF((float)(a.X + (h.X - a.X) * u), (float)(a.Y + (h.Y - a.Y) * u), (float)(a.Width + (h.Width - a.Width) * u), (float)(a.Height + (h.Height - a.Height) * u));
                g.DrawImage(p.Pic, d);
            }
        }
        return b;
    }
    public void Dispose() { Shot.Dispose(); Rot.Dispose(); Bg.Dispose(); HalfShot.Dispose(); HalfRot.Dispose(); if (settled != null) settled.Dispose(); foreach (Piece p in Pieces) p.Pic.Dispose(); }
}
