using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NetBlocker
{
    static class Theme
    {
        // palette taken from the Hunter Block logo: night navy, electric blue, target red, steel white
        public static Color Bg = Color.FromArgb(7, 11, 20);
        public static Color Side = Color.FromArgb(10, 16, 30);
        public static Color Card = Color.FromArgb(16, 25, 44);
        public static Color Row = Color.FromArgb(12, 19, 35);
        public static Color RowAlt = Color.FromArgb(15, 24, 42);
        public static Color Line = Color.FromArgb(28, 42, 70);
        public static Color Text = Color.FromArgb(234, 240, 250);
        public static Color Muted = Color.FromArgb(134, 152, 184);
        public static Color Accent = Color.FromArgb(22, 132, 255);
        public static Color AccentHi = Color.FromArgb(79, 179, 255);
        public static Color Red = Color.FromArgb(235, 45, 45);
        public static Color Green = Color.FromArgb(16, 185, 129);
        public static Color Amber = Color.FromArgb(245, 158, 11);
        public static Color Neutral = Color.FromArgb(30, 44, 72);
        public static float K = 1f;          // DPI scale (1.0 = 100%)
        public static float FontBoost = 1f;  // only for the --scale test switch (Windows scales point fonts by itself)
        public static int Px(float v) => (int)Math.Round(v * K);
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        public static Font F(float s, bool b = false)
        {
            string key = s + (b ? "b" : "r");
            lock (fonts)
            {
                if (!fonts.TryGetValue(key, out var f)) { f = new Font("Segoe UI", s * FontBoost, b ? FontStyle.Bold : FontStyle.Regular); fonts[key] = f; }
                return f;
            }
        }
    }

    class FlatBtn : Button
    {
        Color baseColor;
        public FlatBtn(string text, Color c)
        {
            Text = text; baseColor = c; BackColor = c; ForeColor = Color.White;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            FlatAppearance.MouseOverBackColor = ControlPaint.Light(c, 0.25f);
            FlatAppearance.MouseDownBackColor = ControlPaint.Dark(c, 0.05f);
            Font = Theme.F(9.5f, true); Height = 36; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowOnly;
            MinimumSize = new Size(90, 36);
            Padding = new Padding(10, 0, 10, 0); Margin = new Padding(4); Cursor = Cursors.Hand;
            UseVisualStyleBackColor = false;
        }
    }

    class NavBtn : Control
    {
        public bool Selected; bool hover;
        public string Glyph;
        public NavBtn(string glyph, string text)
        {
            Glyph = glyph; Text = text; Dock = DockStyle.Top; Height = 48; Cursor = Cursors.Hand;
            Font = Theme.F(10.5f, true);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Selected || hover ? Theme.Card : Theme.Side);
            var fg = Selected ? Theme.Text : Theme.Muted;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            int u = Height;                       // everything is proportional to the (DPI-scaled) row height
            int gw = (int)(u * 0.75), pad = (int)(u * 0.35), bar = Math.Max(3, u / 12);
            if (L.Ar)
            {
                TextRenderer.DrawText(g, Glyph, Font, new Rectangle(Width - pad - gw, 0, gw, u), fg, flags | TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(pad / 2, 0, Width - pad - gw - pad / 2 - 6, u), fg, flags | TextFormatFlags.Right | TextFormatFlags.RightToLeft | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, Glyph, Font, new Rectangle(pad, 0, gw, u), fg, flags | TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(pad + gw + 6, 0, Width - pad - gw - 12, u), fg, flags | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
            if (Selected) using (var b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, L.Ar ? Width - bar : 0, u / 6, bar, u - u / 3);
        }
    }

    class Brand : Control
    {
        Image logo;
        public Brand(Image logo)
        {
            this.logo = logo; Dock = DockStyle.Top; Height = 96;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Theme.Side);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int u = Height, ls = (int)(u * 0.58), m = (int)(u * 0.17), top = (u - ls) / 2;
            int lx = L.Ar ? Width - m - ls : m;
            g.DrawImage(logo, lx, top, ls, ls);
            var f1 = Theme.F(15f, true); var f2 = Theme.F(8.5f, true);
            int h1 = TextRenderer.MeasureText("Ng", f1).Height, h2 = TextRenderer.MeasureText("Ng", f2).Height;
            int ty = (u - h1 - h2) / 2;
            int tx = L.Ar ? m / 2 : m + ls + m / 2, tw = Width - ls - m * 2 - m / 2;
            var al = (L.Ar ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis;
            int wHunter = TextRenderer.MeasureText(g, "Hunter", f1, Size.Empty, TextFormatFlags.NoPadding).Width + Math.Max(4, f1.Height / 4);
            int wBlock = TextRenderer.MeasureText(g, "Block", f1, Size.Empty, TextFormatFlags.NoPadding).Width;
            int start = L.Ar ? tx + tw - wHunter - wBlock : tx;
            TextRenderer.DrawText(g, "Hunter", f1, new Point(start, ty), Theme.Text, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "Block", f1, new Point(start + wHunter, ty), Theme.AccentHi, TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, "FREE  •  v" + Updater.CurrentText, f2, new Rectangle(tx, ty + h1, tw, h2), Theme.Muted, al);
        }
    }

    class StatCard : Control
    {
        public Color AccentColor = Theme.Accent, ValueColor = Theme.Text;
        public string Caption, ValueText = "…";
        public StatCard(string caption)
        {
            Caption = caption; Margin = new Padding(6); Size = new Size(200, 84);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }
        public void Set(string value, Color color, Color accent) { ValueText = value; ValueColor = color; AccentColor = accent; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.Clear(Theme.Card);
            int m = Height / 6, bar = Math.Max(3, Height / 26);
            var cf = Theme.F(9f); var vf = Theme.F(ValueText.Length > 8 ? 12f : 18f, true);
            int ch = TextRenderer.MeasureText("Ng", cf).Height;
            var capAl = (L.Ar ? TextFormatFlags.Right | TextFormatFlags.RightToLeft : TextFormatFlags.Left) | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            // values use Latin digits and LTR so numbers never get mirrored or clipped
            var valAl = (L.Ar ? TextFormatFlags.Right : TextFormatFlags.Left) | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, Caption, cf, new Rectangle(m, m / 2 + 2, Width - 2 * m, ch), Theme.Muted, capAl);
            int vy = m / 2 + ch;
            TextRenderer.DrawText(g, ValueText, vf, new Rectangle(m, vy, Width - 2 * m, Height - vy - bar - 2), ValueColor, valAl);
            using (var b = new SolidBrush(AccentColor)) g.FillRectangle(b, 0, Height - bar, Width, bar);
        }
    }

    static class Icons
    {
        static readonly Dictionary<string, Image> cache = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        static Image blank;
        public static Image Blank => blank ?? (blank = new Bitmap(20, 20));
        public static Image For(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return Blank;
            lock (cache)
            {
                if (cache.TryGetValue(exe, out var im)) return im;
                Image r = Blank;
                try
                {
                    if (File.Exists(exe))
                        using (var ic = Icon.ExtractAssociatedIcon(exe))
                        {
                            var bmp = new Bitmap(20, 20);
                            using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(ic.ToBitmap(), 0, 0, 20, 20); }
                            r = bmp;
                        }
                }
                catch { }
                cache[exe] = r; return r;
            }
        }
    }

    // ======================================================================
    partial class MainForm : Form
    {
        Panel side, content, header, pageHost;
        Label pageTitle, status;
        StatCard cBlocked, cActive, cFolders, cFw;
        readonly List<NavBtn> navs = new List<NavBtn>();
        readonly Dictionary<string, Control> pages = new Dictionary<string, Control>();
        string currentPage = "installed";

        // grids
        DataGridView gInstalled, gBlocked, gLive;
        TextBox sInstalled, sBlocked, logBox;
        List<InstalledApp> installed = new List<InstalledApp>();
        Dictionary<string, BlockEntry> map = new Dictionary<string, BlockEntry>(StringComparer.OrdinalIgnoreCase);
        System.Windows.Forms.Timer liveTimer;
        CheckBox autoLive;
        bool busy;

        public static string StartPage;
        public static bool Demo, DemoChoose;
        public MainForm()
        {
            L.Ar = Store.Lang != "en";
            if (StartPage != null) currentPage = StartPage;
            Text = "Hunter Block Free";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            var wa = Screen.PrimaryScreen.WorkingArea;
            Size = new Size(Math.Min(Theme.Px(1240), wa.Width - 40), Math.Min(Theme.Px(780), wa.Height - 40));
            MinimumSize = new Size(Math.Min(Theme.Px(860), wa.Width), Math.Min(Theme.Px(560), wa.Height));
            WindowState = FormWindowState.Maximized;
            BackColor = Theme.Bg; ForeColor = Theme.Text;
            AutoScaleMode = AutoScaleMode.None;
            try { using (var gr = CreateGraphics()) if (Theme.K == 1f) Theme.K = gr.DpiX / 96f; } catch { }
            DoubleBuffered = true;
            Store.Logged += line => { if (logBox != null && !logBox.IsDisposed) BeginInvoke((Action)(() => logBox.AppendText(line + Environment.NewLine))); };
            liveTimer = new System.Windows.Forms.Timer { Interval = 3000 };
            liveTimer.Tick += (s, e) =>
            {
                if (currentPage == "live" && autoLive != null && autoLive.Checked && !busy) LoadLive();
                if (currentPage == "activity" && !Demo) LoadActivity();
            };
            if (!wheelInstalled) { try { Application.AddMessageFilter(new WheelFilter()); } catch { } wheelInstalled = true; }
            BuildUI();
            Shown += (s, e) => { if (Demo) { LoadDemo(); if (DemoChoose) BeginInvoke((Action)(() => ChooseIsolation(new List<Isolation.ForcedItem> {
                new Isolation.ForcedItem { Path = @"C:\Program Files\Adobe\Acrobat DC\Acrobat\Acrobat.exe" },
                new Isolation.ForcedItem { Path = @"C:\Program Files\Adobe\Acrobat DC\Acrobat\acrodist.exe" },
                new Isolation.ForcedItem { Path = @"C:\Program Files\Adobe\Acrobat DC\Acrobat\launcher.exe" } }))); return; } RefreshAll(); BeginInvoke((Action)(() => { try { CheckFirewallOnStart(); } catch (Exception ex) { Store.Log("startup: " + ex.Message); } })); AutoUpdateCheck(); Task.Run(() => Isolation.RefreshBoxSettings()); };
        }

        // ---------------------------------------------------------------- layout
        void BuildUI()
        {
            SuspendLayout();
            liveTimer.Stop();
            Controls.Clear(); navs.Clear(); pages.Clear();
            Font = Theme.F(10f);
            RightToLeft = L.Ar ? RightToLeft.Yes : RightToLeft.No;
            RightToLeftLayout = false;

            // ---- sidebar
            int sw = Screen.PrimaryScreen.WorkingArea.Width / Theme.K < 1200 ? 210 : 250;
            side = new Panel { Dock = L.Ar ? DockStyle.Right : DockStyle.Left, Width = sw, BackColor = Theme.Side };
            var brand = new Brand(Logo());
            var navHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Side, Padding = new Padding(0, 10, 0, 0) };
            var items = new (string key, string glyph, string ar, string en)[] {
                ("installed", "▦", "البرامج المثبتة", "Installed apps"),
                ("blocked",   "⛔", "المحظورة", "Blocked"),
                ("live",      "◉", "المتصلة الآن", "Live connections"),
                ("activity",  "◷", "النشاط", "Activity"),
                ("protection","⛨", "الحماية", "Protection"),
                ("log",       "☰", "السجل الفني", "Technical log"),
                ("settings",  "⚙", "الإعدادات", "Settings"),
                ("about",     "ⓘ", "عن البرنامج", "About") };
            foreach (var it in items.Reverse())
            {
                var nb = new NavBtn(it.glyph, L.T(it.ar, it.en)) { Tag = it.key };
                nb.Click += (s, e) => ShowPage((string)((Control)s).Tag);
                navs.Add(nb); navHost.Controls.Add(nb);
            }
            var langBtn = new FlatBtn(L.Ar ? "English  🌐" : "🌐  عربي", Theme.Neutral) { Dock = DockStyle.Bottom, Height = 42, Margin = new Padding(0), AutoSize = false };
            langBtn.Click += (s, e) => SwitchLanguage();
            var langWrap = new Panel { Dock = DockStyle.Bottom, Height = 62, Padding = new Padding(16, 10, 16, 10), BackColor = Theme.Side };
            langWrap.Controls.Add(langBtn);
            side.Controls.Add(navHost); side.Controls.Add(langWrap); side.Controls.Add(brand);

            // ---- content
            content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg, Padding = new Padding(22, 16, 22, 10) };
            header = new Panel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Bg };
            pageTitle = new Label { Dock = DockStyle.Top, Height = 44, Font = Theme.F(17f, true), ForeColor = Theme.Text, TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
            var cards = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = Theme.Bg, WrapContents = true, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Padding = new Padding(0, 6, 0, 0) };
            cBlocked = new StatCard(L.T("ملفات محظورة", "Blocked files")) { AccentColor = Theme.Red };
            cActive = new StatCard(L.T("حظر فعّال", "Active blocks")) { AccentColor = Theme.Accent };
            cFolders = new StatCard(L.T("فولدرات مراقَبة", "Watched folders")) { AccentColor = Theme.Amber };
            cFw = new StatCard(L.T("Windows Firewall", "Windows Firewall")) { AccentColor = Theme.Green, Cursor = Cursors.Hand };
            cFw.Width = 260;
            cFw.Click += (s, e) => FixFirewall();
            cards.Controls.AddRange(new Control[] { cBlocked, cActive, cFolders, cFw });
            header.Controls.Add(cards); header.Controls.Add(pageTitle);
            content.Resize += (s, e) => header.Width = content.ClientSize.Width;

            pageHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            status = new Label { Dock = DockStyle.Bottom, Height = 28, ForeColor = Theme.Muted, Font = Theme.F(9f), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
            BuildUpdateBanner();
            content.Controls.Add(pageHost); content.Controls.Add(status); content.Controls.Add(updBanner); content.Controls.Add(header);

            Controls.Add(content); Controls.Add(side);

            pages["installed"] = BuildInstalledPage();
            pages["blocked"] = BuildBlockedPage();
            pages["live"] = BuildLivePage();
            pages["log"] = BuildLogPage();
            pages["activity"] = BuildActivityPage();
            pages["protection"] = BuildProtectionPage();
            pages["settings"] = BuildSettingsPage();
            pages["about"] = BuildAboutPage();
            foreach (var p in pages.Values) { p.Dock = DockStyle.Fill; p.Visible = false; pageHost.Controls.Add(p); }
            foreach (var gg in new[] { gInstalled, gBlocked, gLive, gAct, gDns, gAuto }) MirrorColumns(gg);
            if (Math.Abs(Theme.K - 1f) > 0.01f) { side.Scale(new SizeF(Theme.K, Theme.K)); content.Scale(new SizeF(Theme.K, Theme.K)); }
            ResumeLayout(true);
            ShowPage(currentPage);
            liveTimer.Start();
        }

        static Image logoImg;
        static Image Logo()
        {
            if (logoImg != null) return logoImg;
            try { using (var st = typeof(MainForm).Assembly.GetManifestResourceStream("logo.png")) logoImg = new Bitmap(st); } catch { logoImg = new Bitmap(40, 40); }
            return logoImg;
        }

        // scroll whatever is under the mouse, without clicking it first
        const int WM_MOUSEWHEEL = 0x020A;
        class WheelFilter : IMessageFilter
        {
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
            [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL) return false;
                try
                {
                    var h = WindowFromPoint(Cursor.Position);
                    if (h != IntPtr.Zero && h != m.HWnd) { SendMessage(h, m.Msg, m.WParam, m.LParam); return true; }
                }
                catch { }
                return false;
            }
        }
        static bool wheelInstalled;

        void SwitchLanguage()
        {
            L.Ar = !L.Ar; Store.Lang = L.Ar ? "ar" : "en";
            BuildUI(); RefreshAll();
        }

        static void MirrorColumns(DataGridView g)
        {
            if (!L.Ar) return;
            int n = g.Columns.Count;
            for (int i = 0; i < n; i++) g.Columns[i].DisplayIndex = n - 1 - i;
            foreach (DataGridViewColumn c in g.Columns)
                if (c.Name == "Name" || c.Name == "St" || c.Name == "Pub" || c.Name == "Src")
                    { c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight; }
        }

        void ShowPage(string key)
        {
            currentPage = key;
            foreach (var n in navs) { n.Selected = (string)n.Tag == key; n.Invalidate(); }
            foreach (var kv in pages) kv.Value.Visible = kv.Key == key;
            pageTitle.Text = new Dictionary<string, string> {
                { "installed", L.T("البرامج المثبتة على الجهاز", "Installed applications") },
                { "blocked", L.T("البرامج المحظورة من الإنترنت", "Programs blocked from the internet") },
                { "live", L.T("البرامج المتصلة بالإنترنت الآن", "Programs connected right now") },
                { "log", L.T("السجل الفني", "Technical log") },
                { "activity", L.T("نشاط البرامج المحظورة", "What blocked programs are trying to do") },
                { "protection", L.T("الحماية القصوى والعزل", "Maximum protection and isolation") },
                { "settings", L.T("الإعدادات", "Settings") },
                { "about", L.T("عن Hunter Block", "About Hunter Block") } }[key];
            if (key == "live" && !Demo) LoadLive();
            if (key == "activity" && !Demo) LoadActivity(true);
            if (key == "protection" && !Demo) FillAuto();
            if (key == "protection" && !Demo) { UpdateGuardStatus(); FillDns(); }
            if (key == "installed" && installed.Count == 0 && !Demo) LoadInstalled();
        }

        // ---------------------------------------------------------------- helpers
        DataGridView MakeGrid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill, BackgroundColor = Theme.Row, BorderStyle = BorderStyle.None, GridColor = Theme.Line,
                EnableHeadersVisualStyles = false, RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false, ReadOnly = true, SelectionMode = DataGridViewSelectionMode.FullRowSelect, MultiSelect = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersHeight = Math.Max(Theme.Px(40), TextRenderer.MeasureText("Ng", Theme.F(9.5f, true)).Height + Theme.Px(18)), ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                RightToLeft = RightToLeft.No
            };
            g.ColumnAdded += (s, e) => { };
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.Card;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Muted;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.F(9.5f, true);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.Card;
            g.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
            g.DefaultCellStyle.BackColor = Theme.Row; g.DefaultCellStyle.ForeColor = Theme.Text;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(18, 72, 140); g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0); g.DefaultCellStyle.Font = Theme.F(9.5f);
            g.AlternatingRowsDefaultCellStyle.BackColor = Theme.RowAlt;
            g.RowTemplate.Height = Theme.Px(36) + (int)(TextRenderer.MeasureText("Ng", Theme.F(9.5f)).Height - 17 * Theme.K);
            typeof(DataGridView).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(g, true);
            return g;
        }

        DataGridViewImageColumn IconCol() => new DataGridViewImageColumn { Name = "Ic", HeaderText = "", MinimumWidth = Theme.Px(34), Width = Theme.Px(40), FillWeight = 4, ImageLayout = DataGridViewImageCellLayout.Normal, DefaultCellStyle = { NullValue = null, Alignment = DataGridViewContentAlignment.MiddleCenter } };
        DataGridViewTextBoxColumn Col(string name, string header, float w) => new DataGridViewTextBoxColumn { Name = name, HeaderText = header, FillWeight = w };

        FlowLayoutPanel Toolbar()
        {
            return new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, 52), BackColor = Theme.Bg, WrapContents = true, AutoScroll = false, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, Padding = new Padding(0, 4, 0, 4) };
        }

        Control SearchRow(TextBox t)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 44, BackColor = Theme.Bg, WrapContents = false, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            var lbl = new Label { Text = "🔍", AutoSize = true, ForeColor = Theme.Muted, Font = Theme.F(12f), Margin = new Padding(4, 8, 4, 0) };
            t.Width = 360; t.Margin = new Padding(4, 7, 4, 4);
            row.Controls.Add(lbl); row.Controls.Add(t);
            return row;
        }

        TextBox SearchBox(Action onChange)
        {
            var t = new TextBox { Width = 260, BackColor = Theme.Card, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Font = Theme.F(10.5f), Margin = new Padding(12, 8, 4, 4) };
            SetCue(t, L.T("بحث بالاسم أو المسار...", "Search by name or path..."));
            t.TextChanged += (s, e) => onChange();
            return t;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);
        static void SetCue(TextBox t, string cue) { t.HandleCreated += (s, e) => { try { SendMessage(t.Handle, 0x1501, (IntPtr)1, cue); } catch { } }; }

        Panel Card(Control inner)
        {
            var p = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Line, Padding = new Padding(1) };
            p.Controls.Add(inner); return p;
        }

        void Status(string s) { if (status != null) status.Text = s; }

        bool Confirm(string msg) => MessageBox.Show(this, msg, "Hunter Block Free", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2,
            L.Ar ? MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading : 0) == DialogResult.Yes;
        void Info(string msg) => MessageBox.Show(this, msg, "Hunter Block Free", MessageBoxButtons.OK, MessageBoxIcon.Information, MessageBoxDefaultButton.Button1,
            L.Ar ? MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading : 0);

        void Run(string busyText, Func<string> work, Action after = null)
        {
            if (busy) return;
            busy = true; UseWaitCursor = true; Status("⏳ " + busyText);
            Dictionary<string, BlockEntry> newMap = null;
            Task.Run(() => { string res; try { res = work(); } catch (Exception ex) { Store.Log("ERROR: " + ex.Message); res = "⚠ " + ex.Message; } try { newMap = Firewall.Map(); fwState = Firewall.ProfilesOn(); } catch { } return res; })
                .ContinueWith(t =>
                {
                    busy = false; UseWaitCursor = false;
                    if (newMap != null) map = newMap;
                    UpdateStats(); after?.Invoke(); FillBlocked(); FillInstalled();
                    if (!string.IsNullOrEmpty(t.Result)) Status(t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------------------------------------------------------- page: installed
        Control BuildInstalledPage()
        {
            var page = new Panel { BackColor = Theme.Bg };
            var tb = Toolbar();
            var bBlock = new FlatBtn(L.T("⛔  حظر النت", "⛔  Block internet"), Theme.Red);
            var bAllow = new FlatBtn(L.T("✔  السماح بالنت", "✔  Allow internet"), Theme.Green);
            var bRef = new FlatBtn(L.T("⟳  تحديث القائمة", "⟳  Reload list"), Theme.Neutral);
            var bOpen = new FlatBtn(L.T("📂  فتح المكان", "📂  Open location"), Theme.Neutral);
            var bIso = new FlatBtn(L.T("📦  تشغيل معزول", "📦  Run isolated"), Theme.Accent);
            bIso.Click += (s, e) => { var a = SelInstalled().FirstOrDefault(); if (a?.MainExe != null) RunIsolated(a.MainExe, false); };
            var bAuto = new FlatBtn(L.T("⚡  عزل تلقائي دايماً", "⚡  Always isolate"), Theme.Accent);
            bAuto.Click += (s, e) => AutoIsolateApps(SelInstalled(), true);
            var bAutoOff = new FlatBtn(L.T("✖  إلغاء العزل التلقائي", "✖  Stop auto-isolation"), Theme.Neutral);
            bAutoOff.Click += (s, e) => AutoIsolateApps(SelInstalled(), false);
            sInstalled = SearchBox(FillInstalled);
            var bVendor = new FlatBtn(L.T("🏢  حظر كل برامج الشركة", "🏢  Block a whole company"), Theme.Red);
            bVendor.Click += (s, e) => BlockVendor();
            tb.Controls.AddRange(new Control[] { bBlock, bAllow, bVendor, bIso, bAuto, bAutoOff, bRef, bOpen });
            var sr1 = SearchRow(sInstalled);

            gInstalled = MakeGrid();
            gInstalled.Columns.Add(IconCol());
            gInstalled.Columns.Add(Col("Name", L.T("البرنامج", "Application"), 26));
            gInstalled.Columns.Add(Col("St", L.T("الحالة", "Status"), 24));
            gInstalled.Columns.Add(Col("Pub", L.T("الناشر", "Publisher"), 15));
            gInstalled.Columns.Add(Col("Ver", L.T("الإصدار", "Version"), 8));
            gInstalled.Columns.Add(Col("Folder", L.T("المسار", "Location"), 27));
            gInstalled.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) ToggleInstalled(new[] { (InstalledApp)gInstalled.Rows[e.RowIndex].Tag }); };

            bBlock.Click += (s, e) =>
            {
                var sel = SelInstalled(); if (sel.Count == 0) { Status(L.T("اختار برنامج أو أكتر من القائمة.", "Select one or more applications.")); return; }
                Run(L.T("جاري الحظر...", "Blocking..."), () =>
                {
                    int n = 0; foreach (var a in sel) n += Firewall.BlockFolder(a.Folder, true);
                    return L.T($"✔ تم حظر {sel.Count} برنامج ({n} ملف exe).", $"✔ Blocked {sel.Count} app(s) ({n} exe files).");
                });
            };
            bAllow.Click += (s, e) =>
            {
                var sel = SelInstalled(); if (sel.Count == 0) return;
                Run(L.T("جاري السماح...", "Allowing..."), () => { foreach (var a in sel) Firewall.UnblockFolder(a.Folder); return L.T("✔ تم السماح بالنت.", "✔ Internet allowed."); });
            };
            bRef.Click += (s, e) => LoadInstalled();
            bOpen.Click += (s, e) => { var a = SelInstalled().FirstOrDefault(); if (a != null) Process.Start("explorer.exe", "\"" + a.Folder + "\""); };

            var hint = new Label { Dock = DockStyle.Bottom, Height = 26, ForeColor = Theme.Muted, Font = Theme.F(9f), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft,
                Text = L.T("💡 دبل كليك على أي برنامج للتبديل بين الحظر والسماح. الحظر بيشمل كل ملفات exe في فولدر البرنامج.", "💡 Double-click an app to toggle. Blocking covers every .exe inside the app's folder.") };
            page.Controls.Add(Card(gInstalled)); page.Controls.Add(hint); page.Controls.Add(sr1); page.Controls.Add(tb);
            return page;
        }

        void BlockVendor()
        {
            var first = SelInstalled().FirstOrDefault();
            string kw = AskText(L.T("حظر كل برامج شركة", "Block a whole company"),
                L.T("اكتب اسم الشركة بالإنجليزي (مثلاً Autodesk أو Adobe). هيتحظر كل برنامج ناشره الشركة دي، وكل فولدراتها في Program Files و Common Files و ProgramData و AppData — ومنها الخدمات اللي شغالة في الخلفية (الترخيص، التحديثات، تسجيل الدخول).",
                    "Type the company name (e.g. Autodesk or Adobe). Every program it publishes and all its folders in Program Files, Common Files, ProgramData and AppData get blocked — including background services (licensing, updates, sign-in)."),
                first != null ? Vendor.KeywordFrom(first.Publisher) : "");
            if (string.IsNullOrWhiteSpace(kw)) return;
            if (kw.Trim().Length < 3) { Status(L.T("اكتب اسم الشركة كامل (3 حروف على الأقل).", "Type the full company name (3+ letters).")); return; }
            var folders = Vendor.Folders(kw, installed);
            if (folders.Count == 0) { MessageBox.Show(this, L.T("مالقيتش أي فولدر أو برنامج باسم ", "Found no folder or program named ") + kw.Trim(), "Hunter Block Free", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
            var shown = string.Join("\n", folders.Take(25)) + (folders.Count > 25 ? "\n… +" + (folders.Count - 25) : "");
            if (!Confirm(L.T($"هيتم قطع النت عن كل ملفات التشغيل في الـ {folders.Count} فولدر دول، وأي برنامج جديد يتحط فيهم بعد كده:\n\n", $"Internet will be cut for every program in these {folders.Count} folder(s), and anything added to them later:\n\n")
                + shown + L.T("\n\n⚠ لو عندك اشتراك أصلي، قطع خدمة الترخيص ممكن يخلّي البرنامج يطلب تسجيل دخول أو يوقف بعد فترة. تقدر تفك الحظر في أي وقت من صفحة المحظورة.\n\nأكمل؟",
                              "\n\n⚠ With a paid subscription, blocking the licensing service may make the program ask you to sign in or stop after a while. You can unblock any time from the Blocked page.\n\nContinue?"))) return;
            Run(L.T("جاري حظر كل برامج الشركة...", "Blocking the whole company..."), () =>
            {
                int n = 0; foreach (var f in folders) n += Firewall.BlockFolder(f, true);
                return L.T($"✔ اتحظر {n} ملف exe جديد في {folders.Count} فولدر بتوع {kw.Trim()}. والفولدرات دي متراقبة، فأي برنامج جديد يتحط فيها هيتحظر.", $"✔ Blocked {n} new exe file(s) in {folders.Count} {kw.Trim()} folder(s). These folders are watched, so new programs in them get blocked too.");
            });
        }

        string AskText(string title, string msg, string def)
        {
            using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
                                      ClientSize = new Size(Theme.Px(560), Theme.Px(200)), BackColor = Theme.Card, ForeColor = Theme.Text, RightToLeft = RightToLeft, RightToLeftLayout = L.Ar, Font = Theme.F(10f) })
            {
                var lbl = new Label { Text = msg, Dock = DockStyle.Top, Height = Theme.Px(96), Padding = new Padding(Theme.Px(14), Theme.Px(12), Theme.Px(14), 0), ForeColor = Theme.Text };
                var box = new TextBox { Text = def, Left = Theme.Px(14), Top = Theme.Px(104), Width = Theme.Px(532), BackColor = Theme.Row, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, RightToLeft = RightToLeft.No };
                var ok = new Button { Text = L.T("حظر", "Block"), DialogResult = DialogResult.OK, Width = Theme.Px(110), Height = Theme.Px(34), Top = Theme.Px(148), BackColor = Theme.Red, ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
                var cancel = new Button { Text = L.T("إلغاء", "Cancel"), DialogResult = DialogResult.Cancel, Width = Theme.Px(110), Height = Theme.Px(34), Top = Theme.Px(148), BackColor = Theme.Neutral, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat };
                ok.Left = Theme.Px(560) - Theme.Px(14) - ok.Width; cancel.Left = ok.Left - Theme.Px(8) - cancel.Width;
                f.Controls.AddRange(new Control[] { box, ok, cancel, lbl }); f.AcceptButton = ok; f.CancelButton = cancel;
                return f.ShowDialog(this) == DialogResult.OK ? box.Text.Trim() : null;
            }
        }

        List<InstalledApp> SelInstalled() => gInstalled.SelectedRows.Cast<DataGridViewRow>().Select(r => (InstalledApp)r.Tag).ToList();

        void ToggleInstalled(IEnumerable<InstalledApp> apps)
        {
            var list = apps.ToList();
            Run(L.T("جاري التنفيذ...", "Working..."), () =>
            {
                foreach (var a in list)
                {
                    if (BlockedCount(a.Folder) > 0) Firewall.UnblockFolder(a.Folder); else Firewall.BlockFolder(a.Folder, true);
                }
                return L.T("✔ تم.", "✔ Done.");
            });
        }

        int BlockedCount(string folder)
        {
            string f = folder.TrimEnd('\\') + "\\";
            return map.Keys.Count(k => k.StartsWith(f, StringComparison.OrdinalIgnoreCase));
        }

        void LoadInstalled()
        {
            Status(L.T("⏳ جاري قراءة البرامج المثبتة...", "⏳ Reading installed applications..."));
            UseWaitCursor = true;
            Task.Run(() => { var l = Installed.Load(); foreach (var a in l) Icons.For(a.MainExe); return l; })
                .ContinueWith(t =>
                {
                    UseWaitCursor = false;
                    if (t.Exception == null) installed = t.Result;
                    FillInstalled();
                    Status(L.T($"تم العثور على {installed.Count} برنامج مثبت.", $"Found {installed.Count} installed applications."));
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        void FillInstalled()
        {
            if (gInstalled == null) return;
            string q = sInstalled.Text.Trim();
            int first = gInstalled.FirstDisplayedScrollingRowIndex;
            gInstalled.SuspendLayout(); gInstalled.Rows.Clear();
            foreach (var a in installed)
            {
                if (q != "" && a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && a.Publisher.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                int n = BlockedCount(a.Folder);
                bool iso = Isolation.IsFolderForced(a.Folder) || Isolation.IsForced(a.MainExe);
                string st = (n > 0 ? L.T($"⛔ محظور ({n})", $"⛔ Blocked ({n})") : L.T("● مسموح", "● Allowed")) + (iso ? L.T("  ⚡ معزول تلقائياً", "  ⚡ Auto-isolated") : "");
                int i = gInstalled.Rows.Add(Icons.For(a.MainExe), a.Name, st, a.Publisher, a.Version, a.Folder);
                gInstalled.Rows[i].Tag = a;
                gInstalled.Rows[i].Cells["St"].Style.ForeColor = n > 0 ? Theme.Red : iso ? Theme.AccentHi : Theme.Green;
                gInstalled.Rows[i].Cells["St"].Style.Font = Theme.F(9.5f, true);
            }
            gInstalled.ResumeLayout();
            if (first >= 0 && first < gInstalled.RowCount) try { gInstalled.FirstDisplayedScrollingRowIndex = first; } catch { }
        }

        // ---------------------------------------------------------------- page: blocked
        Control BuildBlockedPage()
        {
            var page = new Panel { BackColor = Theme.Bg };
            var tb = Toolbar();
            var bExe = new FlatBtn(L.T("＋  إضافة برنامج", "＋  Add program"), Theme.Accent);
            var bFolder = new FlatBtn(L.T("📁  حظر فولدر", "📁  Block folder"), Theme.Accent);
            var bPause = new FlatBtn(L.T("⏯  إيقاف / تفعيل", "⏯  Pause / Resume"), Theme.Amber);
            var bAllow = new FlatBtn(L.T("✔  السماح", "✔  Allow"), Theme.Green);
            var bScan = new FlatBtn(L.T("⟳  فحص التحديثات", "⟳  Rescan"), Theme.Neutral);
            var bMore = new FlatBtn(L.T("⋯  المزيد", "⋯  More"), Theme.Neutral);
            sBlocked = SearchBox(FillBlocked);
            tb.Controls.AddRange(new Control[] { bExe, bFolder, bPause, bAllow, bScan, bMore });
            var sr2 = SearchRow(sBlocked);

            var menu = new ContextMenuStrip { RightToLeft = RightToLeft, BackColor = Theme.Card, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.F(10f) };
            menu.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            menu.Items.Add(L.T("📦  تشغيل المحدد في Sandboxie (معزول)", "📦  Run selected in Sandboxie (isolated)"), null, (s, e) => { var p = SelBlocked().FirstOrDefault(); if (p != null) RunIsolated(p, false); });
            menu.Items.Add(L.T("⚡  تشغيل المحدد معزول تلقائياً دايماً", "⚡  Always run selected isolated"), null, (s, e) => AutoIsolateExes(SelBlocked(), true));
            menu.Items.Add(L.T("✖  إلغاء العزل التلقائي للمحدد", "✖  Stop auto-isolating selected"), null, (s, e) => AutoIsolateExes(SelBlocked(), false));
            menu.Items.Add(L.T("🖥  تشغيل المحدد في Windows Sandbox", "🖥  Run selected in Windows Sandbox"), null, (s, e) => { var p = SelBlocked().FirstOrDefault(); if (p != null) RunIsolated(p, true); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(L.T("⬆  تصدير القائمة", "⬆  Export list"), null, (s, e) => Export());
            menu.Items.Add(L.T("⬇  استيراد قائمة", "⬇  Import list"), null, (s, e) => Import());
            menu.Items.Add(L.T("📂  فتح مكان الملف", "📂  Open file location"), null, (s, e) => { var p = SelBlocked().FirstOrDefault(); if (p != null && File.Exists(p)) Process.Start("explorer.exe", "/select,\"" + p + "\""); });
            bMore.Click += (s, e) => menu.Show(bMore, new Point(0, bMore.Height));

            gBlocked = MakeGrid();
            gBlocked.AllowDrop = true;
            gBlocked.Columns.Add(IconCol());
            gBlocked.Columns.Add(Col("St", L.T("الحالة", "Status"), 13));
            gBlocked.Columns.Add(Col("Name", L.T("الملف", "File"), 20));
            gBlocked.Columns.Add(Col("Path", L.T("المسار", "Path"), 47));
            gBlocked.Columns.Add(Col("Src", L.T("المصدر", "Source"), 18));
            gBlocked.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) { var p = (string)gBlocked.Rows[e.RowIndex].Tag; if (File.Exists(p)) Process.Start("explorer.exe", "/select,\"" + p + "\""); } };
            gBlocked.DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            gBlocked.DragDrop += (s, e) => AddPaths((string[])e.Data.GetData(DataFormats.FileDrop));

            bExe.Click += (s, e) =>
            {
                using (var d = new OpenFileDialog { Filter = L.T("البرامج والاختصارات", "Programs & shortcuts") + " (*.exe;*.lnk)|*.exe;*.lnk", Multiselect = true, DereferenceLinks = true, InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
                    if (d.ShowDialog(this) == DialogResult.OK) AddPaths(d.FileNames);
            };
            bFolder.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = L.T("اختار فولدر البرنامج — كل ملفات exe جواه هتتحظر، والفولدر هيتراقب بعد التحديثات", "Choose the program folder — every .exe inside will be blocked and the folder watched for updates") })
                    if (d.ShowDialog(this) == DialogResult.OK) AddPaths(new[] { d.SelectedPath });
            };
            bPause.Click += (s, e) =>
            {
                var sel = SelBlocked(); if (sel.Count == 0) { Status(L.T("اختار ملف من القائمة.", "Select a file first.")); return; }
                bool anyPaused = sel.Any(p => map.TryGetValue(p, out var x) && !x.Enabled);
                Run(L.T("جاري التنفيذ...", "Working..."), () => { Firewall.SetEnabled(sel, anyPaused); return anyPaused ? L.T("✔ تم تفعيل الحظر.", "✔ Block resumed.") : L.T("⏸ تم إيقاف الحظر مؤقتاً.", "⏸ Block paused."); });
            };
            bAllow.Click += (s, e) =>
            {
                var sel = SelBlocked(); if (sel.Count == 0) { Status(L.T("اختار ملف من القائمة.", "Select a file first.")); return; }
                if (!Confirm(L.T($"هتسمح بالنت لـ {sel.Count} ملف. متأكد؟", $"Allow internet for {sel.Count} file(s)?"))) return;
                Run(L.T("جاري السماح...", "Allowing..."), () => { Firewall.Unblock(sel); return L.T("✔ تم السماح بالنت.", "✔ Internet allowed."); });
            };
            bScan.Click += (s, e) => Run(L.T("جاري فحص الفولدرات...", "Rescanning folders..."), () => { int n = Firewall.RescanFolders(); return L.T($"✔ انتهى الفحص: {n} ملف جديد اتحظر.", $"✔ Rescan done: {n} new file(s) blocked."); });

            var hint = new Label { Dock = DockStyle.Bottom, Height = 26, ForeColor = Theme.Muted, Font = Theme.F(9f), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft,
                Text = L.T("💡 اسحب أي برنامج أو فولدر أو اختصار وارميه في القائمة. بعد تحديث أي برنامج اضغط (فحص التحديثات).", "💡 Drag & drop programs, folders or shortcuts here. After updating a program, press Rescan.") };
            page.Controls.Add(Card(gBlocked)); page.Controls.Add(hint); page.Controls.Add(sr2); page.Controls.Add(tb);
            return page;
        }

        List<string> SelBlocked() => gBlocked.SelectedRows.Cast<DataGridViewRow>().Select(r => (string)r.Tag).ToList();

        static string ResolveLnk(string p)
        {
            if (!p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return p;
            try { dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")); return (string)sh.CreateShortcut(p).TargetPath; } catch { return null; }
        }

        void AddPaths(IEnumerable<string> raw)
        {
            var paths = raw.Select(ResolveLnk).Where(p => !string.IsNullOrEmpty(p)).ToList();
            var sys = paths.Where(Installed.IsSystemPath).ToList();
            var broad = paths.Where(p => Directory.Exists(p) && Installed.IsTooBroad(Path.GetFullPath(p))).ToList();
            if (broad.Any()) { Info(L.T("مينفعش تحظر فولدر عام زي Program Files أو الويندوز كله. اختار فولدر البرنامج نفسه.", "You can't block a whole system folder like Program Files. Pick the program's own folder.")); paths = paths.Except(broad).ToList(); }
            if (sys.Any() && !Confirm(L.T("فيه ملفات من الويندوز نفسه:\n" + string.Join("\n", sys) + "\n\nحظرها ممكن يقطع النت عن الجهاز أو يوقف التحديثات. تكمل؟",
                "These are Windows system files:\n" + string.Join("\n", sys) + "\n\nBlocking them may break networking or updates. Continue?"))) return;
            if (paths.Count == 0) return;
            Run(L.T("جاري الحظر...", "Blocking..."), () =>
            {
                int n = 0;
                foreach (var p in paths)
                {
                    if (Directory.Exists(p)) n += Firewall.BlockFolder(p, true);
                    else if (File.Exists(p) && p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n += Firewall.Block(p, "manual");
                }
                return L.T($"✔ تم حظر {n} ملف جديد.", $"✔ {n} new file(s) blocked.");
            });
        }

        void FillBlocked()
        {
            if (gBlocked == null) return;
            string q = sBlocked.Text.Trim();
            gBlocked.SuspendLayout(); gBlocked.Rows.Clear();
            foreach (var e in map.Values.OrderBy(v => v.Program, StringComparer.OrdinalIgnoreCase))
            {
                if (q != "" && e.Program.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue;
                bool exists = File.Exists(e.Program);
                string st = !e.Enabled ? L.T("⏸ متوقف", "⏸ Paused") : exists ? L.T("⛔ محظور", "⛔ Blocked") : L.T("⛔ محظور (غير موجود)", "⛔ Blocked (missing)");
                if (Isolation.IsForced(e.Program)) st += L.T("  ⚡ معزول تلقائياً", "  ⚡ Auto-isolated");
                string src = e.Source == "manual" || e.Source == "" ? L.T("يدوي", "Manual") : L.T("فولدر: ", "Folder: ") + Path.GetFileName(e.Source);
                int i = gBlocked.Rows.Add(Icons.For(e.Program), st, Path.GetFileName(e.Program), e.Program, src);
                gBlocked.Rows[i].Tag = e.Program;
                gBlocked.Rows[i].Cells["St"].Style.ForeColor = e.Enabled ? Theme.Red : Theme.Amber;
                gBlocked.Rows[i].Cells["St"].Style.Font = Theme.F(9.5f, true);
            }
            gBlocked.ResumeLayout();
        }

        void Export()
        {
            using (var d = new SaveFileDialog { Filter = "Hunter Block list (*.nbl)|*.nbl", FileName = "HunterBlock-list.nbl" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var lines = new List<string> { "# NetBlocker list v1" };
                lines.AddRange(Store.Folders().Select(f => "F|" + f));
                lines.AddRange(map.Values.Where(v => v.Source == "manual" || v.Source == "").Select(v => "P|" + v.Program));
                File.WriteAllLines(d.FileName, lines, Encoding.UTF8);
                Store.Log(L.T("تصدير القائمة: ", "Exported list: ") + d.FileName);
                Status(L.T("✔ تم التصدير.", "✔ Exported."));
            }
        }

        void Import()
        {
            using (var d = new OpenFileDialog { Filter = "Hunter Block list (*.nbl)|*.nbl" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                var paths = File.ReadAllLines(d.FileName, Encoding.UTF8).Where(l => l.StartsWith("F|") || l.StartsWith("P|")).Select(l => l.Substring(2)).Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
                Store.Log(L.T("استيراد قائمة: ", "Imported list: ") + d.FileName);
                AddPaths(paths);
            }
        }

        // ---------------------------------------------------------------- page: live
        Control BuildLivePage()
        {
            var page = new Panel { BackColor = Theme.Bg };
            var tb = Toolbar();
            var bBlock = new FlatBtn(L.T("⛔  حظر النت عن المحدد", "⛔  Block selected"), Theme.Red);
            var bKill = new FlatBtn(L.T("✖  إغلاق البرنامج", "✖  End process"), Theme.Neutral);
            var bRef = new FlatBtn(L.T("⟳  تحديث", "⟳  Refresh"), Theme.Neutral);
            autoLive = new CheckBox { Text = L.T("تحديث تلقائي", "Auto refresh"), Checked = true, AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(14, 12, 4, 4) };
            tb.Controls.AddRange(new Control[] { bBlock, bKill, bRef, autoLive });

            gLive = MakeGrid();
            gLive.Columns.Add(IconCol());
            gLive.Columns.Add(Col("Name", L.T("البرنامج", "Process"), 16));
            gLive.Columns.Add(Col("St", L.T("الحالة", "Status"), 12));
            gLive.Columns.Add(Col("Pid", "PID", 7));
            gLive.Columns.Add(Col("Cnt", L.T("اتصالات", "Conns"), 8));
            gLive.Columns.Add(Col("Rem", L.T("العناوين", "Remote addresses"), 27));
            gLive.Columns.Add(Col("Path", L.T("المسار", "Path"), 30));

            bRef.Click += (s, e) => LoadLive();
            bBlock.Click += (s, e) =>
            {
                var paths = gLive.SelectedRows.Cast<DataGridViewRow>().Select(r => ((LiveProc)r.Tag).Path).Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (paths.Count == 0) { Status(L.T("اختار برنامج مساره معروف.", "Select a process with a known path.")); return; }
                AddPaths(paths);
                Status(L.T("ممكن تحتاج تقفل البرنامج وتفتحه عشان الاتصالات القديمة تتقطع.", "You may need to restart the program to drop existing connections."));
            };
            bKill.Click += (s, e) =>
            {
                var sel = gLive.SelectedRows.Cast<DataGridViewRow>().Select(r => (LiveProc)r.Tag).ToList();
                if (sel.Count == 0 || !Confirm(L.T("إغلاق البرامج المحددة؟ أي شغل مش محفوظ هيضيع.", "End selected processes? Unsaved work will be lost."))) return;
                foreach (var p in sel) { try { Process.GetProcessById(p.Pid).Kill(); Store.Log(L.T("تم إغلاق: ", "Ended: ") + p.Name + " (" + p.Pid + ")"); } catch { } }
                LoadLive();
            };
            var hint = new Label { Dock = DockStyle.Bottom, Height = 26, ForeColor = Theme.Muted, Font = Theme.F(9f), TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft,
                Text = L.T("💡 القائمة دي بتوريك كل برنامج بيكلم الإنترنت في اللحظة دي. لو برنامج محظور ظهر هنا، اقفله وافتحه تاني.", "💡 Every process talking to the internet right now. If a blocked program appears, restart it.") };
            page.Controls.Add(Card(gLive)); page.Controls.Add(hint); page.Controls.Add(tb);
            return page;
        }

        bool liveLoading;
        void LoadLive()
        {
            if (liveLoading || gLive == null) return; liveLoading = true;
            Task.Run(() => { var l = Net.Live(); foreach (var p in l) Icons.For(p.Path); return l; })
                .ContinueWith(t =>
                {
                    liveLoading = false;
                    if (t.Exception != null || gLive.IsDisposed) return;
                    var keep = new HashSet<int>(gLive.SelectedRows.Cast<DataGridViewRow>().Select(r => ((LiveProc)r.Tag).Pid));
                    int first = gLive.FirstDisplayedScrollingRowIndex;
                    gLive.Rows.Clear();
                    foreach (var p in t.Result)
                    {
                        bool blocked = p.Path != null && map.TryGetValue(p.Path, out var be) && be.Enabled;
                        int i = gLive.Rows.Add(Icons.For(p.Path), p.Name, blocked ? L.T("⚠ محظور - أعد تشغيله", "⚠ Blocked - restart it") : L.T("● متصل", "● Online"), p.Pid, p.Count, string.Join("   ", p.Remotes.Take(5)), p.Path ?? "—");
                        gLive.Rows[i].Tag = p;
                        gLive.Rows[i].Cells["St"].Style.ForeColor = blocked ? Theme.Amber : Theme.Green;
                        gLive.Rows[i].Selected = keep.Contains(p.Pid);
                    }
                    if (first >= 0 && first < gLive.RowCount) try { gLive.FirstDisplayedScrollingRowIndex = first; } catch { }
                    if (currentPage == "live") Status(L.T($"برامج متصلة الآن: {t.Result.Count}", $"Processes online now: {t.Result.Count}"));
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------------------------------------------------------- page: log
        Control BuildLogPage()
        {
            var page = new Panel { BackColor = Theme.Bg };
            logBox = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = Theme.Row, ForeColor = Theme.Text, BorderStyle = BorderStyle.None, Font = new Font("Consolas", 10f), RightToLeft = RightToLeft.No };
            logBox.Text = string.Join(Environment.NewLine, Store.ReadLog()) + Environment.NewLine;
            var tb = Toolbar();
            var bOpen = new FlatBtn(L.T("📂  فتح ملف السجل", "📂  Open log file"), Theme.Neutral);
            bOpen.Click += (s, e) => { if (File.Exists(Store.LogFile)) Process.Start("notepad.exe", "\"" + Store.LogFile + "\""); };
            tb.Controls.Add(bOpen);
            var wrap = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Row, Padding = new Padding(12) }; wrap.Controls.Add(logBox);
            page.Controls.Add(Card(wrap)); page.Controls.Add(tb);
            return page;
        }

        // ---------------------------------------------------------------- page: settings
        Control BuildSettingsPage()
        {
            var page = new FlowLayoutPanel { BackColor = Theme.Bg, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true, Padding = new Padding(0, 4, 0, 0) };
            Panel Section(string title, string desc, params Control[] buttons)
            {
                var p = new Panel { BackColor = Theme.Card, Width = 820, Height = 136, Margin = new Padding(0, 0, 0, 12), Padding = new Padding(18, 14, 18, 12), RightToLeft = RightToLeft };
                var t = new Label { Text = title, Font = Theme.F(11.5f, true), ForeColor = Theme.Text, Dock = DockStyle.Top, Height = 26, TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
                var d = new Label { Text = desc, ForeColor = Theme.Muted, Dock = DockStyle.Top, Height = 42, AutoEllipsis = true, TextAlign = L.Ar ? ContentAlignment.MiddleRight : ContentAlignment.MiddleLeft };
                var f = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, FlowDirection = L.Ar ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, BackColor = Theme.Card };
                foreach (var b in buttons) { b.Margin = new Padding(0, 4, 8, 0); f.Controls.Add(b); }
                p.Controls.Add(f); p.Controls.Add(d); p.Controls.Add(t);
                return p;
            }
            var bAr = new FlatBtn("العربية", L.Ar ? Theme.Accent : Theme.Neutral);
            var bEn = new FlatBtn("English", L.Ar ? Theme.Neutral : Theme.Accent);
            bAr.Click += (s, e) => { if (!L.Ar) SwitchLanguage(); };
            bEn.Click += (s, e) => { if (L.Ar) SwitchLanguage(); };

            var bFw = new FlatBtn(L.T("🛡  تشغيل الـ Firewall", "🛡  Turn Firewall on"), Theme.Green);
            bFw.Click += (s, e) => FixFirewall();
            var bWf = new FlatBtn(L.T("فتح إعدادات Firewall المتقدمة", "Open advanced Firewall"), Theme.Neutral);
            bWf.Click += (s, e) => { try { Process.Start("wf.msc"); } catch { } };

            var bData = new FlatBtn(L.T("📂  فتح فولدر البيانات", "📂  Open data folder"), Theme.Neutral);
            bData.Click += (s, e) => Process.Start("explorer.exe", "\"" + Store.Dir + "\"");

            var bReset = new FlatBtn(L.T("🗑  حذف كل الحظر", "🗑  Remove all blocks"), Theme.Red);
            bReset.Click += (s, e) =>
            {
                if (!Confirm(L.T("هيتم حذف كل قواعد الحظر اللي عملها Hunter Block، وكل البرامج هترجع توصل للنت. متأكد؟", "All Hunter Block rules will be deleted and every program will regain internet access. Continue?"))) return;
                Run(L.T("جاري الحذف...", "Removing..."), () => { int n = Firewall.RemoveAll(); return L.T($"✔ تم حذف {n} قاعدة.", $"✔ {n} rule(s) removed."); });
            };

            var bTest = new FlatBtn(L.T("🧪  تشغيل اختبار الحظر", "🧪  Run block self-test"), Theme.Accent);
            bTest.Click += (s, e) => RunSelfTest();
            page.Controls.Add(Section(L.T("اختبار حقيقي", "Live self-test"), L.T("بيجرب الحظر فعلياً على نسخة من curl: يتصل ← يتحظر ← يتأكد إن النت اتقطع ← يرجع.", "Really tests blocking with a copy of curl: connect → block → verify offline → restore."), bTest));
            var bUpd = new FlatBtn(L.T("🔄  تحقق من التحديثات", "🔄  Check for updates"), Theme.Accent);
            bUpd.Click += (s, e) => CheckForUpdates(true);
            var cbUpd = new CheckBox { Text = L.T("اتحقق تلقائياً (مرة في اليوم)", "Check automatically (once a day)"), Checked = Updater.AutoCheck, AutoSize = true, ForeColor = Theme.Text, Font = Theme.F(10f), Margin = new Padding(0, 10, 12, 0) };
            cbUpd.CheckedChanged += (s, e) => Updater.AutoCheck = cbUpd.Checked;
            page.Controls.Add(Section(L.T("التحديثات", "Updates"), L.T("الإصدار الحالي: ", "Current version: ") + Updater.CurrentText + L.T("   •   البرنامج بيسأل الموقع الرسمي بس عن رقم آخر إصدار، ومفيش أي بيانات عنك بتتبعت. ومفيش حاجة بتتثبت غير لما إنت تدوس.", "   •   Only asks the official site for the latest version number; nothing about you is sent, and nothing installs without your click."), bUpd, cbUpd));
            page.Controls.Add(Section(L.T("اللغة", "Language"), L.T("اختار لغة واجهة البرنامج.", "Choose the interface language."), bAr, bEn));
            page.Controls.Add(Section("Windows Firewall", L.T("Hunter Block بيعتمد على Firewall الويندوز. لازم يكون شغال على كل الشبكات.", "Hunter Block relies on Windows Firewall; it must be on for all network profiles."), bFw, bWf));
            page.Controls.Add(Section(L.T("البيانات", "Data"), L.T("السجل والفولدرات المراقَبة متحفظين في: ", "Log and watched folders are stored in: ") + Store.Dir, bData));
            page.Controls.Add(Section(L.T("إعادة ضبط", "Reset"), L.T("حذف كل قواعد الحظر مرة واحدة.", "Delete every block rule at once."), bReset));
            page.Resize += (s, e) => { foreach (Control c in page.Controls) c.Width = Math.Max(Theme.Px(420), page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Theme.Px(8)); };
            page.VisibleChanged += (s, e) => { if (page.Visible) foreach (Control c in page.Controls) c.Width = Math.Max(Theme.Px(420), page.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Theme.Px(8)); };
            return page;
        }

        void RunSelfTest()
        {
            if (busy) return;
            busy = true; UseWaitCursor = true;
            Task.Run(() => { var res = SelfTest.Run(msg => BeginInvoke((Action)(() => Status("🧪 " + msg)))); try { map = Firewall.Map(); } catch { } return res; })
                .ContinueWith(t =>
                {
                    busy = false; UseWaitCursor = false;
                    UpdateStats(); FillBlocked(); FillInstalled();
                    var steps = t.Result;
                    bool all = steps.All(x => x.Pass);
                    var sb = new StringBuilder();
                    sb.AppendLine(all ? L.T("✅ كل الاختبارات نجحت — الحظر شغال 100%", "✅ All tests passed — blocking works") : L.T("❌ فيه اختبارات فشلت", "❌ Some tests failed"));
                    sb.AppendLine();
                    foreach (var x in steps) { sb.AppendLine((x.Pass ? "✔  " : "✘  ") + x.Name); if (!string.IsNullOrEmpty(x.Detail)) sb.AppendLine("      " + x.Detail); }
                    Store.Log("SELFTEST: " + (all ? "PASS" : "FAIL") + " " + string.Join(" ; ", steps.Select(x => (x.Pass ? "ok " : "FAIL ") + x.Name)));
                    Status(all ? L.T("✅ الاختبار نجح", "✅ Self-test passed") : L.T("❌ الاختبار فشل — شوف التفاصيل", "❌ Self-test failed — see details"));
                    MessageBox.Show(this, sb.ToString(), L.T("نتيجة الاختبار", "Self-test result"), MessageBoxButtons.OK, all ? MessageBoxIcon.Information : MessageBoxIcon.Error,
                        MessageBoxDefaultButton.Button1, L.Ar ? MessageBoxOptions.RightAlign | MessageBoxOptions.RtlReading : 0);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        // ---------------------------------------------------------------- stats / firewall
        void LoadDemo()
        {
            string pf = @"C:\Program Files\";
            installed = new List<InstalledApp> {
                new InstalledApp { Name = "PhotoStudio Pro", Publisher = "Example Soft", Version = "26.1", Folder = pf + "PhotoStudio" },
                new InstalledApp { Name = "RemoteLink", Publisher = "RemoteLink Ltd", Version = "9.0.4", Folder = pf + "RemoteLink" },
                new InstalledApp { Name = "CAD Designer", Publisher = "DesignWorks", Version = "25.0", Folder = pf + "DesignWorks\\CAD Designer" },
                new InstalledApp { Name = "Brave", Publisher = "Brave Software Inc", Version = "131.1.73", Folder = pf + "BraveSoftware" },
                new InstalledApp { Name = "Microsoft Office", Publisher = "Microsoft Corporation", Version = "16.0", Folder = pf + "Microsoft Office" },
                new InstalledApp { Name = "Steam", Publisher = "Valve Corporation", Version = "2.10", Folder = pf + "Steam" },
                new InstalledApp { Name = "VLC media player", Publisher = "VideoLAN", Version = "3.0.21", Folder = pf + "VideoLAN\\VLC" },
                new InstalledApp { Name = "WinRAR", Publisher = "win.rar GmbH", Version = "7.01", Folder = pf + "WinRAR" } };
            map = new Dictionary<string, BlockEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in new[] { "PhotoStudio\\PhotoStudio.exe", "PhotoStudio\\Updater.exe", "RemoteLink\\RemoteLink.exe", "DesignWorks\\CAD Designer\\caddesign.exe", "Steam\\steam.exe" })
                map[pf + f] = new BlockEntry { Program = pf + f, Source = pf + f.Split('\\')[0], Enabled = !f.StartsWith("Steam") };
            fwState = new[] { true, true, true };
            var now = DateTime.Now;
            actCache = new List<ActivityItem> {
                new ActivityItem { Time = now.AddSeconds(-4), Type = Activity.ConnBlocked, App = "PhotoStudio.exe", Detail = L.T("خارج ← ", "OUT → ") + "198.51.100.10:443 TCP  (telemetry.photostudio.example)" },
                new ActivityItem { Time = now.AddSeconds(-5), Type = Activity.Dns, App = "PhotoStudio.exe", Detail = "telemetry.photostudio.example" + L.T("  → اتحظر في hosts", "  → sinkholed") },
                new ActivityItem { Time = now.AddSeconds(-9), Type = Activity.Killed, App = "PhotoStudio.exe", Detail = "powershell.exe  |  powershell -NoP -W Hidden -c iwr ..." },
                new ActivityItem { Time = now.AddSeconds(-14), Type = Activity.Child, App = "RemoteLink.exe", Detail = "rl_updater.exe  |  C:\\ProgramData\\RemoteLink\\rl_updater.exe" },
                new ActivityItem { Time = now.AddSeconds(-21), Type = Activity.ConnBlocked, App = "RemoteLink.exe", Detail = L.T("خارج ← ", "OUT → ") + "203.0.113.80:80 TCP  (boot-01.net.remotelink.example)" },
                new ActivityItem { Time = now.AddSeconds(-22), Type = Activity.Dns, App = "RemoteLink.exe", Detail = "relay-0704c0e0.net.remotelink.example" },
                new ActivityItem { Time = now.AddSeconds(-35), Type = Activity.ConnBlocked, App = "caddesign.exe", Detail = L.T("خارج ← ", "OUT → ") + "203.0.113.25:443 TCP  (updates.caddesign.example)" },
                new ActivityItem { Time = now.AddSeconds(-40), Type = Activity.Started, App = "caddesign.exe", Detail = "PID 8812  |  C:\\Program Files\\DesignWorks\\CAD Designer\\caddesign.exe" } };
            UpdateStats(); FillBlocked(); FillInstalled(); FillActivity();
            Directory.CreateDirectory(Store.Dir);
            if (gAuto != null) { gAuto.Rows.Add("RemoteLink.exe", pf + "RemoteLink\\RemoteLink.exe"); gAuto.Rows.Add("PhotoStudio.exe", pf + "PhotoStudio\\PhotoStudio.exe"); }
            if (gDns != null) foreach (var d in new[] { ("telemetry.photostudio.example", "PhotoStudio.exe"), ("boot-01.net.remotelink.example", "RemoteLink.exe"), ("relay-0704c0e0.net.remotelink.example", "RemoteLink.exe"), ("updates.caddesign.example", "caddesign.exe") }) gDns.Rows.Add(d.Item1, d.Item2, now.ToString("yyyy-MM-dd HH:mm"));
            if (guardStatus != null) { guardStatus.Text = L.T("● الحماية القصوى شغالة", "● Maximum protection is running"); guardStatus.ForeColor = Theme.Green; bGuardOn.Visible = false; }
            ShowUpdateBanner(new UpdateInfo { Version = new Version(2, 9, 0), NotesAr = "تحسينات في العزل التلقائي", NotesEn = "Auto-isolation improvements" });
            Status(L.T("جاهز.", "Ready."));
        }

        void RefreshAll()
        {
            Status(L.T("⏳ جاري قراءة قواعد الحظر...", "⏳ Reading block rules..."));
            Task.Run(() =>
            {
                Dictionary<string, BlockEntry> m = null; bool[] fw = null; string err = null;
                try { m = Firewall.Map(); } catch (Exception ex) { err = ex.Message; }
                try { fw = Firewall.ProfilesOn(); } catch { }
                if (m != null) foreach (var k in m.Keys.ToList()) Icons.For(k);
                return (m, fw, err);
            }).ContinueWith(t =>
            {
                if (IsDisposed) return;
                var (m, fw, err) = t.Result;
                if (m != null) map = m;
                if (fw != null) fwState = fw;
                UpdateStats(); FillBlocked(); FillInstalled();
                Status(err != null ? "⚠ " + err : L.T("جاهز.", "Ready."));
                if (currentPage == "installed" && installed.Count == 0) LoadInstalled();
            }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        bool[] fwState = { true, true, true };
        void UpdateStats()
        {
            cBlocked.Set(map.Count.ToString(), Theme.Text, Theme.Red);
            cActive.Set(map.Values.Count(v => v.Enabled).ToString(), Theme.Text, Theme.Accent);
            cFolders.Set(Store.Folders().Count.ToString(), Theme.Text, Theme.Amber);
            var on = fwState;
            if (on.All(x => x)) cFw.Set(L.T("✔ شغال", "✔ On"), Theme.Green, Theme.Green);
            else
            {
                string[] names = { L.T("الدومين", "Domain"), L.T("الخاصة", "Private"), L.T("العامة", "Public") };
                cFw.Set("⚠ " + L.T("مقفول: ", "Off: ") + string.Join(", ", names.Where((n, i) => !on[i])), Theme.Red, Theme.Red);
            }
        }

        void FixFirewall()
        {
            bool[] on; try { on = Firewall.ProfilesOn(); } catch { return; }
            if (on.All(x => x)) { Status(L.T("✔ الـ Firewall شغال على كل الشبكات.", "✔ Firewall is on for all profiles.")); return; }
            try { Firewall.EnableAllProfiles(); fwState = Firewall.ProfilesOn(); UpdateStats(); Status(L.T("✔ تم تشغيل الـ Firewall.", "✔ Firewall turned on.")); }
            catch (Exception ex) { Info(ex.Message); }
        }

        void CheckFirewallOnStart()
        {
            bool[] on; try { on = Firewall.ProfilesOn(); fwState = on; } catch { return; }
            if (!on.All(x => x) && Confirm(L.T("الـ Windows Firewall مقفول على بعض الشبكات، ومعنى كده إن الحظر مش هيشتغل عليها.\n\nتحب نشغله دلوقتي؟", "Windows Firewall is off on some profiles, so blocks won't apply there.\n\nTurn it on now?")))
                FixFirewall();
        }
    }

    class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected => Theme.Neutral;
        public override Color MenuItemBorder => Theme.Neutral;
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color MenuBorder => Theme.Line;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool Has(string a) => args.Any(x => x.Equals(a, StringComparison.OrdinalIgnoreCase));
            if (Has("--guard")) return Guard.RunGuard();
            if (Has("--install-guard")) { try { Guard.Install(Application.ExecutablePath); return 0; } catch (Exception ex) { Store.Log("install-guard: " + ex.Message); return 1; } }
            if (Has("--uninstall-guard")) { try { Guard.Uninstall(); return 0; } catch { return 1; } }
            if (Has("--check-update"))
            {
                string res;
                try { var u = Updater.CheckAsync().GetAwaiter().GetResult(); res = u == null ? "latest " + Updater.CurrentText : "update " + u.Version + " " + u.Url + " " + u.Sha256; }
                catch (Exception ex) { res = "error " + (ex.InnerException?.Message ?? ex.Message); }
                try { Directory.CreateDirectory(Store.Dir); File.WriteAllText(Path.Combine(Store.Dir, "update-check.txt"), res); } catch { }
                return 0;
            }
            if (Has("--diag"))
            {
                string rep; try { rep = Isolation.Diagnose(); } catch (Exception ex) { rep = ex.ToString(); }
                try { Directory.CreateDirectory(Store.Dir); File.WriteAllText(Path.Combine(Store.Dir, "isolation-report.txt"), rep, System.Text.Encoding.UTF8); } catch { }
                return 0;
            }
            if (Has("--remove-all"))
            {
                int rc = 0;
                try { Firewall.RemoveAll(); } catch { rc = 1; }
                try { Hosts.RemoveAll(); } catch { rc = 1; }
                try { Isolation.RemoveAllForced(); } catch { }
                return rc;
            }
            if (args.Any(a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase)))
            {
                var r = SelfTest.Run(null);
                File.WriteAllLines(Path.Combine(Store.Dir, "selftest-result.txt"), r.Select(x => (x.Pass ? "PASS " : "FAIL ") + x.Name + " | " + x.Detail), Encoding.UTF8);
                return r.All(x => x.Pass) ? 0 : 2;
            }
            bool created;
            using (var mx = new Mutex(true, "Global\\NetBlockerPro_SingleInstance", out created))
            {
                if (!created) { MessageBox.Show("Hunter Block Free is already running.", "Hunter Block Free", MessageBoxButtons.OK, MessageBoxIcon.Information); return 0; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => { Store.Log("UI ERROR: " + e.Exception); MessageBox.Show(e.Exception.Message, "Hunter Block Free", MessageBoxButtons.OK, MessageBoxIcon.Error); };
                var sc = args.FirstOrDefault(a => a.StartsWith("--scale="));
                if (sc != null && float.TryParse(sc.Substring(8), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var k)) { Theme.K = k; Theme.FontBoost = k; }
                var pg = args.FirstOrDefault(a => a.StartsWith("--page="));
                if (pg != null) MainForm.StartPage = pg.Substring(7);
                MainForm.Demo = args.Any(a => a == "--demo");
                MainForm.DemoChoose = MainForm.Demo && args.Any(a => a == "--demo-choose");
                if (!MainForm.Demo) try { Options.MigrateOnlySelected(); } catch { }
                Application.Run(new MainForm());
            }
            return 0;
        }
    }
}
