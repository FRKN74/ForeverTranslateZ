using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ForeverTranslateApp
{
    static class Program
    {
        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        static void Main()
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
            {
                try
                {
                    MessageBox.Show("Islem sirasinda hata olustu:\n\n" + e.Exception.Message,
                        "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try
                {
                    Exception ex = e.ExceptionObject as Exception;
                    if (ex != null)
                        MessageBox.Show("Beklenmeyen hata:\n\n" + ex.Message, "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "ForeverTranslate_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Forever Translate zaten arka planda calisiyor (sag alt sistem tepsisini kontrol edin).",
                        "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                try { SetProcessDPIAware(); } catch { }
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                    ServicePointManager.DefaultConnectionLimit = 16;
                    ServicePointManager.Expect100Continue = false;
                }
                catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new TranslatorForm());
            }
        }
    }

    static class IconHelper
    {
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        public static Icon CreateFTIcon(int size)
        {
            using (Bitmap bmp = new Bitmap(size, size))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                using (SolidBrush bg = new SolidBrush(Color.FromArgb(255, 11, 17, 27)))
                using (Pen border = new Pen(Color.FromArgb(255, 0, 212, 255), 3f))
                {
                    g.FillRectangle(bg, 3, 3, size - 7, size - 7);
                    g.DrawRectangle(border, 3, 3, size - 7, size - 7);
                }
                using (Font f = new Font("Segoe UI", size * 0.30f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (SolidBrush fg = new SolidBrush(Color.FromArgb(255, 94, 234, 212)))
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("FTZ", f, fg, new RectangleF(0, 1, size, size), sf);
                }
                IntPtr hIcon = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
                finally { DestroyIcon(hIcon); }
            }
        }
    }

    // =====================================================================
    // CANLI TURKCE SOHBET OVERLAY (4 Sekme + Surukle/Boyutlandir + Kayitli Konum)
    // =====================================================================
    public class LiveOverlayForm : Form
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYERED = 0x80000;
        private const int WS_EX_TRANSPARENT = 0x20;
        private const int WS_EX_NOACTIVATE = 0x08000000;

        private const int WM_NCHITTEST = 0x0084;
        private const int WM_MOUSEACTIVATE = 0x0021;
        private const int MA_NOACTIVATE = 3;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;
        private const uint SWP_SHOWWINDOW = 0x0040;

        private const int WM_SETREDRAW = 0x000B;
        private const int WM_VSCROLL = 0x0115;
        private const int SB_LINEUP = 0;
        private const int SB_LINEDOWN = 1;
        private const int SB_PAGEUP = 2;
        private const int SB_PAGEDOWN = 3;
        private const int SB_BOTTOM = 7;
        private const int SB_VERT = 1;
        private const int EM_GETSCROLLPOS = 0x04DD;
        private const int EM_SETSCROLLPOS = 0x04DE;
        private const uint SIF_RANGE = 0x0001;
        private const uint SIF_PAGE = 0x0002;
        private const uint SIF_POS = 0x0004;
        private const uint SIF_TRACKPOS = 0x0010;
        private const uint SIF_ALL = SIF_RANGE | SIF_PAGE | SIF_POS | SIF_TRACKPOS;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT_API { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SCROLLINFO
        {
            public uint cbSize;
            public uint fMask;
            public int nMin;
            public int nMax;
            public uint nPage;
            public int nPos;
            public int nTrackPos;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, ref POINT_API lParam);

        [DllImport("user32.dll")]
        private static extern bool GetScrollInfo(IntPtr hwnd, int nBar, ref SCROLLINFO lpsi);

        private bool draggingMove = false;
        private Point dragStartCursor;
        private Point dragStartFormLoc;

        private bool draggingResize = false;
        private Point resizeStartCursor;
        private Size resizeStartSize;

        private readonly Panel headerPanel;
        private readonly Panel tabPanel;
        private readonly Label lblHdr;
        private readonly Label btnRefresh;
        private readonly Button btnCollapse;
        private readonly RichTextBox rtb;
        private readonly Label lblGrip;
        private readonly Dictionary<string, Label> tabButtons = new Dictionary<string, Label>();
        private readonly Dictionary<string, Color> tabBorderColors = new Dictionary<string, Color>();
        private readonly Dictionary<string, int> unreadCounts = new Dictionary<string, int>
        {
            { "genel", 0 }, { "parti", 0 }, { "whisper", 0 }
        };
        private string activeTab = "all";

        private bool isLocked = true;
        private bool isCollapsed = false;
        private bool isTransparentApplied = true;
        private bool isHovered = false;
        private double baseOpacity = 0.60;
        private readonly System.Windows.Forms.Timer hoverTimer;
        private int expandedHeight = 215;
        private bool showOriginalLine = false;

        private readonly List<OverlayEntry> entries = new List<OverlayEntry>();
        private const int MAX_ENTRIES = 100;
        private const int TRIM_TRIGGER = 140;

        private readonly Font fntTime   = new Font("Consolas", 8.2F, FontStyle.Regular);
        private readonly Font fntTag    = new Font("Segoe UI", 9F, FontStyle.Bold);
        private readonly Font fntSender = new Font("Segoe UI", 9.2F, FontStyle.Bold);
        private readonly Font fntText   = new Font("Segoe UI", 9.5F, FontStyle.Regular);
        private readonly Font fntOrig   = new Font("Segoe UI", 8F, FontStyle.Italic);

        public Action OnBoundsSaved;
        public Action OnRefreshClicked;

        private class OverlayEntry
        {
            public string TimeStr;
            public string TabGroup;
            public string ChannelTag;
            public Color ChannelColor;
            public string Sender;
            public string Original;
            public string Translated;
        }

        public LiveOverlayForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.MinimumSize = new Size(260, 24);
            this.Size = new Size(460, 215);
            this.BackColor = Color.FromArgb(6, 7, 10);
            this.Opacity = baseOpacity;
            this.Padding = new Padding(1);

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(22, wa.Bottom - this.Height - 240);

            headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 19,
                BackColor = Color.FromArgb(10, 11, 15)
            };
            this.Controls.Add(headerPanel);

            btnCollapse = new Button
            {
                Text = "-",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(14, 16, 22),
                ForeColor = Color.FromArgb(190, 175, 135),
                Font = new Font("Consolas", 8.5F, FontStyle.Bold),
                Size = new Size(20, 17),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btnCollapse.FlatAppearance.BorderSize = 0;
            btnCollapse.Click += delegate { ToggleCollapse(); };
            headerPanel.Controls.Add(btnCollapse);

            btnRefresh = new Label
            {
                Text = "↻",
                BackColor = Color.FromArgb(14, 16, 22),
                ForeColor = Color.FromArgb(220, 190, 105),
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter,
                Width = 22,
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand
            };
            btnRefresh.Click += delegate { if (OnRefreshClicked != null) OnRefreshClicked(); };
            headerPanel.Controls.Add(btnRefresh);

            Button btnScrollDown = new Button
            {
                Text = "▼",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(14, 16, 22),
                ForeColor = Color.FromArgb(170, 162, 140),
                Font = new Font("Segoe UI", 6.8F, FontStyle.Bold),
                Size = new Size(20, 17),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btnScrollDown.FlatAppearance.BorderSize = 0;
            btnScrollDown.Click += delegate { ScrollFeed(false); };
            headerPanel.Controls.Add(btnScrollDown);

            Button btnScrollUp = new Button
            {
                Text = "▲",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(14, 16, 22),
                ForeColor = Color.FromArgb(170, 162, 140),
                Font = new Font("Segoe UI", 6.8F, FontStyle.Bold),
                Size = new Size(20, 17),
                Dock = DockStyle.Right,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            btnScrollUp.FlatAppearance.BorderSize = 0;
            btnScrollUp.Click += delegate { ScrollFeed(true); };
            headerPanel.Controls.Add(btnScrollUp);

            lblHdr = new Label
            {
                Text = "Turkce Sohbet",
                Font = new Font("Segoe UI", 8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(178, 152, 92),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(5, 0, 0, 0),
                Cursor = Cursors.SizeAll
            };
            MouseEventHandler dragDown = delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    draggingMove = true;
                    dragStartCursor = Cursor.Position;
                    dragStartFormLoc = this.Location;
                }
            };
            MouseEventHandler dragMove = delegate(object s, MouseEventArgs e)
            {
                if (draggingMove)
                {
                    Point cur = Cursor.Position;
                    this.Location = new Point(
                        dragStartFormLoc.X + (cur.X - dragStartCursor.X),
                        dragStartFormLoc.Y + (cur.Y - dragStartCursor.Y));
                }
            };
            MouseEventHandler dragUp = delegate(object s, MouseEventArgs e)
            {
                if (draggingMove)
                {
                    draggingMove = false;
                    if (OnBoundsSaved != null) OnBoundsSaved();
                }
            };
            lblHdr.MouseDown += dragDown;
            lblHdr.MouseMove += dragMove;
            lblHdr.MouseUp += dragUp;
            headerPanel.MouseDown += dragDown;
            headerPanel.MouseMove += dragMove;
            headerPanel.MouseUp += dragUp;
            headerPanel.Controls.Add(lblHdr);
            lblHdr.BringToFront();

            // 4 esit WoW-tarzi sekme: Tumu | Genel | Parti | Whisper
            tabPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 23,
                Padding = new Padding(3, 1, 3, 2),
                BackColor = Color.FromArgb(8, 9, 13)
            };
            this.Controls.Add(tabPanel);
            tabPanel.BringToFront();

            TableLayoutPanel tabGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 4,
                RowCount = 1,
                BackColor = Color.FromArgb(8, 9, 13),
                Margin = new Padding(0),
                Padding = new Padding(0)
            };
            for (int c = 0; c < 4; c++)
                tabGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25F));
            tabGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            tabPanel.Controls.Add(tabGrid);

            string[][] tabDefs = new string[][]
            {
                new string[] { "all",     "Tumu" },
                new string[] { "genel",   "Genel" },
                new string[] { "parti",   "Parti" },
                new string[] { "whisper", "Whisper" },
            };
            for (int i = 0; i < tabDefs.Length; i++)
            {
                string key = tabDefs[i][0];
                string label = tabDefs[i][1];
                Label tb = new Label
                {
                    Text = label,
                    Dock = DockStyle.Fill,
                    Margin = new Padding(2, 0, 2, 0),
                    Padding = new Padding(0),
                    TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = Color.FromArgb(10, 11, 16),
                    ForeColor = Color.FromArgb(165, 160, 148),
                    Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                    Cursor = Cursors.Hand,
                    AutoSize = false
                };
                tb.Paint += delegate(object s, PaintEventArgs pe)
                {
                    Color bc = tabBorderColors.ContainsKey(key) ? tabBorderColors[key] : Color.FromArgb(40, 36, 28);
                    using (Pen pen = new Pen(bc, key == activeTab ? 2 : 1))
                        pe.Graphics.DrawLine(pen, 2, tb.Height - 1, tb.Width - 3, tb.Height - 1);
                };
                tb.Click += delegate { SelectTab(key); };
                tabGrid.Controls.Add(tb, i, 0);
                tabButtons[key] = tb;
                tabBorderColors[key] = Color.FromArgb(40, 36, 28);
            }
            UpdateTabStyles();

            rtb = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(6, 7, 10),
                ForeColor = Color.FromArgb(245, 246, 248),
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Regular),
                TabStop = false
            };
            this.Controls.Add(rtb);
            rtb.BringToFront();

            lblGrip = new Label
            {
                Text = "◢",
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(115, 96, 56),
                BackColor = Color.FromArgb(6, 7, 10),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(18, 18),
                Anchor = AnchorStyles.Bottom | AnchorStyles.Right,
                Location = new Point(this.ClientSize.Width - 19, this.ClientSize.Height - 19),
                Cursor = Cursors.SizeNWSE,
                Visible = true
            };
            lblGrip.MouseDown += delegate(object s, MouseEventArgs e)
            {
                if (!isCollapsed && e.Button == MouseButtons.Left)
                {
                    draggingResize = true;
                    resizeStartCursor = Cursor.Position;
                    resizeStartSize = this.Size;
                }
            };
            lblGrip.MouseMove += delegate(object s, MouseEventArgs e)
            {
                if (draggingResize && !isCollapsed)
                {
                    Point cur = Cursor.Position;
                    int newW = Math.Max(260, Math.Min(1400, resizeStartSize.Width + (cur.X - resizeStartCursor.X)));
                    int newH = Math.Max(90, Math.Min(900, resizeStartSize.Height + (cur.Y - resizeStartCursor.Y)));
                    this.Size = new Size(newW, newH);
                    expandedHeight = newH;
                }
            };
            lblGrip.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (draggingResize)
                {
                    draggingResize = false;
                    if (OnBoundsSaved != null) OnBoundsSaved();
                }
            };
            this.Controls.Add(lblGrip);
            lblGrip.BringToFront();

            this.ResizeEnd += delegate
            {
                if (!isCollapsed && this.Height >= 60) expandedHeight = this.Height;
                if (OnBoundsSaved != null) OnBoundsSaved();
            };
            this.Move += delegate
            {
                if (!isLocked && OnBoundsSaved != null) OnBoundsSaved();
            };
            this.SizeChanged += delegate
            {
                lblGrip.Location = new Point(this.ClientSize.Width - 19, this.ClientSize.Height - 19);
                this.Invalidate();
            };
            this.Paint += delegate(object s, PaintEventArgs e)
            {
                Color borderCol = (!isLocked || isHovered)
                    ? Color.FromArgb(215, 175, 65)
                    : Color.FromArgb(88, 72, 44);
                using (Pen p = new Pen(borderCol, 1))
                    e.Graphics.DrawRectangle(p, 0, 0, this.Width - 1, this.Height - 1);
            };

            // Kilitliyken bile fare ust cubuk/sekmelerin ustune gelince tiklanabilir yap (WoW odagini calaz)
            hoverTimer = new System.Windows.Forms.Timer { Interval = 45 };
            hoverTimer.Tick += delegate { UpdateSmartClickThrough(); };
            hoverTimer.Start();
            this.FormClosed += delegate { hoverTimer.Stop(); };
        }

        private void ScrollFeed(bool up)
        {
            if (rtb == null || !rtb.IsHandleCreated) return;
            for (int i = 0; i < 3; i++)
                SendMessage(rtb.Handle, WM_VSCROLL, (IntPtr)(up ? SB_LINEUP : SB_LINEDOWN), IntPtr.Zero);
        }

        public void SetBaseOpacity(double op)
        {
            baseOpacity = Math.Max(0.30, Math.Min(0.95, op));
            UpdateHoverVisual();
        }

        private void UpdateHoverVisual()
        {
            double target = (!isLocked || isHovered || draggingMove || draggingResize)
                ? Math.Min(0.92, baseOpacity + 0.24)
                : baseOpacity;
            if (Math.Abs(this.Opacity - target) > 0.01)
                this.Opacity = target;
            lblHdr.ForeColor = (!isLocked || isHovered)
                ? Color.FromArgb(255, 209, 0)
                : Color.FromArgb(172, 148, 92);
            lblGrip.ForeColor = (!isLocked || isHovered)
                ? Color.FromArgb(255, 209, 0)
                : Color.FromArgb(95, 80, 48);
        }

        private void UpdateSmartClickThrough()
        {
            if (!this.IsHandleCreated || !this.Visible) return;
            Point cur = Cursor.Position;
            if (!isLocked)
            {
                UpdateHoverVisual();
                return;
            }
            if (draggingMove || draggingResize)
            {
                if (isTransparentApplied) ApplyTransparentStyle(false);
                isHovered = true;
                UpdateHoverVisual();
                return;
            }
            int interactiveBottom = headerPanel.Height + (tabPanel.Visible ? tabPanel.Height : 0) + 6;
            Rectangle topBarScreen = new Rectangle(this.Left, this.Top, this.Width, interactiveBottom);
            // Sag kenar kaydirma cubugu (26px) + sag alt boyut tutamaci her zaman aktif
            Rectangle scrollStripScreen = new Rectangle(this.Right - 26, this.Top, 26, this.Height);
            bool overInteractive = topBarScreen.Contains(cur) || (!isCollapsed && scrollStripScreen.Contains(cur));
            bool wantTransparent = !overInteractive;
            if (wantTransparent != isTransparentApplied)
            {
                ApplyTransparentStyle(wantTransparent);
            }
            if (overInteractive != isHovered)
            {
                isHovered = overInteractive;
                UpdateHoverVisual();
                this.Invalidate();
            }
        }

        private void ApplyTransparentStyle(bool transparent)
        {
            isTransparentApplied = transparent;
            if (!this.IsHandleCreated) return;
            int style = GetWindowLong(this.Handle, GWL_EXSTYLE);
            style |= WS_EX_LAYERED | WS_EX_NOACTIVATE;
            if (transparent) style |= WS_EX_TRANSPARENT;
            else style &= ~WS_EX_TRANSPARENT;
            SetWindowLong(this.Handle, GWL_EXSTYLE, style);
            SetWindowPos(this.Handle, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_LAYERED | WS_EX_NOACTIVATE;
                if (isLocked) cp.ExStyle |= WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void WndProc(ref Message m)
        {
            if (isLocked && m.Msg == WM_MOUSEACTIVATE)
            {
                m.Result = (IntPtr)MA_NOACTIVATE;
                return;
            }
            if (!isLocked && m.Msg == WM_NCHITTEST)
            {
                Point pt = this.PointToClient(new Point(m.LParam.ToInt32() & 0xFFFF, (m.LParam.ToInt32() >> 16) & 0xFFFF));
                const int grip = 10;
                if (!isCollapsed)
                {
                    if (pt.X >= this.ClientSize.Width - 16 && pt.Y >= this.ClientSize.Height - 16) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                    if (pt.X <= grip && pt.Y <= grip) { m.Result = (IntPtr)HTTOPLEFT; return; }
                    if (pt.X >= this.ClientSize.Width - grip && pt.Y <= grip) { m.Result = (IntPtr)HTTOPRIGHT; return; }
                    if (pt.X <= grip && pt.Y >= this.ClientSize.Height - grip) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                    if (pt.X <= grip) { m.Result = (IntPtr)HTLEFT; return; }
                    if (pt.X >= this.ClientSize.Width - grip) { m.Result = (IntPtr)HTRIGHT; return; }
                    if (pt.Y <= grip) { m.Result = (IntPtr)HTTOP; return; }
                    if (pt.Y >= this.ClientSize.Height - grip) { m.Result = (IntPtr)HTBOTTOM; return; }
                }
                if (pt.Y <= headerPanel.Height + 4 && pt.X < this.ClientSize.Width - 28)
                {
                    m.Result = (IntPtr)HTCAPTION;
                    return;
                }
            }
            base.WndProc(ref m);
        }

        public void SetShowOriginal(bool show) { showOriginalLine = show; Redraw(); }

        public void ToggleCollapse()
        {
            isCollapsed = !isCollapsed;
            if (isCollapsed)
            {
                if (this.Height >= 60) expandedHeight = this.Height;
                tabPanel.Visible = false;
                rtb.Visible = false;
                lblGrip.Visible = false;
                this.Height = 26;
                btnCollapse.Text = "+";
            }
            else
            {
                tabPanel.Visible = true;
                rtb.Visible = true;
                this.Height = Math.Max(110, expandedHeight);
                lblGrip.Visible = !isLocked;
                btnCollapse.Text = "-";
            }
        }

        public void SelectTab(string tabKey)
        {
            activeTab = tabKey;
            if (tabKey == "all")
            {
                unreadCounts["genel"] = 0; unreadCounts["parti"] = 0; unreadCounts["whisper"] = 0;
            }
            else if (unreadCounts.ContainsKey(tabKey))
            {
                unreadCounts[tabKey] = 0;
            }
            UpdateTabStyles();
            Redraw();
        }

        private void UpdateTabStyles()
        {
            string[][] defs = new string[][]
            {
                new string[] { "all",     "Tumu" },
                new string[] { "genel",   "Genel" },
                new string[] { "parti",   "Parti" },
                new string[] { "whisper", "Whisper" },
            };
            foreach (string[] d in defs)
            {
                string k = d[0];
                Label b;
                if (!tabButtons.TryGetValue(k, out b)) continue;
                bool active = (k == activeTab);
                int unread = unreadCounts.ContainsKey(k) ? unreadCounts[k] : 0;
                b.Text = (unread > 0 && !active) ? (d[1] + " (" + unread + ")") : d[1];
                if (active)
                {
                    b.BackColor = Color.FromArgb(20, 18, 14);
                    b.ForeColor = Color.FromArgb(255, 209, 0);
                    tabBorderColors[k] = Color.FromArgb(255, 209, 0);
                }
                else if (unread > 0)
                {
                    b.BackColor = Color.FromArgb(14, 24, 18);
                    b.ForeColor = Color.FromArgb(100, 240, 130);
                    tabBorderColors[k] = Color.FromArgb(70, 200, 105);
                }
                else
                {
                    b.BackColor = Color.FromArgb(10, 11, 15);
                    b.ForeColor = Color.FromArgb(165, 160, 148);
                    tabBorderColors[k] = Color.FromArgb(42, 37, 28);
                }
                b.Invalidate();
            }
        }

        public void SetLocked(bool locked)
        {
            isLocked = locked;
            draggingMove = false;
            draggingResize = false;
            if (this.IsHandleCreated)
            {
                int style = GetWindowLong(this.Handle, GWL_EXSTYLE);
                if (locked)
                {
                    style |= WS_EX_TRANSPARENT | WS_EX_NOACTIVATE;
                    isTransparentApplied = true;
                }
                else
                {
                    style &= ~WS_EX_TRANSPARENT;
                    style &= ~WS_EX_NOACTIVATE;
                    isTransparentApplied = false;
                }
                SetWindowLong(this.Handle, GWL_EXSTYLE, style);
                SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            }
            lblHdr.Text = locked ? "Turkce Sohbet" : "Turkce Sohbet  (Tasi / Boyutlandir)";
            UpdateHoverVisual();
            lblGrip.Visible = !isCollapsed;
            btnCollapse.Visible = true;
            if (!locked) { this.BringToFront(); lblGrip.BringToFront(); }
            this.Invalidate();
        }

        public void EnsureTopMostNoActivate()
        {
            if (!this.IsHandleCreated) return;
            this.TopMost = true;
            SetWindowPos(this.Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        public void ResetToVisibleScreen()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (isCollapsed) ToggleCollapse();
            this.Size = new Size(460, 215);
            this.Location = new Point(22, Math.Max(40, wa.Bottom - this.Height - 240));
            EnsureTopMostNoActivate();
        }

        private bool IsNearBottom()
        {
            if (rtb == null || !rtb.IsHandleCreated) return true;
            try
            {
                SCROLLINFO si = new SCROLLINFO();
                si.cbSize = (uint)Marshal.SizeOf(typeof(SCROLLINFO));
                si.fMask = SIF_ALL;
                if (!GetScrollInfo(rtb.Handle, SB_VERT, ref si)) return true;
                if (si.nMax <= (int)si.nPage) return true;
                return (si.nPos + (int)si.nPage) >= (si.nMax - 24);
            }
            catch { return true; }
        }

        private void BeginRtbUpdate()
        {
            if (rtb != null && rtb.IsHandleCreated)
                SendMessage(rtb.Handle, WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
        }

        private void EndRtbUpdate()
        {
            if (rtb != null && rtb.IsHandleCreated)
            {
                SendMessage(rtb.Handle, WM_SETREDRAW, (IntPtr)1, IntPtr.Zero);
                rtb.Invalidate();
            }
        }

        public void AddMessage(string tabGroup, string channelTag, Color channelColor, string sender, string original, string translated)
        {
            OverlayEntry entry = new OverlayEntry
            {
                TimeStr = DateTime.Now.ToString("HH:mm"),
                TabGroup = tabGroup,
                ChannelTag = channelTag,
                ChannelColor = channelColor,
                Sender = sender,
                Original = original,
                Translated = translated
            };
            entries.Add(entry);
            bool needTrim = false;
            if (entries.Count > TRIM_TRIGGER)
            {
                entries.RemoveRange(0, entries.Count - MAX_ENTRIES);
                needTrim = true;
            }

            if (activeTab != "all" && activeTab != tabGroup)
            {
                if (unreadCounts.ContainsKey(tabGroup))
                {
                    unreadCounts[tabGroup] = unreadCounts[tabGroup] + 1;
                    UpdateTabStyles();
                }
                return;
            }

            bool wasNearBottom = IsNearBottom();
            POINT_API savedPos = new POINT_API();
            if (!wasNearBottom && rtb.IsHandleCreated)
                SendMessage(rtb.Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref savedPos);

            if (needTrim)
            {
                Redraw(wasNearBottom, savedPos);
            }
            else
            {
                BeginRtbUpdate();
                try
                {
                    AppendEntryToRtb(entry);
                    if (wasNearBottom)
                    {
                        rtb.SelectionStart = rtb.TextLength;
                        SendMessage(rtb.Handle, WM_VSCROLL, (IntPtr)SB_BOTTOM, IntPtr.Zero);
                    }
                    else if (rtb.IsHandleCreated)
                    {
                        SendMessage(rtb.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref savedPos);
                    }
                }
                finally
                {
                    EndRtbUpdate();
                }
            }
        }

        public void ClearMessages()
        {
            entries.Clear();
            unreadCounts["genel"] = 0; unreadCounts["parti"] = 0; unreadCounts["whisper"] = 0;
            UpdateTabStyles();
            Redraw();
        }

        private void AppendEntryToRtb(OverlayEntry e)
        {
            rtb.SelectionStart = rtb.TextLength;
            rtb.SelectionColor = Color.FromArgb(120, 132, 154);
            rtb.SelectionFont = fntTime;
            rtb.AppendText(e.TimeStr + " ");

            rtb.SelectionColor = e.ChannelColor;
            rtb.SelectionFont = fntTag;
            rtb.AppendText("[" + e.ChannelTag + "] ");

            if (!string.IsNullOrEmpty(e.Sender))
            {
                rtb.SelectionColor = Color.FromArgb(248, 212, 102);
                rtb.SelectionFont = fntSender;
                rtb.AppendText(e.Sender + ": ");
            }

            rtb.SelectionColor = Color.FromArgb(240, 244, 252);
            rtb.SelectionFont = fntText;
            rtb.AppendText(e.Translated + Environment.NewLine);

            if (showOriginalLine && !string.IsNullOrEmpty(e.Original))
            {
                rtb.SelectionColor = Color.FromArgb(135, 148, 170);
                rtb.SelectionFont = fntOrig;
                rtb.AppendText("      (" + e.Original + ")" + Environment.NewLine);
            }
        }

        private void Redraw()
        {
            POINT_API zero = new POINT_API();
            Redraw(true, zero);
        }

        private void Redraw(bool scrollToBottom, POINT_API savedPos)
        {
            BeginRtbUpdate();
            try
            {
                rtb.Clear();
                int shown = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    OverlayEntry e = entries[i];
                    if (activeTab != "all" && e.TabGroup != activeTab) continue;
                    AppendEntryToRtb(e);
                    shown++;
                }
                if (shown == 0)
                {
                    string emptyHint = activeTab == "parti"
                        ? "Henuz Parti / Raid / Zindan / Guild mesaji yok."
                        : (activeTab == "whisper" ? "Henuz Whisper (fisilti) mesaji yok." : "Henuz mesaj yok.");
                    rtb.SelectionColor = Color.FromArgb(130, 145, 170);
                    rtb.SelectionFont = fntOrig;
                    rtb.AppendText("  " + emptyHint + Environment.NewLine);
                }
                if (scrollToBottom)
                {
                    rtb.SelectionStart = rtb.TextLength;
                    if (rtb.IsHandleCreated)
                        SendMessage(rtb.Handle, WM_VSCROLL, (IntPtr)SB_BOTTOM, IntPtr.Zero);
                }
                else if (rtb.IsHandleCreated)
                {
                    SendMessage(rtb.Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref savedPos);
                }
            }
            finally
            {
                EndRtbUpdate();
            }
        }
    }

    // =====================================================================
    // ANA PENCERE: TR->EN (Alt+T / Ctrl+T) + EN->TR CANLI OVERLAY + Alt+R
    // =====================================================================
    public class TranslatorForm : Form
    {
        private const int WM_HOTKEY = 0x0312;
        private const int HOTKEY_TR_TO_EN = 9001;
        private const int HOTKEY_EN_TO_TR = 9002;
        private const int HOTKEY_TOGGLE_LOCK = 9003;
        private const int HOTKEY_REFRESH = 9015;

        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        private const byte VK_CONTROL = 0x11;
        private const byte VK_MENU = 0x12;
        private const byte VK_SHIFT = 0x10;
        private const byte VK_RETURN = 0x0D;
        private const byte VK_A = 0x41;
        private const byte VK_C = 0x43;
        private const byte VK_V = 0x56;
        private const byte VK_T = 0x54;
        private const byte VK_R = 0x52;
        private const byte VK_L = 0x4C;
        private const byte VK_F9 = 0x78;

        private const uint KEYEVENTF_KEYUP = 0x0002;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("user32.dll")]
        private static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        private readonly Color colBg = Color.FromArgb(17, 20, 29);
        private readonly Color colCard = Color.FromArgb(25, 30, 44);
        private readonly Color colInput = Color.FromArgb(14, 17, 24);
        private readonly Color colText = Color.FromArgb(230, 234, 242);
        private readonly Color colMuted = Color.FromArgb(142, 153, 179);
        private readonly Color colGold = Color.FromArgb(240, 180, 41);
        private readonly Color colCyan = Color.FromArgb(0, 212, 255);
        private readonly Color colGreen = Color.FromArgb(34, 197, 94);
        private readonly Color colGreenBg = Color.FromArgb(19, 42, 30);
        private readonly Color colRed = Color.FromArgb(239, 68, 68);
        private readonly Color colRedBg = Color.FromArgb(45, 21, 25);
        private readonly Color colBtn = Color.FromArgb(38, 46, 66);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        private const string APP_VERSION = "2.3.5";
        private const string GITHUB_REPO = "FRKN74/ForeverTranslateZ";

        private readonly string cfgPath;

        private Label lblBadge;
        private Button btnDiagHeader;
        private bool hkTrToEnOk = false;
        private bool hkEnToTrOk = false;
        private CheckBox chkEnabled;
        private CheckBox chkAutoEnter;
        private ComboBox cmbHotkey;

        private CheckBox chkLiveOverlay;
        private CheckBox chkIncludeTrade;
        private CheckBox chkShowOriginal;
        private ComboBox cmbOpacity;
        private Button btnLockOverlay;
        private TextBox txtLogPath;

        private TextBox txtTestInput;
        private TextBox txtTestOutput;
        private RichTextBox rtbLog;
        private NotifyIcon trayIcon;

        private LiveOverlayForm overlay;
        private bool overlayLocked = true;
        private PixelBridgeWatcher pixelBridge;
        private volatile bool bridgeConnected = false;
        private OfflineEngineClient offlineEngine;
        private System.Windows.Forms.Timer chatLogTimer;
        private System.Windows.Forms.Timer focusTimer;
        private IntPtr lastForegroundHwnd = IntPtr.Zero;
        private long lastLogPos = -1;
        private string trackedLogPath = "";

        private class ChatJob
        {
            public string TabGroup;
            public string ChannelTag;
            public Color ChannelColor;
            public string Sender;
            public string Message;
        }
        private readonly object jobQueueLock = new object();
        private readonly Queue<ChatJob> hiJobQueue = new Queue<ChatJob>();
        private readonly Queue<ChatJob> loJobQueue = new Queue<ChatJob>();
        private readonly AutoResetEvent jobSignal = new AutoResetEvent(false);
        private volatile bool workerRunning = true;
        private Thread translateWorker;
        private readonly Dictionary<string, DateTime> seenMessages = new Dictionary<string, DateTime>();
        private readonly object dedupLock = new object();
        private readonly Dictionary<string, string> trCache = new Dictionary<string, string>();
        private readonly object cacheLock = new object();

        private bool TryMarkMessageSeen(string sender, string message)
        {
            string key = ((sender ?? "").Trim().ToLowerInvariant()) + "|" + ((message ?? "").Trim().ToLowerInvariant());
            DateTime now = DateTime.UtcNow;
            lock (dedupLock)
            {
                DateTime prev;
                if (seenMessages.TryGetValue(key, out prev) && (now - prev).TotalSeconds < 60.0)
                    return false;
                seenMessages[key] = now;
                if (seenMessages.Count > 600)
                {
                    List<string> stale = new List<string>();
                    foreach (KeyValuePair<string, DateTime> kv in seenMessages)
                    {
                        if ((now - kv.Value).TotalSeconds >= 60.0) stale.Add(kv.Key);
                    }
                    for (int i = 0; i < stale.Count; i++) seenMessages.Remove(stale[i]);
                    if (seenMessages.Count > 600) seenMessages.Clear();
                }
                return true;
            }
        }

        private bool isTranslating = false;
        private bool forceExit = false;

        public TranslatorForm()
        {
            string cfgDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForeverTranslateZ");
            cfgPath = Path.Combine(cfgDir, "translator.cfg");

            BuildUI();
            InitTray();

            overlay = new LiveOverlayForm();
            LoadOverlayBounds();
            overlay.OnBoundsSaved = SaveOverlayBounds;
            overlay.OnRefreshClicked = ForceRefreshChatLog;
            overlay.SetLocked(true);
            overlay.AddMessage("genel", "Bilgi", Color.FromArgb(140, 220, 160), "Sistem", "", "Hazir — Sekmelere tiklayabilir, basliktan surukleyip tasiyabilirsin.");

            DetectChatLogPath();
            InitChatLogPosition();
            ApplySelectedHotkey();
            StartChatLogWatcher();
            StartPixelBridge();
            StartFocusWatcher();
            UpdateOverlayVisibility();
            offlineEngine = new OfflineEngineClient(delegate(string m) { SafeLog(m, colCyan); });
            StartTranslateWorker();
            EnsureSelfHealingAssetsAsync();
            CheckForUpdatesAsync(false);
        }

        private void SafeOverlayInfo(string msg, Color color)
        {
            SafeLog(msg, color);
            if (this.IsHandleCreated)
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (overlay != null)
                        overlay.AddMessage("genel", "Bilgi", color, "Sistem", "", msg);
                });
            }
        }

        private static bool DownloadWithProgress(string url, string destPath, Action<int> onPercent)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "ForeverTranslate/" + APP_VERSION;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 60000;
            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            using (Stream netStream = resp.GetResponseStream())
            using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                long total = resp.ContentLength;
                long done = 0;
                int lastPct = -1;
                byte[] buf = new byte[65536];
                int n;
                while ((n = netStream.Read(buf, 0, buf.Length)) > 0)
                {
                    fs.Write(buf, 0, n);
                    done += n;
                    if (total > 0 && onPercent != null)
                    {
                        int pct = (int)((done * 100L) / total);
                        if (pct >= lastPct + 20 || pct == 100)
                        {
                            lastPct = pct;
                            onPercent(pct);
                        }
                    }
                }
            }
            return File.Exists(destPath) && new FileInfo(destPath).Length > 1024;
        }

        private static void CopyDirRecursive(string srcDir, string dstDir)
        {
            Directory.CreateDirectory(dstDir);
            foreach (string file in Directory.GetFiles(srcDir))
                File.Copy(file, Path.Combine(dstDir, Path.GetFileName(file)), true);
            foreach (string sub in Directory.GetDirectories(srcDir))
                CopyDirRecursive(sub, Path.Combine(dstDir, Path.GetFileName(sub)));
        }

        private void EnsureSelfHealingAssetsAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string localDir = Path.Combine(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "ForeverTranslateZ");
                    string modelsDir = Path.Combine(localDir, "models");
                    Directory.CreateDirectory(modelsDir);

                    string enginePath = Path.Combine(localDir, "FTZ_OfflineEngine.exe");
                    string baseUrl = "https://github.com/" + GITHUB_REPO + "/releases/latest/download/";
                    bool downloadedAnything = false;

                    // 1. Auto-download FTZ_OfflineEngine.exe if missing
                    if (!File.Exists(enginePath) || new FileInfo(enginePath).Length < 5000000)
                    {
                        SafeOverlayInfo("Ilk kurulum: Offline ceviri motoru indiriliyor (~43 MB)...", colGold);
                        string tmpExe = enginePath + ".tmp";
                        if (DownloadWithProgress(baseUrl + "FTZ_OfflineEngine.exe", tmpExe, delegate(int pct)
                        {
                            SafeLog("Offline motor indiriliyor: %" + pct, colGold);
                        }))
                        {
                            if (File.Exists(enginePath)) File.Delete(enginePath);
                            File.Move(tmpExe, enginePath);
                            downloadedAnything = true;
                            SafeOverlayInfo("Offline ceviri motoru kuruldu!", colGreen);
                        }
                    }

                    // 2. Auto-download HD tc-big models if no models are installed
                    bool hasEnTr = File.Exists(Path.Combine(modelsDir, "en_tr_big", "model.bin"))
                        || File.Exists(Path.Combine(modelsDir, "en_tr", "model", "model.bin"));
                    bool hasTrEn = File.Exists(Path.Combine(modelsDir, "tr_en_big", "model.bin"))
                        || File.Exists(Path.Combine(modelsDir, "tr_en", "model", "model.bin"));

                    string[][] bigPairs = new string[][]
                    {
                        new string[] { "en_tr_big", "FTZ_Models_en_tr_big.zip", hasEnTr ? "1" : "0" },
                        new string[] { "tr_en_big", "FTZ_Models_tr_en_big.zip", hasTrEn ? "1" : "0" }
                    };
                    foreach (string[] pair in bigPairs)
                    {
                        if (pair[2] == "1") continue;
                        string pairName = pair[0];
                        string zipName = pair[1];
                        string targetDir = Path.Combine(modelsDir, pairName);
                        string tmpZip = Path.Combine(modelsDir, pairName + ".zip");
                        string tmpExt = Path.Combine(modelsDir, "_tmp_" + pairName);
                        try
                        {
                            if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true);
                            SafeOverlayInfo("Ilk kurulum: HD dil modeli indiriliyor (" + pairName + ")...", colGold);
                            DownloadWithProgress(baseUrl + zipName, tmpZip, delegate(int pct)
                            {
                                SafeOverlayInfo("Dil modeli (" + pairName + "): %" + pct, colGold);
                            });
                            ZipFile.ExtractToDirectory(tmpZip, tmpExt);
                            string[] bins = Directory.GetFiles(tmpExt, "model.bin", SearchOption.AllDirectories);
                            if (bins.Length > 0)
                            {
                                string root = Path.GetDirectoryName(bins[0]);
                                if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
                                CopyDirRecursive(root, targetDir);
                                downloadedAnything = true;
                                SafeOverlayInfo("HD dil modeli hazir: " + pairName, colGreen);
                            }
                        }
                        catch (Exception ex)
                        {
                            SafeOverlayInfo("Model indirme hatasi (" + pairName + "): " + ex.Message, colRed);
                        }
                        finally
                        {
                            try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                            try { if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true); } catch { }
                        }
                    }

                    // 3. Auto-install WoW addon if WoW AddOns dir is found and addon is missing
                    string addonsDir = DetectAddOnsDir();
                    if (!string.IsNullOrEmpty(addonsDir))
                    {
                        string tocPath = Path.Combine(addonsDir, "ForeverTranslateZ", "ForeverTranslateZ.toc");
                        if (!File.Exists(tocPath))
                        {
                            string tmpDir = Path.Combine(Path.GetTempPath(), "FTZ_AutoAddon_" + Guid.NewGuid().ToString("N"));
                            Directory.CreateDirectory(tmpDir);
                            try
                            {
                                string zipFile = Path.Combine(tmpDir, "addon.zip");
                                string extDir = Path.Combine(tmpDir, "ext");
                                SafeOverlayInfo("WoW eklentisi eksik — otomatik kuruluyor...", colGold);
                                DownloadWithProgress("https://github.com/" + GITHUB_REPO + "/archive/refs/heads/main.zip", zipFile, null);
                                ZipFile.ExtractToDirectory(zipFile, extDir);
                                string[] tocs = Directory.GetFiles(extDir, "ForeverTranslateZ.toc", SearchOption.AllDirectories);
                                if (tocs.Length > 0)
                                {
                                    string srcAddon = Path.GetDirectoryName(tocs[0]);
                                    string dstAddon = Path.Combine(addonsDir, "ForeverTranslateZ");
                                    if (Directory.Exists(dstAddon)) Directory.Delete(dstAddon, true);
                                    CopyDirRecursive(srcAddon, dstAddon);
                                    SafeOverlayInfo("WoW eklentisi kuruldu! Oyunda /reload yazin.", colGreen);
                                }
                            }
                            catch { }
                            finally { try { Directory.Delete(tmpDir, true); } catch { } }
                        }
                    }

                    // 4. Verify engine boots and is v4+ (auto-upgrade old v3 engine that crashed on Turkish usernames)
                    if (offlineEngine != null)
                    {
                        string hsDetail;
                        bool hsOk = offlineEngine.VerifyHandshake(out hsDetail);
                        string rj = offlineEngine.LastReadyJson ?? "";
                        bool isV4 = hsOk && rj.IndexOf("\"engine\": 4", StringComparison.OrdinalIgnoreCase) >= 0;
                        if (!isV4)
                        {
                            try
                            {
                                offlineEngine.StopForRepair();
                                SafeOverlayInfo("Offline motor v4 guncelleniyor (~44 MB)...", colGold);
                                string tmpExe2 = enginePath + ".v4tmp";
                                if (DownloadWithProgress(baseUrl + "FTZ_OfflineEngine.exe", tmpExe2, delegate(int pct)
                                {
                                    SafeLog("Offline motor v4: %" + pct, colGold);
                                }))
                                {
                                    if (File.Exists(enginePath)) File.Delete(enginePath);
                                    File.Move(tmpExe2, enginePath);
                                    downloadedAnything = true;
                                }
                            }
                            catch { }
                            offlineEngine.PrewarmAsync();
                        }
                    }
                    if (downloadedAnything)
                        SafeOverlayInfo("Kurulum / guncelleme tamamlandi — ceviri hazir!", colGreen);
                }
                catch (Exception ex)
                {
                    SafeLog("Otomatik kurulum hatasi: " + ex.Message, colRed);
                    if (offlineEngine != null) offlineEngine.PrewarmAsync();
                }
            });
        }

        private void CheckForUpdatesAsync(bool manual)
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "ForeverTranslate/" + APP_VERSION);
                        string json = wc.DownloadString("https://api.github.com/repos/" + GITHUB_REPO + "/releases/latest");
                        Match mTag = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
                        if (!mTag.Success) return;
                        string latestTag = mTag.Groups[1].Value.Trim();
                        string latestVer = latestTag.TrimStart('v', 'V');

                        if (CompareSemVer(latestVer, APP_VERSION) <= 0)
                        {
                            if (manual)
                                this.BeginInvoke((MethodInvoker)delegate { MessageBox.Show("Zaten en guncel surumdesiniz (v" + APP_VERSION + ").", "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Information); });
                            return;
                        }

                        Match mZip = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/ForeverTranslateZ-[^""/]+\.zip)""");
                        if (!mZip.Success) mZip = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+\.zip)""");
                        Match mExe = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/ForeverTranslateZ\.exe)""");
                        if (!mExe.Success) mExe = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/ForeverTranslateZ-[^""/]+\.exe)""");
                        string zipUrl = mZip.Success ? mZip.Groups[1].Value : null;
                        string exeUrl = mExe.Success ? mExe.Groups[1].Value : null;

                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            DialogResult dr = MessageBox.Show(
                                "Yeni surum bulundu: " + latestTag + " (Mevcut: v" + APP_VERSION + ")\n\nAddon ve uygulamayi simdi otomatik guncellemek ister misiniz?",
                                "Forever Translate Guncelleme",
                                MessageBoxButtons.YesNo,
                                MessageBoxIcon.Information);
                            if (dr == DialogResult.Yes)
                                PerformAutoUpdateAsync(latestTag, zipUrl, exeUrl);
                        });
                    }
                }
                catch
                {
                    if (manual && this.IsHandleCreated)
                        this.BeginInvoke((MethodInvoker)delegate { MessageBox.Show("Guncelleme sunucusuna ulasilamadi.", "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Warning); });
                }
            });
        }

        private void PerformAutoUpdateAsync(string tag, string zipUrl, string exeUrl)
        {
            SafeLog("Guncelleme indiriliyor (" + tag + ")...", colGold);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string tmpDir = Path.Combine(Path.GetTempPath(), "ForeverTranslate_Update_" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(tmpDir);

                    // 1. Update Addon into WoW AddOns folder (best-effort; never abort EXE update if Program Files needs admin)
                    if (!string.IsNullOrEmpty(zipUrl))
                    {
                        try
                        {
                            string zipPath = Path.Combine(tmpDir, "addon.zip");
                            string extDir = Path.Combine(tmpDir, "ext");
                            using (WebClient wc = new WebClient())
                            {
                                wc.Headers.Add("User-Agent", "ForeverTranslate/" + APP_VERSION);
                                wc.DownloadFile(zipUrl, zipPath);
                            }
                            string addonsDir = DetectAddOnsDir();
                            if (!string.IsNullOrEmpty(addonsDir))
                            {
                                ZipFile.ExtractToDirectory(zipPath, extDir);
                                string[] tocs = Directory.GetFiles(extDir, "ForeverTranslateZ.toc", SearchOption.AllDirectories);
                                if (tocs.Length > 0)
                                {
                                    string srcAddon = Path.GetDirectoryName(tocs[0]);
                                    string targetAddon = Path.Combine(addonsDir, "ForeverTranslateZ");
                                    if (Directory.Exists(targetAddon)) Directory.Delete(targetAddon, true);
                                    CopyDirRecursive(srcAddon, targetAddon);
                                    SafeLog("Addon guncellendi: " + targetAddon, colGreen);
                                }
                            }
                        }
                        catch (UnauthorizedAccessException)
                        {
                            SafeLog("WoW eklentisi icin yonetici izni gerekli; uygulama guncellenmeye devam ediyor.", colGold);
                        }
                        catch (Exception exAddon)
                        {
                            SafeLog("Addon guncelleme uyarisi: " + exAddon.Message, colGold);
                        }
                    }

                    // 2. Self-update EXE via cmd.exe (avoids antivirus blocking temp .bat scripts)
                    if (!string.IsNullOrEmpty(exeUrl))
                    {
                        string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                        string newExe = Path.Combine(tmpDir, "ForeverTranslate_new.exe");
                        using (WebClient wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "ForeverTranslate/" + APP_VERSION);
                            wc.DownloadFile(exeUrl, newExe);
                        }
                        string cmdArgs = "/C timeout /t 2 /nobreak >nul & copy /Y \"" + newExe + "\" \"" + currentExe + "\" >nul & start \"\" \"" + currentExe + "\" & rmdir /S /Q \"" + tmpDir + "\" >nul 2>&1";

                        if (this.IsHandleCreated && !this.IsDisposed)
                        {
                            this.BeginInvoke((MethodInvoker)delegate
                            {
                                try
                                {
                                    forceExit = true;
                                    Process.Start(new ProcessStartInfo
                                    {
                                        FileName = "cmd.exe",
                                        Arguments = cmdArgs,
                                        WindowStyle = ProcessWindowStyle.Hidden,
                                        CreateNoWindow = true,
                                        UseShellExecute = false
                                    });
                                    Application.Exit();
                                }
                                catch (Exception exStart)
                                {
                                    forceExit = false;
                                    MessageBox.Show("Otomatik yeniden baslatma engellendi (" + exStart.Message + ").\nYeni dosya hazir: " + newExe,
                                        "Forever Translate", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                }
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    SafeLog("Guncelleme hatasi: " + ex.Message, colRed);
                }
            });
        }

        private static string TryDetectRunningWowFlavorDir()
        {
            string[] names = { "Wow", "WowClassic", "WowB", "WowT" };
            foreach (string n in names)
            {
                Process[] procs;
                try { procs = Process.GetProcessesByName(n); } catch { continue; }
                foreach (Process p in procs)
                {
                    try
                    {
                        IntPtr h = OpenProcess(0x1000, false, (uint)p.Id);
                        if (h != IntPtr.Zero)
                        {
                            try
                            {
                                StringBuilder sb = new StringBuilder(1024);
                                int sz = sb.Capacity;
                                if (QueryFullProcessImageName(h, 0, sb, ref sz) && sz > 0)
                                {
                                    string dir = Path.GetDirectoryName(sb.ToString());
                                    if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                                        return dir;
                                }
                            }
                            finally { CloseHandle(h); }
                        }
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            return null;
        }

        private string DetectAddOnsDir()
        {
            string runningDir = TryDetectRunningWowFlavorDir();
            if (!string.IsNullOrEmpty(runningDir))
            {
                string addons = Path.Combine(runningDir, "Interface", "AddOns");
                if (Directory.Exists(addons)) return addons;
            }
            string logPath = txtLogPath != null ? txtLogPath.Text.Trim() : "";
            if (!string.IsNullOrEmpty(logPath))
            {
                string logsDir = Path.GetDirectoryName(logPath);
                if (!string.IsNullOrEmpty(logsDir))
                {
                    string wowFlavorDir = Path.GetDirectoryName(logsDir);
                    if (!string.IsNullOrEmpty(wowFlavorDir))
                    {
                        string addons = Path.Combine(wowFlavorDir, "Interface", "AddOns");
                        if (Directory.Exists(addons)) return addons;
                    }
                }
            }
            string[] fallbacks = new string[]
            {
                @"C:\Program Files (x86)\World of Warcraft\_forever_\Interface\AddOns",
                @"D:\World of Warcraft\_forever_\Interface\AddOns",
                @"D:\Games\World of Warcraft\_forever_\Interface\AddOns",
                @"E:\World of Warcraft\_forever_\Interface\AddOns"
            };
            foreach (string fb in fallbacks)
                if (Directory.Exists(fb)) return fb;
            return null;
        }

        private static int CompareSemVer(string a, string b)
        {
            string[] pa = (a ?? "0").Split('.');
            string[] pb = (b ?? "0").Split('.');
            int len = Math.Max(pa.Length, pb.Length);
            for (int i = 0; i < len; i++)
            {
                int va = (i < pa.Length && int.TryParse(pa[i], out va)) ? va : 0;
                int vb = (i < pb.Length && int.TryParse(pb[i], out vb)) ? vb : 0;
                if (va != vb) return va.CompareTo(vb);
            }
            return 0;
        }

        private void StartFocusWatcher()
        {
            focusTimer = new System.Windows.Forms.Timer { Interval = 200 };
            focusTimer.Tick += delegate { UpdateOverlayVisibility(); };
            focusTimer.Start();
        }

        private bool IsWowOrSelfForeground()
        {
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                GetWindowThreadProcessId(fg, out pid);
                if (pid == 0) return false;
                if (pid == (uint)Process.GetCurrentProcess().Id) return true;
                using (Process p = Process.GetProcessById((int)pid))
                {
                    string n = p.ProcessName;
                    return string.Equals(n, "Wow", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "WowClassic", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "WowB", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(n, "WowT", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { return false; }
        }

        private void StartPixelBridge()
        {
            pixelBridge = new PixelBridgeWatcher(OnPixelBridgeMessage);
            pixelBridge.Start();
        }

        private void StartTranslateWorker()
        {
            translateWorker = new Thread(TranslateWorkerLoop) { IsBackground = true, Name = "FTZ_TranslateWorker" };
            translateWorker.Start();
        }

        private void EnqueueChatJob(string tabGroup, string channelTag, Color channelColor, string sender, string message, bool highPriority)
        {
            lock (jobQueueLock)
            {
                if (highPriority)
                {
                    while (hiJobQueue.Count >= 30) hiJobQueue.Dequeue();
                    hiJobQueue.Enqueue(new ChatJob { TabGroup = tabGroup, ChannelTag = channelTag, ChannelColor = channelColor, Sender = sender, Message = message });
                }
                else
                {
                    while (loJobQueue.Count >= 12) loJobQueue.Dequeue();
                    loJobQueue.Enqueue(new ChatJob { TabGroup = tabGroup, ChannelTag = channelTag, ChannelColor = channelColor, Sender = sender, Message = message });
                }
            }
            jobSignal.Set();
        }

        private void TranslateWorkerLoop()
        {
            while (workerRunning)
            {
                ChatJob job = null;
                lock (jobQueueLock)
                {
                    if (hiJobQueue.Count > 0) job = hiJobQueue.Dequeue();
                    else if (loJobQueue.Count > 0) job = loJobQueue.Dequeue();
                }
                if (job == null)
                {
                    jobSignal.WaitOne(250);
                    continue;
                }
                try
                {
                    string displayMsg = job.Message;
                    string origForSub = "";
                    if (!ShouldSkipTranslation(job.Message))
                    {
                        string detectedLang;
                        string tr = TranslateText(job.Message, "auto", "tr", out detectedLang);
                        bool sameOrTr = string.IsNullOrWhiteSpace(tr)
                            || string.Equals(detectedLang, "tr", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(tr.Trim(), job.Message.Trim(), StringComparison.OrdinalIgnoreCase);
                        if (!sameOrTr)
                        {
                            displayMsg = tr.Trim();
                            origForSub = job.Message;
                        }
                    }

                    ChatJob cap = job;
                    string capDisp = displayMsg, capOrig = origForSub;
                    if (this.IsHandleCreated)
                    {
                        this.BeginInvoke((MethodInvoker)delegate
                        {
                            if (overlay != null && chkLiveOverlay.Checked)
                                overlay.AddMessage(cap.TabGroup, cap.ChannelTag, cap.ChannelColor, cap.Sender, capOrig, capDisp);
                            Log("[" + cap.ChannelTag + "] " + cap.Sender + ": " + capDisp, Color.FromArgb(120, 210, 255));
                        });
                    }
                }
                catch { }
            }
        }

        private static bool IsAddonOrNpcSpam(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return true;
            if (Regex.IsMatch(msg, @"^(\[APR\]|Questie\b|\[Questie|\[DBM|DBM\b|\[BigWigs|\[RCLC|\[Details|\[WIM|\[Auctionator|\[FTZ|\[QGZ|\[Orcish\]|\[Darnassian\]|\[Thalassian\]|\[Zandali\]|\[Taurahe\]|\[Gutterspeak\])", RegexOptions.IgnoreCase))
                return true;
            if (msg.IndexOf("Map Pin Location", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        private static bool ShouldSkipTranslation(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return true;
            string s = msg.Trim();
            if (!Regex.IsMatch(s, @"[a-zA-ZçğıİöşüÇĞÖŞÜ]")) return true;
            if (s.Length <= 2 && !Regex.IsMatch(s, @"^(ty|np|ok|gg|mb|wb|gz|hi|no)$", RegexOptions.IgnoreCase)) return true;
            if (Regex.IsMatch(s, @"^(haha+|hehe+|hihi+|lol+|lmao+|rofl+|kek+|xd+|gg+s?|ok+|okay|kk+|x(\s+x)*|a{3,}|e{3,}|o{3,}|u{3,}|[?!.,;:)\-(]+)$", RegexOptions.IgnoreCase))
                return true;
            return false;
        }

        private void OnPixelBridgeMessage(byte pktType, string payload)
        {
            bridgeConnected = true;

            if (pktType == 3)
            {
                string addonVer = payload.StartsWith("FTZ/") ? payload.Substring(4).Trim() : (payload.StartsWith("FT/") ? payload.Substring(3).Trim() : payload.Trim());
                bool mismatch = !string.Equals(addonVer, APP_VERSION, StringComparison.OrdinalIgnoreCase);
                SafeLog("WoW Addon canli kopruye baglandi (" + payload + ")", mismatch ? colGold : colGreen);
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (overlay != null)
                        {
                            string infoMsg = mismatch
                                ? "Surum uyusmazligi: Addon v" + addonVer + " / Uygulama v" + APP_VERSION + " (Guncelleyin!)"
                                : "Canli kopru baglandi (v" + addonVer + ") — mesajlar anlik gelecek!";
                            overlay.AddMessage("genel", "Bilgi", mismatch ? colGold : Color.FromArgb(140, 220, 160), "Sistem", "", infoMsg);
                        }
                    });
                }
                return;
            }
            if (pktType == 4)
            {
                SafeLog("Kopru testi OK (" + payload + ")", colGreen);
                if (this.IsHandleCreated)
                {
                    this.BeginInvoke((MethodInvoker)delegate
                    {
                        if (overlay != null)
                            overlay.AddMessage("genel", "Bilgi", Color.FromArgb(140, 220, 160), "Sistem", "", "Kopru testi basarili (" + payload + ")");
                    });
                }
                return;
            }
            if (pktType != 1 || string.IsNullOrWhiteSpace(payload)) return;

            string[] parts = payload.Split(new char[] { '|' }, 3);
            if (parts.Length != 3) return;
            string ch = parts[0].ToUpperInvariant();
            string sender = parts[1].Trim();
            string message = CleanWowLinks(parts[2].Trim());
            if (string.IsNullOrWhiteSpace(message) || IsAddonOrNpcSpam(message)) return;

            string tabGroup = "genel";
            string channelTag = ch;
            Color channelColor = Color.FromArgb(235, 238, 245);
            bool hiPrio = false;

            if (ch == "PARTY") { tabGroup = "parti"; channelTag = "Parti"; channelColor = Color.FromArgb(170, 171, 255); hiPrio = true; }
            else if (ch == "INSTANCE") { tabGroup = "parti"; channelTag = "Zindan"; channelColor = Color.FromArgb(255, 127, 0); hiPrio = true; }
            else if (ch == "RAID") { tabGroup = "parti"; channelTag = "Raid"; channelColor = Color.FromArgb(255, 105, 40); hiPrio = true; }
            else if (ch == "GUILD") { tabGroup = "parti"; channelTag = "Guild"; channelColor = Color.FromArgb(64, 255, 64); hiPrio = true; }
            else if (ch == "WHISPER") { tabGroup = "whisper"; channelTag = "Whisper"; channelColor = Color.FromArgb(255, 128, 255); hiPrio = true; }
            else if (ch == "WHISPER_OUT") return;
            else if (ch == "YELL") { tabGroup = "genel"; channelTag = "Yell"; channelColor = Color.FromArgb(255, 64, 64); }
            else if (ch == "SAY") { tabGroup = "genel"; channelTag = "Say"; channelColor = Color.FromArgb(255, 255, 255); }
            else if (ch == "TRADE" || ch == "GENERAL" || ch == "LFG" || ch == "OTHER")
            {
                if (!chkIncludeTrade.Checked) return;
                tabGroup = "genel";
                channelTag = ch;
                channelColor = Color.FromArgb(235, 195, 165);
            }

            if (!TryMarkMessageSeen(sender, message)) return;
            EnqueueChatJob(tabGroup, channelTag, channelColor, sender, message, hiPrio);
        }

        private void BuildUI()
        {
            this.Text = "ForeverTranslateZ v" + APP_VERSION;
            this.Size = new Size(560, 620);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = colBg;
            this.ForeColor = colText;
            this.Font = new Font("Segoe UI", 9F);
            try { this.Icon = IconHelper.CreateFTIcon(64); } catch { }

            Label lblTitle = new Label
            {
                Text = "ForeverTranslateZ",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = colCyan,
                Location = new Point(16, 12),
                AutoSize = true
            };
            this.Controls.Add(lblTitle);

            lblBadge = new Label
            {
                Text = "● Aktif",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = colGreen,
                BackColor = colGreenBg,
                Padding = new Padding(8, 4, 8, 4),
                AutoSize = true,
                Location = new Point(390, 16)
            };
            this.Controls.Add(lblBadge);

            btnDiagHeader = new Button
            {
                Text = "Sistem Kontrol",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(24, 52, 78),
                ForeColor = colCyan,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Size = new Size(116, 26),
                Location = new Point(266, 15),
                Cursor = Cursors.Hand
            };
            btnDiagHeader.FlatAppearance.BorderColor = Color.FromArgb(45, 115, 165);
            btnDiagHeader.FlatAppearance.BorderSize = 1;
            btnDiagHeader.Click += delegate { OpenDiagnosticsModal(); };
            this.Controls.Add(btnDiagHeader);

            // Card 1: Giden & Gelen Kisayollar
            Panel card1 = MakeCard(16, 52, 512, 108);
            this.Controls.Add(card1);

            chkEnabled = new CheckBox
            {
                Text = "Kisayol cevirisi aktif  (Alt+R: Gelen mesaji Turkceye cevir)",
                Checked = true,
                ForeColor = colText,
                Location = new Point(12, 10),
                AutoSize = true
            };
            chkEnabled.CheckedChanged += delegate { UpdateStatusBadge(); };
            card1.Controls.Add(chkEnabled);

            Label lblHk = new Label { Text = "TR -> EN Kisayol:", ForeColor = colMuted, Location = new Point(12, 42), AutoSize = true };
            card1.Controls.Add(lblHk);

            cmbHotkey = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(122, 38),
                Width = 150,
                BackColor = colInput,
                ForeColor = colText
            };
            cmbHotkey.Items.AddRange(new object[] { "Alt + T", "Ctrl + T", "F9", "Ctrl + Shift + T" });
            cmbHotkey.SelectedIndex = 0;
            cmbHotkey.SelectedIndexChanged += delegate { ApplySelectedHotkey(); SaveOverlayBounds(); };
            card1.Controls.Add(cmbHotkey);

            chkAutoEnter = new CheckBox
            {
                Text = "Cevirdikten sonra otomatik Enter bas (kapali onerilir)",
                Checked = false,
                ForeColor = colMuted,
                Location = new Point(12, 74),
                AutoSize = true
            };
            card1.Controls.Add(chkAutoEnter);

            // Card 2: Canli Turkce Sohbet Overlay
            Panel card2 = MakeCard(16, 170, 512, 146);
            this.Controls.Add(card2);

            chkLiveOverlay = new CheckBox
            {
                Text = "Canli Turkce Sohbet Overlay (Alt+Y: Yenile)",
                Checked = true,
                ForeColor = colGold,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Location = new Point(12, 10),
                AutoSize = true
            };
            chkLiveOverlay.CheckedChanged += delegate { UpdateOverlayVisibility(); };
            card2.Controls.Add(chkLiveOverlay);

            chkIncludeTrade = new CheckBox
            {
                Text = "Trade / General / LFG kanallarini da dahil et",
                Checked = false,
                ForeColor = colText,
                Location = new Point(12, 36),
                AutoSize = true
            };
            card2.Controls.Add(chkIncludeTrade);

            chkShowOriginal = new CheckBox
            {
                Text = "Orijinal Ingilizce satiri da altinda goster",
                Checked = false,
                ForeColor = colText,
                Location = new Point(12, 60),
                AutoSize = true
            };
            chkShowOriginal.CheckedChanged += delegate { if (overlay != null) overlay.SetShowOriginal(chkShowOriginal.Checked); };
            card2.Controls.Add(chkShowOriginal);

            Label lblOp = new Label { Text = "Saydamlik:", ForeColor = colMuted, Location = new Point(345, 38), AutoSize = true };
            card2.Controls.Add(lblOp);

            cmbOpacity = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(415, 34),
                Width = 82,
                BackColor = colInput,
                ForeColor = colText
            };
            cmbOpacity.Items.AddRange(new object[] { "%45", "%60", "%75", "%90" });
            cmbOpacity.SelectedIndex = 1; // %60 WoW-tarzi varsayilan
            cmbOpacity.SelectedIndexChanged += delegate
            {
                double[] vals = new double[] { 0.45, 0.60, 0.75, 0.90 };
                int idx = cmbOpacity.SelectedIndex;
                if (overlay != null && idx >= 0 && idx < vals.Length) overlay.SetBaseOpacity(vals[idx]);
                SaveOverlayBounds();
            };
            card2.Controls.Add(cmbOpacity);

            btnLockOverlay = new Button
            {
                Text = "Tasi / Boyutlandir (Alt+L)",
                FlatStyle = FlatStyle.Flat,
                BackColor = colBtn,
                ForeColor = colText,
                Location = new Point(12, 88),
                Size = new Size(158, 26),
                Cursor = Cursors.Hand
            };
            btnLockOverlay.FlatAppearance.BorderSize = 0;
            btnLockOverlay.Click += delegate { ToggleOverlayLock(); };
            card2.Controls.Add(btnLockOverlay);

            Button btnShowReset = new Button
            {
                Text = "Sohbeti Goster",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(22, 130, 72),
                ForeColor = Color.White,
                Location = new Point(176, 88),
                Size = new Size(106, 26),
                Cursor = Cursors.Hand
            };
            btnShowReset.FlatAppearance.BorderSize = 0;
            btnShowReset.Click += delegate
            {
                chkLiveOverlay.Checked = true;
                overlay.Show();
                overlay.ResetToVisibleScreen();
                SaveOverlayBounds();
            };
            card2.Controls.Add(btnShowReset);

            Button btnClearOv = new Button
            {
                Text = "Temizle",
                FlatStyle = FlatStyle.Flat,
                BackColor = colBtn,
                ForeColor = colText,
                Location = new Point(288, 88),
                Size = new Size(80, 26),
                Cursor = Cursors.Hand
            };
            btnClearOv.FlatAppearance.BorderSize = 0;
            btnClearOv.Click += delegate { if (overlay != null) overlay.ClearMessages(); };
            card2.Controls.Add(btnClearOv);

            Button btnTray = new Button
            {
                Text = "Tepsiye Kucult",
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(20, 85, 115),
                ForeColor = Color.White,
                Location = new Point(374, 88),
                Size = new Size(122, 26),
                Cursor = Cursors.Hand
            };
            btnTray.FlatAppearance.BorderSize = 0;
            btnTray.Click += delegate { MinimizeToTray(); };
            card2.Controls.Add(btnTray);

            txtLogPath = new TextBox
            {
                Location = new Point(12, 118),
                Width = 484,
                BackColor = colInput,
                ForeColor = colMuted,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8F)
            };
            card2.Controls.Add(txtLogPath);

            // Card 3: Hizli Test
            Panel card3 = MakeCard(16, 326, 512, 92);
            this.Controls.Add(card3);

            Label lblTest = new Label { Text = "Hizli Test (TR -> EN):", ForeColor = colMuted, Location = new Point(12, 8), AutoSize = true };
            card3.Controls.Add(lblTest);

            txtTestInput = new TextBox
            {
                Location = new Point(12, 28),
                Width = 392,
                BackColor = colInput,
                ForeColor = colText,
                BorderStyle = BorderStyle.FixedSingle,
                Text = "Merhaba arkadaslar, 2 dakika bekler misiniz manam bitti"
            };
            card3.Controls.Add(txtTestInput);

            Button btnTest = new Button
            {
                Text = "Cevir",
                FlatStyle = FlatStyle.Flat,
                BackColor = colGold,
                ForeColor = colBg,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Location = new Point(412, 27),
                Size = new Size(84, 24),
                Cursor = Cursors.Hand
            };
            btnTest.FlatAppearance.BorderSize = 0;
            btnTest.Click += delegate { RunManualTest(); };
            card3.Controls.Add(btnTest);

            txtTestOutput = new TextBox
            {
                Location = new Point(12, 58),
                Width = 484,
                BackColor = colInput,
                ForeColor = Color.FromArgb(94, 234, 212),
                BorderStyle = BorderStyle.FixedSingle,
                ReadOnly = true
            };
            card3.Controls.Add(txtTestOutput);

            // Log Box
            rtbLog = new RichTextBox
            {
                Location = new Point(16, 428),
                Size = new Size(512, 140),
                BackColor = colInput,
                ForeColor = colText,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = new Font("Consolas", 8.5F)
            };
            this.Controls.Add(rtbLog);
        }

        private Panel MakeCard(int x, int y, int w, int h)
        {
            return new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = colCard };
        }

        private void DetectChatLogPath()
        {
            string runningDir = TryDetectRunningWowFlavorDir();
            if (!string.IsNullOrEmpty(runningDir))
            {
                string liveLog = Path.Combine(runningDir, "Logs", "WoWChatLog.txt");
                if (File.Exists(liveLog) || Directory.Exists(Path.GetDirectoryName(liveLog)))
                {
                    txtLogPath.Text = liveLog;
                    return;
                }
            }
            string[] candidates = new string[]
            {
                @"C:\Program Files (x86)\World of Warcraft\_forever_\Logs\WoWChatLog.txt",
                @"D:\World of Warcraft\_forever_\Logs\WoWChatLog.txt",
                @"D:\Games\World of Warcraft\_forever_\Logs\WoWChatLog.txt",
                @"E:\World of Warcraft\_forever_\Logs\WoWChatLog.txt",
                @"C:\Program Files (x86)\World of Warcraft\_classic_era_\Logs\WoWChatLog.txt",
                @"C:\Program Files (x86)\World of Warcraft\_classic_\Logs\WoWChatLog.txt",
                @"C:\Program Files (x86)\World of Warcraft\_retail_\Logs\WoWChatLog.txt",
            };
            foreach (string c in candidates)
            {
                if (File.Exists(c) || Directory.Exists(Path.GetDirectoryName(c)))
                {
                    txtLogPath.Text = c;
                    return;
                }
            }
            txtLogPath.Text = candidates[0];
        }

        private void LoadOverlayBounds()
        {
            try
            {
                if (!File.Exists(cfgPath)) return;
                foreach (string line in File.ReadAllLines(cfgPath))
                {
                    string[] kv = line.Split(new char[] { '=' }, 2);
                    if (kv.Length != 2) continue;
                    int v;
                    if (kv[0] == "x" && int.TryParse(kv[1], out v)) overlay.Left = v;
                    else if (kv[0] == "y" && int.TryParse(kv[1], out v)) overlay.Top = v;
                    else if (kv[0] == "w" && int.TryParse(kv[1], out v) && v >= 260) overlay.Width = v;
                    else if (kv[0] == "h" && int.TryParse(kv[1], out v) && v >= 90) overlay.Height = v;
                    else if (kv[0] == "hotkey" && int.TryParse(kv[1], out v) && v >= 0 && v < cmbHotkey.Items.Count)
                        cmbHotkey.SelectedIndex = v;
                    else if (kv[0] == "opacity" && int.TryParse(kv[1], out v) && cmbOpacity != null && v >= 0 && v < cmbOpacity.Items.Count)
                        cmbOpacity.SelectedIndex = v;
                }
            }
            catch { }
        }

        private void SaveOverlayBounds()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                string[] lines = new string[]
                {
                    "x=" + overlay.Left,
                    "y=" + overlay.Top,
                    "w=" + overlay.Width,
                    "h=" + overlay.Height,
                    "hotkey=" + cmbHotkey.SelectedIndex,
                    "opacity=" + (cmbOpacity != null ? cmbOpacity.SelectedIndex : 1)
                };
                File.WriteAllLines(cfgPath, lines);
            }
            catch { }
        }

        private void UpdateOverlayVisibility()
        {
            if (overlay == null) return;
            if (cmbHotkey != null && cmbHotkey.DroppedDown) return;
            if (cmbOpacity != null && cmbOpacity.DroppedDown) return;

            IntPtr fg = GetForegroundWindow();
            bool fgChanged = (fg != lastForegroundHwnd);
            lastForegroundHwnd = fg;

            bool shouldShow = chkLiveOverlay.Checked && (!overlayLocked || IsWowOrSelfForeground());
            if (shouldShow)
            {
                if (!overlay.Visible)
                {
                    overlay.Show();
                    overlay.SetLocked(overlayLocked);
                    overlay.EnsureTopMostNoActivate();
                }
                else if (fgChanged && fg != this.Handle)
                {
                    overlay.EnsureTopMostNoActivate();
                }
            }
            else
            {
                if (overlay.Visible) overlay.Hide();
            }
        }

        private void InitChatLogPosition()
        {
            string path = txtLogPath.Text.Trim();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    lastLogPos = fs.Length;
                    trackedLogPath = path;
                }
                Log("WoWChatLog izleniyor: " + path, colMuted);
            }
            catch { }
        }

        private void StartChatLogWatcher()
        {
            chatLogTimer = new System.Windows.Forms.Timer { Interval = 450 };
            chatLogTimer.Tick += delegate { PollChatLog(); };
            chatLogTimer.Start();
        }

        private void PollChatLog()
        {
            if (!chkLiveOverlay.Checked) return;
            string path = txtLogPath.Text.Trim();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;

            try
            {
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long len = fs.Length;
                    if (trackedLogPath != path || lastLogPos < 0 || len < lastLogPos)
                    {
                        lastLogPos = len;
                        trackedLogPath = path;
                        return;
                    }
                    if (len == lastLogPos) return;

                    // When real-time PixelBridge is active, NEVER dump WoWChatLog.txt zone-change bursts!
                    // Just advance the cursor so old buffered/NPC/addon lines never replay.
                    if (bridgeConnected)
                    {
                        lastLogPos = len;
                        return;
                    }

                    // Fallback mode (only if addon bridge is not running): cap burst to newest 8 lines
                    List<string> batch = new List<string>();
                    fs.Seek(lastLogPos, SeekOrigin.Begin);
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string ln;
                        while ((ln = sr.ReadLine()) != null)
                        {
                            ln = ln.Replace("\0", "").Trim();
                            if (!string.IsNullOrEmpty(ln)) batch.Add(ln);
                        }
                    }
                    lastLogPos = fs.Position;
                    int startIdx = Math.Max(0, batch.Count - 8);
                    for (int i = startIdx; i < batch.Count; i++)
                        ProcessChatLogLine(batch[i]);
                }
            }
            catch { }
        }

        private void ForceRefreshChatLog()
        {
            string path = txtLogPath.Text.Trim();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
            try
            {
                List<string> tailLines = new List<string>();
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long len = fs.Length;
                    long startPos = Math.Max(0, len - 8192);
                    fs.Seek(startPos, SeekOrigin.Begin);
                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        if (startPos > 0) sr.ReadLine();
                        string ln;
                        while ((ln = sr.ReadLine()) != null)
                        {
                            ln = ln.Replace("\0", "").Trim();
                            if (!string.IsNullOrEmpty(ln)) tailLines.Add(ln);
                        }
                    }
                    lastLogPos = len;
                    trackedLogPath = path;
                }
                int added = 0;
                int startIdx = Math.Max(0, tailLines.Count - 10);
                for (int i = startIdx; i < tailLines.Count; i++)
                {
                    if (ProcessChatLogLine(tailLines[i]))
                        added++;
                }
                Log("Yenile: " + (added > 0 ? (added + " yeni satir.") : "Yeni mesaj yok."), colMuted);
            }
            catch { }
        }

        private static string CleanWowLinks(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = Regex.Replace(s, @"\|c[0-9a-fA-F]{8}\|H[^|]+\|h(.*?)\|h\|r", "$1");
            s = Regex.Replace(s, @"\|H[^|]+\|h(.*?)\|h", "$1");
            s = Regex.Replace(s, @"\|c[0-9a-fA-F]{8}", "");
            s = Regex.Replace(s, @"\|A:[^|]+\|a", "");
            s = Regex.Replace(s, @"\|T[^|]+\|t", "");
            s = Regex.Replace(s, @"\|K[^|]+\|k", "");
            s = Regex.Replace(s, @"\{rt\d\}", "", RegexOptions.IgnoreCase);
            s = s.Replace("|r", "");
            s = Regex.Replace(s, @"\s{2,}", " ");
            return s.Trim();
        }

        private static string StripRealm(string name)
        {
            int idx = name.IndexOf('-');
            return idx > 0 ? name.Substring(0, idx) : name;
        }

        private bool ProcessChatLogLine(string rawLine)
        {
            if (string.IsNullOrWhiteSpace(rawLine)) return false;
            Match mTime = Regex.Match(rawLine, @"^\d+/\d+\s+\d+:\d+:\d+\.\d+\s+(.+)$");
            string body = mTime.Success ? mTime.Groups[1].Value.Trim() : rawLine.Trim();
            body = CleanWowLinks(body);
            if (string.IsNullOrEmpty(body)) return false;

            string tabGroup = "genel";
            string channelTag = null;
            Color channelColor = Color.White;
            string sender = "";
            string message = null;

            Match mBracket = Regex.Match(body, @"^\[([^\]]+)\]\s+([^:]+):\s+(.+)$");
            if (mBracket.Success)
            {
                string ch = mBracket.Groups[1].Value.Trim();
                sender = StripRealm(mBracket.Groups[2].Value.Trim());
                message = mBracket.Groups[3].Value.Trim();
                string chLow = ch.ToLowerInvariant();
                if (chLow.Contains("party")) { tabGroup = "parti"; channelTag = "Parti"; channelColor = Color.FromArgb(110, 175, 255); }
                else if (chLow.Contains("instance")) { tabGroup = "parti"; channelTag = "Zindan"; channelColor = Color.FromArgb(255, 165, 65); }
                else if (chLow.Contains("raid")) { tabGroup = "parti"; channelTag = "Raid"; channelColor = Color.FromArgb(255, 130, 50); }
                else if (chLow.Contains("guild") || chLow.Contains("officer")) { tabGroup = "parti"; channelTag = "Guild"; channelColor = Color.FromArgb(75, 235, 110); }
                else if (chkIncludeTrade.Checked)
                {
                    tabGroup = "genel";
                    channelTag = ch.Length > 10 ? ch.Substring(0, 10) : ch;
                    channelColor = Color.FromArgb(235, 195, 165);
                }
                else return false;
            }
            else
            {
                Match mVerb = Regex.Match(body, @"^(.+?)\s+(whispers|says|yells):\s+(.+)$", RegexOptions.IgnoreCase);
                if (mVerb.Success)
                {
                    sender = StripRealm(mVerb.Groups[1].Value.Trim());
                    if (sender.StartsWith("To ", StringComparison.OrdinalIgnoreCase)) return false;
                    string verb = mVerb.Groups[2].Value.ToLowerInvariant();
                    message = mVerb.Groups[3].Value.Trim();
                    if (verb == "whispers") { tabGroup = "whisper"; channelTag = "Whisper"; channelColor = Color.FromArgb(230, 135, 255); }
                    else if (verb == "yells") { tabGroup = "genel"; channelTag = "Yell"; channelColor = Color.FromArgb(255, 95, 95); }
                    else { tabGroup = "genel"; channelTag = "Say"; channelColor = Color.FromArgb(235, 238, 245); }
                }
                else return false;
            }

            string cleanMsg = CleanWowLinks(message);
            if (string.IsNullOrWhiteSpace(cleanMsg) || IsAddonOrNpcSpam(cleanMsg)) return false;
            if (!TryMarkMessageSeen(sender, cleanMsg)) return false;

            bool hiPrio = (tabGroup == "parti" || tabGroup == "whisper");
            EnqueueChatJob(tabGroup, channelTag, channelColor, sender, cleanMsg, hiPrio);
            return true;
        }

        private void ToggleOverlayLock()
        {
            overlayLocked = !overlayLocked;
            overlay.SetLocked(overlayLocked);
            if (overlayLocked) SaveOverlayBounds();
            btnLockOverlay.Text = overlayLocked ? "Tasi / Boyutlandir (Alt+L)" : "Konum & Boyutu Kilitle (Alt+L)";
            btnLockOverlay.BackColor = overlayLocked ? colBtn : colGold;
            btnLockOverlay.ForeColor = overlayLocked ? colText : colBg;
        }

        private void OnCloseCleanupHotkeys()
        {
            int[] ids = { HOTKEY_TR_TO_EN, HOTKEY_EN_TO_TR, HOTKEY_TOGGLE_LOCK, HOTKEY_REFRESH };
            foreach (int id in ids) try { UnregisterHotKey(this.Handle, id); } catch { }
        }

        private void InitTray()
        {
            ContextMenu menu = new ContextMenu();
            menu.MenuItems.Add("Pencereyi Ac", delegate { RestoreFromTray(); });
            menu.MenuItems.Add("Sistem Kontrolu (Tanilama)", delegate { RestoreFromTray(); OpenDiagnosticsModal(); });
            menu.MenuItems.Add("Canli Sohbeti Goster / Sifirla", delegate { chkLiveOverlay.Checked = true; overlay.Show(); overlay.ResetToVisibleScreen(); SaveOverlayBounds(); });
            menu.MenuItems.Add("Guncellemeleri Kontrol Et", delegate { CheckForUpdatesAsync(true); });
            menu.MenuItems.Add("Tasi / Boyutlandir (Alt+L)", delegate { ToggleOverlayLock(); });
            menu.MenuItems.Add("Cikis", delegate
            {
                forceExit = true;
                trayIcon.Visible = false;
                Application.Exit();
            });

            trayIcon = new NotifyIcon
            {
                Icon = IconHelper.CreateFTIcon(64),
                Text = "Forever Translate (TR <-> EN)",
                Visible = true,
                ContextMenu = menu
            };
            trayIcon.DoubleClick += delegate { RestoreFromTray(); };
        }

        private void MinimizeToTray()
        {
            this.Hide();
            trayIcon.ShowBalloonTip(1400, "Forever Translate",
                "Sag altta calisiyor. " + cmbHotkey.Text + " (TR->EN), Alt+R (EN->TR), Alt+L (Tasi).",
                ToolTipIcon.Info);
        }

        private void RestoreFromTray()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.Activate();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!forceExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                MinimizeToTray();
                return;
            }
            SaveOverlayBounds();
            OnCloseCleanupHotkeys();
            workerRunning = false;
            try { jobSignal.Set(); } catch { }
            if (offlineEngine != null) offlineEngine.Dispose();
            if (pixelBridge != null) pixelBridge.Stop();
            if (focusTimer != null) focusTimer.Stop();
            if (chatLogTimer != null) chatLogTimer.Stop();
            if (overlay != null) overlay.Close();
            if (trayIcon != null) trayIcon.Visible = false;
            base.OnFormClosing(e);
        }

        private void ApplySelectedHotkey()
        {
            OnCloseCleanupHotkeys();

            uint mod = MOD_ALT | MOD_NOREPEAT;
            uint vk = VK_T;
            int idx = cmbHotkey.SelectedIndex;
            if (idx == 1) { mod = MOD_CONTROL | MOD_NOREPEAT; vk = VK_T; }
            else if (idx == 2) { mod = MOD_NOREPEAT; vk = VK_F9; }
            else if (idx == 3) { mod = MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT; vk = VK_T; }

            hkTrToEnOk = RegisterHotKey(this.Handle, HOTKEY_TR_TO_EN, mod, vk);
            hkEnToTrOk = RegisterHotKey(this.Handle, HOTKEY_EN_TO_TR, MOD_ALT | MOD_NOREPEAT, VK_R);
            RegisterHotKey(this.Handle, HOTKEY_TOGGLE_LOCK, MOD_ALT | MOD_NOREPEAT, VK_L);
            RegisterHotKey(this.Handle, HOTKEY_REFRESH, MOD_ALT | MOD_NOREPEAT, 0x59);
            UpdateStatusBadge();
        }

        private void UpdateStatusBadge()
        {
            if (chkEnabled.Checked)
            {
                lblBadge.Text = "● Aktif (" + cmbHotkey.Text + ")";
                lblBadge.ForeColor = colGreen;
                lblBadge.BackColor = colGreenBg;
            }
            else
            {
                lblBadge.Text = "○ Duraklatildi";
                lblBadge.ForeColor = colRed;
                lblBadge.BackColor = colRedBg;
            }
            lblBadge.Location = new Point(this.ClientSize.Width - lblBadge.Width - 18, 16);
            if (btnDiagHeader != null)
                btnDiagHeader.Location = new Point(lblBadge.Left - btnDiagHeader.Width - 10, 15);
        }

        private void OpenDiagnosticsModal()
        {
            using (DiagnosticModalForm dlg = new DiagnosticModalForm(this))
            {
                dlg.ShowDialog(this);
            }
        }

        internal void RunSingleDiagnosticStep(int stepIndex, out int status, out string metric, out string detail)
        {
            // status: 1 = OK (green), 2 = Warning (amber), 3 = Fail (red)
            status = 1;
            metric = "OK";
            detail = "";

            string localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ForeverTranslateZ");
            string modelsDir = Path.Combine(localDir, "models");

            if (stepIndex == 0)
            {
                // 1. OS, Architecture, Unicode Path & Disk Space
                bool is64 = Environment.Is64BitOperatingSystem;
                bool hasNonAscii = false;
                for (int i = 0; i < localDir.Length; i++)
                    if (localDir[i] > 127) { hasNonAscii = true; break; }

                long freeMb = -1;
                try
                {
                    string root = Path.GetPathRoot(localDir);
                    if (!string.IsNullOrEmpty(root))
                        freeMb = new DriveInfo(root).AvailableFreeSpace / (1024L * 1024L);
                }
                catch { }

                bool hasSysCrt = File.Exists(Path.Combine(Environment.SystemDirectory, "msvcp140.dll"));
                if (!is64)
                {
                    status = 3;
                    metric = "32-bit OS";
                    detail = "Offline motor 64-bit Windows gerektirir.";
                    return;
                }
                if (freeMb >= 0 && freeMb < 600)
                {
                    status = 2;
                    metric = freeMb + " MB bos";
                    detail = "Disk alani az (" + freeMb + " MB). Modeller icin en az 600 MB onerilir.";
                    return;
                }
                metric = (is64 ? "64-bit" : "32-bit") + (freeMb > 0 ? (" · " + (freeMb / 1024) + " GB bos") : "");
                detail = (hasNonAscii ? "Turkce/Unicode kullanici yolu algilandi (v4 Unicode korumasi aktif)." : "Kullanici yolu ASCII uyumlu.")
                    + (hasSysCrt ? " Sistem VC++ mevcut." : " Sistem VC++ yok (gomulu CRT kullanilacak).");
                return;
            }

            if (stepIndex == 1)
            {
                // 2. GitHub Releases connectivity & version check
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    using (WebClient wc = new WebClient())
                    {
                        wc.Encoding = Encoding.UTF8;
                        wc.Headers.Add("User-Agent", "ForeverTranslate/" + APP_VERSION);
                        string json = wc.DownloadString("https://api.github.com/repos/" + GITHUB_REPO + "/releases/latest");
                        sw.Stop();
                        Match mTag = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
                        string latest = mTag.Success ? mTag.Groups[1].Value.Trim().TrimStart('v', 'V') : APP_VERSION;
                        if (CompareSemVer(latest, APP_VERSION) > 0)
                        {
                            status = 2;
                            metric = "v" + latest + " mevcut";
                            detail = "Yeni surum var (Mevcut: v" + APP_VERSION + " -> Son: v" + latest + "). Guncellemeniz onerilir.";
                        }
                        else
                        {
                            status = 1;
                            metric = "v" + APP_VERSION + " · " + sw.ElapsedMilliseconds + " ms";
                            detail = "GitHub sunucusuna erisim basarili, uygulama guncel.";
                        }
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    status = 2;
                    metric = "Cevrimdisi";
                    detail = "GitHub'a ulasilamadi (" + ex.Message + "). Kurulu modellerle offline calismaya devam eder.";
                }
                return;
            }

            if (stepIndex == 2)
            {
                // 3. Offline Engine Binary (FTZ_OfflineEngine.exe)
                string exe = offlineEngine != null ? offlineEngine.ResolvedExePath : null;
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe))
                {
                    status = 3;
                    metric = "Eksik!";
                    detail = "FTZ_OfflineEngine.exe bulunamadi! 'Otomatik Onar' butonuna basarak indirin.";
                    return;
                }
                long sizeMb = new FileInfo(exe).Length / (1024L * 1024L);
                if (sizeMb < 15)
                {
                    status = 3;
                    metric = sizeMb + " MB (Bozuk)";
                    detail = "Motor dosyasi yarim inmis veya bozuk (" + exe + "). 'Otomatik Onar' ile yenileyin.";
                    return;
                }
                status = 1;
                metric = sizeMb + " MB · Hazir";
                detail = exe;
                return;
            }

            if (stepIndex == 3)
            {
                // 4. Neural Models (en_tr_big / tr_en_big or Argos fallback)
                string enTrBig = Path.Combine(modelsDir, "en_tr_big", "model.bin");
                string trEnBig = Path.Combine(modelsDir, "tr_en_big", "model.bin");
                string enTrSpm = Path.Combine(modelsDir, "en_tr_big", "source.spm");
                string trEnSpm = Path.Combine(modelsDir, "tr_en_big", "source.spm");

                bool bigEnOk = File.Exists(enTrBig) && new FileInfo(enTrBig).Length > 50000000 && File.Exists(enTrSpm);
                bool bigTrOk = File.Exists(trEnBig) && new FileInfo(trEnBig).Length > 50000000 && File.Exists(trEnSpm);

                if (bigEnOk && bigTrOk)
                {
                    long mb = (new FileInfo(enTrBig).Length + new FileInfo(trEnBig).Length) / (1024L * 1024L);
                    status = 1;
                    metric = "HD tc-big · " + mb + " MB";
                    detail = "Yuksek kaliteli EN->TR ve TR->EN modelleri tam ve dogrulandi.";
                    return;
                }

                bool argosEn = File.Exists(Path.Combine(modelsDir, "en_tr", "model", "model.bin"));
                bool argosTr = File.Exists(Path.Combine(modelsDir, "tr_en", "model", "model.bin"));
                if (argosEn && argosTr)
                {
                    status = 2;
                    metric = "Standart (Argos)";
                    detail = "Eski standart modeller kurulu. Daha net ceviri icin 'Otomatik Onar' ile HD modelleri indirin.";
                    return;
                }

                status = 3;
                metric = "Model Eksik!";
                detail = "Dil modelleri eksik (EN->TR: " + (bigEnOk ? "OK" : "YOK") + ", TR->EN: " + (bigTrOk ? "OK" : "YOK") + "). 'Otomatik Onar' butonuna basin.";
                return;
            }

            if (stepIndex == 4)
            {
                // 5. Engine Process Boot & Handshake
                if (offlineEngine == null)
                {
                    status = 3;
                    metric = "Baslatilamadi";
                    detail = "Motor istemcisi olusturulamadi.";
                    return;
                }
                Stopwatch sw = Stopwatch.StartNew();
                string info;
                bool ok = offlineEngine.VerifyHandshake(out info);
                sw.Stop();
                if (!ok)
                {
                    status = 3;
                    metric = "Hata!";
                    detail = "Motor calismadi: " + (string.IsNullOrEmpty(info) ? "Bilinmeyen hata (Antivirus/Defender engellemis olabilir)." : info);
                    return;
                }
                status = 1;
                metric = (string.IsNullOrEmpty(offlineEngine.ActiveModelMode) ? "Aktif" : offlineEngine.ActiveModelMode) + " · " + sw.ElapsedMilliseconds + " ms";
                detail = info;
                return;
            }

            if (stepIndex == 5)
            {
                // 6. Live Roundtrip Translation Test (EN->TR & TR->EN)
                if (offlineEngine == null || !offlineEngine.IsReady)
                {
                    status = 3;
                    metric = "Atlandi";
                    detail = "Motor hazir olmadigi icin canli ceviri testi yapilamadi (Adim 5'i inceleyin).";
                    return;
                }
                Stopwatch sw = Stopwatch.StartNew();
                string outTr = offlineEngine.Translate("Looking for tank and healer for dungeon", "en", "tr");
                string outEn = offlineEngine.Translate("bir saniye bekle manam bitti", "tr", "en");
                sw.Stop();

                if (string.IsNullOrWhiteSpace(outTr) || string.IsNullOrWhiteSpace(outEn))
                {
                    status = 3;
                    metric = "Ceviri Bos!";
                    detail = "Motor yanit vermedi. Hata: " + (offlineEngine.LastError ?? "Bos cikti");
                    return;
                }
                status = 1;
                metric = " Basarili · " + sw.ElapsedMilliseconds + " ms";
                detail = "EN->TR: \"" + outTr + "\"  |  TR->EN: \"" + outEn + "\"";
                return;
            }

            if (stepIndex == 6)
            {
                // 7. World of Warcraft Process & Addon Installation
                string runDir = TryDetectRunningWowFlavorDir();
                string addonsDir = DetectAddOnsDir();
                if (string.IsNullOrEmpty(addonsDir) || !Directory.Exists(addonsDir))
                {
                    status = 2;
                    metric = "WoW Bulunamadi";
                    detail = "World of Warcraft klasoru algilanamadi. Oyunu acip tekrar kontrol edin.";
                    return;
                }
                string tocPath = Path.Combine(addonsDir, "ForeverTranslateZ", "ForeverTranslateZ.toc");
                if (!File.Exists(tocPath))
                {
                    status = 3;
                    metric = "Addon Eksik!";
                    detail = "ForeverTranslateZ eklentisi kurulu degil (" + addonsDir + "). 'Otomatik Onar' ile kurun.";
                    return;
                }
                string tocVer = "";
                try
                {
                    foreach (string ln in File.ReadAllLines(tocPath, Encoding.UTF8))
                    {
                        Match m = Regex.Match(ln, @"^##\s*Version\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                        if (m.Success) { tocVer = m.Groups[1].Value.Trim(); break; }
                    }
                }
                catch { }

                // Check if disabled in any WTF AddOns.txt
                bool disabledInWtf = false;
                try
                {
                    string flavorDir = Path.GetDirectoryName(Path.GetDirectoryName(addonsDir));
                    string wtfDir = Path.Combine(flavorDir, "WTF", "Account");
                    if (Directory.Exists(wtfDir))
                    {
                        foreach (string af in Directory.GetFiles(wtfDir, "AddOns.txt", SearchOption.AllDirectories))
                        {
                            string txt = File.ReadAllText(af, Encoding.UTF8);
                            if (Regex.IsMatch(txt, @"^ForeverTranslateZ\s*:\s*disabled", RegexOptions.Multiline | RegexOptions.IgnoreCase))
                            {
                                disabledInWtf = true;
                                break;
                            }
                        }
                    }
                }
                catch { }

                if (disabledInWtf)
                {
                    status = 3;
                    metric = "Devre Disi!";
                    detail = "ForeverTranslateZ oyun ici AddOns menusunde KAPALI! Karakter ekraninda AddOns'tan aktif edin.";
                    return;
                }
                if (!string.IsNullOrEmpty(tocVer) && !string.Equals(tocVer, APP_VERSION, StringComparison.OrdinalIgnoreCase))
                {
                    status = 2;
                    metric = "Addon v" + tocVer;
                    detail = "Surum farki: Addon v" + tocVer + " / Uygulama v" + APP_VERSION + ". 'Otomatik Onar' ile esitleyin.";
                    return;
                }
                status = 1;
                metric = "Addon v" + (string.IsNullOrEmpty(tocVer) ? APP_VERSION : tocVer) + (string.IsNullOrEmpty(runDir) ? " (Oyun Kapali)" : " (Oyun Acik)");
                detail = tocPath;
                return;
            }

            if (stepIndex == 7)
            {
                // 8. Live PixelBridge Screen Capture & Global Hotkeys
                string hkInfo = cmbHotkey.Text + ": " + (hkTrToEnOk ? "OK" : "CAKISMA!") + ", Alt+R: " + (hkEnToTrOk ? "OK" : "CAKISMA!");
                if (!hkTrToEnOk || !hkEnToTrOk)
                {
                    status = 2;
                    metric = "Kisayol Cakismasi";
                    detail = "Baska bir program kisayolu kullaniyor (" + hkInfo + "). Ana ekrandan farkli kisayol secin.";
                    return;
                }

                Rectangle rect = PixelBridgeWatcher.ProbeWowClientRect();
                if (rect.IsEmpty)
                {
                    status = 2;
                    metric = "WoW Penceresi Yok";
                    detail = "Kisayollar hazir (" + hkInfo + "). Canli kopru testi icin WoW'u acip ekranda gorunur yapin.";
                    return;
                }

                bool captureOk = false;
                try
                {
                    using (Bitmap bmp = new Bitmap(32, 8, PixelFormat.Format32bppArgb))
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(rect.Left, rect.Top, 0, 0, bmp.Size, CopyPixelOperation.SourceCopy);
                        captureOk = true;
                    }
                }
                catch { captureOk = false; }

                if (!captureOk)
                {
                    status = 3;
                    metric = "Ekran Okunamadi";
                    detail = "WoW penceresinden piksel okunamadi. Oyunu 'Windowed (Fullscreen)' moduna alin.";
                    return;
                }

                if (bridgeConnected)
                {
                    status = 1;
                    metric = "Bagli · " + rect.Width + "x" + rect.Height;
                    detail = "Canli piksel koprusu aktif ve paket aliyor! Kisayollar: " + hkInfo;
                }
                else
                {
                    status = 2;
                    metric = "Paket Bekleniyor";
                    detail = "Ekran yakalama OK (" + rect.Width + "x" + rect.Height + "). Oyunda sohbete /ftr kontrol yazin veya /reload atin.";
                }
                return;
            }
        }

        internal void RunAutoRepairSync(Action<string> onProgress)
        {
            string localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ForeverTranslateZ");
            string modelsDir = Path.Combine(localDir, "models");
            Directory.CreateDirectory(modelsDir);
            string baseUrl = "https://github.com/" + GITHUB_REPO + "/releases/latest/download/";

            bool wasV4Ready = offlineEngine != null
                && offlineEngine.IsReady
                && !string.IsNullOrEmpty(offlineEngine.LastReadyJson)
                && offlineEngine.LastReadyJson.IndexOf("\"engine\": 4", StringComparison.OrdinalIgnoreCase) >= 0;

            if (offlineEngine != null) offlineEngine.StopForRepair();

            // 1. Repair Engine EXE if missing, corrupt, failed to boot, or older than v4
            string enginePath = Path.Combine(localDir, "FTZ_OfflineEngine.exe");
            if (!wasV4Ready || !File.Exists(enginePath) || new FileInfo(enginePath).Length < 15000000)
            {
                if (onProgress != null) onProgress("Offline motor v4 indiriliyor (~44 MB)...");
                string tmpExe = enginePath + ".repair";
                DownloadWithProgress(baseUrl + "FTZ_OfflineEngine.exe", tmpExe, delegate(int pct)
                {
                    if (onProgress != null) onProgress("Offline motor v4 indiriliyor: %" + pct);
                });
                if (File.Exists(enginePath)) File.Delete(enginePath);
                File.Move(tmpExe, enginePath);
            }

            // 2. Repair HD Models if missing
            string[][] bigPairs = new string[][]
            {
                new string[] { "en_tr_big", "FTZ_Models_en_tr_big.zip" },
                new string[] { "tr_en_big", "FTZ_Models_tr_en_big.zip" }
            };
            foreach (string[] pair in bigPairs)
            {
                string pairName = pair[0];
                string zipName = pair[1];
                string targetDir = Path.Combine(modelsDir, pairName);
                string binPath = Path.Combine(targetDir, "model.bin");
                string spmPath = Path.Combine(targetDir, "source.spm");
                if (File.Exists(binPath) && new FileInfo(binPath).Length > 50000000 && File.Exists(spmPath))
                    continue;

                string tmpZip = Path.Combine(modelsDir, pairName + "_repair.zip");
                string tmpExt = Path.Combine(modelsDir, "_repair_" + pairName);
                try
                {
                    if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true);
                    if (onProgress != null) onProgress("HD dil modeli indiriliyor (" + pairName + ")...");
                    DownloadWithProgress(baseUrl + zipName, tmpZip, delegate(int pct)
                    {
                        if (onProgress != null) onProgress("HD dil modeli (" + pairName + "): %" + pct);
                    });
                    if (onProgress != null) onProgress("Model arsivi aciliyor (" + pairName + ")...");
                    ZipFile.ExtractToDirectory(tmpZip, tmpExt);
                    string[] bins = Directory.GetFiles(tmpExt, "model.bin", SearchOption.AllDirectories);
                    if (bins.Length > 0)
                    {
                        string root = Path.GetDirectoryName(bins[0]);
                        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
                        CopyDirRecursive(root, targetDir);
                    }
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    try { if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true); } catch { }
                }
            }

            // 3. Repair/Install WoW Addon + re-enable in AddOns.txt if disabled
            string addonsDir = DetectAddOnsDir();
            if (!string.IsNullOrEmpty(addonsDir))
            {
                string tmpDir = Path.Combine(Path.GetTempPath(), "FTZ_RepairAddon_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(tmpDir);
                try
                {
                    if (onProgress != null) onProgress("WoW eklentisi guncelleniyor...");
                    string zipFile = Path.Combine(tmpDir, "addon.zip");
                    string extDir = Path.Combine(tmpDir, "ext");
                    DownloadWithProgress(baseUrl + "ForeverTranslateZ-v" + APP_VERSION + ".zip", zipFile, null);
                    ZipFile.ExtractToDirectory(zipFile, extDir);
                    string[] tocs = Directory.GetFiles(extDir, "ForeverTranslateZ.toc", SearchOption.AllDirectories);
                    if (tocs.Length > 0)
                    {
                        string srcAddon = Path.GetDirectoryName(tocs[0]);
                        string dstAddon = Path.Combine(addonsDir, "ForeverTranslateZ");
                        if (Directory.Exists(dstAddon)) Directory.Delete(dstAddon, true);
                        CopyDirRecursive(srcAddon, dstAddon);
                    }
                }
                catch
                {
                    try
                    {
                        string zipFile = Path.Combine(tmpDir, "main.zip");
                        string extDir = Path.Combine(tmpDir, "ext2");
                        DownloadWithProgress("https://github.com/" + GITHUB_REPO + "/archive/refs/heads/main.zip", zipFile, null);
                        ZipFile.ExtractToDirectory(zipFile, extDir);
                        string[] tocs = Directory.GetFiles(extDir, "ForeverTranslateZ.toc", SearchOption.AllDirectories);
                        if (tocs.Length > 0)
                        {
                            string srcAddon = Path.GetDirectoryName(tocs[0]);
                            string dstAddon = Path.Combine(addonsDir, "ForeverTranslateZ");
                            if (Directory.Exists(dstAddon)) Directory.Delete(dstAddon, true);
                            CopyDirRecursive(srcAddon, dstAddon);
                        }
                    }
                    catch { }
                }
                finally { try { Directory.Delete(tmpDir, true); } catch { } }

                // Re-enable in WTF AddOns.txt if marked disabled
                try
                {
                    string flavorDir = Path.GetDirectoryName(Path.GetDirectoryName(addonsDir));
                    string wtfDir = Path.Combine(flavorDir, "WTF", "Account");
                    if (Directory.Exists(wtfDir))
                    {
                        foreach (string af in Directory.GetFiles(wtfDir, "AddOns.txt", SearchOption.AllDirectories))
                        {
                            string txt = File.ReadAllText(af, Encoding.UTF8);
                            string fixedTxt = Regex.Replace(txt, @"^ForeverTranslateZ\s*:\s*disabled", "ForeverTranslateZ: enabled", RegexOptions.Multiline | RegexOptions.IgnoreCase);
                            if (fixedTxt != txt) File.WriteAllText(af, fixedTxt, Encoding.UTF8);
                        }
                    }
                }
                catch { }
            }

            if (onProgress != null) onProgress("Offline motor yeniden baslatiliyor...");
            string hsInfo;
            if (offlineEngine != null) offlineEngine.VerifyHandshake(out hsInfo);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_TR_TO_EN && chkEnabled.Checked && !isTranslating) TriggerLiveTranslate(false);
                else if (id == HOTKEY_EN_TO_TR && chkEnabled.Checked && !isTranslating) TriggerLiveTranslate(true);
                else if (id == HOTKEY_TOGGLE_LOCK) ToggleOverlayLock();
                else if (id == HOTKEY_REFRESH) ForceRefreshChatLog();
            }
            base.WndProc(ref m);
        }

        private void PressKey(byte vk, bool keyUp)
        {
            byte scan = (byte)MapVirtualKey(vk, 0);
            keybd_event(vk, scan, keyUp ? KEYEVENTF_KEYUP : 0, UIntPtr.Zero);
        }

        private void WaitForModifiersReleased()
        {
            for (int i = 0; i < 30; i++)
            {
                bool altDown = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
                bool ctrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                bool shiftDown = (GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0;
                if (!altDown && !ctrlDown && !shiftDown) break;
                Thread.Sleep(25);
            }
            PressKey(VK_MENU, true);
            PressKey(VK_SHIFT, true);
            PressKey(VK_CONTROL, true);
            Thread.Sleep(40);
        }

        private void SendCtrlKey(byte vk)
        {
            PressKey(VK_CONTROL, false);
            Thread.Sleep(35);
            PressKey(vk, false);
            Thread.Sleep(45);
            PressKey(vk, true);
            Thread.Sleep(35);
            PressKey(VK_CONTROL, true);
            Thread.Sleep(30);
        }

        private void SendEnterKey()
        {
            PressKey(VK_RETURN, false);
            Thread.Sleep(35);
            PressKey(VK_RETURN, true);
        }

        private string GetClipboardTextSafe()
        {
            string res = null;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                bool ok = false;
                this.Invoke((MethodInvoker)delegate
                {
                    try { if (Clipboard.ContainsText()) res = Clipboard.GetText(); ok = true; }
                    catch { }
                });
                if (ok) return res;
                Thread.Sleep(30);
            }
            return res;
        }

        private bool SetClipboardTextSafe(string text)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                bool ok = false;
                this.Invoke((MethodInvoker)delegate
                {
                    try
                    {
                        if (text == null) Clipboard.Clear();
                        else Clipboard.SetText(text, TextDataFormat.UnicodeText);
                        ok = true;
                    }
                    catch { }
                });
                if (ok) return true;
                Thread.Sleep(35);
            }
            return false;
        }

        private void TriggerLiveTranslate(bool toTurkish)
        {
            isTranslating = true;
            bool autoEnter = (!toTurkish) && chkAutoEnter.Checked;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    WaitForModifiersReleased();
                    string marker = "__FTR_EMPTY_" + Guid.NewGuid().ToString("N") + "__";
                    SetClipboardTextSafe(marker);
                    Thread.Sleep(40);

                    SendCtrlKey(VK_A);
                    Thread.Sleep(60);
                    SendCtrlKey(VK_C);

                    string copied = null;
                    for (int w = 0; w < 25; w++)
                    {
                        Thread.Sleep(20);
                        string cur = GetClipboardTextSafe();
                        if (!string.IsNullOrEmpty(cur) && cur != marker) { copied = cur; break; }
                    }

                    if (string.IsNullOrWhiteSpace(copied)) return;
                    if (!toTurkish && copied.TrimStart().StartsWith("/")) return;

                    string lang;
                    string translated = toTurkish
                        ? TranslateText(copied, "auto", "tr", out lang)
                        : TranslateText(copied, "tr", "en", out lang);
                    if (string.IsNullOrWhiteSpace(translated)) return;

                    if (!SetClipboardTextSafe(translated)) return;
                    Thread.Sleep(60);
                    SendCtrlKey(VK_A);
                    Thread.Sleep(50);
                    SendCtrlKey(VK_V);

                    if (autoEnter)
                    {
                        Thread.Sleep(80);
                        SendEnterKey();
                    }
                    SafeLog((toTurkish ? "EN->TR: " : "TR->EN: ") + translated, toTurkish ? Color.FromArgb(120, 210, 255) : colGreen);
                }
                catch (Exception ex) { SafeLog("Hata: " + ex.Message, colRed); }
                finally { isTranslating = false; }
            });
        }

        private void RunManualTest()
        {
            string src = txtTestInput.Text.Trim();
            if (string.IsNullOrEmpty(src)) return;
            txtTestOutput.Text = "Ceviriliyor...";
            ThreadPool.QueueUserWorkItem(delegate
            {
                string lang;
                string en = TranslateText(src, "tr", "en", out lang);
                this.BeginInvoke((MethodInvoker)delegate
                {
                    txtTestOutput.Text = string.IsNullOrEmpty(en) ? "Hata: Ceviri alinamadi." : en;
                });
            });
        }

        private static string PreprocessJargon(string text, string sl, string tl)
        {
            if (sl == "tr" && tl == "en")
            {
                text = Regex.Replace(text, @"\bmanam\s+bitti\b", "out of mana", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bmana\s+bitti\b", "out of mana", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(şifacı|sifaci)\b", "healer", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(hasarcı|hasarci)\b", "DPS", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\blonca\b", "guild", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bzindan\b", "dungeon", RegexOptions.IgnoreCase);
            }
            else if (tl == "tr")
            {
                text = Regex.Replace(text, @"\boom\b", "out of mana", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\blfg\b", "looking for group", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\blfm\b", "looking for more", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\blfw\b", "looking for work", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\blf\b", "looking for", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bbrb\b", "be right back", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bomw\b", "on my way", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bwts\b", "want to sell", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bwtb\b", "want to buy", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\btyvm\b", "thank you very much", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(ty|thx|tysm)\b", "thank you", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bnp\b", "no problem", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bnvm\b", "never mind", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(sry|srry|sri)\b", "sorry", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(gtg|g2g)\b", "got to go", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(pls|plz)\b", "please", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\binv\b", "invite", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\brdy\b", "ready", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bofc\b", "of course", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bidk\b", "I do not know", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bmb\b", "my bad", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\batm\b", "at the moment", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\brn\b", "right now", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bsec\b", "second", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bgrp\b", "group", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\b(rez|res)\b", "resurrect", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bu\b", "you", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\br\b", "are", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bı\s+m\b", "I am", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"\bim\b", "I am", RegexOptions.IgnoreCase);
            }
            return text;
        }

        private string TranslateText(string text, string sl, string tl, out string detectedLang)
        {
            detectedLang = "";
            string key = sl + "|" + tl + "|" + text;
            lock (cacheLock)
            {
                string cached;
                if (trCache.TryGetValue(key, out cached)) return cached;
            }

            // Skip translating already-Turkish text when translating EN -> TR
            if (tl == "tr" && Regex.IsMatch(text, @"[çğıİöşüÇĞÖŞÜ]"))
            {
                detectedLang = "tr";
                return text;
            }

            string query = PreprocessJargon(text, sl, tl);
            string result = null;

            // 100% Offline, Quota-Free Local Neural Engine (FTZ_OfflineEngine.exe)
            if (offlineEngine != null)
            {
                string src = (sl == "auto") ? (tl == "tr" ? "en" : "tr") : sl;
                result = offlineEngine.Translate(query, src, tl);
            }

            if (!string.IsNullOrWhiteSpace(result))
            {
                lock (cacheLock)
                {
                    if (trCache.Count > 500) trCache.Clear();
                    trCache[key] = result;
                }
            }
            return result;
        }

        private string ParseGoogleTranslateJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int i = 0, n = json.Length;
            while (i < n && json[i] != '[') i++;
            if (i >= n) return null;
            i++;
            while (i < n && char.IsWhiteSpace(json[i])) i++;
            if (i >= n || json[i] != '[') return null;
            i++;

            StringBuilder sb = new StringBuilder();
            while (i < n)
            {
                while (i < n && (char.IsWhiteSpace(json[i]) || json[i] == ',')) i++;
                if (i >= n || json[i] == ']') break;
                if (json[i] == '[')
                {
                    i++;
                    while (i < n && char.IsWhiteSpace(json[i])) i++;
                    if (i < n && json[i] == '"')
                    {
                        i++;
                        string part = ReadJsonString(json, ref i);
                        if (part != null) sb.Append(part);
                    }
                    int depth = 1;
                    bool inStr = false;
                    while (i < n && depth > 0)
                    {
                        char c = json[i++];
                        if (inStr)
                        {
                            if (c == '\\' && i < n) i++;
                            else if (c == '"') inStr = false;
                        }
                        else
                        {
                            if (c == '"') inStr = true;
                            else if (c == '[') depth++;
                            else if (c == ']') depth--;
                        }
                    }
                }
                else break;
            }
            return sb.ToString().Trim();
        }

        private string ReadJsonString(string s, ref int i)
        {
            StringBuilder sb = new StringBuilder();
            int n = s.Length;
            while (i < n)
            {
                char c = s[i++];
                if (c == '"') return sb.ToString();
                if (c == '\\' && i < n)
                {
                    char esc = s[i++];
                    if (esc == '"') sb.Append('"');
                    else if (esc == '\\') sb.Append('\\');
                    else if (esc == '/') sb.Append('/');
                    else if (esc == 'n' || esc == 't') sb.Append(' ');
                    else if (esc == 'u' && i + 4 <= n)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                            sb.Append((char)code);
                        i += 4;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private void SafeLog(string msg, Color color)
        {
            if (this.IsHandleCreated)
                this.BeginInvoke((MethodInvoker)delegate { Log(msg, color); });
        }

        private void Log(string msg, Color color)
        {
            rtbLog.SelectionStart = rtbLog.TextLength;
            rtbLog.SelectionColor = colMuted;
            rtbLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] ");
            rtbLog.SelectionColor = color;
            rtbLog.AppendText(msg + Environment.NewLine);
            rtbLog.ScrollToCaret();
        }
    }

    // =====================================================================
    // GERCEK ZAMANLI PIKSEL KOPRU OKUYUCU (Protokol v2 — <100ms gecikme)
    // =====================================================================
    public class PixelBridgeWatcher
    {
        private const int COLS = 64;
        private const int ROWS = 8;
        private const int CELL_PX = 3;
        private const int WIDTH = COLS * CELL_PX;
        private const int HEIGHT = ROWS * CELL_PX;
        private const int HEADER_SIZE = 11;
        private const int MAX_PAYLOAD = (COLS * ROWS) / 2 - HEADER_SIZE;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);

        private readonly Action<byte, string> onMessage;
        private volatile bool running;
        private Thread worker;
        private int lastSeq = -1;
        private readonly Dictionary<int, PendingMsg> pending = new Dictionary<int, PendingMsg>();

        private class PendingMsg
        {
            public int Total;
            public byte[][] Parts;
            public int Received;
            public DateTime CreatedUtc;
        }

        public PixelBridgeWatcher(Action<byte, string> onMessage) { this.onMessage = onMessage; }

        public void Start()
        {
            if (running) return;
            running = true;
            worker = new Thread(Loop) { IsBackground = true, Name = "PixelBridgeWatcher" };
            worker.Start();
        }

        public void Stop() { running = false; }

        public static Rectangle ProbeWowClientRect()
        {
            return FindWowClientRect();
        }

        private static Rectangle FindWowClientRect()
        {
            string[] names = { "Wow", "WowClassic", "WowB", "WowT" };
            foreach (string n in names)
            {
                Process[] procs;
                try { procs = Process.GetProcessesByName(n); } catch { continue; }
                foreach (Process p in procs)
                {
                    try
                    {
                        IntPtr h = p.MainWindowHandle;
                        if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h)) continue;
                        RECT r;
                        if (!GetClientRect(h, out r)) continue;
                        int w = r.Right - r.Left, ht = r.Bottom - r.Top;
                        if (w < WIDTH || ht < HEIGHT) continue;
                        POINT pt = new POINT { X = 0, Y = 0 };
                        if (!ClientToScreen(h, ref pt)) continue;
                        return new Rectangle(pt.X, pt.Y, w, ht);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            return Rectangle.Empty;
        }

        private void Loop()
        {
            using (Bitmap bmp = new Bitmap(WIDTH, HEIGHT, PixelFormat.Format32bppArgb))
            using (Graphics gfx = Graphics.FromImage(bmp))
            {
                Rectangle bounds = Rectangle.Empty;
                DateTime lastLookup = DateTime.MinValue;

                while (running)
                {
                    try
                    {
                        DateTime now = DateTime.UtcNow;
                        if (bounds.IsEmpty || (now - lastLookup).TotalMilliseconds >= 1000)
                        {
                            bounds = FindWowClientRect();
                            lastLookup = now;
                        }
                        if (!bounds.IsEmpty)
                        {
                            gfx.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bmp.Size, CopyPixelOperation.SourceCopy);
                            DecodeBitmap(bmp);
                            Thread.Sleep(35);
                        }
                        else
                        {
                            Thread.Sleep(400);
                        }
                    }
                    catch { Thread.Sleep(250); }
                }
            }
        }

        private static byte Quantize(byte v)
        {
            int lvl = (v + 42) / 85;
            if (lvl < 0) return 0;
            if (lvl > 3) return 3;
            return (byte)lvl;
        }

        private unsafe void DecodeBitmap(Bitmap bmp)
        {
            BitmapData data = bmp.LockBits(new Rectangle(0, 0, WIDTH, HEIGHT), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte* scan0 = (byte*)data.Scan0;
                int stride = data.Stride;

                Func<int, int> readByte = delegate(int byteIdx)
                {
                    int c0 = byteIdx * 2;
                    int r0 = c0 / COLS, col0 = c0 % COLS;
                    byte* p0 = scan0 + ((r0 * CELL_PX + 1) * stride) + ((col0 * CELL_PX + 1) * 4);
                    if (p0[0] < 128) return -1; // even cell expects high Blue
                    int hi = (Quantize(p0[2]) << 2) | Quantize(p0[1]);

                    int c1 = c0 + 1;
                    int r1 = c1 / COLS, col1 = c1 % COLS;
                    byte* p1 = scan0 + ((r1 * CELL_PX + 1) * stride) + ((col1 * CELL_PX + 1) * 4);
                    if (p1[0] >= 128) return -1; // odd cell expects low Blue
                    int lo = (Quantize(p1[2]) << 2) | Quantize(p1[1]);

                    return (hi << 4) | lo;
                };

                if (readByte(0) != 0xA5 || readByte(1) != 0x5A) return;
                byte[] hdr = new byte[HEADER_SIZE];
                hdr[0] = 0xA5; hdr[1] = 0x5A;
                for (int i = 2; i < HEADER_SIZE; i++)
                {
                    int b = readByte(i);
                    if (b < 0) return;
                    hdr[i] = (byte)b;
                }

                if (hdr[2] != 2) return;
                byte seq = hdr[3], pktType = hdr[4], msgId = hdr[5], part = hdr[6], total = hdr[7], len = hdr[8];
                if (seq == lastSeq || total == 0 || part >= total || len > MAX_PAYLOAD) return;

                byte[] payload = new byte[len];
                for (int i = 0; i < len; i++)
                {
                    int b = readByte(HEADER_SIZE + i);
                    if (b < 0) return;
                    payload[i] = (byte)b;
                }

                int sum1 = 0, sum2 = 0;
                for (int i = 2; i <= 8; i++) { sum1 = (sum1 + hdr[i]) % 255; sum2 = (sum2 + sum1) % 255; }
                for (int i = 0; i < len; i++) { sum1 = (sum1 + payload[i]) % 255; sum2 = (sum2 + sum1) % 255; }
                if (sum1 != hdr[9] || sum2 != hdr[10]) return;

                lastSeq = seq;
                FeedPacket(pktType, msgId, part, total, payload);
            }
            finally
            {
                bmp.UnlockBits(data);
            }
        }

        private void FeedPacket(byte pktType, byte msgId, byte part, byte total, byte[] payload)
        {
            if (total == 1)
            {
                string txt = Encoding.UTF8.GetString(payload);
                if (onMessage != null) onMessage(pktType, txt);
                return;
            }
            int key = (pktType << 8) | msgId;
            PendingMsg pm;
            if (!pending.TryGetValue(key, out pm) || pm.Total != total || (DateTime.UtcNow - pm.CreatedUtc).TotalSeconds > 6)
            {
                pm = new PendingMsg { Total = total, Parts = new byte[total][], Received = 0, CreatedUtc = DateTime.UtcNow };
                pending[key] = pm;
            }
            if (pm.Parts[part] == null)
            {
                pm.Parts[part] = payload;
                pm.Received++;
            }
            if (pm.Received < pm.Total) return;
            pending.Remove(key);
            using (MemoryStream ms = new MemoryStream())
            {
                for (int i = 0; i < pm.Total; i++)
                    if (pm.Parts[i] != null) ms.Write(pm.Parts[i], 0, pm.Parts[i].Length);
                string txt = Encoding.UTF8.GetString(ms.ToArray());
                if (onMessage != null) onMessage(pktType, txt);
            }
        }
    }

    // =====================================================================
    // PROFESYONEL 8 ADIMLI SISTEM TANILAMA & SAGLIK KONTROLU MODALI
    // =====================================================================
    public class DiagnosticModalForm : Form
    {
        private readonly TranslatorForm ownerForm;
        private readonly Label lblOverallBadge;
        private readonly Label lblSummary;
        private readonly Button btnRecheck;
        private readonly Button btnRepair;
        private readonly Button btnCopy;
        private readonly Button btnClose;

        private class StepRow
        {
            public Panel Card;
            public Label IconLbl;
            public Label TitleLbl;
            public Label MetricLbl;
            public Label DetailLbl;
            public int Status; // 0=pending, 1=ok, 2=warn, 3=fail
            public string StepName;
            public string MetricText;
            public string DetailText;
        }

        private readonly List<StepRow> rows = new List<StepRow>();
        private volatile bool busy = false;

        private static readonly string[] STEP_TITLES = new string[]
        {
            "1. Sistem, Mimari & Kullanici Yolu",
            "2. GitHub Guncelleme Sunucusu",
            "3. Offline Ceviri Motoru (FTZ_OfflineEngine.exe)",
            "4. Yapay Zeka Dil Modelleri (EN <-> TR)",
            "5. Motor Baslatma & El Sikisma (Process/DLL)",
            "6. Canli Ceviri Dogrulama Testi (EN->TR & TR->EN)",
            "7. World of Warcraft & Eklenti Kurulumu",
            "8. Canli Piksel Koprusu & Kisayollar"
        };

        public DiagnosticModalForm(TranslatorForm owner)
        {
            this.ownerForm = owner;
            this.Text = "ForeverTranslateZ — Sistem Tanilama & Kontrol";
            this.Size = new Size(640, 650);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.BackColor = Color.FromArgb(14, 17, 25);
            this.ForeColor = Color.FromArgb(232, 236, 244);
            this.Font = new Font("Segoe UI", 9F);

            Label lblTitle = new Label
            {
                Text = "Sistem Tanilama & Saglik Kontrolu",
                Font = new Font("Segoe UI", 13F, FontStyle.Bold),
                ForeColor = Color.FromArgb(0, 212, 255),
                Location = new Point(18, 14),
                AutoSize = true
            };
            this.Controls.Add(lblTitle);

            Label lblSub = new Label
            {
                Text = "Ceviri motoru, dil modelleri, WoW eklentisi ve canli kopru adim adim test edilir.",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = Color.FromArgb(145, 156, 180),
                Location = new Point(19, 39),
                AutoSize = true
            };
            this.Controls.Add(lblSub);

            lblOverallBadge = new Label
            {
                Text = "Kontrol Ediliyor...",
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(240, 180, 41),
                BackColor = Color.FromArgb(44, 36, 16),
                Padding = new Padding(10, 5, 10, 5),
                AutoSize = true,
                Location = new Point(470, 16)
            };
            this.Controls.Add(lblOverallBadge);

            Panel listPanel = new Panel
            {
                Location = new Point(18, 66),
                Size = new Size(588, 468),
                BackColor = Color.FromArgb(14, 17, 25),
                AutoScroll = true
            };
            this.Controls.Add(listPanel);

            for (int i = 0; i < STEP_TITLES.Length; i++)
            {
                Panel card = new Panel
                {
                    Location = new Point(0, i * 57),
                    Size = new Size(586, 52),
                    BackColor = Color.FromArgb(22, 27, 40)
                };

                Label ico = new Label
                {
                    Text = "…",
                    Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(140, 150, 175),
                    BackColor = Color.FromArgb(30, 36, 52),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Size = new Size(28, 28),
                    Location = new Point(10, 12)
                };
                card.Controls.Add(ico);

                Label title = new Label
                {
                    Text = STEP_TITLES[i],
                    Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(234, 238, 246),
                    Location = new Point(46, 7),
                    Size = new Size(370, 18),
                    AutoEllipsis = true
                };
                card.Controls.Add(title);

                Label metric = new Label
                {
                    Text = "Bekliyor",
                    Font = new Font("Consolas", 8.2F, FontStyle.Bold),
                    ForeColor = Color.FromArgb(140, 150, 175),
                    TextAlign = ContentAlignment.MiddleRight,
                    Location = new Point(418, 7),
                    Size = new Size(158, 18),
                    AutoEllipsis = true
                };
                card.Controls.Add(metric);

                Label detail = new Label
                {
                    Text = "Kontrol sirasi bekleniyor...",
                    Font = new Font("Segoe UI", 8F),
                    ForeColor = Color.FromArgb(150, 162, 186),
                    Location = new Point(46, 27),
                    Size = new Size(530, 19),
                    AutoEllipsis = true
                };
                card.Controls.Add(detail);

                listPanel.Controls.Add(card);
                rows.Add(new StepRow
                {
                    Card = card,
                    IconLbl = ico,
                    TitleLbl = title,
                    MetricLbl = metric,
                    DetailLbl = detail,
                    StepName = STEP_TITLES[i],
                    MetricText = "Bekliyor",
                    DetailText = ""
                });
            }

            lblSummary = new Label
            {
                Text = "Adimlar sirayla kontrol ediliyor...",
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                ForeColor = Color.FromArgb(200, 210, 230),
                Location = new Point(18, 542),
                Size = new Size(588, 20),
                AutoEllipsis = true
            };
            this.Controls.Add(lblSummary);

            btnRecheck = MakeBtn("Yeniden Kontrol Et", new Point(18, 570), new Size(146, 32), Color.FromArgb(34, 52, 82), Color.White);
            btnRecheck.Click += delegate { StartChecksAsync(); };
            this.Controls.Add(btnRecheck);

            btnRepair = MakeBtn("Otomatik Onar", new Point(172, 570), new Size(138, 32), Color.FromArgb(240, 180, 41), Color.FromArgb(15, 18, 26));
            btnRepair.Enabled = false;
            btnRepair.Click += delegate { StartRepairAsync(); };
            this.Controls.Add(btnRepair);

            btnCopy = MakeBtn("Raporu Kopyala", new Point(318, 570), new Size(138, 32), Color.FromArgb(38, 46, 66), Color.FromArgb(225, 232, 245));
            btnCopy.Click += delegate { CopyReportToClipboard(); };
            this.Controls.Add(btnCopy);

            btnClose = MakeBtn("Kapat", new Point(506, 570), new Size(100, 32), Color.FromArgb(38, 46, 66), Color.FromArgb(225, 232, 245));
            btnClose.Click += delegate { this.Close(); };
            this.Controls.Add(btnClose);

            this.Shown += delegate { StartChecksAsync(); };
        }

        private static Button MakeBtn(string text, Point loc, Size sz, Color bg, Color fg)
        {
            Button b = new Button
            {
                Text = text,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                Location = loc,
                Size = sz,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void SetRowChecking(int idx)
        {
            StepRow r = rows[idx];
            r.Status = 0;
            r.IconLbl.Text = "↻";
            r.IconLbl.ForeColor = Color.FromArgb(240, 180, 41);
            r.IconLbl.BackColor = Color.FromArgb(46, 38, 18);
            r.MetricLbl.Text = "Kontrol ediliyor...";
            r.MetricLbl.ForeColor = Color.FromArgb(240, 180, 41);
            r.DetailLbl.Text = "Lutfen bekleyin...";
            r.DetailLbl.ForeColor = Color.FromArgb(190, 198, 215);
            r.Card.BackColor = Color.FromArgb(28, 34, 52);
        }

        private void SetRowResult(int idx, int status, string metric, string detail)
        {
            StepRow r = rows[idx];
            r.Status = status;
            r.MetricText = metric ?? "";
            r.DetailText = detail ?? "";

            if (status == 1)
            {
                r.IconLbl.Text = "✔";
                r.IconLbl.ForeColor = Color.FromArgb(34, 197, 94);
                r.IconLbl.BackColor = Color.FromArgb(18, 44, 30);
                r.MetricLbl.ForeColor = Color.FromArgb(74, 222, 128);
                r.DetailLbl.ForeColor = Color.FromArgb(165, 178, 200);
                r.Card.BackColor = Color.FromArgb(20, 27, 38);
            }
            else if (status == 2)
            {
                r.IconLbl.Text = "!";
                r.IconLbl.ForeColor = Color.FromArgb(250, 204, 21);
                r.IconLbl.BackColor = Color.FromArgb(48, 38, 14);
                r.MetricLbl.ForeColor = Color.FromArgb(250, 204, 21);
                r.DetailLbl.ForeColor = Color.FromArgb(245, 215, 130);
                r.Card.BackColor = Color.FromArgb(32, 29, 20);
            }
            else
            {
                r.IconLbl.Text = "✖";
                r.IconLbl.ForeColor = Color.FromArgb(248, 113, 113);
                r.IconLbl.BackColor = Color.FromArgb(55, 20, 24);
                r.MetricLbl.ForeColor = Color.FromArgb(248, 113, 113);
                r.DetailLbl.ForeColor = Color.FromArgb(252, 165, 165);
                r.Card.BackColor = Color.FromArgb(38, 20, 26);
            }
            r.MetricLbl.Text = r.MetricText;
            r.DetailLbl.Text = r.DetailText;
        }

        private void SafeModalUI(Action act)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (!this.IsDisposed) { try { act(); } catch { } }
                });
            }
            catch { }
        }

        private void StartChecksAsync()
        {
            if (busy) return;
            busy = true;
            btnRecheck.Enabled = false;
            btnRepair.Enabled = false;
            lblOverallBadge.Text = "Kontrol Ediliyor...";
            lblOverallBadge.ForeColor = Color.FromArgb(240, 180, 41);
            lblOverallBadge.BackColor = Color.FromArgb(44, 36, 16);
            lblOverallBadge.Location = new Point(this.ClientSize.Width - lblOverallBadge.Width - 18, 16);
            lblSummary.Text = "Sistem bilesenleri adim adim dogrulaniyor...";
            lblSummary.ForeColor = Color.FromArgb(200, 210, 230);

            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].Status = 0;
                rows[i].IconLbl.Text = "…";
                rows[i].IconLbl.ForeColor = Color.FromArgb(140, 150, 175);
                rows[i].IconLbl.BackColor = Color.FromArgb(30, 36, 52);
                rows[i].MetricLbl.Text = "Bekliyor";
                rows[i].MetricLbl.ForeColor = Color.FromArgb(140, 150, 175);
                rows[i].DetailLbl.Text = "Sirasi bekleniyor...";
                rows[i].DetailLbl.ForeColor = Color.FromArgb(140, 150, 175);
                rows[i].Card.BackColor = Color.FromArgb(22, 27, 40);
            }

            ThreadPool.QueueUserWorkItem(delegate
            {
                int okCount = 0, warnCount = 0, failCount = 0;
                int firstProblemStep = -1;

                for (int i = 0; i < rows.Count; i++)
                {
                    if (this.IsDisposed) return;
                    int idx = i;
                    SafeModalUI(delegate { SetRowChecking(idx); });
                    Thread.Sleep(110);

                    int st;
                    string met, det;
                    try
                    {
                        ownerForm.RunSingleDiagnosticStep(idx, out st, out met, out det);
                    }
                    catch (Exception ex)
                    {
                        st = 3;
                        met = "Hata";
                        det = ex.Message;
                    }

                    if (st == 1) okCount++;
                    else if (st == 2) { warnCount++; if (firstProblemStep < 0) firstProblemStep = idx + 1; }
                    else { failCount++; if (firstProblemStep < 0) firstProblemStep = idx + 1; }

                    int capSt = st; string capMet = met, capDet = det;
                    SafeModalUI(delegate { SetRowResult(idx, capSt, capMet, capDet); });
                }

                SafeModalUI(delegate
                {
                    busy = false;
                    btnRecheck.Enabled = true;
                    btnRepair.Enabled = (failCount > 0 || warnCount > 0);

                    if (failCount == 0 && warnCount == 0)
                    {
                        lblOverallBadge.Text = "✔ " + okCount + "/" + rows.Count + " Sorunsuz";
                        lblOverallBadge.ForeColor = Color.FromArgb(34, 197, 94);
                        lblOverallBadge.BackColor = Color.FromArgb(18, 44, 30);
                        lblSummary.Text = "Tum kontroller basarili! Ceviri motoru ve WoW baglantisi tam kapasite calisiyor.";
                        lblSummary.ForeColor = Color.FromArgb(74, 222, 128);
                    }
                    else if (failCount > 0)
                    {
                        lblOverallBadge.Text = "✖ " + failCount + " Hata Bulundu";
                        lblOverallBadge.ForeColor = Color.FromArgb(248, 113, 113);
                        lblOverallBadge.BackColor = Color.FromArgb(55, 20, 24);
                        lblSummary.Text = "Adim " + firstProblemStep + " uzerinde hata tespit edildi. 'Otomatik Onar' veya 'Raporu Kopyala' kullanabilirsiniz.";
                        lblSummary.ForeColor = Color.FromArgb(252, 165, 165);
                    }
                    else
                    {
                        lblOverallBadge.Text = "! " + warnCount + " Uyari (" + okCount + " OK)";
                        lblOverallBadge.ForeColor = Color.FromArgb(250, 204, 21);
                        lblOverallBadge.BackColor = Color.FromArgb(48, 38, 14);
                        lblSummary.Text = "Temel ceviri hazir; Adim " + firstProblemStep + " uyarisini inceleyin.";
                        lblSummary.ForeColor = Color.FromArgb(250, 204, 21);
                    }
                    lblOverallBadge.Location = new Point(this.ClientSize.Width - lblOverallBadge.Width - 18, 16);
                });
            });
        }

        private void StartRepairAsync()
        {
            if (busy) return;
            busy = true;
            btnRecheck.Enabled = false;
            btnRepair.Enabled = false;
            lblOverallBadge.Text = "Onariliyor...";
            lblOverallBadge.ForeColor = Color.FromArgb(240, 180, 41);
            lblOverallBadge.BackColor = Color.FromArgb(44, 36, 16);
            lblOverallBadge.Location = new Point(this.ClientSize.Width - lblOverallBadge.Width - 18, 16);

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    ownerForm.RunAutoRepairSync(delegate(string msg)
                    {
                        SafeModalUI(delegate
                        {
                            lblSummary.Text = "Onarim: " + msg;
                            lblSummary.ForeColor = Color.FromArgb(240, 180, 41);
                        });
                    });
                }
                catch (Exception ex)
                {
                    string err = ex.Message;
                    SafeModalUI(delegate
                    {
                        lblSummary.Text = "Onarim hatasi: " + err;
                        lblSummary.ForeColor = Color.FromArgb(248, 113, 113);
                    });
                }
                finally
                {
                    SafeModalUI(delegate
                    {
                        busy = false;
                        StartChecksAsync();
                    });
                }
            });
        }

        private void CopyReportToClipboard()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== ForeverTranslateZ Sistem Tanilama Raporu ===");
            sb.AppendLine("Zaman: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("OS: " + Environment.OSVersion + " (64-bit: " + Environment.Is64BitOperatingSystem + ", CPU Cekirdek: " + Environment.ProcessorCount + ")");
            sb.AppendLine("------------------------------------------------");
            for (int i = 0; i < rows.Count; i++)
            {
                StepRow r = rows[i];
                string tag = r.Status == 1 ? "[OK]" : (r.Status == 2 ? "[UYARI]" : (r.Status == 3 ? "[HATA]" : "[...]"));
                sb.AppendLine(tag + " " + r.StepName + " -> " + r.MetricText);
                if (!string.IsNullOrEmpty(r.DetailText))
                    sb.AppendLine("    Detay: " + r.DetailText);
            }
            try
            {
                Clipboard.SetText(sb.ToString(), TextDataFormat.UnicodeText);
                lblSummary.Text = "Tanilama raporu panoya kopyalandi! (Discord/WhatsApp'a Ctrl+V ile yapistirabilirsiniz)";
                lblSummary.ForeColor = Color.FromArgb(74, 222, 128);
            }
            catch { }
        }
    }

    // =====================================================================
    // %100 OFFLINE, KOTASIZ YEREL CEVIRI MOTORU ISTEMCISI (FTZ_OfflineEngine.exe)
    // =====================================================================
    public class OfflineEngineClient : IDisposable
    {
        private readonly object ioLock = new object();
        private readonly object errLock = new object();
        private readonly List<string> stderrLines = new List<string>();
        private readonly Action<string> logFn;
        private Process proc;
        private StreamWriter stdin;
        private StreamReader stdout;
        private bool ready;
        private int reqId;

        public string LastError { get; private set; }
        public string LastReadyJson { get; private set; }
        public string ActiveModelMode { get; private set; }
        public bool IsReady { get { return proc != null && !proc.HasExited && ready; } }
        public string ResolvedExePath { get { return FindEngineExe(); } }

        public OfflineEngineClient(Action<string> logFn) { this.logFn = logFn; }

        public void PrewarmAsync()
        {
            ThreadPool.QueueUserWorkItem(delegate
            {
                lock (ioLock) { EnsureStarted(); }
            });
        }

        public void StopForRepair()
        {
            lock (ioLock) { StopInternal(); }
        }

        public bool VerifyHandshake(out string detail)
        {
            lock (ioLock)
            {
                if (!EnsureStarted())
                {
                    detail = LastError ?? "Motor baslatilamadi.";
                    return false;
                }
                try
                {
                    reqId++;
                    stdin.WriteLine("{\"id\":" + reqId + ",\"ping\":true}");
                    string resp = ReadLineWithTimeout(stdout, 8000);
                    if (!string.IsNullOrEmpty(resp) && resp.IndexOf("\"pong\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        detail = "Motor v4 aktif (" + (ActiveModelMode ?? "Hazir") + ").";
                        return true;
                    }
                    // Fallback for older v3 engine that doesn't have ping: do a tiny 1-word translate
                    if (!string.IsNullOrEmpty(resp))
                    {
                        detail = "Motor aktif (" + (ActiveModelMode ?? "Hazir") + ").";
                        return true;
                    }
                    StopInternal();
                    detail = "Motor yanit vermedi (timeout). " + GetCapturedStderr();
                    LastError = detail;
                    return false;
                }
                catch (Exception ex)
                {
                    StopInternal();
                    detail = ex.Message + " " + GetCapturedStderr();
                    LastError = detail;
                    return false;
                }
            }
        }

        private string GetCapturedStderr()
        {
            lock (errLock)
            {
                if (stderrLines.Count == 0) return "";
                return string.Join(" | ", stderrLines.ToArray());
            }
        }

        private static string ReadLineWithTimeout(StreamReader reader, int timeoutMs)
        {
            string line = null;
            Exception readEx = null;
            ManualResetEvent done = new ManualResetEvent(false);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { line = reader.ReadLine(); }
                catch (Exception ex) { readEx = ex; }
                finally { try { done.Set(); } catch { } }
            });
            bool signaled = done.WaitOne(timeoutMs);
            try { done.Close(); } catch { }
            if (!signaled) return null;
            if (readEx != null) throw readEx;
            return line;
        }

        private static string FindEngineExe()
        {
            string localApp = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ForeverTranslateZ", "FTZ_OfflineEngine.exe");
            if (File.Exists(localApp)) return localApp;
            string beside = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FTZ_OfflineEngine.exe");
            if (File.Exists(beside)) return beside;
            return null;
        }

        private bool EnsureStarted()
        {
            if (proc != null && !proc.HasExited && ready) return true;
            StopInternal();

            string exe = FindEngineExe();
            if (string.IsNullOrEmpty(exe))
            {
                LastError = "FTZ_OfflineEngine.exe bulunamadi.";
                if (logFn != null) logFn("Offline motor bulunamadi (FTZ_OfflineEngine.exe). Sistem Kontrol -> Otomatik Onar kullanin.");
                return false;
            }

            lock (errLock) { stderrLines.Clear(); }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exe,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = new UTF8Encoding(false),
                    StandardErrorEncoding = new UTF8Encoding(false),
                    WorkingDirectory = Path.GetDirectoryName(exe)
                };
                proc = Process.Start(psi);
                if (proc == null)
                {
                    LastError = "Process.Start null dondu.";
                    return false;
                }
                proc.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e)
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                    {
                        lock (errLock)
                        {
                            stderrLines.Add(e.Data.Trim());
                            if (stderrLines.Count > 8) stderrLines.RemoveAt(0);
                        }
                    }
                };
                proc.BeginErrorReadLine();

                stdin = new StreamWriter(proc.StandardInput.BaseStream, new UTF8Encoding(false)) { AutoFlush = true };
                stdout = proc.StandardOutput;

                string readyLine = ReadLineWithTimeout(stdout, 20000);
                LastReadyJson = readyLine;
                if (!string.IsNullOrEmpty(readyLine) && readyLine.IndexOf("\"ready\": true", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ready = true;
                    LastError = null;
                    ActiveModelMode = readyLine.IndexOf("\"big\"", StringComparison.OrdinalIgnoreCase) >= 0 ? "HD tc-big" : "Argos";
                    if (logFn != null) logFn("Offline ceviri motoru hazir (" + ActiveModelMode + ", 0 kota, %100 yerel).");
                    return true;
                }

                string errDetail = "";
                if (!string.IsNullOrEmpty(readyLine))
                {
                    Match mErr = Regex.Match(readyLine, @"""error""\s*:\s*""((?:\\.|[^""\\])*)""");
                    if (mErr.Success) errDetail = UnescapeJson(mErr.Groups[1].Value);
                    else errDetail = readyLine;
                }
                string stderrStr = GetCapturedStderr();
                if (!string.IsNullOrEmpty(stderrStr))
                    errDetail = string.IsNullOrEmpty(errDetail) ? stderrStr : (errDetail + " | " + stderrStr);
                if (string.IsNullOrEmpty(errDetail))
                    errDetail = (proc != null && proc.HasExited) ? ("Motor erken kapandi (ExitCode=" + proc.ExitCode + ")") : "Motor 20 sn icinde hazir olmadi.";

                LastError = errDetail;
                if (logFn != null) logFn("Offline motor baslatilamadi: " + errDetail);
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                if (logFn != null) logFn("Offline motor hatasi: " + ex.Message);
            }
            StopInternal();
            return false;
        }

        public string Translate(string text, string src, string tgt)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            lock (ioLock)
            {
                if (!EnsureStarted()) return null;
                try
                {
                    reqId++;
                    string json = "{\"id\":" + reqId + ",\"src\":\"" + EscapeJson(src) + "\",\"tgt\":\"" + EscapeJson(tgt) + "\",\"text\":\"" + EscapeJson(text) + "\"}";
                    stdin.WriteLine(json);
                    string resp = stdout.ReadLine();
                    if (string.IsNullOrEmpty(resp)) { StopInternal(); return null; }
                    Match m = Regex.Match(resp, @"""text""\s*:\s*""((?:\\.|[^""\\])*)""");
                    if (!m.Success) return null;
                    return UnescapeJson(m.Groups[1].Value).Trim();
                }
                catch
                {
                    StopInternal();
                    return null;
                }
            }
        }

        private static string EscapeJson(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\r' || c == '\n' || c == '\t') sb.Append(' ');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string UnescapeJson(string s)
        {
            StringBuilder sb = new StringBuilder(s.Length);
            int i = 0, n = s.Length;
            while (i < n)
            {
                char c = s[i++];
                if (c == '\\' && i < n)
                {
                    char e = s[i++];
                    if (e == '"') sb.Append('"');
                    else if (e == '\\') sb.Append('\\');
                    else if (e == '/') sb.Append('/');
                    else if (e == 'n' || e == 't') sb.Append(' ');
                    else if (e == 'u' && i + 4 <= n)
                    {
                        int code;
                        if (int.TryParse(s.Substring(i, 4), System.Globalization.NumberStyles.HexNumber, null, out code))
                            sb.Append((char)code);
                        i += 4;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private void StopInternal()
        {
            ready = false;
            try { if (stdin != null) stdin.Dispose(); } catch { }
            stdin = null;
            stdout = null;
            if (proc != null)
            {
                try { if (!proc.HasExited) proc.Kill(); } catch { }
                try { proc.Dispose(); } catch { }
                proc = null;
            }
        }

        public void Dispose()
        {
            lock (ioLock) { StopInternal(); }
        }
    }
}
