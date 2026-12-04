using System;

public enum Severity { Mild, Standard, Hostile }
public enum Event { None, Glitch, Downgrade, Flip }

// When incidents happen. Counts only time the user is active and nothing full-screen is in front.
public class Schedule {
    // Per active hour: glitch, downgrade, flip.
    static readonly double[][] Rates = { new[] { 1, 0.25, 0.125 }, new[] { 3, 0.5, 0.25 }, new[] { 12, 2.0, 1 } };
    static readonly double[] Floors = { 60, 600, 1200 };
    public const double Quiet = 600;   // seconds after start with nothing at all
    readonly Random rnd; readonly DateTime start; DateTime last;
    double active; readonly double[] due = new double[3];
    Severity sev;
    public Schedule(Severity s, Random r, DateTime start) { rnd = r; this.start = start; last = start; Change(s); }
    public Severity Severity { get { return sev; } }
    public void Change(Severity s) { sev = s; for (int i = 0; i < 3; i++) due[i] = active + Gap(i); }
    double Gap(int i) { return Math.Max(Floors[i], -Math.Log(1 - rnd.NextDouble()) * 3600 / Rates[(int)sev][i]); }
    public Event Due(DateTime now, bool active, bool full, bool busy) {
        double dt = Math.Max(0, Math.Min(5, (now - last).TotalSeconds)); last = now;
        if (!active || full) return Event.None;
        this.active += dt;
        if ((now - start).TotalSeconds < Quiet) { for (int i = 0; i < 3; i++) due[i] = Math.Max(due[i], this.active); return Event.None; }
        for (int i = 2; i >= 0; i--) {
            if (this.active < due[i]) continue;
            if (busy) { due[i] = this.active + 60; continue; }
            due[i] = this.active + Gap(i);
            return (Event)(i + 1);
        }
        return Event.None;
    }
}
