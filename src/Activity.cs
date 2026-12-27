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

        // ---- auto-isolation: Sandboxie ForceFolder / ForceProcess make Windows start the program inside
        // the box every time it is opened (shortcut, double-click, another app...), with no extra step.
        // forced.txt keeps what *we* added, one per line: "D|<folder>" (ForceFolder) or "P|<exe path>" (ForceProcess).
        static string ForcedFile => Path.Combine(Store.Dir, "forced.txt");

        public class ForcedItem
        {
            public bool IsFolder; public string Path;
            public string SbieName => IsFolder ? "ForceFolder" : "ForceProcess";
            public string SbieValue => IsFolder ? Path.TrimEnd('\\') : System.IO.Path.GetFileName(Path);
            public override string ToString() => (IsFolder ? "D|" : "P|") + Path;
        }

        public class SbieException : Exception { public SbieException(string m) : base(m) { } }

        // Sandboxie's ForceProcess matches a FILE NAME anywhere on the PC. Forcing one of these would isolate far more
        // than the chosen program: every program with that name, or (explorer.exe, svchost.exe ...) everything Windows starts.
        static readonly HashSet<string> SharedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "explorer.exe","svchost.exe","cmd.exe","powershell.exe","pwsh.exe","conhost.exe","dllhost.exe","rundll32.exe","msiexec.exe",
            "taskhostw.exe","runtimebroker.exe","sihost.exe","ctfmon.exe","winlogon.exe","services.exe","lsass.exe","csrss.exe","wininit.exe",
            "smss.exe","userinit.exe","wscript.exe","cscript.exe","mshta.exe","regsvr32.exe","searchhost.exe","startmenuexperiencehost.exe",
            "shellexperiencehost.exe","applicationframehost.exe","java.exe","javaw.exe","python.exe","pythonw.exe","node.exe","electron.exe",
            "setup.exe","install.exe","installer.exe","update.exe","updater.exe","uninstall.exe","uninst.exe","launcher.exe","helper.exe",
            "app.exe","start.exe","run.exe","main.exe","service.exe","crashpad_handler.exe" };

        /// null when the item isolates only the chosen program; otherwise why it would isolate other programs too.
        public static string WhyUnsafe(ForcedItem it)
        {
            if (it == null || string.IsNullOrWhiteSpace(it.Path)) return L.T("مسار فاضي", "empty path");
            if (it.IsFolder)
            {
                if (Installed.IsTooBroad(it.Path) || Installed.IsSystemPath(it.Path.TrimEnd('\\') + "\\"))
                    return L.T("فولدر عام فيه برامج كتير", "a shared folder with many programs");
                return null;
            }
            if (Installed.IsSystemPath(it.Path)) return L.T("ملف من ويندوز نفسه — هيعزل الويندوز كله", "a Windows file — would isolate Windows itself");
            if (SharedNames.Contains(System.IO.Path.GetFileName(it.Path)))
                return L.T("اسم الملف ده مشترك بين برامج كتير، فكلهم هيتعزلوا", "this file name is shared by many programs; all of them would be isolated");
            return null;
        }

        /// Removes from the box anything an older version (or a mistake) added that isolates more than the chosen program.
        public static List<ForcedItem> RemoveUnsafe()
        {
            var bad = Forced().Where(f => WhyUnsafe(f) != null).ToList();
            if (bad.Count == 0) return bad;
            try { Apply(bad, false); }
            catch (Exception ex) { Store.Log("remove unsafe isolation: " + ex.Message); return new List<ForcedItem>(); }
            Activity.Add(Activity.Info, "Hunter Block", L.T("اتشال من العزل التلقائي لأنه كان بيعزل برامج تانية: ", "Removed from auto-isolation because it isolated other programs too: ")
                + string.Join(", ", bad.Select(b => b.SbieValue)));
            return bad;
        }

        static List<ForcedItem> cache; static DateTime cacheTime;

        public static List<ForcedItem> Forced()
        {
            try { var t = File.Exists(ForcedFile) ? File.GetLastWriteTimeUtc(ForcedFile) : DateTime.MinValue; if (cache != null && t == cacheTime) return new List<ForcedItem>(cache); cacheTime = t; } catch { }
            var l = new List<ForcedItem>();
            try
            {
                if (!File.Exists(ForcedFile)) return l;
                foreach (var raw in File.ReadAllLines(ForcedFile))
                {
                    var x = raw.Trim(); if (x == "") continue;
                    if (x.StartsWith("D|")) l.Add(new ForcedItem { IsFolder = true, Path = x.Substring(2) });
                    else if (x.StartsWith("P|")) l.Add(new ForcedItem { Path = x.Substring(2) });
                    else l.Add(new ForcedItem { Path = x }); // v2.2.0 format: bare exe path
                }
            }
            catch { }
            cache = l.GroupBy(i => i.ToString(), StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            return new List<ForcedItem>(cache);
        }

        static void SaveForced(List<ForcedItem> l) { Directory.CreateDirectory(Store.Dir); File.WriteAllLines(ForcedFile, l.Select(i => i.ToString())); cache = null; }

        /// True when this exe will be started inside the box (forced by name or inside a forced folder).
        public static bool IsForced(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return false;
            string name = System.IO.Path.GetFileName(exe);
            return Forced().Any(i => i.IsFolder ? Under(exe, i.Path) : string.Equals(System.IO.Path.GetFileName(i.Path), name, StringComparison.OrdinalIgnoreCase));
        }

        public static bool IsFolderForced(string folder) =>
            !string.IsNullOrEmpty(folder) && Forced().Any(i => i.IsFolder && string.Equals(i.Path.TrimEnd('\\'), folder.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase));

        static bool Under(string file, string folder)
        {
            string f = folder.TrimEnd('\\') + "\\";
            return file.StartsWith(f, StringComparison.OrdinalIgnoreCase);
        }

        // Runs SbieIni.exe and returns its output; throws with the real reason when it fails.
        static string SbieChecked(string dir, string args)
        {
            var psi = new ProcessStartInfo(System.IO.Path.Combine(dir, "SbieIni.exe"), args)
            { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.Default };
            using (var p = Process.Start(psi))
            {
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                if (!p.WaitForExit(15000)) { try { p.Kill(); } catch { } throw new SbieException(L.T("Sandboxie ما ردّش (SbieIni اتأخر).", "Sandboxie did not respond (SbieIni timed out).")); }
                o = (o ?? "").Trim();
                if (p.ExitCode != 0)
                {
                    if (o.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
                        throw new SbieException(L.T(
                            "إعدادات Sandboxie محمية بباسورد، فمش مسموح تتعدّل من برّه.\nافتح Sandboxie-Plus ← Options ← Global Settings ← Advanced Config، وشيل علامة \"Protect the configuration with a password\" (أو اعمل التعديل من جوه Sandboxie)، وبعدين جرّب تاني.",
                            "Sandboxie's configuration is password-protected, so it can't be changed from outside.\nOpen Sandboxie-Plus → Options → Global Settings → Advanced Config and untick \"Protect the configuration with a password\", then try again.")
                            + "\n\n(SbieIni: " + o + ")");
                    throw new SbieException(L.T("Sandboxie رفض التعديل", "Sandboxie refused the change") + $" (SbieIni {args.Split(' ')[0]}, exit {p.ExitCode})" + (o != "" ? ":\n" + o : "."));
                }
                return o;
            }
        }

        static HashSet<string> Query(string dir, string setting)
        {
            string o = SbieChecked(dir, $"query {Box} {setting}");
            // one value per line; tolerate "Setting=value" lines too
            return new HashSet<string>(o.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim()).Select(x => x.StartsWith(setting + "=", StringComparison.OrdinalIgnoreCase) ? x.Substring(setting.Length + 1) : x)
                .Select(x => x.Trim().Trim('"').TrimEnd('\\')).Where(x => x != ""), StringComparer.OrdinalIgnoreCase);
        }

        static string Q(string v) => v.Contains(" ") ? "\"" + v + "\"" : v;

        /// Deletes every stored copy of a value, whatever case / quotes / trailing backslash Sandboxie kept it with.
        static void DeleteAll(string dir, string setting, string value)
        {
            for (int round = 0; round < 3; round++)
            {
                var hits = Query(dir, setting).Where(v => v.Equals(value.Trim().Trim('"').TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)).ToList();
                if (hits.Count == 0) return;
                foreach (var h in hits)
                    foreach (var form in new[] { h, h + "\\" }.Distinct())
                        try { SbieChecked(dir, $"delete {Box} {setting} {Q(form)}"); } catch { }
            }
        }

        /// Everything in the box that isolates a program from this folder: our own records AND whatever Sandboxie has
        /// (entries made by older versions, by hand, or with different letter case).
        public static List<ForcedItem> AllForApp(string folder)
        {
            var res = ExistingForApp(folder);
            var dir = SandboxieDir(); if (dir == null || string.IsNullOrEmpty(folder) || Installed.IsTooBroad(folder)) return res;
            string f0 = folder.TrimEnd('\\');
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try { foreach (var e in Firewall.ExesIn(f0).Take(3000)) names.Add(System.IO.Path.GetFileName(e)); } catch { }
            try
            {
                foreach (var v in Query(dir, "ForceProcess"))
                    if (names.Contains(System.IO.Path.GetFileName(v)) && !res.Any(r => !r.IsFolder && r.SbieValue.Equals(System.IO.Path.GetFileName(v), StringComparison.OrdinalIgnoreCase)))
                        res.Add(new ForcedItem { Path = System.IO.Path.Combine(f0, System.IO.Path.GetFileName(v)) });
                foreach (var v in Query(dir, "ForceFolder"))
                    if ((v.Equals(f0, StringComparison.OrdinalIgnoreCase) || v.StartsWith(f0 + "\\", StringComparison.OrdinalIgnoreCase)) && !res.Any(r => r.IsFolder && r.SbieValue.Equals(v, StringComparison.OrdinalIgnoreCase)))
                        res.Add(new ForcedItem { IsFolder = true, Path = v });
            }
            catch (Exception ex) { Store.Log("AllForApp: " + ex.Message); }
            return res;
        }

        /// Closes everything running in the Hunter Block box, so programs no longer isolated start normally next time.
        public static void TerminateBox()
        {
            var dir = SandboxieDir(); if (dir == null) return;
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "Start.exe"), $"/box:{Box} /terminate") { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(15000); }
            catch (Exception ex) { Store.Log("terminate box: " + ex.Message); }
        }

        /// Removes EVERY ForceProcess / ForceFolder from the Hunter Block box (not only the ones we recorded).
        public static int RemoveAllIsolation()
        {
            var dir = SandboxieDir() ?? throw new SbieException(L.T("Sandboxie مش متثبت.", "Sandboxie is not installed."));
            int n = 0;
            foreach (var set in new[] { "ForceProcess", "ForceFolder" })
                foreach (var v in Query(dir, set).ToList()) { DeleteAll(dir, set, v); n++; }
            try { File.Delete(ForcedFile); } catch { }
            cache = null;
            Reload(dir);
            var left = Query(dir, "ForceProcess").Count + Query(dir, "ForceFolder").Count;
            if (left > 0) throw new SbieException(L.T($"فاضل {left} إعداد ماتشالش من Sandboxie. لو Sandboxie-Plus مفتوح، اقفله وجرّب تاني.", $"{left} setting(s) could not be removed. If Sandboxie-Plus is open, close it and try again."));
            Activity.Add(Activity.Info, "Hunter Block", L.T($"اتشال كل العزل التلقائي ({n} إعداد).", $"All auto-isolation removed ({n} setting(s))."));
            return n;
        }

        /// Programs whose shortcuts (Start menu / desktop) point inside this folder: the exes people actually launch.
        public static List<string> LauncherExes(string folder)
        {
            var res = new List<string>();
            var roots = new[] {
                Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) };
            object shell = null;
            try { shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); } catch { }
            if (shell == null) return res;
            foreach (var r in roots.Where(Directory.Exists))
            {
                IEnumerable<string> lnks;
                try { lnks = Directory.EnumerateFiles(r, "*.lnk", SearchOption.AllDirectories).ToList(); } catch { continue; }
                foreach (var lnk in lnks)
                {
                    try
                    {
                        dynamic sc = ((dynamic)shell).CreateShortcut(lnk);
                        string t = (string)sc.TargetPath;
                        if (!string.IsNullOrEmpty(t) && t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Under(t, folder) && File.Exists(t)
                            && System.IO.Path.GetFileName(t).IndexOf("unins", StringComparison.OrdinalIgnoreCase) < 0)
                            res.Add(t);
                    }
                    catch { }
                }
            }
            return res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// What "always isolate" adds for an installed program: the exes its shortcuts start (ForceProcess).
        /// Anything those programs launch stays in the box automatically, so the whole folder is NOT forced:
        /// forcing it also boxes the vendor's background services/updaters/crash reporters, which then
        /// break the app's start-up (seen with Adobe Acrobat: CRWindowsClientService.exe).
        /// The folder is used only when no shortcut points into it.
        public static List<ForcedItem> ItemsForApp(string folder, string mainExe)
        {
            var l = new List<ForcedItem>();
            foreach (var e in LauncherExes(folder ?? "")) l.Add(new ForcedItem { Path = e });
            if (l.Count == 0 && !string.IsNullOrEmpty(folder) && !Installed.IsTooBroad(folder)) l.Add(new ForcedItem { IsFolder = true, Path = folder.TrimEnd('\\') });
            if (l.Count == 0 && !string.IsNullOrEmpty(mainExe)) l.Add(new ForcedItem { Path = mainExe });
            return l;
        }

        /// Everything we previously forced for this app (any kind), so a re-apply replaces old entries.
        public static List<ForcedItem> ExistingForApp(string folder)
        {
            if (string.IsNullOrEmpty(folder)) return new List<ForcedItem>();
            string f0 = folder.TrimEnd('\\');
            return Forced().Where(f => f.IsFolder ? string.Equals(f.Path.TrimEnd('\\'), f0, StringComparison.OrdinalIgnoreCase) : Under(f.Path, f0)).ToList();
        }

        public static List<ForcedItem> ItemsForExe(string exe) => new List<ForcedItem> { new ForcedItem { Path = exe } };

        /// Adds or removes items in the NetBlocker box, then reads the config back. Throws if anything did not stick.
        public static void Apply(List<ForcedItem> items, bool on)
        {
            if (on)
            {
                var bad = items.Where(i => WhyUnsafe(i) != null).ToList();
                if (bad.Count > 0) throw new SbieException(L.T("مش هينفع يتعزل لوحده: ", "Can't be isolated on its own: ") + string.Join(", ", bad.Select(b => b.SbieValue + " (" + WhyUnsafe(b) + ")")));
            }
            var dir = SandboxieDir() ?? throw new SbieException(L.T("Sandboxie-Plus مش متثبت.", "Sandboxie-Plus is not installed."));
            ConfigureBoxChecked(dir);
            var saved = Forced();
            foreach (var it in items)
            {
                // never list the same value twice
                DeleteAll(dir, it.SbieName, it.SbieValue);
                saved.RemoveAll(x => x.ToString().Equals(it.ToString(), StringComparison.OrdinalIgnoreCase));
                if (on) { SbieChecked(dir, $"append {Box} {it.SbieName} {Q(it.SbieValue)}"); saved.Add(it); }
            }
            // keep ForceProcess for a name that another remaining item still needs
            if (!on)
                foreach (var it in items.Where(i => !i.IsFolder))
                    if (saved.Any(x => !x.IsFolder && x.SbieValue.Equals(it.SbieValue, StringComparison.OrdinalIgnoreCase)))
                        SbieChecked(dir, $"append {Box} ForceProcess {Q(it.SbieValue)}");
            Reload(dir);

            // verify against what Sandboxie really has now
            var procs = Query(dir, "ForceProcess"); var folders = Query(dir, "ForceFolder");
            var wrong = items.Where(it =>
            {
                bool present = (it.IsFolder ? folders : procs).Contains(it.SbieValue);
                bool stillNeeded = !it.IsFolder && saved.Any(x => !x.IsFolder && x.SbieValue.Equals(it.SbieValue, StringComparison.OrdinalIgnoreCase));
                return on ? !present : (present && !stillNeeded);
            }).ToList();
            SaveForced(saved);
            if (wrong.Count > 0)
                throw new SbieException(L.T("التعديل ما اتسجلش في Sandboxie. اللي ناقص: ", "The change did not stick in Sandboxie. Missing: ")
                                        + string.Join(", ", wrong.Select(w => w.SbieName + "=" + w.SbieValue)));
            foreach (var it in items)
                Activity.Add(Activity.Info, System.IO.Path.GetFileName(it.Path.TrimEnd('\\')),
                    (on ? L.T("عزل تلقائي اتفعّل: ", "Auto-isolation on: ") : L.T("عزل تلقائي اتشال: ", "Auto-isolation off: ")) + it.SbieName + "=" + it.SbieValue);
            Store.Log((on ? "Auto-isolate ON: " : "Auto-isolate OFF: ") + string.Join(", ", items.Select(i => i.SbieName + "=" + i.SbieValue)));
        }

        /// Running processes that belong to these items (they must be restarted to land in the box).
        public static List<string> RunningOf(List<ForcedItem> items)
        {
            var res = new List<string>();
            foreach (var pr in Process.GetProcesses())
            {
                try
                {
                    string path = Net.ProcPath(pr.Id); if (path == null) continue;
                    if (items.Any(i => i.IsFolder ? Under(path, i.Path) : string.Equals(System.IO.Path.GetFileName(path), i.SbieValue, StringComparison.OrdinalIgnoreCase)))
                        res.Add(System.IO.Path.GetFileName(path));
                }
                catch { }
                finally { pr.Dispose(); }
            }
            return res.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// PIDs of processes running inside the NetBlocker box right now.
        public static HashSet<int> BoxPids(string dir)
        {
            var res = new HashSet<int>();
            try
            {
                var psi = new ProcessStartInfo(System.IO.Path.Combine(dir, "Start.exe"), $"/box:{Box} /listpids") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true };
                using (var p = Process.Start(psi))
                {
                    string o = p.StandardOutput.ReadToEnd(); p.WaitForExit(10000);
                    var nums = o.Split(new[] { '\r', '\n', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries).Select(x => int.TryParse(x, out int n) ? n : -1).Where(n => n > 0).ToList();
                    // first number is the count, the rest are PIDs
                    if (nums.Count > 0 && nums[0] == nums.Count - 1) nums.RemoveAt(0);
                    foreach (var n in nums) res.Add(n);
                }
            }
            catch { }
            return res;
        }

        /// Full report of the auto-isolation state, for the user to read or copy.
        public static string Diagnose()
        {
            var sb = new StringBuilder();
            sb.AppendLine("Hunter Block — " + L.T("تشخيص العزل", "isolation diagnostics") + "  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("Windows " + Environment.OSVersion.Version + (Environment.Is64BitOperatingSystem ? " x64" : " x86"));
            var dir = SandboxieDir();
            sb.AppendLine("Sandboxie: " + (dir ?? L.T("مش متثبت", "NOT INSTALLED")));
            if (dir == null) return sb.ToString();
            try { sb.AppendLine("Version: " + FileVersionInfo.GetVersionInfo(System.IO.Path.Combine(dir, "Start.exe")).ProductVersion); } catch { }

            foreach (var ini in new[] { System.IO.Path.Combine(dir, "Sandboxie.ini"), System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Sandboxie.ini") }.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (!File.Exists(ini)) { sb.AppendLine("ini: " + ini + "  (—)"); continue; }
                sb.AppendLine("ini: " + ini);
                try
                {
                    var lines = File.ReadAllLines(ini, Encoding.Unicode);
                    if (!lines.Any(l => l.Contains("["))) lines = File.ReadAllLines(ini);
                    int i = Array.FindIndex(lines, l => l.Trim().Equals("[" + Box + "]", StringComparison.OrdinalIgnoreCase));
                    if (i < 0) sb.AppendLine("   [" + Box + "] " + L.T("مش موجود في الملف ده", "not in this file"));
                    else for (int j = i; j < lines.Length && (j == i || !lines[j].TrimStart().StartsWith("[")); j++) if (lines[j].Trim() != "") sb.AppendLine("   " + lines[j]);
                }
                catch (Exception ex) { sb.AppendLine("   " + ex.Message); }
            }

            sb.AppendLine("SandMan/SbieCtrl " + L.T("شغال: ", "running: ") + (SandboxieUiRunning() ? "✔" : "✖  " + L.T("(البرواز الأحمر مش هيظهر من غيره)", "(no red border without it)")));
            foreach (var set in new[] { "ForceProcess", "ForceFolder", "BorderColor", "BoxNameTitle", "Enabled", "OpenPrintSpooler", "AllowSpoolerPrintToFile", "OpenFilePath", "SpecialImages" })
            {
                try { sb.AppendLine($"SbieIni query {Box} {set}: " + string.Join(" | ", Query(dir, set))); }
                catch (Exception ex) { sb.AppendLine($"SbieIni query {Box} {set}: ⚠ " + ex.Message.Replace("\n", " ")); }
            }

            var forced = Forced();
            sb.AppendLine("forced.txt: " + (forced.Count == 0 ? "—" : string.Join(" | ", forced.Select(f => f.ToString()))));

            var box = BoxPids(dir);
            sb.AppendLine(L.T("عمليات جوه الصندوق: ", "Processes in the box: ") + box.Count);
            foreach (var pr in Process.GetProcesses())
            {
                try
                {
                    string path = Net.ProcPath(pr.Id);
                    bool inBox = box.Contains(pr.Id);
                    bool ours = path != null && forced.Any(i => i.IsFolder ? Under(path, i.Path) : string.Equals(System.IO.Path.GetFileName(path), i.SbieValue, StringComparison.OrdinalIgnoreCase));
                    if (inBox || ours)
                        sb.AppendLine($"   {(inBox ? "✔ " + L.T("جوه", "IN ") : "✖ " + L.T("برّه", "OUT"))}  PID {pr.Id}  {path ?? pr.ProcessName}");
                }
                catch { }
                finally { pr.Dispose(); }
            }
            return sb.ToString();
        }

        /// Brings the NetBlocker box up to date (e.g. border mode) when it is in use. Quiet; for app start.
        public static void RefreshBoxSettings()
        {
            var dir = SandboxieDir(); if (dir == null || Forced().Count == 0) return;
            try { RemoveUnsafe(); } catch (Exception ex) { Store.Log("remove unsafe isolation: " + ex.Message); }
            try { ConfigureBoxChecked(dir); Reload(dir); } catch (Exception ex) { Store.Log("Sandboxie settings refresh: " + ex.Message); }
        }

        /// The coloured border is drawn by Sandboxie's own window app (SandMan / SbieCtrl), not by the driver.
        public static bool SandboxieUiRunning() =>
            Process.GetProcessesByName("SandMan").Length > 0 || Process.GetProcessesByName("SbieCtrl").Length > 0;

        public static void RemoveAllForced()
        {
            var dir = SandboxieDir();
            if (dir != null)
            {
                foreach (var it in Forced()) try { SbieChecked(dir, $"delete {Box} {it.SbieName} {Q(it.SbieValue)}"); } catch { }
                Reload(dir);
            }
            try { File.Delete(ForcedFile); } catch { }
        }

        static void ConfigureBoxChecked(string dir)
        {
            SbieChecked(dir, $"set {Box} Enabled y");
            SbieChecked(dir, $"set {Box} ClosedFilePath InternetAccessDevices");
            SbieChecked(dir, $"set {Box} NetworkAccess *,Block");
            SbieChecked(dir, $"set {Box} BlockNetworkFiles y");
            SbieChecked(dir, $"set {Box} BoxNameTitle y");
            SbieChecked(dir, $"set {Box} BorderColor #FF3B3B,on,6");
            // no "SBIE1307 Program cannot access the Internet" pop-ups: blocking the internet is the point of this box
            SbieChecked(dir, $"set {Box} NotifyInternetAccessDenied n");
            // Acrobat's newer tools (Compare Files, Combine, the Tools pane) run in AcroCEF.exe / RdrCEF.exe, which are
            // Chromium-based. Sandboxie must treat them as Chromium or they quit at once and Acrobat falls back to its start page.
            foreach (var img in new[] { "chrome,AcroCEF.exe", "chrome,RdrCEF.exe" })
            {
                try { SbieChecked(dir, $"delete {Box} SpecialImages {img}"); } catch { }
                try { SbieChecked(dir, $"append {Box} SpecialImages {img}"); } catch (Exception ex) { Store.Log("SpecialImages " + img + ": " + ex.Message); }
            }
            // printing goes through the Windows print spooler (outside the box), so the internet stays blocked
            // AllowSpoolerPrintToFile: "Microsoft Print to PDF" / "Adobe PDF" / XPS write the file through the spooler
            // the app writes the spool data (EMF/XPS) into spool\PRINTERS; if that write lands inside the box
            // the spooler (outside) reads nothing and prints/saves a blank page, so that folder must be open
            const string spool = "%SystemRoot%\\System32\\spool\\PRINTERS\\*";
            try { SbieChecked(dir, $"delete {Box} OpenFilePath {Q(spool)}"); } catch { }
            if (Options.AllowPrint)
            {
                SbieChecked(dir, $"set {Box} OpenPrintSpooler y");
                SbieChecked(dir, $"set {Box} AllowSpoolerPrintToFile y");
                SbieChecked(dir, $"append {Box} OpenFilePath {Q(spool)}");
            }
            else
            {
                try { SbieChecked(dir, $"set {Box} OpenPrintSpooler n"); } catch { }
                try { SbieChecked(dir, $"set {Box} AllowSpoolerPrintToFile n"); } catch { }
            }
        }

        public static void ApplyPrintSetting()
        {
            var dir = SandboxieDir(); if (dir == null) return;
            try { ConfigureBoxChecked(dir); Reload(dir); } catch (Exception ex) { Store.Log("Sandboxie print setting: " + ex.Message); }
        }

        static void Reload(string dir) =>
            Process.Start(new ProcessStartInfo(Path.Combine(dir, "Start.exe"), "/reload") { UseShellExecute = false, CreateNoWindow = true })?.WaitForExit(10000);


        public static void RunInSandboxie(string exe)
        {
            var dir = SandboxieDir() ?? throw new Exception("Sandboxie not installed");
            ConfigureBoxChecked(dir); Reload(dir);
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
