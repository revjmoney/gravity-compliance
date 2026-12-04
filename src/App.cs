using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public class NoticeWin { public Overlay Win; public DateTime Dies; public string Title, Body; }

public class App {
    public static readonly Kind[] Glitches = { Kind.Snow, Kind.RollingBar, Kind.VHold, Kind.Bleed, Kind.CrtOff, Kind.BlockShift, Kind.RgbSplit, Kind.Tear, Kind.Smear };
    public static readonly string[] Names = { "Snow", "Rolling bar", "Vertical hold", "Color bleed", "CRT power-off", "Block shift", "RGB split", "Tearing", "Smear", "8-bit budget", "16-bit budget", "Request a flip" };
    public const string Unauthorized = "Doris notes you left the hemisphere without authorization.",
        Lunch = "Gravity restored by default. Doris has gone to lunch.",
        NoEsc = "Gravity adjustment postponed: another program is holding the Esc key, and nobody is turned upside down without a way out.",
        NoBudget = "Budget downgrades need Windows 10 version 2004 or later. Your budget is safe. For now.";
    public readonly IShell Shell; public readonly Random Rnd; public readonly Func<DateTime> Now;
    public Settings Set; public Schedule Sched; public Incident Cur; public bool Ended, Holder, EscHeld;
    public readonly List<NoticeWin> Notices = new List<NoticeWin>();
    public readonly Queue<Kind> Demo = new Queue<Kind>();
    public bool DemoMode, Quiet; DateTime demoNext, lastRetry, quietChecked, quietEnded; Host host; ContextMenuStrip menu; bool ending;

    public App(IShell s, Func<DateTime> now, Random r) { Shell = s; Now = now; Rnd = r; }
    public IntPtr HostHandle { get { return host.Handle; } }

    // Ctrl+Alt+Q is shared by every Office program: the first one holds it, later ones listen for the leave message.
    public bool Start() {
        host = new Host(this); IntPtr h = host.Handle;
        if (Shell.RegisterQuit(h)) { Holder = true; Shell.HoldOffice(); }
        else if (!Shell.OfficeHolds()) { host.Dispose(); Ended = true; return false; }
        Set = Settings.Load(Shell.SettingsDir);
        Sched = new Schedule(Set.Severity, Rnd, Now()); lastRetry = Now();
        BuildMenu();
        return true;
    }

    public void Tick() {
        if (Ended) return;
        DateTime now = Now();
        if (!Holder && (now - lastRetry).TotalSeconds >= 5) { lastRetry = now; if (Shell.RegisterQuit(host.Handle)) { Holder = true; Shell.HoldOffice(); } }
        for (int i = Notices.Count - 1; i >= 0; i--) if (now >= Notices[i].Dies) { Kill(Notices[i].Win); Notices.RemoveAt(i); }
        if (Cur != null) { Cur.Step(now); if (Cur != null && Cur.Done) Finish(); return; }
        if (Demo.Count > 0) { if (now >= demoNext) Run(Demo.Dequeue()); return; }
        DemoMode = false;
        // While the Department of Quiet Hours says so, and for 2 minutes after, no time counts: incidents are pushed back, not saved up.
        bool hush = Hushed(now);
        Event ev = Sched.Due(now, Shell.IdleSeconds < 60 && !hush, Shell.FullScreen(), Cur != null);
        if (ev == Event.Glitch) Run(Glitches[Rnd.Next(Glitches.Length)]);
        else if (ev == Event.Downgrade) Run(Rnd.Next(2) == 0 ? Kind.EightBit : Kind.SixteenBit);
        else if (ev == Event.Flip) Run(Kind.Flip);
    }

    public void Run(Kind k) {
        if (Ended || Cur != null) return;
        if ((k == Kind.EightBit || k == Kind.SixteenBit) && !Shell.LiveCapture) { Notice("Office of the Budget", NoBudget, 6); return; }
        DateTime now = Now();
        Set.Incident++; Set.Save();
        EscHeld = Shell.RegisterEsc(host.Handle);
        // The flip blocks the mouse, so it only starts if Esc is guaranteed to reach us.
        if (k == Kind.Flip && !EscHeld) { Notice("Department of Gravity", NoEsc, 6); return; }
        try { if (k == Kind.Flip) { Cur = new FlipIncident(this, now); return; } }
        catch (Exception) { End(); return; }
        double secs;
        if (Effects.IsGlitch(k)) {
            secs = 1 + Rnd.NextDouble() * 2;
            Play(Effects.IsAnalog(k) ? Sounds.Hiss(secs) : Sounds.Chirp(Rnd.Next()));
        } else {
            secs = DemoMode ? 10 : 60;
            Notice("Office of the Budget", k == Kind.EightBit ? "Your desktop has been reduced to 16 colors to meet the 1987 budget." : "Your desktop has been reduced to 256 colors to meet the 1993 budget.", 6);
            Play(Sounds.Chirp(Rnd.Next()));
        }
        try { Cur = new LiveIncident(this, k, now, secs); RaiseNotices(); } catch (Exception) { End(); }
    }

    public const double QuietGrace = 120;
    public bool Hushed(DateTime now) {
        if ((now - quietChecked).TotalSeconds >= 1 || now < quietChecked) {
            quietChecked = now; bool q = false;
            try { q = Shell.OfficeQuiet(); } catch (Exception) { }
            if (Quiet && !q) quietEnded = now;
            Quiet = q;
        }
        if (now < quietEnded) quietEnded = now;   // the clock went back: the grace starts again, never ends early
        return Quiet || (now - quietEnded).TotalSeconds < QuietGrace;
    }

    void Finish() {
        Incident c = Cur; Cur = null; ReleaseEsc();
        try { c.Close(); } catch (Exception) { }
        string no = "Incident No. " + Set.Incident.ToString("0000");
        if (c.Kind == Kind.Flip) {
            FlipIncident f = (FlipIncident)c;
            Set.Probation++; Set.Save();
            if (f.Lunch) Notice(no, Lunch, 7);
            else Notice(no, "Monitor No. 1 placed on probation (" + Ordinal(Set.Probation) + " offense). Thank you for your compliance.", 7);
        } else if (Effects.IsGlitch(c.Kind)) Notice(no, (Effects.IsAnalog(c.Kind) ? "Analog weather." : "Digital turbulence.") + " No action is required of you. Action is never required of you.", 6);
        else Notice(no, "Your budget has been restored. Please do not get used to it.", 6);
        demoNext = Now().AddSeconds(1.5);
    }
    static string Ordinal(int n) { int t = n % 100; string s = t >= 11 && t <= 13 ? "th" : n % 10 == 1 ? "st" : n % 10 == 2 ? "nd" : n % 10 == 3 ? "rd" : "th"; return n + s; }
    void ReleaseEsc() { if (EscHeld) { Shell.UnregisterEsc(host.Handle); EscHeld = false; } }

    // Esc: end what is on screen now. The program keeps running.
    public void Escape() {
        if (Ended || Cur == null) return;
        try { EscapeNow(); } catch (Exception) { End(); }
    }
    void EscapeNow() {
        Incident c = Cur; Cur = null; ReleaseEsc(); Demo.Clear(); DemoMode = false;
        try { c.Close(); } catch (Exception) { }
        Notice("Department of Gravity", Unauthorized, 6);
    }
    // Ctrl+Alt+Q: every Office program leaves.
    public void Quit() { if (Ended) return; if (Holder) Shell.BroadcastLeave(); End(); }

    public void RunDemo() {
        if (Ended) return;
        Demo.Clear(); foreach (Kind k in Glitches) Demo.Enqueue(k);
        Demo.Enqueue(Kind.EightBit); Demo.Enqueue(Kind.SixteenBit); Demo.Enqueue(Kind.Flip);
        DemoMode = true; demoNext = Now();
    }

    public string LastNotice = "";
    public void Notice(string title, string body, double secs) {
        LastNotice = body;
        if (Ended) return;
        List<Monitor> ms = Shell.Monitors(); if (ms.Count == 0) return;
        Monitor m = ms[0]; foreach (Monitor x in ms) if (x.Bounds.Contains(0, 0)) m = x;
        Bitmap b = Pictures.Notice(title, body, m.Scale);
        int pad = (int)(16 * m.Scale), y = m.Bounds.Bottom - pad;
        foreach (NoticeWin n in Notices) y = Math.Min(y, n.Win.Top - Shell.Offset.Y - pad / 2);
        Rectangle at = new Rectangle(m.Bounds.Right - b.Width - pad, y - b.Height, b.Width, b.Height); at.Offset(Shell.Offset);
        Overlay o = new Overlay(at, true); Shell.Exclude(o.Handle); o.Present(b);
        NoticeWin w = new NoticeWin(); w.Title = title; w.Body = body; w.Win = o; w.Dies = Now().AddSeconds(secs); Notices.Add(w);
    }
    static void Kill(Form f) { try { f.Close(); f.Dispose(); } catch (Exception) { } }
    // Notices stay above the effect windows (they are left out of screenshots, so they never end up inside the effect).
    public void RaiseNotices() { foreach (NoticeWin n in Notices) n.Win.Raise(); }
    // Run something after the current window message has finished (never close a window from inside its own handler).
    public void Later(Action a) { try { if (!Ended && host != null && host.IsHandleCreated) host.BeginInvoke(a); } catch (Exception) { End(); } }
    public void Play(byte[] wav) { if (!Ended && Set != null && !Set.Mute) Shell.Play(wav); }

    void BuildMenu() {
        menu = new ContextMenuStrip();
        ToolStripMenuItem sev = new ToolStripMenuItem("Severity");
        foreach (Severity s in Enum.GetValues(typeof(Severity))) {
            Severity v = s; ToolStripMenuItem i = new ToolStripMenuItem(s.ToString()); i.Checked = Set.Severity == s;
            i.Click += delegate { if (Ended) return; Set.Severity = v; Set.Save(); Sched.Change(v); foreach (ToolStripMenuItem o in sev.DropDownItems) o.Checked = o.Text == v.ToString(); };
            sev.DropDownItems.Add(i);
        }
        ToolStripMenuItem inc = new ToolStripMenuItem("Incidents");
        for (int k = 0; k < Names.Length; k++) { Kind v = (Kind)k; inc.DropDownItems.Add(Item(Names[k], delegate { Run(v); })); }
        inc.DropDownItems.Add(Item("Run the full demo", RunDemo));
        ToolStripMenuItem mute = new ToolStripMenuItem("Mute"); mute.Checked = Set.Mute;
        mute.Click += delegate { if (Ended) return; Set.Mute = !Set.Mute; mute.Checked = Set.Mute; Set.Save(); };
        menu.Items.Add(sev); menu.Items.Add(inc); menu.Items.Add(mute); menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(Item("Leave the hemisphere (Ctrl+Alt+Q)", Quit));
        Shell.ShowTray(menu, Pictures.TrayIcon(), "Gravity Compliance");
    }
    ToolStripMenuItem Item(string text, Action a) { ToolStripMenuItem i = new ToolStripMenuItem(text); i.Click += delegate { if (!Ended) a(); }; return i; }
    public ContextMenuStrip Menu { get { return menu; } }

    public void End() {
        if (Ended || ending) return;
        ending = true; Ended = true; Demo.Clear();
        Action[] steps = {
            delegate { if (Holder) Shell.UnregisterQuit(host.Handle); Holder = false; },
            ReleaseEsc,
            delegate { if (Cur != null) { Incident c = Cur; Cur = null; c.Close(); } },
            delegate { foreach (NoticeWin n in Notices) Kill(n.Win); Notices.Clear(); },
            delegate { List<Form> left = new List<Form>(); foreach (Form f in Application.OpenForms) if (f is Overlay) left.Add(f); foreach (Form f in left) Kill(f); },
            delegate { Shell.Dispose(); },
            delegate { if (menu != null) menu.Dispose(); },
            delegate { host.Dispose(); } };
        foreach (Action s in steps) { try { s(); } catch (Exception) { } }
    }

    // A hidden top-level window (not message-only), so the Office leave broadcast reaches it.
    class Host : Form {
        readonly App a;
        // Never shown, so it has no taskbar button anyway. ShowInTaskbar = false would give it a hidden owner, and broadcasts skip owned windows.
        public Host(App app) { a = app; FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; Location = new Point(-32000, -32000); Size = new Size(1, 1); }
        protected override void WndProc(ref Message m) {
            try {
                if (m.Msg == 0x312) { int id = m.WParam.ToInt32(); if (id == 95) a.Quit(); else if (id == 96) a.Escape(); return; }
                if (a.Shell != null && m.Msg == a.Shell.LeaveMessage && m.Msg != 0) { a.End(); return; }
            } catch (Exception) { a.End(); return; }
            base.WndProc(ref m);
        }
    }
}

static class Program {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static App app;
    static void Crash() { try { if (app != null) app.End(); } catch (Exception) { } Environment.Exit(1); }
    [STAThread]
    static void Main(string[] args) {
        try { if (!SetProcessDpiAwarenessContext((IntPtr)(-4))) SetProcessDPIAware(); } catch (Exception) { try { SetProcessDPIAware(); } catch (Exception) { } }
        Application.EnableVisualStyles(); OfficeIcon.UseForWindows();
        // Installed before any window exists: any fault anywhere removes every effect at once.
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += delegate { Crash(); };
        AppDomain.CurrentDomain.UnhandledException += delegate { Crash(); };
        string sw = args.Length > 0 ? args[0].ToLowerInvariant() : "";
        RealShell shell = new RealShell();
        if (sw == "/forget") {
            try { if (Directory.Exists(shell.SettingsDir)) Directory.Delete(shell.SettingsDir, true); } catch (Exception) { }
            MessageBox.Show("Your hemisphere records have been shredded.", "Gravity Compliance"); shell.Dispose(); return;
        }
        bool mine; System.Threading.Mutex one = new System.Threading.Mutex(true, @"Local\GravityCompliance", out mine);
        if (!mine) { shell.Dispose(); MessageBox.Show("Gravity is already being enforced.", "Gravity Compliance"); return; }
        app = new App(shell, delegate { return DateTime.Now; }, new Random());
        if (!app.Start()) {
            shell.Dispose();
            MessageBox.Show("Ctrl+Alt+Q is in use by another program. Gravity Compliance will not start without a way out.", "Gravity Compliance");
            return;
        }
        Timer t = new Timer(); t.Interval = 66;
        t.Tick += delegate { if (app.Ended) { t.Stop(); Application.ExitThread(); return; } try { app.Tick(); } catch (Exception) { app.End(); } };
        t.Start();
        if (sw == "/flip") app.Run(Kind.Flip);
        else if (sw == "/demo") app.RunDemo();
        Application.Run();
        GC.KeepAlive(one);
    }
}
