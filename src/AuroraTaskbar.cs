﻿using System.Collections.Generic;
using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading;
using System.Text;

class Slide : ApplicationContext
{
    [StructLayout(LayoutKind.Sequential)]
    struct R
    {
        public int l, t, r, b;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct AB
    {
        public int size;
        public IntPtr hwnd;
        public uint msg, edge;
        public R rect;
        public IntPtr param;
    }

    [DllImport("shell32.dll")]
    static extern UIntPtr SHAppBarMessage(uint msg, ref AB bar);
    [DllImport("user32.dll")]
    static extern bool SetProcessDpiAwarenessContext(IntPtr c);
    [DllImport("user32.dll")]
    static extern IntPtr FindWindow(string c, string n);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out R r);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr h, IntPtr z, int x, int y, int w, int height, uint f);
    [DllImport("user32.dll")]
    static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr h);
    [DllImport("dwmapi.dll")]
    static extern int DwmFlush();
    static bool Auto()
    {
        var a = new AB
        {
            size = Marshal.SizeOf(typeof(AB))
        };
        return (SHAppBarMessage(4, ref a).ToUInt64() & 1) != 0;
    }

    static string NameOf(IntPtr h)
    {
        var b = new StringBuilder(128);
        GetClassName(h, b, 128);
        return b.ToString();
    }

    IntPtr bar;
    R orig;
    Rectangle bounds;
    int height;
    bool changed;
    NotifyIcon tray;
    Stopwatch watch = Stopwatch.StartNew();
    double last, begin, from, to, value, delay = .16, duration = .165, retract = .13;
    double checkAt = 1;
    int threshold = 15, lastY;
    System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    [DllImport("user32.dll")]
    static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, ref R r, uint flags);
    delegate bool EnumProc(IntPtr h, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumProc f, IntPtr data);
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr h, int attr, out R r, int size);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetProp(IntPtr h, string name, IntPtr data);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetProp(IntPtr h, string name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr RemoveProp(IntPtr h, string name);
    const string NormalWindow = "NonRudeHWND";
    Dictionary<IntPtr, int> marked = new Dictionary<IntPtr, int>();
    void MarkLauncher(IntPtr h)
    {
        if (NameOf(h) != "UnrealWindow" || GetProp(h, NormalWindow) != IntPtr.Zero)
            return;
        int id;
        GetWindowThreadProcessId(h, out id);
        try
        {
            using (var p = Process.GetProcessById(id))
            {
                if (!String.Equals(p.ProcessName, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }
        catch (ArgumentException)
        {
            return;
        }
        catch (InvalidOperationException)
        {
            return;
        }

        if (SetProp(h, NormalWindow, new IntPtr(1)))
            marked[h] = id;
    }

    void Unmark()
    {
        foreach (var pair in marked)
        {
            int id;
            GetWindowThreadProcessId(pair.Key, out id);
            if (id == pair.Value && GetProp(pair.Key, NormalWindow) == new IntPtr(1))
                RemoveProp(pair.Key, NormalWindow);
        }

        marked.Clear();
    }

    void ResizeMaximizedWindows()
    {
        EnumWindows(delegate (IntPtr h, IntPtr unused)
        {
            if (!IsWindowVisible(h) || !IsZoomed(h) || Screen.FromHandle(h).Bounds != bounds)
                return true;
            R r;
            if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 || r.t > saved.t + 5)
                return true;
            if (extended)
                MarkLauncher(h);
            int goal = extended ? bounds.Bottom : saved.b;
            int old = extended ? saved.b : bounds.Bottom;
            R outer;
            if (GetWindowRect(h, out outer) && (Math.Abs(r.b - old) <= Math.Min(16, height / 4) || Math.Abs(r.b - old - Math.Max(0, saved.t - outer.t)) <= 2))
                SetWindowPos(h, IntPtr.Zero, 0, 0, outer.r - outer.l, outer.b - outer.t + goal - r.b, 0x4216);

            return true;
        }, IntPtr.Zero);
    }

    R saved;
    bool extended;
    int Bottom()
    {
        R area = new R();
        return SystemParametersInfo(48, 0, ref area, 0) ? area.b : -1;
    }

    bool Expand()
    {
        if (!SystemParametersInfo(48, 0, ref saved, 0) || saved.b != orig.t)
            return false;
        R area = saved;
        area.b = bounds.Bottom;
        extended = SystemParametersInfo(47, 0, ref area, 0);
        return extended && Bottom() == area.b;
    }

    void Undo()
    {
        Unmark();
        if (!extended)
            return;
        if (Screen.PrimaryScreen.Bounds == bounds && !Auto() && Bottom() == bounds.Bottom)
        {
            R cur = new R();
            if (SystemParametersInfo(48, 0, ref cur, 0))
            {
                cur.b = saved.b;
                SystemParametersInfo(47, 0, ref cur, 2);
            }
        }

        extended = false;
        if (Bottom() == saved.b)
            ResizeMaximizedWindows();
    }

    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr h, int field);
    bool checkLayer;
    internal static bool NeedsRaise(bool firstStep, int exStyle)
    {
        return firstStep && (exStyle & 8) == 0;
    }

    bool Move(int y)
    {
        bool raise = checkLayer && NeedsRaise(true, GetWindowLong(bar, -20));
        if (!SetWindowPos(bar, raise ? new IntPtr(-1) : IntPtr.Zero, orig.l, y, 0, 0, raise ? 0x411u : 0x415u))
            return false;
        checkLayer = false;
        lastY = y;
        changed = y != orig.t;
        return true;
    }

    void Restore()
    {
        checkLayer = false;
        if (changed && FindWindow("Shell_TrayWnd", null) == bar && !Auto() && Screen.PrimaryScreen.Bounds == bounds)
            Move(orig.t);
        Undo();
    }

    void Finish()
    {
        timer.Stop();
        ExitThread();
    }

    bool Full(IntPtr f)
    {
        R r;
        if (!GetWindowRect(f, out r) || r.l > bounds.Left || r.t > bounds.Top || r.r < bounds.Right || r.b < bounds.Bottom)
            return false;
        string n = NameOf(f);
        return n != "WorkerW" && n != "Progman";
    }

    bool downBefore, dragBar;
    internal bool WantBar(bool near, bool showing, bool onBar, bool focused, bool popup, bool down)
    {
        if (!down)
            dragBar = false;
        else if (!downBefore)
            dragBar = showing && onBar;
        downBefore = down;
        return near || focused || (showing && (popup || dragBar));
    }

    void Frame()
    {
        double t = watch.Elapsed.TotalSeconds;
        R r;
        Point p;
        if (!GetWindowRect(bar, out r) || r.l != orig.l || r.r != orig.r || r.b - r.t != height || Screen.PrimaryScreen.Bounds != bounds || Auto())
        {
            Finish();
            return;
        }

        if (t >= checkAt && value == to)
        {
            checkAt = t + 1;
            int bottom = Bottom();
            if (bottom != bounds.Bottom)
            {
                if (bottom != saved.b)
                {
                    Finish();
                    return;
                }

                if (!Expand())
                {
                    extended = true;
                    checkAt = t + 3;
                    return;
                }
            }

            ResizeMaximizedWindows();
        }

        if (!GetCursorPos(out p))
            return;
        var f = GetForegroundWindow();
        string cls = NameOf(f);
        bool near = bounds.Contains(p) && p.Y >= bounds.Bottom - (to == 1 ? threshold : height + 2);
        bool popup = cls == "Windows.UI.Core.CoreWindow" || cls == "TopLevelWindowForOverflowXamlIsland" || cls == "NotifyIconOverflowWindow" || cls == "#32768";
        bool down = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
        bool keep = WantBar(near, to == 0, down && bounds.Contains(p) && p.Y >= r.t, f == bar, popup, down);
        if (!IsZoomed(f) && Full(f))
            keep = false;
        if (keep)
            last = t;
        double goal = t - last >= delay ? 1 : 0;
        if (value == 0 && r.t != orig.t && to == 0)
        {
            Move(orig.t);
        }

        if (goal != to)
        {
            checkLayer = goal == 0;
            from = value;
            to = goal;
            begin = t;
        }

        if (goal != value)
        {
            double u = Math.Min(1, (t - begin) / (goal == 1 ? retract : duration));
            value = u == 1 ? goal : from + (goal - from) * u * u * (3 - 2 * u);
            int y = orig.t + (int)Math.Round(height * value);
            if (y != lastY && !Move(y))
            {
                Finish();
                return;
            }

        }

        if (value == 1 && goal == 1 && r.t != lastY && t - begin > .35)
        {
            if (r.t >= orig.t && r.t <= bounds.Bottom)
            {
                value = to = 0;
                lastY = r.t;
                last = t;
            }
            else
                Finish();
        }

        if (value == goal)
            timer.Interval = 16;
    }

    public static void SetAuto(bool on)
    {
        var a = new AB
        {
            size = Marshal.SizeOf(typeof(AB))
        };
        long state = (long)SHAppBarMessage(4, ref a).ToUInt64();
        a.param = new IntPtr(on ? state | 1L : state & ~1L);
        SHAppBarMessage(10, ref a);
    }
    void Tick(object sender, EventArgs args)
    {
        do
        {
            Frame();
            if (value == to || !timer.Enabled)
                return;
            DwmFlush();
        }
        while (timer.Enabled);
    }

    void Choices(ContextMenuStrip menu, string title, int[] values, int selected, string suffix, Action<int> apply)
    {
        var root = new ToolStripMenuItem(title);
        menu.Items.Add(root);
        foreach (int n in values)
        {
            int v = n;
            var item = new ToolStripMenuItem(v + suffix)
            {
                Checked = v == selected
            };
            root.DropDownItems.Add(item);
            item.Click += delegate
            {
                apply(v);
                foreach (ToolStripMenuItem x in root.DropDownItems)
                    x.Checked = x == item;
            };
        }
    }

    const string LoginKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string LoginName = "Aurora Taskbar";
    static string LoginCommand
    {
        get
        {
            return "\"" + typeof(Slide).Assembly.Location + "\" /startup";
        }
    }

    static bool AtLogin()
    {
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(LoginKey))
            return k != null && String.Equals(k.GetValue(LoginName) as string, LoginCommand, StringComparison.OrdinalIgnoreCase);
    }

    static void LoginMenu(ContextMenuStrip menu)
    {
        var item = new ToolStripMenuItem("开机自启动");
        Action refresh = delegate
        {
            try
            {
                item.Checked = AtLogin();
                item.Enabled = true;
            }
            catch (Exception e)
            {
                item.Enabled = false;
                item.ToolTipText = e.Message;
            }
        };
        item.Click += delegate
        {
            try
            {
                bool enable = !AtLogin();
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(LoginKey))
                {
                    if (enable)
                        k.SetValue(LoginName, LoginCommand, Microsoft.Win32.RegistryValueKind.String);
                    else
                        k.DeleteValue(LoginName, false);
                }

                if (AtLogin() != enable)
                    throw new InvalidOperationException("未能保存开机自启动设置。");
            }
            catch (Exception e)
            {
                MessageBox.Show(e.Message, "Aurora Taskbar", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            refresh();
        };
        menu.Items.Add(item);
        menu.Opening += delegate
        {
            refresh();
        };
        refresh();
    }

    void Menu()
    {
        tray = new NotifyIcon
        {
            Icon = SystemIcons.Information,
            Text = "Aurora Taskbar 2.4.0"
        };
        var menu = new ContextMenuStrip();
        Choices(menu, "移出后等待", new[] { 30, 60, 120, 140, 160, 200, 350, 520 }, 160, " ms", v => delay = v * .001);
        Choices(menu, "收回时长", new[] { 70, 90, 110, 130, 165, 250 }, 130, " ms", v => retract = v * .001);
        Choices(menu, "滑出时长", new[] { 100, 165, 250, 350 }, 165, " ms", v => duration = v * .001);
        Choices(menu, "触发距离", new[] { 5, 15, 30, 50 }, 15, " px", v => threshold = v);
        menu.Items.Add(new ToolStripSeparator());
        LoginMenu(menu);
        menu.Items.Add("退出并还原 Windows", null, delegate
        {
            Finish();
        });
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
    }

    void Run()
    {
        bool original = Auto();
        try
        {
            if (original)
            {
                SetAuto(false);
                Thread.Sleep(220);
            }
            bar = FindWindow("Shell_TrayWnd", null);
            bounds = Screen.PrimaryScreen.Bounds;
            for (int i = 0; i < 15; i++)
            {
                if (GetWindowRect(bar, out orig) && orig.b == bounds.Bottom && Bottom() == orig.t)
                    break;
                Thread.Sleep(35);
            }

            height = orig.b - orig.t;
            if (Auto() || orig.b != bounds.Bottom || height < 12 || height > bounds.Height / 4 ||
                !IsWindowVisible(bar) || !Expand())
            {
                MessageBox.Show("请确认主屏任务栏位于屏幕底部，再重新启动。", "Aurora Taskbar");
                return;
            }
            lastY = orig.t;
            ResizeMaximizedWindows();
            Menu();
            watch.Restart();
            timer.Interval = 16;
            timer.Tick += Tick;
            timer.Start();
            Application.Run(this);
        }
        finally
        {
            timer.Stop();
            Restore();
            if (original && !Auto())
                SetAuto(true);
            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }
        }
    }

    [STAThread]
    static void Main(string[] args)
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        bool slide;
        using (var b = new Mutex(true, @"Local\AuroraSlideB", out slide))
        {
            if (!slide)
            {
                if (args.Length == 0)
                    MessageBox.Show("任务栏工具已运行，请从托盘调整设置或退出旧版。", "Aurora");
                return;
            }

            if (args.Length > 0 && args[0] == "/startup")
            {
                for (int i = 0; i < 120; i++)
                {
                    IntPtr shell = FindWindow("Shell_TrayWnd", null);
                    R r;
                    if (shell != IntPtr.Zero && IsWindowVisible(shell) && GetWindowRect(shell, out r) && r.b > r.t && r.r > r.l)
                        break;
                    Thread.Sleep(250);
                }

                Thread.Sleep(1000);
            }

            new Slide().Run();
        }
    }
}
