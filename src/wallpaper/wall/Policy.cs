using System;
using System.Runtime.InteropServices;

namespace Moonlake
{
    // Window size, focus, notification modes, and graphics APIs are deliberately
    // irrelevant. A running game still counts when minimized or behind another app.
    internal sealed class Policy
    {
        internal enum Reason { None, Locked, Game, Intro }
        const string IntroMutex=@"Local\LumosIntro-Play-84F3A6";
        internal const string Cue=@"Local\Moonlake-Ready-84F3A6";
        readonly Func<bool?> scan;
        readonly string introName;
        long nextScan;
        bool playing;

        internal Policy():this(delegate { return FindProcess(IsValorant); }, IntroMutex){}
        internal Policy(Func<bool?> scanGame,string intro)
        {
            scan=scanGame;
            introName=intro;
        }
        internal static bool IsValorant(string image)
        {
            return String.Equals(image,"VALORANT-Win64-Shipping.exe",StringComparison.OrdinalIgnoreCase) ||
                   String.Equals(image,"VALORANT.exe",StringComparison.OrdinalIgnoreCase);
        }

        internal Reason Check(long now,bool locked)
        {
            if(locked) return Reason.Locked;
            const uint Synchronize=0x00100000;
            IntPtr intro=OpenMutexW(Synchronize,false,introName);
            if(intro!=IntPtr.Zero)
            {
                CloseHandle(intro);
                System.Threading.EventWaitHandle ready;
                if(introName!=IntroMutex || !System.Threading.EventWaitHandle.TryOpenExisting(Cue,out ready))
                    return Reason.Intro;
                ready.Dispose();
            }
            if(now>=nextScan)
            {
                // Reuse the most recent good result if a snapshot is interrupted.
                playing=scan() ?? playing;
                nextScan=now+1000;
            }
            return playing ? Reason.Game : Reason.None;
        }

        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ProcessEntry
        {
            public uint Size,Usage,Id;
            public UIntPtr DefaultHeap;
            public uint ModuleId,ThreadCount,Parent;
            public int BasePriority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string Image;
        }

        // The only opened handle is a temporary read-only process list snapshot.
        // Never open the game, its launcher, or anti-cheat software.
        internal static bool? FindProcess(Predicate<string> matches)
        {
            const uint Processes=2;
            const int NoMoreFiles=18;
            uint session;
            if(!ProcessIdToSessionId(GetCurrentProcessId(),out session))return null;
            IntPtr snapshot=CreateToolhelp32Snapshot(Processes,0);
            if(snapshot==new IntPtr(-1))return null;
            try
            {
                var row=new ProcessEntry { Size=(uint)Marshal.SizeOf(typeof(ProcessEntry)) };
                bool present=Process32FirstW(snapshot,ref row);
                while(present)
                {
                    if(matches(row.Image))
                    {
                        uint gameSession;
                        if(ProcessIdToSessionId(row.Id,out gameSession) && gameSession==session)return true;
                    }
                    present=Process32NextW(snapshot,ref row);
                }
                if(Marshal.GetLastWin32Error()!=NoMoreFiles)return null;
                return false;
            }
            finally { CloseHandle(snapshot); }
        }

        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern IntPtr OpenMutexW(uint access,bool inherit,string name);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] static extern uint GetCurrentProcessId();
        [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(uint id,out uint session);
        [DllImport("kernel32.dll")] static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint pid);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
        static extern bool Process32FirstW(IntPtr snapshot,ref ProcessEntry row);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true,ExactSpelling=true)]
        static extern bool Process32NextW(IntPtr snapshot,ref ProcessEntry row);
    }
}
