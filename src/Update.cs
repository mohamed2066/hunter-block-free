using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace NetBlocker
{
    /// Update check against the official site. It sends one plain GET for a small JSON file:
    /// no ID, no statistics, nothing about the PC. Nothing is installed without the user's click.
    class UpdateInfo
    {
        public Version Version; public string Url, Sha256, NotesAr, NotesEn;
        public string Notes => L.T(NotesAr, NotesEn);
    }

    static class Updater
    {
        public const string ManifestUrl = "https://hunterblockapp.github.io/version.json";
        public const string SiteUrl = "https://hunterblockapp.github.io";

        static string F => Path.Combine(Store.Dir, "update.txt");

        public static Version Current => typeof(Updater).Assembly.GetName().Version;
        public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

        public static bool AutoCheck { get => Options.Get("autoUpdateCheck", true); set => Options.Set("autoUpdateCheck", value); }

        static string Read(string key)
        {
            try { foreach (var l in File.ReadAllLines(F)) if (l.StartsWith(key + "=")) return l.Substring(key.Length + 1); } catch { }
            return null;
        }
        static void Write(string key, string val)
        {
            try
            {
                var lines = File.Exists(F) ? new System.Collections.Generic.List<string>(File.ReadAllLines(F)) : new System.Collections.Generic.List<string>();
                lines.RemoveAll(l => l.StartsWith(key + "="));
                lines.Add(key + "=" + val);
                Directory.CreateDirectory(Store.Dir); File.WriteAllLines(F, lines);
            }
            catch { }
        }

        public static string SkippedVersion { get => Read("skip"); set => Write("skip", value); }
        static DateTime LastCheck
        {
            get => DateTime.TryParse(Read("last"), null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) ? d : DateTime.MinValue;
            set => Write("last", value.ToString("o"));
        }

        /// Automatic check: at most once a day, and never for a version the user chose to skip.
        public static bool DueForAutoCheck => AutoCheck && (DateTime.UtcNow - LastCheck).TotalHours >= 20;

        static HttpClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var c = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            c.DefaultRequestHeaders.UserAgent.ParseAdd("HunterBlock/" + CurrentText);
            return c;
        }

        static string J(string json, string key)
        {
            var m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }

        /// Returns the newer release, or null when this is already the latest. Throws on network errors.
        public static async Task<UpdateInfo> CheckAsync()
        {
            string json;
            using (var c = Client()) json = await c.GetStringAsync(ManifestUrl + "?t=" + DateTime.UtcNow.Ticks).ConfigureAwait(false);
            LastCheck = DateTime.UtcNow;
            if (!Version.TryParse(J(json, "version") ?? "", out var v)) throw new Exception(L.T("ملف التحديث على الموقع مش مفهوم.", "The update file on the site could not be read."));
            var info = new UpdateInfo { Version = v, Url = J(json, "url"), Sha256 = (J(json, "sha256") ?? "").ToLowerInvariant(), NotesAr = J(json, "notes_ar") ?? "", NotesEn = J(json, "notes_en") ?? "" };
            var cur = new Version(Current.Major, Current.Minor, Math.Max(0, Current.Build));
            var nv = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            return nv > cur ? info : null;
        }

        static bool IsOfficial(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.Host.Equals("hunterblockapp.github.io", StringComparison.OrdinalIgnoreCase);

        /// Downloads the installer, checks its SHA-256 and starts it. The installer closes this app itself.
        public static async Task DownloadAndRunAsync(UpdateInfo info, IProgress<int> progress)
        {
            if (!IsOfficial(info.Url)) throw new Exception(L.T("لينك التحديث مش من الموقع الرسمي، فاتلغى.", "The update link is not on the official site, so it was refused."));
            string file = Path.Combine(Path.GetTempPath(), "HunterBlockFree-Setup-" + info.Version + ".exe");
            using (var c = Client())
            using (var resp = await c.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
            {
                resp.EnsureSuccessStatusCode();
                long total = resp.Content.Headers.ContentLength ?? -1, got = 0;
                using (var src = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var dst = File.Create(file))
                {
                    var buf = new byte[81920]; int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length).ConfigureAwait(false)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n).ConfigureAwait(false);
                        got += n; if (total > 0) progress?.Report((int)(got * 100 / total));
                    }
                }
            }
            if (!string.IsNullOrEmpty(info.Sha256))
            {
                string h; using (var s = File.OpenRead(file)) using (var sha = SHA256.Create()) h = BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
                if (h != info.Sha256) { try { File.Delete(file); } catch { } throw new Exception(L.T("الملف اللي اتحمّل مش مطابق للأصلي (SHA-256)، فاتمسح ومااتثبتش.", "The downloaded file does not match the original (SHA-256); it was deleted and not run.")); }
            }
            Store.Log(L.T("تحديث: تشغيل ملف التثبيت ", "Update: running installer ") + info.Version);
            Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
        }
    }
}
