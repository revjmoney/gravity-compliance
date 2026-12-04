using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

public class Monitor {
    public Rectangle Bounds; public float Scale = 1f;
    public Monitor(Rectangle b, float s) { Bounds = b; Scale = s; }
}

// Everything that touches the real PC. Tests use a fake.
// Screenshots are kept in memory and never saved or sent anywhere. Nothing here changes a Windows setting.
public interface IShell : IDisposable {
    List<Monitor> Monitors();
    Bitmap Capture(Monitor m);
    bool LiveCapture { get; }
    List<Rectangle> Windows(Monitor m);
    int IdleSeconds { get; }
    bool FullScreen();
    Point Cursor { get; }
    Point Offset { get; }
    bool MayActivate { get; }
    bool RegisterQuit(IntPtr h);
    void UnregisterQuit(IntPtr h);
    bool OfficeHolds();
    void HoldOffice();
    void BroadcastLeave();
    bool OfficeQuiet();
    int LeaveMessage { get; }
    bool RegisterEsc(IntPtr h);
    void UnregisterEsc(IntPtr h);
    void Play(byte[] wav);
    void ShowTray(ContextMenuStrip menu, Icon icon, string tip);
    string SettingsDir { get; }
    bool Exclude(IntPtr h);
    void Focus(IntPtr h);
}

public class RealShell : IShell {
    public const string OfficeMutex = "Local\\OfficeOfUselessSoftware.QuitKey", OfficeLeave = "OfficeOfUselessSoftware.Leave";
    [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct OSV { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Sp; }
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT i);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT v, int size);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
    [DllImport("user32.dll", EntryPoint = "GetWindowThreadProcessId")] static extern uint ThreadOf(IntPtr h, IntPtr pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
    [DllImport("ntdll.dll")] static extern int RtlGetVersion(ref OSV v);

    NotifyIcon tray; SoundPlayer player; MemoryStream wav; Mutex office; readonly int leave; readonly bool live; readonly uint me;

    public RealShell() {
        leave = RegisterWindowMessage(OfficeLeave);
        me = (uint)Process.GetCurrentProcess().Id;
        try { OSV v = new OSV(); v.Size = Marshal.SizeOf(typeof(OSV)); live = RtlGetVersion(ref v) == 0 && v.Build >= 19041; } catch (Exception) { live = false; }
    }
    public List<Monitor> Monitors() {
        List<Monitor> l = new List<Monitor>();
        foreach (Screen s in Screen.AllScreens) {
            float scale = 1f;
            try { uint dx, dy; if (GetDpiForMonitor(MonitorFromPoint(new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2), 2), 0, out dx, out dy) == 0) scale = dx / 96f; } catch (Exception) { }
            l.Add(new Monitor(s.Bounds, scale));
        }
        return l;
    }
    // One screenshot of one monitor, into memory. Our own windows are hidden from it (see Exclude).
    public Bitmap Capture(Monitor m) {
        Rectangle r = m.Bounds; Bitmap b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
        using (Graphics g = Graphics.FromImage(b)) {
            IntPtr dst = g.GetHdc(), src = GetDC(IntPtr.Zero);
            try { BitBlt(dst, 0, 0, r.Width, r.Height, src, r.X, r.Y, 0x00CC0020); }
            finally { ReleaseDC(IntPtr.Zero, src); g.ReleaseHdc(dst); }
        }
        return b;
    }
    // Checked once, for real: a 4-pixel window of an odd color in the corner, hidden from screenshots, then a screenshot of that spot.
    // If the color shows up, Windows did not leave our window out, and every effect uses one still picture instead.
    bool? probed;
    public bool LiveCapture { get { if (probed == null) probed = live && Probe(); return probed.Value; } }
    bool Probe() {
        try {
            Rectangle s = Screen.PrimaryScreen.Bounds, r = new Rectangle(s.Right - 4, s.Bottom - 4, 4, 4);
            Color odd = Color.FromArgb(1, 254, 3);
            using (Overlay o = new Overlay(r, true)) {
                if (!SetWindowDisplayAffinity(o.Handle, 0x11)) return false;
                Bitmap b = new Bitmap(4, 4); using (Graphics g = Graphics.FromImage(b)) g.Clear(odd);
                o.Present(b);
                for (int i = 0; i < 8; i++) { Application.DoEvents(); Thread.Sleep(25); }
                Color c;
                using (Bitmap shot = Capture(new Monitor(r, 1f))) c = shot.GetPixel(2, 2);
                o.Close();
                return !(c.R == odd.R && c.G == odd.G && c.B == odd.B);
            }
        } catch (Exception) { return false; }
    }
    // Where the open windows are, front to back. Only positions: never titles or contents.
    public List<Rectangle> Windows(Monitor m) {
        List<Rectangle> l = new List<Rectangle>();
        EnumWindows(delegate(IntPtr h, IntPtr x) {
            if (l.Count >= 12) return false;
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            uint pid; GetWindowThreadProcessId(h, out pid); if (pid == me) return true;
            int ex = GetWindowLong(h, -20); if ((ex & 0x80) != 0 && (ex & 0x40000) == 0) return true;   // tool windows
            int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
            StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64); string n = c.ToString();
            if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n == "Shell_SecondaryTrayWnd") return true;
            RECT r; if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !GetWindowRect(h, out r)) return true;
            Rectangle w = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
            if (w.Width < 40 || w.Height < 30 || !m.Bounds.Contains(new Point(w.X + w.Width / 2, w.Y + w.Height / 2))) return true;
            l.Add(Rectangle.Intersect(w, m.Bounds));
            return true;
        }, IntPtr.Zero);
        return l;
    }
    public int IdleSeconds {
        get { LASTINPUT i = new LASTINPUT(); i.Size = 8; return GetLastInputInfo(ref i) ? (int)(unchecked((uint)Environment.TickCount - i.Time) / 1000) : 0; }
    }
    // A real full-screen app, on any monitor. Maximized windows fill the monitor when the taskbar auto-hides, so they never count.
    public bool FullScreen() {
        IntPtr h = GetForegroundWindow(); RECT r;
        if (h == IntPtr.Zero || IsZoomed(h) || !GetWindowRect(h, out r)) return false;
        StringBuilder c = new StringBuilder(64); GetClassName(h, c, 64); string n = c.ToString();
        if (n == "Progman" || n == "WorkerW" || n == "Shell_TrayWnd" || n.StartsWith("XamlExplorerHost")) return false;
        Rectangle w = Rectangle.FromLTRB(r.L, r.T, r.R, r.B), m = Screen.FromRectangle(w).Bounds;
        return w.Contains(m);
    }
    public Point Cursor { get { return System.Windows.Forms.Cursor.Position; } }
    public Point Offset { get { return Point.Empty; } }
    public bool MayActivate { get { return true; } }
    public bool RegisterQuit(IntPtr h) { return RegisterHotKey(h, 95, 0x4003, 0x51); }
    public void UnregisterQuit(IntPtr h) { UnregisterHotKey(h, 95); }
    public bool OfficeHolds() { Mutex m; if (Mutex.TryOpenExisting(OfficeMutex, out m)) { m.Dispose(); return true; } return false; }
    public void HoldOffice() { if (office == null) office = new Mutex(false, OfficeMutex); }
    public void BroadcastLeave() { PostMessage((IntPtr)0xFFFF, leave, IntPtr.Zero, IntPtr.Zero); }
    public int LeaveMessage { get { return leave; } }
    // Quiet Hours protocol v1 (see the catalog's docs/quiet-protocol.md): is the Department of Quiet Hours asking us to keep quiet?
    // Never keeps a handle and never creates one; any trouble means "not quiet".
    public bool OfficeQuiet() { return QuietName(@"Local\OfficeOfUselessSoftware.Quiet") || QuietName(@"Local\OfficeOfUselessSoftware.Quiet.GravityCompliance"); }
    static bool QuietName(string name) {
        Mutex m = null;
        try { return Mutex.TryOpenExisting(name, System.Security.AccessControl.MutexRights.Synchronize, out m); }
        catch (Exception) { return false; }
        finally { if (m != null) m.Dispose(); }
    }
    public bool RegisterEsc(IntPtr h) { return RegisterHotKey(h, 96, 0x4000, 0x1B); }
    public void UnregisterEsc(IntPtr h) { UnregisterHotKey(h, 96); }
    public void Play(byte[] d) {
        try { if (player != null) { player.Stop(); player.Dispose(); } wav = new MemoryStream(d); player = new SoundPlayer(wav); player.Play(); } catch (Exception) { }
    }
    public void ShowTray(ContextMenuStrip menu, Icon icon, string tip) {
        if (tray == null) tray = new NotifyIcon();
        tray.Icon = icon; tray.Text = tip; tray.ContextMenuStrip = menu; tray.Visible = true;
    }
    public string SettingsDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GravityCompliance"); } }
    // Give our blocking window the keyboard, so keys do not go to the app hidden underneath.
    public void Focus(IntPtr h) {
        try {
            uint fg = ThreadOf(GetForegroundWindow(), IntPtr.Zero), mine = GetCurrentThreadId();
            bool att = fg != 0 && fg != mine && AttachThreadInput(mine, fg, true);
            BringWindowToTop(h); SetForegroundWindow(h);
            if (att) AttachThreadInput(mine, fg, false);
        } catch (Exception) { }
    }
    public bool Exclude(IntPtr h) { try { return live && SetWindowDisplayAffinity(h, 0x11); } catch (Exception) { return false; } }
    public void Dispose() {
        try { if (player != null) { player.Stop(); player.Dispose(); player = null; } } catch (Exception) { }
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
        if (office != null) { office.Dispose(); office = null; }
    }
}

public class Settings {
    public Severity Severity = Severity.Standard; public bool Mute; public int Incident, Probation;
    string path;
    public static Settings Load(string dir) {
        Settings s = new Settings(); s.path = Path.Combine(dir, "settings.txt");
        try {
            if (File.Exists(s.path)) foreach (string line in File.ReadAllLines(s.path)) {
                int i = line.IndexOf('='); if (i < 0) continue; string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim(); int n;
                if (k == "severity") { Severity sv; if (Enum.TryParse(v, out sv) && Enum.IsDefined(typeof(Severity), sv)) s.Severity = sv; }
                else if (k == "mute") s.Mute = v == "1";
                else if (k == "incident" && int.TryParse(v, out n) && n >= 0) s.Incident = n;
                else if (k == "probation" && int.TryParse(v, out n) && n >= 0) s.Probation = n;
            }
        } catch (Exception) { }
        return s;
    }
    public void Save() {
        try {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, "severity=" + Severity + "\r\nmute=" + (Mute ? 1 : 0) + "\r\nincident=" + Incident + "\r\nprobation=" + Probation + "\r\n");
        } catch (Exception) { }
    }
}
