using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

[assembly: AssemblyTitle("魔法开场")]
[assembly: AssemblyDescription("Windows 登录动画播放器")]
[assembly: AssemblyProduct("魔法开场")]
[assembly: AssemblyVersion("1.7.4.0")]

namespace Lumos
{
    static class App
    {
        internal static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }
        internal static string Movie { get { return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Exe), Login.Video); } }

        [STAThread]
        static int Main(string[] args)
        {
            bool login = args.Length == 1 && args[0] == Login.PlaySwitch;
            bool upgrade = args.Length == 1 && args[0] == "--upgrade-login";
            bool state = args.Length == 1 && args[0] == "--login-state";
            if (args.Length != 0 && !login && !upgrade && !state) return 1;
            if (login) Playback.BeginLogin();
            try
            {
                bool first;
                using (var instance = new Mutex(true, login ? @"Local\LumosIntro-Play-84F3A6" : @"Local\LumosIntro-Setup-84F3A6", out first))
                {
                    if (!first) return upgrade || state ? 16 : 0;
                    if (state) return Login.Current().Status();
                    if (upgrade) return Login.Current().Upgrade();
                    var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                    app.DispatcherUnhandledException += delegate (object s, DispatcherUnhandledExceptionEventArgs ex)
                    {
                        ex.Handled = true;
                        if (!login) MessageBox.Show(ex.Exception.Message, "魔法开场");
                        else Playback.LoginStatus("dispatcher-error " + ex.Exception.GetType().Name);
                        app.Shutdown(3);
                    };
                    app.Startup += delegate
                    {
                        if (login)
                        {
                            new LoginView(app).Begin(Movie);
                        }
                        else
                        {
                            var home = new Home();
                            app.MainWindow = home;
                            home.Closed += delegate { app.Shutdown(); };
                            home.Show();
                        }
                    };
                    return app.Run();
                }
            }
            catch (Exception ex)
            {
                if (state || upgrade) return Marshal.GetHRForException(ex);
                if (!login) MessageBox.Show(ex.Message, "魔法开场");
                else Playback.LoginStatus("startup-error " + ex.GetType().Name);
                return 5;
            }
        }
    }

    // A sign-in startup item can run while Windows is still showing the lock screen.
    // Prepare the window hidden. Never show it or play behind the lock screen.
    sealed class DesktopReady
    {
        internal enum State { Waiting, Ready, TimedOut }
        long stableSince = -1;
        static readonly int session=System.Diagnostics.Process.GetCurrentProcess().SessionId;

        // Keep the final seconds of the scheduled task for playback and shutdown.
        internal static int PollMs(long elapsed,bool input)
        {
            if(input)return 16;
            return elapsed<8000?32:elapsed<30000?80:200;
        }
        internal State Sample(long ms, bool shell, bool input)
        {
            if (ms >= 165000) return State.TimedOut;
            if (!input || !shell) stableSince = -1;
            else if (stableSince < 0) stableSince = ms;
            else if (ms - stableSince >= 16) return State.Ready;
            return State.Waiting;
        }

        internal static void Wait(Action<bool> done)
        {
            Playback.LoginStatus("waiting-for-desktop");
            var gate = new DesktopReady();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var poll = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromMilliseconds(32) };
            EventHandler check = null;
            check = delegate
            {
                bool shell = GetShellWindow() != IntPtr.Zero;
                bool input = Accessible();
                Playback.InputAvailable(input);
                State state = gate.Sample(watch.ElapsedMilliseconds, shell, input);
                var period=TimeSpan.FromMilliseconds(PollMs(watch.ElapsedMilliseconds,input));
                if(poll.Interval!=period) poll.Interval=period;
                if (state == State.Waiting) return;
                poll.Stop();
                poll.Tick -= check;
                done(state == State.Ready);
            };
            poll.Tick += check;
            poll.Start();
            check(null, EventArgs.Empty);
        }

        internal static bool Accessible()
        {
            IntPtr d=OpenInputDesktop(0,false,1);
            if(d==IntPtr.Zero)return false;
            try{
                int n;
                var label=new System.Text.StringBuilder(128);
                if(GetUserObjectInformationW(d,2,label,label.Capacity*2,out n)
                    && !String.Equals(label.ToString(),"Default",StringComparison.OrdinalIgnoreCase))return false;
            }finally{CloseDesktop(d);}
            // Query only the lock state of this session, never a different account.
            IntPtr buffer; int bytes;
            if(!WTSQuerySessionInformationW(IntPtr.Zero,-1,25,out buffer,out bytes))return true;
            try{
                if(bytes<20||Marshal.ReadInt32(buffer)!=1)return true;
                int start=Marshal.ReadInt32(buffer,8)==session ? 8 : 4;
                if(Marshal.ReadInt32(buffer,start)!=session)return true;
                return Marshal.ReadInt32(buffer,start+4)==0 && Marshal.ReadInt32(buffer,start+8)!=0;
            }finally{WTSFreeMemory(buffer);}
        }
        [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int session,int code,out IntPtr result,out int bytes);
        [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);
        [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern bool GetUserObjectInformationW(IntPtr desktop,int index,System.Text.StringBuilder label,int bytes,out int used);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    }

    sealed class Home : Window
    {
        readonly Button preview, change;
        readonly TextBlock status, hint;
        readonly Ellipse dot;
        Login settings;
        bool isPlaying;

        internal Home(Login simulated = null)
        {
            settings = simulated;
            Title = "魔法开场";
            Width = 616;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Ink("#0B1420");
            FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
            FontSize = 14;
            UseLayoutRounding = true;
            var root = new StackPanel { Background = Background };
            Content = root;
            root.Children.Add(Hero());
            var info = new StackPanel { Margin = new Thickness(30, 12, 30, 26) };
            root.Children.Add(info);
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var state = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            dot = new Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 10, 0) };
            state.Children.Add(dot);
            status = Label("", "#E7EDF1", 14);
            state.Children.Add(status);
            row.Children.Add(state);
            preview = MakeButton("全屏预览", 110, false);
            change = MakeButton("开启登录播放", 141, true);
            Grid.SetColumn(preview, 1);
            Grid.SetColumn(change, 2);
            row.Children.Add(preview);
            row.Children.Add(change);
            info.Children.Add(row);
            hint = Label("", "#A8B8C5", 12.5);
            hint.TextWrapping = TextWrapping.Wrap;
            hint.Margin = new Thickness(0, 20, 0, 0);
            info.Children.Add(hint);
            preview.Click += delegate { Preview(); };
            change.Click += delegate { Toggle(); };
            SourceInitialized += delegate
            {
                try
                {
                    int dark = 1;
                    DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref dark, 4);
                }
                catch { }
            };
            Activated += delegate { if (!isPlaying) Refresh(); };
            PreviewKeyDown += delegate (object s, KeyEventArgs key)
            {
                if (key.Key == Key.Escape && !isPlaying) Close();
            };
            Refresh();
        }

        static FrameworkElement Hero()
        {
            var panel = new Grid { Height = 310, ClipToBounds = true,
                Background = new LinearGradientBrush(ColorOf("#0B1B33"), ColorOf("#274458"), 90) };
            using (Stream cover = Assembly.GetExecutingAssembly().GetManifestResourceStream("Lumos.cover"))
            {
                if (cover != null)
                {
                    BitmapImage image = new BitmapImage();
                    image.BeginInit();
                    image.CacheOption = BitmapCacheOption.OnLoad;
                    image.StreamSource = cover;
                    image.DecodePixelWidth = 1280;
                    image.EndInit();
                    image.Freeze();
                    panel.Children.Add(new Image { Source = image, Stretch = Stretch.UniformToFill });
                }
                else
                {
                    var sky = new Canvas { IsHitTestVisible = false };
                    Random stars = new Random(928);
                    for (int i = 0; i < 130; i++)
                    {
                        double d = 0.6 + 1.9 * stars.NextDouble();
                        Ellipse star = new Ellipse { Width = d, Height = d, Fill = Ink("#FFDEA3"), Opacity = .2 + .8 * stars.NextDouble() };
                        Canvas.SetLeft(star, 616 * stars.NextDouble());
                        Canvas.SetTop(star, 300 * stars.NextDouble());
                        sky.Children.Add(star);
                    }
                    panel.Children.Add(sky);
                }
            }
            var fade = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            fade.GradientStops.Add(new GradientStop(ColorOf("#000B1420"), 0.35));
            fade.GradientStops.Add(new GradientStop(ColorOf("#360B1420"), 0.54));
            fade.GradientStops.Add(new GradientStop(ColorOf("#C90B1420"), 0.79));
            fade.GradientStops.Add(new GradientStop(ColorOf("#FF0B1420"), 1));
            panel.Children.Add(new Border { Background = fade });
            var words = new StackPanel { Margin = new Thickness(30, 0, 24, 20), VerticalAlignment = VerticalAlignment.Bottom };
            var title = Label("魔法开场", "#FFE4AF", 34);
            title.FontFamily = new FontFamily("STZhongsong, SimSun, Microsoft YaHei UI");
            title.FontWeight = FontWeights.Bold;
            title.Margin = new Thickness(0, 0, 0, 8);
            words.Children.Add(title);
            words.Children.Add(Label("登录 Windows 后全屏播放一次。按 Esc 或单击画面即可跳过。", "#E5EBEF", 14));
            panel.Children.Add(words);
            return panel;
        }

        static TextBlock Label(string text, string color, double size)
        {
            return new TextBlock { Text = text, Foreground = Ink(color), FontSize = size, VerticalAlignment = VerticalAlignment.Center };
        }
        static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static SolidColorBrush Ink(string hex) { return new SolidColorBrush(ColorOf(hex)); }

        static Button MakeButton(string label, int width, bool primary)
        {
            var normal = Ink(primary ? "#F4CE8F" : "#182839");
            var hover = Ink(primary ? "#FFE2AA" : "#273F54");
            var button = new Button {
                Width = width, Height = 42, Margin = new Thickness(12, 0, 0, 0), Cursor = Cursors.Hand,
                Background = normal, Foreground = Ink(primary ? "#151B20" : "#EFF3F7"),
                FontWeight = FontWeights.Medium, Content = label
            };
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, Ink(primary ? "#FADB9B" : "#475D71"));
            border.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            var text = new FrameworkElementFactory(typeof(ContentPresenter));
            text.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            text.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(text);
            template.VisualTree = border;
            button.Template = template;
            button.MouseEnter += delegate { button.Background = hover; };
            button.MouseLeave += delegate { button.Background = normal; };
            button.IsEnabledChanged += delegate { button.Opacity = button.IsEnabled ? 1 : 0.45; };
            return button;
        }

        void Refresh()
        {
            preview.IsEnabled = File.Exists(settings == null ? App.Movie : settings.SourceVideo);
            try
            {
                if (settings == null) settings = Login.Current();
                Login.State state = settings.Inspect();
                bool enabled = state == Login.State.Enabled || state == Login.State.NeedsRepair;
                dot.Fill = Ink(enabled ? "#87D7B9" : "#8EA4BB");
                status.Text = enabled ? (settings.HasTask ? "已开启快速登录播放" : "已开启登录播放") : "登录播放未开启";
                change.Content = enabled ? "取消登录播放" : "开启登录播放";
                change.IsEnabled = enabled || (state == Login.State.Disabled && preview.IsEnabled);
                hint.Text = enabled ? (settings.HasTask ? "登录任务会在桌面就绪后立即播放。仅当前账户生效。"
                    : "已使用当前账户的启动文件夹，播放时间由 Windows 安排。")
                    : "开启后会在本机保存副本，并为当前账户添加登录任务。若系统不支持，将使用启动文件夹。";
                if (state == Login.State.NeedsRepair) { status.Text = "本地副本不完整"; hint.Text = "请先取消登录播放，再重新开启。"; }
                if (state == Login.State.Conflict) hint.Text = "已有其他同名启动项，已保留。";
                if (!preview.IsEnabled && !enabled) hint.Text = "请先解压整个文件夹，并确认 Lumos.mp4 与程序位于同一目录。";
            }
            catch (Exception ex)
            {
                change.IsEnabled = false;
                status.Text = "无法读取启动项";
                hint.Text = ex.Message;
            }
        }

        void Preview()
        {
            if (isPlaying) return;
            isPlaying = true;
            Hide();
            new Playback(delegate(string error)
            {
                isPlaying = false;
                Show();
                if (error != null) MessageBox.Show(this, error, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }).Start(settings == null ? App.Movie : settings.SourceVideo);
        }

        void Toggle()
        {
            try
            {
                var state = settings.Inspect();
                bool wasEnabled = state == Login.State.Enabled || state == Login.State.NeedsRepair;
                if (wasEnabled != ((string)change.Content == "取消登录播放")) { Refresh(); return; }
                bool remains = false;
                if (wasEnabled) remains = !settings.Disable();
                else settings.Enable();
                Refresh();
                if (remains) hint.Text = "已取消登录播放。本地文件仍保存在 %LOCALAPPDATA%\\LumosIntro。";
            }
            catch (Exception ex)
            {
                Refresh();
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int bytes);
    }
}
