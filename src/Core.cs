using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace NetBlocker
{
    // ===================== Localization =====================
    static class L
    {
        public static bool Ar = true;
        public static string T(string ar, string en) => Ar ? ar : en;
    }

    // ===================== Storage / Log =====================
    static class Store
    {
        public static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "NetBlocker");
        static string FoldersFile => Path.Combine(Dir, "folders.txt");
        static string SettingsFile => Path.Combine(Dir, "settings.txt");
        public static string LogFile => Path.Combine(Dir, "log.txt");
        public static event Action<string> Logged;

        static Store() { try { Directory.CreateDirectory(Dir); } catch { } }

        public static List<string> Folders()
        {
            try { if (File.Exists(FoldersFile)) return File.ReadAllLines(FoldersFile, Encoding.UTF8).Where(l => l.Trim() != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList(); } catch { }
            return new List<string>();
        }
        public static void SaveFolders(IEnumerable<string> f)
        {
            try { File.WriteAllLines(FoldersFile, f.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), Encoding.UTF8); } catch { }
        }
        public static void AddFolder(string f) { var l = Folders(); l.Add(f); SaveFolders(l); }

        public static string Lang
        {
            // saved in the user's registry AND in ProgramData, so one failing write can't reset the language
            get
            {
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\HunterBlock")) { var v = k?.GetValue("Lang") as string; if (v == "ar" || v == "en") return v; } } catch { }
                try { if (File.Exists(SettingsFile)) { var v = File.ReadAllText(SettingsFile).Trim().ToLowerInvariant(); if (v == "ar" || v == "en") return v; } } catch { }
                try { using (var k = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"Software\HunterBlock")) { var v = k?.GetValue("InstallLang") as string; if (v == "ar" || v == "en") return v; } } catch { }
                return "ar";
            }
            set
            {
                try { using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\HunterBlock")) { k.SetValue("Lang", value); k.SetValue("InstallerLanguage", value == "en" ? "1033" : "1025"); } } catch (Exception ex) { Log("save language (registry): " + ex.Message); }
                try { File.WriteAllText(SettingsFile, value); } catch (Exception ex) { Log("save language (file): " + ex.Message); }
            }
        }

        public static void Log(string msg)
        {
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {msg}";
            try { File.AppendAllText(LogFile, line + Environment.NewLine, Encoding.UTF8); } catch { }
            Logged?.Invoke(line);
        }
        public static string[] ReadLog(int max = 500)
        {
            try { if (File.Exists(LogFile)) { var a = File.ReadAllLines(LogFile, Encoding.UTF8); return a.Skip(Math.Max(0, a.Length - max)).ToArray(); } } catch { }
            return new string[0];
        }
    }

    // ===================== Firewall (COM: HNetCfg.FwPolicy2) =====================
    class BlockEntry
    {
        public string Program;
        public List<string> Rules = new List<string>();
        public string Source = "";
        public bool Enabled = true;
    }

    static class Firewall
    {
        public const string Group = "NetBlocker";
        const int NET_FW_ACTION_BLOCK = 0, DIR_IN = 1, DIR_OUT = 2, PROFILE_ALL = 0x7FFFFFFF;

        static dynamic Policy() => Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2"));

        const string RulesKey = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules";

        // Fast: read rules straight from the firewall policy store in the registry
        public static Dictionary<string, BlockEntry> Map()
        {
            try { return MapFromRegistry(); } catch { }
            return MapFromCom();
        }

        static Dictionary<string, BlockEntry> MapFromRegistry()
        {
            var map = new Dictionary<string, BlockEntry>(StringComparer.OrdinalIgnoreCase);
            using (var bk = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
            using (var k = bk.OpenSubKey(RulesKey))
            {
                if (k == null) throw new Exception("no rules key");
                foreach (var vn in k.GetValueNames())
                {
                    var v = k.GetValue(vn) as string;
                    if (v == null || v.IndexOf("EmbedCtxt=" + Group + "|", StringComparison.Ordinal) < 0) continue;
                    string app = null, name = null, desc = null; bool active = true;
                    foreach (var part in v.Split('|'))
                    {
                        int eq = part.IndexOf('='); if (eq < 0) continue;
                        string key = part.Substring(0, eq), val = part.Substring(eq + 1);
                        if (key == "App") app = Environment.ExpandEnvironmentVariables(val);
                        else if (key == "Name") name = val;
                        else if (key == "Desc") desc = val;
                        else if (key == "Active") active = val.Equals("TRUE", StringComparison.OrdinalIgnoreCase);
                    }
                    if (string.IsNullOrEmpty(app) || string.IsNullOrEmpty(name)) continue;
                    if (!map.TryGetValue(app, out var e)) { e = new BlockEntry { Program = app }; map[app] = e; }
                    e.Rules.Add(name);
                    if (!string.IsNullOrEmpty(desc)) e.Source = desc;
                    if (!active) e.Enabled = false;
                }
            }
            return map;
        }

        static Dictionary<string, BlockEntry> MapFromCom()
        {
            var map = new Dictionary<string, BlockEntry>(StringComparer.OrdinalIgnoreCase);
            dynamic p = Policy();
            foreach (dynamic r in (IEnumerable)p.Rules)
            {
                string g = null, app = null, name = null, desc = null; bool en = true;
                try { g = r.Grouping; } catch { }
                if (g != Group) continue;
                try { app = r.ApplicationName; name = r.Name; desc = r.Description; en = r.Enabled; } catch { continue; }
                if (string.IsNullOrEmpty(app)) continue;
                if (!map.TryGetValue(app, out var e)) { e = new BlockEntry { Program = app }; map[app] = e; }
                e.Rules.Add(name);
                if (!string.IsNullOrEmpty(desc)) e.Source = desc;
                if (!en) e.Enabled = false;
            }
            return map;
        }

        static void AddRule(dynamic policy, string exe, int dir, string source)
        {
            dynamic rule = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FWRule"));
            string tag = Guid.NewGuid().ToString("N").Substring(0, 8);
            rule.Name = $"NetBlocker [{(dir == DIR_OUT ? "OUT" : "IN")}] {Path.GetFileName(exe)} #{tag}";
            rule.Description = string.IsNullOrEmpty(source) ? "manual" : source;
            rule.ApplicationName = exe;
            rule.Action = NET_FW_ACTION_BLOCK;
            rule.Direction = dir;
            rule.Enabled = true;
            rule.Grouping = Group;
            rule.Profiles = PROFILE_ALL;
            rule.InterfaceTypes = "All";
            policy.Rules.Add(rule);
        }

        /// returns 1 if newly blocked, 0 if already blocked
        public static int Block(string exe, string source, Dictionary<string, BlockEntry> map = null)
        {
            exe = Path.GetFullPath(exe);
            map = map ?? Map();
            if (map.ContainsKey(exe)) return 0;
            dynamic p = Policy();
            AddRule(p, exe, DIR_OUT, source);
            AddRule(p, exe, DIR_IN, source);
            map[exe] = new BlockEntry { Program = exe, Source = source ?? "manual" };
            Store.Log(L.T("تم الحظر: ", "Blocked: ") + exe);
            return 1;
        }

        public static IEnumerable<string> ExesIn(string folder)
        {
            var stack = new Stack<string>(); stack.Push(folder);
            while (stack.Count > 0)
            {
                string d = stack.Pop();
                string[] files = new string[0], dirs = new string[0];
                try { files = Directory.GetFiles(d, "*.exe"); } catch { }
                try { dirs = Directory.GetDirectories(d); } catch { }
                foreach (var f in files) yield return f;
                foreach (var s in dirs)
                {
                    try { if ((new DirectoryInfo(s).Attributes & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    stack.Push(s);
                }
            }
        }

        public static int BlockFolder(string folder, bool remember)
        {
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            var map = Map(); int n = 0;
            foreach (var exe in ExesIn(folder))
            {
                try { n += Block(exe, folder, map); } catch (Exception ex) { Store.Log("ERR " + exe + ": " + ex.Message); }
            }
            if (remember) Store.AddFolder(folder);
            Store.Log(L.T($"فحص الفولدر {folder}: {n} ملف جديد", $"Scanned {folder}: {n} new file(s)"));
            return n;
        }

        public static void Unblock(IEnumerable<string> exes)
        {
            var map = Map();
            dynamic p = Policy();
            foreach (var exe in exes)
            {
                if (!map.TryGetValue(exe, out var e)) continue;
                foreach (var rn in e.Rules) { try { p.Rules.Remove(rn); } catch { } }
                map.Remove(exe);
                Store.Log(L.T("تم السماح بالنت: ", "Allowed: ") + exe);
            }
            // folders with no remaining rules are no longer watched
            var sources = new HashSet<string>(map.Values.Select(v => v.Source), StringComparer.OrdinalIgnoreCase);
            Store.SaveFolders(Store.Folders().Where(f => sources.Contains(f)));
        }

        public static void UnblockFolder(string folder)
        {
            folder = folder.TrimEnd('\\');
            var map = Map();
            Unblock(map.Values.Where(e => e.Program.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase)).Select(e => e.Program).ToList());
            Store.SaveFolders(Store.Folders().Where(f => !f.Equals(folder, StringComparison.OrdinalIgnoreCase)));
        }

        public static void SetEnabled(IEnumerable<string> exes, bool on)
        {
            var map = Map();
            dynamic p = Policy();
            foreach (var exe in exes)
            {
                if (!map.TryGetValue(exe, out var e)) continue;
                foreach (var rn in e.Rules) { try { dynamic r = p.Rules.Item(rn); r.Enabled = on; } catch { } }
                Store.Log((on ? L.T("تفعيل الحظر: ", "Block resumed: ") : L.T("إيقاف مؤقت: ", "Block paused: ")) + exe);
            }
        }

        public static int RemoveAll()
        {
            dynamic p = Policy(); int n = 0;
            foreach (var e in Map().Values) foreach (var rn in e.Rules) { try { p.Rules.Remove(rn); n++; } catch { } }
            Store.SaveFolders(new string[0]);
            Store.Log(L.T("تم حذف كل قواعد الحظر", "All block rules removed"));
            return n;
        }

        // profiles: 1 domain, 2 private, 4 public
        public static bool[] ProfilesOn()
        {
            object p = Policy(); var t = p.GetType(); var res = new bool[3]; int[] ids = { 1, 2, 4 };
            for (int i = 0; i < 3; i++)
            {
                try { res[i] = (bool)t.InvokeMember("FirewallEnabled", System.Reflection.BindingFlags.GetProperty, null, p, new object[] { ids[i] }); } catch { res[i] = true; }
            }
            return res;
        }
        public static void EnableAllProfiles()
        {
            object p = Policy(); var t = p.GetType();
            foreach (int id in new[] { 1, 2, 4 })
                t.InvokeMember("FirewallEnabled", System.Reflection.BindingFlags.SetProperty, null, p, new object[] { id, true });
            Store.Log(L.T("تم تشغيل Windows Firewall على كل الشبكات", "Windows Firewall enabled on all profiles"));
        }

        public static int RescanFolders()
        {
            int n = 0;
            foreach (var f in Store.Folders()) if (Directory.Exists(f)) n += BlockFolder(f, false);
            return n;
        }
    }

    // ===================== Installed programs =====================
    class InstalledApp
    {
        public string Name, Publisher, Version, Folder, MainExe;
    }

    static class Installed
    {
        public static List<InstalledApp> Load()
        {
            var list = new Dictionary<string, InstalledApp>(StringComparer.OrdinalIgnoreCase);
            var roots = new[] {
                (RegistryHive.LocalMachine, RegistryView.Registry64),
                (RegistryHive.LocalMachine, RegistryView.Registry32),
                (RegistryHive.CurrentUser, RegistryView.Registry64),
                (RegistryHive.CurrentUser, RegistryView.Registry32) };
            foreach (var (hive, view) in roots)
            {
                try
                {
                    using (var bk = RegistryKey.OpenBaseKey(hive, view))
                    using (var k = bk.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall"))
                    {
                        if (k == null) continue;
                        foreach (var sub in k.GetSubKeyNames())
                        {
                            try
                            {
                                using (var a = k.OpenSubKey(sub))
                                {
                                    string name = a?.GetValue("DisplayName") as string;
                                    if (string.IsNullOrWhiteSpace(name)) continue;
                                    if (Convert.ToInt32(a.GetValue("SystemComponent", 0)) == 1) continue;
                                    if (a.GetValue("ParentKeyName") != null) continue;
                                    string loc = (a.GetValue("InstallLocation") as string ?? "").Trim().Trim('"');
                                    string icon = (a.GetValue("DisplayIcon") as string ?? "").Trim();
                                    string exe = CleanIconPath(icon);
                                    if (string.IsNullOrEmpty(loc) && exe != null) loc = Path.GetDirectoryName(exe);
                                    if (string.IsNullOrEmpty(loc) || !Directory.Exists(loc)) continue;
                                    loc = Path.GetFullPath(loc).TrimEnd('\\');
                                    if (IsTooBroad(loc)) continue;
                                    if (exe == null || !File.Exists(exe)) exe = Firewall.ExesIn(loc).Take(50).FirstOrDefault(f => !Path.GetFileName(f).ToLower().Contains("unins"));
                                    var app = new InstalledApp
                                    {
                                        Name = name.Trim(),
                                        Publisher = a.GetValue("Publisher") as string ?? "",
                                        Version = a.GetValue("DisplayVersion") as string ?? "",
                                        Folder = loc,
                                        MainExe = exe
                                    };
                                    if (!list.ContainsKey(name + "|" + loc)) list[name + "|" + loc] = app;
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }
            }
            return list.Values.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        static string CleanIconPath(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return null;
            icon = icon.Trim('"');
            int comma = icon.LastIndexOf(',');
            if (comma > 2) icon = icon.Substring(0, comma);
            icon = icon.Trim().Trim('"');
            try { icon = Environment.ExpandEnvironmentVariables(icon); } catch { }
            if (!icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            if (Path.GetFileName(icon).ToLower().Contains("unins")) return null;
            return File.Exists(icon) ? icon : null;
        }

        // never treat whole system folders as one "program"
        public static bool IsTooBroad(string folder)
        {
            var f = folder.TrimEnd('\\');
            string[] bad = {
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                Environment.GetFolderPath(Environment.SpecialFolder.System),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonProgramFiles),
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Path.GetPathRoot(f) ?? "" };
            return bad.Any(b => !string.IsNullOrEmpty(b) && b.TrimEnd('\\').Equals(f, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsSystemPath(string p)
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows).TrimEnd('\\') + "\\";
            return p != null && p.StartsWith(win, StringComparison.OrdinalIgnoreCase);
        }
    }

    // ===================== whole-vendor block (e.g. every Autodesk file on the PC) =====================
    static class Vendor
    {
        /// "Autodesk, Inc." -> "Autodesk"
        public static string KeywordFrom(string publisher)
        {
            if (string.IsNullOrWhiteSpace(publisher)) return "";
            var w = publisher.Split(new[] { ' ', ',', '.', '(', ')' }, StringSplitOptions.RemoveEmptyEntries);
            return w.Length > 0 ? w[0] : "";
        }

        static IEnumerable<string> Roots()
        {
            foreach (var f in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86,
                                      Environment.SpecialFolder.CommonProgramFiles, Environment.SpecialFolder.CommonProgramFilesX86,
                                      Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.LocalApplicationData,
                                      Environment.SpecialFolder.ApplicationData })
            {
                string r = null; try { r = Environment.GetFolderPath(f); } catch { }
                if (!string.IsNullOrEmpty(r) && Directory.Exists(r)) yield return r.TrimEnd('\\');
            }
            // 64-bit Program Files when running as a 32-bit process
            var pf6432 = Environment.GetEnvironmentVariable("ProgramW6432");
            if (!string.IsNullOrEmpty(pf6432) && Directory.Exists(pf6432)) yield return pf6432.TrimEnd('\\');
        }

        /// Every folder that belongs to the vendor: installed apps whose publisher matches, plus folders named after it
        /// directly under Program Files, Common Files, ProgramData and AppData (e.g. "Common Files\Autodesk Shared").
        public static List<string> Folders(string keyword, IEnumerable<InstalledApp> apps)
        {
            var res = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(keyword) || keyword.Trim().Length < 3) return new List<string>();
            keyword = keyword.Trim();
            var roots = Roots().Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            bool Safe(string f)
            {
                if (string.IsNullOrEmpty(f) || !Directory.Exists(f) || Installed.IsSystemPath(f + "\\")) return false;
                f = f.TrimEnd('\\');
                if (f.Length <= 3) return false;                                   // a drive root
                return !roots.Any(r => r.Equals(f, StringComparison.OrdinalIgnoreCase)); // never a whole Program Files / AppData
            }
            foreach (var a in apps ?? Enumerable.Empty<InstalledApp>())
                if ((a.Publisher ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 && Safe(a.Folder)) res.Add(a.Folder.TrimEnd('\\'));
            foreach (var r in roots)
            {
                string[] dirs = new string[0];
                try { dirs = Directory.GetDirectories(r); } catch { }
                foreach (var d in dirs)
                    if (Path.GetFileName(d).IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0 && Safe(d)) res.Add(d.TrimEnd('\\'));
            }
            // drop folders already covered by a parent in the list
            var list = res.OrderBy(x => x.Length).ToList();
            var outp = new List<string>();
            foreach (var f in list) if (!outp.Any(p => f.StartsWith(p + "\\", StringComparison.OrdinalIgnoreCase))) outp.Add(f);
            return outp;
        }
    }

    // ===================== Live TCP connections =====================
    class LiveProc
    {
        public int Pid; public string Name, Path; public int Count; public List<string> Remotes = new List<string>();
    }

    static class Net
    {
        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern uint GetExtendedTcpTable(IntPtr pTcpTable, ref int pdwSize, bool bOrder, int ulAf, int tableClass, uint reserved);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

        const int TCP_TABLE_OWNER_PID_ALL = 5, AF_INET = 2, AF_INET6 = 23;

        public static string ProcPath(int pid)
        {
            IntPtr h = OpenProcess(0x1000, false, pid);
            if (h == IntPtr.Zero) return null;
            try { var sb = new StringBuilder(1024); int sz = sb.Capacity; return QueryFullProcessImageName(h, 0, sb, ref sz) ? sb.ToString() : null; }
            finally { CloseHandle(h); }
        }

        static int Port(int raw) => ((raw & 0xFF) << 8) | ((raw >> 8) & 0xFF);

        static IEnumerable<(int pid, string remote)> Table(int af)
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, af, TCP_TABLE_OWNER_PID_ALL, 0);
            IntPtr buf = Marshal.AllocHGlobal(size + 256);
            var res = new List<(int, string)>();
            try
            {
                size += 256;
                if (GetExtendedTcpTable(buf, ref size, false, af, TCP_TABLE_OWNER_PID_ALL, 0) != 0) return res;
                int n = Marshal.ReadInt32(buf);
                IntPtr row = buf + 4;
                int rowSize = af == AF_INET ? 24 : 56;
                for (int i = 0; i < n; i++, row += rowSize)
                {
                    int state, pid, rport; IPAddress ip;
                    if (af == AF_INET)
                    {
                        state = Marshal.ReadInt32(row);
                        ip = new IPAddress((long)(uint)Marshal.ReadInt32(row, 12));
                        rport = Port(Marshal.ReadInt32(row, 16));
                        pid = Marshal.ReadInt32(row, 20);
                    }
                    else
                    {
                        var b = new byte[16]; Marshal.Copy(row + 24, b, 0, 16);
                        ip = new IPAddress(b);
                        rport = Port(Marshal.ReadInt32(row, 44));
                        state = Marshal.ReadInt32(row, 48);
                        pid = Marshal.ReadInt32(row, 52);
                    }
                    if (state != 5 && state != 3) continue; // ESTABLISHED / SYN_SENT
                    if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any)) continue;
                    res.Add((pid, (af == AF_INET6 ? "[" + ip + "]" : ip.ToString()) + ":" + rport));
                }
            }
            finally { Marshal.FreeHGlobal(buf); }
            return res;
        }

        public static List<LiveProc> Live()
        {
            var d = new Dictionary<int, LiveProc>();
            foreach (var (pid, remote) in Table(AF_INET).Concat(Table(AF_INET6)))
            {
                if (pid <= 4) continue;
                if (!d.TryGetValue(pid, out var lp))
                {
                    string name = "?"; try { name = Process.GetProcessById(pid).ProcessName; } catch { }
                    lp = new LiveProc { Pid = pid, Name = name, Path = ProcPath(pid) }; d[pid] = lp;
                }
                lp.Count++;
                if (!lp.Remotes.Contains(remote)) lp.Remotes.Add(remote);
            }
            return d.Values.OrderByDescending(x => x.Count).ToList();
        }
    }
}
