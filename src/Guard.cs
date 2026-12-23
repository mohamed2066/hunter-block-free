using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace NetBlocker
{
    // ===================== Options =====================
    static class Options
    {
        static string F => Path.Combine(Store.Dir, "options.txt");
        static Dictionary<string, string> Load()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { if (File.Exists(F)) foreach (var l in File.ReadAllLines(F)) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
            return d;
        }
        public static bool Get(string k, bool def) { var d = Load(); return d.TryGetValue(k, out var v) ? v == "1" : def; }
        public static void Set(string k, bool v)
        {
            var d = Load(); d[k] = v ? "1" : "0";
            try { File.WriteAllLines(F, d.Select(x => x.Key + "=" + x.Value)); } catch { }
        }
        // off by default: Hunter Block blocks only the programs the user selected, nothing on its own
        public static bool KillHelpers { get => Get("killHelpers", false); set => Set("killHelpers", value); }
        public static bool BlockDns { get => Get("blockDns", false); set => Set("blockDns", value); }
        public static bool BlockChildren { get => Get("blockChildren", false); set => Set("blockChildren", value); }

        /// 2.5.0: undo everything earlier versions blocked automatically (child programs, hosts sinkhole) once.
        public static void MigrateOnlySelected()
        {
            if (Get("onlySelected25", false)) return;
            var d = Load(); foreach (var k in new[] { "killHelpers", "blockDns", "blockChildren" }) d[k] = "0"; d["onlySelected25"] = "1";
            try { File.WriteAllLines(F, d.Select(x => x.Key + "=" + x.Value)); } catch { return; }
            try
            {
                var auto = Firewall.Map().Values.Where(b => b.Source != null && b.Source.StartsWith("child of", StringComparison.OrdinalIgnoreCase)).Select(b => b.Program).ToList();
                if (auto.Count > 0)
                {
                    Firewall.Unblock(auto); Store.Log("Removed " + auto.Count + " automatic child-program block(s)");
                    Activity.Add(Activity.Info, "Hunter Block", L.T($"اتفك الحظر عن {auto.Count} برنامج كانوا اتحظروا تلقائي (من غير ما تختارهم): ", $"Unblocked {auto.Count} program(s) that were blocked automatically: ") + string.Join(", ", auto.Select(Path.GetFileName)));
                }
            }
            catch (Exception ex) { Store.Log("migrate child rules: " + ex.Message); }
            try { Hosts.RemoveAll(); } catch (Exception ex) { Store.Log("migrate hosts: " + ex.Message); }
        }
        public static bool AllowPrint { get => Get("allowPrint", true); set => Set("allowPrint", value); }
    }

    // ===================== hosts file (DNS sinkhole) =====================
    class HostEntry { public string Domain, App, Date; }

    static class Hosts
    {
        const string Begin = "# >>> NetBlocker (do not edit this block)", End = "# <<< NetBlocker";
        public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts");
        static readonly object lk = new object();

        [DllImport("dnsapi.dll", EntryPoint = "DnsFlushResolverCache")] static extern uint DnsFlushResolverCache();

        static string[] ReadLines()
        {
            for (int i = 0; i < 5; i++) { try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath) : new string[0]; } catch { Thread.Sleep(200); } }
            return new string[0];
        }

        public static List<HostEntry> List()
        {
            var res = new Dictionary<string, HostEntry>(StringComparer.OrdinalIgnoreCase);
            bool inside = false;
            foreach (var raw in ReadLines())
            {
                var l = raw.Trim();
                if (l == Begin) { inside = true; continue; }
                if (l == End) { inside = false; continue; }
                if (!inside || l.StartsWith("#") || l == "") continue;
                var parts = l.Split(new[] { '#' }, 2);
                var f = parts[0].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (f.Length < 2) continue;
                string app = "", date = "";
                if (parts.Length > 1) { var c = parts[1].Split('|'); app = c[0].Trim(); if (c.Length > 1) date = c[1].Trim(); }
                if (!res.ContainsKey(f[1])) res[f[1]] = new HostEntry { Domain = f[1], App = app, Date = date };
            }
            return res.Values.OrderBy(x => x.Domain).ToList();
        }

        public static bool IsBlockable(string d)
        {
            if (string.IsNullOrWhiteSpace(d)) return false;
            d = d.Trim().TrimEnd('.').ToLowerInvariant();
            if (!d.Contains('.') || d.Length > 253) return false;
            if (IPAddress.TryParse(d, out _)) return false;
            if (d == "localhost" || d.EndsWith(".local") || d.EndsWith(".localdomain") || d.StartsWith("wpad") || d.EndsWith(".arpa")) return false;
            return d.All(ch => char.IsLetterOrDigit(ch) || ch == '.' || ch == '-' || ch == '_');
        }

        static void Write(List<HostEntry> entries)
        {
            var outside = new List<string>(); bool inside = false;
            foreach (var l in ReadLines())
            {
                var t = l.Trim();
                if (t == Begin) { inside = true; continue; }
                if (t == End) { inside = false; continue; }
                if (!inside) outside.Add(l);
            }
            while (outside.Count > 0 && outside[outside.Count - 1].Trim() == "") outside.RemoveAt(outside.Count - 1);
            if (entries.Count > 0)
            {
                outside.Add(""); outside.Add(Begin);
                foreach (var e in entries)
                {
                    string c = " # " + (e.App ?? "") + " | " + (e.Date ?? "");
                    outside.Add("0.0.0.0 " + e.Domain + c);
                    outside.Add(":: " + e.Domain + c);
                }
                outside.Add(End);
            }
            Exception last = null;
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    var attr = File.Exists(FilePath) ? File.GetAttributes(FilePath) : FileAttributes.Normal;
                    if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(FilePath, attr & ~FileAttributes.ReadOnly);
                    File.WriteAllText(FilePath, string.Join("\r\n", outside) + "\r\n", new UTF8Encoding(false));
                    try { DnsFlushResolverCache(); } catch { }
                    return;
                }
                catch (Exception ex) { last = ex; Thread.Sleep(300); }
            }
            throw last ?? new IOException("hosts write failed");
        }

        public static int Add(IEnumerable<string> domains, string app)
        {
            lock (lk)
            {
                var cur = List(); var have = new HashSet<string>(cur.Select(x => x.Domain), StringComparer.OrdinalIgnoreCase); int n = 0;
                foreach (var d0 in domains)
                {
                    var d = d0.Trim().TrimEnd('.').ToLowerInvariant();
                    if (!IsBlockable(d) || have.Contains(d)) continue;
                    cur.Add(new HostEntry { Domain = d, App = app, Date = DateTime.Now.ToString("yyyy-MM-dd HH:mm") }); have.Add(d); n++;
                }
                if (n > 0) { Write(cur); foreach (var d in domains) Store.Log(L.T("حظر DNS: ", "DNS blocked: ") + d + "  ← " + app); }
                return n;
            }
        }

        public static void Remove(IEnumerable<string> domains)
        {
            lock (lk)
            {
                var set = new HashSet<string>(domains, StringComparer.OrdinalIgnoreCase);
                Write(List().Where(x => !set.Contains(x.Domain)).ToList());
                foreach (var d in set) Store.Log(L.T("إلغاء حظر DNS: ", "DNS unblocked: ") + d);
            }
        }

        public static void RemoveAll() { lock (lk) Write(new List<HostEntry>()); }
    }

    // ===================== Background guard =====================
    static class Guard
    {
        public const string TaskName = "Hunter Block Guard";
        const string OldTaskName = "NetBlocker Guard";
        public const string MutexName = "Global\\NetBlockerPro_Guard";

        static readonly string[] HelperNames = {
            "powershell.exe","pwsh.exe","cmd.exe","rundll32.exe","regsvr32.exe","mshta.exe","wscript.exe","cscript.exe",
            "curl.exe","bitsadmin.exe","certutil.exe","msiexec.exe","schtasks.exe","sc.exe","wmic.exe","conhost.exe_ignore",
            "msedge.exe","chrome.exe","firefox.exe","iexplore.exe","explorer.exe_ignore","ftp.exe","tftp.exe","nslookup.exe","ping.exe_ignore" };

        public static bool IsRunning()
        {
            try { using (var m = Mutex.OpenExisting(MutexName)) return true; } catch (WaitHandleCannotBeOpenedException) { return false; } catch (UnauthorizedAccessException) { return true; } catch { return false; }
        }

        public static bool IsInstalled()
        {
            try { var r = Run("schtasks.exe", $"/Query /TN \"{TaskName}\""); return r.code == 0; } catch { return false; }
        }

        static (int code, string output) Run(string exe, string args)
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(30000); return (p.ExitCode, o); }
        }

        public static string Install(string exePath)
        {
            string xml = $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <RegistrationInfo><Description>Hunter Block Free background protection (DNS + child-process blocking)</Description></RegistrationInfo>
  <Triggers><BootTrigger><Enabled>true</Enabled></BootTrigger></Triggers>
  <Principals><Principal id=""Author""><UserId>S-1-5-18</UserId><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>true</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
    <RestartOnFailure><Interval>PT1M</Interval><Count>999</Count></RestartOnFailure>
  </Settings>
  <Actions Context=""Author""><Exec><Command>{SecurityElement(exePath)}</Command><Arguments>--guard</Arguments></Exec></Actions>
</Task>";
            try { Run("schtasks.exe", $"/End /TN \"{OldTaskName}\""); Run("schtasks.exe", $"/Delete /TN \"{OldTaskName}\" /F"); } catch { }
            string tmp = Path.Combine(Store.Dir, "guard-task.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            var r = Run("schtasks.exe", $"/Create /TN \"{TaskName}\" /XML \"{tmp}\" /F");
            try { File.Delete(tmp); } catch { }
            if (r.code != 0) throw new Exception("schtasks: " + r.output.Trim());
            // stop any guard still running from an older install so the new one can take over
            foreach (var p in Process.GetProcessesByName("NetBlocker").Concat(Process.GetProcessesByName("HunterBlock")))
            {
                try { if (p.Id != Process.GetCurrentProcess().Id && IsGuardProcess(p.Id)) { p.Kill(); p.WaitForExit(5000); } } catch { }
            }
            Run("schtasks.exe", $"/Run /TN \"{TaskName}\"");
            Store.Log(L.T("تم تفعيل الحماية القصوى (خدمة الخلفية)", "Maximum protection (background guard) enabled"));
            return r.output;
        }

        static string SecurityElement(string s) => System.Security.SecurityElement.Escape(s);

        public static void Uninstall()
        {
            try { Run("schtasks.exe", $"/End /TN \"{TaskName}\""); } catch { }
            try { Run("schtasks.exe", $"/Delete /TN \"{TaskName}\" /F"); } catch { }
            try { Run("schtasks.exe", $"/End /TN \"{OldTaskName}\""); Run("schtasks.exe", $"/Delete /TN \"{OldTaskName}\" /F"); } catch { }
            foreach (var p in Process.GetProcessesByName("NetBlocker").Concat(Process.GetProcessesByName("HunterBlock")))
            {
                try { if (p.Id != Process.GetCurrentProcess().Id && IsGuardProcess(p.Id)) p.Kill(); } catch { }
            }
            ConnAudit.DisableAuditing();
            Store.Log(L.T("تم إيقاف الحماية القصوى", "Maximum protection disabled"));
        }

        static bool IsGuardProcess(int pid)
        {
            try
            {
                using (var s = new ManagementObjectSearcher($"SELECT CommandLine FROM Win32_Process WHERE ProcessId={pid}"))
                    foreach (ManagementObject o in s.Get()) return ((o["CommandLine"] as string) ?? "").Contains("--guard");
            }
            catch { }
            return false;
        }

        // ---------------------------------------------------------------- the guard loop
        static volatile Dictionary<string, BlockEntry> map = new Dictionary<string, BlockEntry>(StringComparer.OrdinalIgnoreCase);
        static readonly ConcurrentDictionary<int, string> tainted = new ConcurrentDictionary<int, string>(); // pid -> origin exe name
        static readonly ConcurrentDictionary<string, byte> seenDomains = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);

        static bool IsBlocked(string path) => path != null && map.TryGetValue(path, out var e) && e.Enabled;

        public static int RunGuard()
        {
            bool created;
            using (var mx = new Mutex(true, MutexName, out created))
            {
                if (!created) return 0;
                L.Ar = Store.Lang != "en";
                Store.Log("GUARD: started (pid " + Process.GetCurrentProcess().Id + ")");
                Options.MigrateOnlySelected();
                RefreshMap();
                foreach (var p in Process.GetProcesses())
                {
                    try { var path = Net.ProcPath(p.Id); if (IsBlocked(path)) tainted[p.Id] = Path.GetFileName(path); } catch { }
                }

                ManagementEventWatcher procWatch = null;
                try
                {
                    procWatch = new ManagementEventWatcher(new WqlEventQuery("SELECT * FROM Win32_ProcessStartTrace"));
                    procWatch.EventArrived += (s, e) => { try { OnProcessStart(e.NewEvent); } catch (Exception ex) { Store.Log("GUARD proc: " + ex.Message); } };
                    procWatch.Start();
                }
                catch (Exception ex) { Store.Log("GUARD: process watcher failed: " + ex.Message); }

                EventLogWatcher dnsWatch = null;
                try
                {
                    try { Process.Start(new ProcessStartInfo("wevtutil.exe", "sl Microsoft-Windows-DNS-Client/Operational /e:true") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(10000); } catch { }
                    var q = new EventLogQuery("Microsoft-Windows-DNS-Client/Operational", PathType.LogName, "*[System[(EventID=3006 or EventID=3008 or EventID=3020)]]");
                    dnsWatch = new EventLogWatcher(q);
                    dnsWatch.EventRecordWritten += (s, e) => { try { if (e.EventRecord != null) using (e.EventRecord) OnDns(e.EventRecord); } catch (Exception ex) { Store.Log("GUARD dns: " + ex.Message); } };
                    dnsWatch.Enabled = true;
                }
                catch (Exception ex) { Store.Log("GUARD: DNS watcher failed: " + ex.Message); }

                EventLogWatcher connWatch = null;
                try { ConnAudit.EnableAuditing(); connWatch = ConnAudit.Watch(IsBlocked); connWatch.Enabled = true; }
                catch (Exception ex) { Store.Log("GUARD: connection audit failed: " + ex.Message); }
                Activity.Add(Activity.Info, "Hunter Block", L.T("الحماية القصوى اشتغلت", "Maximum protection started"));

                int tick = 0;
                while (true)
                {
                    Thread.Sleep(3000); tick++;
                    RefreshMap();
                    foreach (var pid in tainted.Keys.ToList()) { try { Process.GetProcessById(pid); } catch { tainted.TryRemove(pid, out _); } }
                    if (tick % 200 == 0) { try { Firewall.RescanFolders(); } catch (Exception ex) { Store.Log("GUARD rescan: " + ex.Message); } } // every 10 minutes
                    if (File.Exists(Path.Combine(Store.Dir, "guard.stop"))) { try { File.Delete(Path.Combine(Store.Dir, "guard.stop")); } catch { } break; }
                }
                try { procWatch?.Stop(); dnsWatch?.Dispose(); connWatch?.Dispose(); } catch { }
                Store.Log("GUARD: stopped");
            }
            return 0;
        }

        static void RefreshMap() { try { map = Firewall.Map(); } catch { } }

        static void OnProcessStart(ManagementBaseObject ev)
        {
            int pid = Convert.ToInt32(ev["ProcessID"]);
            int ppid = Convert.ToInt32(ev["ParentProcessID"]);
            string path = Net.ProcPath(pid);
            if (IsBlocked(path)) { tainted[pid] = Path.GetFileName(path); Activity.Add(Activity.Started, Path.GetFileName(path), "PID " + pid + "  |  " + path); return; }
            if (!tainted.TryGetValue(ppid, out var origin)) return;

            tainted[pid] = origin; // descendants stay tainted
            string name = path != null ? Path.GetFileName(path) : (ev["ProcessName"] as string ?? "?");
            bool isSystem = path == null || Installed.IsSystemPath(path) || HelperNames.Contains(name.ToLowerInvariant());
            if (isSystem)
            {
                if (Options.KillHelpers && !name.Equals("conhost.exe", StringComparison.OrdinalIgnoreCase) && !name.Equals("WerFault.exe", StringComparison.OrdinalIgnoreCase))
                {
                    string cmd = "";
                    try { using (var s = new ManagementObjectSearcher($"SELECT CommandLine FROM Win32_Process WHERE ProcessId={pid}")) foreach (ManagementObject o in s.Get()) cmd = o["CommandLine"] as string ?? ""; } catch { }
                    try { Process.GetProcessById(pid).Kill(); Store.Log(L.T($"تم إغلاق {name} لأن البرنامج المحظور {origin} حاول يشغّله", $"Killed {name}: launched by blocked {origin}")); } catch { }
                    Activity.Add(Activity.Killed, origin, name + (cmd != "" ? "  |  " + (cmd.Length > 300 ? cmd.Substring(0, 300) + "…" : cmd) : ""));
                }
            }
            else if (Options.BlockChildren)
            {
                try
                {
                    if (Firewall.Block(path, "child of " + origin) == 1)
                    {
                        Store.Log(L.T($"حظر تلقائي: {name} (اتشغّل من {origin})", $"Auto-blocked {name} (started by {origin})"));
                        Activity.Add(Activity.Child, origin, name + "  |  " + path);
                        RefreshMap();
                    }
                }
                catch (Exception ex) { Store.Log("GUARD child block: " + ex.Message); }
            }
        }

        static void OnDns(EventRecord r)
        {
            if (!Options.BlockDns) return;
            int pid = r.ProcessId ?? -1;
            if (pid <= 0) return;
            if (!tainted.TryGetValue(pid, out var origin))
            {
                var path = Net.ProcPath(pid);
                if (!IsBlocked(path)) return;
                origin = Path.GetFileName(path); tainted[pid] = origin;
            }
            string q = null;
            try { q = r.Properties.Count > 0 ? r.Properties[0].Value as string : null; } catch { }
            if (r.Id == 3008)
            {
                try
                {
                    foreach (var pr in r.Properties)
                    {
                        var v = pr.Value as string; if (v == null || !v.Contains(";")) continue;
                        foreach (var ip in v.Split(';')) { var t = ip.Trim(); if (t.StartsWith("::ffff:")) t = t.Substring(7); if (IPAddress.TryParse(t, out _)) ConnAudit.IpToDomain[t] = q; }
                    }
                }
                catch { }
            }
            if (string.IsNullOrEmpty(q) || !Hosts.IsBlockable(q)) return;
            q = q.Trim().TrimEnd('.').ToLowerInvariant();
            if (!seenDomains.TryAdd(q, 0)) return;
            try { Hosts.Add(new[] { q }, origin); Activity.Add(Activity.Dns, origin, q + L.T("  → اتحظر في hosts (الطلبات الجاية مش هتخرج من الجهاز)", "  → sinkholed in hosts (future lookups never leave this PC)")); } catch (Exception ex) { Store.Log("GUARD hosts: " + ex.Message); seenDomains.TryRemove(q, out _); }
        }
    }
}
