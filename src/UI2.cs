using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetBlocker
{
    partial class MainForm
    {
        DataGridView gAct, gDns;
        ComboBox fApp, fType; TextBox sAct;
        Label guardStatus; FlatBtn bGuardOn, bGuardOff;
        List<ActivityItem> actCache = new List<ActivityItem>();
        DateTime actStamp = DateTime.MinValue;

        Label SectionTitle(string t) => new Label { Text = t, Dock = DockStyle.Top, Height = 34, Font = Theme.F(12f, true), ForeColor = Theme.Text, TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
        Label Note(string t, int h = 26) => new Label { Text = t, Dock = DockStyle.Top, Height = h, ForeColor = Theme.Muted, Font = Theme.F(9.5f), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };

        // ================================================================ Activity page
        Control BuildActivityPage()
        {
            var page = new Panel { BackColor = Theme.Bg };
            var tb = Toolbar();
            var bRef = new FlatBtn(L.T("⟳  تحديث", "⟳  Refresh"), Theme.Neutral);
            var bExp = new FlatBtn(L.T("⬆  تصدير CSV", "⬆  Export CSV"), Theme.Neutral);
            var bClr = new FlatBtn(L.T("🗑  مسح السجل", "🗑  Clear"), Theme.Neutral);
            fType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, BackColor = Theme.Card, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat, Margin = new Padding(10, 8, 4, 4), Font = Theme.F(10f) };
            fApp = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 210, BackColor = Theme.Card, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat, Margin = new Padding(4, 8, 4, 4), Font = Theme.F(10f) };
            fType.Items.Add(L.T("كل الأحداث", "All events"));
            foreach (var t in new[] { Activity.ConnBlocked, Activity.Dns, Activity.Child, Activity.Killed, Activity.Started, Activity.Info }) fType.Items.Add(Activity.TypeName(t));
            fType.SelectedIndex = 0;
            fApp.Items.Add(L.T("كل البرامج", "All programs")); fApp.SelectedIndex = 0;
            tb.Controls.AddRange(new Control[] { bRef, bExp, bClr, fType, fApp });
            sAct = SearchBox(FillActivity);
            var sr = SearchRow(sAct);

            gAct = MakeGrid();
            gAct.Columns.Add(Col("Time", L.T("الوقت", "Time"), 19));
            gAct.Columns.Add(Col("Type", L.T("الحدث", "Event"), 16));
            gAct.Columns.Add(Col("App", L.T("البرنامج", "Program"), 15));
            gAct.Columns.Add(Col("Detail", L.T("التفاصيل", "Details"), 50));
            gAct.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Info((string)gAct.Rows[e.RowIndex].Cells["Detail"].Value); };

            fType.SelectedIndexChanged += (s, e) => FillActivity();
            fApp.SelectedIndexChanged += (s, e) => FillActivity();
            bRef.Click += (s, e) => LoadActivity(true);
            bClr.Click += (s, e) => { if (Confirm(L.T("مسح سجل النشاط كله؟", "Clear the whole activity log?"))) { Activity.Clear(); LoadActivity(true); } };
            bExp.Click += (s, e) =>
            {
                using (var d = new SaveFileDialog { Filter = "CSV (*.csv)|*.csv", FileName = "HunterBlock-activity.csv" })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    var sb = new StringBuilder("Time,Event,Program,Details\r\n");
                    foreach (var a in Filtered()) sb.AppendLine(string.Join(",", new[] { a.Time.ToString("yyyy-MM-dd HH:mm:ss"), a.Type, a.App, a.Detail }.Select(x => "\"" + (x ?? "").Replace("\"", "\"\"") + "\"")));
                    File.WriteAllText(d.FileName, sb.ToString(), new UTF8Encoding(true));
                    Status(L.T("✔ تم التصدير.", "✔ Exported."));
                }
            };
            var hint = Note(L.T("💡 السجل ده بيتملى من خدمة الحماية القصوى. لازم تكون مفعّلة من صفحة (الحماية). دبل كليك على أي سطر يوريك التفاصيل كاملة.", "💡 Filled by the Maximum-protection guard (enable it on the Protection page). Double-click a row for full details."));
            hint.Dock = DockStyle.Bottom;
            page.Controls.Add(Card(gAct)); page.Controls.Add(hint); page.Controls.Add(sr); page.Controls.Add(tb);
            return page;
        }

        void LoadActivity(bool force = false)
        {
            if (gAct == null) return;
            DateTime stamp = DateTime.MinValue;
            try { stamp = File.Exists(Activity.FilePath) ? File.GetLastWriteTime(Activity.FilePath) : DateTime.MinValue; } catch { }
            if (!force && stamp == actStamp) return;
            actStamp = stamp;
            Task.Run(() => Activity.Read()).ContinueWith(t =>
            {
                if (gAct.IsDisposed) return;
                actCache = t.Result;
                var sel = fApp.SelectedIndex > 0 ? (string)fApp.SelectedItem : null;
                var apps = actCache.Select(a => a.App).Where(a => !string.IsNullOrEmpty(a)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(a => a).ToList();
                fApp.BeginUpdate(); fApp.Items.Clear(); fApp.Items.Add(L.T("كل البرامج", "All programs")); foreach (var a in apps) fApp.Items.Add(a);
                fApp.SelectedIndex = sel != null && apps.Contains(sel) ? fApp.Items.IndexOf(sel) : 0; fApp.EndUpdate();
                FillActivity();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        IEnumerable<ActivityItem> Filtered()
        {
            string[] types = { null, Activity.ConnBlocked, Activity.Dns, Activity.Child, Activity.Killed, Activity.Started, Activity.Info };
            string type = fType.SelectedIndex > 0 ? types[fType.SelectedIndex] : null;
            string app = fApp.SelectedIndex > 0 ? (string)fApp.SelectedItem : null;
            string q = sAct.Text.Trim();
            return actCache.Where(a => (type == null || a.Type == type) && (app == null || string.Equals(a.App, app, StringComparison.OrdinalIgnoreCase))
                && (q == "" || (a.Detail ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (a.App ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0));
        }

        void FillActivity()
        {
            if (gAct == null) return;
            gAct.SuspendLayout(); gAct.Rows.Clear();
            int n = 0, conns = 0, dns = 0;
            foreach (var a in Filtered())
            {
                if (a.Type == Activity.ConnBlocked) conns++; if (a.Type == Activity.Dns) dns++;
                if (n++ >= 1500) continue;
                int i = gAct.Rows.Add(a.Time.ToString("yyyy-MM-dd  HH:mm:ss"), Activity.TypeName(a.Type), a.App, a.Detail);
                var c = gAct.Rows[i].Cells["Type"].Style;
                c.ForeColor = a.Type == Activity.ConnBlocked ? Theme.Red : a.Type == Activity.Dns ? Theme.AccentHi : a.Type == Activity.Killed ? Theme.Amber : a.Type == Activity.Child ? Theme.Amber : Theme.Green;
                c.Font = Theme.F(9.5f, true);
            }
            gAct.ResumeLayout();
            if (currentPage == "activity")
                Status(L.T($"الأحداث: {n}   |   اتصالات اتمنعت: {conns}   |   مواقع DNS اتحظرت: {dns}", $"Events: {n}   |   Connections blocked: {conns}   |   DNS names sinkholed: {dns}"));
        }

        // ================================================================ Protection page
        Control BuildProtectionPage()
        {
            var page = new Panel { BackColor = Theme.Bg };

            // --- guard box
            var guardBox = new Panel { Dock = DockStyle.Top, Height = 250, BackColor = Theme.Card, Padding = new Padding(18, 10, 18, 10) };
            guardStatus = new Label { Dock = DockStyle.Top, Height = 34, Font = Theme.F(12.5f, true), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
            var gDesc = Note(L.T("خدمة بتشتغل مع الويندوز من أول ما يفتح، حتى لو Hunter Block مقفول، وبتسجل كل اتصال اتمنع للبرامج اللي انت اخترتها. الاختيارات اللي تحت إضافية ومقفولة لحد ما تعلّم عليها بنفسك.",
                                 "Runs with Windows from boot, even when Hunter Block is closed, and records every blocked connection of the programs you chose. The options below are extras, off until you turn them on."), 44);
            var opts = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 96, FlowDirection = FlowDirection.TopDown, BackColor = Theme.Card, RightToLeft = RightToLeft, WrapContents = false };
            CheckBox Opt(string t, bool v, Action<bool> set)
            {
                var c = new CheckBox { Text = t, Checked = v, AutoSize = true, ForeColor = Theme.Text, Font = Theme.F(10f), Margin = new Padding(0, 3, 0, 3), RightToLeft = RightToLeft };
                c.CheckedChanged += (s, e) => { set(c.Checked); Store.Log("option: " + t + " = " + c.Checked); };
                return c;
            }
            opts.Controls.Add(Opt(L.T("حظر DNS: المواقع اللي يسأل عنها برنامج محظور تتقفل في hosts  ⚠ بتتقفل على الجهاز كله، حتى المتصفح", "DNS sinkhole: names looked up by blocked programs go to hosts  ⚠ blocks them for the whole PC, browser included"), Options.BlockDns, v => Options.BlockDns = v));
            opts.Controls.Add(Opt(L.T("حظر تلقائي لأي برنامج يشغّله برنامج محظور", "Auto-block any program launched by a blocked program"), Options.BlockChildren, v => Options.BlockChildren = v));
            opts.Controls.Add(Opt(L.T("إغلاق PowerShell و cmd والمتصفحات وأدوات الويندوز لو برنامج محظور شغّلها", "Kill PowerShell, cmd, browsers and Windows tools launched by a blocked program"), Options.KillHelpers, v => Options.KillHelpers = v));
            var gBtns = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            bGuardOn = new FlatBtn(L.T("🛡  تفعيل الحماية القصوى", "🛡  Enable maximum protection"), Theme.Green);
            bGuardOff = new FlatBtn(L.T("إيقاف الحماية القصوى", "Disable maximum protection"), Theme.Neutral);
            gBtns.Controls.AddRange(new Control[] { bGuardOn, bGuardOff });
            guardBox.Controls.Add(gBtns); guardBox.Controls.Add(opts); guardBox.Controls.Add(gDesc); guardBox.Controls.Add(guardStatus);

            bGuardOn.Click += (s, e) => Run(L.T("جاري التفعيل...", "Enabling..."), () => { Guard.Install(Application.ExecutablePath); System.Threading.Thread.Sleep(2500); return L.T("✔ الحماية القصوى شغالة.", "✔ Maximum protection is running."); }, UpdateGuardStatus);
            bGuardOff.Click += (s, e) =>
            {
                if (!Confirm(L.T("إيقاف الحماية القصوى؟ حظر البرامج اللي اخترتها هيفضل شغال عادي، بس سجل الاتصالات الممنوعة هيقف.", "Disable maximum protection? Your selected blocks stay; only the blocked-connection log stops."))) return;
                Run(L.T("جاري الإيقاف...", "Disabling..."), () => { Guard.Uninstall(); return L.T("تم الإيقاف.", "Disabled."); }, UpdateGuardStatus);
            };

            // --- isolation box
            var isoBox = new Panel { Dock = DockStyle.Top, Height = 132 + 300 + 38 + 48, BackColor = Theme.Card, Padding = new Padding(18, 8, 18, 8) };
            var isoBtns = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var bSbie = new FlatBtn(L.T("📦  تشغيل برنامج في Sandboxie", "📦  Run a program in Sandboxie"), Theme.Accent);
            var bWsb = new FlatBtn(L.T("🖥  تشغيل في Windows Sandbox", "🖥  Run in Windows Sandbox"), Theme.Accent);
            var cbPrint = new CheckBox { Text = L.T("🖨 السماح بالطباعة وحفظ PDF للبرامج المعزولة (النت يفضل مقفول)", "🖨 Allow printing and Print-to-PDF from isolated programs (internet stays blocked)"), Checked = Options.AllowPrint, AutoSize = true, ForeColor = Theme.Text, Font = Theme.F(10f), Margin = new Padding(0, 10, 0, 0) };
            cbPrint.CheckedChanged += (s, e) => { Options.AllowPrint = cbPrint.Checked; System.Threading.Tasks.Task.Run(() => Isolation.ApplyPrintSetting()); };
            isoBtns.Controls.AddRange(new Control[] { bSbie, bWsb });
            var printRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            printRow.Controls.Add(cbPrint);
            bSbie.Click += (s, e) => { var f = PickExe(); if (f != null) RunIsolated(f, false); };
            bWsb.Click += (s, e) => { var f = PickExe(); if (f != null) RunIsolated(f, true); };
            // auto-isolation list (Sandboxie ForceProcess)
            var autoTb = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 96, BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var bAutoAdd = new FlatBtn(L.T("＋  إضافة برنامج يشتغل معزول تلقائياً", "＋  Always run a program isolated"), Theme.Accent);
            var bAutoDel = new FlatBtn(L.T("✖  إلغاء العزل التلقائي للمحدد", "✖  Stop auto-isolating selected"), Theme.Neutral);
            var bDiag = new FlatBtn(L.T("🩺  تشخيص العزل", "🩺  Diagnose isolation"), Theme.Neutral);
            bDiag.Click += (s, e) => ShowDiagnostics();
            var bAutoAll = new FlatBtn(L.T("🧹  إلغاء كل العزل", "🧹  Remove all isolation"), Theme.Red);
            bAutoAll.Click += (s, e) =>
            {
                if (busy || !Confirm(L.T("هيتشال العزل التلقائي عن كل البرامج، وأي حاجة مضافة في صندوق Hunter Block هتتمسح (حتى لو اتضافت من برّه البرنامج). متأكد؟",
                                          "Auto-isolation will be removed for every program, including anything added to the Hunter Block box outside this app. Continue?"))) return;
                Run(L.T("جاري إلغاء كل العزل...", "Removing all isolation..."), () => { int n = Isolation.RemoveAllIsolation(); return L.T($"✔ اتشال كل العزل ({n} إعداد).", $"✔ All isolation removed ({n} setting(s))."); },
                    () => { FillAuto(); FillInstalled(); FillBlocked(); OfferCloseBox(); });
            };
            autoTb.Controls.AddRange(new Control[] { bAutoAdd, bAutoDel, bAutoAll, bDiag });
            gAuto = MakeGrid();
            gAuto.Columns.Add(Col("Name", L.T("البرنامج", "Program"), 30));
            gAuto.Columns.Add(Col("Path", L.T("المسار", "Path"), 70));
            var autoCard = Card(gAuto); autoCard.Dock = DockStyle.Top; autoCard.Height = 150;
            bAutoAdd.Click += (s, e) => { var f = PickExe(); if (f != null) AutoIsolateExes(new[] { f }, true); };
            bAutoDel.Click += (s, e) =>
            {
                var sel = gAuto.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Tag as Isolation.ForcedItem).Where(x => x != null).ToList();
                if (sel.Count > 0) SetAutoIsolate(() => sel, false);
            };
            isoBox.Controls.Add(autoCard);
            isoBox.Controls.Add(autoTb);
            isoBox.Controls.Add(Note(L.T("⚡ العزل التلقائي: البرامج دي هتشتغل جوه Sandboxie من غير نت كل مرة تفتحها بالطريقة العادية (أيقونة، دبل كليك، أي حاجة) — من غير ما تدوس أي زرار.",
                                         "⚡ Auto-isolation: these programs start inside Sandboxie, offline, every time you open them normally (shortcut, double-click, anything) — no button needed."), 44));
            isoBox.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8, BackColor = Theme.Card });
            isoBox.Controls.Add(printRow);
            isoBox.Controls.Add(isoBtns);
            isoBox.Controls.Add(Note(L.T("Sandboxie: البرنامج يشتغل في صندوق، ميقدرش يعدّل ملفاتك ولا الريجستري، ومن غير نت.   Windows Sandbox: جهاز مؤقت من غير كارت شبكة بيتمسح لما تقفله (للبرامج اللي مش محتاجة تتثبت).",
                                         "Sandboxie: runs in a box that can't change your files or registry, with no network.   Windows Sandbox: a disposable VM with no network adapter (for portable programs)."), 44));
            isoBox.Controls.Add(SectionTitle(L.T("العزل الكامل", "Full isolation")));

            // --- DNS list
            var dnsTb = Toolbar();
            var bDnsDel = new FlatBtn(L.T("✔  إلغاء حظر المحدد", "✔  Unblock selected"), Theme.Green);
            var bDnsAdd = new FlatBtn(L.T("＋  حظر موقع يدوياً", "＋  Block a domain"), Theme.Accent);
            var bDnsRef = new FlatBtn(L.T("⟳  تحديث", "⟳  Refresh"), Theme.Neutral);
            dnsTb.Controls.AddRange(new Control[] { bDnsAdd, bDnsDel, bDnsRef });
            gDns = MakeGrid();
            gDns.Columns.Add(Col("Dom", L.T("الموقع", "Domain"), 45));
            gDns.Columns.Add(Col("App", L.T("طلبه برنامج", "Requested by"), 30));
            gDns.Columns.Add(Col("Date", L.T("التاريخ", "Date"), 25));
            bDnsRef.Click += (s, e) => FillDns();
            bDnsDel.Click += (s, e) =>
            {
                var sel = gDns.SelectedRows.Cast<DataGridViewRow>().Select(r => (string)r.Cells["Dom"].Value).ToList(); if (sel.Count == 0) return;
                Run(L.T("جاري التعديل...", "Updating..."), () => { Hosts.Remove(sel); return L.T("✔ تم.", "✔ Done."); }, FillDns);
            };
            bDnsAdd.Click += (s, e) =>
            {
                var d = AskText(L.T("اكتب اسم الموقع اللي عاوز تحظره (مثال: license.example.com)", "Domain to block (e.g. license.example.com)"));
                if (string.IsNullOrWhiteSpace(d)) return;
                if (!Hosts.IsBlockable(d)) { Info(L.T("الاسم ده مش صحيح.", "That isn't a valid domain name.")); return; }
                Run(L.T("جاري الحظر...", "Blocking..."), () => { Hosts.Add(new[] { d }, L.T("يدوي", "manual")); return L.T("✔ تم.", "✔ Done."); }, FillDns);
            };
            var dnsWrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(0, 10, 0, 0) };
            dnsWrap.Controls.Add(Card(gDns)); dnsWrap.Controls.Add(dnsTb);
            dnsWrap.Controls.Add(Note(L.T("🔒 وضع التعلّم بدون أي تسريب: افصل النت، شغّل البرنامج المحظور واستعمله شوية، وكل المواقع اللي بيدور عليها هتتحظر هنا من غير ولا طلب واحد يخرج. بعدين رجّع النت.",
                                          "🔒 Zero-leak learning: disconnect the internet, run the blocked program for a while, and every name it looks up lands here without a single query leaving the PC. Then reconnect."), 44));
            dnsWrap.Controls.Add(SectionTitle(L.T("المواقع المحظورة في DNS", "Sinkholed domains (DNS)")));

            var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Bg };
            var spacer1 = new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Theme.Bg };
            dnsWrap.Dock = DockStyle.Top; dnsWrap.Height = 420;
            scroll.Controls.Add(dnsWrap); scroll.Controls.Add(spacer1); scroll.Controls.Add(isoBox); scroll.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 12, BackColor = Theme.Bg }); scroll.Controls.Add(guardBox);
            page.Controls.Add(scroll);
            return page;
        }

        DataGridView gAuto;

        void FillAuto()
        {
            if (gAuto == null) return;
            gAuto.Rows.Clear();
            foreach (var f in Isolation.Forced())
            {
                int i = gAuto.Rows.Add((f.IsFolder ? "📁 " : "⚙ ") + Path.GetFileName(f.Path.TrimEnd('\\')), f.Path);
                gAuto.Rows[i].Tag = f;
            }
        }

        // items == null → work out the items in the background from the apps/exes given.
        void SetAutoIsolate(Func<List<Isolation.ForcedItem>> makeItems, bool on)
        {
            if (busy) return;
            if (Isolation.SandboxieDir() == null)
            {
                if (Confirm(L.T("العزل التلقائي محتاج Sandboxie، وهو مش متثبت. شغّل ملف تثبيت Hunter Block تاني وسيب علامة \"Sandboxie Classic\" متعلّمة، وهو هيثبّته لوحده. تحب تفتح صفحة التحميل؟",
                                "Auto-isolation needs Sandboxie, which is not installed. Run the Hunter Block setup again with \"Sandboxie Classic\" ticked and it installs it for you. Open the download page?")))
                    Process.Start(Updater.SiteUrl);
                return;
            }
            busy = true; UseWaitCursor = true; Status("⏳ " + L.T("جاري تعديل إعدادات Sandboxie...", "Updating Sandboxie settings..."));
            List<Isolation.ForcedItem> items = null; List<string> running = null; string error = null;
            Task.Run(() =>
            {
                try
                {
                    items = makeItems() ?? new List<Isolation.ForcedItem>();
                    if (items.Count == 0) { error = L.T("مالقيتش ملف تشغيل للبرنامج ده.", "Couldn't find a program file to isolate."); return; }
                    Isolation.Apply(items, on);
                    if (on) running = Isolation.RunningOf(items);
                }
                catch (Exception ex) { error = ex.Message; Store.Log("ERROR auto-isolate: " + ex.Message); }
            }).ContinueWith(t =>
            {
                busy = false; UseWaitCursor = false;
                FillAuto(); FillInstalled(); FillBlocked();
                if (error != null)
                {
                    Status("⚠ " + L.T("العزل التلقائي ما اتفعّلش.", "Auto-isolation was not applied."));
                    MessageBox.Show(this, error, L.T("العزل التلقائي", "Auto-isolation"), MessageBoxButtons.OK, MessageBoxIcon.Error, MessageBoxDefaultButton.Button1, L.Ar ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0);
                    return;
                }
                string what = string.Join("\n", items.Select(i => "  • " + i.SbieName + " = " + i.SbieValue));
                if (on && !Isolation.SandboxieUiRunning())
                    what += "\n\n" + L.T("💡 البرواز الأحمر بيرسمه برنامج Sandboxie نفسه (Sandboxie Control)، وهو مش شغال دلوقتي. افتحه من قايمة Start (هيقعد جنب الساعة) عشان البرواز يظهر. العزل شغال في الحالتين.",
                                           "💡 The red border is drawn by the Sandboxie app (Sandboxie Control), which isn't running now. Open it from the Start menu (it sits in the tray) to see the border. Isolation works either way.");
                Status(on ? L.T("✔ اتأكدت: البرنامج هيشتغل معزول تلقائياً لما تفتحه.", "✔ Verified: it will start isolated automatically.")
                          : L.T("✔ اتأكدت: البرنامج هيشتغل عادي تاني.", "✔ Verified: it will start normally again."));
                string msg = (on ? L.T("✔ اتضاف واتأكدت منه في إعدادات Sandboxie:\n", "✔ Added and verified in Sandboxie's settings:\n")
                                 : L.T("✔ اتشال واتأكدت منه في إعدادات Sandboxie:\n", "✔ Removed and verified in Sandboxie's settings:\n")) + what;
                if (on && running != null && running.Count > 0)
                    msg += "\n\n⚠ " + L.T("البرنامج مفتوح دلوقتي (" + string.Join(", ", running) + ") وشغال برّه الصندوق. اقفله وافتحه تاني عشان يشتغل معزول.",
                                          "It is running right now (" + string.Join(", ", running) + ") outside the box. Close it and open it again to start it isolated.");
                MessageBox.Show(this, msg, L.T("العزل التلقائي", "Auto-isolation"), MessageBoxButtons.OK, running != null && running.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information,
                                MessageBoxDefaultButton.Button1, L.Ar ? MessageBoxOptions.RtlReading | MessageBoxOptions.RightAlign : 0);
                if (!on) OfferCloseBox();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        /// A program that is already open stays in the box until it closes. Offer to close what's running there now.
        void OfferCloseBox()
        {
            int n = 0; try { n = Isolation.BoxPids(Isolation.SandboxieDir()).Count; } catch { }
            if (n == 0) return;
            if (Confirm(L.T($"فيه {n} برنامج لسه مفتوح جوه الصندوق، وهيفضل معزول لحد ما يتقفل.\nأقفلهم دلوقتي عشان لما تفتحهم تاني يشتغلوا عادي؟ (احفظ شغلك الأول)",
                            $"{n} program(s) are still running inside the box and stay isolated until closed.\nClose them now so they start normally next time? (save your work first)")))
                Task.Run(() => Isolation.TerminateBox()).ContinueWith(t => { FillAuto(); Status(L.T("✔ اتقفل كل اللي كان شغال جوه الصندوق.", "✔ Everything running in the box was closed.")); }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------------------------------------------------------- updates
        Panel updBanner; Label updText; FlatBtn updNow, updLater, updSkip; UpdateInfo pendingUpdate;

        // ---------------------------------------------------------------- page: about
        Control BuildAboutPage()
        {
            var page = new FlowLayoutPanel { BackColor = Theme.Bg, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 4, 0, 0) };
            var al = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft;
            Panel Card(int h, params Control[] top)
            {
                var p = new Panel { BackColor = Theme.Card, Width = 820, Height = h, Margin = new Padding(0, 0, 0, 12), Padding = new Padding(22, 14, 22, 14), RightToLeft = RightToLeft };
                foreach (var c in top.Reverse()) p.Controls.Add(c);
                return p;
            }
            Label Txt(string t, float size, bool bold, Color c, int h) => new Label { Text = t, Font = Theme.F(size, bold), ForeColor = c, Dock = DockStyle.Top, Height = h, TextAlign = al };

            // header: logo + name + version
            var logo = new PictureBox { Dock = DockStyle.Top, Height = 170, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Card };
            try { using (var st = typeof(MainForm).Assembly.GetManifestResourceStream("logo-full.png")) logo.Image = new Bitmap(st); } catch { }
            string built = "";
            try { built = File.GetLastWriteTime(Application.ExecutablePath).ToString("yyyy-MM-dd"); } catch { }
            var verLine = Txt(L.T("الإصدار ", "Version ") + Updater.CurrentText + (built != "" ? L.T("   •   تاريخ الإصدار ", "   •   Released ") + built : "") + "   •   Windows 10 / 11 (64-bit)", 10.5f, false, Theme.AccentHi, 26);
            var tag = Txt(L.T("امنع البرامج اللي انت تختارها من الإنترنت — بضغطة واحدة.", "Keep the programs you choose off the internet — in one click."), 11f, false, Theme.Text, 30);
            var bUpd = new FlatBtn(L.T("🔄  تحقق من التحديثات", "🔄  Check for updates"), Theme.Accent);
            bUpd.Click += (s, e) => CheckForUpdates(true);
            var bSite = new FlatBtn(L.T("🌐  الموقع الرسمي", "🌐  Official website"), Theme.Neutral);
            bSite.Click += (s, e) => { try { Process.Start(Updater.SiteUrl); } catch { } };
            var bMail = new FlatBtn(L.T("✉  تواصل معانا / بلّغ عن مشكلة", "✉  Contact us / report a problem"), Theme.Neutral);
            bMail.Click += (s, e) => { try { Process.Start(Updater.SiteUrl.TrimEnd('/') + "/#contact"); } catch { } };
            var btns = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            foreach (var b in new Control[] { bUpd, bSite, bMail }) { b.Margin = new Padding(0, 6, 8, 0); btns.Controls.Add(b); }
            page.Controls.Add(Card(330, logo, Txt("Hunter Block Free", 16f, true, Theme.Text, 36), verLine, tag, btns));

            // what it does
            page.Controls.Add(Card(250,
                Txt(L.T("البرنامج بيعمل إيه؟", "What it does"), 12f, true, Theme.Text, 30),
                Txt(L.T("• بيقطع النت عن البرامج اللي انت تختارها بس، عن طريق Windows Firewall — والحظر بيفضل شغال حتى لو البرنامج مقفول وبعد الريستارت.",
                        "• Cuts internet access for only the programs you choose, using Windows Firewall — blocks stay on when this app is closed and after reboot."), 10f, false, Theme.Muted, 42),
                Txt(L.T("• العزل التلقائي: البرنامج يفتح جوه Sandboxie من غير نت ومن غير ما يقدر يعدّل ملفاتك — والطباعة وحفظ PDF شغالين.",
                        "• Auto-isolation: the program always runs inside Sandboxie, offline and unable to change your files — printing and PDF still work."), 10f, false, Theme.Muted, 42),
                Txt(L.T("• سجل نشاط بكل محاولة اتصال اتمنعت، واختبار حقيقي يتأكد إن الحظر شغال.",
                        "• An activity log of every blocked attempt, and a real self-test that proves blocking works."), 10f, false, Theme.Muted, 30),
                Txt(L.T("• مجاني، من غير إعلانات، وبيتحدث من جوه البرنامج بضغطة.", "• Free, no ads, updates in one click from inside the app."), 10f, false, Theme.Muted, 30)));

            // privacy
            page.Controls.Add(Card(150,
                Txt(L.T("🔒 الخصوصية", "🔒 Privacy"), 12f, true, Theme.Text, 30),
                Txt(L.T("Hunter Block مش بيبعت أي بيانات عنك أو عن جهازك. الطلب الوحيد اللي بيعمله لوحده هو إنه يسأل الموقع الرسمي عن رقم آخر إصدار (مرة في اليوم بالكتير، وتقدر تقفله من الإعدادات). ومفيش أي تحديث بيتثبت غير لما انت تدوس، وبعد التأكد من بصمة الملف.",
                        "Hunter Block sends nothing about you or your PC. The only request it makes on its own is asking the official site for the latest version number (at most once a day; can be turned off in Settings). No update installs without your click, and every download is verified by its SHA-256."), 10f, false, Theme.Muted, 66)));

            // licenses / credits
            page.Controls.Add(Card(150,
                Txt(L.T("📄 الرخص والشكر", "📄 Licenses & credits"), 12f, true, Theme.Text, 30),
                Txt(L.T("Hunter Block Free — رخصة GNU GPL v3.", "Hunter Block Free — licensed under the GNU GPL v3."), 10f, false, Theme.Muted, 24),
                Txt(L.T("بيستخدم Sandboxie (© مطوّريه، رخصة GPL v3) للعزل، و Windows Firewall للحظر.", "Uses Sandboxie (© its authors, GPL v3) for isolation and Windows Firewall for blocking."), 10f, false, Theme.Muted, 24),
                Txt("© 2026 Hunter Block  •  hunterblockapp.github.io", 10f, false, Theme.Muted, 24)));

            page.Resize += (s, e) => { foreach (Control c in page.Controls) c.Width = Math.Max(Theme.Px(420), page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Theme.Px(8)); };
            page.VisibleChanged += (s, e) => { if (page.Visible) foreach (Control c in page.Controls) c.Width = Math.Max(Theme.Px(420), page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Theme.Px(8)); };
            return page;
        }

        void BuildUpdateBanner()
        {
            updBanner = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = Color.FromArgb(14, 46, 92), Visible = false, Padding = new Padding(14, 8, 14, 8) };
            var btns = new FlowLayoutPanel { Dock = L.Ar ? DockStyle.Left : DockStyle.Right, Width = 470, BackColor = updBanner.BackColor, FlowDirection = L.Ar ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, WrapContents = false };
            updNow = new FlatBtn(L.T("⬇  حدّث دلوقتي", "⬇  Update now"), Theme.Green);
            updLater = new FlatBtn(L.T("بعدين", "Later"), Theme.Neutral);
            updSkip = new FlatBtn(L.T("تخطّي الإصدار ده", "Skip this version"), Theme.Neutral);
            if (L.Ar) btns.Controls.AddRange(new Control[] { updSkip, updLater, updNow }); else btns.Controls.AddRange(new Control[] { updNow, updLater, updSkip });
            updText = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Text, Font = Theme.F(10.5f, true), AutoEllipsis = true, TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
            updBanner.Controls.Add(updText); updBanner.Controls.Add(btns);
            updLater.Click += (s, e) => updBanner.Visible = false;
            updSkip.Click += (s, e) => { if (pendingUpdate != null) Updater.SkippedVersion = pendingUpdate.Version.ToString(); updBanner.Visible = false; };
            updNow.Click += (s, e) => { if (pendingUpdate != null) InstallUpdate(pendingUpdate); };
        }

        void ShowUpdateBanner(UpdateInfo u)
        {
            pendingUpdate = u;
            updText.Text = "🔔  " + L.T($"فيه إصدار جديد: {u.Version}  (عندك {Updater.CurrentText})", $"A new version is available: {u.Version}  (you have {Updater.CurrentText})")
                           + (string.IsNullOrWhiteSpace(u.Notes) ? "" : "  —  " + u.Notes);
            updNow.Enabled = true; updNow.Text = L.T("⬇  حدّث دلوقتي", "⬇  Update now");
            updBanner.Visible = true;
        }

        void AutoUpdateCheck()
        {
            if (Demo || !Updater.DueForAutoCheck) return;
            Task.Run(async () =>
            {
                await Task.Delay(8000).ConfigureAwait(false);   // let the app settle first
                try { return await Updater.CheckAsync().ConfigureAwait(false); } catch { return null; }   // quiet: no errors on auto-check
            }).ContinueWith(t =>
            {
                var u = t.Result;
                if (u != null && u.Version.ToString() != Updater.SkippedVersion) ShowUpdateBanner(u);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void CheckForUpdates(bool manual)
        {
            Status("⏳ " + L.T("بشوف فيه تحديث ولا لأ...", "Checking for updates..."));
            Task.Run(async () =>
            {
                try { return (await Updater.CheckAsync().ConfigureAwait(false), (string)null); }
                catch (Exception ex) { return ((UpdateInfo)null, ex.InnerException?.Message ?? ex.Message); }
            }).ContinueWith(t =>
            {
                var (u, err) = t.Result;
                if (err != null) { Status("⚠ " + L.T("مقدرتش أتحقق من التحديثات: ", "Couldn't check for updates: ") + err); return; }
                if (u == null) { Status(L.T("✔ عندك آخر إصدار (", "✔ You have the latest version (") + Updater.CurrentText + ")."); updBanner.Visible = false; return; }
                Status(L.T("🔔 فيه إصدار جديد: ", "🔔 New version: ") + u.Version);
                ShowUpdateBanner(u);   // a manual check shows it even if it was skipped before
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void InstallUpdate(UpdateInfo u)
        {
            if (!Confirm(L.T($"هيتحمّل الإصدار {u.Version} من الموقع الرسمي ويتفتح ملف التثبيت. البرنامج هيتقفل لوحده أثناء التثبيت، وكل الحظر والإعدادات هتفضل زي ما هي. نكمّل؟",
                             $"Version {u.Version} will be downloaded from the official site and its installer opened. This app closes during setup; all blocks and settings are kept. Continue?"))) return;
            updNow.Enabled = false; updLater.Enabled = false; updSkip.Enabled = false;
            var prog = new Progress<int>(p => { updNow.Text = L.T($"⬇  {p}%", $"⬇  {p}%"); });
            Task.Run(async () => { try { await Updater.DownloadAndRunAsync(u, prog).ConfigureAwait(false); return null; } catch (Exception ex) { return ex.InnerException?.Message ?? ex.Message; } })
                .ContinueWith(t =>
                {
                    updLater.Enabled = true; updSkip.Enabled = true;
                    if (t.Result != null)
                    {
                        updNow.Enabled = true; updNow.Text = L.T("⬇  حدّث دلوقتي", "⬇  Update now");
                        if (Confirm(L.T("التحديث ما اتحمّلش: ", "The update could not be downloaded: ") + t.Result + "\n\n" + L.T("تحب تفتح الموقع وتحمّله بنفسك؟", "Open the website to download it yourself?")))
                            try { Process.Start(Updater.SiteUrl); } catch { }
                        return;
                    }
                    updText.Text = "✔  " + L.T("ملف التثبيت اتفتح — كمّل الخطوات فيه.", "The installer is open — follow its steps.");
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void ShowDiagnostics()
        {
            if (busy) return;
            busy = true; UseWaitCursor = true; Status("⏳ " + L.T("جاري التشخيص...", "Diagnosing..."));
            Task.Run(() => { try { return Isolation.Diagnose(); } catch (Exception ex) { return ex.ToString(); } }).ContinueWith(t =>
            {
                busy = false; UseWaitCursor = false; Status("");
                string text = t.Result;
                try { File.WriteAllText(Path.Combine(Store.Dir, "isolation-report.txt"), text, Encoding.UTF8); } catch { }
                using (var f = new Form { Text = L.T("تشخيص العزل", "Isolation diagnostics"), Width = Theme.Px(900), Height = Theme.Px(620), StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Bg, ShowIcon = false })
                {
                    var tb = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill, Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"),
                                           BackColor = Theme.Card, ForeColor = Theme.Text, Font = new Font("Consolas", 10f), BorderStyle = BorderStyle.None };
                    var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.Px(52), BackColor = Theme.Bg, Padding = new Padding(8) };
                    var bCopy = new FlatBtn(L.T("📋  نسخ التقرير", "📋  Copy report"), Theme.Accent);
                    bCopy.Click += (s2, e2) => { try { Clipboard.SetText(text); bCopy.Text = L.T("✔ اتنسخ", "✔ Copied"); } catch { } };
                    bar.Controls.Add(bCopy);
                    f.Controls.Add(tb); f.Controls.Add(bar);
                    f.ShowDialog(this);
                }
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void AutoIsolateApps(IEnumerable<InstalledApp> apps, bool on)
        {
            var list = apps.ToList(); if (list.Count == 0) return;
            if (on)
            {
                var chosen = ChooseIsolation(list.SelectMany(a => Isolation.ItemsForApp(a.Folder, a.MainExe)).ToList());
                if (chosen == null || chosen.Count == 0) return;
                SetAutoIsolate(() =>
                {
                    // replace whatever an older version added for these apps (e.g. 2.2.1 forced the whole folder)
                    var old = list.SelectMany(a => Isolation.ExistingForApp(a.Folder)).ToList();
                    if (old.Count > 0) Isolation.Apply(old, false);
                    return chosen;
                }, true);
            }
            else
                SetAutoIsolate(() => list.SelectMany(a => Isolation.AllForApp(a.Folder)).ToList(), false);
        }

        void AutoIsolateExes(IEnumerable<string> exes, bool on)
        {
            var list = exes.Where(x => !string.IsNullOrEmpty(x)).ToList(); if (list.Count == 0) return;
            if (on)
            {
                var chosen = ChooseIsolation(list.SelectMany(Isolation.ItemsForExe).ToList());
                if (chosen == null || chosen.Count == 0) return;
                SetAutoIsolate(() => chosen, true);
                return;
            }
            SetAutoIsolate(() => on ? list.SelectMany(Isolation.ItemsForExe).ToList()
                                    : Isolation.Forced().Where(f => !f.IsFolder && list.Any(x => string.Equals(Path.GetFileName(x), f.SbieValue, StringComparison.OrdinalIgnoreCase))).ToList(), on);
        }

        /// Lets the user tick exactly which programs get auto-isolated. Items that would isolate other programs can't be ticked.
        List<Isolation.ForcedItem> ChooseIsolation(List<Isolation.ForcedItem> items)
        {
            items = items.GroupBy(i => (i.IsFolder ? "D|" : "P|") + i.SbieValue, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();
            if (items.Count == 0) { Status(L.T("مالقيتش ملف تشغيل للبرنامج ده.", "No program file found for this app.")); return null; }
            using (var f = new Form { Text = L.T("اختار البرامج اللي تتعزل", "Choose what to isolate"), FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
                                      MinimizeBox = false, MaximizeBox = false, ClientSize = new Size(Theme.Px(680), Theme.Px(400)), BackColor = Theme.Card, ForeColor = Theme.Text,
                                      RightToLeft = RightToLeft, RightToLeftLayout = L.Ar, Font = Theme.F(10f) })
            {
                var lbl = new Label { Dock = DockStyle.Top, Height = Theme.Px(70), Padding = new Padding(Theme.Px(14), Theme.Px(10), Theme.Px(14), 0), ForeColor = Theme.Text,
                    Text = L.T("علّم على البرامج اللي عايزها تشتغل معزولة بس. أي برنامج مش متعلّم عليه هيشتغل عادي بره الصندوق.\nالحاجات اللي عليها ⚠ مش مسموحة لأنها هتعزل برامج تانية كتير معاها.",
                               "Tick only the programs you want isolated. Anything unticked runs normally outside the box.\nItems marked ⚠ can't be ticked: they would isolate many other programs too.") };
                var clb = new CheckedListBox { Dock = DockStyle.Fill, BackColor = Theme.Row, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, CheckOnClick = true, IntegralHeight = false, RightToLeft = RightToLeft.No };
                var reasons = new List<string>();
                foreach (var it in items)
                {
                    var why = Isolation.WhyUnsafe(it); reasons.Add(why);
                    string label = (it.IsFolder ? "📁 " : "⚙ ") + (it.IsFolder ? it.Path : System.IO.Path.GetFileName(it.Path) + "   —   " + it.Path) + (why != null ? "   ⚠ " + why : "");
                    clb.Items.Add(label, why == null && (items.Count == 1 || !it.IsFolder));
                }
                clb.ItemCheck += (s, e) => { if (e.NewValue == CheckState.Checked && reasons[e.Index] != null) e.NewValue = CheckState.Unchecked; };
                var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = Theme.Px(52), BackColor = Theme.Card, FlowDirection = L.Ar ? FlowDirection.LeftToRight : FlowDirection.RightToLeft, Padding = new Padding(Theme.Px(10)) };
                var ok = new Button { Text = L.T("اعزل المتعلّم عليه", "Isolate ticked"), DialogResult = DialogResult.OK, AutoSize = true, Height = Theme.Px(34), BackColor = Theme.Accent, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
                var cancel = new Button { Text = L.T("إلغاء", "Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true, Height = Theme.Px(34), BackColor = Theme.Neutral, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat };
                bar.Controls.AddRange(new Control[] { ok, cancel });
                var pad = new Panel { Dock = DockStyle.Fill, Padding = new Padding(Theme.Px(14), 0, Theme.Px(14), 0), BackColor = Theme.Card };
                pad.Controls.Add(clb);
                f.Controls.Add(pad); f.Controls.Add(bar); f.Controls.Add(lbl);
                f.AcceptButton = ok; f.CancelButton = cancel;
                if (f.ShowDialog(this) != DialogResult.OK) return null;
                var res = new List<Isolation.ForcedItem>();
                for (int i = 0; i < items.Count; i++) if (clb.GetItemChecked(i) && reasons[i] == null) res.Add(items[i]);
                if (res.Count == 0) Status(L.T("ماتعلّمش على أي برنامج، فمحدش اتعزل.", "Nothing ticked, nothing isolated."));
                return res;
            }
        }

        string PickExe()
        {
            using (var d = new OpenFileDialog { Filter = L.T("البرامج", "Programs") + " (*.exe;*.lnk)|*.exe;*.lnk", DereferenceLinks = true, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                return d.ShowDialog(this) == DialogResult.OK ? d.FileName : null;
        }

        void RunIsolated(string exe, bool windowsSandbox)
        {
            try
            {
                if (windowsSandbox)
                {
                    if (!Isolation.HasWindowsSandbox)
                    {
                        Info(L.T("Windows Sandbox مش مفعّل. فعّله من: Turn Windows features on or off ← Windows Sandbox (محتاج Windows Pro أو Enterprise) وبعدين اعمل ريستارت.",
                                 "Windows Sandbox is not enabled. Turn it on in 'Turn Windows features on or off' → Windows Sandbox (Pro/Enterprise), then restart."));
                        return;
                    }
                    Isolation.RunInWindowsSandbox(exe);
                }
                else
                {
                    if (Isolation.SandboxieDir() == null)
                    {
                        if (Confirm(L.T("Sandboxie مش متثبت. شغّل ملف تثبيت Hunter Block تاني وسيب علامة \"Sandboxie Classic\" متعلّمة وهو هيثبّته لوحده. تحب تفتح صفحة التحميل؟", "Sandboxie isn't installed. Run the Hunter Block setup again with \"Sandboxie Classic\" ticked and it installs it for you. Open the download page?")))
                            Process.Start(Updater.SiteUrl);
                        return;
                    }
                    Isolation.RunInSandboxie(exe);
                }
                Status(L.T("✔ البرنامج اشتغل في بيئة معزولة.", "✔ Launched in an isolated environment."));
            }
            catch (Exception ex) { Info(ex.Message); }
        }

        string AskText(string prompt)
        {
            using (var f = new Form { Text = "Hunter Block Free", Width = 520, Height = 190, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, BackColor = Theme.Card, ForeColor = Theme.Text, RightToLeft = RightToLeft, RightToLeftLayout = L.Ar, Font = Theme.F(10f) })
            {
                var l = new Label { Text = prompt, Left = 16, Top = 14, Width = 470, Height = 40 };
                var t = new TextBox { Left = 16, Top = 58, Width = 470, BackColor = Theme.Bg, ForeColor = Theme.Text, RightToLeft = RightToLeft.No };
                var ok = new FlatBtn("OK", Theme.Accent) { Left = 16, Top = 96, DialogResult = DialogResult.OK };
                f.Controls.AddRange(new Control[] { l, t, ok }); f.AcceptButton = ok;
                return f.ShowDialog(this) == DialogResult.OK ? t.Text.Trim() : null;
            }
        }

        void FillDns()
        {
            if (gDns == null) return;
            Task.Run(() => Hosts.List()).ContinueWith(t =>
            {
                if (gDns.IsDisposed) return;
                gDns.Rows.Clear();
                foreach (var h in t.Result) gDns.Rows.Add(h.Domain, h.App, h.Date);
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void UpdateGuardStatus()
        {
            if (guardStatus == null) return;
            Task.Run(() => (Guard.IsRunning(), Guard.IsInstalled())).ContinueWith(t =>
            {
                if (guardStatus.IsDisposed) return;
                var (running, installed) = t.Result;
                if (running) { guardStatus.Text = L.T("● الحماية القصوى شغالة", "● Maximum protection is running"); guardStatus.ForeColor = Theme.Green; }
                else if (installed) { guardStatus.Text = L.T("● متفعّلة بس مش شغالة دلوقتي (هتشتغل مع الريستارت)", "● Installed but not running (starts at next boot)"); guardStatus.ForeColor = Theme.Amber; }
                else { guardStatus.Text = L.T("○ الحماية القصوى مقفولة", "○ Maximum protection is off"); guardStatus.ForeColor = Theme.Muted; }
                bGuardOn.Visible = !running; bGuardOff.Visible = installed || running;
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }
    }
}
