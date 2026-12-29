using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Moonlake
{
    // Activated only by the switch in the dashboard.
    sealed class LoginLink
    {
        readonly string exe, linkPath;
        const string Start="--start";
        internal LoginLink(string executable,string startup)
        {
            if(String.IsNullOrEmpty(startup)) throw new IOException("找不到当前账户的启动文件夹。");
            exe=executable;
            linkPath=Path.Combine(startup,"月夜壁纸 · 登录播放.lnk");
        }
        internal bool Enabled()
        {
            if(!File.Exists(linkPath)) return false;
            var link=(IShellLink)new Shortcut();
            try
            {
                ((IPersistFile)link).Load(linkPath,0);
                var path=new StringBuilder(32768);
                var args=new StringBuilder(256);
                link.GetPath(path,path.Capacity,IntPtr.Zero,4);
                link.GetArguments(args,args.Capacity);
                return String.Equals(path.ToString(),exe,StringComparison.OrdinalIgnoreCase) && args.ToString()==Start;
            }
            finally{Marshal.FinalReleaseComObject(link);}
        }
        internal void Toggle()
        {
            if(Enabled()){File.Delete(linkPath);return;}
            if(File.Exists(linkPath)) throw new IOException("启动目录已有同名快捷方式，已保留原文件。");
            Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
            string tmp=Path.Combine(Path.GetDirectoryName(linkPath),"Moonlake-"+Guid.NewGuid().ToString("N")+".lnk");
            var link=(IShellLink)new Shortcut();
            try
            {
                link.SetPath(exe);
                link.SetArguments(Start);
                link.SetDescription("月夜壁纸 · 登录后自动运行");
                link.SetWorkingDirectory(Path.GetDirectoryName(exe));
                ((IPersistFile)link).Save(tmp,true);
                File.Move(tmp,linkPath);
            }
            finally
            {
                Marshal.FinalReleaseComObject(link);
                if(File.Exists(tmp)) File.Delete(tmp);
            }
        }
        [ComImport,Guid("00021401-0000-0000-C000-000000000046")] class Shortcut {}
        [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLink
        {
            void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int capacity,IntPtr data,int flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder desc,int n);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)]string desc);
            void GetWorkingDirectory([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder path,int n);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)]string path);
            void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder args,int n);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)]string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int cmd);
            void SetShowCmd(int cmd);
            void GetIconLocation([Out,MarshalAs(UnmanagedType.LPWStr)]StringBuilder icon,int n,out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)]string path,int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)]string path,int flags);
            void Resolve(IntPtr hwnd,int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)]string path);
        }
    }
}
