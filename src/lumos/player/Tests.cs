using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lumos
{
    static class Tests
    {
        sealed class FakeTask : ILoginTask
        {
            internal int state;
            internal bool reject;
            public int Failure { get { return 0; } }
            public int Inspect() { return state; }
            public bool Create(bool owns)
            {
                if (reject || state != 0) return false;
                state = owns ? 1 : 2;
                return true;
            }
            public void Remove() { if (state > 0) state = 0; }
        }

        static void TestLoginTask(string fake)
        {
            var task = new FakeTask();
            var t = new Login(Path.Combine(fake, "测试原件", Login.FileName),
                Path.Combine(fake, "Task & File"), Path.Combine(fake, "Task Startup"), task);
            var xml = new LoginTask(t.Player, "S-1-5-21-1-2-3-1001", @"host\user");
            string doc = xml.Definition(true);
            Check(xml.Check(doc) == 1 && xml.Check(xml.Definition(false)) == 2, "owned and reused scheduled copies");
            Check(doc.Contains("InteractiveToken") && doc.Contains("LeastPrivilege") && doc.Contains("LogonTrigger") &&
                !doc.Contains("Delay") && !doc.Contains("Password") && !doc.Contains("RunOnlyIfIdle"), "interactive, least-privilege, no delay");
            Check(xml.Check(doc.Replace("--login","--run")) == -1 && xml.Check(doc.Replace("LeastPrivilege","HighestAvailable")) == -1 &&
                xml.Check(doc.Replace("S-1-5-21-1-2-3-1001","other")) == -1, "foreign actions and users rejected");
            Check(t.Status() == 11 && t.Upgrade() == 11, "migrating disabled login is a no-op");
            task.reject = true;
            t.Enable();
            Check(t.Status() == 10 && File.Exists(t.Link), "permission refusal falls back to link");
            Check(t.Upgrade() == 14 && t.Status() == 10 && File.Exists(t.Link), "failed migration leaves original link");
            task.state = -1;
            Check(t.Upgrade() == 12 && File.Exists(t.Link), "conflicting task preserved");
            task.state = 0;
            task.reject = false;
            Check(t.Upgrade() == 0 && t.Status() == 0 && !File.Exists(t.Link) && task.state == 1, "migration leaves one task, no link");
            Check(t.Upgrade() == 0 && !File.Exists(t.Link), "idempotent migration");
            RenderHome(t, "home-fast.png");
            Check(t.Disable() && t.Status() == 11 && !File.Exists(t.Player) && !File.Exists(t.Clip), "fast startup can be disabled");
            t.Enable();
            Check(t.Status() == 0 && !File.Exists(t.Link), "fresh setup prefers task");
            Check(t.Disable(), "fast setup cleanup");
        }

        static void Check(bool valid, string name)
        {
            Console.WriteLine("{0}  {1}", valid ? "PASS" : "FAIL", name);
            if (!valid) throw new Exception(name);
        }

        static void RenderHome(Login fake, string name)
        {
            var home = new Home(fake);
            var panel = (FrameworkElement)home.Content;
            panel.Measure(new Size(600, Double.PositiveInfinity));
            panel.Arrange(new Rect(new Point(0,0), panel.DesiredSize));
            panel.UpdateLayout();
            var bmp = new RenderTargetBitmap((int)Math.Ceiling(panel.ActualWidth*1.5),
                (int)Math.Ceiling(panel.ActualHeight*1.5), 144, 144, PixelFormats.Pbgra32);
            bmp.Render(panel);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var stream = File.Create(name)) enc.Save(stream);
            home.Close();
        }

        static bool Probe(string filename)
        {
            Console.WriteLine("Movie header duration: {0:F4} s", Playback.MovieLength(filename));
            var player = new MediaPlayer();
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer();
            var sample = new DispatcherTimer();
            var image = new System.Windows.Controls.Image { Stretch = Stretch.Uniform };
            var view = new Rect(0, 0, 480, 300);
            var sw = new System.Diagnostics.Stopwatch();
            bool success = false;
            player.MediaFailed += delegate(object sender, ExceptionEventArgs args)
            {
                Console.WriteLine("Decode failed: " + args.ErrorException);
                frame.Continue = false;
            };
            player.MediaOpened += delegate
            {
                Console.WriteLine("MediaOpened: {0}x{1}, duration {2}, hasVideo {3}",
                    player.NaturalVideoWidth, player.NaturalVideoHeight, player.NaturalDuration.TimeSpan.TotalSeconds, player.HasVideo);
                image.Source = new DrawingImage(new VideoDrawing { Player = player, Rect = new Rect(0, 0, player.NaturalVideoWidth, player.NaturalVideoHeight) });
                image.Measure(view.Size);
                image.Arrange(view);
                image.UpdateLayout();
                sample.Interval = TimeSpan.FromMilliseconds(200);
                sample.Tick += delegate
                {
                    var render = new RenderTargetBitmap(480, 300, 96, 96, PixelFormats.Pbgra32);
                    render.Render(image);
                    byte[] pixels = new byte[480*300*4];
                    render.CopyPixels(pixels,480*4, 0);
                    long light = 0;
                    for (int i=0; i < pixels.Length; i+=4) light += pixels[i] + pixels[i+1] + pixels[i+2];
                    Console.WriteLine("Position: {0,6:F3}s   elapsed: {1,6:F3}s   RGB mean: {2:F2}", player.Position.TotalSeconds, sw.Elapsed.TotalSeconds, light / (480.0*300*3));
                };
                sample.Start();
                sw.Start();
                player.Play();
            };
            player.MediaEnded += delegate { success = true; frame.Continue = false; };
            timer.Interval = TimeSpan.FromSeconds(25);
            timer.Tick += delegate { Console.WriteLine("Timeout at: " + player.Position); frame.Continue = false; };
            timer.Start();
            player.IsMuted = true;
            player.Open(new Uri(Path.GetFullPath(filename)));
            Dispatcher.PushFrame(frame);
            timer.Stop();
            sample.Stop();
            Console.WriteLine("MediaEnded: {0}   position: {1:F3}s, elapsed: {2:F3}s", success, player.Position.TotalSeconds, sw.Elapsed.TotalSeconds);
            player.Close();
            return success;
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                if (args.Length > 0) return Probe(args[0]) ? 0 : 1;
                Check(Playback.FadeAlpha(1.0) == 255 && Playback.FadeAlpha(0.03) == 0, "fade covers opaque to transparent");
                Check(Playback.FadeAlpha(0.455) > Playback.FadeAlpha(0.315) &&
                    Playback.FadeAlpha(0.315) > Playback.FadeAlpha(0.175), "fade monotonic");
                Check(!Playback.TimedOut(3.9, 0) && !Playback.TimedOut(12, 11.9), "temporary login delay tolerated");
                Check(Playback.TimedOut(5.1, 1) && Playback.TimedOut(20.1, 20), "stalled and runaway playback limited");
                var gate = new DesktopReady();
                Check(gate.Sample(0, true, true) == DesktopReady.State.Waiting &&
                    gate.Sample(15, true, true) == DesktopReady.State.Waiting &&
                    gate.Sample(16, true, true) == DesktopReady.State.Ready, "unlocked desktop stable for 16 ms");
                gate = new DesktopReady();
                gate.Sample(0, true, true);
                gate.Sample(250, true, false);
                Check(gate.Sample(350, true, true) == DesktopReady.State.Waiting &&
                    gate.Sample(365, true, true) == DesktopReady.State.Waiting &&
                    gate.Sample(366, true, true) == DesktopReady.State.Ready, "loss of input desktop resets wait");
                Check(LoginView.OpeningFrame(0)==0 && LoginView.OpeningFrame(.080)>0,"first motion without a static cover");
                int prior=0;
                for(int k=0;k<=4100;k++){
                    int next=LoginView.OpeningFrame(k*.001);
                    if(next<prior||next>prior+1||next>95)throw new Exception("Animation continuity");
                    prior=next;
                }
                Check(prior==95 && LoginView.OpeningFrame(1.5)==36,"four-second fallback follows clip time");
                gate = new DesktopReady();
                Check(gate.Sample(100, false, true) == DesktopReady.State.Waiting &&
                    gate.Sample(1999, false, true) == DesktopReady.State.Waiting &&
                    gate.Sample(2000, false, true) == DesktopReady.State.Waiting &&
                    gate.Sample(2080, false, true) == DesktopReady.State.Waiting, "no playback before shell is ready");
                gate = new DesktopReady();
                Check(gate.Sample(5000, false, false) == DesktopReady.State.Waiting &&
                    gate.Sample(149999, true, false) == DesktopReady.State.Waiting &&
                    gate.Sample(150000, true, false) == DesktopReady.State.Waiting &&
                    gate.Sample(165000, true, false) == DesktopReady.State.TimedOut, "no input desktop cannot pass and times out");
                gate = new DesktopReady();
                Check(gate.Sample(158000,true,true)==DesktopReady.State.Waiting &&
                    gate.Sample(158016,true,true)==DesktopReady.State.Ready,"late unlock before task deadline");
                Check(DesktopReady.PollMs(3000,false)==32 && DesktopReady.PollMs(60000,false)==200 &&
                    DesktopReady.PollMs(60000,true)==16,"back off during lock and resume fast sampling");
                using(var reel=new Reel()){
                    for (int i=0;i<96;i++){
                        var img=reel.Frame(i);
                        if(img.PixelWidth!=1440||img.PixelHeight!=900)throw new Exception("Bad backup frame " + i);
                    }
                    Check(true, "All 96 fallback frames decoded");
                }
                string fake = Path.Combine(Environment.CurrentDirectory,"sandbox " + Guid.NewGuid().ToString("N"));
                string src = Path.Combine(fake, "测试原件");
                Directory.CreateDirectory(src);
                var login = new Login(Path.Combine(src, Login.FileName), Path.Combine(fake, "测试副本"), Path.Combine(fake,"测试启动文件夹"));
                File.WriteAllText(login.SourceExe, "placeholder");
                Check(login.Inspect() == Login.State.Disabled, "initially off");
                try { login.Enable(); } catch (IOException) { }
                Check(!File.Exists(login.Link), "missing video does not register");
                File.WriteAllText(login.SourceVideo, "video");
                TestLoginTask(fake);
                RenderHome(login, "home-off.png");
                login.Enable();
                Check(login.Inspect() == Login.State.Enabled, "shell link roundtrip in test folders");
                Check(File.ReadAllText(login.Player) == "placeholder" && File.ReadAllText(login.Clip) == "video", "local backup");
                RenderHome(login, "home-on.png");
                var other = new Login(login.SourceExe, Path.Combine(fake,"其他副本"), Path.Combine(fake,"测试启动文件夹"));
                Check(other.Inspect() == Login.State.Conflict, "foreign shortcut detected");
                try { other.Disable(); } catch (IOException) { }
                try { other.Enable(); } catch (IOException) { }
                Check(login.Inspect() == Login.State.Enabled, "foreign shortcut preserved");
                string moved = Path.Combine(fake, "移动后");
                Directory.Move(src, moved);
                Check(login.Inspect() == Login.State.Enabled, "source move does not break copy");
                Directory.Move(moved, src);
                Check(login.Disable() && !File.Exists(login.Link) && !File.Exists(login.Player) && !File.Exists(login.Clip), "disable and remove matching backup");
                login.Enable();
                File.WriteAllText(login.Clip, "changed");
                Check(!login.Disable() && !File.Exists(login.Link) && File.ReadAllText(login.Clip) == "changed", "preserve modified copies");
                try { login.Enable(); } catch (IOException) { }
                Check(!File.Exists(login.Link) && File.ReadAllText(login.Clip) == "changed", "refuse to overwrite mismatched files");
                File.Delete(login.Clip);
                login.Enable();
                var local = new Login(login.Player, Path.Combine(fake, "测试副本"), Path.Combine(fake,"测试启动文件夹"));
                Check(!local.Disable() && File.Exists(local.Player) && File.Exists(local.Clip), "disable using installed program");
                local.Enable();
                File.Delete(local.Clip);
                Check(local.Inspect() == Login.State.NeedsRepair, "incomplete local copy detected");
                Check(!login.Disable() && !File.Exists(login.Link) && File.Exists(login.Player), "broken shortcut removable without deleting existing files");
                Check(Playback.MovieLength(login.Player) == 0, "invalid header handled");
                if (File.Exists("probe.mp4"))
                {
                    Check(Math.Abs(Playback.MovieLength("probe.mp4") - 1.5) < 0.0001, "fractional MP4 duration");
                    Check(Probe("probe.mp4"), "WPF MediaPlayer complete decode without opening windows");
                }
                return 0;
            }
            catch (Exception ex) { Console.WriteLine(ex); return 1; }
        }
    }
}
