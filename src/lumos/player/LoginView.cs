using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Lumos
{
    // Compatibility frames are the same silent clip, not a second media player.
    // Retain only the compressed index and the currently needed bitmap.
    internal sealed class Reel : IDisposable
    {
        readonly Stream input;
        internal const int Duration=4, Rate=24, Count=Duration*Rate;
        readonly int[] offsets=new int[Count+1];
        internal Reel()
        {
            input=typeof(Reel).Assembly.GetManifestResourceStream("Lumos.reel");
            if(input==null)throw new FileNotFoundException("Incomplete reel");
            var reader=new BinaryReader(input);
            offsets[0]=Count*4;
            for(int n=0;n<Count;n++)offsets[n+1]=checked(offsets[n]+reader.ReadInt32());
            if(offsets[Count]!=input.Length)throw new InvalidDataException();
        }
        internal BitmapSource Frame(int i)
        {
            i=Math.Max(0,Math.Min(Count-1,i));
            byte[] bytes=new byte[offsets[i+1]-offsets[i]];
            input.Position=offsets[i];
            for(int at=0;at<bytes.Length;){
                int n=input.Read(bytes,at,bytes.Length-at);
                if(n==0)throw new EndOfStreamException();
                at+=n;
            }
            using(var mem=new MemoryStream(bytes,false)){
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=mem;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        public void Dispose(){ input.Dispose(); }
    }

    internal sealed class LoginView
    {
        readonly Application app;
        readonly Stopwatch opening=Stopwatch.StartNew(),clock=new Stopwatch();
        readonly DispatcherTimer poll=new DispatcherTimer(DispatcherPriority.Background);
        readonly Image screen=new Image{Stretch=Stretch.UniformToFill};
        readonly Image cover=new Image{Stretch=Stretch.UniformToFill};
        Window win;
        IntPtr hwnd;
        Reel reel;
        MediaPlayer player;
        bool ready,bad,finished,held,compat,layered,verified,started;
        double nextProbe;
        int frame=-1;
        double lastPosition,lastAdvance,offset,verifyAt,hiddenSince=-1;
        internal static int OpeningFrame(double seconds)
        {
            return Math.Max(0, Math.Min(Reel.Count-1,(int)(seconds*Reel.Rate+.00001)));
        }
        string via="preload";
        internal LoginView(Application host){app=host;}
        internal void Begin(string file)
        {
            DesktopReady.Wait(Arrived);
            try {reel=new Reel();frame=OpeningFrame(0);cover.Source=reel.Frame(frame);}
            catch{if(reel!=null)reel.Dispose();reel=null;}
            PrepareWindow();
            // On a warm sign-in, let the first visible frame win over codec startup.
            // While locked, use the wait to prepare both the layout and the decoder.
            if(DesktopReady.Accessible() && reel!=null){
                win.ContentRendered+=delegate{OpenVideo(file);};
            }else{
                if(reel!=null)try{
                    var size=new Size(win.Width,win.Height);
                    var root=(Grid)win.Content;
                    root.Measure(size);
                    root.Arrange(new Rect(size));
                    root.UpdateLayout();
                    var warmup=new RenderTargetBitmap(160,100,96,96,PixelFormats.Pbgra32);
                    warmup.Render(root);
                }catch{} // Pre-layout is optional during display reconfiguration.
                OpenVideo(file);
            }
        }
        bool requested;
        void OpenVideo(string file)
        {
            if(requested || finished || compat)return;
            requested=true;
            if(File.Exists(file))try{
                player=new MediaPlayer{IsMuted=true,Volume=0};
                player.MediaOpened+=delegate{
                    if(finished||compat)return;
                    ready=player.HasVideo && player.NaturalVideoWidth>0;
                    bad=!ready;
                    Playback.OpenedAt(opening.Elapsed.TotalSeconds);
                };
                player.MediaFailed+=delegate{bad=true;};
                player.MediaEnded+=delegate{if(!compat && clock.IsRunning && clock.Elapsed.TotalSeconds>=Reel.Duration-.025)End("ended");};
                player.Open(new Uri(file,UriKind.Absolute));
            }catch{bad=true;} else bad=true;
        }
        void Arrived(bool ok)
        {
            if(finished)return;
            Playback.EndWaiting();
            if(!ok){End("desktop-timeout",6);return;}
            if(!DesktopReady.Accessible()){DesktopReady.Wait(Arrived);return;}
            Show();
        }
        void PrepareWindow()
        {
            var grid=new Grid{ClipToBounds=true};
            grid.Children.Add(screen);
            grid.Children.Add(cover);
            win=new Window{
                Title="魔法开场",WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,
                WindowStartupLocation=WindowStartupLocation.Manual,Left=0,Top=0,
                Width=SystemParameters.PrimaryScreenWidth,Height=SystemParameters.PrimaryScreenHeight,
                Background=new SolidColorBrush(Color.FromRgb(6,18,34)),Content=grid,
                ShowInTaskbar=false,ShowActivated=false,Topmost=true,Cursor=Cursors.None
            };
            win.PreviewMouseDown+=delegate{if(clock.Elapsed.TotalSeconds>.32)End("skipped");};
            win.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Escape||e.Key==Key.Space){e.Handled=true;if(!e.IsRepeat)End("skipped");}
            };
            win.Closed+=delegate{if(!finished)End("interrupted-closed");};
            win.ContentRendered+=delegate{Playback.Rendered();};
            // Warm WPF without showing a window or activating the user session.
            try{hwnd=new WindowInteropHelper(win).EnsureHandle();}catch{}
        }
        void Show()
        {
            held=Skip();
            win.Show();
            if(finished)return;
            hwnd=new WindowInteropHelper(win).Handle;
            SetWindowPos(hwnd,new IntPtr(-1),0,0,GetSystemMetrics(0),GetSystemMetrics(1),0x10);
            clock.Start();
            via="instant";
            poll.Interval=TimeSpan.FromMilliseconds(13);
            poll.Tick+=Step;poll.Start();
            win.Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{
                if(!finished)Playback.LoginStatus("playing via="+via);
            }));
        }
        void UseReel(string reason)
        {
            if(compat||finished)return;
            if(reel==null){End("failed-reel",4);return;}
            compat=true;
            via="reel-"+reason;
            offset=verified?clock.Elapsed.TotalSeconds-Math.Min(Reel.Duration,lastPosition):0;
            try{if(player!=null)player.Close();}catch{}
        }
        // This probe only samples the clip's own VideoDrawing, never the desktop.
        bool HasLight()
        {
            try{
                var vis=new DrawingVisual();
                using(var dc=vis.RenderOpen())dc.DrawVideo(player,new Rect(0,0,64,40));
                var thumb=new RenderTargetBitmap(64,40,96,96,PixelFormats.Pbgra32);
                thumb.Render(vis);
                var pixels=new byte[64*40*4];
                thumb.CopyPixels(pixels,64*4,0);
                int lit=0;
                for(int i=0;i<pixels.Length;i+=4)
                    if(pixels[i]+pixels[i+1]+pixels[i+2]>90)lit++;
                return lit>4;
            }catch{return false;}
        }
        System.Threading.EventWaitHandle cue;
        bool armed;
        void Step(object sender,EventArgs args)
        {
            if(finished)return;
            double s=clock.Elapsed.TotalSeconds;
            if(!armed && s>=.82){
                armed=true;
                try { cue=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.ManualReset,@"Local\Moonlake-Ready-84F3A6"); } catch {}
            }
            if(cue!=null && s>=3.77)cue.Set();
            bool down=Skip();
            if(down&&!held){End("skipped");return;}
            held=down;
            if(s>Reel.Duration+.5){End("failed-timeout",4);return;}
            if(s>=verifyAt){
                verifyAt=s+.42;
                if(!DesktopReady.Accessible()){End("interrupted-locked");return;}
                if(!IsWindowVisible(hwnd)||IsIconic(hwnd)){
                    if(hiddenSince<0)hiddenSince=s;
                    if(s-hiddenSince>.7){End("interrupted-hidden");return;}
                }else hiddenSince=-1;
            }
            if(!verified && reel!=null){
                int idx=OpeningFrame(s);
                if(idx!=frame){
                    frame=idx;
                    cover.Source=reel.Frame(idx);
                    Playback.Advancing();
                }
            }
            if(!started&&!compat){
                if(bad || (s>1.25&&reel!=null))UseReel(bad?"unavailable":"slow-open");
                else if(ready)try{
                    screen.Source=new DrawingImage(new VideoDrawing{Player=player,Rect=new Rect(0,0,2560,1600)});
                    if(s>.04)player.Position=TimeSpan.FromSeconds(s);
                    player.Play();
                    started=true;lastAdvance=s;
                }catch{UseReel("play");}
            }
            if(started&&!compat){
                if(bad)UseReel("media");
                else try{
                    double pos=player.Position.TotalSeconds;
                    if(pos>lastPosition){lastPosition=pos;lastAdvance=s;}
                    if(!verified && s>=nextProbe && (s>=.35||reel==null)){
                        nextProbe=s+.16;
                        if((Math.Abs(pos-s)<.048||reel==null) && HasLight()){
                            verified=true;via="instant-mp4";cover.Visibility=Visibility.Collapsed;
                        }else if(s>1.22)UseReel("unverified");
                    }
                    if(s-lastAdvance>1.05)UseReel("stall");
                }catch{UseReel("read");}
            }
            if(compat&&!finished){
                lastPosition=Math.Max(0,s-offset);
                int idx=OpeningFrame(lastPosition);
                if(verified && idx!=frame){
                    frame=idx;
                    screen.Source=reel.Frame(frame);
                    cover.Visibility=Visibility.Collapsed;
                }
            }
            // The flyer matches across the change of scenery. A long alpha
            // fade would show two balls and duplicate the wing silhouettes.
            double left=Reel.Duration-s;
            if(left<=0.0){End("ended");return;}
            if(left<.18){
                if(!layered){
                    SetWindowLongW(hwnd,-20,GetWindowLongW(hwnd,-20)|0x80000);
                    layered=true;
                }
                SetLayeredWindowAttributes(hwnd,0,Playback.FadeAlpha(left*3.4),2);
            }
        }
        void End(string why,int code=0)
        {
            if(finished)return;
            finished=true;poll.Stop();
            if(cue!=null){cue.Set();cue.Dispose();cue=null;}
            try{if(win!=null && win.IsVisible)win.Close();}catch{}
            try{if(player!=null)player.Close();}catch{}
            if(reel!=null)reel.Dispose();
            Playback.LoginStatus(String.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} via={1} elapsed={2:F3}s position={3:F3}s mp4lit={4} fallbackFrame={5}",why,via,clock.Elapsed.TotalSeconds,lastPosition,verified,frame));
            app.Shutdown(code);
        }
        static bool Skip(){return GetAsyncKeyState(27)<0 || GetAsyncKeyState(32)<0;}
        [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr w);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr w);
        [DllImport("user32.dll")]static extern int GetSystemMetrics(int id);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr w,int index);
        [DllImport("user32.dll")]static extern int SetWindowLongW(IntPtr w,int index,int value);
        [DllImport("user32.dll")]static extern bool SetLayeredWindowAttributes(IntPtr w,uint c,byte alpha,uint flags);
    }
}
