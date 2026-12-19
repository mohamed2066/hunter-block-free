using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace NetBlocker
{
    // ===================== Activity journal (CSV) =====================
    class ActivityItem { public DateTime Time; public string Type, App, Detail; }

    static class Activity
    {
        public const string Started = "START", ConnBlocked = "CONN", Dns = "DNS", Child = "CHILD", Killed = "KILL", Info = "INFO";
        static readonly object lk = new object();
        public static string FilePath => Path.Combine(Store.Dir, "activity.csv");

        static string Esc(string s) => (s ?? "").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");

        public static void Add(string type, string app, string detail)
        {
            lock (lk)
            {
                try
                {
                    var fi = new FileInfo(FilePath);
                    if (fi.Exists && fi.Length > 8 * 1024 * 1024)
                    {
                        var old = FilePath + ".1"; if (File.Exists(old)) File.Delete(old); File.Move(FilePath, old);
                    }
                    File.AppendAllText(FilePath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}\t{type}\t{Esc(app)}\t{Esc(detail)}\r\n", Encoding.UTF8);
                }
                catch { }
            }
        }

        public static List<ActivityItem> Read(int max = 3000)
        {
            var res = new List<ActivityItem>();
            try
            {
                if (!File.Exists(FilePath)) return res;
                string[] lines;
                using (var fs = new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var sr = new StreamReader(fs, Encoding.UTF8)) lines = sr.ReadToEnd().Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
                foreach (var l in lines.Skip(Math.Max(0, lines.Length - max)))
                {
                    var f = l.Split('\t'); if (f.Length < 4) continue;
                    DateTime.TryParse(f[0], out var t);
                    res.Add(new ActivityItem { Time = t, Type = f[1], App = f[2], Detail = f[3] });
                }
            }
            catch { }
            res.Reverse();
            return res;
        }

        public static void Clear() { lock (lk) { try { File.Delete(FilePath); File.Delete(FilePath + ".1"); } catch { } } }

        public static string TypeName(string t)
        {
            switch (t)
            {
                case ConnBlocked: return L.T("⛔ اتصال اتمنع", "⛔ Connection blocked");
                case Dns: return L.T("🌐 DNS اتحظر", "🌐 DNS blocked");
                case Child: return L.T("🧬 برنامج فرعي اتحظر", "🧬 Child blocked");
                case Killed: return L.T("✖ اتقفل", "✖ Killed");
                case Started: return L.T("▶ اشتغل", "▶ Started");
                default: return L.T("ℹ معلومة", "ℹ Info");
            }
        }
    }

    // ===================== Blocked-connection audit (Security log 5157) =====================
    static class ConnAudit
    {
        // Filtering Platform Connection subcategory GUID (language independent)
        const string FpConnGuid = "{0CCE9226-69AE-11D9-BED3-505054503030}";
        public static readonly ConcurrentDictionary<string, string> IpToDomain = new ConcurrentDictionary<string, string>();
        static readonly ConcurrentDictionary<string, DateTime> lastSeen = new ConcurrentDictionary<string, DateTime>();

        public static void EnableAuditing()
        {
            try
            {
                var p = Process.Start(new ProcessStartInfo("auditpol.exe", $"/set /subcategory:{FpConnGuid} /failure:enable") { CreateNoWindow = true, UseShellExecute = false });
                p?.WaitForExit(15000);
            }
            catch (Exception ex) { Store.Log("auditpol: " + ex.Message); }
        }

        public static void DisableAuditing()
        {
            try { Process.Start(new ProcessStartInfo("auditpol.exe", $"/set /subcategory:{FpConnGuid} /failure:disable") { CreateNoWindow = true, UseShellExecute = false })?.WaitForExit(15000); } catch { }
        }

        // \device\harddiskvolume3\program files\x\a.exe  ->  C:\program files\x\a.exe
        static readonly Dictionary<string, string> devMap = BuildDevMap();
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern uint QueryDosDevice(string dev, StringBuilder target, int max);
        static Dictionary<string, string> BuildDevMap()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var drive in Environment.GetLogicalDrives())
            {
                var letter = drive.TrimEnd('\\'); var sb = new StringBuilder(260);
                try { if (QueryDosDevice(letter, sb, sb.Capacity) > 0) d[sb.ToString()] = letter; } catch { }
            }
            return d;
        }
        public static string DevToDos(string p)
        {
            if (string.IsNullOrEmpty(p)) return p;
            foreach (var kv in devMap) if (p.StartsWith(kv.Key + "\\", StringComparison.OrdinalIgnoreCase)) return kv.Value + p.Substring(kv.Key.Length);
            return p;
        }

        static string Proto(string n) { switch (n) { case "6": return "TCP"; case "17": return "UDP"; case "1": return "ICMP"; case "58": return "ICMPv6"; default: return "proto " + n; } }

        public static EventLogWatcher Watch(Func<string, bool> isBlockedPath)
        {
            var q = new EventLogQuery("Security", PathType.LogName, "*[System[(EventID=5157)]]");
            var w = new EventLogWatcher(q);
            w.EventRecordWritten += (s, e) =>
            {
                try
                {
                    if (e.EventRecord == null) return;
                    using (var r = e.EventRecord)
                    {
                        var pr = r.Properties; if (pr.Count < 8) return;
                        string app = DevToDos(pr[1].Value as string);
                        if (!isBlockedPath(app)) return;
                        string dirRaw = Convert.ToString(pr[2].Value);
                        bool outbound = dirRaw.Contains("14593") || dirRaw.IndexOf("out", StringComparison.OrdinalIgnoreCase) >= 0;
                        string src = Convert.ToString(pr[3].Value), sport = Convert.ToString(pr[4].Value);
                        string dst = Convert.ToString(pr[5].Value), dport = Convert.ToString(pr[6].Value);
                        string proto = Proto(Convert.ToString(pr[7].Value));
                        string remote = outbound ? dst : src, rport = outbound ? dport : sport;
                        string key = app + "|" + remote + "|" + rport + "|" + proto;
                        var now = DateTime.Now;
                        if (lastSeen.TryGetValue(key, out var last) && (now - last).TotalSeconds < 15) return; // de-duplicate retries
                        lastSeen[key] = now;
                        IpToDomain.TryGetValue(remote, out var dom);
                        string detail = (outbound ? L.T("خارج ← ", "OUT → ") : L.T("داخل ← ", "IN ← ")) + remote + ":" + rport + " " + proto + (dom != null ? "  (" + dom + ")" : "");
                        Activity.Add(Activity.ConnBlocked, Path.GetFileName(app), detail + "  |  " + app);
                    }
                }
                catch { }
            };
            return w;
        }
    }

    // ===================== Isolation launchers =====================
    static class Isolation
    {
        public const string Box = "NetBlocker";

        public static string SandboxieDir()
        {
            try
            {
                using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SYSTEM\CurrentControlSet\Services\SbieSvc"))
                {
                    var ip = (k?.GetValue("ImagePath") as string ?? "").Trim().Trim('"');
                    if (ip != "") { var d = Path.GetDirectoryName(Environment.ExpandEnvironmentVariables(ip.Split('"')[0])); if (File.Exists(Path.Combine(d, "Start.exe"))) return d; }
                }
            }
            catch { }
            foreach (var d in new[] { @"C:\Program Files\Sandboxie-Plus", @"C:\Program Files\Sandboxie" })
                if (File.Exists(Path.Combine(d, "Start.exe"))) return d;
            return null;
        }

        public static bool HasWindowsSandbox => File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsSandbox.exe"));

        static void Sbie(string dir, string args)
        {
            var p = Process.Start(new ProcessStartInfo(Path.Combine(dir, "SbieIni.exe"), args) { CreateNoWindow = true, UseShellExecute = false });
            p?.WaitForExit(10000);
        }

        // ---- auto-isolation: Sandboxie "ForceProcess" makes Windows start the program inside the box
        // every time it is opened (shortcut, double-click, another app...), with no extra step.
        static string ForcedFile => Path.Combine(Store.Dir, "forced.txt");

        public static List<string> Forced()
        {
            try { return File.Exists(ForcedFile) ? File.ReadAllLines(ForcedFile).Select(x => x.Trim()).Where(x => x != "").Distinct(StringComparer.OrdinalIgnoreCase).ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        public static bool IsForced(string exe) => Forced().Any(x => string.Equals(x, exe, StringComparison.OrdinalIgnoreCase));

        static void SaveForced(List<string> l) { Directory.CreateDirectory(Store.Dir); File.WriteAllLines(ForcedFile, l); }

        public static void SetForced(string exe, bool on)
        {
            var dir = SandboxieDir() ?? throw new Exception("Sandboxie not installed");
            ConfigureBox(dir);
            var l = Forced();
            string name = Path.GetFileName(exe);
            l.RemoveAll(x => string.Equals(x, exe, StringComparison.OrdinalIgnoreCase));
            // ForceProcess works by file name: remove it first so it is never listed twice
            Sbie(dir, $"delete {Box} ForceProcess {name}");
            if (on) { l.Add(exe); Sbie(dir, $"append {Box} ForceProcess {name}"); }
            else if (l.Any(x => string.Equals(Path.GetFileName(x), name, StringComparison.OrdinalIgnoreCase)))
                Sbie(dir, $"append {Box} ForceProcess {name}"); // another forced program has the same file name
            SaveForced(l);
            Reload(dir);
            Activity.Add(Activity.Info, name, on ? L.T("هيشتغل دايماً جوه Sandboxie معزول تلقائياً", "Will always start inside the isolated Sandboxie box")
                                                 : L.T("اتشال من التشغيل المعزول التلقائي", "Removed from automatic isolation"));
            Store.Log((on ? L.T("عزل تلقائي: ", "Auto-isolate: ") : L.T("إلغاء عزل تلقائي: ", "Stop auto-isolate: ")) + exe);
        }

        public static void RemoveAllForced()
        {
            var dir = SandboxieDir();
            if (dir != null)
            {
                foreach (var n in Forced().Select(Path.GetFileName).Distinct(StringComparer.OrdinalIgnoreCase)) Sbie(dir, $"delete {Box} ForceProcess {n}");
                Reload(dir);
            }
            try { File.Delete(ForcedFile); } catch { }
        }

        static void Reload(string dir) =>
            Process.Start(new ProcessStartInfo(Path.Combine(dir, "Start.exe"), "/reload") { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(10000);

        static void ConfigureBox(string dir)
        {
            // idempotent: enabled box, no network at all, no access to network shares
            Sbie(dir, $"set {Box} Enabled y");
            Sbie(dir, $"set {Box} ClosedFilePath InternetAccessDevices");
            Sbie(dir, $"set {Box} NetworkAccess *,Block");
            Sbie(dir, $"set {Box} BlockNetworkFiles y");
            Sbie(dir, $"set {Box} BoxNameTitle y");
            Sbie(dir, $"set {Box} BorderColor #FF3B3B,ttl,6");
        }

        public static void RunInSandboxie(string exe)
        {
            var dir = SandboxieDir() ?? throw new Exception("Sandboxie not installed");
            ConfigureBox(dir); Reload(dir);
            Process.Start(new ProcessStartInfo(Path.Combine(dir, "Start.exe"), $"/box:{Box} \"{exe}\"") { UseShellExecute = false });
            Activity.Add(Activity.Started, Path.GetFileName(exe), L.T("اشتغل جوه صندوق Sandboxie معزول من غير نت", "Launched in isolated Sandboxie box with no network"));
            Store.Log(L.T("تشغيل معزول (Sandboxie): ", "Isolated run (Sandboxie): ") + exe);
        }

        public static void RunInWindowsSandbox(string exe)
        {
            string folder = Path.GetDirectoryName(exe);
            string name = Path.GetFileName(exe);
            string inside = @"C:\Users\WDAGUtilityAccount\Desktop\App";
            string wsb = Path.Combine(Store.Dir, "isolated.wsb");
            string xml = $@"<Configuration>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <PrinterRedirection>Disable</PrinterRedirection>
  <AudioInput>Disable</AudioInput>
  <VideoInput>Disable</VideoInput>
  <ProtectedClient>Enable</ProtectedClient>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>{System.Security.SecurityElement.Escape(folder)}</HostFolder>
      <SandboxFolder>{inside}</SandboxFolder>
      <ReadOnly>true</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>cmd.exe /c start """" ""{inside}\{System.Security.SecurityElement.Escape(name)}""</Command>
  </LogonCommand>
</Configuration>";
            File.WriteAllText(wsb, xml, new UTF8Encoding(false));
            Process.Start(new ProcessStartInfo(wsb) { UseShellExecute = true });
            Activity.Add(Activity.Started, name, L.T("اشتغل جوه Windows Sandbox (جهاز مؤقت من غير كارت شبكة)", "Launched in Windows Sandbox (disposable VM, no network adapter)"));
            Store.Log(L.T("تشغيل معزول (Windows Sandbox): ", "Isolated run (Windows Sandbox): ") + exe);
        }
    }
}
