using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using static keyupMusic4.Native;
using Point = System.Drawing.Point;
using RECT = keyupMusic4.Native.RECT;

namespace keyupMusic4
{
    public partial class Common
    {
        public const string keyupMusic = "keyupMusic";
        public static readonly string keyupMusicexe = LoadPath("Path.keyupMusicSln", "C:\\Users\\bu\\source\\repos\\keyupMusic4\\keyupMusic4.sln");
        public const string AppName = "keyupMusic4";
        public const string scrcpy = "scrcpy";
        public const string ShapeofDreams = "Shape of Dreams";
        public const string TrialsSurvivors = "Trials Survivors";
        public const string kmRead = "Read";
        public const string OpenWith = "OpenWith";
        public const string _哔哩哔哩 = "哔哩哔哩";
        public const string PotPlayerMini64 = "PotPlayerMini64";
        public const string QuickLook = "QuickLook";
        public const string msedgewebview2 = "msedgewebview2";
        public const string ShellExperienceHost = "ShellExperienceHost";
        public const string SIBJumpView = "SIBJumpView";
        public const string ElecHead = "ElecHead";
        public const string Windblown = "Windblown";
        public const string ACPhoenix = "ACPhoenix";
        public const string Dragonest = "DragonestGameLauncher";
        public const string mhtab = "mhtab";
        public const string mhmain = "mhmain";
        public const string devenv = "devenv";
        public static readonly string devenvexe3 = LoadPath("Path.devenv", "C:\\Program Files\\Microsoft Visual Studio\\2022\\Community\\Common7\\IDE\\devenv.exe");
        public static readonly string devenvexe = LoadPath("Path.devenv", "C:\\Program Files\\Microsoft Visual Studio\\18\\Community\\Common7\\IDE\\devenv.exe");
        public const string WeChat = "Weixin"; //"WeChat";
        public const string douyin = "douyin";
        public const string msedge = "msedge";
        public const string chrome = "chrome";
        public const string KingOfHill = "KingOfHill";
        public const string Taskmgr = "Taskmgr";
        public const string explorer = "explorer";
        public static readonly string explorerexe = LoadPath("Path.explorer", "C:\\Windows\\explorer.exe");
        public const string SearchHost = "SearchHost";
        public const string QQMusic = "QQMusic";
        public const string HuyaClient = "HuyaClient";
        public const string QyClient = "QyClient";
        public const string ApplicationFrameHost = "ApplicationFrameHost";
        public const string QQLive = "QQLive";
        public const string vlc = "vlc";
        public const string v2rayN = "v2rayN";
        public const string Thunder = "Thunder";
        public const string VSCode = "Code";
        public const string AIoT = "AIoT IDE";
        public const string StartMenuExperienceHost = "StartMenuExperienceHost";
        public const string RadeonSoftware = "RadeonSoftware";
        public const string Glass = "Glass";
        public const string Glass2 = "Illusions";
        public const string Glass3 = "Glass Masquerade 3";
        public const string steam = "steamwebhelper";
        public const string steam2 = "steam";
        public const string Human = "Human";
        public const string ItTakesTwo = "ItTakesTwo";
        public const string Ghostrunner2 = "Ghostrunner2-Win64-Shipping";
        public const string bilibili = "bilibili";
        public const string UnlockingWindow = "UnlockingWindow";
        public const string LockApp = "LockApp";
        public const string err = "err";
        public const string WeChatAppEx = "WeChatAppEx";
        public const string cs2 = "cs2";
        public const string PowerToysCropAndLock = "PowerToys.CropAndLock";
        public const string spacedeskServiceTray = "spacedeskServiceTray";
        public const string Broforce_beta = "Broforce_beta";
        public const string oriwotw = "oriwotw";
        public const string LosslessScaling = "LosslessScaling";
        public static readonly string LosslessScalingexe = LoadPath("Path.losslessScaling", "C:\\Program Files (x86)\\Steam\\steamapps\\common\\Lossless Scaling\\LosslessScaling.exe");
        public const string wemeetapp = "wemeetapp";
        public const string SplitFiction = "SplitFiction";
        public const string gcc = "GCC";
        public static readonly string gccexe = LoadPath("Path.gcc", "C:\\Program Files\\GIGABYTE\\Control Center\\GCC.exe");
        public const string TwinkleTray = "Twinkle Tray";
        public static readonly string TwinkleTrayexe = LoadPath("Path.twinkleTray", "C:\\Users\\bu\\AppData\\Local\\Programs\\twinkle-tray\\Twinkle Tray.exe");
        public const string androidstudio = "studio64";
        public const string cloudmusic = "cloudmusic";
        public static readonly string cloudmusicexe = LoadPath("Path.cloudmusic", "C:\\Program Files (x86)\\Netease\\CloudMusic\\cloudmusic.exe");
        public const string clashverge = "clash-verge";
        public static readonly string clashvergeexe = LoadPath("Path.clashVerge", "C:\\Program Files\\Clash Verge\\clash-verge.exe");
        public const string FolderView = "FolderView";
        public const string RSG = "RSG-Win64-Shipping";
        public const string b1 = "b1-Win64-Shipping";
        public const string KingdomRush = "Kingdom Rush";
        public const string KingdomRush1 = "Kingdom Rush";
        public const string KingdomRushFrontiers = "Kingdom Rush Frontiers";
        public const string Kingdom = "Kingdom Rush Vengeance";
        public const string Kingdom5 = "Kingdom Rush Alliance";
        public const string Progman = "Progman";
        public static readonly string lz_image_downloadexe = LoadPath("Path.lzImageDownload", "C:\\Users\\bu\\source\\repos\\lz_image_download\\bin\\Debug\\net8.0\\lz_image_download.exe");
        public const string PhotoApps = "PhotoApps";
        public const string BandiView = "Honeyview";
        public const string Honeyview = "Honeyview";
        public const string lz_image_download = "lz_image_download";

        public const string acer = "acer";
        public const string acerdevice = "VID_320F&PID_5088&MI_00";

        public const string logi = "logi";
        public const string logidevice = "_Dev_VID&02046d_PID&b034_REV";

        public const string coocaa = "coocaa";
        public const string coocaadevice = "_Dev_VID&010094_PID&0013_REV";

        public const string airkeyboard = "airkeyboard";
        public const string airkeyboarddevice = "VID_1915&PID_1025";

        public const string airmouse = "airmouse";
        public const string airmousedevice = "VID_1915&PID_1025&MI_03&Col01#7";

        public const string numberric = "numberric";
        public const string numberricdevice = "VID_1EA7&PID_0166&MI_00#7";

        public static string ProcessName = "";
        public static string ProcessTitle = "";

        /// <summary>从 config.txt 读取路径配置，未配置时回退到默认值（重构前硬编码路径）。</summary>
        private static string LoadPath(string key, string defaultValue)
        {
            try
            {
                var v = GetConfigValue(key);
                return string.IsNullOrWhiteSpace(v) ? defaultValue : v;
            }
            catch
            {
                return defaultValue;
            }
        }

        /// <summary>坐标/分辨率适配的设计基准分辨率（默认 2560x1440，可在 config.txt 覆盖）。</summary>
        public static readonly int DesignWidth = LoadInt("Screen.designWidth", 2560);
        public static readonly int DesignHeight = LoadInt("Screen.designHeight", 1440);

        private static int LoadInt(string key, int defaultValue)
        {
            try
            {
                var v = GetConfigValue(key);
                return int.TryParse(v, out var r) ? r : defaultValue;
            }
            catch { return defaultValue; }
        }
        public static string ProcessPath = "";
        public static ProcessWrapper processWrapper;
        public static bool iswinopen { get { return new[] { StartMenuExperienceHost, SearchHost }.Contains(ProcessName); } }
        public static async Task FreshProcessName2(bool force = false)
        {
            FreshProcessName(force);
            await Task.Delay(10);
            FreshProcessName(force);
            await Task.Delay(100);
            FreshProcessName(force);
            await Task.Delay(1000);
            FreshProcessName(force);
        }
        private static string FreshProcessName(bool force = false)
        {
            IntPtr hwnd = Native.GetForegroundWindow(); // 获取当前活动窗口的句柄
            if (force) hwnd = Native.WindowFromPoint(Position);
            if (hwnd == IntPtr.Zero) return "";
            if (!ProcessMap.ContainsKey(hwnd))
                ProcessMap[hwnd] = new ProcessWrapper(hwnd);
            FreshProcessNameByMap(hwnd);
            return ProcessName;
        }
        public static HashSet<string> refreshTitleList = new HashSet<string> { msedge, chrome, Honeyview, };
        public static void FreshProcessNameByMap(IntPtr hwnd)
        {
            if (ProcessMap.ContainsKey(hwnd))
            {
                Common.ProcessName = ProcessMap[hwnd].name;
                ProcessTitle = ProcessMap[hwnd].title;
                ProcessPath = ProcessMap[hwnd].path;
                if (refreshTitleList.Contains(ProcessName))
                {
                    ProcessTitle = GetWindowTitle(hwnd);
                    ProcessMap[hwnd].title = ProcessTitle;
                }
                processWrapper = ProcessMap[hwnd];
            }
        }
        public static void FreshProcessNameByMap()
        {
            IntPtr hwnd = Native.GetForegroundWindow(); // 获取当前活动窗口的句柄
            if (ProcessMap.ContainsKey(hwnd))
            {
                Common.ProcessName = ProcessMap[hwnd].name;
                ProcessTitle = ProcessMap[hwnd].title;
                ProcessPath = ProcessMap[hwnd].path;
                if (refreshTitleList.Contains(ProcessName))
                {
                    ProcessTitle = GetWindowTitle(hwnd);
                    ProcessMap[hwnd].title = ProcessTitle;
                }
                processWrapper = ProcessMap[hwnd];
            }
        }
        public static bool IsDiffProcess()
        {
            IntPtr hwnd = Native.GetForegroundWindow();
            IntPtr point_hwnd = GetPointProcessHwnd();
            if (hwnd == point_hwnd) return false;
            if (ProcessMap.ContainsKey(hwnd) && ProcessMap.ContainsKey(point_hwnd))
                if (ProcessMap[hwnd].name == ProcessMap[point_hwnd].name)
                    return false;
            return true;
        }
        public static string GetPointName()
        {
            IntPtr hWnd = Native.WindowFromPoint(Position);
            var aaa = GetWindowName(hWnd);
            return aaa;
        }
        public static string GetPointTitle()
        {
            IntPtr hWnd = Native.WindowFromPoint(Position);
            var aaa = GetWindowTitle(hWnd);
            return aaa;
        }
        public static IntPtr GetPointProcessHwnd()
        {
            IntPtr hwnd = Native.WindowFromPoint(Position);
            if (!ProcessMap.ContainsKey(hwnd))
                ProcessMap[hwnd] = new ProcessWrapper(hwnd);
            return hwnd;
        }
        public static string GetWindowName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "";
            // 优先用 ProcessMap 缓存，同一窗口只查一次进程，避免高频创建 Process 对象
            if (!ProcessMap.ContainsKey(hwnd))
            {
                try { ProcessMap[hwnd] = new ProcessWrapper(hwnd); }
                catch (Exception) { return ""; }
            }
            return ProcessMap.TryGetValue(hwnd, out var wrapper) ? wrapper?.name ?? "" : "";
        }
        public static bool is_douyin()
        {
            return ProcessName == douyin || (ProcessName == msedge && ProcessTitle?.IndexOf("抖音") >= 0) || (ProcessName == chrome && ProcessTitle?.IndexOf("抖音") >= 0);
        }
        public static bool is_steam_game()
        {
            return ProcessPath != null && ProcessPath.Contains(steam2) && ProcessName != steam && ProcessName != LosslessScaling;
        }

        public static ConcurrentDictionary<IntPtr, ProcessWrapper> ProcessMap = new ConcurrentDictionary<IntPtr, ProcessWrapper>();
        public class ProcessWrapper
        {
            public string name { get; set; }
            public string title { get; set; }
            public string path { get; set; }
            public string classname { get; set; }

            public ProcessWrapper(IntPtr hwnd)
            {
                uint processId;
                Native.GetWindowThreadProcessId(hwnd, out processId);

                if (processId == 0) return;
                StringBuilder className = new StringBuilder(256);
                GetClassName(hwnd, className, className.Capacity);
                string classNameStr = className.ToString();

                Process process = Process.GetProcessById((int)processId);
                this.name = process.ProcessName;
                this.title = GetWindowTitle(hwnd);
                this.path = process.MainModule.FileName;
                this.classname = classNameStr;
                process.Dispose();
            }
            public override string ToString()
            {
                return this.name + " " + this.title + " " + this.path + " " + this.classname;
            }
        }

        public static void FocusPointProcess()
        {
            IntPtr hwnd = GetPointProcessHwnd();
            SetForegroundWindow(hwnd);
            FreshProcessNameByMap(hwnd);
            CleanMouseState();
        }
        public static bool FocusProcessSimple(string procName)
        {
            IntPtr current_hwnd = GetForegroundWindow();
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = IntPtr.Zero;
                hWnd = objProcesses[0].MainWindowHandle;
                if (current_hwnd == hWnd)
                    return true;
                SetForegroundWindow(objProcesses[0].MainWindowHandle);
                FreshProcessNameByMap(objProcesses[0].MainWindowHandle);
                return true;
            }
            return false;
        }
        public static bool FocusProcess(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return false;
            SetForegroundWindow(hwnd);
            FreshProcessNameByMap();
            return false;
        }
        public static bool FocusProcess2(string procName, bool front = true)
        {
            IntPtr current_hwnd = GetForegroundWindow(); // 获取当前活动窗口的句柄
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = IntPtr.Zero;
                hWnd = objProcesses[0].MainWindowHandle;
                if (current_hwnd == hWnd)
                    return true;
                ShowWindow((hWnd), SW.SW_RESTORE);
                if (procName != Dragonest && procName != chrome && procName != devenv)
                    ShowWindowAsync(new HandleRef(null, hWnd), (int)SW.SW_RESTORE);
                if (!front) return true;
                SetForegroundWindow(objProcesses[0].MainWindowHandle);
                FreshProcessNameByMap();
                if (ProcessName != procName) ProcessRun(procName);

                return true;
            }
            return false;
        }
        public static bool FocusProcess(string procName, bool front = true)
        {
            IntPtr current_hwnd = GetForegroundWindow(); // 获取当前活动窗口的句柄
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = IntPtr.Zero;
                hWnd = objProcesses[0].MainWindowHandle;
                if (current_hwnd == hWnd)
                    return true;
                if (!front) return true;
                SetForegroundWindow(objProcesses[0].MainWindowHandle);
                FreshProcessNameByMap();
                if (ProcessName != procName) ProcessRun(procName);

                return true;
            }
            return false;
        }
        public static bool TryFocusProcess(string process)
        {
            var flag = ExistProcess(process);
            if (flag)
                if (process == ProcessName)
                    HideProcess(process);
                else
                    FocusProcess(process);
            return flag;
        }
        public static IntPtr GetProcessID(string procName)
        {
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                if (objProcesses[0].MainWindowHandle == IntPtr.Zero)
                {
                    for (int i = 1; i < objProcesses.Length; i++)
                    {
                        if (objProcesses[i].MainWindowHandle != IntPtr.Zero)
                            return objProcesses[i].MainWindowHandle;
                    }
                }
                return objProcesses[0].MainWindowHandle;
            }
            return nint.Zero;
        }
        public static bool SetWindowTitle(string window, string title)
        {
            string targetClassName = window;
            IntPtr hWnd = GetProcessID(targetClassName);
            bool result = SetWindowText(hWnd, title);
            return result;
        }
        public static bool SetWindowTitle2(string window)
        {
            string targetClassName = window;
            IntPtr hWnd = GetProcessID(targetClassName);
            if (hWnd == IntPtr.Zero) return false;

            string title = GetWindowTitle(hWnd);
            string name = ExtractStreamerName(title);

            // 取不到名字就原样不动。以前这里不管三七二十一就 SetWindowText，
            // ExtractStreamerName 返回空（比如标题里有三个以上汉字、或者根本没有"主播"）
            // 时就把 Chrome 的标题写成 "" —— 就是"标题被清空"的来源。
            if (string.IsNullOrWhiteSpace(name) || name == title) return false;

            return SetWindowText(hWnd, name);
        }
        public static bool SetWindowTitle3(string window)
        {
            string targetClassName = window;
            IntPtr hWnd = GetProcessID(targetClassName);
            string title = GetWindowTitle(hWnd);
            if (title == null || title == "") return false;
            if (title.IndexOf("(") > 0)
                title = title.Substring(0, title.IndexOf("(") - 1);
            else if (title.IndexOf("-") > 0)
                title = title.Substring(0, title.IndexOf("-") - 1);
            bool result = SetWindowText(hWnd, title);
            return result;
        }
        public static IntPtr SGetWindowTitle()
        {
            // 只取前台窗口句柄。这里以前会顺手 SetWindowText(hWnd, "")，
            // 于是"拖 Chrome 到屏幕左右边缘松手"这条手势每次都把 Chrome 标题清空 —— 已去掉。
            return GetForegroundWindow();
        }
        public static bool SetWindowTitle()
        {
            IntPtr hWnd = GetForegroundWindow();
            bool result = SetWindowText(hWnd, "");
            return result;
        }
        public static bool ExistProcess(string procName, bool front = false)
        {
            Process[] objProcesses = Process.GetProcessesByName(procName);
            foreach (Process proc in objProcesses)
            {
                if (!front || proc.MainWindowHandle != 0)
                    return true;
            }
            return false;
        }

        public static void HideProcess()
        {
            IntPtr hwnd = GetForegroundWindow(); // 获取当前活动窗口的句柄
            Native.ShowWindow(hwnd, Native.SW.SW_MINIMIZE);
        }

        public static void HideProcess(bool force)
        {
            IntPtr hwnd = GetForegroundWindow(); // 获取当前活动窗口的句柄
            var sw = SW.SW_MINIMIZE;
            if (force) sw = SW.SW_HIDE;
            else if (GetPointName().Contains(Common.AppName)) sw = SW.SW_HIDE;
            Native.ShowWindow(hwnd, sw);
        }

        public static void HideProcess(string procName)
        {
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = objProcesses[0].MainWindowHandle;
                Native.ShowWindow(hWnd, Native.SW.SW_MINIMIZE);
            }
        }

        public static IntPtr MainHandle(string procName)
        {
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                return objProcesses[0].MainWindowHandle;
            }
            return 0;
        }

        public static void HideProcess2(string procName)
        {
            IntPtr hWnd = MainHandle(procName);

            RECT windowRect;
            GetWindowRect(hWnd, out windowRect);

            var small = windowRect.Left == 2550 && windowRect.Top == 290;
            if (small) return;

            ShowWindow(hWnd, SW.SW_MINIMIZE);

            Task.Run(() =>
            {
                int tick = 200;
                for (int i = 0; i < 2000 / tick; i++)
                {
                    IntPtr hWnd = MainHandle(procName);

                    RECT windowRect;
                    GetWindowRect(hWnd, out windowRect);
                    Sleep(tick);
                    if (windowRect.Left > -10000)
                    {
                        CloseProcess(procName);
                        return;
                    }
                }
            });





        }

        public static void HideProcess3(string procName)
        {
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = objProcesses[0].MainWindowHandle;
                ShowWindow(hWnd, SW.SW_MINIMIZE);
            }
        }

        public static void HomeProcess(string procName)
        {
            IntPtr hwnd = GetForegroundWindow();
            FocusProcessSimple(procName);
            press(Keys.BrowserHome, 100);
            FocusProcess(hwnd);
        }
        public static void CloseProcess(string procName)
        {
            if (ProcessName == Common.mhtab) return;
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = objProcesses[0].MainWindowHandle;
                PostMessage(hWnd, (uint)WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                objProcesses[0].Kill();
            }
        }
        public static void CloseProcess2(string procName)
        {
            if (ProcessName == Common.mhtab) return;
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                IntPtr hWnd = objProcesses[0].MainWindowHandle;
                PostMessage(hWnd, (uint)WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
        }
        public static void RestartProcess(string procName, string exe)
        {
            if (ProcessName == Common.mhtab) return;
            CloseProcess(procName);
            ProcessRun(exe);
        }

        public static void CloseProcessFoce(string procName)
        {
            if (ProcessName == Common.mhtab) return;
            Process[] objProcesses = Process.GetProcessesByName(procName);
            if (objProcesses.Length > 0)
            {
                foreach (Process proc in objProcesses)
                {
                    proc.Kill();
                }
            }
        }
        /// <summary>
        /// 关闭当前前台窗口，并把前台交给 z 序里紧挨着的下一个用户窗口。
        /// 不做这一步时，窗口一销毁 Windows 会把前台丢给桌面（Progman），
        /// 按下关闭键就会"跳回桌面"而不是回到背后的那个程序。
        /// </summary>
        public static void CloseProcess()
        {
            if (ProcessName == Common.mhtab) return;
            IntPtr hwnd = Native.GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return;
            if (IsDesktopClassWindow(hwnd)) return;   // 前台本来就是桌面，没有可关闭的程序

            // 必须趁窗口还活着时算好接手的窗口，销毁之后就找不到它了
            IntPtr next = FindNextForegroundWindow(hwnd);

            // 先切到下一个窗口，再关闭当前窗口：
            // 这样关闭动作发生在一个已失去前台的窗口上，桌面不会被拉到最前面
            if (next != IntPtr.Zero) ActivateWindow(next);

            PostMessage(hwnd, (uint)WM_CLOSE, IntPtr.Zero, IntPtr.Zero);

            if (next == IntPtr.Zero) return;

            // 有些程序（Chromium / Electron 系）在关闭过程中会自己抢前台，
            // 稍后再补一次；只在"前台还是桌面/已关闭窗口"时才动手，避免干扰用户接下来的操作
            System.Threading.Tasks.Task.Run(() =>
            {
                System.Threading.Thread.Sleep(150);
                try
                {
                    IntPtr fgNow = Native.GetForegroundWindow();
                    if (fgNow == next) return;
                    if (fgNow == IntPtr.Zero || fgNow == hwnd || IsDesktopClassWindow(fgNow))
                        ActivateWindow(next);
                }
                catch { }
            });
        }

        /// <summary>沿 z 序往下找第一个能接前台的窗口。先按有标题的窗口找，找不到再放宽条件。</summary>
        public static IntPtr FindNextForegroundWindow(IntPtr from)
        {
            uint selfPid = (uint)Process.GetCurrentProcess().Id;

            IntPtr h = Native.GetWindow(from, Native.GW_HWNDNEXT);
            while (h != IntPtr.Zero)
            {
                if (IsSwitchTarget(h, selfPid, true)) return h;
                h = Native.GetWindow(h, Native.GW_HWNDNEXT);
            }

            h = Native.GetWindow(from, Native.GW_HWNDNEXT);
            while (h != IntPtr.Zero)
            {
                if (IsSwitchTarget(h, selfPid, false)) return h;
                h = Native.GetWindow(h, Native.GW_HWNDNEXT);
            }
            return IntPtr.Zero;
        }

        private static bool IsSwitchTarget(IntPtr hWnd, uint selfPid, bool requireTitle)
        {
            if (hWnd == IntPtr.Zero || !Native.IsWindow(hWnd)) return false;
            if (!Native.IsWindowVisible(hWnd)) return false;
            if (Native.IsIconic(hWnd)) return false;          // 最小化的窗口不接前台
            if (IsDesktopClassWindow(hWnd)) return false;     // 桌面 / 任务栏 / 开始菜单

            uint pid;
            Native.GetWindowThreadProcessId(hWnd, out pid);
            if (pid == selfPid) return false;                 // 本程序的窗体（含微亮键盘窗）

            int ex = Native.GetWindowLong(hWnd, Native.GWL_EXSTYLE);
            if ((ex & Native.WS_EX_TOOLWINDOW) != 0) return false;   // 工具窗不进 Alt+Tab
            if ((ex & Native.WS_EX_NOACTIVATE) != 0) return false;   // 不可激活的浮层

            if (requireTitle && Native.GetWindowTextLength(hWnd) == 0) return false;

            if (!requireTitle)
            {
                // 放宽时也别捡到那些一两百像素的小浮窗
                var r = new RECT();
                if (!Native.GetWindowRect(hWnd, out r)) return false;
                if (r.Right - r.Left < 200 || r.Bottom - r.Top < 120) return false;
            }
            return true;
        }

        private static readonly string[] DesktopWindowClasses =
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd",
            "WindowsShell.Manifestation", "TaskListThumbnailWnd", "DV2ControlHost"
        };

        private static bool IsDesktopClassWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return false;
            var sb = new StringBuilder(256);
            if (Native.GetClassName(hWnd, sb, sb.Capacity) == 0) return false;
            string cls = sb.ToString();
            foreach (var c in DesktopWindowClasses)
                if (string.Equals(cls, c, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>把窗口切到前台。后台进程直接调 SetForegroundWindow 会被前台锁拒绝，附加到当前前台线程再试。</summary>
        public static bool ActivateWindow(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero || !Native.IsWindow(hWnd)) return false;

            if (Native.IsIconic(hWnd)) Native.ShowWindow(hWnd, SW.SW_RESTORE);
            if (Native.SetForegroundWindow(hWnd)) return true;

            IntPtr fg = Native.GetForegroundWindow();
            uint fgPid;
            uint fgThread = Native.GetWindowThreadProcessId(fg, out fgPid);
            uint curThread = Native.GetCurrentThreadId();

            bool attached = false;
            if (fgThread != 0 && fgThread != curThread)
                attached = Native.AttachThreadInput(curThread, fgThread, true);
            try
            {
                Native.ShowWindow(hWnd, SW.SW_RESTORE);
                Native.SetForegroundWindow(hWnd);
                Native.SetFocus(hWnd);
                if (Native.GetForegroundWindow() != hWnd)
                    Native.SwitchToThisWindow(hWnd, true);   // 兜底
            }
            finally
            {
                if (attached) Native.AttachThreadInput(curThread, fgThread, false);
            }
            return Native.GetForegroundWindow() == hWnd;
        }
        public static string GetWindowTitle()
        {
            IntPtr hwnd = Native.GetForegroundWindow(); // 获取当前活动窗口的句柄

            string windowTitle = GetWindowTitle(hwnd);

            return windowTitle;
        }
        public static string GetWindowTitle(IntPtr hWnd)
        {
            const int nChars = 256;
            StringBuilder Buff = new StringBuilder(nChars);
            if (Native.GetWindowText(hWnd, Buff, nChars) > 0)
            {
                return Buff.ToString();
            }
            return "";
        }

        public static Point ProcessPosition(string pro)
        {
            IntPtr targetWindowHandle = GetProcessID(pro);

            if (targetWindowHandle != IntPtr.Zero)
            {
                RECT rect;
                GetWindowRect(targetWindowHandle, out rect);
                return new Point(rect.Left, rect.Top);
            }
            return new Point(0, 0);
        }
        public static bool Deven_runing()
        {
            return (ProcessTitle?.IndexOf("正在运行") >= 0 || ProcessTitle == "");
        }


        public static void bland_title()
        {
            //SetWindowTitle3(Common.devenv);
            //SetWindowTitle3(Common.VSCode);
            SetWindowTitle2(Common.chrome);
            //SetWindowTitle(Common.PowerToysCropAndLock, "");
        }
        public static bool IsDesktopFocused()
        {
            if (ProcessName != explorer) return false;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;

                // 以「前台窗口的顶层根窗口」判定：
                // 桌面（含图标视图 SysListView32 / SHELLDLL_DefView、壁纸层）的根是 Progman 或 WorkerW；
                // 资源管理器文件夹窗口的根是 CabinetWClass，任务栏是 Shell_TrayWnd —— 都不算桌面。
                IntPtr root = GetAncestor(fg, GA_ROOT);
                if (root == IntPtr.Zero) root = fg;

                StringBuilder cls = new StringBuilder(256);
                GetClassName(root, cls, cls.Capacity);
                string rootClass = cls.ToString();

                if (rootClass == "Progman" || rootClass == "WorkerW") return true;

                // 任务栏「显示桌面」按钮的边界场景：前台是任务栏且鼠标贴屏幕最底
                return rootClass == "Shell_TrayWnd" && Position.Y == screenHeight1;
            }
            catch
            {
                return false;
            }
        }
        public static bool is_lizhi => (ProcessTitle.Contains("荔枝") && !ProcessTitle.Contains("分类"));
        public static bool is_tran_powertoy = false;
        public static int is_tran_alpha { get => AppState.is_tran_alpha; set => AppState.is_tran_alpha = value; }
        public static bool is_tran_powertoy2 { get => AppState.is_tran_powertoy2; set => AppState.is_tran_powertoy2 = value; }
        public static string is_tran_process { get => AppState.is_tran_process; set => AppState.is_tran_process = value; }

        private const double BytesToMB = 1024 * 1024; // 1MB = 1048576字节
        public static string CounterName;
        public static float GetUsage(string TargetProcessName, string usageName = "Thread Count")
        {
            var processes = Process.GetProcessesByName(TargetProcessName);
            if (!processes.Any())
                return -1;

            if (string.IsNullOrEmpty(CounterName))
            {

                Task.Run(() =>
                {
                    var category = new PerformanceCounterCategory("Process");
                    var counterNames = category.GetCounters(processes[0].ProcessName)
                        .Select(c => c.CounterName)
                        .ToList();
                    CounterName = counterNames.FirstOrDefault(name => name.Contains(usageName));
                });
                return -2;

            }

            // 创建性能计数器并获取值
            using (var counter = new PerformanceCounter("Process", CounterName, processes[0].ProcessName, true))
            {
                if (counter.NextValue() == 0)
                {
                    counter.NextValue();
                    Thread.Sleep(100);
                }

                float value = counter.NextValue();
                if (value > 10000)
                    value = (float)Math.Round(value / BytesToMB, 2);

                Console2.WriteLine($"{TargetProcessName} {value} MB/s");
                return (float)value;
            }
        }
    }
}
