using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Drawing;
using System.Reflection;
using System.IO.MemoryMappedFiles;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("月夜壁纸")]
[assembly: AssemblyDescription("月夜壁纸 · Windows 桌面播放器")]
[assembly: AssemblyProduct("月夜壁纸")]
[assembly: AssemblyVersion("1.4.2.0")]

namespace Moonlake
{
    // Keep only event names, times, error codes and delays. Never collect
    // process names, window titles, paths, screenshots or exception messages.
    internal static class StateLog
    {
        static readonly object sync = new object();
        internal static void Record(string note)
        {
            try
            {
                lock(sync)
                {
                    string home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                    if (String.IsNullOrEmpty(home)) return;
                    string dir=Path.Combine(home,"MoonlakeWallpaper");
                    Directory.CreateDirectory(dir);
                    if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0) return;
                    string file=Path.Combine(dir,"last-state.log");
                    if(File.Exists(file)&&(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)return;
                    Write(file,note);
                }
            } catch {} // Diagnostics are optional, even on a read-only profile.
        }
        internal static void Write(string file,string note)
        {
            var lines=new Queue<string>();
            if(File.Exists(file)&&new FileInfo(file).Length<=8192)
            {
                foreach(string line in File.ReadAllLines(file))
                {
                    if(line.Length>200)continue;
                    lines.Enqueue(line);
                    if(lines.Count>23)lines.Dequeue();
                }
            }
            lines.Enqueue(DateTimeOffset.Now.ToString("o")+" "+note);
            string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(temp,lines.ToArray());
                if(File.Exists(file)) File.Replace(temp,file,null);
                else File.Move(temp,file);
            }
            finally {if(File.Exists(temp))File.Delete(temp);}
        }
    }

    internal sealed class PlaybackHealth
    {
        long advanced;
        int last;
        internal void Start(long now){advanced=now;last=-1;}
        internal bool Stalled(long now,int pos)
        {
            if(pos>=0 && pos!=last){advanced=now;last=pos;}
            return now-advanced>7000;
        }
        internal static bool ScreenChanged(Size before,Size now)
        {
            return now.Width>0 && now.Height>0 && before!=now;
        }
        internal static int Delay(int failures)
        {
            return Math.Min(60000,1500<<Math.Min(6,Math.Max(0,failures-1)));
        }
        internal static bool ShouldRetry(bool enabled,bool exiting,int code)
        {
            return enabled && !exiting && code!=21;
        }
    }

    internal sealed class Controller : ApplicationContext
    {
        const string Name=@"Local\Moonlake-93F440D5";
        static readonly string[] commands={"--exit","--stop","--start","--show"};
        static readonly string Exe=Assembly.GetExecutingAssembly().Location;
        static readonly string Folder=Path.GetDirectoryName(Exe);
        static readonly string Movie=Path.Combine(Folder,"Moonlake.mp4");
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer();
        readonly EventWaitHandle[] requests=new EventWaitHandle[commands.Length];
        readonly Process self=Process.GetCurrentProcess();
        readonly bool cycle;
        readonly NotifyIcon tray;
        readonly ContextMenuStrip menu;
        readonly ToolStripItem toggle;
        readonly MemoryMappedFile mapping;
        readonly MemoryMappedViewAccessor status;
        MemoryMappedFile timeline;
        MemoryMappedViewAccessor progress;
        readonly PlaybackHealth health=new PlaybackHealth();
        readonly LoginLink login;
        readonly Policy policy=new Policy();
        Dashboard dashboard;
        Process child;
        EventWaitHandle stop,ready;
        string state="", help="";
        bool enabled,exiting,auto,disposed;
        volatile bool locked;
        int resetRequested;
        long lastTick;
        Size renderSize;
        long startAfter,launched;
        int failures,result;
        bool simplePlayback;
        bool testedPlay,testedPause,testedResume;
        public int Result { get { return result; } }
        const int Playing=0, Absent=1, Stopped=2, Blocked=3, Starting=4;
        internal static int Status(string name,bool position)
        {
            try
            {
                using(var f=MemoryMappedFile.OpenExisting(name+"-status",MemoryMappedFileRights.Read))
                using(var v=f.CreateViewAccessor(0,position?8:4,MemoryMappedFileAccess.Read))
                {
                    int state=v.ReadInt32(0);
                    return !position ? state : (state==Playing?v.ReadInt32(4):-1);
                }
            }
            catch(FileNotFoundException){return position ? -1 : Absent;}
            catch(IOException){if(position)return -1;throw;}
        }
        [STAThread]
        public static int Main(string[] args)
        {
            string command=args.Length==0?"--show":args[0];
            bool owns=false;
            try
            {
                if(command=="--status"||command=="--position") return Status(Name,command=="--position");
                if(command=="--probe" || command=="--render")
                {
                    Application.OleRequired();
                    if(command=="--probe") return Render.Run(Movie,"",0,true);
                    Guid token; int pid;
                    if((args.Length!=3 && (args.Length!=4||args[3]!="--plain")) || !Guid.TryParseExact(args[1],"N",out token) || !Int32.TryParse(args[2],out pid)) return 8;
                    return Render.Run(Movie,Name+"-"+token.ToString("N"),pid,false,args.Length==4);
                }
                bool cycle=command=="--test-cycle";
                if(args.Length>1 || (!cycle && Array.IndexOf(commands,command)<0)) return 8;
                bool first;
                using(var mutex=new Mutex(true,Name+"-instance",out first))
                {
                    if(!first)
                    {
                        if(cycle) return 9;
                        for(int i=0;i<15;i++)
                        {
                            try{using(var commandEvent=EventWaitHandle.OpenExisting(Name+command)){commandEvent.Set();return 0;}}
                            catch(WaitHandleCannotBeOpenedException){Thread.Sleep(65);}
                        }
                        return 7;
                    }
                    if(command=="--exit"||command=="--stop") return 0;
                    owns=!cycle;
                    if(owns) StateLog.Record(command=="--start"?"start":"open-panel");
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using(var app=new Controller(command,cycle))
                    {
                        Application.Run(app);
                        if(!app.exiting && !cycle)StateLog.Record("message-loop-ended");
                        return app.Result;
                    }
                }
            }
            catch(Exception e)
            {
                if(owns)StateLog.Record("controller-error "+e.GetType().Name+" code="+e.HResult);
                if(command=="--show") MessageBox.Show(e.Message,"月夜壁纸",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                Console.Error.WriteLine(e);return 6;
            }
        }
        Controller(string command,bool test)
        {
            cycle=test;
            if(test) File.WriteAllText(Path.Combine(Folder,"Moonlake-test.txt"),"Moonlake desktop cycle"+Environment.NewLine);
            for(int i=0;i<commands.Length;i++) requests[i]=new EventWaitHandle(false,EventResetMode.AutoReset,Name+commands[i]);
            mapping=MemoryMappedFile.CreateNew(Name+"-status",8);
            status=mapping.CreateViewAccessor(0,8);
            status.Write(0,Starting);
            status.Write(4,-1);
            login=new LoginLink(Exe,Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            try{auto=login.Enabled();}catch{}
            menu=new ContextMenuStrip();
            menu.Items.Add("打开月夜壁纸",null,delegate{ Open(); });
            toggle=menu.Items.Add("启用壁纸",null,delegate{ Toggle(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("完全退出",null,delegate{ Quit(); });
            tray=new NotifyIcon{Icon=Icon.ExtractAssociatedIcon(Exe),Text="月夜壁纸",ContextMenuStrip=menu,Visible=!test};
            tray.MouseClick+=delegate(object sender,MouseEventArgs button){if(button.Button==MouseButtons.Left) Open();};
            SystemEvents.SessionSwitch+=Session;
            SystemEvents.PowerModeChanged+=OnPower;
            SystemEvents.DisplaySettingsChanged+=OnDisplay;
            poll.Interval=test?250:500;
            poll.Tick+=Tick;
            if(command=="--show"){ Enable(false); Open(); }
            else Enable(true);
            poll.Start();
        }
        void OnPower(object sender,PowerModeChangedEventArgs e)
        {
            if(e.Mode==PowerModes.Suspend||e.Mode==PowerModes.Resume)
                Interlocked.Exchange(ref resetRequested,1);
        }
        void OnDisplay(object sender, EventArgs e){Interlocked.Exchange(ref resetRequested,1);}
        void Session(object sender,SessionSwitchEventArgs evt)
        {
            if(evt.Reason==SessionSwitchReason.SessionLock)locked=true;
            if(evt.Reason==SessionSwitchReason.SessionUnlock){
                locked=false;Interlocked.Exchange(ref resetRequested,1);
            }
        }
        void Open()
        {
            if(dashboard==null)
            {
                dashboard=new Dashboard(Toggle,Quit,ToggleLogin);
                dashboard.FormClosed+=delegate
                {
                    dashboard=null;
                    if(!enabled&&!exiting) Quit("inactive-panel-closed");
                };
                Refresh();
                dashboard.Show();
            }
            if(dashboard.WindowState==FormWindowState.Minimized) dashboard.WindowState=FormWindowState.Normal;
            dashboard.Activate();
        }
        void ToggleLogin()
        {
            try
            {
                if(!login.Enabled()&&!File.Exists(Movie)) throw new IOException("请将 Moonlake.mp4 与程序放在同一个文件夹。");
                login.Toggle();
                auto=login.Enabled();
                Refresh();
            }
            catch(Exception ex) { MessageBox.Show(dashboard,ex.Message,"月夜壁纸"); }
        }
        void Refresh()
        {
            tray.Text="月夜壁纸 · "+state;
            toggle.Text=enabled?"停止壁纸":"启用壁纸";
            if(dashboard!=null)dashboard.RefreshState(enabled,auto,state,help);
        }
        void ShowState(int code,string text,string tip)
        {
            if(state==text && help==tip) return;
            status.Write(0,code);
            state=text;help=tip;
            Refresh();
        }
        void Toggle(){Enable(!enabled);}
        void Enable(bool play)
        {
            enabled=play;
            simplePlayback=false;
            failures=0;startAfter=0;
            if(enabled) EvaluateSafe();
            else
            {
                Release();
                if(!cycle)StateLog.Record("stopped");
                ShowState(Stopped,"未启用","停止播放后，桌面保留所选壁纸的静态画面。");
            }
        }
        void Quit(){Quit("user-exit");}
        void Quit(string reason)
        {
            if(exiting)return;
            exiting=true;
            if(!cycle)StateLog.Record(reason);
            poll.Stop();
            Release();
            tray.Visible=false;
            if(dashboard!=null) dashboard.Close();
            ExitThread();
        }
        void Launch()
        {
            if(!File.Exists(Movie)){Fail(21);return;}
            string id=Guid.NewGuid().ToString("N");
            string n=Name+"-"+id;
            renderSize=SystemInformation.PrimaryMonitorSize;
            launched=clock.ElapsedMilliseconds;
            health.Start(launched);
            try
            {
                stop=new EventWaitHandle(false,EventResetMode.ManualReset,n+"-stop");
                ready=new EventWaitHandle(false,EventResetMode.ManualReset,n+"-ready");
                timeline=MemoryMappedFile.CreateNew(n+"-position",4);
                progress=timeline.CreateViewAccessor(0,4);
                progress.Write(0,-1);
                var info=new ProcessStartInfo(Exe,"--render "+id+" "+self.Id+(simplePlayback?" --plain":"")){
                    WorkingDirectory=Folder,UseShellExecute=false,CreateNoWindow=true};
                if(cycle)info.EnvironmentVariables["MOONLAKE_DIAGNOSTIC"]="1";
                child=Process.Start(info);
                ShowState(Starting,"正在启动","正在准备桌面画面。请稍候。");
            }
            catch {Retry(23);}
        }
        void Release()
        {
            if(stop!=null)stop.Set();
            if(child!=null)
            {
                try
                {
                    if(!child.HasExited && !child.WaitForExit(1050))
                    {
                        // Only terminate this exact, unresponsive renderer.
                        child.Kill();
                        child.WaitForExit(350);
                    }
                }
                catch(InvalidOperationException){}
                catch(System.ComponentModel.Win32Exception){}
                child.Dispose();child=null;
            }
            if(stop!=null) {stop.Dispose();stop=null;}
            if(ready!=null) {ready.Dispose();ready=null;}
            if(progress!=null){progress.Dispose();progress=null;}
            if(timeline!=null){timeline.Dispose();timeline=null;}
            status.Write(4,-1);
        }
        void Retry(int code)
        {
            Release();
            if(code==23 || code==25 || code==27) simplePlayback=true;
            if(!PlaybackHealth.ShouldRetry(enabled,exiting,code))
            {
                if(enabled&&!exiting)Fail(code);
                return;
            }
            failures=Math.Min(7,failures+1);
            int delay=PlaybackHealth.Delay(failures);
            startAfter=clock.ElapsedMilliseconds+delay;
            if(!cycle)StateLog.Record("renderer-error code="+code+" retry-ms="+delay);
            ShowState(Starting,"等待恢复","正在重新连接桌面播放器，请稍候。");
        }
        void Fail(int code)
        {
            enabled=false;
            if(!cycle)StateLog.Record("failed code="+code);
            if(code==21)ShowState(code,"缺少壁纸视频","请将 Moonlake.mp4 与程序放在同一个文件夹。");
            else if(code==22||code==24)ShowState(code,"无法连接桌面","请确认 Windows 桌面已就绪，再次点击启用壁纸。");
            else ShowState(code<5?5:code,"视频播放失败","请检查 Moonlake.mp4 和 Windows 媒体功能，再试一次。");
            if(!cycle && dashboard==null)tray.ShowBalloonTip(4500,state,help,ToolTipIcon.Warning);
        }
        void EvaluateSafe()
        {
            if(!enabled||exiting)return;
            try {Evaluate();}
            catch(Exception e)
            {
                if(!cycle)StateLog.Record("check-error "+e.GetType().Name+" code="+e.HResult);
                Retry(26);
            }
        }
        void Evaluate()
        {
            long ms=clock.ElapsedMilliseconds;
            bool wake=Interlocked.Exchange(ref resetRequested,0)!=0 || (lastTick>0&&ms-lastTick>4500);
            lastTick=ms;
            Policy.Reason blocked=cycle?(ms>=3950 && ms<6950 ? Policy.Reason.Game : Policy.Reason.None):
                policy.Check(ms,locked);
            if(blocked!=Policy.Reason.None)
            {
                if(!cycle&&status.ReadInt32(0)!=Blocked)StateLog.Record("paused "+blocked);
                Release();
                startAfter=blocked==Policy.Reason.Game ? ms+1650 : ms;
                if(blocked==Policy.Reason.Game)
                    ShowState(Blocked,"无畏契约 · 已暂停","已释放视频占用。退出《无畏契约》后自动恢复，切换窗口时保持暂停。");
                else if(blocked==Policy.Reason.Intro)
                    ShowState(Blocked,"登录动画 · 已暂停","登录动画结束后，壁纸会自动恢复。");
                else ShowState(Blocked,"锁屏 · 已暂停","解锁后，壁纸会自动恢复。");
                return;
            }
            if(wake && !cycle && child!=null && PlaybackHealth.ScreenChanged(renderSize,SystemInformation.PrimaryMonitorSize))
            {
                Release();
                failures=0;
                startAfter=ms+250;
                StateLog.Record("resolution-change reconnect");
                ShowState(Starting,"恢复画面","正在重新连接显示器。");
                return;
            }
            if(child!=null)
            {
                if(child.HasExited){Retry(child.ExitCode);return;}
                if(!ready.WaitOne(0))
                {
                    if(ms-launched>15000)Retry(25);
                    return;
                }
                int pos=progress.ReadInt32(0);
                if(health.Stalled(ms,pos)){Retry(25);return;}
                if(ms-launched>30000)failures=0;
                if(!cycle&&status.ReadInt32(0)!=Playing)StateLog.Record("playing");
                status.Write(4,pos>=0 ? pos%16000 : -1);
                ShowState(Playing,"正在播放","关闭窗口后，仍可从任务栏托盘管理壁纸。");
            }
            else if(ms>=startAfter)Launch();
        }
        void TestLog()
        {
            self.Refresh();
            long ms=clock.ElapsedMilliseconds;
            string line=String.Format("{0,5}ms  {1}  {2} pid={3} {4:F1}MiB",ms,state,self.ProcessName,self.Id,self.WorkingSet64/1048576.0);
            if(child!=null&&!child.HasExited)
            {
                child.Refresh();
                try{line+=String.Format("  renderer {0} pid={1} {2:F1}MiB",child.ProcessName,child.Id,child.WorkingSet64/1048576.0);}
                catch(InvalidOperationException){}
            }
            else line+="  renderer=none";
            if(ms<3950 && status.ReadInt32(0)==Playing)testedPlay=true;
            if(ms>=3950 && ms<6950 && child==null && status.ReadInt32(0)==Blocked)testedPause=true;
            if(ms>=6950 && testedPause && status.ReadInt32(0)==Playing)testedResume=true;
            if(ms>=11850)
            {
                Release();
                result=testedPlay&&testedPause&&testedResume?0:10;
                line+=Environment.NewLine+"Final release, result "+result;
            }
            File.AppendAllText(Path.Combine(Folder,"Moonlake-test.txt"),line+Environment.NewLine);
            if(ms>=11850) Quit();
        }
        void Tick(object sender,EventArgs args)
        {
            if(exiting)return;
            if(requests[0].WaitOne(0)){ Quit("command-exit");return; }
            if(requests[1].WaitOne(0)) Enable(false);
            if(requests[2].WaitOne(0)&&!enabled)Enable(true);
            if(requests[3].WaitOne(0))Open();
            if(enabled) EvaluateSafe();
            if(cycle)TestLog();
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing&&!disposed)
            {
                disposed=true;
                SystemEvents.SessionSwitch-=Session;
                SystemEvents.PowerModeChanged-=OnPower;
                SystemEvents.DisplaySettingsChanged-=OnDisplay;
                Release();poll.Dispose();tray.Dispose();menu.Dispose();
                status.Dispose();mapping.Dispose();
                foreach(var e in requests)e.Dispose();
                self.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
