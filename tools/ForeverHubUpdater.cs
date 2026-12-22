using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace ForeverHubUpdaterApp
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
                    MessageBox.Show("Islem sirasinda hata olustu:\n\n" + e.Exception.Message + "\n\nYonetici olarak calistirmayi deneyebilirsiniz.",
                        "ForeverHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                try
                {
                    Exception ex = e.ExceptionObject as Exception;
                    if (ex != null)
                        MessageBox.Show("Beklenmeyen hata:\n\n" + ex.Message, "ForeverHub", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
                catch { }
            };
            try { SetProcessDPIAware(); } catch { }
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new HubUpdaterForm());
        }
    }

    public class AddonEntry
    {
        public string Id;
        public string DisplayName;
        public string Description;
        public string GitHubOwner;
        public string GitHubRepo;
        public string FolderName;
        public string TocFileName;
        public bool HasCompanionExe;
        public string CompanionExeName;

        public string InstalledVersion = "";
        public string RemoteVersion = "";
        public string RemoteZipUrl = "";
        public string RemoteExeUrl = "";

        public Label LblInstalled;
        public Label LblRemote;
        public Label LblBadge;
        public Button BtnInstall;
        public Button BtnLaunch;
        public Button BtnRemove;
    }

    public class HubUpdaterForm : Form
    {
        private readonly Color colBg = Color.FromArgb(17, 20, 29);
        private readonly Color colCard = Color.FromArgb(25, 30, 44);
        private readonly Color colInput = Color.FromArgb(14, 17, 24);
        private readonly Color colText = Color.FromArgb(230, 234, 242);
        private readonly Color colMuted = Color.FromArgb(142, 153, 179);
        private readonly Color colGold = Color.FromArgb(240, 180, 41);
        private readonly Color colCyan = Color.FromArgb(0, 212, 255);
        private readonly Color colGreen = Color.FromArgb(34, 197, 94);
        private readonly Color colGreenBg = Color.FromArgb(19, 42, 30);
        private readonly Color colYellow = Color.FromArgb(234, 179, 8);
        private readonly Color colYellowBg = Color.FromArgb(43, 36, 17);
        private readonly Color colRed = Color.FromArgb(239, 68, 68);
        private readonly Color colBtn = Color.FromArgb(38, 46, 66);

        private readonly string cfgPath;
        private TextBox txtWowPath;
        private Button btnCheckAll;
        private Button btnUpdateAll;
        private RichTextBox rtbLog;
        private bool isBusy = false;

        private readonly List<AddonEntry> addons = new List<AddonEntry>();

        public HubUpdaterForm()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ForeverHub");
            cfgPath = Path.Combine(dir, "hub.cfg");

            addons.Add(new AddonEntry
            {
                Id = "questgotoz",
                DisplayName = "QuestGoToZ",
                Description = "WoW Forever gorev rehberi, ok, waypoint, gear & leveling yardimcisi.",
                GitHubOwner = "FRKN74",
                GitHubRepo = "QuestGoToZ",
                FolderName = "QuestGoToZ",
                TocFileName = "QuestGoToZ.toc",
                HasCompanionExe = false,
                CompanionExeName = ""
            });

            addons.Add(new AddonEntry
            {
                Id = "forevertranslatez",
                DisplayName = "ForeverTranslateZ",
                Description = "Canli 4 sekmeli EN <-> TR sohbet overlay'i ve Alt+T/Ctrl+T cevirici (orijinal sohbete dokunmaz).",
                GitHubOwner = "FRKN74",
                GitHubRepo = "ForeverTranslateZ",
                FolderName = "ForeverTranslateZ",
                TocFileName = "ForeverTranslateZ.toc",
                HasCompanionExe = true,
                CompanionExeName = "ForeverTranslateZ.exe"
            });

            BuildUI();
            LoadConfig();
            if (string.IsNullOrWhiteSpace(txtWowPath.Text)) AutoDetectWow();
            RefreshAllLocal();
            CheckAllRemoteAsync();
        }

        private void BuildUI()
        {
            this.Text = "ForeverHub — WoW Forever Addon Kurucu & Guncelleyici";
            this.Size = new Size(760, 640);
            this.MinimumSize = new Size(720, 600);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = colBg;
            this.ForeColor = colText;
            this.Font = new Font("Segoe UI", 9F);
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // Header
            Panel top = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = colBg };
            this.Controls.Add(top);

            Label title = new Label
            {
                Text = "ForeverHub — Addon Kurucu & Guncelleyici",
                Font = new Font("Segoe UI", 14F, FontStyle.Bold),
                ForeColor = colGold,
                Location = new Point(18, 10),
                AutoSize = true
            };
            top.Controls.Add(title);

            Label sub = new Label
            {
                Text = "Tek istemciyle QuestGoToZ ve ForeverTranslateZ kurulum & guncelleme (WoW Forever / Interface 16001)",
                Font = new Font("Segoe UI", 8.5F),
                ForeColor = colMuted,
                Location = new Point(20, 38),
                AutoSize = true
            };
            top.Controls.Add(sub);

            btnUpdateAll = MakeButton("Tumunu Guncelle", colGold, colBg, 130, 28);
            btnUpdateAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnUpdateAll.Location = new Point(this.ClientSize.Width - 150, 18);
            btnUpdateAll.Click += delegate { UpdateAllAsync(); };
            top.Controls.Add(btnUpdateAll);

            btnCheckAll = MakeButton("Kontrol Et", colBtn, colText, 92, 28);
            btnCheckAll.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnCheckAll.Location = new Point(this.ClientSize.Width - 250, 18);
            btnCheckAll.Click += delegate { RefreshAllLocal(); CheckAllRemoteAsync(); };
            top.Controls.Add(btnCheckAll);

            // Main container
            Panel body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18, 4, 18, 14), BackColor = colBg };
            this.Controls.Add(body);
            body.BringToFront();

            // 1. WoW Folder Card
            Panel wowCard = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = colCard, Padding = new Padding(12, 8, 12, 8) };
            body.Controls.Add(wowCard);

            Label lblWow = new Label
            {
                Text = "1. World of Warcraft (_forever_) Klasoru:",
                ForeColor = colCyan,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Dock = DockStyle.Top,
                Height = 20
            };
            wowCard.Controls.Add(lblWow);

            Panel pathRow = new Panel { Dock = DockStyle.Top, Height = 30, Padding = new Padding(0, 4, 0, 0) };
            wowCard.Controls.Add(pathRow);
            pathRow.BringToFront();

            Button btnBrowse = MakeButton("Sec...", colBtn, colText, 76, 26);
            btnBrowse.Dock = DockStyle.Right;
            btnBrowse.Click += delegate { BrowseWow(); };
            pathRow.Controls.Add(btnBrowse);

            Button btnAuto = MakeButton("Otomatik Bul", colBtn, colText, 100, 26);
            btnAuto.Dock = DockStyle.Right;
            btnAuto.Click += delegate { AutoDetectWow(); RefreshAllLocal(); };
            pathRow.Controls.Add(btnAuto);

            txtWowPath = new TextBox
            {
                Dock = DockStyle.Fill,
                BackColor = colInput,
                ForeColor = colText,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9F)
            };
            txtWowPath.TextChanged += delegate { SaveConfig(); RefreshAllLocal(); };
            pathRow.Controls.Add(txtWowPath);
            txtWowPath.BringToFront();

            // Spacer
            body.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10, BackColor = colBg });

            // 2. Addon Cards
            foreach (AddonEntry addon in addons)
            {
                Panel card = BuildAddonCard(addon);
                body.Controls.Add(card);
                card.BringToFront();
                body.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 10, BackColor = colBg });
            }

            // 3. Log Box
            rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                BackColor = colInput,
                ForeColor = colText,
                BorderStyle = BorderStyle.None,
                ReadOnly = true,
                Font = new Font("Consolas", 8.5F)
            };
            body.Controls.Add(rtbLog);
            rtbLog.BringToFront();
        }

        private Panel BuildAddonCard(AddonEntry a)
        {
            Panel card = new Panel { Dock = DockStyle.Top, Height = 114, BackColor = colCard, Padding = new Padding(14, 10, 14, 10) };

            Label lblName = new Label
            {
                Text = a.DisplayName,
                Font = new Font("Segoe UI", 11.5F, FontStyle.Bold),
                ForeColor = colGold,
                Location = new Point(14, 10),
                AutoSize = true
            };
            card.Controls.Add(lblName);

            a.LblBadge = new Label
            {
                Text = "Kontrol ediliyor...",
                Font = new Font("Segoe UI", 8.2F, FontStyle.Bold),
                ForeColor = colMuted,
                BackColor = colInput,
                Padding = new Padding(8, 3, 8, 3),
                Location = new Point(190, 12),
                AutoSize = true
            };
            card.Controls.Add(a.LblBadge);

            Label lblDesc = new Label
            {
                Text = a.Description + "  (GitHub: " + a.GitHubOwner + "/" + a.GitHubRepo + ")",
                ForeColor = colMuted,
                Font = new Font("Segoe UI", 8.5F),
                Location = new Point(14, 36),
                AutoSize = true
            };
            card.Controls.Add(lblDesc);

            a.LblInstalled = new Label { Text = "Yuklu: -", ForeColor = colText, Location = new Point(14, 60), AutoSize = true };
            card.Controls.Add(a.LblInstalled);

            a.LblRemote = new Label { Text = "GitHub: ...", ForeColor = colCyan, Location = new Point(170, 60), AutoSize = true };
            card.Controls.Add(a.LblRemote);

            int btnY = 80;
            a.BtnInstall = MakeButton("Kur / Guncelle", Color.FromArgb(22, 163, 74), Color.White, 130, 26);
            a.BtnInstall.Location = new Point(14, btnY);
            a.BtnInstall.Click += delegate { InstallOrUpdateAsync(a); };
            card.Controls.Add(a.BtnInstall);

            int nextX = 152;
            if (a.HasCompanionExe)
            {
                a.BtnLaunch = MakeButton("Cevirmeni Baslat", Color.FromArgb(2, 132, 199), Color.White, 136, 26);
                a.BtnLaunch.Location = new Point(nextX, btnY);
                a.BtnLaunch.Click += delegate { LaunchCompanion(a); };
                card.Controls.Add(a.BtnLaunch);
                nextX += 144;
            }

            a.BtnRemove = MakeButton("Kaldir", Color.FromArgb(127, 29, 29), Color.White, 82, 26);
            a.BtnRemove.Location = new Point(nextX, btnY);
            a.BtnRemove.Click += delegate { UninstallAddon(a); };
            card.Controls.Add(a.BtnRemove);

            return card;
        }

        private Button MakeButton(string text, Color bg, Color fg, int w, int h)
        {
            Button b = new Button
            {
                Text = text,
                BackColor = bg,
                ForeColor = fg,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Size = new Size(w, h),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private void AutoDetectWow()
        {
            string[] candidates =
            {
                @"C:\Program Files (x86)\World of Warcraft\_forever_",
                @"C:\Program Files\World of Warcraft\_forever_",
                @"D:\World of Warcraft\_forever_",
                @"C:\Program Files (x86)\World of Warcraft\_classic_era_",
                @"C:\Program Files (x86)\World of Warcraft\_retail_"
            };
            foreach (string c in candidates)
            {
                if (Directory.Exists(c)) { txtWowPath.Text = c; SaveConfig(); return; }
            }
            txtWowPath.Text = candidates[0];
        }

        private void BrowseWow()
        {
            using (FolderBrowserDialog dlg = new FolderBrowserDialog())
            {
                dlg.Description = "World of Warcraft (_forever_) klasorunu secin";
                if (Directory.Exists(txtWowPath.Text)) dlg.SelectedPath = txtWowPath.Text;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    txtWowPath.Text = dlg.SelectedPath;
                    SaveConfig();
                    RefreshAllLocal();
                }
            }
        }

        private string GetAddOnsDir()
        {
            string baseDir = txtWowPath.Text.Trim();
            if (string.IsNullOrEmpty(baseDir)) return "";
            if (baseDir.EndsWith("AddOns", StringComparison.OrdinalIgnoreCase)) return baseDir;
            string direct = Path.Combine(baseDir, "Interface", "AddOns");
            if (Directory.Exists(direct)) return direct;
            string foreverSub = Path.Combine(baseDir, "_forever_", "Interface", "AddOns");
            if (Directory.Exists(foreverSub)) return foreverSub;
            return direct;
        }

        private void RefreshAllLocal()
        {
            string addonsDir = GetAddOnsDir();
            foreach (AddonEntry a in addons)
            {
                a.InstalledVersion = ReadTocVersion(Path.Combine(addonsDir, a.FolderName, a.TocFileName));
                UpdateAddonCardUI(a);
            }
        }

        private static string ReadTocVersion(string tocPath)
        {
            try
            {
                if (!File.Exists(tocPath)) return "";
                foreach (string ln in File.ReadAllLines(tocPath, Encoding.UTF8))
                {
                    Match m = Regex.Match(ln, @"^##\s*Version\s*:\s*(.+)$", RegexOptions.IgnoreCase);
                    if (m.Success) return m.Groups[1].Value.Trim().TrimStart('v', 'V');
                }
            }
            catch { }
            return "";
        }

        private void UpdateAddonCardUI(AddonEntry a)
        {
            a.LblInstalled.Text = "Yuklu: " + (string.IsNullOrEmpty(a.InstalledVersion) ? "Kurulu degil" : "v" + a.InstalledVersion);
            a.LblRemote.Text = "GitHub: " + (string.IsNullOrEmpty(a.RemoteVersion) ? "..." : "v" + a.RemoteVersion);

            if (string.IsNullOrEmpty(a.InstalledVersion))
            {
                a.LblBadge.Text = "Kurulu Degil";
                a.LblBadge.ForeColor = colMuted;
                a.LblBadge.BackColor = colInput;
                a.BtnInstall.Text = "Kur";
            }
            else if (!string.IsNullOrEmpty(a.RemoteVersion) && CompareSemVer(a.RemoteVersion, a.InstalledVersion) > 0)
            {
                a.LblBadge.Text = "Guncelleme Var!";
                a.LblBadge.ForeColor = colYellow;
                a.LblBadge.BackColor = colYellowBg;
                a.BtnInstall.Text = "Guncelle";
            }
            else
            {
                a.LblBadge.Text = "Guncel";
                a.LblBadge.ForeColor = colGreen;
                a.LblBadge.BackColor = colGreenBg;
                a.BtnInstall.Text = "Yeniden Kur";
            }
            a.BtnRemove.Enabled = !string.IsNullOrEmpty(a.InstalledVersion);
        }

        private void CheckAllRemoteAsync()
        {
            Log("GitHub surumleri kontrol ediliyor...", colMuted);
            foreach (AddonEntry addon in addons)
            {
                AddonEntry a = addon;
                ThreadPool.QueueUserWorkItem(delegate { FetchRemoteInfo(a); });
            }
        }

        private void FetchRemoteInfo(AddonEntry a)
        {
            try
            {
                using (WebClient wc = new WebClient())
                {
                    wc.Encoding = Encoding.UTF8;
                    wc.Headers.Add("User-Agent", "ForeverHubUpdater/1.0");
                    string api = "https://api.github.com/repos/" + a.GitHubOwner + "/" + a.GitHubRepo + "/releases/latest";
                    string json = wc.DownloadString(api);
                    Match mTag = Regex.Match(json, @"""tag_name""\s*:\s*""([^""]+)""");
                    if (mTag.Success) a.RemoteVersion = mTag.Groups[1].Value.Trim().TrimStart('v', 'V');

                    Match mZip = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/" + Regex.Escape(a.FolderName) + @"-[^""/]+\.zip)""");
                    if (!mZip.Success) mZip = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+\.zip)""");
                    a.RemoteZipUrl = mZip.Success
                        ? mZip.Groups[1].Value
                        : "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/archive/refs/heads/main.zip";

                    if (a.HasCompanionExe)
                    {
                        // Match ONLY the filename after the last '/' so ForeverHub_Updater.exe is never matched!
                        Match mExe = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/ForeverTranslateZ\.exe)""");
                        if (!mExe.Success) mExe = Regex.Match(json, @"""browser_download_url""\s*:\s*""([^""]+/ForeverTranslateZ-[^""/]+\.exe)""");
                        if (mExe.Success) a.RemoteExeUrl = mExe.Groups[1].Value;
                    }
                }
                SafeUI(delegate
                {
                    UpdateAddonCardUI(a);
                    Log(a.DisplayName + " son surum: v" + a.RemoteVersion, colCyan);
                });
            }
            catch (Exception ex)
            {
                a.RemoteZipUrl = "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/archive/refs/heads/main.zip";
                SafeLog(a.DisplayName + " surum kontrol hatasi: " + ex.Message, colRed);
            }
        }

        private void InstallOrUpdateAsync(AddonEntry a)
        {
            if (isBusy) return;
            string addonsDir = GetAddOnsDir();
            if (string.IsNullOrEmpty(addonsDir))
            {
                Log("Lutfen once WoW klasorunu secin.", colRed);
                return;
            }
            isBusy = true;
            SetBusyButtons(true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { InstallAddonSync(a, addonsDir); }
                catch (Exception ex) { SafeLog("Kurulum hatasi: " + ex.Message, colRed); }
                finally
                {
                    SafeUI(delegate { isBusy = false; SetBusyButtons(false); RefreshAllLocal(); });
                }
            });
        }

        private void UpdateAllAsync()
        {
            if (isBusy) return;
            string addonsDir = GetAddOnsDir();
            if (string.IsNullOrEmpty(addonsDir))
            {
                Log("Lutfen once WoW klasorunu secin.", colRed);
                return;
            }
            isBusy = true;
            SetBusyButtons(true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    foreach (AddonEntry a in addons) InstallAddonSync(a, addonsDir);
                }
                catch (Exception ex) { SafeLog("Guncelleme hatasi: " + ex.Message, colRed); }
                finally
                {
                    SafeUI(delegate { isBusy = false; SetBusyButtons(false); RefreshAllLocal(); });
                }
            });
        }

        private void InstallAddonSync(AddonEntry a, string addonsDir)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "ForeverHub_" + a.Id + "_" + Guid.NewGuid().ToString("N"));
            try
            {
                if (string.IsNullOrEmpty(addonsDir))
                {
                    SafeLog("Lutfen once WoW klasorunu secin.", colRed);
                    return;
                }
                Directory.CreateDirectory(addonsDir);
                Directory.CreateDirectory(tmp);

                string url = string.IsNullOrEmpty(a.RemoteZipUrl)
                    ? "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/archive/refs/heads/main.zip"
                    : a.RemoteZipUrl;

                string zipPath = Path.Combine(tmp, "pkg.zip");
                string extDir = Path.Combine(tmp, "extracted");
                SafeLog(a.DisplayName + " indiriliyor...", colGold);

                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "ForeverHubUpdater/1.0");
                    wc.DownloadFile(url, zipPath);
                }

                ZipFile.ExtractToDirectory(zipPath, extDir);

                // Locate the folder containing the .toc file (works for both Release zip & GitHub main.zip)
                string[] tocs = Directory.GetFiles(extDir, a.TocFileName, SearchOption.AllDirectories);
                if (tocs.Length == 0)
                {
                    SafeLog(a.DisplayName + " paketinde " + a.TocFileName + " bulunamadi!", colRed);
                    return;
                }

                string srcAddonDir = Path.GetDirectoryName(tocs[0]);
                string dstAddonDir = Path.Combine(addonsDir, a.FolderName);
                if (Directory.Exists(dstAddonDir)) Directory.Delete(dstAddonDir, true);
                CopyDirectory(srcAddonDir, dstAddonDir);
                SafeLog(a.DisplayName + " addon kuruldu -> " + dstAddonDir, colGreen);

                // Download companion EXE directly to Desktop (with embedded FTZ icon)
                if (a.HasCompanionExe)
                {
                    DownloadCompanionExeSync(a);
                }
            }
            catch (UnauthorizedAccessException)
            {
                SafeLog("WoW klasorune yazma izni yok! ForeverHub_Updater.exe'ye sag tiklayip 'Yonetici olarak calistir' secin.", colRed);
            }
            catch (Exception ex)
            {
                SafeLog(a.DisplayName + " kurulum hatasi: " + ex.Message, colRed);
            }
            finally
            {
                try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
            }
        }

        private static string GetCompanionExePath(AddonEntry a)
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return Path.Combine(desktop, a.CompanionExeName);
        }

        private bool DownloadCompanionExeSync(AddonEntry a)
        {
            try
            {
                string exeUrl = !string.IsNullOrEmpty(a.RemoteExeUrl)
                    ? a.RemoteExeUrl
                    : "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/releases/latest/download/" + a.CompanionExeName;
                string exeDest = GetCompanionExePath(a);
                string desktop = Path.GetDirectoryName(exeDest);
                Directory.CreateDirectory(desktop);

                // Clean up any old .lnk shortcut so there are no duplicate icons on Desktop
                string oldLnk = Path.Combine(desktop, a.DisplayName + ".lnk");
                if (File.Exists(oldLnk)) { try { File.Delete(oldLnk); } catch { } }

                try
                {
                    foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(a.CompanionExeName)))
                    {
                        try { p.Kill(); p.WaitForExit(1500); } catch { }
                    }
                }
                catch { }

                SafeLog(a.CompanionExeName + " masaustune indiriliyor...", colGold);
                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "ForeverHubUpdater/1.0");
                    wc.DownloadFile(exeUrl, exeDest);
                }
                SafeLog(a.CompanionExeName + " masaustune indirildi -> " + exeDest, colGreen);

                // Also download standalone offline neural engine + EN<->TR models (once, zero Python required)
                EnsureOfflineEngineAndModelsSync(a);
                return File.Exists(exeDest);
            }
            catch (Exception ex)
            {
                SafeLog(a.CompanionExeName + " indirme hatasi: " + ex.Message, colRed);
                return false;
            }
        }

        private static void DownloadWithProgress(string url, string destPath, Action<int> onPercent)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "ForeverHubUpdater/1.0";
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
        }

        private void EnsureOfflineEngineAndModelsSync(AddonEntry a)
        {
            string localDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "ForeverTranslateZ");
            string modelsDir = Path.Combine(localDir, "models");
            Directory.CreateDirectory(modelsDir);

            // 1. Standalone FTZ_OfflineEngine.exe (~43 MB, zero Python needed) - always update on install/update
            string engineDest = Path.Combine(localDir, "FTZ_OfflineEngine.exe");
            {
                try
                {
                    foreach (Process p in Process.GetProcessesByName("FTZ_OfflineEngine"))
                    {
                        try { p.Kill(); p.WaitForExit(1500); } catch { }
                    }
                }
                catch { }
                string engineUrl = "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/releases/latest/download/FTZ_OfflineEngine.exe";
                SafeLog("Offline ceviri motoru indiriliyor (~43 MB)...", colGold);
                DownloadWithProgress(engineUrl, engineDest, delegate(int pct)
                {
                    SafeLog("Offline motor: %" + pct, colGold);
                });
                SafeLog("Offline motor hazir -> " + engineDest, colGreen);
            }

            // 2. High-quality OPUS-MT tc-big EN<->TR models (from GitHub Releases, fallback to Argos)
            string baseRel = "https://github.com/" + a.GitHubOwner + "/" + a.GitHubRepo + "/releases/latest/download/";
            string[][] bigPairs = new string[][]
            {
                new string[] { "en_tr_big", baseRel + "FTZ_Models_en_tr_big.zip" },
                new string[] { "tr_en_big", baseRel + "FTZ_Models_tr_en_big.zip" }
            };
            bool bigOk = true;
            foreach (string[] pair in bigPairs)
            {
                string pairName = pair[0];
                string modelUrl = pair[1];
                string targetDir = Path.Combine(modelsDir, pairName);
                if (File.Exists(Path.Combine(targetDir, "model.bin")) && File.Exists(Path.Combine(targetDir, "source.spm")))
                    continue;

                SafeLog("Yuksek kaliteli dil modeli indiriliyor (" + pairName + ", ~208 MB, tek seferlik)...", colGold);
                string tmpZip = Path.Combine(modelsDir, pairName + ".zip");
                string tmpExt = Path.Combine(modelsDir, "_tmp_" + pairName);
                try
                {
                    if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true);
                    DownloadWithProgress(modelUrl, tmpZip, delegate(int pct)
                    {
                        SafeLog("HD dil modeli (" + pairName + "): %" + pct, colGold);
                    });
                    ZipFile.ExtractToDirectory(tmpZip, tmpExt);
                    string[] modelBins = Directory.GetFiles(tmpExt, "model.bin", SearchOption.AllDirectories);
                    if (modelBins.Length > 0)
                    {
                        string pairRoot = Path.GetDirectoryName(modelBins[0]);
                        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
                        CopyDirectory(pairRoot, targetDir);
                        SafeLog("HD dil modeli hazir: " + pairName, colGreen);
                    }
                    else bigOk = false;
                }
                catch (Exception ex)
                {
                    bigOk = false;
                    SafeLog("HD model indirilemedi (" + pairName + "): " + ex.Message, colGold);
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    try { if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true); } catch { }
                }
            }

            if (bigOk) return;

            // Fallback: Open-source Argos EN<->TR models (~45 MB each)
            string[][] modelPairs = new string[][]
            {
                new string[] { "tr_en", "https://argos-net.com/v1/translate-tr_en-1_5.argosmodel" },
                new string[] { "en_tr", "https://argos-net.com/v1/translate-en_tr-1_5.argosmodel" }
            };
            foreach (string[] pair in modelPairs)
            {
                string pairName = pair[0];
                string modelUrl = pair[1];
                string targetDir = Path.Combine(modelsDir, pairName);
                if (File.Exists(Path.Combine(targetDir, "model", "model.bin")))
                    continue;

                SafeLog("Offline dil modeli indiriliyor (" + pairName + ", ~45 MB, tek seferlik)...", colGold);
                string tmpZip = Path.Combine(modelsDir, pairName + ".zip");
                string tmpExt = Path.Combine(modelsDir, "_tmp_" + pairName);
                try
                {
                    if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true);
                    using (WebClient wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "ForeverHubUpdater/1.0");
                        wc.DownloadFile(modelUrl, tmpZip);
                    }
                    ZipFile.ExtractToDirectory(tmpZip, tmpExt);
                    string[] modelBins = Directory.GetFiles(tmpExt, "model.bin", SearchOption.AllDirectories);
                    if (modelBins.Length > 0)
                    {
                        string pairRoot = Path.GetDirectoryName(Path.GetDirectoryName(modelBins[0]));
                        if (Directory.Exists(targetDir)) Directory.Delete(targetDir, true);
                        CopyDirectory(pairRoot, targetDir);
                        SafeLog("Dil modeli hazir: " + pairName, colGreen);
                    }
                }
                finally
                {
                    try { if (File.Exists(tmpZip)) File.Delete(tmpZip); } catch { }
                    try { if (Directory.Exists(tmpExt)) Directory.Delete(tmpExt, true); } catch { }
                }
            }
        }

        private void LaunchCompanion(AddonEntry a)
        {
            string exePath = GetCompanionExePath(a);
            if (File.Exists(exePath) && new FileInfo(exePath).Length > 50000)
            {
                try
                {
                    Process.Start(exePath);
                    Log(a.CompanionExeName + " baslatildi.", colGreen);
                }
                catch (Exception ex) { Log("Baslatma hatasi: " + ex.Message, colRed); }
                return;
            }

            if (isBusy) return;
            isBusy = true;
            SetBusyButtons(true);
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    if (DownloadCompanionExeSync(a))
                    {
                        Process.Start(exePath);
                        SafeLog(a.CompanionExeName + " baslatildi.", colGreen);
                    }
                }
                catch (Exception ex) { SafeLog("Baslatma hatasi: " + ex.Message, colRed); }
                finally
                {
                    SafeUI(delegate { isBusy = false; SetBusyButtons(false); });
                }
            });
        }

        private void UninstallAddon(AddonEntry a)
        {
            string target = Path.Combine(GetAddOnsDir(), a.FolderName);
            if (!Directory.Exists(target)) return;
            if (MessageBox.Show(a.DisplayName + " addon'unu kaldirmak istiyor musunuz?", "Kaldir", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                return;
            try
            {
                Directory.Delete(target, true);
                if (a.HasCompanionExe)
                {
                    string exePath = GetCompanionExePath(a);
                    if (File.Exists(exePath)) { try { File.Delete(exePath); } catch { } }
                    string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), a.DisplayName + ".lnk");
                    if (File.Exists(lnk)) { try { File.Delete(lnk); } catch { } }
                }
                Log(a.DisplayName + " kaldirildi.", colGold);
                RefreshAllLocal();
            }
            catch (Exception ex) { Log("Kaldirma hatasi: " + ex.Message, colRed); }
        }

        private static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (string file in Directory.GetFiles(src))
                File.Copy(file, Path.Combine(dst, Path.GetFileName(file)), true);
            foreach (string dir in Directory.GetDirectories(src))
                CopyDirectory(dir, Path.Combine(dst, Path.GetFileName(dir)));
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

        private void SetBusyButtons(bool busy)
        {
            btnCheckAll.Enabled = !busy;
            btnUpdateAll.Enabled = !busy;
            foreach (AddonEntry a in addons)
            {
                a.BtnInstall.Enabled = !busy;
                a.BtnRemove.Enabled = !busy && !string.IsNullOrEmpty(a.InstalledVersion);
            }
        }

        private void LoadConfig()
        {
            try
            {
                if (File.Exists(cfgPath)) txtWowPath.Text = File.ReadAllText(cfgPath, Encoding.UTF8).Trim();
            }
            catch { }
        }

        private void SaveConfig()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(cfgPath));
                File.WriteAllText(cfgPath, txtWowPath.Text.Trim(), Encoding.UTF8);
            }
            catch { }
        }

        private void SafeUI(Action act)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try
            {
                this.BeginInvoke((MethodInvoker)delegate
                {
                    if (this.IsDisposed) return;
                    try { act(); } catch { }
                });
            }
            catch { }
        }

        private void SafeLog(string msg, Color color) { SafeUI(delegate { Log(msg, color); }); }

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
}
