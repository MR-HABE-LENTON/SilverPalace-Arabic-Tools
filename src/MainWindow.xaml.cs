using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace SilverPalaceArabicTools
{
    public partial class MainWindow : Window
    {
        private const string AppVersion = "1.0.0";
        private const string RepoUrl = "https://github.com/MR-HABE-LENTON/SilverPalace-Arabic-Tools";
        private const string ManifestUrl = "https://raw.githubusercontent.com/MR-HABE-LENTON/SilverPalace-Arabic-Tools/main/manifest.json";
        private const string GameExeRel = @"SilverPalace\Binaries\Win64\SilverPalaceClient-Win64-Shipping.exe";
        private const string ReceiptRel = @"SilverPalace\.ar_mod_installed.json";

        private static readonly HttpClient Http = CreateHttpClient();
        

        private string _gameRoot = "";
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
            Log("مرحباً بك في أداة تعريب Silver Palace العربية (v" + AppVersion + ").");
            AutoDetectGamePath();
            await RefreshStatusAsync();
        }

        private void ApplyTheme()
        {
            bool useDark;
            if (_themeMode == 1) useDark = true;
            else if (_themeMode == 2) useDark = false;
            else useDark = IsWindowsDarkMode();

            ThemeButton.Content = _themeMode == 0 ? "المظهر: تلقائي" : (_themeMode == 1 ? "المظهر: داكن" : "المظهر: فاتح");

            var res = Application.Current.Resources;
            if (useDark)
            {
                res["BgBrush"] = new SolidColorBrush(Color.FromRgb(0x11, 0x13, 0x18));
                res["CardBrush"] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x27));
                res["CardBorderBrush"] = new SolidColorBrush(Color.FromRgb(0x2B, 0x31, 0x40));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(0xF3, 0xF5, 0xF9));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0x9B, 0xA4, 0xB5));
                res["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(0x13, 0x16, 0x1D));
            }
            else
            {
                res["BgBrush"] = new SolidColorBrush(Color.FromRgb(0xF4, 0xF6, 0xFA));
                res["CardBrush"] = new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF));
                res["CardBorderBrush"] = new SolidColorBrush(Color.FromRgb(0xDC, 0xE1, 0xEB));
                res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(0x18, 0x1C, 0x24));
                res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0x5B, 0x64, 0x75));
                res["InputBgBrush"] = new SolidColorBrush(Color.FromRgb(0xF0, 0xF2, 0xF7));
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
                if (IsValidGameRoot(path))
                {
                    SetGameRoot(path);
                    return;
                }
            }

            SetGameRoot("");
        }

        private bool IsValidGameRoot(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            return File.Exists(Path.Combine(path, GameExeRel));
        }

        private void SetGameRoot(string path)
        {
            _gameRoot = path ?? "";
            GamePathBox.Text = string.IsNullOrEmpty(_gameRoot) ? "لم يتم تحديد مجلد اللعبة بعد" : _gameRoot;

            if (IsValidGameRoot(_gameRoot))
            {
                PathStatusText.Text = "تم العثور على ملفات اللعبة بنجاح.";
                PathStatusText.Foreground = (Brush)Application.Current.Resources["SuccessBrush"];
            }
            else
            {
                PathStatusText.Text = "يرجى اختيار مجلد اللعبة الذي يحتوي على مجلد SilverPalace.";
                PathStatusText.Foreground = (Brush)Application.Current.Resources["DangerBrush"];
            }

            UpdateLocalInstallStatus();
            UpdateButtonStates();
        }

        private void UpdateLocalInstallStatus()
        {
            if (!IsValidGameRoot(_gameRoot))
            {
                InstalledStatusText.Text = "غير محدد";
                InstalledDetailText.Text = "اختر مجلد اللعبة أولاً لفحص حالة التعريب.";
                return;
            }

            string receiptPath = Path.Combine(_gameRoot, ReceiptRel);
            string dllPath = Path.Combine(_gameRoot, @"SilverPalace\Binaries\Win64\xinput1_4.dll");
            string pakPath = Path.Combine(_gameRoot, @"SilverPalace\Binaries\Win64\pakchunk99999-ViMod-WindowsClient_99_P.pak");

            if (File.Exists(dllPath) && File.Exists(pakPath))
            {
                if (File.Exists(receiptPath))
                {
                    try
                    {
                        var rec = JsonHelper.Deserialize<InstallReceipt>(File.ReadAllText(receiptPath, Encoding.UTF8));
                        InstalledStatusText.Text = "التعريب مثبّت (" + (rec.version ?? "غير معروف") + ")";
                        InstalledDetailText.Text = "تاريخ التثبيت: " + (rec.installed_at ?? "—");
                        if (_manifest?.translation != null && rec.version != _manifest.translation.version)
                        {
                            InstalledDetailText.Text += "\nيتوفر تحديث جديد على GitHub!";
                            InstallButton.Content = "تحديث التعريب العربي";
                        }
                        else
                        {
                            InstallButton.Content = "إعادة تثبيت التعريب";
                        }
                        return;
                    }
                    catch { }
                }

                InstalledStatusText.Text = "التعريب مثبّت (تثبيت يدوي)";
                InstalledDetailText.Text = "ملفات التعريب موجودة في Win64.";
                InstallButton.Content = "تحديث التعريب العربي";
            }
            else
            {
                InstalledStatusText.Text = "غير مثبّت";
                InstalledDetailText.Text = "اللعبة حالياً على الملفات الأصلية.";
                InstallButton.Content = "تثبيت التعريب العربي";
            }
        }

        private async Task RefreshStatusAsync()
        {
            SetBusy(true);
            try
            {
                Log("جارٍ جلب أحدث بيانات التعريب من GitHub...");
                string url = ManifestUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string raw = await Http.GetStringAsync(url);
                _manifest = JsonHelper.Deserialize<ManifestData>(raw);

                if (_manifest?.translation != null)
                {
                    var tr = _manifest.translation;
                    RemoteVersionText.Text = tr.version + "  (للعبة " + tr.game_version + ")";
                    string countInfo = tr.string_count > 0 ? "النصوص المترجمة: " + tr.string_count.ToString("N0") + " — " : "";
                    RemoteNotesText.Text = countInfo + (tr.notes ?? "");
                    Log("تم تحديث البيانات بنجاح: إصدار التعريب " + tr.version + ".");
                }

                if (_manifest?.app != null && !string.IsNullOrWhiteSpace(_manifest.app.version) && _manifest.app.version != AppVersion)
                {
                    SubtitleText.Text = "يتوفر إصدار أحدث من الأداة: v" + _manifest.app.version + " على GitHub!";
                    Log("تنبيه: يتوفر إصدار جديد من الأداة (v" + _manifest.app.version + ") على صفحة GitHub.");
                }
            }
            catch (Exception ex)
            {
                RemoteVersionText.Text = "تعذّر الاتصال بـ GitHub";
                RemoteNotesText.Text = "تحقق من اتصال الإنترنت ثم اضغط «تحديث الحالة».";
                Log("خطأ أثناء جلب manifest.json: " + ex.Message);
            }
            finally
            {
                UpdateLocalInstallStatus();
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
                MessageBox.Show("يرجى اختيار مجلد اللعبة الصحيح أولاً.", "تنبيه", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                        long? contentLength = resp.Content.Headers.ContentLength;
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
                                if (contentLength.HasValue && contentLength.Value > 0)
                                {
                                    double filePct = (double)totalRead / contentLength.Value;
                                    double overall = ((i + filePct) / total) * 100.0;
                                    SetProgress(overall);
                                }
                            }
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(f.sha256))
                    {
                        string actualHash = ComputeSha256(tmpFile);
                        if (!string.Equals(actualHash, f.sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                        {
                            throw new Exception("فشل التحقق من بصمة SHA-256 للملف " + f.name + "!");
                        }
                        Log("تم التحقق من سلامة الملف " + f.name + " (SHA-256 مطابق).");
                    }

                    string destPath = Path.Combine(_gameRoot, f.target_rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                    File.Copy(tmpFile, destPath, true);
                    installedPaths.Add(f.target_rel);
                    Log("تم تثبيت: " + f.target_rel);

                    if (!string.IsNullOrWhiteSpace(f.mirror_rel))
                    {
                        string mirrorPath = Path.Combine(_gameRoot, f.mirror_rel);
                        Directory.CreateDirectory(Path.GetDirectoryName(mirrorPath));
                        File.Copy(tmpFile, mirrorPath, true);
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
                string receiptPath = Path.Combine(_gameRoot, ReceiptRel);
                File.WriteAllText(receiptPath, JsonHelper.Serialize(receipt), Encoding.UTF8);

                SetProgress(100);
                Log("اكتمل تثبيت التعريب العربي بنجاح! يمكنك تشغيل اللعبة الآن.");
                MessageBox.Show("تم تثبيت التعريب العربي بنجاح!\nاستمتع بلعبة Silver Palace باللغة العربية.", "اكتمل التثبيت", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("فشل التثبيت: " + ex.Message);
                MessageBox.Show("حدث خطأ أثناء التثبيت:\n" + ex.Message, "خطأ في التثبيت", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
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

            var confirm = MessageBox.Show("هل أنت متأكد من رغبتك في إزالة ملفات التعريب العربي وإرجاع اللعبة للوضع الأصلي؟",
                "تأكيد الإزالة", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            var toRemove = new List<string>
            {
                @"SilverPalace\Binaries\Win64\xinput1_4.dll",
                @"SilverPalace\Binaries\Win64\pakchunk99999-ViMod-WindowsClient_99_P.pak",
                @"SilverPalace\Content\Paks\pakchunk9999-ArMod-WindowsClient_99_P.pak",
                ReceiptRel
            };

            string receiptPath = Path.Combine(_gameRoot, ReceiptRel);
            if (File.Exists(receiptPath))
            {
                try
                {
                    var rec = JsonHelper.Deserialize<InstallReceipt>(File.ReadAllText(receiptPath, Encoding.UTF8));
                    if (rec?.files != null) toRemove.AddRange(rec.files);
                }
                catch { }
            }

            int removed = 0;
            foreach (var rel in toRemove.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                string full = Path.Combine(_gameRoot, rel);
                if (File.Exists(full))
                {
                    File.Delete(full);
                    removed++;
                    Log("تم حذف: " + rel);
                }
            }

            UpdateLocalInstallStatus();
            Log("تمت إزالة التعريب بنجاح (" + removed + " ملف).");
            MessageBox.Show("تمت إزالة التعريب العربي وإرجاع اللعبة إلى ملفاتها الأصلية.", "تمت الإزالة", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void LaunchButton_Click(object sender, RoutedEventArgs e)
        {
            if (!IsValidGameRoot(_gameRoot)) return;
            try
            {
                string exe = Path.Combine(_gameRoot, GameExeRel);
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = true
                });
                Log("تم تشغيل اللعبة...");
            }
            catch (Exception ex)
            {
                Log("تعذّر تشغيل اللعبة: " + ex.Message);
            }
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
            {
                dlg.Description = "اختر مجلد لعبة Silver Palace (الذي يحتوي على مجلد SilverPalace)";
                if (!string.IsNullOrEmpty(_gameRoot) && Directory.Exists(_gameRoot))
                    dlg.SelectedPath = _gameRoot;

                if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                {
                    string selected = dlg.SelectedPath;
                    if (!IsValidGameRoot(selected))
                    {
                        string parent = Path.GetDirectoryName(selected);
                        if (!string.IsNullOrEmpty(parent) && IsValidGameRoot(parent))
                            selected = parent;
                    }
                    SetGameRoot(selected);
                }
            }
        }

        private async void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            await RefreshStatusAsync();
        }

        private void ThemeButton_Click(object sender, RoutedEventArgs e)
        {
            _themeMode = (_themeMode + 1) % 3;
            ApplyTheme();
        }

        private void GitHubButton_Click(object sender, RoutedEventArgs e)
        {
            try { Process.Start(new ProcessStartInfo(RepoUrl) { UseShellExecute = true }); } catch { }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            UpdateButtonStates();
        }

        private void UpdateButtonStates()
        {
            bool valid = IsValidGameRoot(_gameRoot);
            InstallButton.IsEnabled = !_isBusy && valid;
            UninstallButton.IsEnabled = !_isBusy && valid;
            LaunchButton.IsEnabled = !_isBusy && valid;
            BrowseButton.IsEnabled = !_isBusy;
            RefreshButton.IsEnabled = !_isBusy;
        }

        private void SetProgress(double percent)
        {
            Dispatcher.Invoke(() =>
            {
                double clamped = Math.Max(0, Math.Min(100, percent));
                MainProgress.Value = clamped;
                ProgressLabel.Text = ((int)Math.Round(clamped)) + "%";
            });
        }

        private void Log(string message)
        {
            Dispatcher.Invoke(() =>
            {
                string line = "[" + DateTime.Now.ToString("HH:mm:ss") + "] " + message + Environment.NewLine;
                LogBox.AppendText(line);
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
            {
                return (T)ser.ReadObject(ms);
            }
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
