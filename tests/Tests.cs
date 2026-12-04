using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A pretend PC: Rev's two monitors, fake screenshots and windows, and every window kept far off-screen.
class FakeShell : IShell {
    public List<Monitor> Mons = new List<Monitor> { new Monitor(new Rectangle(0, 0, 1920, 1080), 1.25f), new Monitor(new Rectangle(-1360, 0, 1360, 768), 1f) };
    public List<Rectangle> Wins = new List<Rectangle>();
    public bool Live = true, QuitFree = true, OfficeHeld, Disposed, ExcludeOk = true, Full = false;
    public bool Quiet; public int QuietChecks;
    public bool OfficeQuiet() { QuietChecks++; return Quiet; }
    public int Idle, QuitHeld, EscHeld, Broadcasts, Plays, Captures, Held; public string Dir; public ContextMenuStrip Menu;
    public Point Cur = new Point(500, 400);
    public List<Monitor> Monitors() { return new List<Monitor>(Mons); }
    public Bitmap Capture(Monitor m) {
        Captures++; Bitmap b = new Bitmap(m.Bounds.Width, m.Bounds.Height, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.Teal); g.FillRectangle(Brushes.Orange, 0, 0, b.Width / 3, b.Height / 4); }
        return b;
    }
    public bool LiveCapture { get { return Live; } }
    public List<Rectangle> Windows(Monitor m) { List<Rectangle> l = new List<Rectangle>(); foreach (Rectangle r in Wins) if (m.Bounds.Contains(r.X + r.Width / 2, r.Y + r.Height / 2)) l.Add(Rectangle.Intersect(r, m.Bounds)); return l; }
    public int IdleSeconds { get { return Idle; } }
    public bool FullScreen() { return Full; }
    public Point Cursor { get { return Cur; } }
    public Point Offset { get { return new Point(-30000, -30000); } }
    public bool MayActivate { get { return false; } }
    public bool RegisterQuit(IntPtr h) { if (QuitFree) QuitHeld++; return QuitFree; }
    public void UnregisterQuit(IntPtr h) { QuitHeld--; }
    public bool OfficeHolds() { return OfficeHeld; }
    public void HoldOffice() { Held++; }
    public void BroadcastLeave() { Broadcasts++; }
    public int LeaveMessage { get { return 0xC0DE; } }
    public bool RegisterEsc(IntPtr h) { if (EscOk) EscHeld++; return EscOk; }
    public void UnregisterEsc(IntPtr h) { EscHeld--; }
    public void Play(byte[] w) { Plays++; }
    public void ShowTray(ContextMenuStrip m, Icon i, string t) { Menu = m; }
    public string SettingsDir { get { return Dir; } }
    public bool Exclude(IntPtr h) { return ExcludeOk; }
    public int Focused; public bool EscOk = true;
    public void Focus(IntPtr h) { Focused++; }
    public void Dispose() { Disposed = true; }
}

static class Tests {
    static int passes, fails, dirs; static DateTime clock = new DateTime(2026, 12, 3, 9, 0, 0); static string root;
    static void Ok(bool b, string what) { if (b) passes++; else { fails++; Console.WriteLine("FAIL " + what); } }
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    class Rig {
        public FakeShell S = new FakeShell(); public App A;
        public Rig() { S.Dir = Path.Combine(root, "s" + (++dirs)); }
        public Rig Go() { A = new App(S, delegate { return clock; }, new Random(7)); Ok(A.Start(), "starts"); return this; }
        public void Run(double sec, double step) { for (double i = 0; i < sec - 1e-9; i += step) { clock = clock.AddSeconds(step); A.Tick(); Application.DoEvents(); } }
        public void Key(int id) { SendMessage(A.HostHandle, 0x312, (IntPtr)id, IntPtr.Zero); }
        public FlipIncident Flip { get { return A.Cur as FlipIncident; } }
        public void Until(Stage s) { for (int i = 0; i < 400 && Flip != null && Flip.Stage != s; i++) Run(0.25, 0.25); Ok(Flip != null && Flip.Stage == s, "reached stage " + s); }
        public void Gone(string what) {
            Ok(A.Ended && A.Cur == null && S.QuitHeld == 0 && S.EscHeld == 0 && S.Disposed, what + ": ended, keys released");
            Application.DoEvents(); Ok(Application.OpenForms.Count == 0, what + ": no window left (" + Application.OpenForms.Count + ")");
        }
        public void Calm(string what) {
            Application.DoEvents();
            Ok(A.Cur == null && S.EscHeld == 0, what + ": incident over, Esc released");
            int open = 0; foreach (Form f in Application.OpenForms) if (f is Overlay && !A.Notices.Exists(delegate(NoticeWin n) { return n.Win == f; })) open++;
            Ok(open == 0, what + ": only notices left on screen");
        }
        // Click on the form where the user means to, by moving the real mouse to the mirrored spot.
        public void ClickForm(Rectangle r) {
            FlipIncident f = Flip; Point want = new Point(f.FormAt.X + r.X + r.Width / 2, f.FormAt.Y + r.Y + r.Height / 2);
            Point real = FlipIncident.Mirror(want, f.FormCenter); S.Cur = real;
            f.PointerAt(0, real); f.PointerAt(2, real);
        }
    }

    static Bitmap Noise(int w, int h, int seed) {
        Random r = new Random(seed); Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) b.SetPixel(x, y, Color.FromArgb(r.Next(256), r.Next(256), r.Next(256)));
        return b;
    }

    static void EffectsTests() {
        using (Bitmap b = Noise(7, 5, 1)) using (Bitmap o = Effects.Rotate180(b)) {
            bool same = true;
            for (int y = 0; y < 5; y++) for (int x = 0; x < 7; x++) if (b.GetPixel(x, y).ToArgb() != o.GetPixel(6 - x, 4 - y).ToArgb()) same = false;
            Ok(same, "rotate 180 is exact");
        }
        using (Bitmap b = Noise(64, 48, 2)) using (Bitmap o = Effects.Apply(Kind.EightBit, b, null, 0, 1)) {
            HashSet<int> ega = new HashSet<int>(); foreach (Color c in Effects.Ega) ega.Add(c.ToArgb());
            bool inPal = true, uniform = true;
            for (int y = 0; y < 48; y++) for (int x = 0; x < 64; x++) {
                int c = o.GetPixel(x, y).ToArgb(); if (!ega.Contains(c)) inPal = false;
                if (c != o.GetPixel(x / 4 * 4, y / 4 * 4).ToArgb()) uniform = false;
            }
            Ok(inPal, "8-bit uses only the 16 colors"); Ok(uniform, "8-bit blocks are 4x4");
        }
        using (Bitmap b = Noise(40, 30, 3)) using (Bitmap o = Effects.Apply(Kind.SixteenBit, b, null, 0, 1)) {
            HashSet<int> cols = new HashSet<int>(); for (int y = 0; y < 30; y++) for (int x = 0; x < 40; x++) cols.Add(o.GetPixel(x, y).ToArgb());
            Ok(cols.Count <= 256, "16-bit stays inside 256 colors");
        }
        foreach (Size z in new[] { new Size(1, 1), new Size(3, 2), new Size(1360, 768) })
            using (Bitmap b = Noise(Math.Min(z.Width, 64), Math.Min(z.Height, 64), 4)) using (Bitmap src = new Bitmap(b, z))
                foreach (Kind k in Enum.GetValues(typeof(Kind))) foreach (double t in new[] { 0, 0.3, 0.5, 0.99 }) {
                    string err = null; Size got = Size.Empty;
                    try { using (Bitmap o = Effects.Apply(k, src, src, t, 42)) got = o.Size; } catch (Exception e) { err = e.Message; }
                    Ok(err == null && got == z, k + " on " + z + " at " + t + (err != null ? ": " + err : ""));
                }
        using (Bitmap b = Noise(1360, 768, 6)) using (Bitmap e = Effects.Budget(b, true)) using (Bitmap s = Effects.Budget(b, false))
            Ok(e.Size == new Size(340, 192) && s.Size == new Size(680, 384), "budget looks are drawn small, one pixel per block");
        using (Bitmap b = Noise(7, 5, 7)) using (Bitmap e = Effects.Budget(b, true)) Ok(e.Size == new Size(2, 2), "budget rounds odd sizes up");
        using (Bitmap b = Noise(200, 100, 5)) using (Bitmap o = Effects.Apply(Kind.CrtOff, b, null, 0.5, 1))
            Ok(o.GetPixel(0, 0).ToArgb() == Color.Black.ToArgb() && o.GetPixel(199, 99).ToArgb() == Color.Black.ToArgb(), "CRT power-off has black corners");
        using (Bitmap b = new Bitmap(10, 10, PixelFormat.Format32bppRgb)) { int[] p = Effects.Read(b); Ok(Array.TrueForAll(p, delegate(int v) { return (v >> 24 & 255) == 255; }), "screenshots are made opaque"); }
    }

    static void ScheduleTests() {
        DateTime t0 = clock;
        Schedule s = new Schedule(Severity.Hostile, new Random(1), t0); int any = 0;
        for (int i = 1; i < 600; i++) if (s.Due(t0.AddSeconds(i), true, false, false) != Event.None) any++;
        Ok(any == 0, "nothing in the first 10 minutes");
        s = new Schedule(Severity.Hostile, new Random(2), t0); any = 0;
        for (int i = 1; i < 36000; i++) if (s.Due(t0.AddSeconds(i), false, false, false) != Event.None) any++;
        Ok(any == 0, "nothing while the user is away");
        s = new Schedule(Severity.Hostile, new Random(3), t0); any = 0;
        for (int i = 1; i < 36000; i++) if (s.Due(t0.AddSeconds(i), true, true, false) != Event.None) any++;
        Ok(any == 0, "nothing while a full-screen app is in front");
        foreach (Severity sv in Enum.GetValues(typeof(Severity))) {
            int[] n = new int[4]; s = new Schedule(sv, new Random(4), t0); const int hours = 200;
            for (int i = 1; i < hours * 3600; i++) n[(int)s.Due(t0.AddSeconds(i), true, false, false)]++;
            double[][] want = { new[] { 1, 0.25, 0.125 }, new[] { 3, 0.5, 0.25 }, new[] { 12, 2.0, 1 } };
            for (int k = 1; k <= 3; k++) {
                double rate = n[k] / (double)hours, w = want[(int)sv][k - 1];
                Ok(rate > w * 0.5 && rate < w * 1.5, sv + " " + (Event)k + " rate " + rate.ToString("0.00") + " near " + w);
            }
        }
        s = new Schedule(Severity.Hostile, new Random(5), t0); any = 0;
        for (int i = 1; i < 36000; i++) if (s.Due(t0.AddSeconds(i), true, false, true) != Event.None) any++;
        Ok(any == 0, "nothing while an incident is running");
    }

    static void QuitTests() {
        Rig r = new Rig().Go(); Ok(r.A.Holder && r.S.Held == 1 && r.S.QuitHeld == 1, "first Office program holds the key");
        r.Key(95); Ok(r.S.Broadcasts == 1, "holder tells the others to leave"); r.Gone("Ctrl+Alt+Q");
        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = true; r.Go(); Ok(!r.A.Holder, "starts as a listener when Quillington holds the key");
        SendMessage(r.A.HostHandle, 0xC0DE, IntPtr.Zero, IntPtr.Zero); r.Gone("leave broadcast");
        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = true; r.Go(); r.Run(3, 1); Ok(!r.A.Holder, "listener waits");
        r.S.QuitFree = true; r.Run(3, 1); Ok(r.A.Holder && r.S.Held == 1, "listener takes over the key when it is free"); r.Key(95); r.Gone("after takeover");
        r = new Rig(); r.S.QuitFree = false; r.S.OfficeHeld = false; r.A = new App(r.S, delegate { return clock; }, new Random(1));
        Ok(!r.A.Start() && r.S.Menu == null, "refuses to start when another program owns the key"); Application.DoEvents(); Ok(Application.OpenForms.Count == 0, "refusal leaves no window");
        r = new Rig().Go(); r.A.Run(Kind.Flip); r.Run(5, 0.5); r.Key(95); r.Gone("quit during a flip");
    }

    static void LiveTests() {
        Rig r = new Rig().Go();
        r.A.Run(Kind.Snow); LiveIncident li = r.A.Cur as LiveIncident;
        Ok(li != null && li.Overlays.Count == 2 && r.S.EscHeld == 1, "glitch covers both monitors and borrows Esc");
        for (int i = 0; li != null && i < 2; i++) { Rectangle want = r.S.Mons[i].Bounds; want.Offset(r.S.Offset); Ok(li.Overlays[i].Bounds == want && li.Overlays[i].ClickThrough, "overlay " + i + " sits on its monitor and lets clicks through"); }
        Ok(li != null && li.Live && li.Seconds >= 1 && li.Seconds <= 3, "glitch is live and 1 to 3 seconds");
        r.Run(3.2, 0.4); r.Calm("glitch"); Ok(r.A.LastNotice.Contains("Action is never required of you"), "glitch notice");
        Ok(File.ReadAllText(Path.Combine(r.S.Dir, "settings.txt")).Contains("incident=1"), "incident number saved");
        r.A.Run(Kind.EightBit); li = r.A.Cur as LiveIncident; Ok(li != null && li.Seconds == 60, "8-bit lasts a minute");
        Ok(r.A.LastNotice.Contains("1987 budget"), "budget notice");
        r.Run(58, 2); Ok(r.A.Cur != null, "still 8-bit at 58 s"); r.Run(2, 1); r.Calm("8-bit"); Ok(r.A.LastNotice.Contains("do not get used to it"), "upgrade notice");
        r.A.Run(Kind.Tear); r.Run(0.5, 0.5); r.Key(96); r.Calm("Esc during a glitch"); Ok(r.A.LastNotice == App.Unauthorized, "Esc is noted");
        r.Run(10, 1); Ok(r.A.Notices.Count == 0, "notices go away");
        r.S.Live = false; r.A.Run(Kind.SixteenBit); Ok(r.A.Cur == null && r.A.LastNotice == App.NoBudget, "no downgrade without live capture");
        r.A.Run(Kind.RgbSplit); li = r.A.Cur as LiveIncident; Ok(li != null && !li.Live, "old Windows: glitch uses one still picture"); r.Run(3.2, 0.4); r.Calm("still glitch");
        r.S.Live = true; r.S.ExcludeOk = false; r.A.Run(Kind.Bleed); li = r.A.Cur as LiveIncident; Ok(li != null && !li.Live, "if hiding from screenshots fails, no live capture");
        int caps = r.S.Captures; r.Run(3.2, 0.4); Ok(r.S.Captures == caps, "and no more screenshots are taken"); r.Calm("fallback");
        r.S.ExcludeOk = true; r.S.Mons.RemoveAt(1); r.A.Run(Kind.VHold); li = r.A.Cur as LiveIncident; Ok(li != null && li.Overlays.Count == 1, "a monitor unplugged: one overlay"); r.Run(3.2, 0.4); r.Calm("one monitor");
        foreach (Kind k in App.Glitches) { r.A.Run(k); r.Run(3.2, 0.4); r.Calm(k.ToString()); }
        r.A.Set.Mute = true; int plays = r.S.Plays; r.A.Run(Kind.Smear); r.Run(3.2, 0.4); Ok(r.S.Plays == plays, "mute is silent");
        r.A.Run(Kind.Snow); r.Run(0.4, 0.4); r.Key(95); r.Gone("quit during a glitch");
    }

    static void FormTests() {
        Ok(FlipIncident.Mirror(new Point(10, 20), new Point(100, 100)) == new Point(190, 180), "mirror through the center");
        CertForm f = new CertForm(1.25f, 2, new Random(1));
        Rectangle t = f.SliderRect; f.Press(new Point(t.Right - 1, t.Y + 5)); f.Release(new Point(t.Right + 500, t.Y + 5)); Ok(f.Latitude == 90, "latitude stops at 90 S");
        f.Press(new Point(t.X + 2, t.Y + 5)); f.Move(new Point(t.X - 300, t.Y)); f.Release(new Point(t.X - 300, t.Y)); Ok(f.Latitude == 0, "latitude never goes north");
        Rectangle c = f.CcwRect; f.Press(new Point(c.X + 5, c.Y + 5)); Ok(f.Drain == 1 && f.Verdict == CertForm.Corrected, "counterclockwise is corrected to clockwise");
        c = f.CheckRect(0); f.Press(new Point(c.X + 5, c.Y + 5)); Ok(f.Down[0], "floor ticked");
        f.Press(new Point(f.TextRect.X + 4, f.TextRect.Y + 4)); foreach (char ch in "staplxx\b\ber") f.Key(ch); Ok(f.Fallen == "stapler", "typing and backspace");
        for (int i = 0; i < 100; i++) f.Key('x'); Ok(f.Fallen.Length == 60, "itemized list is capped");
        f.Submit(); Ok(f.Submitted && !f.Review() && f.Verdict.Contains(CertForm.FloorReason), "floor is rejected first");
        f.Submit(); Ok(!f.Review() && f.Verdict.Contains(CertForm.UnsignedReason), "then the missing signature");
        f.Submit(); Ok(f.Review() && f.Approved && f.Stamp == "APPROVED", "then approved");
        f.Key('z'); Ok(!f.Fallen.EndsWith("z"), "an approved form is locked");
        for (int n = 1; n <= 3; n++) {
            CertForm g = new CertForm(1f, n, new Random(n)); int rej = 0;
            for (int i = 0; i < 10 && !g.Approved; i++) { g.Submit(); if (!g.Review()) rej++; }
            Ok(rej == n && g.Approved, "exactly " + n + " rejections, then approval");
        }
        using (Bitmap b = new CertForm(1.25f, 1, new Random(1)).Render()) Ok(b.Width == 650 && b.Height == 825, "form drawn at 125%");
        foreach (string s in CertForm.Generic) Ok(s.IndexOf('—') < 0 && !s.Contains("--"), "no dashes: " + s);
    }

    static void FlipTests() {
        Rig r = new Rig(); r.S.Wins.AddRange(new[] {
            new Rectangle(100, 100, 600, 400), new Rectangle(0, 0, 1920, 1080),       // a window, a maximized one
            new Rectangle(-1200, 50, 500, 300), new Rectangle(5000, 5000, 100, 100),    // one on the left monitor, one nowhere
            new Rectangle(300, 300, 0, 0),                                             // junk
            new Rectangle(200, 150, 300, 200) });                                      // hidden behind the first window
        r.Go(); r.A.Run(Kind.Flip);
        Ok(r.Flip != null && r.Flip.Stage == Stage.Notice && r.A.LastNotice.Contains("Southern Hemisphere"), "flip starts with the notice");
        r.Until(Stage.Turn);
        Ok(r.Flip.Scenes.Count == 2 && r.Flip.Overlays.Count == 2 && !r.Flip.Overlays[0].ClickThrough, "both monitors covered, clicks blocked");
        for (int i = 0; i < 2; i++) { Rectangle want = r.S.Mons[i].Bounds; want.Offset(r.S.Offset); Ok(r.Flip.Overlays[i].Bounds == want, "flip overlay " + i + " on its monitor"); }
        Ok(r.Flip.Scenes[0].Pieces.Count == 2 && r.Flip.Scenes[1].Pieces.Count == 1, "windows sorted onto their monitors, junk ignored");
        r.Until(Stage.Form);
        foreach (Scene s in r.Flip.Scenes) foreach (Piece p in s.Pieces) {
            Ok(p.Landed && p.At.Left >= 0 && p.At.Top >= 0 && p.At.Right <= s.W + 0.5 && p.At.Bottom <= s.H + 0.5, "fallen window inside its monitor " + p.At);
        }
        Ok(r.Flip.Scenes[0].Pieces[1].At.Width <= 1920 * 0.61, "a maximized window shrinks as it falls");
        Ok(r.Flip.Scenes[0].Pieces.Exists(delegate(Piece p) { return p.At.Top < 1; }), "something lands on the new floor (the top)");
        Ok(r.Flip.FormMon == 0, "form opens where the pointer is");
        Ok(r.S.Focused >= 2, "the flip takes the keyboard when it covers the screen and when the form opens");
        int need = r.Flip.Form.RejectionsLeft;
        r.ClickForm(r.Flip.Form.CwRect); Ok(r.Flip.Form.Drain == 1, "the upside-down mouse ticks Clockwise");
        Point real = r.S.Cur; Point fake = r.Flip.Fake; Ok(fake == FlipIncident.Mirror(real, r.Flip.FormCenter), "drawn pointer is the mirror of the real one");
        r.S.Cur = new Point(r.Flip.FormCenter.X, r.Flip.FormCenter.Y - 50); r.Run(0.25, 0.25); Ok(r.Flip.Fake.Y == r.Flip.FormCenter.Y + 50, "moving up moves the pointer down");
        r.Flip.PointerAt(0, new Point(r.Flip.FormCenter.X + 4000, r.Flip.FormCenter.Y)); Ok(r.Flip.Stage == Stage.Form, "a click off the form does nothing");
        int rej = 0;
        for (int i = 0; i < 6 && r.Flip.Stage != Stage.Approved; i++) {
            r.ClickForm(r.Flip.Form.SubmitRect); Ok(r.Flip.Stage == Stage.Processing, "submit goes to Doris");
            r.Run(1.75, 0.25); if (r.Flip.Stage == Stage.Form) { rej++; Ok(r.Flip.Form.Verdict.StartsWith("REJECTED"), "rejection shown"); }
        }
        Ok(rej == need && rej >= 1 && rej <= 3, "Doris rejected " + rej + " times, as chosen");
        r.Until(Stage.Restore); r.Run(2.5, 0.25); r.Calm("flip");
        Ok(r.A.Set.Probation == 1 && r.A.LastNotice.Contains("probation (1st offense)"), "receipt and probation");
        Ok(r.S.Plays > 3, "creak, thuds, stamp and crash played");
        r.A.Run(Kind.Flip); r.Until(Stage.Form); r.Run(301, 1); r.Run(3, 0.5); r.Calm("five minute cap"); Ok(r.A.LastNotice == App.Lunch, "Doris goes to lunch");
        r.S.EscOk = false; r.A.Run(Kind.Flip); Ok(r.A.Cur == null && r.A.LastNotice == App.NoEsc, "no flip unless Esc is ours"); r.S.EscOk = true;
        r.A.Run(Kind.Snow); Ok(r.A.Cur != null, "glitches do not need Esc"); r.Key(96); r.Calm("Esc after glitch");
        r.S.Wins.Clear(); r.A.Run(Kind.Flip); r.Until(Stage.Form); Ok(r.Flip.Scenes[0].Pieces.Count == 0, "no windows: still a flip"); r.Key(96); r.Calm("Esc on the form");
        r.S.Cur = new Point(-700, 300); r.A.Run(Kind.Flip); r.Until(Stage.Form); Ok(r.Flip.FormMon == 1 && r.Flip.FormAt.X < 0, "form opens on the left monitor when the pointer is there");
        r.Flip.KeyDown(Keys.Escape); Ok(r.A.Cur != null, "Esc key waits until the key message is finished"); Application.DoEvents(); r.Calm("Esc key on the overlay");
        r.Key(95); r.Gone("after flips");
        foreach (Stage st in new[] { Stage.Notice, Stage.Turn, Stage.Fall, Stage.Form, Stage.Processing, Stage.Approved, Stage.Restore }) {
            Rig q = new Rig(); q.S.Wins.Add(new Rectangle(100, 100, 600, 400)); q.Go(); q.A.Run(Kind.Flip);
            if (st > Stage.Form) {
                q.Until(Stage.Form); q.Flip.Form.RejectionsLeft = 0; q.ClickForm(q.Flip.Form.SubmitRect);
                if (st > Stage.Processing) q.Until(st);
            } else q.Until(st);
            q.Key(95); q.Gone("Ctrl+Alt+Q in stage " + st);
            q = new Rig(); q.Go(); q.A.Run(Kind.Flip); if (st <= Stage.Form) q.Until(st); q.Key(96); q.Calm("Esc in stage " + st); q.Key(95); q.Gone("cleanup " + st);
        }
    }

    static void AppTests() {
        foreach (byte[] w in new[] { Sounds.Creak(), Sounds.Thud(), Sounds.Crash(), Sounds.Hiss(2), Sounds.Chirp(1), Sounds.Stamp() })
            Ok(w.Length > 44 && w[0] == 'R' && w[8] == 'W' && BitConverter.ToInt32(w, 4) == w.Length - 8, "sound is a valid wav");
        Rig r = new Rig().Go();
        Ok(Find(r.S.Menu, "Request a flip") != null && Find(r.S.Menu, "Run the full demo") != null && Find(r.S.Menu, "Hostile") != null && Find(r.S.Menu, "Leave the hemisphere") != null, "tray menu");
        Find(r.S.Menu, "Hostile").PerformClick(); Ok(r.A.Set.Severity == Severity.Hostile && r.A.Sched.Severity == Severity.Hostile, "severity changes");
        Ok(File.ReadAllText(Path.Combine(r.S.Dir, "settings.txt")).Contains("severity=Hostile"), "severity saved");
        Find(r.S.Menu, "Mute").PerformClick(); Ok(r.A.Set.Mute, "mute from the menu"); Find(r.S.Menu, "Mute").PerformClick();
        Find(r.S.Menu, "Request a flip").PerformClick(); Ok(r.Flip != null, "flip from the menu"); r.Key(96); r.Calm("menu flip");
        Find(r.S.Menu, "Run the full demo").PerformClick();
        List<Kind> seen = new List<Kind>(); Incident lastCur = null;
        for (int i = 0; i < 4000 && (r.A.Demo.Count > 0 || r.A.Cur != null); i++) {
            if (r.A.Cur != null && r.A.Cur != lastCur) { lastCur = r.A.Cur; seen.Add(r.A.Cur.Kind); }
            if (r.Flip != null && r.Flip.Stage == Stage.Form) { r.Flip.Form.RejectionsLeft = 0; r.ClickForm(r.Flip.Form.SubmitRect); }
            r.Run(0.5, 0.5);
        }
        Ok(seen.Count == 12 && seen[9] == Kind.EightBit && seen[11] == Kind.Flip, "demo runs every incident in order (" + seen.Count + ")");
        r.Calm("demo");
        Ok(Directory.GetFiles(r.S.Dir).Length == 1 && File.Exists(Path.Combine(r.S.Dir, "settings.txt")) && Directory.GetDirectories(r.S.Dir).Length == 0, "only settings.txt is ever written");
        r.A.Set.Severity = Severity.Hostile; r.A.Sched.Change(Severity.Hostile); r.S.Idle = 0; int before = r.A.Set.Incident;
        for (int i = 0; i < 90 * 60 && r.A.Set.Incident == before; i++) r.Run(1, 1);
        Ok(r.A.Set.Incident > before, "incidents happen on their own"); r.Key(95); r.Gone("end");
        Settings bad = Settings.Load(Directory.CreateDirectory(Path.Combine(root, "bad")).FullName);
        File.WriteAllText(Path.Combine(root, "bad", "settings.txt"), "severity=99\nincident=-4\nprobation=x\nmute=1\n");
        bad = Settings.Load(Path.Combine(root, "bad")); Ok(bad.Severity == Severity.Standard && bad.Incident == 0 && bad.Probation == 0 && bad.Mute, "bad settings are ignored");
    }
    // The Department of Quiet Hours: nothing unprompted while quiet, nothing saved up for after.
    static void QuietTests() {
        Rig r = new Rig().Go(); r.A.Set.Severity = Severity.Hostile; r.A.Sched.Change(Severity.Hostile); r.S.Idle = 0;
        r.S.Quiet = true; int before = r.A.Set.Incident, checks = r.S.QuietChecks;
        r.Run(3 * 3600, 1);
        Ok(r.A.Set.Incident == before && r.A.Cur == null, "quiet: three hostile hours without an incident");
        Ok(r.S.QuietChecks - checks <= 3 * 3600 + 5, "asks at most once a second (" + (r.S.QuietChecks - checks) + ")");
        Find(r.S.Menu, "Snow").PerformClick(); Ok(r.A.Cur != null, "quiet: an incident you ask for still happens"); r.Key(96); r.Calm("asked during quiet");
        before = r.A.Set.Incident;
        r.S.Quiet = false; r.Run(App.QuietGrace - 2, 1);
        Ok(r.A.Set.Incident == before, "nothing in the first 2 minutes after quiet");
        int burst = 0; for (int i = 0; i < 300; i++) { r.Run(1, 1); if (r.A.Set.Incident > before + burst) burst++; if (r.A.Cur != null) { r.Key(96); r.Calm("after quiet"); } }
        Ok(burst <= 1, "no backlog after quiet (" + burst + " in 5 minutes)");
        for (int i = 0; i < 90 * 60 && r.A.Set.Incident == before + burst; i++) { r.Run(1, 1); }
        Ok(r.A.Set.Incident > before + burst, "incidents resume after quiet");
        if (r.A.Cur != null) { r.Key(96); r.Calm("resume"); }
        r.Key(95); r.Gone("quiet");
    }

    static ToolStripMenuItem Find(ContextMenuStrip m, string text) {
        foreach (ToolStripItem i in m.Items) {
            ToolStripMenuItem t = i as ToolStripMenuItem; if (t == null) continue;
            if (t.Text.StartsWith(text)) return t;
            foreach (ToolStripItem c in t.DropDownItems) if (c.Text.StartsWith(text)) return (ToolStripMenuItem)c;
        }
        return null;
    }

    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [STAThread]
    static int Main(string[] args) {
        try { SetProcessDpiAwarenessContext((IntPtr)(-4)); } catch (Exception) { }   // same as the real program
        root = Path.Combine(Path.GetTempPath(), "gravity_test_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(root);
        try {
            Action[] all = { EffectsTests, ScheduleTests, QuitTests, LiveTests, FormTests, FlipTests, AppTests, QuietTests };
            foreach (Action a in all) {
                try { a(); } catch (Exception e) { fails++; Console.WriteLine("CRASH in " + a.Method.Name + ": " + e); }
                foreach (Form f in new List<Form>(Application.OpenForms.Cast())) { f.Close(); f.Dispose(); }
            }
        } finally { try { Directory.Delete(root, true); } catch (Exception) { } }
        Console.WriteLine(passes + " passed, " + fails + " failed");
        return fails == 0 ? 0 : 1;
    }
}
static class FormsExt {
    public static IEnumerable<Form> Cast(this FormCollection c) { List<Form> l = new List<Form>(); foreach (Form f in c) l.Add(f); return l; }
}
