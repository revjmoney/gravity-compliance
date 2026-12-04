using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

public abstract class Incident {
    public readonly Kind Kind; public readonly DateTime Start; public bool Done; public readonly List<Overlay> Overlays = new List<Overlay>();
    protected readonly App app;
    protected Incident(App a, Kind k, DateTime now) { app = a; Kind = k; Start = now; }
    public abstract void Step(DateTime now);
    public virtual void Close() {
        foreach (Overlay o in Overlays) { try { o.Close(); o.Dispose(); } catch (Exception) { } }
        Overlays.Clear();
    }
    protected Overlay Cover(Monitor m, bool through) {
        Rectangle b = m.Bounds; b.Offset(app.Shell.Offset);
        Overlay o = new Overlay(b, through); app.Shell.Exclude(o.Handle); Overlays.Add(o); return o;
    }
}

// Glitches and budget downgrades: click-through, live if Windows can leave our windows out of screenshots.
public class LiveIncident : Incident {
    public const double GlitchCap = 3, DowngradeCap = 90;
    public readonly double Seconds; readonly List<Monitor> mons; readonly Bitmap[] first; readonly bool live; int frame; readonly int seed;
    public LiveIncident(App a, Kind k, DateTime now, double seconds) : base(a, k, now) {
        Seconds = Math.Min(seconds, Effects.IsGlitch(k) ? GlitchCap : DowngradeCap);
        mons = a.Shell.Monitors(); first = new Bitmap[mons.Count]; seed = a.Rnd.Next();
        for (int i = 0; i < mons.Count; i++) first[i] = a.Shell.Capture(mons[i]);
        bool excluded = a.Shell.LiveCapture;
        foreach (Monitor m in mons) { Overlay o = Cover(m, true); if (!a.Shell.Exclude(o.Handle)) excluded = false; }
        live = excluded;
        Step(now);
    }
    public bool Live { get { return live; } }
    public override void Step(DateTime now) {
        if (Done) return;
        double e = (now - Start).TotalSeconds;
        if (e >= Seconds) { Done = true; return; }
        double t = e / Seconds; frame++;
        for (int i = 0; i < mons.Count && i < Overlays.Count; i++) {
            Bitmap src = live && frame > 1 ? app.Shell.Capture(mons[i]) : first[i];
            try {
                if (Kind == Kind.EightBit || Kind == Kind.SixteenBit) Overlays[i].Present(Effects.Budget(src, Kind == Kind.EightBit), true);
                else Overlays[i].Present(Effects.Apply(Kind, src, first[i], t, seed + frame * 7919));
            }
            finally { if (src != first[i]) src.Dispose(); }
        }
    }
    public override void Close() { base.Close(); foreach (Bitmap b in first) if (b != null) b.Dispose(); Effects.Forget(); }
}

public enum Stage { Notice, Turn, Fall, Form, Processing, Approved, Restore, Over }

// The upside-down desktop and Form 180-G. Blocks the mouse until it is over, or Esc, or Ctrl+Alt+Q.
public class FlipIncident : Incident {
    public const double Cap = 300, NoticeSecs = 3, TurnSecs = 1.5, FallSecs = 4, ProcessSecs = 1.5, ApprovedSecs = 1.5, RestoreSecs = 2;
    public Stage Stage; public DateTime StageStart; public bool Lunch;
    public readonly List<Scene> Scenes = new List<Scene>();
    public CertForm Form; public int FormMon; public Point FormAt, Fake;
    DateTime last; int thuds;
    public FlipIncident(App a, DateTime now) : base(a, Kind.Flip, now) {
        Go(Stage.Notice, now); last = now;
        a.Notice("Department of Gravity", "Your monitor has been found installed in the Southern Hemisphere. Gravity will be adjusted to comply.", NoticeSecs + 1);
    }
    void Go(Stage s, DateTime now) { Stage = s; StageStart = now; }
    public Point FormCenter { get { return new Point(FormAt.X + Form.Size.Width / 2, FormAt.Y + Form.Size.Height / 2); } }
    public static Point Mirror(Point real, Point center) { return new Point(2 * center.X - real.X, 2 * center.Y - real.Y); }

    public override void Step(DateTime now) {
        if (Done) return;
        double e = (now - StageStart).TotalSeconds, dt = Math.Max(0, (now - last).TotalSeconds); last = now;
        if ((now - Start).TotalSeconds >= Cap && Stage < Stage.Restore) { Lunch = true; ToRestore(now); return; }
        switch (Stage) {
            case Stage.Notice:
                if (e >= NoticeSecs) {
                    foreach (Monitor m in app.Shell.Monitors()) Scenes.Add(new Scene(m, app.Shell.Capture(m), app.Shell.Windows(m)));
                    foreach (Scene s in Scenes) { Overlay o = Cover(s.M, false); o.Pointer = PointerAt; o.KeyCharTo = KeyChar; o.KeyDownTo = KeyDown; }
                    if (Overlays.Count > 0) { Overlays[0].Present(new Bitmap(Scenes[0].Shot)); app.Shell.Focus(Overlays[0].Handle); }
                    app.RaiseNotices();   // keys stop going to the hidden app
                    app.Play(Sounds.Creak()); Go(Stage.Turn, now); Step(now);
                }
                break;
            case Stage.Turn:
                for (int i = 0; i < Scenes.Count; i++) Overlays[i].Present(Effects.Rotate(Scenes[i].HalfShot, 180 * Ease(e / TurnSecs)));
                if (e >= TurnSecs) Go(Stage.Fall, now);
                break;
            case Stage.Fall: {
                bool all = true;
                foreach (Scene s in Scenes) if (!s.Fall(dt, Thud)) all = false;
                if (!all && e >= FallSecs) { foreach (Scene s in Scenes) s.Settle(); all = true; }
                for (int i = 0; i < Scenes.Count; i++) Overlays[i].Present(Scenes[i].Frame(0));
                if (all && e >= 0.6) OpenForm(now);
                break;
            }
            case Stage.Form: Draw(); break;
            case Stage.Processing:
                if (e >= ProcessSecs) {
                    app.Play(Sounds.Stamp());
                    if (Form.Review()) Go(Stage.Approved, now); else Go(Stage.Form, now);
                }
                Draw(); break;
            case Stage.Approved:
                Draw(); if (e >= ApprovedSecs) ToRestore(now); break;
            case Stage.Restore: {
                double u = e / RestoreSecs;
                for (int i = 0; i < Scenes.Count; i++) {
                    if (u < 0.5) Overlays[i].Present(Scenes[i].Frame(u / 0.5));
                    else Overlays[i].Present(Effects.Rotate(Scenes[i].HalfRot, 180 * Ease(Math.Min(1, (u - 0.5) / 0.5))));
                }
                if (u >= 1) { Done = true; Stage = Stage.Over; app.Play(Sounds.Crash()); }
                break;
            }
        }
    }
    static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
    void Thud() { if (thuds < 30) { thuds++; app.Play(Sounds.Thud()); } }
    void ToRestore(DateTime now) {
        if (Scenes.Count == 0) { Done = true; Stage = Stage.Over; return; }   // never got as far as turning over
        foreach (Scene s in Scenes) s.Settle();
        foreach (Overlay o in Overlays) o.Cursor = Cursors.Default;
        Go(Stage.Restore, now);
    }
    void OpenForm(DateTime now) {
        Point c = app.Shell.Cursor; Point off = app.Shell.Offset;
        FormMon = 0;
        for (int i = 0; i < Scenes.Count; i++) if (Scenes[i].M.Bounds.Contains(c)) FormMon = i;
        Scene s = Scenes[FormMon];
        Form = new CertForm(s.M.Scale, 1 + app.Rnd.Next(3), app.Rnd);
        FormAt = new Point(s.M.Bounds.X + (s.M.Bounds.Width - Form.Size.Width) / 2, s.M.Bounds.Y + Math.Max(0, (s.M.Bounds.Height - Form.Size.Height) / 2));
        Fake = Mirror(c, FormCenter);
        foreach (Overlay o in Overlays) o.Cursor = Pictures.Blank;   // the real pointer hides over our windows only
        Overlay fo = Overlays[FormMon];
        app.Shell.Focus(fo.Handle);
        Go(Stage.Form, now); Draw();
    }
    // Mouse events arrive in real screen coordinates. On the form they are turned upside down.
    public void PointerAt(int what, Point real) {
        if (Form == null || (Stage != Stage.Form)) return;
        Fake = Mirror(real, FormCenter);
        Point p = new Point(Fake.X - FormAt.X, Fake.Y - FormAt.Y);
        if (what == 0) { app.Shell.Focus(Overlays[FormMon].Handle); Form.Press(p); } else if (what == 1) Form.Move(p); else Form.Release(p);
        if (Form.Submitted) Go(Stage.Processing, app.Now());
    }
    public void KeyChar(char c) {
        if (Form == null || Stage != Stage.Form) return;
        Form.Key(c); if (Form.Submitted) Go(Stage.Processing, app.Now());
    }
    public void KeyDown(Keys k) { if (k == Keys.Escape) app.Later(app.Escape); else if (k == Keys.Tab && Form != null) Form.TextFocus = !Form.TextFocus; }
    void Draw() {
        if (Form == null || FormMon >= Overlays.Count) return;
        Scene s = Scenes[FormMon];
        if (Stage == Stage.Form) Fake = Mirror(app.Shell.Cursor, FormCenter);
        Bitmap b = s.Settled();
        using (Graphics g = Graphics.FromImage(b)) using (Bitmap f = Form.Render()) {
            g.DrawImageUnscaled(f, FormAt.X - s.M.Bounds.X, FormAt.Y - s.M.Bounds.Y);
            if (Stage == Stage.Form) Pictures.Pointer(g, new Point(Fake.X - s.M.Bounds.X, Fake.Y - s.M.Bounds.Y), s.M.Scale);
        }
        Overlays[FormMon].Present(b);
    }
    public override void Close() { base.Close(); foreach (Scene s in Scenes) s.Dispose(); Scenes.Clear(); }
}
