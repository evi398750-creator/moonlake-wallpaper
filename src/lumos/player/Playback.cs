using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Lumos
{
    // Keep the desktop visible until the video has actually been opened.
    sealed class Playback
    {
        readonly MediaPlayer media = new MediaPlayer();
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal);
        readonly Stopwatch clock = new Stopwatch();
        readonly Action<string> done;
        readonly bool login;
        Window surface;
        IntPtr handle;
        bool finished, layered, skipHeld;
        double duration, lastPosition, lastAdvance;
        static readonly Stopwatch launch = new Stopwatch();
        static DateTimeOffset launchAt;
        static double waiting, opening;
        static double inputSince=-1, firstPaint=-1, motion=-1;
        internal static void InputAvailable(bool available)
        {
            if(!available)inputSince=-1;
            else if(inputSince<0)inputSince=launch.Elapsed.TotalSeconds;
        }
        internal static void Rendered(){if(firstPaint<0)firstPaint=launch.Elapsed.TotalSeconds;}
        internal static void Advancing(){if(motion<0)motion=launch.Elapsed.TotalSeconds;}

        internal static void BeginLogin()
        {
            launchAt = DateTimeOffset.Now;
            launch.Restart();
        }

        internal static void EndWaiting() { waiting = launch.Elapsed.TotalSeconds; }
        internal static void OpenedAt(double seconds) { opening=seconds; }

        internal Playback(Action<string> onDone, bool loginMode = false)
        {
            done = onDone;
            login = loginMode;
        }

        // Bounded, local diagnostic for the most recent --login launch only.
        internal static void LoginStatus(string status)
        {
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(App.Exe), "Lumos-last-login.log");
                if (File.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
                string timing = String.Format(System.Globalization.CultureInfo.InvariantCulture,
                    " started={0:o} wait={1:F3}s open={2:F3}s total={3:F3}s firstPaint={4:F3}s motion={5:F3}s inputToPaint={6:F3}s",
                    launchAt, waiting, opening, launch.Elapsed.TotalSeconds,firstPaint,motion,
                    firstPaint>=0 && inputSince>=0 ? firstPaint-inputSince : -1);
                string line=DateTimeOffset.Now.ToString("o") + " " + status + timing;
                File.WriteAllText(path, line + Environment.NewLine);
                if(status.StartsWith("ended")||status.StartsWith("skipped")||status.Contains("timeout")||
                   status.Contains("error")||status.StartsWith("failed")||status.StartsWith("interrupted"))
                {
                    string history=Path.Combine(Path.GetDirectoryName(path),"Lumos-login-history.log");
                    if(File.Exists(history)&&(File.GetAttributes(history)&FileAttributes.ReparsePoint)!=0)return;
                    var q=new System.Collections.Generic.Queue<string>();
                    if(File.Exists(history)&&new FileInfo(history).Length<10000)
                        foreach(string s in File.ReadAllLines(history)){q.Enqueue(s);if(q.Count>9)q.Dequeue();}
                    q.Enqueue(line);File.WriteAllLines(history,q.ToArray());
                }
            }
            catch { } // Being unable to write diagnostics must not prevent playback.
        }

        void Report(string state)
        {
            if (!login) return;
            LoginStatus(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} elapsed={1:F3}s position={2:F3}s duration={3:F3}s",
                state, clock.Elapsed.TotalSeconds, lastPosition, duration));
        }

        internal void Start(string filename)
        {
            if (!File.Exists(filename)) { Finish("没有找到同目录下的 Lumos.mp4。"); return; }
            media.MediaOpened += OnOpened;
            media.MediaEnded += delegate { Finish(null, "ended"); };
            media.MediaFailed += delegate { Finish("无法解码 Lumos.mp4。请检查视频文件及 Windows 媒体功能。"); };
            media.IsMuted = true;
            media.Volume = 0;
            timer.Interval = TimeSpan.FromMilliseconds(32);
            timer.Tick += Tick;
            clock.Start();
            timer.Start();
            duration = MovieLength(filename);
            Report("opening");
            try { media.Open(new Uri(filename, UriKind.Absolute)); }
            catch (Exception ex) { Finish(ex.Message); }
        }

        // Windows Media Player can truncate NaturalDuration to an integer.
        // Read only the movie header, so the final fade stays in sync.
        static uint Dword(BinaryReader input)
        {
            return (uint)input.ReadByte() << 24 | (uint)input.ReadByte() << 16 |
                (uint)input.ReadByte() << 8 | input.ReadByte();
        }

        internal static double MovieLength(string filename)
        {
            try
            {
                using (var file = File.OpenRead(filename))
                using (var input = new BinaryReader(file))
                {
                    long limit = file.Length;
                    bool inMovie = false;
                    for (int i = 0; i < 64 && limit - file.Position >= 8; i++)
                    {
                        long start = file.Position;
                        long size = Dword(input);
                        uint type = Dword(input);
                        if (size == 1) size = (long)Dword(input) << 32 | Dword(input);
                        else if (size == 0) size = limit - start;
                        if (size < file.Position - start || size > limit - start) break;
                        if (!inMovie && type == 0x6D6F6F76)  // moov
                        {
                            inMovie = true;
                            limit = start + size;
                            continue;
                        }
                        if (inMovie && type == 0x6D766864 && start + size - file.Position >= 32) // mvhd
                        {
                            int version = (int)(Dword(input) >> 24);
                            if (version > 1) break;
                            file.Position += version == 1 ? 16 : 8;
                            uint rate = Dword(input);
                            double units = Dword(input);
                            if (version == 1) units = units * 4294967296.0 + Dword(input);
                            if (rate > 0 && units > 0 && units / rate <= 20) return units / rate;
                            break;
                        }
                        file.Position = start + size;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return 0;
        }

        void OnOpened(object source, EventArgs args)
        {
            if (finished || surface != null) return;
            if (!media.HasVideo || media.NaturalVideoWidth == 0 || media.NaturalVideoHeight == 0)
            {
                Finish("没有读到视频画面。");
                return;
            }
            try
            {
                double reported = media.NaturalDuration.HasTimeSpan ? media.NaturalDuration.TimeSpan.TotalSeconds : 0;
                if (duration <= 0 || (reported > 0 && Math.Abs(reported - duration) > 1.05)) duration = reported;
                VideoDrawing drawing = new VideoDrawing {
                    Player = media, Rect = new Rect(0, 0, media.NaturalVideoWidth, media.NaturalVideoHeight)
                };
                surface = new Window {
                    Title = "魔法开场",
                    WindowStyle = WindowStyle.None,
                    ResizeMode = ResizeMode.NoResize,
                    WindowStartupLocation = WindowStartupLocation.Manual,
                    Left = 0, Top = 0,
                    Width = SystemParameters.PrimaryScreenWidth, Height = SystemParameters.PrimaryScreenHeight,
                    Background = Brushes.Black, ShowInTaskbar = false, ShowActivated = !login,
                    Topmost = true, Cursor = Cursors.None,
                    Content = new Grid {
                        ClipToBounds = true,
                        Children = { new Image { Source = new DrawingImage(drawing), Stretch = Stretch.UniformToFill } }
                    }
                };
                surface.PreviewKeyDown += delegate(object s, KeyEventArgs key)
                {
                    if (key.Key == Key.Escape || key.Key == Key.Space)
                    {
                        key.Handled = true;
                        if (!key.IsRepeat) Finish(null, "skipped");
                    }
                };
                surface.PreviewMouseDown += delegate { Finish(null, "skipped"); };
                // Explorer and other startup programs can acquire focus at any time.
                // Do not treat deactivation as a request to close, or steal focus back.
                surface.Closed += delegate { surface = null; Finish(null, "closed"); };
                skipHeld = SkipDown();
                surface.Show();
                if (finished) return;
                handle = new WindowInteropHelper(surface).Handle;
                const uint SWP_NOACTIVATE = 0x10;
                int width = GetSystemMetrics(0), height = GetSystemMetrics(1);
                if (width > 0 && height > 0)
                    SetWindowPos(handle, new IntPtr(-1), 0, 0, width, height, SWP_NOACTIVATE);
                clock.Restart();
                media.Play();
                if (login) opening = Math.Max(0, launch.Elapsed.TotalSeconds - waiting);
                Report("playing");
            }
            catch (Exception ex) { Finish(ex.Message); }
        }

        static bool SkipDown()
        {
            return GetAsyncKeyState(0x1B) < 0 || GetAsyncKeyState(0x20) < 0;
        }

        internal static bool TimedOut(double elapsed, double lastProgress)
        {
            return elapsed > 20 || elapsed - lastProgress > 4;
        }

        internal static byte FadeAlpha(double remaining)
        {
            double t = Math.Max(0, Math.Min(1, (remaining - 0.03) / 0.57));
            return (byte)Math.Round(255 * t * t * (3 - 2 * t));
        }

        void Tick(object sender, EventArgs args)
        {
            if (finished) return;
            double elapsed = clock.Elapsed.TotalSeconds;
            if (surface == null)
            {
                if (elapsed > 10) Finish("视频打开超时。");
                return;
            }
            if (handle == IntPtr.Zero) return;
            // No global hooks or hotkeys. Only sample the two skip keys while
            // the screen is up and ignore keys held through sign-in.
            bool down = SkipDown();
            if (down && !skipHeld && surface.IsVisible) { Finish(null, "skipped"); return; }
            skipHeld = down;
            double position = media.Position.TotalSeconds;
            if (position > lastPosition) { lastPosition = position; lastAdvance = elapsed; }
            if (TimedOut(elapsed, lastAdvance)) { Finish("播放超时，已退出全屏。"); return; }
            if (duration <= 0) return;
            double left = duration - position;
            // Use the playhead, not wall time. The decoder may pause while
            // the rest of the desktop and GPU drivers are loading.
            if (left <= 0.03) { Finish(null, "ended"); return; }
            if (left < 0.18)
            {
                // Blend the entire top-level window only at the very end.
                // Avoid software-rendering the video in a transparent WPF window.
                if (!layered)
                {
                    const int GWL_EXSTYLE = -20, WS_EX_LAYERED = 0x80000;
                    SetWindowLongW(handle, GWL_EXSTYLE, GetWindowLongW(handle, GWL_EXSTYLE) | WS_EX_LAYERED);
                    layered = true;
                    timer.Interval = TimeSpan.FromMilliseconds(16);
                }
                SetLayeredWindowAttributes(handle, 0, FadeAlpha(left*3.4), 2);
            }
        }

        void Finish(string error, string reason = "failed")
        {
            if (finished) return;
            finished = true;
            timer.Stop();
            if (surface != null)
            {
                surface.Topmost = false;
                surface.Close();
            }
            try { media.Close(); } catch { }
            Report(error == null ? reason : reason + " " + error);
            done(error);
        }

        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window, int index);
        [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr window, int index, int value);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr window, uint color, byte alpha, uint flags);
    }
}
