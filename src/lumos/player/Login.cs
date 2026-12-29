using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Xml;

namespace Lumos
{
    interface ILoginTask
    {
        // 0 absent, 1 normal, 2 reused copies, -1 conflict, -2 unavailable.
        int Inspect();
        bool Create(bool owns);
        void Remove();
        int Failure { get; }
    }

    // Task Scheduler 2.0. Registration is CREATE only. Existing, unrelated
    // tasks and other users' settings can never be replaced.
    sealed class LoginTask : ILoginTask
    {
        const string NS = "http://schemas.microsoft.com/windows/2004/02/mit/task";
        const string Owned = "魔法开场 · 当前用户登录时播放一次 (LumosIntro/84F3A6)";
        const string Reused = "魔法开场 · 登录时播放已有副本 (LumosIntro/84F3A6)";
        readonly string sid, account, file, folder;
        string Name { get { return "LumosIntro-84F3A6-" + sid; } }
        public int Failure { get; private set; }

        internal LoginTask(string player)
        {
            file = player;
            folder = Path.GetDirectoryName(file);
            using (var user = WindowsIdentity.GetCurrent()) { sid = user.User.Value; account = user.Name; }
        }

        // The test constructor never connects to the local scheduler.
        internal LoginTask(string player, string user, string label)
        {
            file = player; folder = Path.GetDirectoryName(file); sid = user; account = label;
        }

        internal string Definition(bool owns)
        {
            return @"<Task version=""1.2"" xmlns=""" + NS + @""">
              <RegistrationInfo><Description>" + (owns ? Owned : Reused) + @"</Description></RegistrationInfo>
              <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + sid + @"</UserId></LogonTrigger></Triggers>
              <Principals><Principal id=""LocalUser"">
                <UserId>" + sid + @"</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel>
              </Principal></Principals>
              <Settings>
                <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
                <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
                <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
                <StartWhenAvailable>false</StartWhenAvailable>
                <AllowStartOnDemand>true</AllowStartOnDemand>
                <Enabled>true</Enabled><Hidden>false</Hidden>
                <ExecutionTimeLimit>PT3M</ExecutionTimeLimit><Priority>5</Priority>
              </Settings>
              <Actions Context=""LocalUser""><Exec><Command>" + SecurityElement.Escape(file) +
              "</Command><Arguments>" + Login.PlaySwitch + "</Arguments><WorkingDirectory>" +
              SecurityElement.Escape(folder) + "</WorkingDirectory></Exec></Actions></Task>";
        }

        bool IsUser(string id)
        {
            return id == sid || string.Equals(id, account, StringComparison.OrdinalIgnoreCase);
        }

        internal int Check(string xml)
        {
            var doc = new XmlDocument { XmlResolver = null };
            doc.LoadXml(xml);
            var manager = new XmlNamespaceManager(doc.NameTable);
            manager.AddNamespace("s", NS);
            Func<string,string> read = delegate(string xpath) {
                var n = doc.SelectSingleNode("/s:Task/s:" + xpath, manager);
                return n == null ? "" : n.InnerText;
            };
            string description = read("RegistrationInfo/s:Description");
            string level = read("Principals/s:Principal/s:RunLevel");
            if ((description != Owned && description != Reused) ||
                !IsUser(read("Principals/s:Principal/s:UserId")) ||
                !IsUser(read("Triggers/s:LogonTrigger/s:UserId")) ||
                (level != "" && level != "LeastPrivilege") ||
                doc.SelectNodes("/s:Task/s:Triggers/*", manager).Count != 1 ||
                doc.SelectNodes("/s:Task/s:Actions/*", manager).Count != 1 ||
                !string.Equals(read("Actions/s:Exec/s:Command"), file, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(read("Actions/s:Exec/s:WorkingDirectory"), folder, StringComparison.OrdinalIgnoreCase) ||
                read("Actions/s:Exec/s:Arguments") != Login.PlaySwitch) return -1;
            return description == Owned ? 1 : 2;
        }

        static dynamic Root()
        {
            dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            service.Connect();
            return service.GetFolder(@"\");
        }

        public int Inspect()
        {
            try
            {
                dynamic task = Root().GetTask(Name);
                return Check((string)task.Xml);
            }
            catch (Exception ex)
            {
                int code = Marshal.GetHRForException(ex);
                if (code == unchecked((int)0x80070002) || code == unchecked((int)0x80070003)) return 0;
                return -2;
            }
        }

        public bool Create(bool owns)
        {
            Failure = 0;
            try
            {
                // TASK_CREATE, TASK_LOGON_INTERACTIVE_TOKEN. No password or custom DACL.
                Root().RegisterTask(Name, Definition(owns), 2, sid, null, 3, null);
                return true;
            }
            catch (Exception ex) { Failure = Marshal.GetHRForException(ex); return false; }
        }

        public void Remove()
        {
            if (Inspect() <= 0) throw new IOException("启动任务已更改，已保留该任务。");
            Root().DeleteTask(Name, 0);
        }
    }

    // Apart from explicit settings actions and --upgrade-login, this class is read-only.
    // Its paths are injectable for an isolated test with two temporary folders.
    sealed class Login
    {
        internal const string FileName = "魔法开场.exe";
        internal const string Video = "Lumos.mp4";
        internal const string PlaySwitch = "--login";
        const string LinkName = "魔法开场 · 登录动画.lnk";
        const string Description = "魔法开场 · 登录后播放一次";
        const string ReusedDescription = "魔法开场 · 登录后播放已有的本地副本";
        bool ownsBothCopies;
        readonly ILoginTask task;
        internal bool HasTask { get; private set; }
        internal readonly string Folder, Link, Player, Clip, SourceExe, SourceVideo;
        internal enum State { Disabled, Enabled, NeedsRepair, Conflict }

        internal static Login Current()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            return new Login(App.Exe, local, startup, new LoginTask(Path.Combine(local, "LumosIntro", FileName)));
        }

        internal Login(string exePath, string local, string startup, ILoginTask scheduled = null)
        {
            if (String.IsNullOrWhiteSpace(local) || String.IsNullOrWhiteSpace(startup))
                throw new IOException("找不到当前账户的应用目录或启动文件夹。");
            SourceExe = exePath;
            SourceVideo = Path.Combine(Path.GetDirectoryName(exePath), Video);
            Folder = Path.Combine(local, "LumosIntro");
            Link = Path.Combine(startup, LinkName);
            Player = Path.Combine(Folder, FileName);
            Clip = Path.Combine(Folder, Video);
            task = scheduled;
        }

        static bool SamePath(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static bool SameFile(string a, string b)
        {
            if (SamePath(a, b)) return true;
            using (FileStream x = File.OpenRead(a))
            using (FileStream y = File.OpenRead(b))
            {
                if (x.Length != y.Length) return false;
                byte[] u = new byte[65536], v = new byte[u.Length];
                int n;
                while ((n = x.Read(u, 0, u.Length)) > 0)
                {
                    if (y.Read(v, 0, n) != n) return false;
                    for (int i = 0; i < n; i++)
                        if (u[i] != v[i]) return false;
                }
                return true;
            }
        }

        internal State Inspect()
        {
            State shortcut = InspectLink();
            int result = task == null ? 0 : task.Inspect();
            HasTask = result > 0;
            if (result == -1 || shortcut == State.Conflict) return State.Conflict;
            if (!HasTask) return shortcut;
            ownsBothCopies = result == 1 && (shortcut == State.Disabled || ownsBothCopies);
            return File.Exists(Player) && File.Exists(Clip) ? State.Enabled : State.NeedsRepair;
        }

        internal int Status()
        {
            State state = Inspect();
            if (state == State.Disabled) return 11;
            if (state != State.Enabled) return 12;
            return HasTask ? 0 : 10;
        }

        // Migrate only a validated pre-existing startup shortcut, and only
        // after the matching installed program has been updated. No UI launch.
        internal int Upgrade()
        {
            int current = Status();
            if (current != 0 && current != 10) return current;
            if (task == null || !SameFile(SourceExe, Player) ||
                (File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(Player) & FileAttributes.ReparsePoint) != 0) return 13;
            if (HasTask && !File.Exists(Link)) return 0;
            bool created = !HasTask;
            if (created && !task.Create(ownsBothCopies)) return task.Failure == 0 ? 14 : task.Failure;
            try
            {
                if (task.Inspect() <= 0) return 15;
                if (InspectLink() != State.Enabled) throw new IOException("启动项已更改。");
                File.Delete(Link);
                return 0;
            }
            catch
            {
                if (created) task.Remove();
                throw;
            }
        }

        State InspectLink()
        {
            ownsBothCopies = false;
            if (!File.Exists(Link)) return State.Disabled;
            if ((File.GetAttributes(Link) & FileAttributes.ReparsePoint) != 0) return State.Conflict;
            IShellLinkW link = (IShellLinkW)new ShellLink();
            try
            {
                ((IPersistFile)link).Load(Link, 0);
                StringBuilder target = new StringBuilder(32768);
                StringBuilder args = new StringBuilder(1024);
                StringBuilder description = new StringBuilder(1024);
                link.GetPath(target, target.Capacity, IntPtr.Zero, 4); // SLGP_RAWPATH
                link.GetArguments(args, args.Capacity);
                link.GetDescription(description, description.Capacity);
                if (!SamePath(target.ToString(), Player) || args.ToString() != PlaySwitch)
                    return State.Conflict;
                ownsBothCopies = description.ToString() == Description;
                if (!ownsBothCopies && description.ToString() != ReusedDescription) return State.Conflict;
                return File.Exists(Player) && File.Exists(Clip) ? State.Enabled : State.NeedsRepair;
            }
            finally { Marshal.FinalReleaseComObject(link); }
        }

        // Never replace a pre-existing file, even when the file name is identical.
        static bool CopyNew(string source, string dest)
        {
            if (!File.Exists(source)) throw new FileNotFoundException("缺少 " + Path.GetFileName(source) + "。");
            if (File.Exists(dest))
            {
                if (!SameFile(source, dest))
                    throw new IOException("本地副本与当前版本不同，已保留原文件。请先检查 " + dest);
                return false;
            }
            string temp = dest + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(source, temp, false);
                File.Move(temp, dest);
                return true;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal void Enable()
        {
            if (Inspect() != State.Disabled)
                throw new IOException("启动文件夹中的同名快捷方式已保留。");
            if (!File.Exists(SourceVideo) || new FileInfo(SourceVideo).Length == 0)
                throw new IOException("请把 Lumos.mp4 和程序放在同一个文件夹。");

            bool madeExe = false, madeClip = false;
            string temp = Path.Combine(Path.GetDirectoryName(Link),
                "Lumos-" + Guid.NewGuid().ToString("N") + ".lnk");
            try
            {
                Directory.CreateDirectory(Folder);
                if ((File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("本地副本的文件夹是链接，无法在这里保存。");
                madeExe = CopyNew(SourceExe, Player);
                madeClip = CopyNew(SourceVideo, Clip);
                if (task != null && task.Create(madeExe && madeClip)) return;
                Directory.CreateDirectory(Path.GetDirectoryName(Link));
                IShellLinkW link = (IShellLinkW)new ShellLink();
                try
                {
                    link.SetPath(Player);
                    link.SetArguments(PlaySwitch);
                    link.SetDescription(madeExe && madeClip ? Description : ReusedDescription);
                    link.SetWorkingDirectory(Folder);
                    ((IPersistFile)link).Save(temp, true);
                }
                finally { Marshal.FinalReleaseComObject(link); }
                File.Move(temp, Link);
            }
            catch
            {
                if (madeClip && File.Exists(Clip)) File.Delete(Clip);
                if (madeExe && File.Exists(Player)) File.Delete(Player);
                throw;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal bool Disable()
        {
            State current = Inspect();
            if (current == State.Disabled) return true;
            if (current == State.Conflict)
                throw new IOException("同名快捷方式属于其他程序，已保留。");
            if (HasTask) task.Remove();
            if (File.Exists(Link)) File.Delete(Link);
            // Remove only matching copies. If launched from the installed copy
            // itself, leave both files available for manual preview/re-enabling.
            if (!Directory.Exists(Folder)) return true;
            if (!ownsBothCopies || SamePath(SourceExe, Player) || (File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0)
                return false;
            try
            {
                bool safeExe = !File.Exists(Player) || SameFile(SourceExe, Player);
                bool safeClip = !File.Exists(Clip) || (File.Exists(SourceVideo) && SameFile(SourceVideo, Clip));
                if (!safeExe || !safeClip) return false;
                if (File.Exists(Clip)) File.Delete(Clip);
                if (File.Exists(Player)) File.Delete(Player);
                if (Directory.GetFileSystemEntries(Folder).Length == 0) Directory.Delete(Folder, false);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class ShellLink { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"),
            InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity, IntPtr data, int flags);
            void GetIDList(out IntPtr list);
            void SetIDList(IntPtr list);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder value, int capacity);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder value, int capacity);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder value, int capacity);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string value);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int mode);
            void SetShowCmd(int mode);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int capacity, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string path, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);
            void Resolve(IntPtr hwnd, int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }
    }
}
