using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace SilverPalaceArabicTools
{
    public partial class MainWindow : Window
    {
        private const string AppVersion = "2.0.0";
        private const string RepoUrl = "https://github.com/MR-HABE-LENTON/SilverPalace-Arabic-Tools";
        private const string ReleasesUrl = "https://github.com/MR-HABE-LENTON/SilverPalace-Arabic-Tools/releases";
        private const string ManifestUrl = "https://raw.githubusercontent.com/MR-HABE-LENTON/SilverPalace-Arabic-Tools/main/manifest.json";
        private const string GameExeRel = @"SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe";
        private const string ReceiptRel = @"SilverPalace\.ar_mod_installed.json";

        private static readonly HttpClient Http = CreateHttpClient();

        private string _gameRoot = "";
        private string _ocrBatPath = "";
        private ManifestData _manifest;
        private int _themeMode = 0; // 0 = Auto, 1 = Dark, 2 = Light
        private bool _isBusy = false;

        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public MainWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => ApplyTheme();
            Loaded += MainWindow_Loaded;
        }

        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("SilverPalace-Arabic-Tools/" + AppVersion);
            return client;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            ApplyTheme();
            SelectNavTab(0);
            SelectModeCard(0);
            DetectLocalOcr();
            Log("مرحباً بك في SilverPalaceTools — التعريب العربي (v" + AppVersion + ").");
            AutoDetectGamePath();
            await RefreshStatusAsync();
        }

        private void SelectNavTab(int idx)
        {
            PanelMain.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;
            PanelCustomize.Visibility = idx == 1 ? Visibility.Visible : Visibility.Collapsed;
            PanelHelp.Visibility = idx == 2 ? Visibility.Visible : Visibility.Collapsed;

            var gold = (Brush)Application.Current.Resources["GoldBrush"];
            var primary = (Brush)Application.Current.Resources["TextPrimaryBrush"];
            var secondary = (Brush)Application.Current.Resources["TextSecondaryBrush"];

            var btns = new[] { TabMainBtn, TabCustomizeBtn, TabHelpBtn };
            for (int i = 0; i < btns.Length; i++)
            {
                btns[i].Foreground = i == idx ? primary : secondary;
                btns[i].BorderBrush = i == idx ? gold : Brushes.Transparent;
            }
        }

        private void SelectModeCard(int mode)
        {
            var gold = (Brush)Application.Current.Resources["GoldBrush"];
            var border = (Brush)Application.Current.Resources["CardBorderBrush"];

            CardMod.BorderBrush = mode == 0 ? gold : border;
            CardMod.BorderThickness = mode == 0 ? new Thickness(1.5) : new Thickness(1);
            CardOcr.BorderBrush = mode == 1 ? gold : border;
            CardOcr.BorderThickness = mode == 1 ? new Thickness(1.5) : new Thickness(1);

            ModStepsCard.Visibility = mode == 0 ? Visibility.Visible : Visibility.Collapsed;
            OcrStepsCard.Visibility = mode == 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        private void DetectLocalOcr()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] candidates = new[]
            {
                Path.Combine(userProfile, @".gemini\antigravity\scratch\SilverPalace-Arabic\Start_Arabic_Subtitles.bat"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Start_Arabic_Subtitles.bat")
            };
            _ocrBatPath = candidates.FirstOrDefault(File.Exists) ?? "";
            if (!string.IsNullOrEmpty(_ocrBatPath))
            {
                OcrPathStatus.Text = "جاهز للتشغيل: " + _ocrBatPath;
                OcrBadgeText.Text = "جاهز";
                LaunchOcrBtn.IsEnabled = true;
            }
            else
            {
                OcrPathStatus.Text = "سكربت الترجمة العائمة (Start_Arabic_Subtitles.bat) غير موجود محلياً.";
                OcrBadgeText.Text = "غير متوفر";
                LaunchOcrBtn.IsEnabled = false;
            }
        }

        private void ApplyTheme()
        {
            bool useDark = _themeMode == 1 || (_themeMode == 0 && IsWindowsDarkMode());
            ThemeButton.Content = _themeMode == 0 ? "◐ تلقائي" : (_themeMode == 1 ? "☾ داكن" : "☀ فاتح");

            var res = Application.Current.Resources;
            if (useDark)
            {
                res["BgBrush"] = new SolidColorBrush(Color.FromRgb(0x0E, 0x10, 0x16));
                res["HeaderBgBrush"] = new SolidColorBrush(Color.FromRgb(0x13, 0x16, 0x20));
                res["CardBrush"] = new SolidColorBrush(Color.FromRgb(0x16, 0x19, 0x22));
                res["CardAltBrush"] = new SolidColorBrush(Color.FromRgb(0x1B, 0x1F, 0x2B));
                res["CardBorderBrush"] = new SolidColorBrush(Color.FromRgb(0x29, 0x2E, 0x3D));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF1, 0xEA));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0x9B, 0xA3, 0xB5));
                res["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(0x10, 0x13, 0x1A));
            }
            else
            {
                res["BgBrush"] = new SolidColorBrush(Color.FromRgb(0xF5, 0xF4, 0xF0));
                res["HeaderBgBrush"] = new SolidColorBrush(Color.FromRgb(0xEC, 0xEA, 0xE2));
                res["CardBrush"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["CardAltBrush"] = new SolidColorBrush(Color.FromRgb(0xF3, 0xF1, 0xEA));
                res["CardBorderBrush"] = new SolidColorBrush(Color.FromRgb(0xDC, 0xD7, 0xC9));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(0x18, 0x1B, 0x24));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0x5B, 0x62, 0x72));
                res["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(0xF2, 0xF0, 0xE8));
            }

            try
            {
                var hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    int val = useDark ? 1 : 0;
                    DwmSetWindowAttribute(hwnd, 20, ref val, sizeof(int));
                }
            }
            catch { }
        }

        private static bool IsWindowsDarkMode()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    var obj = key?.GetValue("AppsUseLightTheme");
                    if (obj is int v) return v == 0;
                }
            }
            catch { }
            return true;
        }

        private void AutoDetectGamePath()
        {
            var candidates = new List<string>();
            foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
            {
                string root = drive.RootDirectory.FullName;
                candidates.Add(Path.Combine(root, @"Games\SilverPalaceLauncherGlobal\Silver Palace"));
                candidates.Add(Path.Combine(root, @"Games\SilverPalaceLauncherGlobal\Game\Silver Palace"));
                candidates.Add(Path.Combine(root, @"Program Files\SilverPalaceLauncherGlobal\Silver Palace"));
                candidates.Add(Path.Combine(root, @"Program Files\SilverPalaceLauncherGlobal\Game\Silver Palace"));
                candidates.Add(Path.Combine(root, @"Program Files\SilverPalaceLauncherGoogle\Game\Silver Palace Google"));
                candidates.Add(Path.Combine(root, @"SilverPalaceLauncherGlobal\Silver Palace"));
            }

            foreach (var path in candidates)
            {
                if (IsValidGameRoot(path)) { SetGameRoot(path); return; }
            }
            SetGameRoot("");
        }

        private bool IsValidGameRoot(string path)
        {
            return !string.IsNullOrWhiteSpace(path) && File.Exists(Path.Combine(path, GameExeRel));
        }

        private void SetGameRoot(string path)
        {
            _gameRoot = path ?? "";
            if (IsValidGameRoot(_gameRoot))
            {
                string ver = _manifest?.translation?.game_version ?? "1.0.1.16";
                GamePathLabel.Text = _gameRoot + "  ·  إصدار اللعبة " + ver;
                Step1Icon.Foreground = (Brush)Application.Current.Resources["GoldBrush"];
            }
            else
            {
                GamePathLabel.Text = "لم يتم تحديد مجلد اللعبة — اضغط «تغيير المجلد» لاختياره.";
                Step1Icon.Foreground = (Brush)Application.Current.Resources["DangerBrush"];
            }
            UpdateLocalInstallStatus();
            UpdateButtonStates();
        }

        private void UpdateLocalInstallStatus()
        {
            bool valid = IsValidGameRoot(_gameRoot);
            if (!valid)
            {
                ModBadgeText.Text = "غير محدد";
                InstalledBanner.Visibility = Visibility.Collapsed;
                StepsCounterText.Text = "1/3 خطوات مكتملة";
                return;
            }

            string receiptPath = Path.Combine(_gameRoot, ReceiptRel);
            string dllPath = Path.Combine(_gameRoot, @"SilverPalace\Binaries\Win64\xinput1_4.dll");
            string pakPath = Path.Combine(_gameRoot, @"SilverPalace\Binaries\Win64\pakchunk99999-ViMod-WindowsClient_99_P.pak");

            if (File.Exists(dllPath) && File.Exists(pakPath))
            {
                string installedVer = _manifest?.translation?.version ?? "1.0.1.16-ar.1";
                bool updateAvailable = false;
                if (File.Exists(receiptPath))
                {
                    try
                    {
                        var rec = JsonHelper.Deserialize<InstallReceipt>(File.ReadAllText(receiptPath, Encoding.UTF8));
                        if (!string.IsNullOrEmpty(rec.version)) installedVer = rec.version;
                        if (_manifest?.translation != null && rec.version != _manifest.translation.version)
                            updateAvailable = true;
                    }
                    catch { }
                }

                ModBadgeText.Text = updateAvailable ? "يتوفر تحديث" : "مثبّت";
                InstalledBanner.Visibility = Visibility.Visible;
                InstalledHeroTitle.Text = updateAvailable ? "يتوفر تحديث جديد للتعريب العربي" : "تم تثبيت التعريب العربي بنجاح";
                string countStr = (_manifest?.translation?.string_count ?? 68312).ToString("N0");
                InstalledHeroSub.Text = "مثبّت " + countStr + " نص · الإصدار " + installedVer + " · اضغط «تشغيل اللعبة» للعب.";
                StepsCounterText.Text = updateAvailable ? "2/3 خطوات مكتملة" : "3/3 خطوات مكتملة";
                InstallButton.Content = updateAvailable ? "❖  تحديث المود  ❖" : "❖  إعادة التثبيت  ❖";
                Step3Title.Text = updateAvailable ? "تحديث مود التعريب العربي" : "مود التعريب مثبّت ومحدّث";
            }
            else
            {
                ModBadgeText.Text = "غير مثبّت";
                InstalledBanner.Visibility = Visibility.Collapsed;
                StepsCounterText.Text = "2/3 خطوات جاهزة";
                InstallButton.Content = "❖  تثبيت التعريب  ❖";
                Step3Title.Text = "تثبيت مود التعريب العربي";
            }
        }

        private async Task RefreshStatusAsync()
        {
            SetBusy(true);
            try
            {
                Log("جارٍ فحص التحديثات من GitHub...");
                string raw = await Http.GetStringAsync(ManifestUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                _manifest = JsonHelper.Deserialize<ManifestData>(raw);

                if (_manifest?.translation != null)
                {
                    var tr = _manifest.translation;
                    TopVersionPill.Text = "الإصدار v" + AppVersion + " · تعريب " + tr.version;
                    NavStatsText.Text = "تعريب للعبة " + tr.game_version + " · " + tr.string_count.ToString("N0") + " نص مترجم";
                    HelpVersionInfo.Text = "إصدار الأداة: v" + AppVersion + "  |  إصدار التعريب: " + tr.version + "  |  للعبة: " + tr.game_version;
                    Step3Detail.Text = tr.notes ?? "يحمّل أحدث حزمة تعريب من GitHub ويفحص بصمة SHA-256.";

                    bool appOutdated = _manifest.app != null && !string.IsNullOrWhiteSpace(_manifest.app.version) && _manifest.app.version != AppVersion;
                    StatusPillText.Text = appOutdated ? "يتوفر إصدار أحدث للأداة (v" + _manifest.app.version + ")" : "الأداة والتعريب محدّثان لآخر إصدار";
                    StatusPillNote.Text = "التعريب " + tr.version + " جاهز من مستودع GitHub.";
                    Log("تم جلب manifest.json بنجاح: " + tr.version);
                }
            }
            catch (Exception ex)
            {
                StatusPillText.Text = "تعذّر الاتصال بـ GitHub";
                StatusPillNote.Text = "تحقق من الإنترنت ثم اضغط «فحص التحديثات».";
                Log("خطأ في جلب manifest.json: " + ex.Message);
            }
            finally
            {
                if (IsValidGameRoot(_gameRoot)) SetGameRoot(_gameRoot);
                else UpdateLocalInstallStatus();
                SetBusy(false);
            }
        }

        private static bool IsGameRunning()
        {
            return Process.GetProcessesByName("SilverPalaceClient-Win64-Shipping").Length > 0;
        }

        private async void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (!IsValidGameRoot(_gameRoot))
            {
                MessageBox.Show("يرجى اختيار مجلد اللعبة أولاً.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (IsGameRunning())
            {
                MessageBox.Show("اللعبة تعمل حالياً! يرجى إغلاق Silver Palace أولاً ثم المحاولة مجدداً.", "اللعبة قيد التشغيل", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (_manifest?.translation?.files == null || _manifest.translation.files.Count == 0)
            {
                await RefreshStatusAsync();
                if (_manifest?.translation?.files == null || _manifest.translation.files.Count == 0)
                {
                    MessageBox.Show("تعذّر العثور على ملفات التعريب في manifest.json.", "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }
            }

            SetBusy(true);
            ProgressRow.Visibility = Visibility.Visible;
            SetProgress(0);
            string tempDir = Path.Combine(Path.GetTempPath(), "SilverPalaceArabicTools_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);

            try
            {
                var files = _manifest.translation.files;
                var installedPaths = new List<string>();
                int total = files.Count;

                for (int i = 0; i < total; i++)
                {
                    var f = files[i];
                    Log("جارٍ تحميل " + f.name + " ...");
                    string tmpFile = Path.Combine(tempDir, f.name);

                    using (var resp = await Http.GetAsync(f.url, HttpCompletionOption.ResponseHeadersRead))
                    {
                        resp.EnsureSuccessStatusCode();
                        long? len = resp.Content.Headers.ContentLength;
                        using (var stream = await resp.Content.ReadAsStreamAsync())
                        using (var fs = new FileStream(tmpFile, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                        {
                            var buffer = new byte[81920];
                            long totalRead = 0;
                            int read;
                            while ((read = await stream.ReadAsync(buffer, 0, buffer.Length)) > 0)
                            {
                                await fs.WriteAsync(buffer, 0, read);
                                totalRead += read;
                                if (len.HasValue && len.Value > 0)
                                    SetProgress(((i + (double)totalRead / len.Value) / total) * 100.0);
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(f.sha256))
                    {
                        string actual = ComputeSha256(tmpFile);
                        if (!string.Equals(actual, f.sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                            throw new Exception("بصمة SHA-256 غير مطابقة للملف " + f.name + "!");
                        Log("تم التحقق من سلامة الملف " + f.name + " (SHA-256 مطابق).");
                    }

                    string dest = Path.Combine(_gameRoot, f.target_rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    File.Copy(tmpFile, dest, true);
                    installedPaths.Add(f.target_rel);
                    Log("تم تثبيت: " + f.target_rel);

                    if ((MirrorPaksCheck.IsChecked == true) && !string.IsNullOrWhiteSpace(f.mirror_rel))
                    {
                        string mirror = Path.Combine(_gameRoot, f.mirror_rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(mirror));
                        File.Copy(tmpFile, mirror, true);
                        installedPaths.Add(f.mirror_rel);
                    }
                }

                var receipt = new InstallReceipt
                {
                    version = _manifest.translation.version,
                    game_version = _manifest.translation.game_version,
                    installed_at = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                    files = installedPaths
                };
                File.WriteAllText(Path.Combine(_gameRoot, ReceiptRel), JsonHelper.Serialize(receipt), Encoding.UTF8);

                SetProgress(100);
                Log("اكتمل تثبيت التعريب العربي بنجاح!");
                MessageBox.Show("تم تثبيت التعريب العربي بنجاح!\nاستمتعي بلعبة Silver Palace باللغة العربية.", "اكتمل التثبيت", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("فشل التثبيت: " + ex.Message);
                MessageBox.Show("حدث خطأ أثناء التثبيت:\n" + ex.Message, "خطأ", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
                ProgressRow.Visibility = Visibility.Collapsed;
                UpdateLocalInstallStatus();
                SetBusy(false);
            }
        }

        private void UninstallButton_Click(object sender, RoutedEventArgs e)
        {
            if (!IsValidGameRoot(_gameRoot)) return;
            if (IsGameRunning())
            {
                MessageBox.Show("يرجى إغلاق اللعبة أولاً قبل إزالة التعريب.", "اللعبة قيد التشغيل", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (MessageBox.Show("هل أنت متأكدة من إزالة التعريب العربي وإرجاع اللعبة للملفات الأصلية؟", "تأكيد الإزالة", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            var toRemove = new List<string>
            {
                @"SilverPalace\Binaries\Win64\xinput1_4.dll",
                @"SilverPalace\Binaries\Win64\pakchunk99999-ViMod-WindowsClient_99_P.pak",
                @"SilverPalace\Content\Paks\pakchunk9999-ArMod-WindowsClient_99_P.pak",
                @"SilverPalace\.vi_mod_installed.json",
                ReceiptRel
            };
            int removed = 0;
            foreach (var rel in toRemove.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string full = Path.Combine(_gameRoot, rel);
                if (File.Exists(full)) { File.Delete(full); removed++; Log("تم حذف: " + rel); }
            }
            UpdateLocalInstallStatus();
            MessageBox.Show("تمت إزالة التعريب العربي (" + removed + " ملف) وإرجاع اللعبة لوضعها الأصلي.", "تمت الإزالة", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void LaunchButton_Click(object sender, RoutedEventArgs e)
        {
            if (!IsValidGameRoot(_gameRoot)) return;
            try
            {
                string exe = Path.Combine(_gameRoot, GameExeRel);
                Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
                Log("تم تشغيل اللعبة...");
            }
            catch (Exception ex) { Log("تعذّر تشغيل اللعبة: " + ex.Message); }
        }

        private void LaunchOcrBtn_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_ocrBatPath) || !File.Exists(_ocrBatPath)) return;
            try
            {
                Process.Start(new ProcessStartInfo { FileName = _ocrBatPath, WorkingDirectory = Path.GetDirectoryName(_ocrBatPath), UseShellExecute = true });
                Log("تم تشغيل الترجمة العائمة (OCR).");
            }
            catch (Exception ex) { Log("تعذّر تشغيل الترجمة العائمة: " + ex.Message); }
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "اختر مجلد لعبة Silver Palace (الذي يحتوي على مجلد SilverPalace)";
                if (!string.IsNullOrEmpty(_gameRoot) && Directory.Exists(_gameRoot)) dlg.SelectedPath = _gameRoot;
                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string sel = dlg.SelectedPath;
                    if (!IsValidGameRoot(sel))
                    {
                        string parent = Path.GetDirectoryName(sel);
                        if (!string.IsNullOrEmpty(parent) && IsValidGameRoot(parent)) sel = parent;
                    }
                    SetGameRoot(sel);
                }
            }
        }

        private void TabMainBtn_Click(object sender, RoutedEventArgs e) => SelectNavTab(0);
        private void TabCustomizeBtn_Click(object sender, RoutedEventArgs e) => SelectNavTab(1);
        private void TabHelpBtn_Click(object sender, RoutedEventArgs e) => SelectNavTab(2);
        private void CardMod_Click(object sender, MouseButtonEventArgs e) => SelectModeCard(0);
        private void CardOcr_Click(object sender, MouseButtonEventArgs e) => SelectModeCard(1);
        private async void RefreshButton_Click(object sender, RoutedEventArgs e) => await RefreshStatusAsync();
        private void ThemeButton_Click(object sender, RoutedEventArgs e) { _themeMode = (_themeMode + 1) % 3; ApplyTheme(); }
        private void GitHubButton_Click(object sender, RoutedEventArgs e) => OpenUrl(RepoUrl);
        private void ReleasesButton_Click(object sender, RoutedEventArgs e) => OpenUrl(ReleasesUrl);
        private void OpenGameFolder_Click(object sender, RoutedEventArgs e) { if (Directory.Exists(_gameRoot)) OpenUrl(_gameRoot); }
        private void OpenWin64_Click(object sender, RoutedEventArgs e)
        {
            string p = Path.Combine(_gameRoot, @"SilverPalace\Binaries\Win64");
            if (Directory.Exists(p)) OpenUrl(p);
        }

        private static void OpenUrl(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); } catch { }
        }

        private void SetBusy(bool busy) { _isBusy = busy; UpdateButtonStates(); }

        private void UpdateButtonStates()
        {
            bool valid = IsValidGameRoot(_gameRoot);
            InstallButton.IsEnabled = !_isBusy && valid;
            UninstallButton.IsEnabled = !_isBusy && valid;
            LaunchButton.IsEnabled = !_isBusy && valid;
            BrowseButton.IsEnabled = !_isBusy;
            RefreshButton.IsEnabled = !_isBusy;
        }

        private void SetProgress(double pct)
        {
            Dispatcher.Invoke(() =>
            {
                double clamped = Math.Max(0, Math.Min(100, pct));
                MainProgress.Value = clamped;
                ProgressLabel.Text = ((int)Math.Round(clamped)) + "%";
            });
        }

        private void Log(string msg)
        {
            Dispatcher.Invoke(() =>
            {
                LogBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine);
                LogBox.ScrollToEnd();
            });
        }

        private static string ComputeSha256(string filePath)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(filePath))
            {
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    public class ManifestData
    {
        public int schema_version { get; set; }
        public string generated_at_utc { get; set; }
        public AppMeta app { get; set; }
        public TranslationMeta translation { get; set; }
    }

    public class AppMeta
    {
        public string version { get; set; }
        public string notes { get; set; }
        public string url { get; set; }
        public string sha256 { get; set; }
    }

    public class TranslationMeta
    {
        public string version { get; set; }
        public string game_version { get; set; }
        public int string_count { get; set; }
        public int total_rows { get; set; }
        public string notes { get; set; }
        public List<ManifestFile> files { get; set; }
    }

    public class ManifestFile
    {
        public string name { get; set; }
        public string target_rel { get; set; }
        public string mirror_rel { get; set; }
        public string url { get; set; }
        public string sha256 { get; set; }
    }

    public class InstallReceipt
    {
        public string version { get; set; }
        public string game_version { get; set; }
        public string installed_at { get; set; }
        public List<string> files { get; set; }
    }

    public static class JsonHelper
    {
        public static T Deserialize<T>(string json)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return (T)ser.ReadObject(ms);
        }

        public static string Serialize<T>(T obj)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                ser.WriteObject(ms, obj);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }
}
