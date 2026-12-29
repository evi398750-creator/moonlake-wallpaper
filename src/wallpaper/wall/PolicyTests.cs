using System;
using System.Diagnostics;
using System.Threading;

namespace Moonlake
{
    internal static class PolicyTests
    {
        static void Verify(bool ok,string note)
        {
            if(!ok)throw new InvalidOperationException(note);
            Console.WriteLine("PASS "+note);
        }
        static void Main()
        {
            string name=@"Local\Moonlake-PolicyTest-"+Guid.NewGuid().ToString("N");
            bool created;
            var images=new string[] { "Explorer.exe","chrome.exe","POWERPNT.exe","vlc.exe","cs2.exe","RiotClientServices.exe","RiotClientUx.exe","vgc.exe","vgtray.exe","VALORANT-Setup.exe","VALORANT.exe.old" };
            int scans=0;
            bool fail=false;
            var checker=new Policy(delegate {
                scans++;
                if(fail)return (bool?)null;
                return Array.Exists(images,Policy.IsValorant);
            },name);
            Verify(checker.Check(0,false)==Policy.Reason.None,"Normal fullscreen apps, games, launchers, and services ignored");
            Verify(checker.Check(500,false)==Policy.Reason.None && scans==1,"Cached scan while window focus changes");
            images=new string[] { "valorant.EXE","Explorer.exe" };
            Verify(checker.Check(1000,false)==Policy.Reason.Game,"VALORANT startup");
            images=new string[] { "Explorer.exe","VALORANT-Win64-Shipping.exe" };
            Verify(checker.Check(2000,false)==Policy.Reason.Game,"Shipping process regardless of foreground");
            images=new string[] { "chrome.exe","vlc.exe","VaLoRaNt-WIN64-shipping.exe" };
            Verify(checker.Check(3000,false)==Policy.Reason.Game,"Game minimized while a browser or movie is foreground");
            fail=true;
            Verify(checker.Check(4000,false)==Policy.Reason.Game,"No transient resume on an interrupted process snapshot");
            fail=false;
            Verify(checker.Check(5000,true)==Policy.Reason.Locked,"Lock preempts game");
            Verify(checker.Check(5500,false)==Policy.Reason.Game,"Unlock while game open");
            images=new string[] { "RiotClientServices.exe","vgtray.exe","vgc.exe" };
            Verify(checker.Check(6500,false)==Policy.Reason.None,"Resume on exit while Riot client/services stay open");
            using(var unrelated=new Mutex(false,name+"-setup",out created))
            {
                Verify(checker.Check(7000,false)==Policy.Reason.None,"Settings window ignored");
                using(var intro=new Mutex(true,name,out created))
                {
                    Verify(created,"No stale mutex");
                    try
                    {
                        bool detected=true;
                        for(int i=0;i<2000;i++)detected&=checker.Check(7500+i,false)==Policy.Reason.Intro;
                        Verify(detected,"Login video overrides wallpaper");
                    }
                    finally{intro.ReleaseMutex();}
                    Verify(checker.Check(9600,false)==Policy.Reason.Intro,"Intro ownership not required");
                }
                Verify(checker.Check(10000,false)==Policy.Reason.None,"Resume after login video without leaking mutex");
            }
            using(var self=Process.GetCurrentProcess())
            {
                string image=self.ProcessName+".exe";
                Verify(Policy.FindProcess(delegate(string s){return String.Equals(s,image,StringComparison.OrdinalIgnoreCase);})==true,"Process snapshot finds this executable in its own session");
                var sw=Stopwatch.StartNew();
                bool absent=true;
                for(int i=0;i<20;i++)absent&=Policy.FindProcess(delegate(string s){return s==name;})==false;
                sw.Stop();
                Verify(absent,"Full process snapshots finish correctly for missing image");
                Console.WriteLine("Mean full snapshot {0:F2} ms",sw.Elapsed.TotalMilliseconds/20);
            }
        }
    }
}
