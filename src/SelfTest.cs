using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace NetBlocker
{
    class TestStep { public string Name; public bool Pass; public string Detail; }

    static class SelfTest
    {
        static readonly string[] Urls = { "https://www.google.com", "https://www.microsoft.com", "https://1.1.1.1" };

        // returns true if the exe could reach the internet
        static bool Online(string curl, out string detail)
        {
            foreach (var url in Urls)
            {
                try
                {
                    var psi = new ProcessStartInfo(curl, $"-s -o NUL -w \"%{{http_code}}\" --max-time 8 --connect-timeout 6 {url}")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                    using (var p = Process.Start(psi))
                    {
                        string o = p.StandardOutput.ReadToEnd();
                        p.WaitForExit(15000);
                        if (p.ExitCode == 0 && o.Trim('"').Trim() != "000") { detail = $"{url} → HTTP {o.Trim('"')}"; return true; }
                        detail = $"{url} → curl exit {p.ExitCode}";
                    }
                }
                catch (Exception ex) { detail = ex.Message; }
            }
            detail = L.T("فشل الاتصال بكل المواقع", "All connection attempts failed");
            return false;
        }

        public static List<TestStep> Run(Action<string> progress)
        {
            var steps = new List<TestStep>();
            void Add(string name, bool pass, string d) { steps.Add(new TestStep { Name = name, Pass = pass, Detail = d }); progress?.Invoke((pass ? "✔ " : "✘ ") + name); }

            string sysCurl = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "curl.exe");
            if (!File.Exists(sysCurl)) { Add(L.T("وجود curl.exe في الويندوز", "curl.exe present in Windows"), false, sysCurl); return steps; }

            string dir = Path.Combine(Store.Dir, "selftest");
            string sub = Path.Combine(dir, "sub");
            string exe = Path.Combine(dir, "nb_probe.exe");
            string exe2 = Path.Combine(sub, "nb_probe2.exe");
            try
            {
                Cleanup(dir);
                Directory.CreateDirectory(sub);
                File.Copy(sysCurl, exe, true);
                string d;

                // 1. baseline
                bool on = Online(exe, out d);
                Add(L.T("1. الاتصال قبل الحظر (لازم ينجح)", "1. Online before block (must succeed)"), on, d);
                if (!on) { Add(L.T("الجهاز مش متصل بالنت أصلاً — الاختبار محتاج نت شغال", "This PC has no internet — the test needs a working connection"), false, ""); return steps; }

                // 2. block
                Firewall.Block(exe, "selftest");
                Thread.Sleep(800);
                var map = Firewall.Map();
                bool hasRules = map.TryGetValue(Path.GetFullPath(exe), out var e) && e.Rules.Count == 2;
                Add(L.T("2. إنشاء قاعدتين (دخول + خروج)", "2. Two rules created (in + out)"), hasRules, hasRules ? string.Join(" | ", e.Rules) : "missing");
                on = Online(exe, out d);
                Add(L.T("3. الاتصال بعد الحظر (لازم يفشل)", "3. Online after block (must FAIL)"), !on, d);

                // 3. other programs still have internet
                bool sysOk = Online(sysCurl, out d);
                Add(L.T("4. باقي البرامج لسه بتوصل للنت", "4. Other programs still online"), sysOk, d);

                // 4. pause
                Firewall.SetEnabled(new[] { exe }, false); Thread.Sleep(800);
                on = Online(exe, out d);
                Add(L.T("5. بعد الإيقاف المؤقت (لازم ينجح)", "5. Online while paused (must succeed)"), on, d);

                // 5. resume
                Firewall.SetEnabled(new[] { exe }, true); Thread.Sleep(800);
                on = Online(exe, out d);
                Add(L.T("6. بعد إعادة التفعيل (لازم يفشل)", "6. Online after resume (must FAIL)"), !on, d);

                // 6. unblock
                Firewall.Unblock(new[] { exe }); Thread.Sleep(800);
                on = Online(exe, out d);
                Add(L.T("7. بعد السماح (لازم ينجح)", "7. Online after allow (must succeed)"), on, d);

                // 7. folder block + rescan catches new exe
                Firewall.BlockFolder(dir, false);
                on = Online(exe, out d);
                Add(L.T("8. حظر الفولدر كامل (لازم يفشل)", "8. Folder block (must FAIL)"), !on, d);
                File.Copy(sysCurl, exe2, true);
                bool before = Online(exe2, out d);
                int n = Firewall.BlockFolder(dir, false); Thread.Sleep(800);
                bool after = Online(exe2, out var d2);
                Add(L.T("9. ملف جديد اتضاف للفولدر واتمسك بالفحص", "9. New exe in folder caught by rescan"), before && !after && n == 1,
                    L.T($"قبل الفحص: {(before ? "متصل" : "مقطوع")} ، بعد الفحص: {(after ? "متصل" : "مقطوع")} ، ملفات جديدة: {n}", $"before: {(before ? "online" : "offline")}, after: {(after ? "online" : "offline")}, new: {n}"));
            }
            catch (Exception ex) { Add(L.T("خطأ غير متوقع", "Unexpected error"), false, ex.Message); }
            finally
            {
                try
                {
                    var map = Firewall.Map();
                    Firewall.Unblock(map.Values.Where(v => v.Source == "selftest" || v.Program.StartsWith(dir, StringComparison.OrdinalIgnoreCase)).Select(v => v.Program).ToList());
                    bool clean = !Firewall.Map().Keys.Any(k => k.StartsWith(dir, StringComparison.OrdinalIgnoreCase));
                    Add(L.T("10. تنظيف قواعد الاختبار", "10. Test rules cleaned up"), clean, "");
                }
                catch (Exception ex) { Add(L.T("10. تنظيف قواعد الاختبار", "10. Test rules cleaned up"), false, ex.Message); }
                Cleanup(dir);
            }
            return steps;
        }

        static void Cleanup(string dir)
        {
            for (int i = 0; i < 5; i++) { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); return; } catch { Thread.Sleep(300); } }
        }
    }
}
