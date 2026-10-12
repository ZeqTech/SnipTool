// SPDX-License-Identifier: MIT
// SnipTool - rebuild of the Windows Snipping Tool, derived from REA analysis of
// C:\Windows\System32\SnippingTool.exe (10.0.19041.4597).
// Observed in the original (strings/imports): modes FreeForm/Rectangle/Window/FullScreen,
// Pen/Highlighter/Eraser, settings AutoCopyToClipboard/PromptToSave/CaptureMode/...,
// save formats PNG/JPG/HTML, RegisterHotKey, GDI BitBlt capture, DwmGetWindowAttribute.
// Design choices (not observed): single-file WinForms app, registry key below, GIF added.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

// Shown in Explorer's file properties and Task Manager.
[assembly: AssemblyTitle("SnipTool")]
[assembly: AssemblyDescription("Screen capture and annotation tool")]
[assembly: AssemblyProduct("SnipTool")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

enum CaptureMode { FreeForm, Rectangle, Window, FullScreen }

// The app icon (SnipTool.ico) is embedded in the exe by build.cmd, both as the file icon and as a
// managed resource so each window can use a sharp 16 px (title bar) and 48 px (taskbar, Alt+Tab) size.
static class AppIcon
{
    static Icon big, small;

    static Icon Load(int size)
    {
        try {
            using (Stream s = typeof(AppIcon).Assembly.GetManifestResourceStream("SnipTool.ico"))
                return s == null ? null : new Icon(s, size, size);
        } catch { return null; }
    }

    /// <summary>The icon at the size the notification area uses on this display.</summary>
    public static Icon Tray()
    {
        try {
            using (Stream s = typeof(AppIcon).Assembly.GetManifestResourceStream("SnipTool.ico"))
                return s == null ? null : new Icon(s, SystemInformation.SmallIconSize);
        } catch { return null; }
    }

    public static void Apply(Form f)
    {
        Theme.Hook(f);
        if (big == null) { big = Load(48); small = Load(16); }
        if (big == null) return;      // built without the icon: keep the default
        f.Icon = big;
        f.HandleCreated += (s, e) => {
            if (small != null) Native.SendMessage(f.Handle, 0x80 /*WM_SETICON*/, IntPtr.Zero /*ICON_SMALL*/, small.Handle);
        };
    }
}

// "Start with Windows": a value under the current user's Run key. Launches hidden in the tray (--background).
static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", ValueName = "SnipTool";
    public static bool Enabled
    {
        get {
            try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(ValueName) != null; }
            catch { return false; }
        }
    }
    public static void Set(bool on)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) {
            if (on) k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\" --background");
            else k.DeleteValue(ValueName, false);
        }
    }
}

// Makes the tray menu follow the app theme (it is a ToolStrip, not one of our painted controls).
class MenuColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground { get { return Theme.Card; } }
    public override Color ImageMarginGradientBegin { get { return Theme.Card; } }
    public override Color ImageMarginGradientMiddle { get { return Theme.Card; } }
    public override Color ImageMarginGradientEnd { get { return Theme.Card; } }
    public override Color MenuBorder { get { return Theme.SoftHover; } }
    public override Color MenuItemBorder { get { return Theme.Soft; } }
    public override Color MenuItemSelected { get { return Theme.Soft; } }
    public override Color MenuItemSelectedGradientBegin { get { return Theme.Soft; } }
    public override Color MenuItemSelectedGradientEnd { get { return Theme.Soft; } }
    public override Color SeparatorDark { get { return Theme.SoftHover; } }
    public override Color SeparatorLight { get { return Theme.Card; } }
    public override Color CheckBackground { get { return Theme.SelSoft; } }
    public override Color CheckSelectedBackground { get { return Theme.SelSoft; } }
    public override Color CheckPressedBackground { get { return Theme.SelSoft; } }
}

static class Native
{
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool RedrawWindow(IntPtr h, IntPtr rect, IntPtr rgn, uint flags);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] public static extern int SetWindowTheme(IntPtr h, string app, string idList);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }

    public static Rectangle WindowBounds(IntPtr h)
    {
        RECT r;
        if (DwmGetWindowAttribute(h, 9 /*EXTENDED_FRAME_BOUNDS*/, out r, Marshal.SizeOf(typeof(RECT))) != 0)
            GetWindowRect(h, out r);
        return Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
    }

    /// <summary>True for windows Windows reports as visible but that are not on screen (suspended UWP apps, other virtual desktops).</summary>
    public static bool IsCloaked(IntPtr h)
    {
        int cloaked;
        return DwmGetWindowAttributeInt(h, 14 /*DWMWA_CLOAKED*/, out cloaked, 4) == 0 && cloaked != 0;
    }
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int DwmGetWindowAttributeInt(IntPtr h, int attr, out int v, int size);

    /// <summary>
    /// The window drawn by itself, cropped to its visible frame (`visible`, in screen coordinates), so windows
    /// covering it are not in the picture. Returns null if Windows could not draw it (the caller then
    /// falls back to the pixels on screen).
    /// </summary>
    public static Bitmap CaptureWindow(IntPtr h, Rectangle visible)
    {
        try {
            RECT wr; if (!GetWindowRect(h, out wr)) return null;
            int w = wr.R - wr.L, ht = wr.B - wr.T;
            if (w < 1 || ht < 1) return null;
            using (Bitmap full = new Bitmap(w, ht, PixelFormat.Format24bppRgb)) {
                using (Graphics g = Graphics.FromImage(full)) {
                    g.Clear(Color.Black);
                    IntPtr hdc = g.GetHdc();
                    bool ok;
                    try { ok = PrintWindow(h, hdc, 2 /*PW_RENDERFULLCONTENT: includes GPU-drawn content*/); } finally { g.ReleaseHdc(hdc); }
                    if (!ok) return null;
                }
                // GetWindowRect includes the invisible resize border; keep only the visible frame
                Rectangle crop = Rectangle.Intersect(new Rectangle(visible.X - wr.L, visible.Y - wr.T, visible.Width, visible.Height), new Rectangle(0, 0, w, ht));
                if (crop.Width < 1 || crop.Height < 1 || LooksEmpty(full, crop)) return null;
                Bitmap result = new Bitmap(crop.Width, crop.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(result)) g.DrawImage(full, new Rectangle(0, 0, crop.Width, crop.Height), crop, GraphicsUnit.Pixel);
                return result;
            }
        } catch { return null; }
    }

    // A window that refused to draw comes out as one flat colour; a sampled grid is enough to tell.
    static bool LooksEmpty(Bitmap b, Rectangle r)
    {
        int first = b.GetPixel(r.X, r.Y).ToArgb(), sx = Math.Max(1, r.Width / 16), sy = Math.Max(1, r.Height / 16);
        for (int y = r.Y; y < r.Bottom; y += sy)
            for (int x = r.X; x < r.Right; x += sx)
                if (b.GetPixel(x, y).ToArgb() != first) return false;
        return true;
    }
}

static class Settings
{
    const string Key = @"Software\SnipToolRebuild";
    public static CaptureMode Mode = CaptureMode.Rectangle;
    public static bool AutoCopy = true, PromptToSave = true, KeepSnipping = false, ShowToast = true, HasPos = false;
    public static int PenArgb = Color.Red.ToArgb();
    public static int AfterMode = 0;   // 0 editor, 1 editor minimized, 2 copy only, 3 auto-save
    public static int PosMode = 0;     // 0 center, 1 where snipped, 2 remember last position
    public static int AutoFormat = 0;  // 0 png, 1 jpg
    public static int ThemeMode = 0;   // 0 follow Windows, 1 light, 2 dark
    // Hotkey presets. Modifiers: Alt 0x1, Ctrl 0x2, Shift 0x4. Keys: S 0x53, X 0x58, Print Screen 0x2C.
    public static readonly string[] HotkeyNames = { "Ctrl+Shift+S", "Print Screen", "Ctrl+Print Screen", "Ctrl+Alt+S", "Ctrl+Shift+X" };
    public static readonly uint[] HotkeyMods = { 0x2 | 0x4, 0, 0x2, 0x2 | 0x1, 0x2 | 0x4 };
    public static readonly uint[] HotkeyKeys = { 0x53, 0x2C, 0x2C, 0x53, 0x58 };
    public static int HotkeyIndex = 0;
    public static string HotkeyName { get { return HotkeyNames[Math.Max(0, Math.Min(HotkeyNames.Length - 1, HotkeyIndex))]; } }
    public static bool RunInTray = true; // closing the main window hides it to the tray instead of quitting
    public static int ThemeOverride = -1; // set by --theme=light|dark|system for this run only (not saved)
    public static int EditorX = 0, EditorY = 0;
    public static string SaveFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Snips");

    static int GetInt(RegistryKey k, string n, int d) { object o = k.GetValue(n, d); return o is int ? (int)o : d; }
    public static void Load()
    {
        try {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Key)) {
                if (k == null) return;
                Mode = (CaptureMode)GetInt(k, "CaptureMode", (int)Mode);
                AutoCopy = GetInt(k, "AutoCopyToClipboard", 1) != 0;
                PromptToSave = GetInt(k, "PromptToSave", 1) != 0;
                PenArgb = GetInt(k, "CapturePenColor", PenArgb);
                AfterMode = GetInt(k, "AfterMode", AfterMode);
                PosMode = GetInt(k, "PosMode", PosMode);
                AutoFormat = GetInt(k, "AutoFormat", AutoFormat);
                ThemeMode = GetInt(k, "ThemeMode", ThemeMode);
                RunInTray = GetInt(k, "RunInTray", 1) != 0;
                HotkeyIndex = GetInt(k, "HotkeyIndex", HotkeyIndex);
                KeepSnipping = GetInt(k, "KeepSnipping", 0) != 0;
                ShowToast = GetInt(k, "ShowToast", 1) != 0;
                HasPos = GetInt(k, "HasPos", 0) != 0;
                EditorX = GetInt(k, "EditorX", 0); EditorY = GetInt(k, "EditorY", 0);
                string f = k.GetValue("SaveFolder") as string;
                if (!string.IsNullOrEmpty(f)) SaveFolder = f;
            }
        } catch { }
    }
    public static void Save()
    {
        try {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Key)) {
                k.SetValue("CaptureMode", (int)Mode);
                k.SetValue("AutoCopyToClipboard", AutoCopy ? 1 : 0);
                k.SetValue("PromptToSave", PromptToSave ? 1 : 0);
                k.SetValue("CapturePenColor", PenArgb);
                k.SetValue("AfterMode", AfterMode);
                k.SetValue("PosMode", PosMode);
                k.SetValue("AutoFormat", AutoFormat);
                k.SetValue("ThemeMode", ThemeMode);
                k.SetValue("RunInTray", RunInTray ? 1 : 0);
                k.SetValue("HotkeyIndex", HotkeyIndex);
                k.SetValue("KeepSnipping", KeepSnipping ? 1 : 0);
                k.SetValue("ShowToast", ShowToast ? 1 : 0);
                k.SetValue("HasPos", HasPos ? 1 : 0);
                k.SetValue("EditorX", EditorX); k.SetValue("EditorY", EditorY);
                k.SetValue("SaveFolder", SaveFolder);
            }
        } catch { }
    }
}

class CaptureOverlay : Form
{
    readonly Bitmap shot; readonly Rectangle virt; readonly CaptureMode mode;
    Point start, cur; bool down;
    readonly List<Point> path = new List<Point>();
    Rectangle hover = Rectangle.Empty;
    readonly List<KeyValuePair<IntPtr, Rectangle>> winRects = new List<KeyValuePair<IntPtr, Rectangle>>();
    IntPtr hoverWnd = IntPtr.Zero;
    public Bitmap Result; public Rectangle ResultRect;

    public CaptureOverlay(Bitmap screen, Rectangle virtualScreen, CaptureMode m)
    {
        shot = screen; virt = virtualScreen; mode = m;
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual;
        Bounds = virt; TopMost = true; DoubleBuffered = true; Cursor = Cursors.Cross; ShowInTaskbar = false;
        KeyPreview = true;
        if (m == CaptureMode.Window) Native.EnumWindows(delegate(IntPtr h, IntPtr l) {
            if (Native.IsWindowVisible(h) && !Native.IsIconic(h) && !Native.IsCloaked(h)) {
                Rectangle b = Native.WindowBounds(h);
                if (b.Width > 20 && b.Height > 20 && Native.GetWindowTextLength(h) > 0) winRects.Add(new KeyValuePair<IntPtr, Rectangle>(h, b));
            }
            return true;
        }, IntPtr.Zero);
        KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); };
        MouseDown += OnDown; MouseMove += OnMove; MouseUp += OnUp;
    }

    void OnDown(object s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        if (mode == CaptureMode.Window) { if (!hover.IsEmpty) FinishWindow(); return; }
        down = true; start = cur = e.Location; path.Clear(); path.Add(e.Location);
    }
    void OnMove(object s, MouseEventArgs e)
    {
        cur = e.Location;
        if (mode == CaptureMode.Window) {
            hover = Rectangle.Empty; hoverWnd = IntPtr.Zero;
            Point sp = new Point(e.X + virt.X, e.Y + virt.Y);
            foreach (KeyValuePair<IntPtr, Rectangle> w in winRects)   // front-to-back, so the first hit is the window you see
                if (w.Value.Contains(sp)) { hover = new Rectangle(w.Value.X - virt.X, w.Value.Y - virt.Y, w.Value.Width, w.Value.Height); hoverWnd = w.Key; break; }
        } else if (down && mode == CaptureMode.FreeForm) path.Add(e.Location);
        Invalidate();
    }

    void OnUp(object s, MouseEventArgs e)
    {
        if (!down) return; down = false;
        if (mode == CaptureMode.Rectangle) {
            Rectangle r = Norm(start, cur);
            if (r.Width > 1 && r.Height > 1) Finish(r);
        } else if (mode == CaptureMode.FreeForm && path.Count > 2) FinishFree();
        Invalidate();
    }
    static Rectangle Norm(Point a, Point b)
    {
        return Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));
    }
    void Finish(Rectangle r)
    {
        r.Intersect(new Rectangle(Point.Empty, shot.Size));
        if (r.Width < 1 || r.Height < 1) return;
        Result = shot.Clone(r, PixelFormat.Format32bppArgb);
        ResultRect = new Rectangle(r.X + virt.X, r.Y + virt.Y, r.Width, r.Height);
        Close();
    }
    // Window mode: take just that window, even if other windows cover part of it. If Windows cannot
    // draw it on its own, fall back to cropping the screen picture (which then includes anything on top).
    void FinishWindow()
    {
        Rectangle screenRect = new Rectangle(hover.X + virt.X, hover.Y + virt.Y, hover.Width, hover.Height);
        Bitmap own = hoverWnd == IntPtr.Zero ? null : Native.CaptureWindow(hoverWnd, screenRect);
        if (own == null) { Finish(hover); return; }
        Result = own; ResultRect = screenRect; Close();
    }
    void FinishFree()
    {
        using (GraphicsPath gp = new GraphicsPath()) {
            gp.AddPolygon(path.ToArray());
            Rectangle r = Rectangle.Intersect(Rectangle.Round(gp.GetBounds()), new Rectangle(Point.Empty, shot.Size));
            if (r.Width < 1 || r.Height < 1) return;
            Bitmap bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) {
                g.Clear(Color.Transparent);
                g.TranslateTransform(-r.X, -r.Y);
                g.SetClip(gp);
                g.DrawImage(shot, 0, 0);
            }
            Result = bmp; ResultRect = new Rectangle(r.X + virt.X, r.Y + virt.Y, r.Width, r.Height); Close();
        }
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.DrawImage(shot, 0, 0);
        using (SolidBrush dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(dim, ClientRectangle);
        Rectangle sel = Rectangle.Empty;
        if (mode == CaptureMode.Rectangle && down) sel = Norm(start, cur);
        else if (mode == CaptureMode.Window) sel = hover;
        if (!sel.IsEmpty) {
            g.SetClip(sel); g.DrawImage(shot, 0, 0); g.ResetClip();
            using (Pen p = new Pen(Color.Red, 2)) g.DrawRectangle(p, sel);
        }
        if (mode == CaptureMode.FreeForm && path.Count > 1)
            using (Pen p = new Pen(Color.Red, 2)) g.DrawLines(p, path.ToArray());
    }
    protected override void Dispose(bool d) { base.Dispose(d); }
}

static class Theme
{
    // Colours are mutable so the theme can follow Windows' light/dark setting, even while the app runs.
    public static Color Bg, Card, Accent, AccentHover, Text, Muted, Soft, SoftHover, Canvas, Subtle, Track, SelSoft, ToastBg;
    public static bool Dark;

    // Slot order is shared by both palettes (and Slots/Use below), so a live switch can map
    // every colour a control already holds to the matching colour in the other theme.
    //                                   Bg                           Card                         Accent                       AccentHover                  Text                         Muted                        Soft                         SoftHover                    Canvas                       Subtle                       Track                        SelSoft                      ToastBg
    static readonly Color[] LightPalette = { Color.FromArgb(244, 245, 250), Color.White,                 Color.FromArgb(79, 70, 229), Color.FromArgb(99, 91, 240), Color.FromArgb(31, 41, 55),  Color.FromArgb(107, 114, 128), Color.FromArgb(235, 237, 245), Color.FromArgb(222, 225, 238), Color.FromArgb(226, 229, 238), Color.FromArgb(250, 250, 254), Color.FromArgb(200, 204, 216), Color.FromArgb(238, 237, 253), Color.FromArgb(31, 41, 55) };
    static readonly Color[] DarkPalette  = { Color.FromArgb(23, 25, 32),    Color.FromArgb(34, 37, 47),  Color.FromArgb(99, 91, 240), Color.FromArgb(124, 117, 255), Color.FromArgb(229, 231, 235), Color.FromArgb(156, 163, 175), Color.FromArgb(46, 50, 63),    Color.FromArgb(60, 65, 81),    Color.FromArgb(17, 18, 23),    Color.FromArgb(28, 31, 39),    Color.FromArgb(74, 80, 98),    Color.FromArgb(53, 52, 102),   Color.FromArgb(58, 63, 80) };

    static Color[] Slots() { return new Color[] { Bg, Card, Accent, AccentHover, Text, Muted, Soft, SoftHover, Canvas, Subtle, Track, SelSoft, ToastBg }; }
    static void Use(Color[] p)
    {
        Bg = p[0]; Card = p[1]; Accent = p[2]; AccentHover = p[3]; Text = p[4]; Muted = p[5]; Soft = p[6];
        SoftHover = p[7]; Canvas = p[8]; Subtle = p[9]; Track = p[10]; SelSoft = p[11]; ToastBg = p[12];
    }

    /// <summary>True if Windows is set to dark mode for apps.</summary>
    public static bool SystemDark()
    {
        try {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) {
                object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                return v is int && (int)v == 0;
            }
        } catch { return false; }
    }
    static bool Resolve()
    {
        int m = Settings.ThemeOverride >= 0 ? Settings.ThemeOverride : Settings.ThemeMode;
        return m == 2 || (m == 0 && SystemDark());
    }

    /// <summary>Picks the palette; call once at startup, after Settings.Load().</summary>
    public static void Init() { Dark = Resolve(); Use(Dark ? DarkPalette : LightPalette); }

    /// <summary>Re-checks the setting (Windows changed it, or the user picked a mode) and restyles open windows.</summary>
    public static void Refresh()
    {
        bool want = Resolve();
        if (want == Dark) return;
        Color[] old = Slots();
        Dark = want; Use(want ? DarkPalette : LightPalette);
        Color[] now = Slots();
        foreach (Form f in new List<Form>(Application.OpenForms.Cast<Form>())) {
            if (f.FormBorderStyle == FormBorderStyle.None) continue;   // popups and toasts pick up the new colours when created
            Remap(f, old, now); TitleBar(f); f.Invalidate(true);
        }
    }

    static Color MapColor(Color c, Color[] old, Color[] now)
    {
        int a = c.ToArgb();
        for (int i = 0; i < old.Length; i++) if (old[i].ToArgb() == a) return now[i];
        return c;
    }
    // Controls that kept the default black text get the theme's text colour so they stay readable.
    static void Remap(Control c, Color[] old, Color[] now)
    {
        Color fore = MapColor(c.ForeColor, old, now);
        if (fore.ToArgb() == SystemColors.ControlText.ToArgb()) fore = Text;
        c.BackColor = MapColor(c.BackColor, old, now); c.ForeColor = fore;
        ScrollBars(c);
        foreach (Control ch in c.Controls) Remap(ch, old, now);
        c.Invalidate();
    }
    static void ScrollBars(Control c)
    {
        if (c is ScrollableControl && c.IsHandleCreated) Native.SetWindowTheme(c.Handle, Dark ? "DarkMode_Explorer" : "Explorer", null);
    }

    /// <summary>Dark (or light) title bar to match, on Windows 10 1809+ and 11.</summary>
    public static void TitleBar(Form f)
    {
        if (!f.IsHandleCreated) return;
        int on = Dark ? 1 : 0;
        if (Native.DwmSetWindowAttribute(f.Handle, 20, ref on, 4) != 0) Native.DwmSetWindowAttribute(f.Handle, 19, ref on, 4);
        Native.SetWindowPos(f.Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37 /*NOMOVE|NOSIZE|NOZORDER|NOACTIVATE|FRAMECHANGED*/);
        // Windows does not always repaint the title bar by itself after the attribute changes
        Native.RedrawWindow(f.Handle, IntPtr.Zero, IntPtr.Zero, 0x581 /*INVALIDATE|FRAME|ALLCHILDREN|UPDATENOW*/);
        // ...and DWM only re-reads the attribute when the frame's active state changes, so toggle it
        bool active = Form.ActiveForm == f;
        Native.SendMessage(f.Handle, 0x86 /*WM_NCACTIVATE*/, active ? IntPtr.Zero : (IntPtr)1, IntPtr.Zero);
        Native.SendMessage(f.Handle, 0x86, active ? (IntPtr)1 : IntPtr.Zero, IntPtr.Zero);
    }

    /// <summary>Called for each window: dark title bar once it exists, and default-black text made readable.</summary>
    public static void Hook(Form f)
    {
        f.HandleCreated += delegate { if (Dark) TitleBar(f); };
        f.Shown += delegate { if (Dark) Style(f); };
    }
    static void Style(Control c)
    {
        if (c.ForeColor.ToArgb() == SystemColors.ControlText.ToArgb()) c.ForeColor = Text;
        ScrollBars(c);
        foreach (Control ch in c.Controls) Style(ch);
    }
    public static readonly Font Body = new Font("Segoe UI", 10f), Title = new Font("Segoe UI Semibold", 17f), Small = new Font("Segoe UI", 9f);
    public static GraphicsPath Round(Rectangle r, int rad)
    {
        GraphicsPath p = new GraphicsPath(); int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
}

class RoundButton : Control
{
    public bool Primary, Selected; public Color Swatch = Color.Empty; bool hover, press;
    public int Radius = 12;
    public RoundButton(string text)
    {
        Text = text; Font = Theme.Body; Height = 38; Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Width = TextRenderer.MeasureText(text, Font).Width + 32;
        MouseEnter += delegate { hover = true; Invalidate(); };
        MouseLeave += delegate { hover = false; press = false; Invalidate(); };
        MouseDown += delegate { press = true; Invalidate(); };
        MouseUp += delegate { press = false; Invalidate(); };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        Color fill, fore;
        if (Primary || Selected) { fill = hover ? Theme.AccentHover : Theme.Accent; fore = Color.White; }
        else { fill = hover ? Theme.SoftHover : Theme.Soft; fore = Theme.Text; }
        if (press) fill = ControlPaint.Dark(fill, 0.08f);
        Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
        using (GraphicsPath gp = Theme.Round(r, Radius)) using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, gp);
        Rectangle tr = ClientRectangle;
        if (!Swatch.IsEmpty) {
            using (SolidBrush sb = new SolidBrush(Swatch)) g.FillEllipse(sb, 12, Height / 2 - 8, 16, 16);
            g.DrawEllipse(Pens.Gray, 12, Height / 2 - 8, 16, 16); tr = new Rectangle(16, 0, Width - 16, Height);
        }
        TextRenderer.DrawText(g, Text, Font, tr, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

class Switch : Control
{
    public bool Checked; public event EventHandler Toggled;
    public Switch(string text, bool on)
    {
        Text = text; Checked = on; Font = Theme.Body; Height = 30; Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        Width = TextRenderer.MeasureText(text, Font).Width + 60;
        Click += delegate { Checked = !Checked; Invalidate(); if (Toggled != null) Toggled(this, EventArgs.Empty); };
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent != null ? Parent.BackColor : Theme.Card);
        Rectangle t = new Rectangle(0, 4, 42, 22);
        using (GraphicsPath gp = Theme.Round(t, 11)) using (SolidBrush b = new SolidBrush(Checked ? Theme.Accent : Theme.Track)) g.FillPath(b, gp);
        g.FillEllipse(Brushes.White, Checked ? t.Right - 20 : t.X + 2, t.Y + 2, 18, 18);
        TextRenderer.DrawText(g, Text, Font, new Rectangle(52, 0, Width - 52, Height), Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

class ListPopup : Form
{
    readonly string[] items; readonly bool preview; readonly Action<int> pick;
    int sel, hover = -1, top; string typed = ""; DateTime typedAt = DateTime.MinValue;
    const int RowH = 32, MaxRows = 9, Pad = 6;
    int Rows { get { return Math.Min(MaxRows, items.Length); } }
    public ListPopup(string[] it, int selected, int width, bool prev, Action<int> onPick)
    {
        items = it; sel = selected; preview = prev; pick = onPick;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true; BackColor = Theme.Card; TopMost = true; Font = Theme.Body;
        Size = new Size(width, Rows * RowH + 2 * Pad);
        Region = new Region(Theme.Round(new Rectangle(0, 0, Width, Height), 12));
        EnsureVisible(); top = Math.Max(0, Math.Min(items.Length - Rows, sel - Rows / 2));
        Deactivate += delegate { Close(); };
    }
    void EnsureVisible()
    {
        if (sel < 0) return;
        if (sel < top) top = sel;
        if (sel >= top + Rows) top = sel - Rows + 1;
    }
    int RowAt(Point p)
    {
        int k = (p.Y - Pad) / RowH;
        if (p.Y < Pad || k < 0 || k >= Rows) return -1;
        return top + k;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Theme.SoftHover);
        using (GraphicsPath gp = Theme.Round(new Rectangle(1, 1, Width - 3, Height - 3), 11)) using (SolidBrush b = new SolidBrush(Theme.Card)) g.FillPath(b, gp);
        int rw = Width - 2 * Pad - (items.Length > MaxRows ? 8 : 0);
        for (int k = 0; k < Rows; k++) {
            int i = top + k; Rectangle r = new Rectangle(Pad, Pad + k * RowH, rw, RowH - 2);
            if (i == hover || i == sel) {
                using (GraphicsPath gp = Theme.Round(r, 8)) using (SolidBrush b = new SolidBrush(i == hover ? Theme.Soft : Theme.SelSoft)) g.FillPath(b, gp);
            }
            Font f = Theme.Body; bool own = false;
            if (preview) { try { f = new Font(items[i], 11f, FontStyle.Regular); own = true; } catch { f = Theme.Body; } }
            TextRenderer.DrawText(g, items[i], f, new Rectangle(r.X + 10, r.Y, r.Width - 14, r.Height), i == sel ? Theme.Accent : Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            if (own) f.Dispose();
        }
        if (items.Length > MaxRows) {
            int track = Rows * RowH, th = Math.Max(24, track * Rows / items.Length);
            int ty = Pad + (track - th) * top / Math.Max(1, items.Length - Rows);
            using (GraphicsPath gp = Theme.Round(new Rectangle(Width - Pad - 5, ty, 4, th), 2)) using (SolidBrush b = new SolidBrush(Theme.Track)) g.FillPath(b, gp);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e) { int i = RowAt(e.Location); if (i != hover) { hover = i; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        top = Math.Max(0, Math.Min(items.Length - Rows, top + (e.Delta > 0 ? -3 : 3)));
        hover = RowAt(PointToClient(Cursor.Position)); Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int i = RowAt(e.Location);
        if (i >= 0) { Close(); pick(i); }
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Escape) Close();
        else if (e.KeyCode == Keys.Enter) { int i = sel; Close(); if (i >= 0) pick(i); }
        else if (e.KeyCode == Keys.Down && sel < items.Length - 1) { sel++; EnsureVisible(); Invalidate(); }
        else if (e.KeyCode == Keys.Up && sel > 0) { sel--; EnsureVisible(); Invalidate(); }
        base.OnKeyDown(e);
    }
    protected override void OnKeyPress(KeyPressEventArgs e)
    {
        if (char.IsControl(e.KeyChar)) return;
        if ((DateTime.Now - typedAt).TotalMilliseconds > 800) typed = "";
        typedAt = DateTime.Now; typed += e.KeyChar;
        for (int i = 0; i < items.Length; i++)
            if (items[i].StartsWith(typed, StringComparison.OrdinalIgnoreCase)) { sel = i; EnsureVisible(); Invalidate(); break; }
    }
}

class DropDown : Control
{
    public string[] Items = new string[0]; public string Prefix = ""; public bool PreviewFonts;
    public event EventHandler Changed; int idx = -1; bool hover;
    public int SelectedIndex { get { return idx; } set { idx = value; Invalidate(); } }
    public string SelectedText { get { return idx >= 0 && idx < Items.Length ? Items[idx] : ""; } }
    public DropDown()
    {
        Font = Theme.Body; Height = 38; Width = 160; Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        MouseEnter += delegate { hover = true; Invalidate(); };
        MouseLeave += delegate { hover = false; Invalidate(); };
        Click += delegate { Open(); };
    }
    void Open()
    {
        if (Items.Length == 0) return;
        ListPopup pop = new ListPopup(Items, idx, Math.Max(Width, PreviewFonts ? 240 : Width), PreviewFonts, delegate(int i) {
            idx = i; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty);
        });
        Point sp = PointToScreen(new Point(0, Height + 4));
        Rectangle wa = Screen.FromControl(this).WorkingArea;
        if (sp.Y + pop.Height > wa.Bottom) sp.Y = PointToScreen(Point.Empty).Y - pop.Height - 4;
        if (sp.X + pop.Width > wa.Right) sp.X = wa.Right - pop.Width;
        pop.Location = sp; pop.Show(FindForm());
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (GraphicsPath gp = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12)) using (SolidBrush b = new SolidBrush(hover ? Theme.SoftHover : Theme.Soft)) g.FillPath(b, gp);
        TextRenderer.DrawText(g, Prefix + SelectedText, Font, new Rectangle(14, 0, Width - 40, Height), Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        int cx = Width - 20, cy = Height / 2;
        using (Pen p = new Pen(Theme.Muted, 2f)) { p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; g.DrawLines(p, new Point[] { new Point(cx - 5, cy - 2), new Point(cx, cy + 3), new Point(cx + 5, cy - 2) }); }
    }
}

class Stepper : Control
{
    public int Min = 6, Max = 300; int val = 24, hz = -1; public event EventHandler Changed; TextBox ed;
    public int Value { get { return val; } set { val = Math.Max(Min, Math.Min(Max, value)); Invalidate(); } }
    public Stepper()
    {
        Font = Theme.Body; Size = new Size(124, 38); Cursor = Cursors.Hand;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        MouseLeave += delegate { hz = -1; Invalidate(); };
    }
    int Zone(int x) { return x < 38 ? 0 : (x > Width - 38 ? 2 : 1); }
    void Set(int v)
    {
        int nv = Math.Max(Min, Math.Min(Max, v));
        if (nv == val) return;
        val = nv; Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty);
    }
    protected override void OnMouseMove(MouseEventArgs e) { int z = Zone(e.X); if (z != hz) { hz = z; Invalidate(); } base.OnMouseMove(e); }
    protected override void OnMouseWheel(MouseEventArgs e) { Set(val + (e.Delta > 0 ? 1 : -1)); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int z = Zone(e.X);
        if (z == 0) Set(val - 1); else if (z == 2) Set(val + 1); else BeginType();
    }
    void BeginType()
    {
        if (ed != null) return;
        ed = new TextBox { BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center, Font = Font, BackColor = Theme.Soft, ForeColor = Theme.Text, Bounds = new Rectangle(40, 9, Width - 80, 22), Text = val.ToString() };
        ed.KeyDown += delegate(object s, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; EndType(true); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndType(false); }
        };
        ed.LostFocus += delegate { EndType(true); };
        Controls.Add(ed); ed.SelectAll(); ed.Focus();
    }
    void EndType(bool commit)
    {
        if (ed == null) return;
        TextBox t = ed; ed = null; int n;
        if (commit && int.TryParse(t.Text, out n)) Set(n);
        Controls.Remove(t); t.Dispose(); Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Theme.Bg);
        using (GraphicsPath gp = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), 12)) using (SolidBrush b = new SolidBrush(Theme.Soft)) g.FillPath(b, gp);
        using (SolidBrush hb = new SolidBrush(Theme.SoftHover)) {
            if (hz == 0) g.FillEllipse(hb, 4, 4, 30, 30);
            if (hz == 2) g.FillEllipse(hb, Width - 35, 4, 30, 30);
        }
        using (Pen p = new Pen(Theme.Text, 2f)) {
            p.StartCap = p.EndCap = LineCap.Round;
            g.DrawLine(p, 13, 19, 25, 19);
            g.DrawLine(p, Width - 26, 19, Width - 14, 19); g.DrawLine(p, Width - 20, 13, Width - 20, 25);
        }
        if (ed == null) TextRenderer.DrawText(g, val.ToString(), Font, new Rectangle(38, 0, Width - 76, Height), Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
    }
}

class Stroke { public List<PointF> Pts = new List<PointF>(); public Color C; public float W; public bool Hi; }

// A crop step in the history. Before is Rectangle.Empty when the whole image was showing.
class CropOp { public Rectangle Before, After; }

// An arrow, a rectangle outline, or a blur box, defined by two corner points (image coordinates).
class Shape
{
    public string Kind;           // "arrow", "rect" or "blur"
    public PointF A, B;
    public Color C; public float W = 4f;
    Bitmap px; Rectangle pxRect; int pxBlock;   // cached mosaic for blur boxes

    public RectangleF Bounds { get { return RectangleF.FromLTRB(Math.Min(A.X, B.X), Math.Min(A.Y, B.Y), Math.Max(A.X, B.X), Math.Max(A.Y, B.Y)); } }

    /// <summary>True if the shape is too small to be worth keeping (a click without a drag).</summary>
    public bool Tiny { get { return Kind == "arrow" ? Math.Abs(B.X - A.X) + Math.Abs(B.Y - A.Y) < 6f : Bounds.Width < 4f || Bounds.Height < 4f; } }

    public void Draw(Graphics g, Bitmap src)
    {
        if (Kind == "rect") {
            RectangleF r = Bounds;
            using (Pen p = new Pen(C, W)) { p.LineJoin = LineJoin.Miter; g.DrawRectangle(p, r.X, r.Y, r.Width, r.Height); }
        }
        else if (Kind == "arrow") DrawArrow(g);
        else if (Kind == "blur") DrawBlur(g, src);
    }

    void DrawArrow(Graphics g)
    {
        float dx = B.X - A.X, dy = B.Y - A.Y, len = (float)Math.Sqrt(dx * dx + dy * dy);
        if (len < 1f) return;
        float head = Math.Min(len, Math.Max(14f, W * 4.5f)), ux = dx / len, uy = dy / len;
        // the shaft stops inside the head so the tip stays sharp
        PointF shaftEnd = new PointF(B.X - ux * head * 0.9f, B.Y - uy * head * 0.9f);
        using (Pen p = new Pen(C, W)) { p.StartCap = LineCap.Round; g.DrawLine(p, A, shaftEnd); }
        float hw = head * 0.5f;   // half the width of the head; (-uy, ux) is perpendicular to the arrow
        PointF[] tri = {
            B,
            new PointF(B.X - ux * head - uy * hw, B.Y - uy * head + ux * hw),
            new PointF(B.X - ux * head + uy * hw, B.Y - uy * head - ux * hw)
        };
        using (SolidBrush b = new SolidBrush(C)) g.FillPolygon(b, tri);
    }

    // A mosaic of the original image (not a soft blur, which can be partly undone): hides text reliably.
    void DrawBlur(Graphics g, Bitmap src)
    {
        if (src == null) return;
        Rectangle r = Rectangle.Intersect(Rectangle.Round(Bounds), new Rectangle(0, 0, src.Width, src.Height));
        if (r.Width < 2 || r.Height < 2) return;
        int block = Math.Min(64, Math.Max(Math.Max(10, Math.Max(src.Width, src.Height) / 120), Math.Min(r.Width, r.Height) / 5));
        if (px == null || pxRect != r || pxBlock != block) {
            if (px != null) px.Dispose();
            px = Mosaic(src, r, block); pxRect = r; pxBlock = block;
        }
        if (px == null) return;
        InterpolationMode im = g.InterpolationMode; PixelOffsetMode po = g.PixelOffsetMode;
        g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(px, r, 0, 0, px.Width, px.Height, GraphicsUnit.Pixel);
        g.InterpolationMode = im; g.PixelOffsetMode = po;
    }

    static Bitmap Mosaic(Bitmap src, Rectangle r, int block)
    {
        int sw = Math.Max(1, (r.Width + block - 1) / block), sh = Math.Max(1, (r.Height + block - 1) / block);
        using (Bitmap small = new Bitmap(sw, sh, PixelFormat.Format32bppArgb)) {
            using (Graphics g = Graphics.FromImage(small)) {      // each small pixel is the average of one block
                g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(src, new Rectangle(0, 0, sw, sh), r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel);
            }
            Bitmap big = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(big)) {        // blow the blocks back up without smoothing
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(small, new Rectangle(0, 0, r.Width, r.Height), 0, 0, sw, sh, GraphicsUnit.Pixel);
            }
            return big;
        }
    }

    /// <summary>Is the point on this shape (within margin m)? Used by the eraser.</summary>
    public bool Hit(PointF p, float m)
    {
        if (Kind == "arrow") return DistToSegment(p, A, B) <= m + W / 2;
        RectangleF r = Bounds;
        if (Kind == "blur") return RectangleF.Inflate(r, m, m).Contains(p);
        float t = m + W / 2;   // rectangle: only the outline counts, not the empty inside
        RectangleF outer = RectangleF.Inflate(r, t, t), inner = RectangleF.Inflate(r, -t, -t);
        return outer.Contains(p) && (inner.Width <= 0 || inner.Height <= 0 || !inner.Contains(p));
    }

    static float DistToSegment(PointF p, PointF a, PointF b)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y, l2 = dx * dx + dy * dy;
        float t = l2 < 1e-6f ? 0f : Math.Max(0f, Math.Min(1f, ((p.X - a.X) * dx + (p.Y - a.Y) * dy) / l2));
        float cx = a.X + t * dx - p.X, cy = a.Y + t * dy - p.Y;
        return (float)Math.Sqrt(cx * cx + cy * cy);
    }
}

class TextAnn
{
    public RectangleF R; public string Text = ""; public string FontName = "Segoe UI"; public float Size = 24;
    public bool Bold, Italic; public Color C = Color.Red;
    public Font MakeFont(float scale)
    {
        FontStyle st = (Bold ? FontStyle.Bold : FontStyle.Regular) | (Italic ? FontStyle.Italic : FontStyle.Regular);
        try { return new Font(FontName, Math.Max(1f, Size * scale), st, GraphicsUnit.Pixel); }
        catch { return new Font("Segoe UI", Math.Max(1f, Size * scale), FontStyle.Regular, GraphicsUnit.Pixel); }
    }
}

class Canvas : Control
{
    public Bitmap Img; public new float Scale = 1f; public Action<Graphics> DrawContent;
    public Canvas()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Canvas;
    }
    public PointF Origin()
    {
        if (Img == null) return PointF.Empty;
        return new PointF((float)Math.Floor((Width - Img.Width * Scale) / 2), (float)Math.Floor((Height - Img.Height * Scale) / 2));
    }
    public PointF ToImg(Point p) { PointF o = Origin(); return new PointF((p.X - o.X) / Scale, (p.Y - o.Y) / Scale); }
    public Point ToView(PointF p) { PointF o = Origin(); return new Point((int)Math.Round(o.X + p.X * Scale), (int)Math.Round(o.Y + p.Y * Scale)); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.Clear(BackColor);
        if (Img == null) return;
        PointF o = Origin();
        RectangleF dest = new RectangleF(o.X, o.Y, Img.Width * Scale, Img.Height * Scale);
        using (SolidBrush sh = new SolidBrush(Color.FromArgb(30, 0, 0, 0))) g.FillRectangle(sh, dest.X + 2, dest.Y + 3, dest.Width, dest.Height);
        g.InterpolationMode = Scale < 1f ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.DrawImage(Img, dest, new RectangleF(0, 0, Img.Width, Img.Height), GraphicsUnit.Pixel);
        GraphicsState st = g.Save();
        g.TranslateTransform(o.X, o.Y); g.ScaleTransform(Scale, Scale);
        g.SetClip(new RectangleF(0, 0, Img.Width, Img.Height));
        if (DrawContent != null) DrawContent(g);
        g.Restore(st);
    }
}

class EditorForm : Form
{
    Bitmap img; readonly List<object> items = new List<object>();
    Canvas cv = new Canvas(); Panel host; TextBox tb; Font tbFont;
    FlowLayoutPanel bar, props;
    RoundButton bPen, bHi, bArrow, bRect, bBlur, bEr, bText, bBold, bItalic, bTextColor, bDelete;
    readonly Dictionary<string, RoundButton> toolBtns = new Dictionary<string, RoundButton>();
    Shape curShape;
    DropDown cbFont; Stepper nudSize; Label lblZoom;
    string tool = "pen"; Color penColor = Color.FromArgb(Settings.PenArgb);
    Stroke curStroke; TextAnn sel, editing; TextAnn def = new TextAnn();
    int drag; PointF dragStart; RectangleF dragOrig;
    bool fit = true, loading, relaying, saved; float zoom = 1f;
    // Cropping only changes the part of the image that is shown and saved. Annotations keep their original
    // image coordinates, so undoing a crop brings back everything exactly as it was.
    Rectangle crop = Rectangle.Empty;
    readonly List<object> redo = new List<object>();
    bool cropping; PointF cropA, cropB;
    RoundButton bCrop;
    Bitmap measureBmp = new Bitmap(1, 1);

    public EditorForm(Bitmap b)
    {
        img = b; cv.Img = b; def.C = penColor;
        Text = "Snipping Tool"; StartPosition = FormStartPosition.CenterScreen; BackColor = Theme.Bg; Font = Theme.Body;
        AppIcon.Apply(this);
        MinimumSize = new Size(460, 340);
        ClientSize = new Size(Math.Max(760, Math.Min(b.Width + 60, 1400)), Math.Max(420, Math.Min(b.Height + 170, 900)));

        bar = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(12, 10, 12, 4), BackColor = Theme.Card };
        Action<Control> add = delegate(Control c) { c.Margin = new Padding(0, 0, 8, 6); bar.Controls.Add(c); };
        RoundButton bNew = new RoundButton("+ New") { Primary = true }; bNew.Click += delegate { Program.StartCapture(this); }; add(bNew);
        RoundButton bSave = new RoundButton("Save"); bSave.Click += delegate { SaveAs(); }; add(bSave);
        RoundButton bCopy = new RoundButton("Copy"); bCopy.Click += delegate { CopyToClipboard(); }; add(bCopy);
        add(new Label { Width = 6, Height = 1 });
        bPen = new RoundButton("Pen"); bPen.Click += delegate { SetTool("pen"); }; add(bPen);
        bHi = new RoundButton("Highlighter"); bHi.Click += delegate { SetTool("hi"); }; add(bHi);
        bArrow = new RoundButton("Arrow"); bArrow.Click += delegate { SetTool("arrow"); }; add(bArrow);
        bRect = new RoundButton("Rectangle"); bRect.Click += delegate { SetTool("rect"); }; add(bRect);
        bBlur = new RoundButton("Blur"); bBlur.Click += delegate { SetTool("blur"); }; add(bBlur);
        bText = new RoundButton("Text"); bText.Click += delegate { SetTool("text"); }; add(bText);
        bEr = new RoundButton("Eraser"); bEr.Click += delegate { SetTool("er"); }; add(bEr);
        bCrop = new RoundButton("Crop"); bCrop.Click += delegate { SetTool("crop"); }; add(bCrop);
        toolBtns["crop"] = bCrop;
        toolBtns["pen"] = bPen; toolBtns["hi"] = bHi; toolBtns["arrow"] = bArrow; toolBtns["rect"] = bRect;
        toolBtns["blur"] = bBlur; toolBtns["text"] = bText; toolBtns["er"] = bEr;
        RoundButton bCol = new RoundButton("Pen color"); bCol.Click += delegate {
            using (ColorDialog cd = new ColorDialog()) { cd.Color = penColor; if (cd.ShowDialog() == DialogResult.OK) { penColor = cd.Color; Settings.PenArgb = penColor.ToArgb(); Settings.Save(); } }
        }; add(bCol);
        RoundButton bUndo = new RoundButton("Undo"); bUndo.Click += delegate { Undo(); }; add(bUndo);
        RoundButton bRedo = new RoundButton("Redo"); bRedo.Click += delegate { Redo(); }; add(bRedo);
        add(new Label { Width = 6, Height = 1 });
        FlowLayoutPanel zg = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0), Padding = new Padding(0), BackColor = Theme.Card };
        Action<Control> addz = delegate(Control c) { c.Margin = new Padding(0, 0, 8, 6); zg.Controls.Add(c); };
        RoundButton bOut = new RoundButton("-") { Width = 40 }; bOut.Click += delegate { Zoom(1f / 1.25f); }; addz(bOut);
        lblZoom = new Label { AutoSize = false, Width = 52, Height = 38, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.Muted }; addz(lblZoom);
        RoundButton bIn = new RoundButton("+") { Width = 40 }; bIn.Click += delegate { Zoom(1.25f); }; addz(bIn);
        RoundButton bFit = new RoundButton("Fit"); bFit.Click += delegate { fit = true; Relayout(); }; addz(bFit); bar.Controls.Add(zg);

        props = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(12, 8, 12, 2), BackColor = Theme.Subtle, Visible = false };
        props.Controls.Add(new Label { Text = "Text", AutoSize = false, Width = 42, Height = 38, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, Margin = new Padding(0, 0, 4, 6) });
        List<string> fams = new List<string>(); foreach (FontFamily ff in FontFamily.Families) fams.Add(ff.Name);
        cbFont = new DropDown { Items = fams.ToArray(), PreviewFonts = true, Width = 210, Margin = new Padding(0, 0, 8, 6) };
        cbFont.Changed += delegate { ApplyProp(); };
        nudSize = new Stepper { Margin = new Padding(0, 0, 8, 6) };
        nudSize.Changed += delegate { ApplyProp(); };
        bBold = new RoundButton("B") { Width = 44, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
        bBold.Click += delegate { bBold.Selected = !bBold.Selected; bBold.Invalidate(); ApplyProp(); };
        bItalic = new RoundButton("I") { Width = 44, Font = new Font("Segoe UI", 10f, FontStyle.Italic) };
        bItalic.Click += delegate { bItalic.Selected = !bItalic.Selected; bItalic.Invalidate(); ApplyProp(); };
        bTextColor = new RoundButton("Text color") { Swatch = def.C }; bTextColor.Width += 26;
        bTextColor.Click += delegate {
            using (ColorDialog cd = new ColorDialog()) {
                cd.Color = def.C;
                if (cd.ShowDialog() == DialogResult.OK) { bTextColor.Swatch = cd.Color; bTextColor.Invalidate(); ApplyProp(); }
            }
        };
        bDelete = new RoundButton("Delete") { Visible = false };
        bDelete.Click += delegate { DeleteSelected(); };
        foreach (Control c in new Control[] { bBold, bItalic, bTextColor, bDelete }) c.Margin = new Padding(0, 0, 8, 6);
        props.Controls.AddRange(new Control[] { cbFont, nudSize, bBold, bItalic, bTextColor, bDelete });

        host = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        host.Controls.Add(cv);
        host.Resize += delegate { Relayout(); };
        Controls.Add(host); Controls.Add(props); Controls.Add(bar);

        tb = new TextBox { Multiline = true, WordWrap = true, AcceptsReturn = true, BorderStyle = BorderStyle.None, Visible = false, ScrollBars = ScrollBars.None };
        cv.Controls.Add(tb);
        tb.TextChanged += delegate {
            if (editing == null || loading) return;
            editing.Text = tb.Text; GrowToFit(editing); PositionEditor(); cv.Invalidate();
        };
        tb.LostFocus += delegate { CommitEdit(); };
        tb.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { CommitEdit(); e.Handled = true; e.SuppressKeyPress = true; } };

        cv.DrawContent = DrawAll;
        cv.MouseDown += CvDown; cv.MouseMove += CvMove; cv.MouseUp += CvUp; cv.DoubleClick += CvDouble;
        cv.MouseWheel += delegate(object s, MouseEventArgs e) { if ((ModifierKeys & Keys.Control) != 0) Zoom(e.Delta > 0 ? 1.15f : 1f / 1.15f); };

        SetTool("pen");
        KeyPreview = true;
        KeyDown += OnKey;
        FormClosing += OnClosing;
        Load += delegate { Relayout(); };
    }

    void OnKey(object s, KeyEventArgs e)
    {
        bool typing = editing != null || ActiveControl is DropDown || ActiveControl is Stepper || ActiveControl is TextBox;
        if (e.KeyCode == Keys.Escape && cropping) { cropping = false; cv.Invalidate(); return; }
        if (e.KeyCode == Keys.Escape && editing == null && sel != null) { Select(null); return; }
        if (typing) return;
        if (e.Control && e.KeyCode == Keys.S) SaveAs();
        else if (e.Control && e.KeyCode == Keys.C && !e.Shift) CopyToClipboard();
        else if (e.Control && e.KeyCode == Keys.N) Program.StartCapture(this);
        else if (e.Control && e.Shift && e.KeyCode == Keys.Z) Redo();
        else if (e.Control && e.KeyCode == Keys.Z) Undo();
        else if (e.Control && e.KeyCode == Keys.Y) Redo();
        else if (e.KeyCode == Keys.Delete && sel != null) DeleteSelected();
    }

    void OnClosing(object s, FormClosingEventArgs e)
    {
        CommitEdit();
        if (Settings.PromptToSave && !saved) {
            DialogResult r = MessageBox.Show(this, "Do you want to save changes to this snip?", "Snipping Tool", MessageBoxButtons.YesNoCancel);
            if (r == DialogResult.Cancel) { e.Cancel = true; return; }
            if (r == DialogResult.Yes && !SaveAs()) e.Cancel = true;
        }
    }

    // ---- the visible part of the image (all of it unless cropped) ----
    Rectangle View { get { return crop.IsEmpty ? new Rectangle(0, 0, img.Width, img.Height) : crop; } }
    // Mouse position in the original image's coordinates, which is what annotations use.
    PointF ToBase(Point p) { PointF q = cv.ToImg(p); return new PointF(q.X + View.X, q.Y + View.Y); }
    PointF ClampToView(PointF p) { Rectangle v = View; return new PointF(Math.Max(v.Left, Math.Min(v.Right, p.X)), Math.Max(v.Top, Math.Min(v.Bottom, p.Y))); }

    void SetView(Rectangle r)
    {
        CommitEdit();
        Rectangle full = new Rectangle(0, 0, img.Width, img.Height);
        crop = (r.IsEmpty || r == full) ? Rectangle.Empty : r;
        if (cv.Img != null && cv.Img != img) cv.Img.Dispose();
        cv.Img = crop.IsEmpty ? img : img.Clone(crop, PixelFormat.Format32bppArgb);
        Relayout(); cv.Invalidate();
    }
    void ApplyCrop(RectangleF f)
    {
        Rectangle v = View, r = Rectangle.Intersect(Rectangle.Round(f), v);
        if (r.Width < 8 || r.Height < 8 || r == v) { cv.Invalidate(); return; }   // too small, or nothing changes
        AddItem(new CropOp { Before = crop, After = r });
        SetView(r);
    }

    // ---- layout / zoom ----
    void Relayout()
    {
        if (relaying || img == null || host == null) return;
        relaying = true;
        try {
            const int pad = 16;
            Size av = host.ClientSize;
            if (av.Width < 10 || av.Height < 10) return;
            if (fit) {
                host.AutoScroll = false;
                float sc = Math.Min(1f, Math.Min((av.Width - 2f * pad) / View.Width, (av.Height - 2f * pad) / View.Height));
                cv.Scale = Math.Max(0.05f, sc);
                cv.Location = Point.Empty; cv.Size = host.ClientSize;
            } else {
                host.AutoScroll = true;
                cv.Scale = zoom;
                cv.Size = new Size(Math.Max(host.ClientSize.Width, (int)(View.Width * zoom + 2 * pad)), Math.Max(host.ClientSize.Height, (int)(View.Height * zoom + 2 * pad)));
            }
            lblZoom.Text = (int)Math.Round(cv.Scale * 100) + "%";
            if (editing != null) PositionEditor();
            cv.Invalidate();
        } finally { relaying = false; }
    }
    void Zoom(float factor)
    {
        if (fit) { zoom = cv.Scale; fit = false; }
        zoom = Math.Max(0.1f, Math.Min(8f, zoom * factor));
        Relayout();
    }

    // ---- tools / selection ----
    void SetTool(string t)
    {
        CommitEdit();
        tool = t;
        foreach (KeyValuePair<string, RoundButton> kv in toolBtns) { kv.Value.Selected = kv.Key == t; kv.Value.Invalidate(); }
        if (t != "text") sel = null;
        props.Visible = t == "text";
        cv.Cursor = t == "er" ? Cursors.No : Cursors.Cross;
        UpdateProps(); cv.Invalidate();
    }
    void Select(TextAnn t) { sel = t; UpdateProps(); cv.Invalidate(); }
    void UpdateProps()
    {
        loading = true;
        TextAnn t = sel != null ? sel : def;
        int i = Array.IndexOf(cbFont.Items, t.FontName); cbFont.SelectedIndex = i >= 0 ? i : Array.IndexOf(cbFont.Items, "Segoe UI");
        nudSize.Value = (int)Math.Round(t.Size);
        bBold.Selected = t.Bold; bItalic.Selected = t.Italic; bTextColor.Swatch = t.C;
        bDelete.Visible = sel != null;
        bBold.Invalidate(); bItalic.Invalidate(); bTextColor.Invalidate();
        loading = false;
    }
    void ApplyProp()
    {
        if (loading) return;
        TextAnn[] targets = sel != null ? new TextAnn[] { def, sel } : new TextAnn[] { def };
        foreach (TextAnn t in targets) {
            if (cbFont.SelectedIndex >= 0) t.FontName = cbFont.SelectedText;
            t.Size = nudSize.Value; t.Bold = bBold.Selected; t.Italic = bItalic.Selected; t.C = bTextColor.Swatch;
        }
        if (sel != null) { GrowToFit(sel); if (editing == sel) PositionEditor(); }
        cv.Invalidate();
    }
    void DeleteSelected()
    {
        if (sel == null) return;
        editing = null; tb.Visible = false;
        items.Remove(sel); redo.Clear(); sel = null; UpdateProps(); cv.Invalidate();
    }
    // Every new action starts a new branch of history, so what could have been redone is dropped.
    void AddItem(object o) { items.Add(o); redo.Clear(); }
    void Undo()
    {
        CommitEdit();
        if (items.Count == 0) return;
        object last = items[items.Count - 1]; items.RemoveAt(items.Count - 1);
        redo.Add(last);
        if (last == sel) { sel = null; UpdateProps(); }
        CropOp c = last as CropOp;
        if (c != null) SetView(c.Before);
        saved = false; cv.Invalidate();
    }
    void Redo()
    {
        CommitEdit();
        if (redo.Count == 0) return;
        object o = redo[redo.Count - 1]; redo.RemoveAt(redo.Count - 1);
        items.Add(o);
        CropOp c = o as CropOp;
        if (c != null) SetView(c.After);
        saved = false; cv.Invalidate();
    }

    // ---- text editing ----
    void BeginEdit(TextAnn t)
    {
        CommitEdit();
        editing = t; Select(t);
        loading = true; tb.Text = t.Text; loading = false;
        PositionEditor(); tb.Visible = true; tb.Focus(); tb.SelectionStart = tb.Text.Length;
        cv.Invalidate();
    }
    void CommitEdit()
    {
        if (editing == null) return;
        TextAnn t = editing; editing = null; tb.Visible = false;
        if (t.Text.Trim().Length == 0) { items.Remove(t); if (sel == t) { sel = null; UpdateProps(); } }
        cv.Invalidate();
    }
    void PositionEditor()
    {
        if (editing == null) return;
        Point v = cv.ToView(new PointF(editing.R.X - View.X, editing.R.Y - View.Y));
        tb.Bounds = new Rectangle(v.X, v.Y, Math.Max(20, (int)(editing.R.Width * cv.Scale)), Math.Max(20, (int)(editing.R.Height * cv.Scale)));
        Font old = tbFont; tbFont = editing.MakeFont(cv.Scale); tb.Font = tbFont; if (old != null) old.Dispose();
        tb.ForeColor = editing.C;
        tb.BackColor = editing.C.GetBrightness() > 0.8f ? Color.FromArgb(60, 60, 60) : Color.White;
    }
    void GrowToFit(TextAnn t)
    {
        using (Graphics g = Graphics.FromImage(measureBmp))
        using (Font f = t.MakeFont(1f))
        using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic)) {
            SizeF sz = g.MeasureString(t.Text, f, (int)Math.Max(10f, t.R.Width), sf);
            float need = sz.Height + 6f;
            // the inline editor wraps with GDI metrics, which can differ from GDI+; size for whichever needs more lines
            Size gdi = TextRenderer.MeasureText(t.Text + "x", f, new Size((int)Math.Max(10f, t.R.Width), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
            need = Math.Max(need, gdi.Height + 6f);
            if (need > t.R.Height) t.R = new RectangleF(t.R.X, t.R.Y, t.R.Width, need);
        }
    }

    // ---- mouse ----
    TextAnn HitText(PointF p)
    {
        float m = 4f / cv.Scale;
        for (int i = items.Count - 1; i >= 0; i--) {
            TextAnn t = items[i] as TextAnn;
            if (t != null) { RectangleF r = RectangleF.Inflate(t.R, m, m); if (r.Contains(p)) return t; }
        }
        return null;
    }
    bool HandleHit(TextAnn t, PointF p)
    {
        float m = 9f / cv.Scale;
        return Math.Abs(p.X - t.R.Right) < m && Math.Abs(p.Y - t.R.Bottom) < m;
    }
    void CvDown(object s, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        CommitEdit(); cv.Focus();
        PointF p = ToBase(e.Location);
        saved = false;
        if (tool == "crop") { cropping = true; cropA = cropB = ClampToView(p); cv.Invalidate(); return; }
        if (tool == "text") {
            if (sel != null && HandleHit(sel, p)) { drag = 2; dragStart = p; dragOrig = sel.R; return; }
            TextAnn hit = HitText(p);
            if (hit != null) { Select(hit); drag = 1; dragStart = p; dragOrig = hit.R; return; }
            TextAnn t = new TextAnn { R = new RectangleF(p.X, p.Y, 0, 0), FontName = def.FontName, Size = def.Size, Bold = def.Bold, Italic = def.Italic, C = def.C };
            AddItem(t); Select(t); drag = 3; dragStart = p; return;
        }
        if (tool == "er") { EraseAt(p); return; }
        if (tool == "arrow" || tool == "rect" || tool == "blur") {
            curShape = new Shape { Kind = tool, A = p, B = p, C = penColor };
            AddItem(curShape); cv.Invalidate(); return;
        }
        curStroke = new Stroke { C = tool == "hi" ? Color.FromArgb(110, Color.Yellow) : penColor, W = tool == "hi" ? 16 : 3, Hi = tool == "hi" };
        curStroke.Pts.Add(p); AddItem(curStroke); cv.Invalidate();
    }
    void CvMove(object s, MouseEventArgs e)
    {
        PointF p = ToBase(e.Location);
        if (e.Button == MouseButtons.Left) {
            if (cropping) { cropB = ClampToView(p); cv.Invalidate(); return; }
            float dx = p.X - dragStart.X, dy = p.Y - dragStart.Y;
            if (drag == 1 && sel != null) sel.R = new RectangleF(dragOrig.X + dx, dragOrig.Y + dy, dragOrig.Width, dragOrig.Height);
            else if (drag == 2 && sel != null) { sel.R = new RectangleF(dragOrig.X, dragOrig.Y, Math.Max(30f, dragOrig.Width + dx), Math.Max(20f, dragOrig.Height + dy)); GrowToFit(sel); }
            else if (drag == 3 && sel != null) sel.R = new RectangleF(Math.Min(dragStart.X, p.X), Math.Min(dragStart.Y, p.Y), Math.Abs(dx), Math.Abs(dy));
            else if (tool == "er") EraseAt(p);
            else if (curShape != null) curShape.B = ShapeEnd(curShape, p);
            else if (curStroke != null) curStroke.Pts.Add(p);
            cv.Invalidate();
        } else if (tool == "text") {
            if (sel != null && HandleHit(sel, p)) cv.Cursor = Cursors.SizeNWSE;
            else if (HitText(p) != null) cv.Cursor = Cursors.SizeAll;
            else cv.Cursor = Cursors.Cross;
        }
    }
    void CvUp(object s, MouseEventArgs e)
    {
        if (cropping) {
            cropping = false;
            ApplyCrop(RectangleF.FromLTRB(Math.Min(cropA.X, cropB.X), Math.Min(cropA.Y, cropB.Y), Math.Max(cropA.X, cropB.X), Math.Max(cropA.Y, cropB.Y)));
            return;
        }
        if (drag == 3 && sel != null) {
            RectangleF r = sel.R;
            if (r.Width < 30 || r.Height < 20) r = new RectangleF(r.X, r.Y, Math.Max(r.Width, 240f), Math.Max(r.Height, 70f));
            sel.R = r; BeginEdit(sel);
        }
        if (curShape != null && curShape.Tiny) items.Remove(curShape);   // a click without a drag leaves nothing behind
        drag = 0; curStroke = null; curShape = null; cv.Invalidate();
    }
    // Holding Shift snaps arrows to 45 degree steps and makes rectangles and blur boxes square.
    PointF ShapeEnd(Shape sh, PointF p)
    {
        if ((Control.ModifierKeys & Keys.Shift) == 0) return p;
        float dx = p.X - sh.A.X, dy = p.Y - sh.A.Y;
        if (sh.Kind == "arrow") {
            double len = Math.Sqrt(dx * dx + dy * dy), ang = Math.Round(Math.Atan2(dy, dx) / (Math.PI / 4)) * (Math.PI / 4);
            return new PointF(sh.A.X + (float)(Math.Cos(ang) * len), sh.A.Y + (float)(Math.Sin(ang) * len));
        }
        float side = Math.Max(Math.Abs(dx), Math.Abs(dy));
        return new PointF(sh.A.X + (dx < 0 ? -side : side), sh.A.Y + (dy < 0 ? -side : side));
    }
    void CvDouble(object s, EventArgs e)
    {
        if (tool != "text") return;
        TextAnn hit = HitText(ToBase(cv.PointToClient(Cursor.Position)));
        if (hit != null) BeginEdit(hit);
    }
    void EraseAt(PointF p)
    {
        float m = 8f / cv.Scale;
        for (int i = items.Count - 1; i >= 0; i--) {
            Stroke st = items[i] as Stroke; TextAnn t = items[i] as TextAnn; Shape sp = items[i] as Shape; bool hit = false;
            if (st != null) { foreach (PointF q in st.Pts) if (Math.Abs(q.X - p.X) < m && Math.Abs(q.Y - p.Y) < m) { hit = true; break; } }
            else if (t != null) hit = t.R.Contains(p);
            else if (sp != null) hit = sp.Hit(p, m);
            if (hit) { if (t != null && t == sel) { sel = null; UpdateProps(); } items.RemoveAt(i); redo.Clear(); cv.Invalidate(); return; }
        }
    }

    // ---- drawing / output ----
    void DrawAll(Graphics g)
    {
        GraphicsState gs = g.Save();
        g.TranslateTransform(-View.X, -View.Y);       // annotations are in original-image coordinates
        DrawAllBase(g); DrawCropOverlay(g);
        g.Restore(gs);
    }
    void DrawCropOverlay(Graphics g)
    {
        if (!cropping) return;
        RectangleF c = RectangleF.FromLTRB(Math.Min(cropA.X, cropB.X), Math.Min(cropA.Y, cropB.Y), Math.Max(cropA.X, cropB.X), Math.Max(cropA.Y, cropB.Y));
        RectangleF v = View;
        using (SolidBrush dim = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) {   // darken everything outside the selection
            g.FillRectangle(dim, v.X, v.Y, v.Width, c.Top - v.Y);
            g.FillRectangle(dim, v.X, c.Bottom, v.Width, v.Bottom - c.Bottom);
            g.FillRectangle(dim, v.X, c.Top, c.Left - v.X, c.Height);
            g.FillRectangle(dim, c.Right, c.Top, v.Right - c.Right, c.Height);
        }
        using (Pen p = new Pen(Color.White, 1.5f / cv.Scale)) { p.DashStyle = DashStyle.Dash; g.DrawRectangle(p, c.X, c.Y, c.Width, c.Height); }
    }
    void DrawAllBase(Graphics g)
    {
        DrawItems(g, items, editing, img);
        if (sel != null) {
            float inv = 1f / cv.Scale;
            using (Pen p = new Pen(Theme.Accent, 1.5f * inv)) {
                p.DashStyle = DashStyle.Dash;
                g.DrawRectangle(p, sel.R.X, sel.R.Y, sel.R.Width, sel.R.Height);
            }
            float hs = 9f * inv;
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, sel.R.Right - hs / 2, sel.R.Bottom - hs / 2, hs, hs);
        }
    }
    static void DrawItems(Graphics g, List<object> list, TextAnn skip, Bitmap src)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        foreach (object o in list) {
            if (o is CropOp) continue;     // a crop changes the view, it is not drawn
            Stroke st = o as Stroke;
            if (st != null) {
                using (Pen p = new Pen(st.C, st.W)) {
                    p.StartCap = p.EndCap = st.Hi ? LineCap.Flat : LineCap.Round; p.LineJoin = LineJoin.Round;
                    if (st.Pts.Count == 1) { using (SolidBrush sb = new SolidBrush(st.C)) g.FillEllipse(sb, st.Pts[0].X - st.W / 2, st.Pts[0].Y - st.W / 2, st.W, st.W); }
                    else g.DrawLines(p, st.Pts.ToArray());
                }
                continue;
            }
            Shape shp = o as Shape;
            if (shp != null) { shp.Draw(g, src); continue; }
            TextAnn t = (TextAnn)o;
            if (t == skip || t.Text.Length == 0) continue;
            using (Font f = t.MakeFont(1f)) using (SolidBrush b = new SolidBrush(t.C)) using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                g.DrawString(t.Text, f, b, t.R, sf);
        }
    }
    Bitmap Render()
    {
        CommitEdit();
        Bitmap o = new Bitmap(img.Width, img.Height, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(o)) { g.DrawImage(img, 0, 0, img.Width, img.Height); DrawItems(g, items, null, img); }
        if (crop.IsEmpty) return o;
        Bitmap cropped = o.Clone(crop, PixelFormat.Format32bppArgb);
        o.Dispose();
        return cropped;
    }
    public void CopyToClipboard() { using (Bitmap b = Render()) Clipboard.SetImage(b); }
    bool SaveAs()
    {
        using (SaveFileDialog d = new SaveFileDialog()) {
            d.Filter = "PNG file (*.PNG)|*.png|GIF file (*.GIF)|*.gif|JPEG file (*.JPG)|*.jpg|Single file HTML (*.HTML)|*.html";
            d.FileName = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"); d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            if (d.ShowDialog(this) != DialogResult.OK) return false;
            using (Bitmap b = Render()) {
                switch (d.FilterIndex) {
                    case 1: b.Save(d.FileName, ImageFormat.Png); break;
                    case 2: b.Save(d.FileName, ImageFormat.Gif); break;
                    case 3:
                        using (Bitmap flat = new Bitmap(b.Width, b.Height, PixelFormat.Format24bppRgb))
                        using (Graphics g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImage(b, 0, 0); flat.Save(d.FileName, ImageFormat.Jpeg); }
                        break;
                    default:
                        using (MemoryStream ms = new MemoryStream()) {
                            b.Save(ms, ImageFormat.Png);
                            File.WriteAllText(d.FileName, "<HTML><BODY><IMG SRC=\"data:image/png;base64," + Convert.ToBase64String(ms.ToArray()) + "\"/></BODY></HTML>");
                        }
                        break;
                }
            }
            saved = true; return true;
        }
    }
}

class Toast : Form
{
    protected override bool ShowWithoutActivation { get { return true; } }
    public Toast(string msg)
    {
        FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true;
        BackColor = Theme.ToastBg; Size = new Size(Math.Min(620, Math.Max(300, TextRenderer.MeasureText(msg, Theme.Body).Width + 48)), 46);
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - Width - 20, wa.Bottom - Height - 20);
        Region = new Region(Theme.Round(new Rectangle(0, 0, Width, Height), 14));
        Label l = new Label { Text = msg, ForeColor = Color.White, Font = Theme.Body, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, AutoEllipsis = true };
        Controls.Add(l);
        Timer t = new Timer { Interval = 1800 };
        t.Tick += delegate { t.Stop(); Close(); };
        t.Start();
    }
}

class SettingsForm : Form
{
    Label folderLbl;
    public SettingsForm()
    {
        Text = "Settings"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
        AppIcon.Apply(this);
        AutoScroll = true;      // scrolls when the screen is shorter than the window
        StartPosition = FormStartPosition.CenterParent; ClientSize = new Size(580, 792); BackColor = Theme.Bg; Font = Theme.Body;
        Controls.Add(new Label { Text = "Settings", Font = Theme.Title, ForeColor = Theme.Text, Left = 24, Top = 14, Width = 300, Height = 36 });
        Panel card = new Panel { Left = 24, Top = 62, Width = 532, Height = 662, BackColor = Theme.Card };
        card.Region = new Region(Theme.Round(new Rectangle(0, 0, card.Width, card.Height), 16));
        Section(card, "After a snip", 14);
        Seg(card, 38, new string[] { "Open editor", "Editor minimized", "Copy only", "Auto-save" }, Settings.AfterMode, delegate(int i) { Settings.AfterMode = i; Settings.Save(); });
        Section(card, "Editor window position", 94);
        Seg(card, 118, new string[] { "Center of tool's screen", "Where I snipped", "Remember last" }, Settings.PosMode, delegate(int i) { Settings.PosMode = i; Settings.Save(); });
        Section(card, "Auto-save format and folder", 174);
        Seg(card, 198, new string[] { "PNG", "JPG" }, Settings.AutoFormat, delegate(int i) { Settings.AutoFormat = i; Settings.Save(); });
        folderLbl = new Label { Text = Settings.SaveFolder, Left = 20, Top = 250, Width = 370, Height = 38, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Muted, BackColor = Theme.Card };
        RoundButton browse = new RoundButton("Browse...") { Left = 400, Top = 250, Width = 112 };
        browse.Click += delegate {
            using (FolderBrowserDialog fb = new FolderBrowserDialog()) {
                fb.SelectedPath = Settings.SaveFolder;
                if (fb.ShowDialog(this) == DialogResult.OK) { Settings.SaveFolder = fb.SelectedPath; folderLbl.Text = fb.SelectedPath; Settings.Save(); }
            }
        };
        Switch keep = new Switch("Keep snipping until I press Esc", Settings.KeepSnipping) { Left = 20, Top = 310 };
        keep.Toggled += delegate { Settings.KeepSnipping = keep.Checked; Settings.Save(); };
        Switch toast = new Switch("Show a notification after copy / auto-save", Settings.ShowToast) { Left = 20, Top = 348 };
        toast.Toggled += delegate { Settings.ShowToast = toast.Checked; Settings.Save(); };
        Switch copy = new Switch("Copy every snip to the clipboard", Settings.AutoCopy) { Left = 20, Top = 386 };
        copy.Toggled += delegate { Settings.AutoCopy = copy.Checked; Settings.Save(); };
        Switch tray = new Switch("Keep running in the tray when I close the window", Settings.RunInTray) { Left = 20, Top = 424 };
        tray.Toggled += delegate { Settings.RunInTray = tray.Checked; Settings.Save(); };
        Switch startup = new Switch("Start SnipTool when I sign in to Windows", Startup.Enabled) { Left = 20, Top = 462 };
        startup.Toggled += delegate {
            try { Startup.Set(startup.Checked); }
            catch (Exception ex) { startup.Checked = !startup.Checked; startup.Invalidate(); MessageBox.Show("Could not change the startup setting: " + ex.Message, "Snipping Tool"); }
        };
        Section(card, "Appearance", 510);
        Seg(card, 534, new string[] { "Follow system", "Light", "Dark" }, Settings.ThemeMode, delegate(int i) { Settings.ThemeMode = i; Settings.Save(); Theme.Refresh(); });
        Section(card, "Hotkey", 586);
        DropDown hk = new DropDown { Items = Settings.HotkeyNames, Prefix = "Start a snip with: ", Left = 20, Top = 610, Width = 310, Height = 38 };
        hk.SelectedIndex = Settings.HotkeyIndex;
        hk.Changed += delegate {
            int want = hk.SelectedIndex;
            if (Program.ApplyHotkey(want)) return;
            hk.SelectedIndex = Settings.HotkeyIndex;      // put the dropdown back on what is actually in use
            MessageBox.Show(this, Settings.HotkeyNames[want] + " is already used by another program, so SnipTool keeps using " + Settings.HotkeyName + ".", "Snipping Tool");
        };
        card.Controls.AddRange(new Control[] { folderLbl, browse, keep, toast, copy, tray, startup, hk });
        RoundButton done = new RoundButton("Done") { Primary = true, Left = 436, Top = 740, Width = 120, Height = 40 };
        done.Click += delegate { Close(); };
        Controls.Add(card); Controls.Add(done);
        int maxHeight = Screen.FromPoint(Cursor.Position).WorkingArea.Height - 90;
        AutoScrollMinSize = new Size(0, 792);
        if (ClientSize.Height > maxHeight) ClientSize = new Size(580, Math.Max(400, maxHeight));
    }
    static void Section(Control p, string text, int top)
    {
        p.Controls.Add(new Label { Text = text, Font = Theme.Small, ForeColor = Theme.Muted, Left = 20, Top = top, Width = 480, Height = 20, BackColor = Theme.Card });
    }
    static void Seg(Control p, int top, string[] opts, int sel, Action<int> on)
    {
        int gap = 8, w = (p.Width - 40 - gap * (opts.Length - 1)) / opts.Length;
        RoundButton[] arr = new RoundButton[opts.Length];
        for (int i = 0; i < opts.Length; i++) {
            int idx = i;
            RoundButton rb = new RoundButton(opts[i]) { Left = 20 + i * (w + gap), Top = top, Width = w, Selected = i == sel };
            rb.Click += delegate {
                for (int k = 0; k < arr.Length; k++) { arr[k].Selected = k == idx; arr[k].Invalidate(); }
                on(idx);
            };
            arr[i] = rb; p.Controls.Add(rb);
        }
    }
}

class MainForm : Form
{
    const int HotkeyId = 1;
    RoundButton[] modeBtns = new RoundButton[4]; DropDown delayDd; static readonly int[] DelayVals = { 0, 1, 2, 3, 5, 10 };
    public MainForm()
    {
        Text = "Snipping Tool"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(560, 330);
        BackColor = Theme.Bg; Font = Theme.Body;
        AppIcon.Apply(this);
        Label title = new Label { Text = "Snipping Tool", Font = Theme.Title, ForeColor = Theme.Text, Left = 24, Top = 18, Width = 400, Height = 36, BackColor = Theme.Bg };
        Label sub = new Label { Text = "Capture anything on your screen. Hotkey: " + Settings.HotkeyName, Font = Theme.Small, ForeColor = Theme.Muted, Left = 26, Top = 54, Width = 500, Height = 20, BackColor = Theme.Bg };
        Panel card = new Panel { Left = 24, Top = 90, Width = 512, Height = 216, BackColor = Theme.Card };
        card.Region = new Region(Theme.Round(new Rectangle(0, 0, card.Width, card.Height), 16));
        string[] names = { "Free-form", "Rectangle", "Window", "Full-screen" };
        int x = 20;
        for (int i = 0; i < 4; i++) {
            int idx = i; RoundButton rb = new RoundButton(names[i]) { Left = x, Top = 20, Width = 114 };
            rb.Selected = (int)Settings.Mode == i; rb.Click += delegate { SetMode(idx); };
            modeBtns[i] = rb; card.Controls.Add(rb); x += 122;
        }
        RoundButton nw = new RoundButton("New Snip") { Primary = true, Left = 20, Top = 76, Width = 300, Height = 46 };
        nw.Click += delegate { Program.StartCapture(this); };
        delayDd = new DropDown { Items = new string[] { "None", "1 second", "2 seconds", "3 seconds", "5 seconds", "10 seconds" }, Prefix = "Delay: ", Left = 328, Top = 76, Width = 164, Height = 46 };
        delayDd.SelectedIndex = 0;
        Switch ac = new Switch("Auto-copy to clipboard", Settings.AutoCopy) { Left = 20, Top = 140 };
        ac.Toggled += delegate { Settings.AutoCopy = ac.Checked; Settings.Save(); };
        Switch ps = new Switch("Prompt to save snips", Settings.PromptToSave) { Left = 20, Top = 172 };
        ps.Toggled += delegate { Settings.PromptToSave = ps.Checked; Settings.Save(); };
        RoundButton setBtn = new RoundButton("Settings") { Left = 328, Top = 148, Width = 164, Height = 46 };
        setBtn.Click += delegate { using (SettingsForm sf = new SettingsForm()) sf.ShowDialog(this); ac.Checked = Settings.AutoCopy; ac.Invalidate(); };
        card.Controls.AddRange(new Control[] { nw, delayDd, ac, ps, setBtn });
        hotkeyLabel = sub;
        Controls.AddRange(new Control[] { title, sub, card });
        InitTray();
    }

    NotifyIcon tray; ContextMenuStrip trayMenu; ToolStripMenuItem startupItem, snipItem; Label hotkeyLabel;
    bool reallyExit, hintShown, startHidden;
    public NotifyIcon TrayIcon { get { return tray; } }

    /// <summary>Start without showing the window (used when Windows signs in). The hotkey and tray icon still work.</summary>
    public bool StartHidden { set { startHidden = value; } }
    protected override void SetVisibleCore(bool value)
    {
        if (startHidden) {
            startHidden = false;
            if (!IsHandleCreated) CreateHandle();   // the hotkey is registered when the handle is created
            value = false;
        }
        base.SetVisibleCore(value);
    }

    void InitTray()
    {
        trayMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
        ToolStripMenuItem snip = new ToolStripMenuItem("New snip") { ShortcutKeyDisplayString = Settings.HotkeyName };
        snipItem = snip;
        snip.Font = new Font(Theme.Body, FontStyle.Bold);
        snip.Click += delegate { Program.StartCapture(this); };
        ToolStripMenuItem open = new ToolStripMenuItem("Open SnipTool");
        open.Click += delegate { ShowMain(); };
        startupItem = new ToolStripMenuItem("Start with Windows");
        startupItem.Click += delegate {
            try { Startup.Set(!Startup.Enabled); }
            catch (Exception ex) { MessageBox.Show("Could not change the startup setting: " + ex.Message, "Snipping Tool"); }
        };
        ToolStripMenuItem exit = new ToolStripMenuItem("Exit");
        exit.Click += delegate { ExitApp(); };
        trayMenu.Items.AddRange(new ToolStripItem[] { snip, open, new ToolStripSeparator(), startupItem, new ToolStripSeparator(), exit });
        trayMenu.Opening += delegate {
            startupItem.Checked = Startup.Enabled;
            trayMenu.BackColor = Theme.Card; trayMenu.ForeColor = Theme.Text;
            trayMenu.Renderer = new ToolStripProfessionalRenderer(new MenuColors()) { RoundedEdges = false };
            foreach (ToolStripItem i in trayMenu.Items) { i.ForeColor = Theme.Text; i.BackColor = Theme.Card; }
        };
        tray = new NotifyIcon { Icon = AppIcon.Tray() ?? SystemIcons.Application, Text = "SnipTool (" + Settings.HotkeyName + ")", ContextMenuStrip = trayMenu, Visible = true };
        tray.DoubleClick += delegate { ShowMain(); };
    }

    /// <summary>Brings the window back from the tray (or from behind other windows).</summary>
    public void ShowMain()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Native.SetForegroundWindow(Handle);
        Activate();
    }

    /// <summary>Really quits (the close button only hides the window while "keep running in the tray" is on).</summary>
    public void ExitApp() { reallyExit = true; Close(); }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing && Settings.RunInTray && !reallyExit && tray != null) {
            e.Cancel = true; Hide();
            if (!hintShown && Settings.ShowToast) { hintShown = true; new Toast("SnipTool is in the tray (" + Settings.HotkeyName + ")").Show(); }
            return;
        }
        base.OnFormClosing(e);
    }
    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }   // otherwise the icon lingers until you hover it
        base.OnFormClosed(e);
    }
    void SetMode(int i)
    {
        Settings.Mode = (CaptureMode)i; Settings.Save();
        for (int k = 0; k < 4; k++) { modeBtns[k].Selected = k == i; modeBtns[k].Invalidate(); }
    }
    public int DelaySeconds { get { return DelayVals[Math.Max(0, delayDd.SelectedIndex)]; } }
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!RegisterHotkey())      // another program already uses it: say so, since the app would otherwise look broken
            BeginInvoke(new Action(delegate { new Toast("The hotkey " + Settings.HotkeyName + " is taken by another program. Choose another in Settings.").Show(); }));
    }

    /// <summary>(Re)registers the chosen hotkey. Returns false if another program owns it.</summary>
    public bool RegisterHotkey()
    {
        if (!IsHandleCreated) return false;
        Native.UnregisterHotKey(Handle, HotkeyId);
        int i = Math.Max(0, Math.Min(Settings.HotkeyNames.Length - 1, Settings.HotkeyIndex));
        bool ok = Native.RegisterHotKey(Handle, HotkeyId, Settings.HotkeyMods[i] | 0x4000 /*MOD_NOREPEAT: holding the key starts one snip*/, Settings.HotkeyKeys[i]);
        string name = Settings.HotkeyNames[i];
        if (hotkeyLabel != null) hotkeyLabel.Text = "Capture anything on your screen. Hotkey: " + name;
        if (tray != null) tray.Text = "SnipTool (" + name + ")";
        if (snipItem != null) snipItem.ShortcutKeyDisplayString = name;
        return ok;
    }
    protected override void OnHandleDestroyed(EventArgs e) { Native.UnregisterHotKey(Handle, HotkeyId); base.OnHandleDestroyed(e); }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 && m.WParam.ToInt32() == HotkeyId) Program.StartCapture(this);
        else if (m.Msg == (int)Program.ShowMsg) ShowMain();   // a second launch asked us to come forward
        else base.WndProc(ref m);
    }
}

static class Program
{
    static MainForm main;
    /// <summary>Switches to hotkey preset `index`. If another program owns it, the previous one stays and this returns false.</summary>
    public static bool ApplyHotkey(int index)
    {
        int previous = Settings.HotkeyIndex;
        Settings.HotkeyIndex = index;
        if (main != null && main.RegisterHotkey()) { Settings.Save(); return true; }
        Settings.HotkeyIndex = previous;
        if (main != null) main.RegisterHotkey();
        return false;
    }

    /// <summary>Registered window message: "show your main window". Sent by a second launch to the first.</summary>
    public static uint ShowMsg;

    [STAThread]
    static void Main(string[] args)
    {
        ShowMsg = Native.RegisterWindowMessage("SnipTool.ShowMainWindow");
        bool background = false;
        foreach (string a in args) if (a.Equals("--background", StringComparison.OrdinalIgnoreCase)) background = true;

        // Only one copy may run: it owns the hotkey and the tray icon. A second launch just brings the first forward.
        bool first;
        using (System.Threading.Mutex single = new System.Threading.Mutex(true, @"Local\SnipTool.SingleInstance", out first)) {
            if (!first) {
                if (!background) Native.PostMessage((IntPtr)0xFFFF /*HWND_BROADCAST*/, ShowMsg, IntPtr.Zero, IntPtr.Zero);
                return;
            }
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Settings.Load();
            foreach (string a in args) {      // --theme=dark|light|system overrides the saved choice for this run only
                if (!a.StartsWith("--theme=", StringComparison.OrdinalIgnoreCase)) continue;
                string v = a.Substring(8).ToLowerInvariant();
                Settings.ThemeOverride = v == "dark" ? 2 : v == "light" ? 1 : 0;
            }
            Theme.Init();
            SystemEvents.UserPreferenceChanged += delegate {
                // Windows changed a setting (possibly light/dark): re-check on the UI thread
                if (main != null && main.IsHandleCreated) main.BeginInvoke(new Action(Theme.Refresh));
            };
            main = new MainForm();
            main.StartHidden = background;     // --background: tray icon and hotkey only, no window
            Application.Run(main);
        }
    }

    public static void StartCapture(Form caller)
    {
        Rectangle toolArea = Screen.FromRectangle(caller.WindowState == FormWindowState.Minimized ? caller.RestoreBounds : caller.Bounds).WorkingArea;
        List<KeyValuePair<Bitmap, Rectangle>> got = new List<KeyValuePair<Bitmap, Rectangle>>();
        foreach (Form f in Application.OpenForms) f.Opacity = 0;
        try {
            while (true) {
                System.Threading.Thread.Sleep(250 + main.DelaySeconds * 1000);
                Application.DoEvents();
                Rectangle v = SystemInformation.VirtualScreen;
                Bitmap screen = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppArgb);
                using (Graphics g = Graphics.FromImage(screen)) g.CopyFromScreen(v.Location, Point.Empty, v.Size);

                Bitmap result = null; Rectangle where = v;
                if (Settings.Mode == CaptureMode.FullScreen) result = screen;
                else using (CaptureOverlay ov = new CaptureOverlay(screen, v, Settings.Mode)) { ov.ShowDialog(); result = ov.Result; where = ov.ResultRect; }
                if (result == null) break;
                got.Add(new KeyValuePair<Bitmap, Rectangle>(result, where));
                if (!Settings.KeepSnipping || Settings.Mode == CaptureMode.FullScreen) break;
            }
        } finally {
            foreach (Form f in Application.OpenForms) f.Opacity = 1;
        }
        foreach (KeyValuePair<Bitmap, Rectangle> kv in got) Deliver(kv.Key, kv.Value, toolArea);
    }

    static void Notify(string msg) { if (Settings.ShowToast) new Toast(msg).Show(); }

    static void Deliver(Bitmap bmp, Rectangle where, Rectangle toolArea)
    {
        if (Settings.AutoCopy || Settings.AfterMode == 2) { try { Clipboard.SetImage(bmp); } catch { } }
        switch (Settings.AfterMode) {
            case 2: Notify("Snip copied to clipboard"); bmp.Dispose(); break;
            case 3: AutoSave(bmp); bmp.Dispose(); break;
            default: OpenEditor(bmp, where, toolArea, Settings.AfterMode == 1); break;
        }
    }

    static void AutoSave(Bitmap bmp)
    {
        try {
            Directory.CreateDirectory(Settings.SaveFolder);
            string ext = Settings.AutoFormat == 1 ? ".jpg" : ".png", stem = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), file = Path.Combine(Settings.SaveFolder, stem + ext);
            for (int n = 2; File.Exists(file); n++) file = Path.Combine(Settings.SaveFolder, stem + "_" + n + ext);
            if (Settings.AutoFormat == 1)
                using (Bitmap flat = new Bitmap(bmp.Width, bmp.Height, PixelFormat.Format24bppRgb))
                using (Graphics g = Graphics.FromImage(flat)) { g.Clear(Color.White); g.DrawImage(bmp, 0, 0); flat.Save(file, ImageFormat.Jpeg); }
            else bmp.Save(file, ImageFormat.Png);
            Notify("Saved " + Path.GetFileName(file));
        } catch (Exception ex) { MessageBox.Show("Could not save snip: " + ex.Message, "Snipping Tool"); }
    }

    static void OpenEditor(Bitmap bmp, Rectangle where, Rectangle toolArea, bool minimized)
    {
        EditorForm ed = new EditorForm(bmp);
        ed.StartPosition = FormStartPosition.Manual;
        Rectangle wa = toolArea;
        Point loc = new Point(wa.X + (wa.Width - ed.Width) / 2, wa.Y + (wa.Height - ed.Height) / 2);
        if (Settings.PosMode == 1) { loc = new Point(where.X - 20, where.Y - 110); wa = Screen.FromRectangle(where).WorkingArea; }
        else if (Settings.PosMode == 2 && Settings.HasPos) { loc = new Point(Settings.EditorX, Settings.EditorY); wa = Screen.FromPoint(loc).WorkingArea; }
        loc.X = Math.Max(wa.Left, Math.Min(loc.X, wa.Right - ed.Width));
        loc.Y = Math.Max(wa.Top, Math.Min(loc.Y, wa.Bottom - ed.Height));
        ed.Location = loc;
        ed.FormClosed += delegate {
            if (Settings.PosMode == 2 && ed.WindowState == FormWindowState.Normal) {
                Settings.EditorX = ed.Location.X; Settings.EditorY = ed.Location.Y; Settings.HasPos = true; Settings.Save();
            }
        };
        ed.Show();
        if (minimized) ed.WindowState = FormWindowState.Minimized; else ed.Activate();
    }
}

