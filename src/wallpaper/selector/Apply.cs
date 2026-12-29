using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace LakePicker {
    internal interface IHost {
        int Tell(string command);
        void SetImage(string path);
    }
    internal sealed class Wallpaper : IHost {
        readonly string app;
        internal Wallpaper(string folder){app = Path.Combine(folder, "月夜壁纸.exe");}
        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",CharSet=CharSet.Unicode, SetLastError=true)]
        static extern bool Set(int action,int count,string value,int flags);
        public void SetImage(string path){
            if (!Set(20,0,path,3))throw new IOException("Windows 未能应用静态背景。");
        }
        public int Tell(string cmd){
            if (!File.Exists(app)) throw new IOException("找不到同目录的月夜壁纸.exe。");
            using(var p=Process.Start(new ProcessStartInfo(app,cmd){
                WorkingDirectory=Path.GetDirectoryName(app), UseShellExecute=false,CreateNoWindow=true
            })){
                if (cmd=="--start")return 0; // A new tray process may remain running.
                if (!p.WaitForExit(4500)) throw new IOException("壁纸程序暂时没有响应。");
                return p.ExitCode;
            }
        }
    }
    internal sealed class Pick {
        internal readonly string Still,Video,Label,Note;
        internal Pick(string dir,string key,string label,string note){
            string file=Path.Combine(dir,"版本",key);
            Still=file+".jpg";Video=file+".mp4";Label=label;Note=note;
        }
        internal bool Valid {
            get {return File.Exists(Still)&&File.Exists(Video)&&new FileInfo(Still).Length>0&&new FileInfo(Video).Length>0;}
        }
    }
    internal static class Switch {
        static int Await(IHost host,bool play) {
            var watch=Stopwatch.StartNew();
            do{
                Thread.Sleep(190);
                int state=host.Tell("--status");
                if(play?(state==0||state==3):(state==1||state==2))return state;
                if(state>=5 && play && watch.ElapsedMilliseconds>2000)break;
            }while(watch.ElapsedMilliseconds<(play?19500:5500));
            throw new IOException(play?"壁纸播放器启动失败。":"未能停止上一段播放。");
        }
        static void Remove(string p){try{if(File.Exists(p))File.Delete(p);}catch(IOException){}catch(UnauthorizedAccessException){}}
        internal static int Apply(string dir,Pick item,IHost host) {
            if(!item.Valid)throw new IOException("没有找到所选版本的完整素材。");
            string still=Path.Combine(dir,"Moonlake.jpg"),vid=Path.Combine(dir,"Moonlake.mp4");
            foreach(string p in new[]{vid,still,item.Video,item.Still,Path.GetDirectoryName(item.Video)}){
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new IOException("为保护原文件，不能替换链接路径。");
            }
            string tmp=Path.Combine(dir,".switch-"+Guid.NewGuid().ToString("N"));
            string vs=tmp+".mp4",ss=tmp+".jpg",vb=tmp+"-old.mp4",sb=tmp+"-old.jpg";
            bool staged=false,swappedV=false,swappedS=false,attempted=false,started=false,done=false;
            int before=host.Tell("--status");
            try {
                File.Copy(item.Video,vs);File.Copy(item.Still,ss);
                if(host.Tell("--stop")!=0)throw new IOException("无法发送停止请求。");
                staged=true;Await(host,false);
                File.Replace(vs,vid,vb);swappedV=true;
                File.Replace(ss,still,sb);swappedS=true;
                attempted=true;host.SetImage(still);
                host.Tell("--start");started=true;
                int status=Await(host,true);done=true;return status;
            }
            catch(Exception error){
                try {
                    if(started){host.Tell("--stop");Await(host,false);}
                    if(swappedS)File.Replace(sb,still,null);
                    if(swappedV)File.Replace(vb,vid,null);
                    if(attempted)host.SetImage(still);
                } catch(Exception restore){
                    throw new IOException("无法完成恢复，请保留本目录的 .switch 备份。"+restore.Message,error);
                }
                finally { if(staged&&(before==0||before==3||before==4))host.Tell("--start"); }
                throw;
            }
            finally {
                Remove(vs);Remove(ss);
                if(done){Remove(vb);Remove(sb);}
            }
        }
    }
}
