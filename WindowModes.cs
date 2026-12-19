using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal enum WindowMode { Windowed, Maximized, Borderless }

// Operate only on the main Direct3D window of the game next to this panel.
// No desktop mode switch, global keyboard hook or always-on-top window.
internal static class WindowModes
{
    const int Style = -16, ExStyle = -20;
    const int Popup = unchecked((int)0x80000000), Frame = 0x00cf0000, FixedFrame = 0x00ca0000;
    const uint FrameChanged = 0x20, NoZOrder = 4, NoActivate = 16;
    [StructLayout(LayoutKind.Sequential)]
    struct Rect
    {
        public int Left, Top, Right, Bottom;
        public Size Size { get { return new Size(Right - Left, Bottom - Top); } }
    }

    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr w, out Rect r);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr w);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr w);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int command);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr w, int index);
    [DllImport("user32.dll", SetLastError=true)] static extern int SetWindowLong(IntPtr w, int index, int value);
    [DllImport("user32.dll", SetLastError=true)] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", SetLastError=true)] static extern bool AdjustWindowRectEx(ref Rect r, int style, bool menu, int exStyle);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder name, int length);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);

    internal static bool IsGame(Process process)
    {
        return String.Equals(process.MainModule.FileName,DisplaySettings.Game,StringComparison.OrdinalIgnoreCase);
    }

    internal static bool IsRunning()
    {
        foreach (var process in Process.GetProcessesByName("FahrenheitSub"))
        using (process)
        {
            try { if (IsGame(process)) return true; }
            catch (InvalidOperationException) { }
            catch (Win32Exception) { }
        }
        return false;
    }

    internal static bool TryApply(WindowMode mode, Size size)
    {
        foreach (var process in Process.GetProcessesByName("FahrenheitSub"))
        using (process)
        {
            IntPtr window;
            try
            {
                window = process.MainWindowHandle;
                if (window == IntPtr.Zero || !IsGame(process) || !process.Responding) continue;
                var name = new StringBuilder(128);
                GetClassName(window,name,name.Capacity);
                if (name.ToString() != "DX9_QDT_DISPLAY_WINDOW") continue;
                // The initial 640x480 splash is replaced several seconds after launch.
                if ((DateTime.Now - process.StartTime).TotalSeconds < 7 || IsIconic(window) ||
                    process.MainWindowTitle == "DX9 QDT Display window") continue;
                int pid;
                GetWindowThreadProcessId(window,out pid);
                if (pid != process.Id) continue;
            }
            catch (InvalidOperationException) { continue; }
            catch (Win32Exception) { continue; }
            Apply(window,mode,size);
            return true;
        }
        return false;
    }

    static void Apply(IntPtr window, WindowMode mode, Size size)
    {
        if (IsIconic(window) || IsZoomed(window)) ShowWindow(window,9);
        Screen screen = Screen.FromHandle(window);
        bool borderless = mode == WindowMode.Borderless;
        int style = (GetWindowLong(window,Style) & ~(Frame | Popup))
            | (borderless ? Popup : mode == WindowMode.Windowed ? FixedFrame : Frame);
        if (SetWindowLong(window,Style,style) == 0 && Marshal.GetLastWin32Error() != 0)
            throw new Win32Exception(Marshal.GetLastWin32Error());
        Rectangle bounds = screen.Bounds;
        if (!borderless)
        {
            Rect outer = new Rect { Right=size.Width, Bottom=size.Height };
            if (!AdjustWindowRectEx(ref outer,style,false,GetWindowLong(window,ExStyle)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            Rectangle work = screen.WorkingArea;
            int width = Math.Min(work.Width,outer.Size.Width);
            int height = Math.Min(work.Height,outer.Size.Height);
            bounds = new Rectangle(work.X + (work.Width-width)/2,work.Y + (work.Height-height)/2,width,height);
        }
        if (!SetWindowPos(window,IntPtr.Zero,bounds.X,bounds.Y,bounds.Width,bounds.Height,FrameChanged|NoZOrder|NoActivate))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        if (mode == WindowMode.Maximized) ShowWindow(window,3);
        Rect client;
        if (!GetClientRect(window,out client) || (mode == WindowMode.Maximized && !IsZoomed(window)) ||
            client.Size != size)
            throw new InvalidOperationException("The game opened at a different size. Exit the game, check the primary display and try Save and play again.");
    }
}
