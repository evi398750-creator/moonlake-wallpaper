using System;
using System.IO;
using System.IO.MemoryMappedFiles;

namespace Moonlake
{
    static class RecoveryTests
    {
        static void Check(bool ok,string label)
        {
            if(!ok)throw new InvalidOperationException(label);
            Console.WriteLine("PASS "+label);
        }
        static void Main()
        {
            string temp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"clip-"+Guid.NewGuid().ToString("N"));
            string editions=Path.Combine(temp,"版本");
            string clip=Path.Combine(temp,"Moonlake.mp4");
            string track=Path.Combine(editions,"NightMail.play.mp4");
            Directory.CreateDirectory(editions);
            try
            {
                File.WriteAllBytes(clip,new byte[]{2,4,6,8});
                Check(ContinuousTrack.Pick(clip)==clip,"No index uses normal clip");
                File.WriteAllBytes(track,new byte[15]);
                Check(ContinuousTrack.Pick(clip)==clip,"Incomplete index uses normal clip");
                using(var b=new BinaryWriter(File.Create(track)))
                using(var sha=new System.Security.Cryptography.SHA256Cng())
                {
                    b.Write(0x34000000);
                    b.Write(System.Text.Encoding.ASCII.GetBytes("freeMoon60v1"));
                    b.Write(0x04000000);
                    b.Write(sha.ComputeHash(File.ReadAllBytes(clip)));
                }
                Check(ContinuousTrack.Pick(clip)==track,"Use matching continuous index");
                File.WriteAllBytes(clip,new byte[]{1,3,5,7});
                Check(ContinuousTrack.Pick(clip)==clip,"Index must belong to selected wallpaper");
            }
            finally
            {
                File.Delete(clip);
                File.Delete(track);
                Directory.Delete(editions);
                Directory.Delete(temp);
            }
            var size=new System.Drawing.Size(2560,1600);
            Check(!PlaybackHealth.ScreenChanged(size,size),"same resolution preserves playback");
            Check(!PlaybackHealth.ScreenChanged(size,System.Drawing.Size.Empty),"transient missing screen ignored");
            Check(PlaybackHealth.ScreenChanged(size,new System.Drawing.Size(1920,1080)),"resize reconnects player");
            var h=new PlaybackHealth();
            h.Start(0);
            Check(!h.Stalled(1500,100),"Initial decoder progress");
            Check(!h.Stalled(17300,15999)&&!h.Stalled(17800,487),"Wraparound counts as progress");
            Check(!h.Stalled(24750,487)&&h.Stalled(24900,487),"Recover if decoder no longer advances");
            h.Start(25000);
            Check(!h.Stalled(25500,487),"Relaunch resets stale samples");
            bool ok=true;
            foreach(int r in new int[]{0,5,22,23,24,25,26,-1073741819})
                ok &= PlaybackHealth.ShouldRetry(true,false,r);
            Check(ok,"Retry transient and unexpected renderer exits");
            Check(!PlaybackHealth.ShouldRetry(false,false,25)&&!PlaybackHealth.ShouldRetry(true,true,22),
                "Do not restart on manual stop or exit");
            Check(!PlaybackHealth.ShouldRetry(true,false,21),"Missing file stops retries");
            for(int i=1;i<=10000;i++)
                ok &= PlaybackHealth.Delay(i)>=1500 && PlaybackHealth.Delay(i)<=60000;
            Check(ok&&PlaybackHealth.Delay(2)==3000&&PlaybackHealth.Delay(8)==60000,"Capped backoff");
            string id="Moonlake-Simulation-"+Guid.NewGuid().ToString("N");
            string key=@"Local\"+id;
            Check(Controller.Status(key,true)==-1&&Controller.Status(key,false)==1,"No player");
            using(var map=MemoryMappedFile.CreateNew(key+"-status",8))
            using(var v=map.CreateViewAccessor())
            {
                v.Write(0,0);
                v.Write(4,14239);
                Check(Controller.Status(key,true)==14239&&Controller.Status(key,false)==0,"Millisecond position and status");
                v.Write(0,3);
                Check(Controller.Status(key,true)==-1&&Controller.Status(key,false)==3,"No stale time while paused");
                v.Write(0,2);
                Check(Controller.Status(key,true)==-1&&Controller.Status(key,false)==2,"No stale time while stopped");
            }
            string log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,id+".log");
            try
            {
                for(int i=0;i<30;i++)StateLog.Write(log,"event-"+i);
                string[] lines=File.ReadAllLines(log);
                Check(lines.Length==24&&lines[0].EndsWith("event-6")&&lines[23].EndsWith("event-29"),"Event history capped at 24 lines");
            }finally{if(File.Exists(log))File.Delete(log);}
        }
    }
}
