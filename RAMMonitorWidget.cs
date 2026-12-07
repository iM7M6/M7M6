using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("RAM Monitor Widget")]
[assembly: AssemblyProduct("RAMMonitorWidget")]
[assembly: AssemblyCompany("iM7M6")]
[assembly: AssemblyCopyright("Copyright © 2026 iM7M6")]
[assembly: AssemblyVersion("2.6.0.0")]

namespace RAMMonitorWidget
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                int currentId = Process.GetCurrentProcess().Id;
                foreach (Process p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.Id != currentId && p.ProcessName.StartsWith("RAMMonitorWidget", StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                        }
                    }
                    catch { }
                }
            }
            catch { }

            bool forceTutorial = args != null && args.Any(a => string.Equals(a, "--tutorial", StringComparison.OrdinalIgnoreCase));
            string showcaseDir = null;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "--showcase", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                    {
                        showcaseDir = args[i + 1];
                    }
                }
            }

            Application app = new Application();
            string crashLog = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RAMMonitorWidget", "crash.txt");
            app.DispatcherUnhandledException += (s, e) =>
            {
                try { File.AppendAllText(crashLog, DateTime.Now + "\r\n" + e.Exception + "\r\n\r\n"); } catch { }
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                try { File.AppendAllText(crashLog, DateTime.Now + " [domain]\r\n" + e.ExceptionObject + "\r\n\r\n"); } catch { }
            };
            WidgetWindow win = new WidgetWindow(forceTutorial, showcaseDir);
            app.Run(win);
        }
    }

    public class WidgetWindow : Window
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string szTypeName;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint processAccess, bool bInheritHandle, int processId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);

        [DllImport("psapi.dll")]
        private static extern int EmptyWorkingSet(IntPtr hwProc);

        [DllImport("gdi32.dll", SetLastError = true)]
        private static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")]
        private static extern int NvmlInit();

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
        private static extern int NvmlDeviceGetHandleByIndex(uint index, out IntPtr device);

        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")]
        private static extern int NvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);

        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;
        private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
        private const uint WM_GETICON = 0x007F;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const int GCLP_HICON = -14;
        private const int GCLP_HICONSM = -34;

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int VK_MENU = 0x12; // Alt key
        private const int VK_LBUTTON = 0x01;
        private const int VK_RBUTTON = 0x02;
        private const int MaxProcessRows = 8;
        private const int MaxDriveRows = 6;
        private const int MaxWatchPickerApps = 25;
        private const int MaxWatchedApps = 3;

        private bool isClickThrough = false;
        private bool isUnlockedByAlt = false;
        private DateTime unlockExpireTime = DateTime.MinValue;
        private bool transparentBackground = true;
        private bool tutorialSeen = false;
        private bool isExpanded = false;
        private bool showTemps = true;
        private bool showDiskSpace = false;
        private int activeDriveCount = 0;
        private bool isArabic = false;
        private bool suppressSave = false;
        private bool showcaseRunning = false;

        // Horizontal Bar (Game / Side) Mode
        private bool barMode = false;
        private double normLeft = 215, normTop = 38;
        private double barLeft = 20, barTop = 14;
        private Border barHost;
        private StackPanel barPanel;
        private StackPanel barBtnPanel;
        private TextBlock barRamValue, barRamGbValue, barCpuValue, barGpuValue;
        private BlurEffect barBlur;
        private TextBlock lblBarMode;
        private Border swBarTrack;
        private Ellipse swBarKnob;
        private DateTime barActivity = DateTime.UtcNow;
        private double barTargetOpacity = -1;
        private const double BarFontSize = 20;
        private const double BarIdleSeconds = 4.0;
        private const double BarIdleOpacity = 0.55;
        private const double BarIdleBlur = 1.6;

        // Optional user-selected apps to watch/pin (empty by default for fresh/GitHub installs)
        private HashSet<string> watchedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private Grid mainGrid;
        private Border altTutorialOverlay;
        private TextBlock holdAltSubText;
        private Border settingsOverlay;
        private TextBlock settingsTitleText;
        private TextBlock settingsLangBtnText;
        private TextBlock lblExpandTop8;
        private TextBlock lblShowTemps;
        private TextBlock lblTransparent;
        private TextBlock lblShowDisk;
        private TextBlock lblStartup;
        private TextBlock lblOpenWatchBtn;
        private TextBlock lblShowTutBtn;

        private Border swExpandTrack;
        private Ellipse swExpandKnob;
        private Border swTempsTrack;
        private Ellipse swTempsKnob;
        private Border swTransparentTrack;
        private Ellipse swTransparentKnob;
        private Border swDiskTrack;
        private Ellipse swDiskKnob;
        private Border swStartupTrack;
        private Ellipse swStartupKnob;

        private Border watchOverlay;
        private TextBlock watchTitleText;
        private TextBlock watchLangBtnText;
        private TextBlock clearWatchPillText;
        private ScrollViewer watchScroll;
        private StackPanel watchListStack;
        private TextBlock watchFooterHint;
        private Border clearWatchPill;

        private StackPanel headerBtnPanel;
        private Button watchBtn;
        private System.Windows.Shapes.Path watchHeaderIconOutline;
        private Ellipse watchHeaderIconPupil;
        private Button expandBtn;
        private Button menuBtn;
        private Button closeBtn;
        private Border outerBorder;

        private bool nvmlReady = false;
        private IntPtr nvmlDevice = IntPtr.Zero;
        private int lconnectPort = 11021;
        private bool lconnectServiceRunning = false;
        private PerformanceCounter cpuThermalCounter = null;
        private bool thermalCounterChecked = false;

        private TextBlock ramPercentText;
        private TextBlock ramDetailText;
        private Grid tempRowGrid;
        private TextBlock cpuTempText;
        private TextBlock gpuTempText;

        private StackPanel diskSection;
        private StackPanel diskRowsPanel;
        private Border topAppsSpacer;
        private Grid[] driveRows = new Grid[MaxDriveRows];
        private TextBlock[] driveNameTexts = new TextBlock[MaxDriveRows];
        private TextBlock[] driveFreeTexts = new TextBlock[MaxDriveRows];
        private TextBlock[] drivePctTexts = new TextBlock[MaxDriveRows];

        private Grid[] appRows = new Grid[MaxProcessRows];
        private System.Windows.Controls.Image[] appIcons = new System.Windows.Controls.Image[MaxProcessRows];
        private Ellipse[] appWatchDots = new Ellipse[MaxProcessRows];
        private TextBlock[] appNames = new TextBlock[MaxProcessRows];
        private TextBlock[] appMemTexts = new TextBlock[MaxProcessRows];

        private Dictionary<string, ImageSource> iconCache = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, string> procPathCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private Dictionary<string, bool> windowsBgBinaryCache = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private ImageSource defaultIcon;
        private ImageSource nativeExeShellIcon;
        private int tickCount = 0;
        private int currentSessionId = 1;
        private ulong lastTotalPhysBytes = 1;
        private string windowsFolderPrefix;
        private string cfgDir;
        private string settingsPath;
        private string pendingShowcaseDir;

        private const double CompactWidth = 165;
        private const double CompactHeight = 135;
        private const double ExpandedHeight = 231;
        private const double TempRowHeightStep = 17.0;
        private const double DriveRowHeightStep = 16.5;
        private const double DiskSectionExtraPad = 6.0;
        private const double SettingsWidth = 216;
        private const double SettingsHeight = 300;
        private const double WatchPickerWidth = 236;
        private const double WatchPickerHeight = 278;
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegName = "RAMMonitorWidget";

        public WidgetWindow(bool forceTutorial, string cliShowcaseDir)
        {
            try { currentSessionId = Process.GetCurrentProcess().SessionId; } catch { currentSessionId = 1; }
            windowsFolderPrefix = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (string.IsNullOrEmpty(windowsFolderPrefix)) windowsFolderPrefix = @"C:\Windows";

            // Auto-detect OS language by default (Arabic for 'ar', English for everything else)
            try
            {
                string iso = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                isArabic = string.Equals(iso, "ar", StringComparison.OrdinalIgnoreCase);
            }
            catch { isArabic = false; }

            this.Title = "RAM Monitor Widget";
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    using (System.Drawing.Icon assocIcon = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                    {
                        if (assocIcon != null)
                        {
                            ImageSource winIcon = Imaging.CreateBitmapSourceFromHIcon(
                                assocIcon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            winIcon.Freeze();
                            this.Icon = winIcon;
                        }
                    }
                }
            }
            catch { }
            this.Width = CompactWidth;
            this.Height = CompactHeight;
            this.WindowStyle = WindowStyle.None;
            this.AllowsTransparency = true;
            this.Background = System.Windows.Media.Brushes.Transparent;
            this.Topmost = true;
            this.ShowInTaskbar = false;
            this.ResizeMode = ResizeMode.NoResize;
            this.Left = 215;
            this.Top = 38;

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            cfgDir = System.IO.Path.Combine(appData, "RAMMonitorWidget");
            try { Directory.CreateDirectory(cfgDir); } catch { }
            settingsPath = System.IO.Path.Combine(cfgDir, "settings.ini");
            pendingShowcaseDir = cliShowcaseDir;

            string reqFile = System.IO.Path.Combine(cfgDir, "capture_request.txt");
            if (string.IsNullOrEmpty(pendingShowcaseDir) && File.Exists(reqFile))
            {
                try
                {
                    pendingShowcaseDir = File.ReadAllText(reqFile).Trim();
                    File.Delete(reqFile);
                }
                catch { }
            }

            LoadSettings();
            this.Left = barMode ? barLeft : normLeft;
            this.Top = barMode ? barTop : normTop;
            if (forceTutorial)
            {
                tutorialSeen = false;
            }

            CreateDefaultIcon();
            InitNativeExeShellIcon();
            InitNvml();
            DetectLConnectPort();
            BuildUI();
            if (tempRowGrid != null)
            {
                tempRowGrid.Visibility = showTemps ? Visibility.Visible : Visibility.Collapsed;
            }
            if (showDiskSpace)
            {
                UpdateDiskDrives();
            }
            RestoreNormalDimensions();
            ApplyLanguageStrings();
            UpdateWatchButtonVisual();
            ApplyBackgroundMode();
            ApplyTutorialVisualState();

            this.SourceInitialized += (s, e) =>
            {
                ForceVisible();
                SetClickThrough(true);
            };
            this.Loaded += (s, e) =>
            {
                ForceVisible();
                SetClickThrough(true);
                UpdateStats();
                if (!string.IsNullOrEmpty(pendingShowcaseDir))
                {
                    StartMediaShowcase(pendingShowcaseDir);
                }
            };
            this.LocationChanged += (s, e) =>
            {
                if (!suppressSave) SaveSettings();
            };

            DispatcherTimer timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1.5);
            timer.Tick += (s, e) => UpdateStats();
            timer.Start();

            DispatcherTimer keyTimer = new DispatcherTimer();
            keyTimer.Interval = TimeSpan.FromMilliseconds(90);
            keyTimer.Tick += (s, e) => CheckAltKeyForInteraction();
            keyTimer.Start();
        }

        private void LoadSettings()
        {
            try
            {
                if (!File.Exists(settingsPath)) return;
                bool hasV2 = false;
                foreach (string line in File.ReadAllLines(settingsPath))
                {
                    int eqIdx = line.IndexOf('=');
                    if (eqIdx <= 0) continue;
                    string k = line.Substring(0, eqIdx).Trim();
                    string v = line.Substring(eqIdx + 1).Trim();
                    double d;
                    bool b;
                    if (k == "Left" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) normLeft = d;
                    else if (k == "Top" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) normTop = d;
                    else if (k == "BarLeft" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) barLeft = d;
                    else if (k == "BarTop" && double.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out d)) barTop = d;
                    else if (k == "BarMode" && bool.TryParse(v, out b)) barMode = b;
                    else if (k == "TransparentBackground" && bool.TryParse(v, out b)) transparentBackground = b;
                    else if (k == "TutorialSeen" && bool.TryParse(v, out b)) tutorialSeen = b;
                    else if (k == "ExpandedTop8" && bool.TryParse(v, out b)) isExpanded = b;
                    else if (k == "ShowTemps" && bool.TryParse(v, out b)) showTemps = b;
                    else if (k == "ShowDiskSpace" && bool.TryParse(v, out b)) showDiskSpace = b;
                    else if (k == "Language")
                    {
                        if (string.Equals(v, "ar", StringComparison.OrdinalIgnoreCase)) isArabic = true;
                        else if (string.Equals(v, "en", StringComparison.OrdinalIgnoreCase)) isArabic = false;
                    }
                    else if (k == "WatchedApps" || k == "WatchedApp")
                    {
                        watchedApps.Clear();
                        if (!string.IsNullOrEmpty(v))
                        {
                            string[] parts = v.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                            foreach (string part in parts)
                            {
                                string app = part.Trim();
                                if (app.Length > 0 && watchedApps.Count < MaxWatchedApps)
                                {
                                    watchedApps.Add(app);
                                }
                            }
                        }
                    }
                    else if (k == "Version" && v.StartsWith("2", StringComparison.Ordinal)) hasV2 = true;
                }
                if (!hasV2) tutorialSeen = false;
            }
            catch { }
        }

        private void SaveSettings()
        {
            if (suppressSave || showcaseRunning) return;
            try
            {
                StringBuilder sb = new StringBuilder();
                if (barMode) { barLeft = this.Left; barTop = this.Top; }
                else { normLeft = this.Left; normTop = this.Top; }
                sb.AppendLine("Version=2.6");
                sb.AppendLine("Left=" + normLeft.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Top=" + normTop.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("BarMode=" + barMode);
                sb.AppendLine("BarLeft=" + barLeft.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("BarTop=" + barTop.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("TransparentBackground=" + transparentBackground);
                sb.AppendLine("TutorialSeen=" + tutorialSeen);
                sb.AppendLine("ExpandedTop8=" + isExpanded);
                sb.AppendLine("ShowTemps=" + showTemps);
                sb.AppendLine("ShowDiskSpace=" + showDiskSpace);
                sb.AppendLine("Language=" + (isArabic ? "ar" : "en"));
                sb.AppendLine("WatchedApps=" + string.Join(",", watchedApps.ToArray()));
                File.WriteAllText(settingsPath, sb.ToString());
            }
            catch { }
        }

        private void ToggleLanguage()
        {
            isArabic = !isArabic;
            ApplyLanguageStrings();
            if (showDiskSpace)
            {
                UpdateDiskDrives();
            }
            UpdateWatchButtonVisual();
            if (watchOverlay != null && watchOverlay.Visibility == Visibility.Visible)
            {
                RefreshWatchPickerList();
            }
            SaveSettings();
        }

        private void ApplyLanguageStrings()
        {
            if (settingsTitleText != null) settingsTitleText.Text = isArabic ? "الإعدادات" : "Settings";
            if (settingsLangBtnText != null) settingsLangBtnText.Text = isArabic ? "EN" : "عربي";
            if (lblExpandTop8 != null) lblExpandTop8.Text = isArabic ? "عرض 8 برامج" : "Show Top 8 Apps";
            if (lblShowTemps != null) lblShowTemps.Text = isArabic ? "درجات الحرارة" : "CPU & GPU Temps";
            if (lblShowDisk != null) lblShowDisk.Text = isArabic ? "مساحة الأقراص" : "Show Disk Space";
            if (lblTransparent != null) lblTransparent.Text = isArabic ? "خلفية شفافة" : "Transparent HUD";
            if (lblStartup != null) lblStartup.Text = isArabic ? "تشغيل مع ويندوز" : "Run at Startup";
            if (lblOpenWatchBtn != null) lblOpenWatchBtn.Text = isArabic ? "متابعة برنامج محدد" : "Watch Specific App";
            if (lblShowTutBtn != null) lblShowTutBtn.Text = isArabic ? "إظهار تلميح الاختصار" : "Alt Shortcut Guide";
            if (lblBarMode != null) lblBarMode.Text = isArabic ? "شريط أفقي" : "Horizontal Bar";

            if (watchTitleText != null) watchTitleText.Text = isArabic ? "المتابعة" : "Watch Apps";
            if (watchLangBtnText != null) watchLangBtnText.Text = isArabic ? "EN" : "عربي";
            if (clearWatchPillText != null) clearWatchPillText.Text = isArabic ? "مسح" : "Reset";
            if (holdAltSubText != null) holdAltSubText.Text = isArabic ? "للتحريك والإعدادات" : "Drag & Settings";

            if (expandBtn != null)
            {
                expandBtn.ToolTip = isExpanded
                    ? (isArabic ? "عرض أعلى 3 فقط (Top 3)" : "Compact View (Top 3)")
                    : (isArabic ? "توسيع القائمة (Top 8)" : "Expand List (Top 8)");
            }
            if (menuBtn != null) menuBtn.ToolTip = isArabic ? "الإعدادات (Settings)" : "Settings";
            if (closeBtn != null) closeBtn.ToolTip = isArabic ? "إغلاق (Close)" : "Close";
        }

        private void ForceVisible()
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    ShowWindow(hwnd, 5);
                    ShowWindow(hwnd, 5);
                }
                this.Visibility = Visibility.Visible;
                this.Topmost = true;
            }
            catch { }
        }

        private void ApplyTutorialVisualState()
        {
            if (mainGrid == null || altTutorialOverlay == null) return;
            if (barMode)
            {
                altTutorialOverlay.Visibility = Visibility.Collapsed;
                return;
            }
            if (!tutorialSeen)
            {
                mainGrid.Effect = new BlurEffect
                {
                    Radius = 8,
                    KernelType = KernelType.Gaussian
                };
                mainGrid.Opacity = 0.45;
                altTutorialOverlay.Visibility = Visibility.Visible;
            }
            else
            {
                mainGrid.Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 5,
                    ShadowDepth = 1,
                    Opacity = 0.92
                };
                mainGrid.Opacity = 1.0;
                altTutorialOverlay.Visibility = Visibility.Collapsed;
            }
        }

        private void SetClickThrough(bool enable)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(this).Handle;
                if (hwnd == IntPtr.Zero) return;
                int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (enable)
                {
                    if ((exStyle & WS_EX_TRANSPARENT) == 0)
                    {
                        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle | WS_EX_TRANSPARENT);
                    }
                    if (headerBtnPanel != null) headerBtnPanel.Visibility = Visibility.Hidden;
                    if (barBtnPanel != null) barBtnPanel.Visibility = Visibility.Hidden;
                    isClickThrough = true;
                }
                else
                {
                    if ((exStyle & WS_EX_TRANSPARENT) != 0)
                    {
                        SetWindowLong(hwnd, GWL_EXSTYLE, exStyle & ~WS_EX_TRANSPARENT);
                    }
                    if (headerBtnPanel != null) headerBtnPanel.Visibility = Visibility.Visible;
                    if (barBtnPanel != null) barBtnPanel.Visibility = Visibility.Visible;
                    isClickThrough = false;
                }
            }
            catch { }
        }

        private bool IsAnyOverlayOpen()
        {
            return (settingsOverlay != null && settingsOverlay.Visibility == Visibility.Visible) ||
                   (watchOverlay != null && watchOverlay.Visibility == Visibility.Visible);
        }

        private double GetNormalHeight()
        {
            double h = isExpanded ? ExpandedHeight : CompactHeight;
            if (showTemps)
            {
                h += TempRowHeightStep;
            }
            if (showDiskSpace && activeDriveCount > 0)
            {
                h += DiskSectionExtraPad + (activeDriveCount * DriveRowHeightStep);
            }
            return Math.Round(h);
        }

        private void RestoreNormalDimensions()
        {
            suppressSave = true;
            try
            {
                if (barMode && barHost != null)
                {
                    mainGrid.Visibility = Visibility.Collapsed;
                    barHost.Visibility = Visibility.Visible;
                    if (outerBorder != null) outerBorder.Padding = new Thickness(0);
                    this.SizeToContent = SizeToContent.WidthAndHeight;
                }
                else
                {
                    if (barHost != null) barHost.Visibility = Visibility.Collapsed;
                    if (outerBorder != null) outerBorder.Padding = new Thickness(6, 4, 6, 4);
                    this.SizeToContent = SizeToContent.Manual;
                    this.Width = CompactWidth;
                    this.Height = GetNormalHeight();
                    mainGrid.Visibility = Visibility.Visible;
                }
            }
            finally
            {
                suppressSave = false;
            }
        }

        private void CloseAllOverlays()
        {
            if (settingsOverlay != null) settingsOverlay.Visibility = Visibility.Collapsed;
            if (watchOverlay != null) watchOverlay.Visibility = Visibility.Collapsed;
            RestoreNormalDimensions();
        }

        private void SyncSwitchVisual(Border track, Ellipse knob, bool isOn)
        {
            if (track == null || knob == null) return;
            track.Background = isOn
                ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(190, 77, 208, 225))
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(40, 255, 255, 255));
            track.BorderBrush = isOn
                ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(220, 128, 222, 234))
                : new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255));
            knob.HorizontalAlignment = isOn ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            knob.Fill = isOn
                ? System.Windows.Media.Brushes.White
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(176, 190, 197));
        }

        private void RefreshSettingsSwitchStates()
        {
            SyncSwitchVisual(swBarTrack, swBarKnob, barMode);
            SyncSwitchVisual(swExpandTrack, swExpandKnob, isExpanded);
            SyncSwitchVisual(swTempsTrack, swTempsKnob, showTemps);
            SyncSwitchVisual(swDiskTrack, swDiskKnob, showDiskSpace);
            SyncSwitchVisual(swTransparentTrack, swTransparentKnob, transparentBackground);
            SyncSwitchVisual(swStartupTrack, swStartupKnob, IsStartupEnabled());
        }

        private void OpenSettingsOverlay()
        {
            if (watchOverlay != null) watchOverlay.Visibility = Visibility.Collapsed;
            RefreshSettingsSwitchStates();
            ApplyLanguageStrings();
            suppressSave = true;
            try
            {
                PrepareOverlayWindowSizing();
                this.Width = SettingsWidth;
                double targetH = GetNormalHeight();
                if (targetH < SettingsHeight) targetH = SettingsHeight;
                this.Height = targetH;
                mainGrid.Visibility = Visibility.Hidden;
            }
            finally
            {
                suppressSave = false;
            }
            settingsOverlay.Visibility = Visibility.Visible;
            unlockExpireTime = DateTime.UtcNow.AddSeconds(10.0);
        }

        private void OpenWatchOverlay()
        {
            if (settingsOverlay != null) settingsOverlay.Visibility = Visibility.Collapsed;
            ApplyLanguageStrings();
            suppressSave = true;
            try
            {
                PrepareOverlayWindowSizing();
                this.Width = WatchPickerWidth;
                this.Height = WatchPickerHeight;
                mainGrid.Visibility = Visibility.Hidden;
            }
            finally
            {
                suppressSave = false;
            }
            RefreshWatchPickerList();
            if (watchScroll != null) watchScroll.ScrollToTop();
            watchOverlay.Visibility = Visibility.Visible;
            unlockExpireTime = DateTime.UtcNow.AddSeconds(12.0);
        }

        private void CheckAltKeyForInteraction()
        {
            if (showcaseRunning) return;
            try
            {
                bool altDown = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
                if (altDown)
                {
                    isUnlockedByAlt = true;
                    unlockExpireTime = DateTime.UtcNow.AddSeconds(IsAnyOverlayOpen() ? 10.0 : 5.0);
                    if (!tutorialSeen)
                    {
                        tutorialSeen = true;
                        ApplyTutorialVisualState();
                        SaveSettings();
                    }
                }
                else if (isUnlockedByAlt)
                {
                    if (this.IsMouseOver)
                    {
                        unlockExpireTime = DateTime.UtcNow.AddSeconds(IsAnyOverlayOpen() ? 10.0 : 5.0);
                    }
                    bool mouseClicked = ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0) || ((GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0);
                    bool timedOut = DateTime.UtcNow > unlockExpireTime;
                    if ((mouseClicked && !this.IsMouseOver) || timedOut)
                    {
                        isUnlockedByAlt = false;
                        if (IsAnyOverlayOpen())
                        {
                            CloseAllOverlays();
                        }
                    }
                }

                bool wantClickThrough = !isUnlockedByAlt;
                if (wantClickThrough != isClickThrough)
                {
                    SetClickThrough(wantClickThrough);
                }
                UpdateBarFade(altDown);
            }
            catch { }
        }

        // ===== Horizontal Bar Mode helpers =====
        private void PrepareOverlayWindowSizing()
        {
            this.SizeToContent = SizeToContent.Manual;
            if (barHost != null) barHost.Visibility = Visibility.Collapsed;
            if (outerBorder != null) outerBorder.Padding = new Thickness(6, 4, 6, 4);
        }

        private void SetBarMode(bool enable)
        {
            if (enable == barMode) return;
            if (barMode) { barLeft = this.Left; barTop = this.Top; }
            else { normLeft = this.Left; normTop = this.Top; }
            barMode = enable;
            if (settingsOverlay != null) settingsOverlay.Visibility = Visibility.Collapsed;
            if (watchOverlay != null) watchOverlay.Visibility = Visibility.Collapsed;
            RestoreNormalDimensions();
            suppressSave = true;
            try
            {
                this.Left = barMode ? barLeft : normLeft;
                this.Top = barMode ? barTop : normTop;
            }
            finally { suppressSave = false; }
            barActivity = DateTime.UtcNow;
            barTargetOpacity = -1;
            ApplyTutorialVisualState();
            RefreshSettingsSwitchStates();
            UpdateStats();
            if (!barMode) UpdateTopProcesses(lastTotalPhysBytes);
            SaveSettings();
        }

        private void UpdateBarFade(bool altDown)
        {
            if (!barMode || barPanel == null || barBlur == null) return;
            if (altDown || isUnlockedByAlt) barActivity = DateTime.UtcNow;
            bool idle = (DateTime.UtcNow - barActivity).TotalSeconds > BarIdleSeconds;
            double target = idle ? BarIdleOpacity : 1.0;
            if (Math.Abs(target - barTargetOpacity) < 0.001) return;
            barTargetOpacity = target;
            TimeSpan dur = TimeSpan.FromMilliseconds(idle ? 1200 : 180);
            barHost.BeginAnimation(UIElement.OpacityProperty,
                new System.Windows.Media.Animation.DoubleAnimation(target, dur));
            barBlur.BeginAnimation(BlurEffect.RadiusProperty,
                new System.Windows.Media.Animation.DoubleAnimation(idle ? BarIdleBlur : 0.0, dur));
        }

        private static readonly SolidColorBrush BarWhite = new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 248, 250));
        private static readonly SolidColorBrush BarAmber = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 171, 0));
        private static readonly SolidColorBrush BarRed = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 82, 82));

        private static SolidColorBrush BarTempBrush(double? t)
        {
            if (!t.HasValue || t.Value < 80) return BarWhite;
            return t.Value < 90 ? BarAmber : BarRed;
        }

        private TextBlock AddBarMetric(string label, string initialValue)
        {
            System.Windows.Media.FontFamily ff = new System.Windows.Media.FontFamily("Segoe UI Variable Display, Segoe UI");
            if (!string.IsNullOrEmpty(label))
            {
                barPanel.Children.Add(new TextBlock
                {
                    Text = label,
                    FontFamily = ff,
                    FontSize = BarFontSize,
                    FontWeight = FontWeights.Normal,
                    Foreground = BarWhite,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 8, 0)
                });
            }
            TextBlock val = new TextBlock
            {
                Text = initialValue,
                FontFamily = ff,
                FontSize = BarFontSize,
                FontWeight = FontWeights.Bold,
                Foreground = BarWhite,
                VerticalAlignment = VerticalAlignment.Center
            };
            barPanel.Children.Add(val);
            return val;
        }

        private void AddBarSeparator()
        {
            barPanel.Children.Add(new Border
            {
                Width = 1,
                Height = BarFontSize * 0.85,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(150, 255, 255, 255)),
                Margin = new Thickness(14, 0, 14, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        private void CreateDefaultIcon()
        {
            DrawingVisual dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(System.Windows.Media.Color.FromRgb(45, 58, 72)),
                    new System.Windows.Media.Pen(new SolidColorBrush(System.Windows.Media.Color.FromRgb(130, 155, 175)), 1.0),
                    new Rect(1.5, 2.0, 13.0, 12.0), 2.5, 2.5);
                dc.DrawRoundedRectangle(
                    new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234)),
                    null,
                    new Rect(2.5, 3.0, 11.0, 3.0), 1.0, 1.0);
            }
            RenderTargetBitmap rtb = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            defaultIcon = rtb;
            nativeExeShellIcon = rtb;
        }

        private void InitNativeExeShellIcon()
        {
            try
            {
                SHFILEINFO shfi = new SHFILEINFO();
                IntPtr res = SHGetFileInfo(".exe", FILE_ATTRIBUTE_NORMAL, ref shfi, (uint)Marshal.SizeOf(shfi),
                    SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES);
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        ImageSource img = Imaging.CreateBitmapSourceFromHIcon(
                            shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                        img.Freeze();
                        nativeExeShellIcon = img;
                    }
                    finally
                    {
                        DestroyIcon(shfi.hIcon);
                    }
                }
            }
            catch { }
        }

        private Style CreateMinimalScrollBarStyle()
        {
            string xaml =
                "<Style xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" " +
                "       xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\" TargetType=\"ScrollBar\">" +
                "  <Setter Property=\"Width\" Value=\"4\"/>" +
                "  <Setter Property=\"MinWidth\" Value=\"4\"/>" +
                "  <Setter Property=\"Background\" Value=\"Transparent\"/>" +
                "  <Setter Property=\"Margin\" Value=\"3,2,0,2\"/>" +
                "  <Setter Property=\"Template\">" +
                "    <Setter.Value>" +
                "      <ControlTemplate TargetType=\"ScrollBar\">" +
                "        <Track x:Name=\"PART_Track\" IsDirectionReversed=\"True\">" +
                "          <Track.Thumb>" +
                "            <Thumb>" +
                "              <Thumb.Template>" +
                "                <ControlTemplate TargetType=\"Thumb\">" +
                "                  <Border x:Name=\"bd\" CornerRadius=\"2\" Background=\"#38FFFFFF\"/>" +
                "                  <ControlTemplate.Triggers>" +
                "                    <Trigger Property=\"IsMouseOver\" Value=\"True\">" +
                "                      <Setter TargetName=\"bd\" Property=\"Background\" Value=\"#68FFFFFF\"/>" +
                "                    </Trigger>" +
                "                  </ControlTemplate.Triggers>" +
                "                </ControlTemplate>" +
                "              </Thumb.Template>" +
                "            </Thumb>" +
                "          </Track.Thumb>" +
                "        </Track>" +
                "      </ControlTemplate>" +
                "    </Setter.Value>" +
                "  </Setter>" +
                "</Style>";
            return (Style)System.Windows.Markup.XamlReader.Parse(xaml);
        }

        private Canvas CreateEyeVectorIcon(double scale, System.Windows.Media.Brush strokeBrush, out System.Windows.Shapes.Path outlineOut, out Ellipse pupilOut)
        {
            Canvas c = new Canvas
            {
                Width = 14 * scale,
                Height = 10 * scale,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            System.Windows.Shapes.Path eyePath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 1,5 C 3.2,1.4 10.8,1.4 13,5 C 10.8,8.6 3.2,8.6 1,5 Z"),
                Stroke = strokeBrush,
                StrokeThickness = 1.25,
                StrokeLineJoin = PenLineJoin.Round,
                RenderTransform = new ScaleTransform(scale, scale)
            };

            Ellipse pupil = new Ellipse
            {
                Width = 3.2 * scale,
                Height = 3.2 * scale,
                Fill = strokeBrush
            };
            Canvas.SetLeft(pupil, 5.4 * scale);
            Canvas.SetTop(pupil, 3.4 * scale);

            c.Children.Add(eyePath);
            c.Children.Add(pupil);
            outlineOut = eyePath;
            pupilOut = pupil;
            return c;
        }

        private FrameworkElement CreateVectorGlyph(string pathData, System.Windows.Media.Color color, double strokeThickness, bool fillShape)
        {
            Viewbox vb = new Viewbox
            {
                Width = 13,
                Height = 13,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Canvas cv = new Canvas { Width = 16, Height = 16 };
            SolidColorBrush brush = new SolidColorBrush(color);
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = fillShape ? null : brush,
                Fill = fillShape ? brush : null,
                StrokeThickness = strokeThickness,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            cv.Children.Add(p);
            vb.Child = cv;
            return vb;
        }

        private Border CreateLanguagePillButton(out TextBlock labelOut)
        {
            Border pill = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(22, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(35, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5.5, 1.5, 5.5, 1.5),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "Switch Language (EN / عربي)"
            };

            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            FrameworkElement globe = CreateVectorGlyph(
                "M 8,1.8 A 6.2,6.2 0 1 1 7.99,1.8 Z M 2,8 L 14,8 M 8,1.8 C 9.8,4 9.8,12 8,14.2 C 6.2,12 6.2,4 8,1.8 Z",
                System.Windows.Media.Color.FromRgb(144, 202, 249), 1.15, false);
            globe.Width = 10;
            globe.Height = 10;
            globe.Margin = new Thickness(0, 0, 3.5, 0);

            TextBlock txt = new TextBlock
            {
                Text = isArabic ? "EN" : "عربي",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(207, 216, 220)),
                FontSize = 8.2,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };

            sp.Children.Add(globe);
            sp.Children.Add(txt);
            pill.Child = sp;

            pill.MouseEnter += (s, e) =>
            {
                pill.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(42, 255, 255, 255));
                txt.Foreground = System.Windows.Media.Brushes.White;
            };
            pill.MouseLeave += (s, e) =>
            {
                pill.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(22, 255, 255, 255));
                txt.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(207, 216, 220));
            };
            pill.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                ToggleLanguage();
            };

            labelOut = txt;
            return pill;
        }

        private Border CreateModernToggleRow(
            FrameworkElement iconElement,
            string initialText,
            bool initialOn,
            out TextBlock labelOut,
            out Border trackOut,
            out Ellipse knobOut,
            Action onToggle)
        {
            Border rowBorder = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = System.Windows.Media.Brushes.Transparent,
                Padding = new Thickness(6, 4.5, 6, 4.5),
                Margin = new Thickness(0, 1, 0, 1),
                Cursor = Cursors.Hand
            };
            rowBorder.MouseEnter += (s, e) => rowBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(16, 255, 255, 255));
            rowBorder.MouseLeave += (s, e) => rowBorder.Background = System.Windows.Media.Brushes.Transparent;

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            iconElement.HorizontalAlignment = HorizontalAlignment.Left;
            iconElement.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(iconElement, 0);
            g.Children.Add(iconElement);

            TextBlock lbl = new TextBlock
            {
                Text = initialText,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 228, 234)),
                FontSize = 9.2,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(3, 0, 6, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(lbl, 1);
            g.Children.Add(lbl);

            Border swTrack = new Border
            {
                Width = 26,
                Height = 14,
                CornerRadius = new CornerRadius(7),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(2, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Ellipse swKnob = new Ellipse
            {
                Width = 9,
                Height = 9,
                VerticalAlignment = VerticalAlignment.Center
            };
            swTrack.Child = swKnob;
            SyncSwitchVisual(swTrack, swKnob, initialOn);

            Grid.SetColumn(swTrack, 2);
            g.Children.Add(swTrack);

            rowBorder.Child = g;
            rowBorder.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                if (onToggle != null) onToggle();
            };

            labelOut = lbl;
            trackOut = swTrack;
            knobOut = swKnob;
            return rowBorder;
        }

        private void InitNvml()
        {
            try
            {
                if (NvmlInit() == 0 && NvmlDeviceGetHandleByIndex(0, out nvmlDevice) == 0)
                {
                    nvmlReady = true;
                }
            }
            catch { nvmlReady = false; }
        }

        private void DetectLConnectPort()
        {
            try
            {
                string path = @"C:\ProgramData\Lian-Li\L-Connect 3\settings\common";
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path);
                    Match m = Regex.Match(json, @"""ServicePort""\s*:\s*(\d+)");
                    if (m.Success)
                    {
                        int.TryParse(m.Groups[1].Value, out lconnectPort);
                    }
                }
            }
            catch { }
        }

        private void ApplyBackgroundMode()
        {
            if (outerBorder == null) return;
            if (transparentBackground)
            {
                outerBorder.CornerRadius = new CornerRadius(0);
                outerBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(1, 0, 0, 0));
                outerBorder.BorderBrush = System.Windows.Media.Brushes.Transparent;
                outerBorder.BorderThickness = new Thickness(0);
            }
            else
            {
                outerBorder.CornerRadius = new CornerRadius(14);
                outerBorder.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(215, 16, 18, 26));
                outerBorder.BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(55, 255, 255, 255));
                outerBorder.BorderThickness = new Thickness(1);
            }
            SaveSettings();
        }

        private void SetExpandedProcesses(bool expand)
        {
            isExpanded = expand;
            if (!IsAnyOverlayOpen())
            {
                RestoreNormalDimensions();
            }
            if (expandBtn != null)
            {
                expandBtn.Content = isExpanded ? "▲" : "▼";
            }
            RefreshSettingsSwitchStates();
            ApplyLanguageStrings();
            for (int i = 3; i < MaxProcessRows; i++)
            {
                if (appRows[i] != null)
                {
                    appRows[i].Visibility = isExpanded ? Visibility.Visible : Visibility.Collapsed;
                }
            }
            SaveSettings();
            UpdateTopProcesses(lastTotalPhysBytes);
        }

        private void UpdateWatchButtonVisual()
        {
            if (watchBtn == null) return;
            System.Windows.Media.Brush b = watchedApps.Count > 0
                ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234))
                : new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 164, 174));

            if (watchHeaderIconOutline != null) watchHeaderIconOutline.Stroke = b;
            if (watchHeaderIconPupil != null) watchHeaderIconPupil.Fill = b;

            if (watchedApps.Count > 0)
            {
                watchBtn.ToolTip = (isArabic ? "متابعة: " : "Watching: ") + string.Join(", ", watchedApps.ToArray());
            }
            else
            {
                watchBtn.ToolTip = isArabic ? "متابعة برنامج محدد" : "Watch Specific App";
            }
        }

        private FrameworkElement CreateMiniDriveIcon()
        {
            FrameworkElement icon = CreateVectorGlyph(
                "M 2.5,4.2 L 13.5,4.2 L 14.2,10.2 L 14.2,12.5 L 1.8,12.5 L 1.8,10.2 Z M 1.8,10.2 L 14.2,10.2 M 11.4,11.35 L 12.3,11.35",
                System.Windows.Media.Color.FromRgb(144, 164, 174), 1.35, false);
            icon.Width = 11;
            icon.Height = 11;
            icon.HorizontalAlignment = HorizontalAlignment.Left;
            icon.VerticalAlignment = VerticalAlignment.Center;
            return icon;
        }

        private void SetShowTemps(bool enable)
        {
            showTemps = enable;
            if (tempRowGrid != null)
            {
                tempRowGrid.Visibility = showTemps ? Visibility.Visible : Visibility.Collapsed;
            }
            if (showTemps)
            {
                double? cpuT, gpuT;
                QueryTemps(out cpuT, out gpuT);
                if (cpuTempText != null) cpuTempText.Text = cpuT.HasValue ? string.Format("CPU: {0:F0}°C", cpuT.Value) : "CPU: --°C";
                if (gpuTempText != null) gpuTempText.Text = gpuT.HasValue ? string.Format("GPU: {0:F0}°C", gpuT.Value) : "GPU: --°C";
            }
            if (!IsAnyOverlayOpen())
            {
                RestoreNormalDimensions();
            }
            RefreshSettingsSwitchStates();
            SaveSettings();
        }

        private void SetShowDiskSpace(bool enable)
        {
            showDiskSpace = enable;
            if (showDiskSpace)
            {
                UpdateDiskDrives();
            }
            else
            {
                if (diskSection != null) diskSection.Visibility = Visibility.Collapsed;
                if (topAppsSpacer != null) topAppsSpacer.Visibility = Visibility.Visible;
            }
            if (!IsAnyOverlayOpen())
            {
                RestoreNormalDimensions();
            }
            RefreshSettingsSwitchStates();
            SaveSettings();
        }

        private static string FormatCompactBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            double gb = bytes / (1024.0 * 1024.0 * 1024.0);
            if (gb >= 1000.0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F1}T", gb / 1024.0);
            }
            if (gb >= 100.0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F0}G", gb);
            }
            if (gb >= 1.0)
            {
                return string.Format(CultureInfo.InvariantCulture, "{0:F1}G", gb);
            }
            double mb = bytes / (1024.0 * 1024.0);
            return string.Format(CultureInfo.InvariantCulture, "{0:F0}M", mb);
        }

        private class DriveSnapshot
        {
            public string Label;
            public string TooltipText;
            public long FreeBytes;
            public double UsedPercent;
        }

        private void UpdateDiskDrives()
        {
            if (diskSection == null) return;
            if (!showDiskSpace)
            {
                diskSection.Visibility = Visibility.Collapsed;
                if (topAppsSpacer != null) topAppsSpacer.Visibility = Visibility.Visible;
                return;
            }

            List<DriveSnapshot> drives = new List<DriveSnapshot>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                        long total = d.TotalSize;
                        if (total <= 0) continue;
                        long free = d.AvailableFreeSpace;
                        if (free < 0) free = 0;
                        if (free > total) free = total;

                        double usedPct = ((double)(total - free) * 100.0) / (double)total;
                        string letter = (d.Name ?? "").TrimEnd('\\', '/');
                        if (string.IsNullOrEmpty(letter)) continue;

                        string vol = "";
                        try { vol = d.VolumeLabel; } catch { }
                        double usedGB = (total - free) / (1024.0 * 1024.0 * 1024.0);
                        double totalGB = total / (1024.0 * 1024.0 * 1024.0);
                        string tip = string.IsNullOrEmpty(vol)
                            ? string.Format(CultureInfo.InvariantCulture, "{0}  {1:F1} / {2:F1} GB ({3:F1}%)", letter, usedGB, totalGB, usedPct)
                            : string.Format(CultureInfo.InvariantCulture, "{0} ({1})  {2:F1} / {3:F1} GB ({4:F1}%)", letter, vol, usedGB, totalGB, usedPct);

                        drives.Add(new DriveSnapshot
                        {
                            Label = letter,
                            TooltipText = tip,
                            FreeBytes = free,
                            UsedPercent = usedPct
                        });
                    }
                    catch { }
                }
            }
            catch { }

            drives = drives
                .OrderBy(x => x.Label, StringComparer.OrdinalIgnoreCase)
                .Take(MaxDriveRows)
                .ToList();

            for (int i = 0; i < MaxDriveRows; i++)
            {
                if (driveRows[i] == null) continue;
                if (i < drives.Count)
                {
                    DriveSnapshot s = drives[i];
                    driveRows[i].Visibility = Visibility.Visible;
                    driveRows[i].ToolTip = s.TooltipText;
                    driveNameTexts[i].Text = s.Label;

                    string freeStr = FormatCompactBytes(s.FreeBytes);
                    driveFreeTexts[i].Text = isArabic ? (freeStr + " متاح") : (freeStr + " free");
                    drivePctTexts[i].Text = string.Format(CultureInfo.InvariantCulture, "({0:F0}%)", s.UsedPercent);

                    if (s.UsedPercent < 80.0)
                        drivePctTexts[i].Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234));
                    else if (s.UsedPercent < 90.0)
                        drivePctTexts[i].Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 171, 0));
                    else
                        drivePctTexts[i].Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 82, 82));
                }
                else
                {
                    driveRows[i].Visibility = Visibility.Collapsed;
                }
            }

            int prevCount = activeDriveCount;
            activeDriveCount = drives.Count;

            if (activeDriveCount > 0)
            {
                diskSection.Visibility = Visibility.Visible;
                if (topAppsSpacer != null) topAppsSpacer.Visibility = Visibility.Collapsed;
            }
            else
            {
                diskSection.Visibility = Visibility.Collapsed;
                if (topAppsSpacer != null) topAppsSpacer.Visibility = Visibility.Visible;
            }

            if (prevCount != activeDriveCount && !IsAnyOverlayOpen())
            {
                RestoreNormalDimensions();
            }
        }

        private void BuildUI()
        {
            outerBorder = new Border
            {
                Padding = new Thickness(6, 4, 6, 4)
            };

            Grid rootGrid = new Grid();

            mainGrid = new Grid();
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // 1. Minimalist Header Controls Row (Vector Eye, ▼, ⚙, ✕ — hidden until Alt held)
            Grid headerGrid = new Grid { MinHeight = 14 };

            StackPanel btnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Hidden
            };
            headerBtnPanel = btnPanel;

            System.Windows.Media.Brush initEyeBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 164, 174));
            Canvas hdrEyeCanvas = CreateEyeVectorIcon(0.95, initEyeBrush, out watchHeaderIconOutline, out watchHeaderIconPupil);

            watchBtn = new Button
            {
                Content = hdrEyeCanvas,
                ToolTip = "Watch Specific App",
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Padding = new Thickness(3, 1, 3, 1),
                Margin = new Thickness(0, 0, 1, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            watchBtn.Click += (s, e) =>
            {
                if (watchOverlay.Visibility == Visibility.Visible)
                {
                    CloseAllOverlays();
                }
                else
                {
                    OpenWatchOverlay();
                }
            };

            expandBtn = CreateHeaderButton(isExpanded ? "▲" : "▼", "Expand");
            expandBtn.Click += (s, e) => SetExpandedProcesses(!isExpanded);

            menuBtn = CreateHeaderButton("⚙", "Settings");
            menuBtn.Click += (s, e) =>
            {
                if (settingsOverlay.Visibility == Visibility.Visible)
                {
                    CloseAllOverlays();
                }
                else
                {
                    OpenSettingsOverlay();
                }
            };

            closeBtn = CreateHeaderButton("✕", "Close");
            closeBtn.Click += (s, e) => this.Close();

            btnPanel.Children.Add(watchBtn);
            btnPanel.Children.Add(expandBtn);
            btnPanel.Children.Add(menuBtn);
            btnPanel.Children.Add(closeBtn);
            headerGrid.Children.Add(btnPanel);
            Grid.SetRow(headerGrid, 0);
            mainGrid.Children.Add(headerGrid);

            // 2. RAM % + GB Row
            StackPanel ramPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 1)
            };

            ramPercentText = new TextBlock
            {
                Text = "--%",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 230, 118)),
                FontSize = 21,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };

            ramDetailText = new TextBlock
            {
                Text = "0.0/0G",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(207, 216, 220)),
                FontSize = 10,
                Margin = new Thickness(5, 0, 0, 2),
                VerticalAlignment = VerticalAlignment.Bottom
            };

            ramPanel.Children.Add(ramPercentText);
            ramPanel.Children.Add(ramDetailText);
            Grid.SetRow(ramPanel, 1);
            mainGrid.Children.Add(ramPanel);

            // 3. Optional CPU & GPU Temps Row
            Grid tempGrid = new Grid
            {
                Margin = new Thickness(0, 1, 0, 3),
                Visibility = showTemps ? Visibility.Visible : Visibility.Collapsed
            };
            tempRowGrid = tempGrid;
            tempGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tempGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            cpuTempText = new TextBlock
            {
                Text = "CPU: --°C",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 216, 255)),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            Grid.SetColumn(cpuTempText, 0);
            tempGrid.Children.Add(cpuTempText);

            gpuTempText = new TextBlock
            {
                Text = "GPU: --°C",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(179, 136, 255)),
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Grid.SetColumn(gpuTempText, 1);
            tempGrid.Children.Add(gpuTempText);

            Grid.SetRow(tempGrid, 2);
            mainGrid.Children.Add(tempGrid);

            // 4. Optional All-Drives Disk / SSD Space Section
            diskSection = new StackPanel
            {
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 1)
            };
            diskRowsPanel = new StackPanel();
            for (int i = 0; i < MaxDriveRows; i++)
            {
                Grid dRow = new Grid
                {
                    Margin = new Thickness(0, 1.2, 0, 1.2),
                    Visibility = Visibility.Collapsed
                };
                dRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                dRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                dRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                FrameworkElement dIcon = CreateMiniDriveIcon();
                Grid.SetColumn(dIcon, 0);
                dRow.Children.Add(dIcon);

                driveNameTexts[i] = new TextBlock
                {
                    Text = "C:",
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 224, 224)),
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 4, 0)
                };
                Grid.SetColumn(driveNameTexts[i], 1);
                dRow.Children.Add(driveNameTexts[i]);

                StackPanel rightDiskStack = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Center,
                    FlowDirection = FlowDirection.LeftToRight
                };

                driveFreeTexts[i] = new TextBlock
                {
                    Text = "0G free",
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(207, 216, 220)),
                    FontSize = 8.8,
                    VerticalAlignment = VerticalAlignment.Center
                };
                rightDiskStack.Children.Add(driveFreeTexts[i]);

                drivePctTexts[i] = new TextBlock
                {
                    Text = "(0%)",
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234)),
                    FontSize = 8.8,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(3.5, 0, 0, 0)
                };
                rightDiskStack.Children.Add(drivePctTexts[i]);

                Grid.SetColumn(rightDiskStack, 2);
                dRow.Children.Add(rightDiskStack);

                driveRows[i] = dRow;
                diskRowsPanel.Children.Add(dRow);
            }
            diskSection.Children.Add(diskRowsPanel);
            diskSection.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(26, 255, 255, 255)),
                Margin = new Thickness(0, 2.5, 0, 2)
            });
            Grid.SetRow(diskSection, 3);
            mainGrid.Children.Add(diskSection);

            // 5. Spacer (when disk section is hidden)
            Border divider = new Border
            {
                Height = 1,
                Background = System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(0, 1, 0, 2)
            };
            topAppsSpacer = divider;
            Grid.SetRow(divider, 4);
            mainGrid.Children.Add(divider);

            // 6. Top RAM Programs
            StackPanel topAppsPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            for (int i = 0; i < MaxProcessRows; i++)
            {
                Grid row = new Grid
                {
                    Margin = new Thickness(0, 1.5, 0, 1.5),
                    Visibility = (i < 3 || isExpanded) ? Visibility.Visible : Visibility.Collapsed
                };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                appIcons[i] = new System.Windows.Controls.Image
                {
                    Width = 11,
                    Height = 11,
                    Source = defaultIcon,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                RenderOptions.SetBitmapScalingMode(appIcons[i], BitmapScalingMode.HighQuality);
                Grid.SetColumn(appIcons[i], 0);
                row.Children.Add(appIcons[i]);

                appWatchDots[i] = new Ellipse
                {
                    Width = 4,
                    Height = 4,
                    Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234)),
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(1, 0, 2, 0),
                    Visibility = Visibility.Collapsed
                };
                Grid.SetColumn(appWatchDots[i], 1);
                row.Children.Add(appWatchDots[i]);

                appNames[i] = new TextBlock
                {
                    Text = "-",
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 224, 224)),
                    FontSize = 9,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(2, 0, 4, 0)
                };
                Grid.SetColumn(appNames[i], 2);
                row.Children.Add(appNames[i]);

                appMemTexts[i] = new TextBlock
                {
                    Text = "0%",
                    Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 202, 249)),
                    FontSize = 9,
                    FontWeight = FontWeights.SemiBold,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Right
                };
                Grid.SetColumn(appMemTexts[i], 3);
                row.Children.Add(appMemTexts[i]);

                appRows[i] = row;
                topAppsPanel.Children.Add(row);
            }
            Grid.SetRow(topAppsPanel, 5);
            mainGrid.Children.Add(topAppsPanel);

            this.Height = GetNormalHeight();

            rootGrid.Children.Add(mainGrid);

            // Layer 1B: Horizontal Bar Mode (RAM % | GB | CPU °C | GPU °C)
            barBlur = new BlurEffect { Radius = 0, KernelType = KernelType.Gaussian };
            barHost = new Border
            {
                Background = System.Windows.Media.Brushes.Transparent,
                Padding = new Thickness(4, 2, 4, 2),
                HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Top,
                Visibility = Visibility.Collapsed,
                Effect = barBlur
            };
            barPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                FlowDirection = FlowDirection.LeftToRight,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 5, ShadowDepth = 0, Opacity = 0.6 }
            };
            barRamValue = AddBarMetric("RAM", "-- %");
            AddBarSeparator();
            barRamGbValue = AddBarMetric(null, "0.0/0 G");
            AddBarSeparator();
            barCpuValue = AddBarMetric("CPU", "--°C");
            AddBarSeparator();
            barGpuValue = AddBarMetric("GPU", "--°C");

            barBtnPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0),
                Visibility = Visibility.Hidden
            };
            Button barMenuBtn = CreateHeaderButton("⚙", "Settings");
            barMenuBtn.FontSize = 14;
            barMenuBtn.Click += (s, e) => OpenSettingsOverlay();
            Button barCloseBtn = CreateHeaderButton("✕", "Close");
            barCloseBtn.FontSize = 13;
            barCloseBtn.Click += (s, e) => this.Close();
            barBtnPanel.Children.Add(barMenuBtn);
            barBtnPanel.Children.Add(barCloseBtn);
            barPanel.Children.Add(barBtnPanel);

            barHost.Child = barPanel;
            rootGrid.Children.Add(barHost);

            // Layer 2A: Calm Matte Settings Overlay (with Vector Icons, Pill Switches & EN/AR Toggle)
            settingsOverlay = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(242, 17, 20, 28)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9, 11, 9),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 14, ShadowDepth = 3, Opacity = 0.55 }
            };

            StackPanel setStack = new StackPanel();

            Grid setHeader = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            StackPanel setHdrLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            FrameworkElement gearGlyph = CreateVectorGlyph(
                "M 8,5.2 A 2.8,2.8 0 1 1 7.99,5.2 Z M 8,1.5 L 8,3 M 8,13 L 8,14.5 M 1.5,8 L 3,8 M 13,8 L 14.5,8 M 3.4,3.4 L 4.5,4.5 M 11.5,11.5 L 12.6,12.6 M 12.6,3.4 L 11.5,4.5 M 4.5,11.5 L 3.4,12.6",
                System.Windows.Media.Color.FromRgb(144, 164, 174), 1.35, false);
            gearGlyph.Margin = new Thickness(0, 0, 6, 0);
            settingsTitleText = new TextBlock
            {
                Text = "Settings",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(236, 239, 244)),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            setHdrLeft.Children.Add(gearGlyph);
            setHdrLeft.Children.Add(settingsTitleText);
            setHeader.Children.Add(setHdrLeft);

            StackPanel setHdrRight = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Border setLangBtn = CreateLanguagePillButton(out settingsLangBtnText);
            Button closeSetBtn = CreateHeaderButton("✕", "Close");
            closeSetBtn.Click += (s, e) => CloseAllOverlays();
            setHdrRight.Children.Add(setLangBtn);
            setHdrRight.Children.Add(closeSetBtn);
            setHeader.Children.Add(setHdrRight);
            setStack.Children.Add(setHeader);

            setStack.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(22, 255, 255, 255)),
                Margin = new Thickness(0, 0, 0, 5)
            });

            System.Windows.Media.Color iconTint = System.Windows.Media.Color.FromRgb(128, 222, 234);

            // Row 0: Horizontal Bar (Game Mode) + Switch
            FrameworkElement barIcon = CreateVectorGlyph(
                "M 1.5,5.5 L 14.5,5.5 L 14.5,10.5 L 1.5,10.5 Z M 4,8 L 6,8 M 8.5,8 L 12,8",
                iconTint, 1.3, false);
            Border rowBar = CreateModernToggleRow(barIcon, "Horizontal Bar", barMode,
                out lblBarMode, out swBarTrack, out swBarKnob,
                () => SetBarMode(!barMode));
            setStack.Children.Add(rowBar);

            // Row 1: Top 8 List Icon + Switch
            FrameworkElement listIcon = CreateVectorGlyph(
                "M 2,4 L 3.4,4 M 6,4 L 14,4 M 2,8 L 3.4,8 M 6,8 L 14,8 M 2,12 L 3.4,12 M 6,12 L 11.2,12",
                iconTint, 1.6, false);
            Border rowTop8 = CreateModernToggleRow(listIcon, "Show Top 8 Apps", isExpanded,
                out lblExpandTop8, out swExpandTrack, out swExpandKnob,
                () => SetExpandedProcesses(!isExpanded));
            setStack.Children.Add(rowTop8);

            // Row 2: CPU & GPU Temps Thermometer Icon + Switch
            FrameworkElement tempIcon = CreateVectorGlyph(
                "M 6.7,9.5 L 6.7,3.5 A 1.3,1.3 0 0 1 9.3,3.5 L 9.3,9.5 A 2.5,2.5 0 1 1 6.7,9.5 Z M 8,6.2 L 8,11.5",
                iconTint, 1.25, false);
            Border rowTemps = CreateModernToggleRow(tempIcon, "CPU & GPU Temps", showTemps,
                out lblShowTemps, out swTempsTrack, out swTempsKnob,
                () => SetShowTemps(!showTemps));
            setStack.Children.Add(rowTemps);

            // Row 3: Disk / SSD Space Icon + Switch
            FrameworkElement diskIcon = CreateVectorGlyph(
                "M 2.5,4.2 L 13.5,4.2 L 14.2,10.2 L 14.2,12.5 L 1.8,12.5 L 1.8,10.2 Z M 1.8,10.2 L 14.2,10.2 M 11.4,11.35 L 12.3,11.35",
                iconTint, 1.3, false);
            Border rowDisk = CreateModernToggleRow(diskIcon, "Show Disk Space", showDiskSpace,
                out lblShowDisk, out swDiskTrack, out swDiskKnob,
                () => SetShowDiskSpace(!showDiskSpace));
            setStack.Children.Add(rowDisk);

            // Row 4: Transparent Glass Layers Icon + Switch
            FrameworkElement glassIcon = CreateVectorGlyph(
                "M 2.2,5.5 L 8,2.4 L 13.8,5.5 L 8,8.6 Z M 2.2,9 L 8,12 L 13.8,9 M 2.2,11.8 L 8,14.8 L 13.8,11.8",
                iconTint, 1.3, false);
            Border rowTrans = CreateModernToggleRow(glassIcon, "Transparent HUD", transparentBackground,
                out lblTransparent, out swTransparentTrack, out swTransparentKnob,
                () =>
                {
                    transparentBackground = !transparentBackground;
                    ApplyBackgroundMode();
                    RefreshSettingsSwitchStates();
                });
            setStack.Children.Add(rowTrans);

            // Row 5: Windows 4-Pane Startup Icon + Switch
            FrameworkElement winStartupIcon = CreateVectorGlyph(
                "M 2.2,2.4 L 7.2,2.4 L 7.2,7.3 L 2.2,7.3 Z M 8.8,2.4 L 13.8,2.4 L 13.8,7.3 L 8.8,7.3 Z M 2.2,8.7 L 7.2,8.7 L 7.2,13.6 L 2.2,13.6 Z M 8.8,8.7 L 13.8,8.7 L 13.8,13.6 L 8.8,13.6 Z",
                iconTint, 1.2, false);
            Border rowStartup = CreateModernToggleRow(winStartupIcon, "Run at Startup", IsStartupEnabled(),
                out lblStartup, out swStartupTrack, out swStartupKnob,
                () =>
                {
                    ToggleStartup(!IsStartupEnabled());
                    RefreshSettingsSwitchStates();
                });
            setStack.Children.Add(rowStartup);

            // Action 1: Watch Specific App (with Eye Vector Icon)
            System.Windows.Shapes.Path actEyeP;
            Ellipse actEyeE;
            Canvas actEyeIcon = CreateEyeVectorIcon(0.92, new SolidColorBrush(iconTint), out actEyeP, out actEyeE);
            Border openWatchRow = CreateCalmIconActionButton(actEyeIcon, "Watch Specific App", true, out lblOpenWatchBtn);
            openWatchRow.Margin = new Thickness(0, 6, 0, 0);
            openWatchRow.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                OpenWatchOverlay();
            };
            setStack.Children.Add(openWatchRow);

            // Action 2: Alt Shortcut Guide (with Mini [Alt] Keycap Badge)
            Border miniAltKey = new Border
            {
                CornerRadius = new CornerRadius(3),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 164, 174)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                Padding = new Thickness(3, 0.2, 3, 0.2),
                VerticalAlignment = VerticalAlignment.Center
            };
            miniAltKey.Child = new TextBlock
            {
                Text = "Alt",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(220, 228, 234)),
                FontSize = 7.2,
                FontWeight = FontWeights.Bold
            };
            Border showTutRow = CreateCalmIconActionButton(miniAltKey, "Alt Shortcut Guide", false, out lblShowTutBtn);
            showTutRow.Margin = new Thickness(0, 4, 0, 0);
            showTutRow.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                CloseAllOverlays();
                tutorialSeen = false;
                ApplyTutorialVisualState();
            };
            setStack.Children.Add(showTutRow);

            settingsOverlay.Child = setStack;
            rootGrid.Children.Add(settingsOverlay);

            // Layer 2B: Calm Minimalist Watch Picker Overlay (with EN/AR Toggle & Reset Icon)
            watchOverlay = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(242, 17, 20, 28)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 9, 11, 8),
                Visibility = Visibility.Collapsed,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 16, ShadowDepth = 4, Opacity = 0.6 }
            };

            Grid watchGrid = new Grid();
            watchGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            watchGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            watchGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            watchGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid watchHeader = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            watchHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            watchHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleWrap = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center
            };
            System.Windows.Shapes.Path dummyP;
            Ellipse dummyE;
            Canvas modalEye = CreateEyeVectorIcon(0.95, new SolidColorBrush(iconTint), out dummyP, out dummyE);
            modalEye.Margin = new Thickness(0, 0, 6, 0);
            titleWrap.Children.Add(modalEye);
            watchTitleText = new TextBlock
            {
                Text = "Watch Apps",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(236, 239, 244)),
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleWrap.Children.Add(watchTitleText);
            Grid.SetColumn(titleWrap, 0);
            watchHeader.Children.Add(titleWrap);

            StackPanel watchHdrBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };

            clearWatchPill = new Border
            {
                CornerRadius = new CornerRadius(5),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(20, 255, 255, 255)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5.5, 1.5, 5.5, 1.5),
                Margin = new Thickness(0, 0, 4, 0),
                Cursor = Cursors.Hand,
                Visibility = Visibility.Collapsed,
                ToolTip = "Reset / مسح التثبيت"
            };
            Grid resetGrid = new Grid();
            resetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(13) });
            resetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            FrameworkElement resetArrow = CreateVectorGlyph(
                "M 12.5,5.5 A 5,5 0 1 0 13,9.5 M 12.8,2.5 L 12.8,5.8 L 9.5,5.8",
                System.Windows.Media.Color.FromRgb(176, 190, 197), 1.4, false);
            resetArrow.Width = 9.5;
            resetArrow.Height = 9.5;
            resetArrow.HorizontalAlignment = HorizontalAlignment.Left;
            Grid.SetColumn(resetArrow, 0);
            clearWatchPillText = new TextBlock
            {
                Text = "Reset",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(176, 190, 197)),
                FontSize = 8.0,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(clearWatchPillText, 1);
            resetGrid.Children.Add(resetArrow);
            resetGrid.Children.Add(clearWatchPillText);
            clearWatchPill.Child = resetGrid;

            clearWatchPill.MouseEnter += (s, e) =>
            {
                clearWatchPill.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(38, 255, 255, 255));
                clearWatchPillText.Foreground = System.Windows.Media.Brushes.White;
            };
            clearWatchPill.MouseLeave += (s, e) =>
            {
                clearWatchPill.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(20, 255, 255, 255));
                clearWatchPillText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(176, 190, 197));
            };
            clearWatchPill.MouseLeftButtonDown += (s, e) =>
            {
                e.Handled = true;
                watchedApps.Clear();
                SaveSettings();
                UpdateWatchButtonVisual();
                UpdateTopProcesses(lastTotalPhysBytes);
                RefreshWatchPickerList();
            };

            Border watchLangBtn = CreateLanguagePillButton(out watchLangBtnText);
            Button closeWatchBtn = CreateHeaderButton("✕", "Close");
            closeWatchBtn.Click += (s, e) => CloseAllOverlays();

            watchHdrBtns.Children.Add(clearWatchPill);
            watchHdrBtns.Children.Add(watchLangBtn);
            watchHdrBtns.Children.Add(closeWatchBtn);
            Grid.SetColumn(watchHdrBtns, 1);
            watchHeader.Children.Add(watchHdrBtns);
            Grid.SetRow(watchHeader, 0);
            watchGrid.Children.Add(watchHeader);

            Border watchDivider = new Border
            {
                Height = 1,
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(22, 255, 255, 255)),
                Margin = new Thickness(0, 1, 0, 5)
            };
            Grid.SetRow(watchDivider, 1);
            watchGrid.Children.Add(watchDivider);

            watchScroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                PanningMode = PanningMode.VerticalOnly
            };
            watchScroll.Resources.Add(typeof(ScrollBar), CreateMinimalScrollBarStyle());

            watchListStack = new StackPanel();
            watchScroll.Content = watchListStack;
            Grid.SetRow(watchScroll, 2);
            watchGrid.Children.Add(watchScroll);

            watchFooterHint = new TextBlock
            {
                Text = "Showing top apps automatically",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(110, 125, 140)),
                FontSize = 8,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 5, 0, 0)
            };
            Grid.SetRow(watchFooterHint, 3);
            watchGrid.Children.Add(watchFooterHint);

            watchOverlay.Child = watchGrid;
            rootGrid.Children.Add(watchOverlay);

            // Layer 3: In-Widget Blurred Onboarding Overlay with [Alt] Keycap
            altTutorialOverlay = new Border
            {
                CornerRadius = new CornerRadius(14),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(145, 10, 14, 22)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(90, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
                Visibility = Visibility.Collapsed
            };

            StackPanel tutStack = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            Border keycapOuter = new Border
            {
                Width = 64,
                Height = 56,
                CornerRadius = new CornerRadius(12),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(20, 26, 38)),
                BorderBrush = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234)),
                BorderThickness = new Thickness(2, 2, 2, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new DropShadowEffect
                {
                    Color = System.Windows.Media.Color.FromRgb(128, 222, 234),
                    BlurRadius = 12,
                    ShadowDepth = 0,
                    Opacity = 0.75
                }
            };

            Border keycapInner = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(System.Windows.Media.Color.FromRgb(34, 43, 60)),
                Margin = new Thickness(3, 2, 3, 4)
            };

            TextBlock altKeyLabel = new TextBlock
            {
                Text = "Alt",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 20,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            keycapInner.Child = altKeyLabel;
            keycapOuter.Child = keycapInner;
            tutStack.Children.Add(keycapOuter);

            TextBlock holdAltTitle = new TextBlock
            {
                Text = "Alt to Move",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 230, 118)),
                FontSize = 13,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1 }
            };
            tutStack.Children.Add(holdAltTitle);

            holdAltSubText = new TextBlock
            {
                Text = "Drag & Settings",
                Foreground = System.Windows.Media.Brushes.White,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 4, ShadowDepth = 1 }
            };
            tutStack.Children.Add(holdAltSubText);

            altTutorialOverlay.Child = tutStack;
            rootGrid.Children.Add(altTutorialOverlay);

            outerBorder.Child = rootGrid;
            this.Content = outerBorder;

            this.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed)
                {
                    try { this.DragMove(); } catch { }
                }
            };
        }

        private Border CreateCalmIconActionButton(FrameworkElement iconEl, string label, bool accentTint, out TextBlock labelOut)
        {
            System.Windows.Media.Color restBg = accentTint
                ? System.Windows.Media.Color.FromArgb(24, 128, 222, 234)
                : System.Windows.Media.Color.FromArgb(16, 255, 255, 255);
            System.Windows.Media.Color hoverBg = accentTint
                ? System.Windows.Media.Color.FromArgb(42, 128, 222, 234)
                : System.Windows.Media.Color.FromArgb(30, 255, 255, 255);

            Border b = new Border
            {
                CornerRadius = new CornerRadius(7),
                Background = new SolidColorBrush(restBg),
                BorderBrush = new SolidColorBrush(accentTint
                    ? System.Windows.Media.Color.FromArgb(40, 128, 222, 234)
                    : System.Windows.Media.Color.FromArgb(20, 255, 255, 255)),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Cursor = Cursors.Hand
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            iconEl.HorizontalAlignment = HorizontalAlignment.Left;
            iconEl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(iconEl, 0);
            g.Children.Add(iconEl);

            TextBlock txt = new TextBlock
            {
                Text = label,
                Foreground = new SolidColorBrush(accentTint
                    ? System.Windows.Media.Color.FromRgb(224, 247, 250)
                    : System.Windows.Media.Color.FromRgb(198, 206, 214)),
                FontSize = 8.9,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);

            TextBlock arrow = new TextBlock
            {
                Text = "›",
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(130, 150, 165)),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(arrow, 2);
            g.Children.Add(arrow);

            b.Child = g;
            b.MouseEnter += (s, e) => b.Background = new SolidColorBrush(hoverBg);
            b.MouseLeave += (s, e) => b.Background = new SolidColorBrush(restBg);
            labelOut = txt;
            return b;
        }

        private void RefreshWatchPickerList()
        {
            if (watchListStack == null) return;
            watchListStack.Children.Clear();

            if (watchedApps.Count > 0)
            {
                clearWatchPill.Visibility = Visibility.Visible;
                watchFooterHint.Text = (isArabic ? "مثبّت الآن: " : "Pinned: ") + string.Join(", ", watchedApps.ToArray());
                watchFooterHint.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 164, 174));
            }
            else
            {
                clearWatchPill.Visibility = Visibility.Collapsed;
                watchFooterHint.Text = isArabic ? "يعرض أعلى البرامج استهلاكاً تلقائياً" : "Showing top memory apps automatically";
                watchFooterHint.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(110, 125, 140));
            }

            Dictionary<string, AppGroup> groups = CollectCleanAppGroups();
            List<AppGroup> candidates = groups.Values
                .Where(g => g.TotalBytes >= 3L * 1024L * 1024L || watchedApps.Contains(g.Name))
                .OrderByDescending(g => watchedApps.Contains(g.Name) ? 1 : 0)
                .ThenByDescending(g => g.TotalBytes)
                .Take(MaxWatchPickerApps)
                .ToList();

            foreach (string savedApp in watchedApps.ToArray())
            {
                if (!groups.ContainsKey(savedApp))
                {
                    candidates.Insert(0, new AppGroup { Name = savedApp, TotalBytes = 0, RepProcess = null });
                }
            }

            foreach (AppGroup grp in candidates)
            {
                string appName = grp.Name;
                bool isWatched = watchedApps.Contains(appName);

                System.Windows.Media.Color restBg = isWatched
                    ? System.Windows.Media.Color.FromArgb(28, 128, 222, 234)
                    : System.Windows.Media.Color.FromArgb(0, 255, 255, 255);
                System.Windows.Media.Color hoverBg = isWatched
                    ? System.Windows.Media.Color.FromArgb(42, 128, 222, 234)
                    : System.Windows.Media.Color.FromArgb(18, 255, 255, 255);

                Border itemBorder = new Border
                {
                    CornerRadius = new CornerRadius(7),
                    Background = new SolidColorBrush(restBg),
                    BorderBrush = isWatched
                        ? new SolidColorBrush(System.Windows.Media.Color.FromArgb(50, 128, 222, 234))
                        : System.Windows.Media.Brushes.Transparent,
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(7, 5, 7, 5),
                    Margin = new Thickness(0, 1, 1, 1),
                    Cursor = Cursors.Hand
                };

                itemBorder.MouseEnter += (s, e) => itemBorder.Background = new SolidColorBrush(hoverBg);
                itemBorder.MouseLeave += (s, e) => itemBorder.Background = new SolidColorBrush(restBg);

                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                System.Windows.Controls.Image icoImg = new System.Windows.Controls.Image
                {
                    Width = 14,
                    Height = 14,
                    Source = grp.RepProcess != null ? GetProcessIcon(grp.RepProcess) : nativeExeShellIcon,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                RenderOptions.SetBitmapScalingMode(icoImg, BitmapScalingMode.HighQuality);
                Grid.SetColumn(icoImg, 0);
                row.Children.Add(icoImg);

                TextBlock nameTxt = new TextBlock
                {
                    Text = FormatFriendlyDisplayName(appName),
                    Foreground = isWatched
                        ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 247, 250))
                        : new SolidColorBrush(System.Windows.Media.Color.FromRgb(207, 216, 220)),
                    FontSize = 9.3,
                    FontWeight = isWatched ? FontWeights.SemiBold : FontWeights.Normal,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(4, 0, 6, 0)
                };
                Grid.SetColumn(nameTxt, 1);
                row.Children.Add(nameTxt);

                double mb = grp.TotalBytes / (1024.0 * 1024.0);
                string memLabel = grp.RepProcess == null
                    ? (isArabic ? "مغلق" : "Closed")
                    : (mb >= 1024.0 ? string.Format("{0:F1} GB", mb / 1024.0) : string.Format("{0:F0} MB", mb));

                TextBlock memTxt = new TextBlock
                {
                    Text = memLabel,
                    Foreground = isWatched
                        ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234))
                        : new SolidColorBrush(System.Windows.Media.Color.FromRgb(120, 144, 156)),
                    FontSize = 8.4,
                    FontWeight = isWatched ? FontWeights.Medium : FontWeights.Normal,
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(memTxt, 2);
                row.Children.Add(memTxt);

                if (isWatched)
                {
                    Ellipse activeDot = new Ellipse
                    {
                        Width = 5,
                        Height = 5,
                        Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(128, 222, 234)),
                        VerticalAlignment = VerticalAlignment.Center,
                        Margin = new Thickness(6, 0, 0, 0)
                    };
                    Grid.SetColumn(activeDot, 3);
                    row.Children.Add(activeDot);
                }

                itemBorder.Child = row;
                itemBorder.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    ToggleWatchApp(appName);
                };

                watchListStack.Children.Add(itemBorder);
            }
        }

        private static string FormatFriendlyDisplayName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            if (string.Equals(raw, "SignalRgb", StringComparison.OrdinalIgnoreCase)) return "SignalRGB";
            if (string.Equals(raw, "msedge", StringComparison.OrdinalIgnoreCase)) return "Microsoft Edge";
            if (string.Equals(raw, "chrome", StringComparison.OrdinalIgnoreCase)) return "Google Chrome";
            if (string.Equals(raw, "firefox", StringComparison.OrdinalIgnoreCase)) return "Firefox";
            if (string.Equals(raw, "brave", StringComparison.OrdinalIgnoreCase)) return "Brave";
            if (string.Equals(raw, "steam", StringComparison.OrdinalIgnoreCase)) return "Steam";
            if (string.Equals(raw, "WhatsApp.Root", StringComparison.OrdinalIgnoreCase)) return "WhatsApp";
            if (string.Equals(raw, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase)) return "Epic Games";
            if (char.IsLower(raw[0]) && raw.Length > 1)
            {
                return char.ToUpperInvariant(raw[0]) + raw.Substring(1);
            }
            return raw;
        }

        private static string FormatCompactHudName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return raw;
            if (string.Equals(raw, "SignalRgb", StringComparison.OrdinalIgnoreCase)) return "SignalRGB";
            if (string.Equals(raw, "msedge", StringComparison.OrdinalIgnoreCase)) return "Edge";
            if (string.Equals(raw, "chrome", StringComparison.OrdinalIgnoreCase)) return "Chrome";
            if (string.Equals(raw, "steam", StringComparison.OrdinalIgnoreCase)) return "Steam";
            if (string.Equals(raw, "WhatsApp.Root", StringComparison.OrdinalIgnoreCase)) return "WhatsApp";
            if (string.Equals(raw, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase)) return "Epic Games";
            if (char.IsLower(raw[0]) && raw.Length > 1)
            {
                return char.ToUpperInvariant(raw[0]) + raw.Substring(1);
            }
            return raw;
        }

        private void ToggleWatchApp(string appName)
        {
            if (string.IsNullOrEmpty(appName)) return;
            if (watchedApps.Contains(appName))
            {
                watchedApps.Remove(appName);
            }
            else
            {
                if (watchedApps.Count >= MaxWatchedApps)
                {
                    string oldest = watchedApps.First();
                    watchedApps.Remove(oldest);
                }
                watchedApps.Add(appName);
            }
            SaveSettings();
            UpdateWatchButtonVisual();
            UpdateTopProcesses(lastTotalPhysBytes);
            RefreshWatchPickerList();
        }

        private Button CreateHeaderButton(string content, string tooltip)
        {
            return new Button
            {
                Content = content,
                ToolTip = tooltip,
                Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(144, 164, 174)),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Cursor = Cursors.Hand,
                Padding = new Thickness(3, 0, 3, 0),
                Margin = new Thickness(1, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, false))
                {
                    return key != null && key.GetValue(AppRegName) != null;
                }
            }
            catch { return false; }
        }

        private void ToggleStartup(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key != null)
                    {
                        if (enable)
                        {
                            string exePath = GetProcessExecutablePath(Process.GetCurrentProcess());
                            if (!string.IsNullOrEmpty(exePath))
                            {
                                key.SetValue(AppRegName, "\"" + exePath + "\"");
                            }
                        }
                        else
                        {
                            key.DeleteValue(AppRegName, false);
                        }
                    }
                }
            }
            catch { }
        }

        private void QueryTemps(out double? cpuTemp, out double? gpuTemp)
        {
            cpuTemp = null;
            gpuTemp = null;

            if (lconnectServiceRunning)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://localhost:" + lconnectPort + "/?action=SystemResource");
                    req.Method = "POST";
                    req.ContentLength = 0;
                    req.Timeout = 250;
                    using (WebResponse resp = req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string json = sr.ReadToEnd();
                        Match mCpu = Regex.Match(json, @"""CPUTemperature""\s*:\s*([0-9.]+)");
                        if (mCpu.Success)
                        {
                            double val;
                            if (double.TryParse(mCpu.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out val) && val > 0)
                                cpuTemp = val;
                        }
                        Match mGpu = Regex.Match(json, @"""GPUTemperature""\s*:\s*([0-9.]+)");
                        if (mGpu.Success)
                        {
                            double val;
                            if (double.TryParse(mGpu.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out val) && val > 0)
                                gpuTemp = val;
                        }
                    }
                }
                catch { lconnectServiceRunning = false; }
            }

            if (!cpuTemp.HasValue)
            {
                try
                {
                    if (!thermalCounterChecked)
                    {
                        thermalCounterChecked = true;
                        PerformanceCounterCategory cat = new PerformanceCounterCategory("Thermal Zone Information");
                        string[] instances = cat.GetInstanceNames();
                        foreach (string inst in instances)
                        {
                            PerformanceCounter pc = new PerformanceCounter("Thermal Zone Information", "Temperature", inst, true);
                            float val = pc.NextValue();
                            if (val > 273.15f)
                            {
                                double c = val - 273.15;
                                if (c > 15 && c < 115)
                                {
                                    cpuThermalCounter = pc;
                                    cpuTemp = c;
                                    break;
                                }
                            }
                            pc.Dispose();
                        }
                    }
                    else if (cpuThermalCounter != null)
                    {
                        float val = cpuThermalCounter.NextValue();
                        if (val > 273.15f)
                        {
                            cpuTemp = val - 273.15;
                        }
                    }
                }
                catch { }
            }

            if (!gpuTemp.HasValue && nvmlReady)
            {
                try
                {
                    uint t;
                    if (NvmlDeviceGetTemperature(nvmlDevice, 0, out t) == 0 && t > 0)
                    {
                        gpuTemp = t;
                    }
                }
                catch { }
            }
        }

        private string GetProcessExecutablePath(Process p)
        {
            if (p == null) return null;
            string rawName = null;
            try { rawName = p.ProcessName; } catch { }
            if (!string.IsNullOrEmpty(rawName))
            {
                string cachedPath;
                if (procPathCache.TryGetValue(rawName, out cachedPath))
                {
                    return cachedPath;
                }
            }

            string foundPath = null;
            IntPtr hProc = IntPtr.Zero;
            try
            {
                hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, p.Id);
                if (hProc != IntPtr.Zero)
                {
                    StringBuilder sb = new StringBuilder(1024);
                    int cap = sb.Capacity;
                    if (QueryFullProcessImageName(hProc, 0, sb, ref cap) && cap > 0)
                    {
                        foundPath = sb.ToString();
                    }
                }
            }
            catch { }
            finally
            {
                if (hProc != IntPtr.Zero)
                {
                    try { CloseHandle(hProc); } catch { }
                }
            }

            if (string.IsNullOrEmpty(foundPath))
            {
                try { foundPath = p.MainModule.FileName; } catch { }
            }

            if (!string.IsNullOrEmpty(rawName) && !string.IsNullOrEmpty(foundPath))
            {
                procPathCache[rawName] = foundPath;
            }
            return foundPath;
        }

        private ImageSource TryExtractAppxLogo(string exePath)
        {
            try
            {
                if (string.IsNullOrEmpty(exePath) || exePath.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) < 0)
                    return null;

                string dir = System.IO.Path.GetDirectoryName(exePath);
                string manifestPath = null;
                for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = System.IO.Path.Combine(dir, "AppxManifest.xml");
                    if (File.Exists(candidate))
                    {
                        manifestPath = candidate;
                        break;
                    }
                    dir = System.IO.Path.GetDirectoryName(dir);
                }
                if (string.IsNullOrEmpty(manifestPath)) return null;

                string pkgRoot = System.IO.Path.GetDirectoryName(manifestPath);
                string xml = File.ReadAllText(manifestPath);

                List<string> relLogos = new List<string>();
                Match mSq = Regex.Match(xml, @"Square44x44Logo\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase);
                if (mSq.Success) relLogos.Add(mSq.Groups[1].Value.Trim());
                Match mLogo = Regex.Match(xml, @"<Logo>\s*([^<]+)\s*</Logo>", RegexOptions.IgnoreCase);
                if (mLogo.Success) relLogos.Add(mLogo.Groups[1].Value.Trim());

                foreach (string rel in relLogos)
                {
                    string direct = System.IO.Path.Combine(pkgRoot, rel);
                    string chosen = null;
                    if (File.Exists(direct))
                    {
                        chosen = direct;
                    }
                    else
                    {
                        string assetDir = System.IO.Path.GetDirectoryName(direct);
                        string baseName = System.IO.Path.GetFileNameWithoutExtension(direct);
                        string ext = System.IO.Path.GetExtension(direct);
                        if (!string.IsNullOrEmpty(assetDir) && Directory.Exists(assetDir))
                        {
                            string[] files = Directory.GetFiles(assetDir, baseName + "*" + ext);
                            chosen = files
                                .Where(f => f.IndexOf("contrast-", StringComparison.OrdinalIgnoreCase) < 0)
                                .OrderByDescending(f => f.IndexOf("targetsize-32", StringComparison.OrdinalIgnoreCase) >= 0 ? 4 :
                                                        f.IndexOf("targetsize-24", StringComparison.OrdinalIgnoreCase) >= 0 ? 3 :
                                                        f.IndexOf("scale-200", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 :
                                                        f.IndexOf("scale-100", StringComparison.OrdinalIgnoreCase) >= 0 ? 1 : 0)
                                .FirstOrDefault();
                            if (chosen == null && files.Length > 0) chosen = files[0];
                        }
                    }

                    if (!string.IsNullOrEmpty(chosen) && File.Exists(chosen))
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.DecodePixelWidth = 32;
                        bi.UriSource = new Uri(chosen, UriKind.Absolute);
                        bi.EndInit();
                        bi.Freeze();
                        return bi;
                    }
                }
            }
            catch { }
            return null;
        }

        private ImageSource TryExtractWindowHIcon(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return null;
            try
            {
                IntPtr hIcon = IntPtr.Zero;
                IntPtr res;
                SendMessageTimeout(hwnd, WM_GETICON, new IntPtr(1), IntPtr.Zero, SMTO_ABORTIFHUNG, 35, out res);
                hIcon = res;
                if (hIcon == IntPtr.Zero)
                {
                    SendMessageTimeout(hwnd, WM_GETICON, new IntPtr(2), IntPtr.Zero, SMTO_ABORTIFHUNG, 35, out res);
                    hIcon = res;
                }
                if (hIcon == IntPtr.Zero)
                {
                    try { hIcon = GetClassLongPtr64(hwnd, GCLP_HICON); } catch { }
                }
                if (hIcon == IntPtr.Zero)
                {
                    try { hIcon = GetClassLongPtr64(hwnd, GCLP_HICONSM); } catch { }
                }
                if (hIcon != IntPtr.Zero)
                {
                    ImageSource img = Imaging.CreateBitmapSourceFromHIcon(
                        hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                    img.Freeze();
                    return img;
                }
            }
            catch { }
            return null;
        }

        private ImageSource TryExtractShellOrPeIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;

            try
            {
                if (File.Exists(path))
                {
                    using (Icon ico = System.Drawing.Icon.ExtractAssociatedIcon(path))
                    {
                        if (ico != null)
                        {
                            using (Bitmap bmp = ico.ToBitmap())
                            {
                                IntPtr hBitmap = bmp.GetHbitmap();
                                try
                                {
                                    ImageSource img = Imaging.CreateBitmapSourceFromHBitmap(
                                        hBitmap, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                                    img.Freeze();
                                    return img;
                                }
                                finally
                                {
                                    DeleteObject(hBitmap);
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            try
            {
                SHFILEINFO shfi = new SHFILEINFO();
                IntPtr res = SHGetFileInfo(path, FILE_ATTRIBUTE_NORMAL, ref shfi, (uint)Marshal.SizeOf(shfi),
                    SHGFI_ICON | SHGFI_LARGEICON);
                if (res != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        ImageSource img = Imaging.CreateBitmapSourceFromHIcon(
                            shfi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromWidthAndHeight(32, 32));
                        img.Freeze();
                        return img;
                    }
                    finally
                    {
                        DestroyIcon(shfi.hIcon);
                    }
                }
            }
            catch { }

            return null;
        }

        private ImageSource GetProcessIcon(Process p)
        {
            if (p == null) return nativeExeShellIcon;
            string cacheKey = null;
            try
            {
                string path = GetProcessExecutablePath(p);
                cacheKey = !string.IsNullOrEmpty(path) ? path : ("proc:" + p.ProcessName);

                ImageSource cached;
                if (iconCache.TryGetValue(cacheKey, out cached))
                {
                    return cached;
                }

                ImageSource result = null;

                if (!string.IsNullOrEmpty(path))
                {
                    result = TryExtractAppxLogo(path);
                }

                if (result == null && !string.IsNullOrEmpty(path))
                {
                    result = TryExtractShellOrPeIcon(path);
                }

                if (result == null)
                {
                    try
                    {
                        if (p.MainWindowHandle != IntPtr.Zero)
                        {
                            result = TryExtractWindowHIcon(p.MainWindowHandle);
                        }
                    }
                    catch { }
                }

                if (result == null)
                {
                    result = nativeExeShellIcon;
                }

                iconCache[cacheKey] = result;
                return result;
            }
            catch
            {
                if (!string.IsNullOrEmpty(cacheKey))
                {
                    iconCache[cacheKey] = nativeExeShellIcon;
                }
                return nativeExeShellIcon;
            }
        }

        private void UpdateStats()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero && !IsWindowVisible(hwnd))
            {
                ShowWindow(hwnd, 5);
            }

            if (this.WindowState == WindowState.Maximized)
            {
                this.WindowState = WindowState.Normal;
                if (!IsAnyOverlayOpen())
                {
                    RestoreNormalDimensions();
                }
            }

            MEMORYSTATUSEX mem = new MEMORYSTATUSEX();
            ulong totalBytes = 1;
            if (GlobalMemoryStatusEx(mem))
            {
                totalBytes = mem.ullTotalPhys;
                lastTotalPhysBytes = totalBytes;
                double totalGB = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                double usedGB = (mem.ullTotalPhys - mem.ullAvailPhys) / (1024.0 * 1024.0 * 1024.0);
                uint percent = mem.dwMemoryLoad;

                ramPercentText.Text = percent + "%";
                ramDetailText.Text = string.Format("{0:F1}/{1:F0}G", usedGB, totalGB);

                if (barRamValue != null)
                {
                    barRamValue.Text = percent + " %";
                    barRamValue.Foreground = percent < 70 ? BarWhite : (percent < 88 ? BarAmber : BarRed);
                    barRamGbValue.Text = string.Format(CultureInfo.InvariantCulture, "{0:F1}/{1:F0} G", usedGB, totalGB);
                }

                if (percent < 70)
                    ramPercentText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(0, 230, 118));
                else if (percent < 88)
                    ramPercentText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 171, 0));
                else
                    ramPercentText.Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(255, 82, 82));
            }

            if (!barMode && tickCount % 3 == 0)
            {
                UpdateTopProcesses(totalBytes);
            }

            if (!barMode && showDiskSpace && (tickCount % 6 == 0))
            {
                UpdateDiskDrives();
            }

            if (showTemps || barMode)
            {
                double? cpuT, gpuT;
                QueryTemps(out cpuT, out gpuT);
                cpuTempText.Text = cpuT.HasValue ? string.Format("CPU: {0:F0}°C", cpuT.Value) : "CPU: --°C";
                gpuTempText.Text = gpuT.HasValue ? string.Format("GPU: {0:F0}°C", gpuT.Value) : "GPU: --°C";
                if (barCpuValue != null)
                {
                    barCpuValue.Text = cpuT.HasValue ? string.Format("{0:F0}°C", cpuT.Value) : "--°C";
                    barCpuValue.Foreground = BarTempBrush(cpuT);
                    barGpuValue.Text = gpuT.HasValue ? string.Format("{0:F0}°C", gpuT.Value) : "--°C";
                    barGpuValue.Foreground = BarTempBrush(gpuT);
                }
            }

            tickCount++;
            if (tickCount == 2)
            {
                try { EmptyWorkingSet(Process.GetCurrentProcess().Handle); } catch { }
            }
        }

        private class AppGroup
        {
            public string Name;
            public long TotalBytes;
            public Process RepProcess;
            public bool HasPrimaryRep;
        }

        private static readonly HashSet<string> IgnoredSystemProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Memory Compression", "Idle", "System", "Secure System", "Registry", "svchost",
            "TiWorker", "MsMpEng", "NisSrv", "dwm", "explorer", "SearchHost", "SearchApp",
            "SearchIndexer", "StartMenuExperienceHost", "RuntimeBroker", "ShellExperienceHost",
            "TextInputHost", "PhoneExperienceHost", "CrossDeviceService", "CrossDeviceResume",
            "DSAService", "nvcontainer", "NVDisplay.Container", "nvsphelper64", "NVIDIA Share",
            "NVIDIA Overlay", "NVIDIA Web Helper", "FvContainer", "Taskmgr", "conhost", "OpenConsole",
            "csrss", "smss", "services", "lsass", "winlogon", "wininit", "fontdrvhost",
            "sihost", "taskhostw", "ctfmon", "dllhost", "WmiPrvSE", "audiodg", "spoolsv",
            "ApplicationFrameHost", "backgroundTaskHost", "UserOOBEBroker", "AggregatorHost",
            "WidgetService", "Widgets", "WidgetBoard", "MicrosoftStartFeedProvider", "LockApp",
            "SystemSettings", "SystemSettingsBroker", "SecurityHealthSystray", "SecurityHealthHost",
            "SecurityHealthService", "SgrmBroker", "CompPkgSrv", "TabTip", "smartscreen",
            "MoUsoCoreWorker", "MusNotifyIcon", "GameBar", "GameBarFTServer",
            "GameBarPresenceWriter", "XboxPcAppFT", "EdgeGameAssist", "FileCoAuth",
            "RtkAudUService64", "igfxEM", "igfxHK", "rundll32", "regsvr32", "msiexec",
            "consent", "WerFault", "wermgr", "dasHost", "uhssvc", "msedgewebview2",
            "WebViewHost", "CefSharp.BrowserSubprocess", "crashpad_handler",
            "steamerrorreporter", "steamerrorreporter64", "cmd", "powershell", "pwsh",
            "wscript", "cscript", "csc", "VBCSCompiler", "SignalRgbRamGuard"
        };

        private bool IsHiddenWindowsSystemBinary(Process p, string rawName)
        {
            if (p.MainWindowHandle != IntPtr.Zero) return false;
            bool isSys;
            if (windowsBgBinaryCache.TryGetValue(rawName, out isSys))
            {
                return isSys;
            }
            isSys = false;
            try
            {
                string file = GetProcessExecutablePath(p);
                if (!string.IsNullOrEmpty(file) && file.StartsWith(windowsFolderPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    isSys = true;
                }
            }
            catch { }
            windowsBgBinaryCache[rawName] = isSys;
            return isSys;
        }

        private static void ResolveCleanAppGroup(string rawName, out string groupName, out bool isPrimary)
        {
            isPrimary = false;
            if (rawName.StartsWith("SignalRgb", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawName, "QtWebEngineProcess", StringComparison.OrdinalIgnoreCase))
            {
                groupName = "SignalRgb";
                isPrimary = string.Equals(rawName, "SignalRgb", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (string.Equals(rawName, "steam", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawName, "steamwebhelper", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawName, "steamservice", StringComparison.OrdinalIgnoreCase))
            {
                groupName = "steam";
                isPrimary = string.Equals(rawName, "steam", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (rawName.StartsWith("Spotify", StringComparison.OrdinalIgnoreCase))
            {
                groupName = "Spotify";
                isPrimary = string.Equals(rawName, "Spotify", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (string.Equals(rawName, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawName, "EpicWebHelper", StringComparison.OrdinalIgnoreCase))
            {
                groupName = "EpicGamesLauncher";
                isPrimary = string.Equals(rawName, "EpicGamesLauncher", StringComparison.OrdinalIgnoreCase);
                return;
            }
            if (string.Equals(rawName, "Battle.net", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(rawName, "BlizzardBrowser", StringComparison.OrdinalIgnoreCase))
            {
                groupName = "Battle.net";
                isPrimary = string.Equals(rawName, "Battle.net", StringComparison.OrdinalIgnoreCase);
                return;
            }
            groupName = rawName;
            isPrimary = true;
        }

        private Dictionary<string, AppGroup> CollectCleanAppGroups()
        {
            Dictionary<string, AppGroup> groups = new Dictionary<string, AppGroup>(StringComparer.OrdinalIgnoreCase);
            try
            {
                int selfId = Process.GetCurrentProcess().Id;
                Process[] procs = Process.GetProcesses();

                foreach (Process p in procs)
                {
                    try
                    {
                        if (p.Id <= 4 || p.Id == selfId) continue;
                        if (p.SessionId != currentSessionId) continue;

                        string rawName = p.ProcessName;
                        if (string.IsNullOrEmpty(rawName)) continue;
                        if (IgnoredSystemProcesses.Contains(rawName)) continue;
                        if (rawName.StartsWith("RAMMonitorWidget", StringComparison.OrdinalIgnoreCase)) continue;
                        if (IsHiddenWindowsSystemBinary(p, rawName)) continue;

                        string groupName;
                        bool isPrimary;
                        ResolveCleanAppGroup(rawName, out groupName, out isPrimary);

                        long ws = p.WorkingSet64;
                        AppGroup grp;
                        if (!groups.TryGetValue(groupName, out grp))
                        {
                            grp = new AppGroup
                            {
                                Name = groupName,
                                TotalBytes = ws,
                                RepProcess = p,
                                HasPrimaryRep = isPrimary && p.MainWindowHandle != IntPtr.Zero
                            };
                            groups[groupName] = grp;
                        }
                        else
                        {
                            grp.TotalBytes += ws;
                            bool candidateBetter = false;
                            if (isPrimary && p.MainWindowHandle != IntPtr.Zero && !grp.HasPrimaryRep)
                            {
                                candidateBetter = true;
                                grp.HasPrimaryRep = true;
                            }
                            else if (!grp.HasPrimaryRep && isPrimary && ws > grp.RepProcess.WorkingSet64)
                            {
                                candidateBetter = true;
                            }
                            if (candidateBetter)
                            {
                                grp.RepProcess = p;
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return groups;
        }

        private void UpdateTopProcesses(ulong totalPhysBytes)
        {
            try
            {
                if (totalPhysBytes == 0) totalPhysBytes = 1;
                Dictionary<string, AppGroup> groups = CollectCleanAppGroups();

                int displayCount = isExpanded ? MaxProcessRows : 3;
                List<AppGroup> sorted = groups.Values.OrderByDescending(g => g.TotalBytes).ToList();
                List<AppGroup> topList = sorted.Take(displayCount).ToList();

                if (watchedApps.Count > 0)
                {
                    List<AppGroup> activeWatched = new List<AppGroup>();
                    foreach (string wName in watchedApps)
                    {
                        AppGroup wGrp;
                        if (groups.TryGetValue(wName, out wGrp))
                        {
                            activeWatched.Add(wGrp);
                        }
                    }
                    activeWatched = activeWatched.OrderByDescending(g => g.TotalBytes).Take(displayCount).ToList();

                    foreach (AppGroup wGrp in activeWatched)
                    {
                        if (!topList.Contains(wGrp))
                        {
                            if (topList.Count < displayCount)
                            {
                                topList.Add(wGrp);
                            }
                            else
                            {
                                for (int r = topList.Count - 1; r >= 0; r--)
                                {
                                    if (!watchedApps.Contains(topList[r].Name))
                                    {
                                        topList[r] = wGrp;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    topList = topList.OrderByDescending(g => g.TotalBytes).ToList();
                }

                for (int i = 0; i < MaxProcessRows; i++)
                {
                    if (i < topList.Count)
                    {
                        AppGroup g = topList[i];
                        bool isWatched = watchedApps.Contains(g.Name);
                        appIcons[i].Source = GetProcessIcon(g.RepProcess);
                        appWatchDots[i].Visibility = isWatched ? Visibility.Visible : Visibility.Collapsed;
                        appNames[i].Text = FormatCompactHudName(g.Name);
                        appNames[i].Foreground = isWatched
                            ? new SolidColorBrush(System.Windows.Media.Color.FromRgb(178, 235, 242))
                            : new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 224, 224));

                        double pct = (g.TotalBytes * 100.0) / totalPhysBytes;
                        double mb = g.TotalBytes / (1024.0 * 1024.0);
                        string memStr = mb >= 1024 ? string.Format("{0:F1}G", mb / 1024.0) : string.Format("{0:F0}M", mb);
                        appMemTexts[i].Text = string.Format("{0} ({1:F1}%)", memStr, pct);
                    }
                    else
                    {
                        appIcons[i].Source = nativeExeShellIcon;
                        appWatchDots[i].Visibility = Visibility.Collapsed;
                        appNames[i].Text = "-";
                        appNames[i].Foreground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(224, 224, 224));
                        appMemTexts[i].Text = "";
                    }
                }
            }
            catch { }
        }

        // Optional Automated GitHub Media Showcase
        private class GifFrameEntry
        {
            public BitmapSource Image;
            public int DelayCs;
        }

        private static BitmapSource CaptureScreenRect(int x, int y, int w, int h)
        {
            using (Bitmap bmp = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h), CopyPixelOperation.SourceCopy);
                }
                IntPtr hBmp = bmp.GetHbitmap();
                try
                {
                    BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(
                        hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally
                {
                    DeleteObject(hBmp);
                }
            }
        }

        private static void SavePng(BitmapSource src, string filePath)
        {
            PngBitmapEncoder enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(src));
            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }

        private static void SaveAnimatedGif89a(List<GifFrameEntry> frames, string filePath)
        {
            if (frames == null || frames.Count == 0) return;
            int w = frames[0].Image.PixelWidth;
            int h = frames[0].Image.PixelHeight;

            using (FileStream fs = new FileStream(filePath, FileMode.Create, FileAccess.Write))
            using (BinaryWriter bw = new BinaryWriter(fs))
            {
                bw.Write(Encoding.ASCII.GetBytes("GIF89a"));
                bw.Write((ushort)w);
                bw.Write((ushort)h);
                bw.Write((byte)0x70);
                bw.Write((byte)0x00);
                bw.Write((byte)0x00);

                bw.Write(new byte[]
                {
                    0x21, 0xFF, 0x0B,
                    (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E',
                    (byte)'2', (byte)'.', (byte)'0',
                    0x03, 0x01, 0x00, 0x00, 0x00
                });

                foreach (GifFrameEntry entry in frames)
                {
                    byte[] single;
                    using (MemoryStream ms = new MemoryStream())
                    {
                        GifBitmapEncoder gEnc = new GifBitmapEncoder();
                        gEnc.Frames.Add(BitmapFrame.Create(entry.Image));
                        gEnc.Save(ms);
                        single = ms.ToArray();
                    }
                    if (single.Length < 20) continue;

                    byte packed = single[10];
                    int gctSize = ((packed & 0x80) != 0) ? (3 * (1 << ((packed & 0x07) + 1))) : 0;
                    int pos = 13 + gctSize;

                    while (pos < single.Length && single[pos] == 0x21)
                    {
                        pos += 2;
                        while (pos < single.Length && single[pos] != 0)
                        {
                            pos += 1 + single[pos];
                        }
                        pos++;
                    }
                    if (pos + 10 >= single.Length || single[pos] != 0x2C) continue;

                    int delay = entry.DelayCs;
                    bw.Write(new byte[]
                    {
                        0x21, 0xF9, 0x04, 0x04,
                        (byte)(delay & 0xFF), (byte)((delay >> 8) & 0xFF),
                        0x00, 0x00
                    });

                    byte localPacked = single[pos + 9];
                    int endPos = (single[single.Length - 1] == 0x3B) ? (single.Length - 1) : single.Length;

                    if ((localPacked & 0x80) == 0 && gctSize > 0)
                    {
                        bw.Write(single, pos, 9);
                        bw.Write((byte)(0x80 | (packed & 0x07)));
                        bw.Write(single, 13, gctSize);
                        bw.Write(single, pos + 10, endPos - (pos + 10));
                    }
                    else
                    {
                        bw.Write(single, pos, endPos - pos);
                    }
                }

                bw.Write((byte)0x3B);
            }
        }

        private void StartMediaShowcase(string outDir)
        {
            try { Directory.CreateDirectory(outDir); } catch { return; }
            showcaseRunning = true;
            bool origExpanded = isExpanded;
            bool origArabic = isArabic;
            bool origTemps = showTemps;
            bool origDisk = showDiskSpace;
            bool origTrans = transparentBackground;
            List<GifFrameEntry> frames = new List<GifFrameEntry>();
            int step = -4;

            double dpiX = 1.5;
            double dpiY = 1.5;
            try
            {
                PresentationSource src = PresentationSource.FromVisual(this);
                if (src != null && src.CompositionTarget != null)
                {
                    dpiX = src.CompositionTarget.TransformToDevice.M11;
                    dpiY = src.CompositionTarget.TransformToDevice.M22;
                }
            }
            catch { }

            int padX = (int)Math.Round(24 * dpiX);
            int padY = (int)Math.Round(20 * dpiY);
            int capX = Math.Max(0, (int)Math.Round(this.Left * dpiX) - padX);
            int capY = Math.Max(0, (int)Math.Round(this.Top * dpiY) - padY);
            int capW = (int)Math.Round((WatchPickerWidth + 48) * dpiX);
            int capH = (int)Math.Round((Math.Max(WatchPickerHeight, 290) + 44) * dpiY);

            int hudW = (int)Math.Round((CompactWidth + 48) * dpiX);
            int hudH = (int)Math.Round((180 + 40) * dpiY);

            DispatcherTimer scTimer = new DispatcherTimer();
            scTimer.Interval = TimeSpan.FromMilliseconds(150);
            scTimer.Tick += (s, e) =>
            {
                try
                {
                    step++;
                    if (step < 0)
                    {
                        if (step == -3)
                        {
                            transparentBackground = true;
                            ApplyBackgroundMode();
                            tutorialSeen = true;
                            ApplyTutorialVisualState();
                            SetShowTemps(true);
                            SetShowDiskSpace(true);
                            CloseAllOverlays();
                            SetExpandedProcesses(false);
                            isUnlockedByAlt = false;
                            SetClickThrough(true);
                            hudH = (int)Math.Round((GetNormalHeight() + 36) * dpiY);
                        }
                        return;
                    }

                    int delayCs = 15;

                    if (step == 2)
                    {
                        BitmapSource tightHud = CaptureScreenRect(capX, capY, hudW, hudH);
                        SavePng(tightHud, System.IO.Path.Combine(outDir, "preview_widget.png"));
                    }
                    else if (step == 4)
                    {
                        delayCs = 70;
                    }
                    else if (step == 5)
                    {
                        isUnlockedByAlt = true;
                        SetClickThrough(false);
                        return;
                    }
                    else if (step == 8)
                    {
                        delayCs = 50;
                    }
                    else if (step == 9)
                    {
                        isArabic = true;
                        OpenWatchOverlay();
                        return;
                    }
                    else if (step == 11)
                    {
                        BitmapSource watchShot = CaptureScreenRect(capX, capY, capW, capH);
                        SavePng(watchShot, System.IO.Path.Combine(outDir, "preview_watch.png"));
                        delayCs = 65;
                    }
                    else if (step >= 13 && step <= 17)
                    {
                        if (watchScroll != null)
                        {
                            watchScroll.ScrollToVerticalOffset((step - 12) * 32.0);
                        }
                        if (step == 17) delayCs = 65;
                    }
                    else if (step == 18)
                    {
                        isArabic = true;
                        OpenSettingsOverlay();
                        return;
                    }
                    else if (step == 20)
                    {
                        BitmapSource setArShot = CaptureScreenRect(capX, capY, capW, capH);
                        SavePng(setArShot, System.IO.Path.Combine(outDir, "preview_settings.png"));
                        delayCs = 75;
                    }
                    else if (step == 21)
                    {
                        isArabic = false;
                        ApplyLanguageStrings();
                        if (showDiskSpace) UpdateDiskDrives();
                        return;
                    }
                    else if (step == 23)
                    {
                        BitmapSource setEnShot = CaptureScreenRect(capX, capY, capW, capH);
                        SavePng(setEnShot, System.IO.Path.Combine(outDir, "preview_settings_en.png"));
                        delayCs = 75;
                    }
                    else if (step == 24)
                    {
                        isArabic = origArabic;
                        ApplyLanguageStrings();
                        if (showDiskSpace) UpdateDiskDrives();
                        CloseAllOverlays();
                        SetExpandedProcesses(true);
                        return;
                    }
                    else if (step == 26)
                    {
                        BitmapSource top8Shot = CaptureScreenRect(capX, capY, capW, capH);
                        SavePng(top8Shot, System.IO.Path.Combine(outDir, "preview_top8.png"));
                        delayCs = 75;
                    }
                    else if (step == 27)
                    {
                        CloseAllOverlays();
                        SetExpandedProcesses(false);
                        isUnlockedByAlt = false;
                        SetClickThrough(true);
                        tutorialSeen = false;
                        ApplyTutorialVisualState();
                        return;
                    }
                    else if (step == 29)
                    {
                        BitmapSource tutShot = CaptureScreenRect(capX, capY, hudW, hudH);
                        SavePng(tutShot, System.IO.Path.Combine(outDir, "preview_tutorial.png"));
                        delayCs = 65;
                    }
                    else if (step == 30)
                    {
                        tutorialSeen = true;
                        ApplyTutorialVisualState();
                        isArabic = origArabic;
                        ApplyLanguageStrings();
                        SetShowTemps(origTemps);
                        SetShowDiskSpace(origDisk);
                        transparentBackground = origTrans;
                        ApplyBackgroundMode();
                        CloseAllOverlays();
                        SetExpandedProcesses(origExpanded);
                        isUnlockedByAlt = false;
                        SetClickThrough(true);
                        return;
                    }

                    BitmapSource frame = CaptureScreenRect(capX, capY, capW, capH);
                    if (step >= 32) delayCs = 85;
                    frames.Add(new GifFrameEntry { Image = frame, DelayCs = delayCs });

                    if (step >= 32)
                    {
                        scTimer.Stop();
                        showcaseRunning = false;
                        SaveSettings();
                        string gifPath = System.IO.Path.Combine(outDir, "preview_demo.gif");
                        string donePath = System.IO.Path.Combine(outDir, "capture_done.txt");
                        ThreadPool.QueueUserWorkItem(_ =>
                        {
                            try
                            {
                                SaveAnimatedGif89a(frames, gifPath);
                                File.WriteAllText(donePath, "OK " + frames.Count);
                            }
                            catch (Exception ex)
                            {
                                try { File.WriteAllText(donePath, "ERR " + ex.Message); } catch { }
                            }
                        });
                    }
                }
                catch { }
            };
            scTimer.Start();
        }
    }
}
