using System;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Moonlake
{
    internal static class ContinuousTrack
    {
        // Each .play.mp4 holds one copy of the frames. Its time index
        // reuses those frames for 12 hours without a stop, seek or reopen.
        internal static string Pick(string clip)
        {
            try
            {
                string current=Match(clip,"Ripple.play.mp4");
                return current!=clip ? current : Match(clip,"NightMail.play.mp4");
            }
            catch {return clip;}
        }
        static string Match(string clip,string file)
        {
            try
            {
                string name=Path.Combine(Path.GetDirectoryName(clip),"版本",file);
                if(!File.Exists(name)||(File.GetAttributes(name)&FileAttributes.ReparsePoint)!=0)return clip;
                using(var stream=File.OpenRead(name))
                using(var read=new BinaryReader(stream))
                {
                    if(stream.Length<52)return clip;
                    stream.Position=stream.Length-52;
                    if(read.ReadUInt32()!=0x34000000 || System.Text.Encoding.ASCII.GetString(read.ReadBytes(12))!="freeMoon60v1")return clip;
                    var length=System.Net.IPAddress.NetworkToHostOrder(read.ReadInt32());
                    if(length<=0||stream.Length<length)return clip;
                    using(var normal=File.OpenRead(clip))
                    {
                        if(normal.Length!=length)return clip;
                        using(var sha=new System.Security.Cryptography.SHA256Cng())
                            foreach(byte b in sha.ComputeHash(normal))if(b!=read.ReadByte())return clip;
                    }
                }
                return name;
            }
            catch {return clip;}
        }
    }
    [ComImport, Guid("A714590A-58AF-430a-85BF-44F5EC838D85"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMovie
    {
        void Play();
        void Pause();
        void Stop();
        void FrameStep();
        void SetPosition(ref Guid type, ref Clock position);
        void GetPosition(ref Guid type, out Clock position);
        void GetDuration(ref Guid type, out Clock duration);
        void SetRate(float rate);
        void GetRate(out float rate);
        void GetSupportedRates(int direction, out float min, out float max);
        void GetState(out int state);
        void Unused01();
        void Unused02();
        void Unused03();
        void Unused04();
        void Unused05();
        void GetVolume(out float volume);
        void SetVolume(float volume);
        void GetBalance(out float balance);
        void SetBalance(float balance);
        void GetMute(out int mute);
        void SetMute(int mute);
        void GetNativeVideoSize(out System.Drawing.Size size, out System.Drawing.Size ar);
        void Unused06();
        void Unused07();
        void Unused08();
        void SetAspectRatioMode(int mode);
        void Unused09();
        void GetVideoWindow(out IntPtr hwnd);
        void UpdateVideo();
        void Unused10();
        void Unused11();
        void Unused12();
        void Unused13();
        void Unused14();
        void Shutdown();
    }

    [StructLayout(LayoutKind.Explicit, Size=24)]
    struct Clock
    {
        [FieldOffset(0)] internal ushort type;
        [FieldOffset(8)] internal long ticks;
    }

    [ComVisible(true), Guid("766C8FFB-5FDB-4fea-A28D-B912996F51BD"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IEvents
    {
        [PreserveSig] void OnMediaPlayerEvent(IntPtr header);
    }

    // One dedicated process owns one native decoder and one desktop child window.
    // --render is only reached via the controller's per-run events.
    [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
    public sealed class Render : NativeWindow, IEvents
    {
        IMovie movie;
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        EventWaitHandle stop, ready;
        MemoryMappedFile timeline;
        MemoryMappedViewAccessor progress;
        Process parent;
        int status, loops, nextVerify, oldPosition, nextSample=-1;
        bool continuous;
        long openedAt=-1, advancedAt;
        bool visible, quitting, test;
        EventWaitHandle cue;
        bool waiting;
        Guid timeUnit = Guid.Empty;

        [DllImport("mfplay.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int MFPCreateMediaPlayer(string url, int start, int options, IEvents callback,
                                               IntPtr hwnd, out IMovie player);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ValidateRect(IntPtr hwnd, IntPtr rect);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int width,int height);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst,int dx,int dy,int w,int h,IntPtr src,int x,int y,uint rop);

        int darkReadings;
        bool readable;
        void CheckOwnSurface(int ms)
        {
            // A single transfer on startup or after a suspected interruption.
            // No recurring GPU readbacks in normal playback. Read only the
            // small illuminated tower patch inside our own video window.
            nextSample=-1;
            IntPtr dc=GetDC(Handle);
            if(dc==IntPtr.Zero)return;
            IntPtr scratch=IntPtr.Zero, bitmap=IntPtr.Zero, old=IntPtr.Zero;
            int count=0, sum=0, hi=0;
            try
            {
                scratch=CreateCompatibleDC(dc);
                if(scratch==IntPtr.Zero)return;
                bitmap=CreateCompatibleBitmap(dc,100,60);
                if(bitmap==IntPtr.Zero)return;
                old=SelectObject(scratch,bitmap);
                int x=GetSystemMetrics(0)*593/1585-50,y=GetSystemMetrics(1)*307/992-30;
                if(old==IntPtr.Zero || !BitBlt(scratch,0,0,100,60,dc,x,y,0x00cc0020))return;
                for(int i=1;i<=9;i++)for(int j=1;j<=5;j++)
                {
                    uint c=GetPixel(scratch,10*i,10*j);
                    if(c==0xffffffff)continue;
                    int l=(int)(((c>>16)&255)+((c>>8)&255)+(c&255))/3;
                    sum+=l;hi=Math.Max(hi,l);count++;
                }
            }
            finally{
                if(old!=IntPtr.Zero)SelectObject(scratch,old);
                if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
                if(scratch!=IntPtr.Zero)DeleteDC(scratch);
                ReleaseDC(Handle,dc);
            }
            // Only trust the native readback on a surface known to support it.
            // No pictures are kept. A bright clock and windows are always present.
            if(diagnostic)Trace("Own video surface at "+ms+" ms, samples "+count+" sum "+sum+" max "+hi);
            if(count<36){darkReadings=0;return;}
            if(hi>=38 && sum>360)readable=true;
            darkReadings=(readable&&hi<=6)?darkReadings+1:0;
            if(darkReadings==1 && movie!=null){movie.UpdateVideo();nextSample=(int)clock.ElapsedMilliseconds+1300;}
            if(darkReadings>=2)End(27);
        }

        static readonly bool diagnostic=Environment.GetEnvironmentVariable("MOONLAKE_DIAGNOSTIC")=="1";
        static void Trace(string text)
        {
            if(diagnostic)
            {
                try{File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Moonlake-render.txt"),DateTime.Now.ToString("HH:mm:ss.fff")+" "+text+Environment.NewLine);}
                catch{}
            }
            Console.WriteLine(text);
        }

        internal static int Run(string path, string run, int owner, bool probe, bool plain=false)
        {
            if (!File.Exists(path)) return 21;
            var r = new Render { test = probe };
            try
            {
                if (!probe)
                {
                    EventWaitHandle sync;
                    if(EventWaitHandle.TryOpenExisting(Policy.Cue,out sync))r.cue=sync;
                    r.stop = EventWaitHandle.OpenExisting(run+"-stop");
                    r.ready = EventWaitHandle.OpenExisting(run+"-ready");
                    r.timeline = MemoryMappedFile.OpenExisting(run+"-position",MemoryMappedFileRights.ReadWrite);
                    r.progress = r.timeline.CreateViewAccessor(0,4);
                    r.parent = Process.GetProcessById(owner);
                    if (r.parent.HasExited || r.stop.WaitOne(0)) return 0;
                }
                var p = new CreateParams { Caption = "月夜壁纸 · 画面", Width = GetSystemMetrics(0),
                    Height = GetSystemMetrics(1), Style = unchecked((int)0x80000000),
                    ExStyle=0x08000080, X=0,Y=0 };
                r.CreateHandle(p);
                string media=plain?path:ContinuousTrack.Pick(path);
                r.continuous=media!=path;
                Trace("Initializing player, continuous="+r.continuous);
                IMovie started;
                int hr=MFPCreateMediaPlayer(media,1,0,r,r.Handle,out started);
                r.movie=started;
                Marshal.ThrowExceptionForHR(hr);
                Trace("Initialized");
                r.timer.Interval = r.cue==null ? 110 : 16;
                r.timer.Tick += r.Tick;
                r.timer.Start();
                Application.Run();
                return r.status;
            }
            catch (Exception ex) { Trace(ex.ToString()); return 23; }
            finally
            {
                r.quitting=true;
                r.timer.Stop();
                if (r.Handle!=IntPtr.Zero && IsWindow(r.Handle)) ShowWindow(r.Handle,0);
                if (r.movie!=null)
                {
                    try { r.movie.Shutdown(); Marshal.FinalReleaseComObject(r.movie); } catch { }
                    r.movie=null;
                }
                if (r.Handle!=IntPtr.Zero && IsWindow(r.Handle)) r.DestroyHandle();
                r.timer.Dispose();
                if(r.cue!=null)r.cue.Dispose();
                if (r.ready!=null) r.ready.Dispose();
                if (r.progress!=null) r.progress.Dispose();
                if (r.timeline!=null) r.timeline.Dispose();
                if (r.stop!=null) r.stop.Dispose();
                if (r.parent!=null) r.parent.Dispose();
            }
        }
        void End(int why)
        {
            if (quitting) return;
            status=why;
            quitting=true;
            Application.ExitThread();
        }
        void Tick(object sender, EventArgs args)
        {
            if (quitting) return;
            try
            {
                int now=(int)clock.ElapsedMilliseconds;
                if (!test)
                {
                    if (stop.WaitOne(0) || parent.HasExited) { End(0);return; }
                    if (visible && now>=nextVerify)
                    {
                        nextVerify=now+3000;
                        if (!IsWindowVisible(Handle)||!DesktopHost.Verify(Handle)) { End(24); return; }
                        Trace("Playing "+oldPosition);
                    }
                }
                if (openedAt<0)
                {
                    if (now>12000) End(23);
                    return;
                }
                if(waiting){
                    if(!cue.WaitOne(0) && now-openedAt<3400)return;
                    waiting=false;
                    movie.Play();
                    advancedAt=now;
                    StateLog.Record("intro-resume");
                }
                Clock pos;
                movie.GetPosition(ref timeUnit,out pos);
                int ms=(int)(pos.ticks/10000);
                if(progress!=null)progress.Write(0,ms);
                if(visible && !test && nextSample<0 && now-advancedAt>=850)nextSample=now+100;
                if(visible && !test && nextSample>=0 && now>=nextSample)
                {
                    CheckOwnSurface(ms);
                    if(quitting)return;
                }
                if (ms!=oldPosition) { oldPosition=ms;advancedAt=now; }
                if (now-advancedAt>(visible?2500:7000)) { End(25);return; }
                if (!visible && ms>=(cue==null?185:100))
                {
                    if (!test)
                    {
                        Trace("Attach "+ms);
                        string why;
                        if(!DesktopHost.Attach(Handle,out why)){ Trace(why);End(22);return; }
                        if (!DesktopHost.Verify(Handle)) { End(24); return; }
                        Trace("Show");
                        ShowWindow(Handle,8);
                        movie.UpdateVideo();
                        if (!IsWindowVisible(Handle)||!DesktopHost.Verify(Handle)) { End(24); return; }
                        Trace("Ready");
                        nextSample=now+900;
                        if(!diagnostic) StateLog.Record(continuous?"continuous-track":"standard-track");
                        ready.Set();
                    }
                    visible=true;timer.Interval=110;
                }
                if (test && (continuous ? ms>32800 : ms>430 && loops>=1)) { Trace("PASS loop at "+ms+" ms"); End(0); }
                if (test && now>70000) End(25);
            }
            catch (Exception ex) { Trace(ex.ToString());End(25); }
        }
        public void OnMediaPlayerEvent(IntPtr header)
        {
            if (quitting) return;
            int code=Marshal.ReadInt32(header);
            int hr=Marshal.ReadInt32(header,4);
            try
            {
                if ((test||diagnostic) && code!=9) Trace("Event "+code+" hr "+hr.ToString("X8")+" at "+clock.ElapsedMilliseconds+" ms");
                if (code==10 || (hr<0 && code!=9)) { End(23);return; }
                if (code==0 && openedAt<0)
                {
                    openedAt=advancedAt=clock.ElapsedMilliseconds;
                    if(cue!=null && !cue.WaitOne(0)){
                        movie.Pause();
                        waiting=true;
                        StateLog.Record("intro-prepared");
                    }
                    System.Drawing.Size size,ar;
                    movie.GetNativeVideoSize(out size, out ar);
                    if(size.Width<2 || size.Height<2) { End(23); return; }
                    if(test) Trace("Native video "+size);
                    try { movie.SetMute(1); } catch { } // Delivered MP4 is silent.
                }
                if (code==11)
                {
                    loops++;
                    var start=new Clock { type=20, ticks=0 };
                    movie.SetPosition(ref timeUnit,ref start);
                    movie.Play();
                }
            }
            catch(Exception ex){ Trace(ex.ToString());End(23); }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg==0x14) { m.Result=(IntPtr)1;return; }
            if (m.Msg==0xF)
            {
                ValidateRect(m.HWnd, IntPtr.Zero);
                if (visible && !quitting && movie!=null && !test)
                {
                    try {movie.UpdateVideo();} catch(COMException){End(24);}
                }
                m.Result=IntPtr.Zero;
                return;
            }
            // Revalidate the existing video surface on display notifications.
            // The controller restarts only for an actual primary size change.
            if (!quitting && m.Msg==0x7E){
                nextVerify=(int)clock.ElapsedMilliseconds+240;
                nextSample=nextVerify+250;
            }
            if (!quitting && (m.Msg==0x10 || m.Msg==0x02)) End(24);
            base.WndProc(ref m);
        }
    }
}
