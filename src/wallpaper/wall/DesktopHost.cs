using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Moonlake
{
    // Only ever parent a hidden, disposable window belonging to this process.
    // The calling UI thread must be DPI-aware. On success it can show the child
    // without activating it. Closing that window reveals the existing desktop.
    public static class DesktopHost
    {
        const int Style = -16, ExStyle = -20;
        const uint WS_POPUP = 0x80000000, WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000;
        const uint WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000;
        const uint WS_EX_LAYERED = 0x80000, WS_EX_NOREDIRECTIONBITMAP = 0x200000;
        const uint WS_EX_APPWINDOW = 0x40000, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
        const uint WS_EX_TOPMOST = 8, WS_EX_TRANSPARENT = 0x20;
        const uint NoActivate = 0x10, NoOwnerZ = 0x200, FrameChanged = 0x20;
        const string IconsClass = "SHELLDLL_DefView";
        static readonly IntPtr None = IntPtr.Zero;

        [StructLayout(LayoutKind.Sequential)]
        struct Point { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        struct Layer
        {
            public IntPtr Parent;        // Raised: Progman. Classic: rear WorkerW.
            public IntPtr After;         // Raised: immediate sibling with icons.
            public IntPtr Background;    // Raised: underlying desktop image window.
            public int X, Y, W, H;
        }

        static uint OwnerPid(IntPtr window)
        {
            uint pid;
            return GetWindowThreadProcessId(window, out pid) == 0 ? 0 : pid;
        }

        static bool CoversScreen(IntPtr parent, out Layer layer)
        {
            layer = new Layer();
            if (parent == None || !IsWindowVisible(parent)) return false;
            // (0,0) always denotes the primary display origin. An external
            // monitor on the left/top shifts the child origin within Explorer.
            Point origin = new Point();
            Rect rc;
            if (!ScreenToClient(parent, ref origin) || !GetClientRect(parent, out rc)) return false;
            int w = GetSystemMetrics(0), h = GetSystemMetrics(1);
            // A logical-pixel boundary can round either way on a scaled monitor.
            if (w < 1 || h < 1 || origin.X < rc.Left - 1 || origin.Y < rc.Top - 1 ||
                origin.X + w > rc.Right + 1 || origin.Y + h > rc.Bottom + 1) return false;
            layer.Parent = parent;
            layer.X = origin.X; layer.Y = origin.Y; layer.W = w; layer.H = h;
            return true;
        }

        static bool FindLayer(IntPtr shell, out Layer layer)
        {
            layer = new Layer();
            if (shell == None || shell != GetShellWindow()) return false;
            uint pid = OwnerPid(shell);
            if (pid == 0) return false;
            IntPtr icons = FindWindowEx(shell, None, IconsClass, null);
            if (icons != None && OwnerPid(icons) == pid &&
                (GetWindowLongW(shell, ExStyle) & WS_EX_NOREDIRECTIONBITMAP) != 0 &&
                (GetWindowLongW(icons, ExStyle) & WS_EX_LAYERED) != 0)
            {
                // Modern raised desktop. Do not parent to its WorkerW: it
                // can be rebuilt whenever the system wallpaper changes.
                IntPtr below = FindWindowEx(shell, icons, "WorkerW", null);
                if (below == None || OwnerPid(below) != pid || !CoversScreen(shell, out layer))
                    return false;
                layer.After = icons;
                layer.Background = below;
                return true;
            }

            // Earlier systems split icons and wallpaper into two top-level
            // windows. Reject unrelated hidden/small WorkerWs from other apps.
            IntPtr iconHost = icons == None ? None : shell;
            if (iconHost == None)
            {
                IntPtr item = None;
                for (int n = 0; n < 128; n++)
                {
                    item = FindWindowEx(None, item, "WorkerW", null);
                    if (item == None) break;
                    if (OwnerPid(item) != pid || !IsWindowVisible(item)) continue;
                    IntPtr view = FindWindowEx(item, None, IconsClass, null);
                    if (view != None && OwnerPid(view) == pid) { iconHost = item; break; }
                }
            }
            if (iconHost == None || !IsWindowVisible(iconHost)) return false;
            IntPtr rear = iconHost;
            for (int n = 0; n < 128; n++)
            {
                rear = FindWindowEx(None, rear, "WorkerW", null);
                if (rear == None) break;
                if (OwnerPid(rear) == pid && FindWindowEx(rear, None, IconsClass, null) == None &&
                    CoversScreen(rear, out layer)) return true;
            }
            return false;
        }

        static bool InOrder(IntPtr hwnd, Layer layer)
        {
            if (GetParent(hwnd) != layer.Parent || (GetWindowLongW(hwnd, Style) & WS_CHILD) == 0)
                return false;
            if (layer.After == None) return true;
            // Siblings are traversed in descending Z order. Do not move,
            // hide or change the styles of any desktop or icon window.
            IntPtr item = layer.After;
            for (int n = 0; n < 128; n++)
            {
                item = GetWindow(item, 2); // GW_HWNDNEXT
                if (item == None || item == layer.Background) return false;
                if (item == hwnd) return true;
            }
            return false;
        }

        static bool Position(IntPtr hwnd, Layer layer)
        {
            if (GetParent(hwnd) != layer.Parent) return false;
            return SetWindowPos(hwnd, layer.After, layer.X, layer.Y, layer.W, layer.H,
                NoActivate | NoOwnerZ | FrameChanged) && InOrder(hwnd, layer);
        }

        public static bool Attach(IntPtr hwnd, out string why)
        {
            why = "无法使用此壁纸窗口。";
            if (hwnd == None || OwnerPid(hwnd) != GetCurrentProcessId() ||
                (GetWindowLongW(hwnd, Style) & WS_VISIBLE) != 0) return false;

            why = "尚未找到 Windows 桌面图标下方的壁纸层。";
            IntPtr shell = GetShellWindow();
            if (shell == None || shell != FindWindowEx(None, None, "Progman", null)) return false;
            Layer layer;
            if (!FindLayer(shell, out layer))
            {
                // Explorer's private request to split the wallpaper surface.
                // No registry, system background, or Explorer style changes.
                UIntPtr result;
                bool ready = false;
                for (int pass = 0; pass < 2 && !ready && shell == GetShellWindow(); pass++)
                {
                    // Older Explorer versions expect zero parameters.
                    SendMessageTimeoutW(shell, 0x052C, pass == 0 ? new UIntPtr(0xD) : UIntPtr.Zero,
                        pass == 0 ? new IntPtr(1) : None, 2, 700, out result);
                    for (int i = 0; i < 8; i++)
                    {
                        if (i != 0) Thread.Sleep(65);
                        if (FindLayer(shell, out layer)) { ready = true; break; }
                    }
                }
                if (!ready) return false;
            }
            why = "无法将壁纸窗口放到桌面图标后方。";
            uint style = GetWindowLongW(hwnd, Style);
            uint ex = GetWindowLongW(hwnd, ExStyle);
            style = (style | WS_CHILD) & ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME);
            ex = (ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT) &
                 ~(WS_EX_APPWINDOW | WS_EX_TOPMOST | WS_EX_NOREDIRECTIONBITMAP);
            if (layer.After != None) ex |= WS_EX_LAYERED;
            SetWindowLongW(hwnd, Style, style);
            SetWindowLongW(hwnd, ExStyle, ex);
            if ((GetWindowLongW(hwnd, Style) & WS_CHILD) == 0 ||
                (GetWindowLongW(hwnd, ExStyle) & WS_EX_TOPMOST) != 0) return false;
            SetParent(hwnd, layer.Parent);
            if (GetParent(hwnd) != layer.Parent) return false;
            if (layer.After != None && !SetLayeredWindowAttributes(hwnd, 0, 255, 2)) return false;
            if (!Position(hwnd, layer)) return false;
            why = "";
            return true;
        }

        // Poll occasionally. If the shell recreated its host, the caller
        // should destroy the child and start again with a fresh window.
        public static bool Verify(IntPtr hwnd)
        {
            if (hwnd == None || OwnerPid(hwnd) != GetCurrentProcessId()) return false;
            Layer layer;
            if (!FindLayer(GetShellWindow(), out layer) || GetParent(hwnd) != layer.Parent)
                return false;
            Rect rc;
            if (!GetWindowRect(hwnd, out rc)) return false;
            if (rc.Left == 0 && rc.Top == 0 && rc.Right == layer.W && rc.Bottom == layer.H &&
                InOrder(hwnd, layer)) return true;
            return Position(hwnd, layer);
        }

        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string name);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr hwnd, IntPtr parent);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetWindowLongW(IntPtr hwnd, int index);
        [DllImport("user32.dll")] static extern uint SetWindowLongW(IntPtr hwnd, int index, uint value);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd, ref Point point);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr hwnd, uint msg, UIntPtr w, IntPtr l, uint flags, uint timeout, out UIntPtr result);
    }
}
