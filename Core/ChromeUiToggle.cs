using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Automation;
using static keyupMusic4.Native;

namespace keyupMusic4
{
    /// <summary>
    /// 切换浏览器顶部那两行“不属于网页”的东西：标题栏（最小化/最大化/关闭）、标签栏、前进后退/地址栏。
    ///
    /// 思路：这两行是浏览器画在自己客户区顶部的，改样式删不掉（F11 全屏在本机又是“能进不能退”），
    /// 所以改成整体挪窗口——把窗口上移“网页顶 - 窗口顶”这段距离，同时把高度补上，
    /// 网页内容就顶到屏幕上沿，那两行跑到屏幕外；恢复时按存档的位置摆回去。
    /// 全程只改窗口位置/尺寸，不动样式，浏览器不会因此把自己藏起来。
    /// </summary>
    public static class ChromeUiToggle
    {
        private const uint MONITOR_DEFAULTTONEAREST = 2;

        /// <summary>
        /// 跳过 WM_WINDOWPOSCHANGING 通知。窗口默认有个“最大跟踪尺寸”（本机实测 屏高+20），
        /// 超过就被夹回去，底部会露出一条桌面；带上这个标志才能把窗口拉成整屏高。
        /// </summary>
        private const uint SWP_NOSENDCHANGING = 0x0400;

        /// <summary>隐藏前的位置，用来精确还原。只在内存里，程序重启后走“没有存档”的兜底逻辑。</summary>
        private sealed class Snapshot
        {
            public IntPtr Hwnd;
            public RECT Bounds;      // 隐藏前的普通窗口位置（最大化时取还原后的位置）
            public bool Zoomed;      // 隐藏前是不是最大化
            public int PageOffset;   // 窗口顶到网页顶的距离
            public int OriginalDocTop;
        }

        private static Snapshot _hidden;

        /// <summary>
        /// 切换浏览器的界面行。keyword 匹配窗口标题（空 = 自动挑前台或最大的窗口）。
        /// 返回中文状态，形如「已隐藏界面（窗口 0,-121 2560x1460，网页顶 y=0）」。
        /// </summary>
        public static string Toggle(string keyword = "")
        {
            IntPtr hwnd = FindChromeWindow(keyword);
            if (hwnd == IntPtr.Zero)
            {
                Log.log("ChromeUiToggle: 未找到浏览器窗口");
                return "未找到浏览器窗口";
            }

            if (_hidden != null && _hidden.Hwnd == hwnd && IsWindow(hwnd)) return Restore();

            RECT rect;
            if (!GetWindowRect(hwnd, out rect)) return "读不到窗口位置";

            MONITORINFO mi = MonitorOf(hwnd);

            // 浏览器自己已经全屏（用户按了 F11）：这种状态程序侧退不回来，不掺和
            int style = GetWindowLong(hwnd, GWL_STYLE);
            if ((style & WS_CAPTION) == 0
                && rect.Left <= mi.rcMonitor.Left && rect.Top <= mi.rcMonitor.Top
                && rect.Right >= mi.rcMonitor.Right && rect.Bottom >= mi.rcMonitor.Bottom)
            {
                return "浏览器正处于全屏（F11），请先按 F11 或 Esc 退出全屏";
            }

            // 没有存档但窗口却是“向上溢出”的样子：程序重启过，只能按最大化兜底还原
            if (!IsZoomed(hwnd) && rect.Top < mi.rcMonitor.Top)
            {
                Log.log($"ChromeUiToggle: 没有存档但窗口向上溢出 rect={rect.Left},{rect.Top}，按最大化还原");
                ShowWindow(hwnd, SW.SW_SHOWMAXIMIZED);
                return "已恢复界面（没有存档，按最大化还原）";
            }

            if (IsIconic(hwnd)) return "浏览器已经最小化，先还原窗口再切换";

            bool zoomed = IsZoomed(hwnd);
            int originalDocTop = PageTop(hwnd);

            if (zoomed)
            {
                // 最大化窗口不接受自定义位置/尺寸，先退成普通窗口
                ShowWindow(hwnd, SW.SW_RESTORE);
                Sleep(200);
            }

            RECT r;
            if (!GetWindowRect(hwnd, out r)) return "读不到窗口位置";

            int pageOffset = MeasurePageOffset(hwnd, r.Top);
            if (pageOffset <= 0)
            {
                RestoreZoomIfNeeded(hwnd, zoomed);
                Log.log($"ChromeUiToggle: 读不到网页区域 rect={r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top}");
                return "读不到网页区域（UIA 拿不到页面），没有改动";
            }

            int monLeft = mi.rcMonitor.Left;
            int monTop = mi.rcMonitor.Top;
            int monW = mi.rcMonitor.Right - mi.rcMonitor.Left;
            int monH = mi.rcMonitor.Bottom - mi.rcMonitor.Top;

            // 上移 offset + 补高度，把网页顶压到屏幕上沿
            int y = monTop - pageOffset;
            SetWindowPos(hwnd, IntPtr.Zero, monLeft, y, monW, monH + pageOffset,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED | SWP_NOSENDCHANGING);
            Sleep(220);

            // 带上 SWP_NOSENDCHANGING 才能突破“最大跟踪尺寸”（否则底部会留下一条桌面），
            // 下面再按网页实际位置做几轮校正，防止不同 DPI / 浏览器版本差几像素
            int docTop = PageTop(hwnd);
            for (int i = 0; i < 3 && docTop != int.MinValue; i++)
            {
                int diff = docTop - monTop;
                if (Math.Abs(diff) <= 2) break;
                y -= diff;
                SetWindowPos(hwnd, IntPtr.Zero, monLeft, y, monW, monH + pageOffset,
                    SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSENDCHANGING);
                Sleep(200);
                docTop = PageTop(hwnd);
            }

            RECT rf;
            GetWindowRect(hwnd, out rf);
            docTop = PageTop(hwnd);

            if (docTop == int.MinValue || Math.Abs(docTop - monTop) > 3)
            {
                // 没达到预期就立刻摆回去，绝不把窗口留在半截状态
                Log.log($"ChromeUiToggle: 隐藏失败 docTop={docTop} 期望={monTop} rect={rf.Left},{rf.Top} {rf.Right - rf.Left}x{rf.Bottom - rf.Top}");
                SetWindowPos(hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top,
                    SWP_NOZORDER | SWP_NOACTIVATE);
                RestoreZoomIfNeeded(hwnd, zoomed);
                return $"隐藏失败（网页顶 y={docTop}，期望 {monTop}），已还原";
            }

            _hidden = new Snapshot
            {
                Hwnd = hwnd,
                Bounds = r,
                Zoomed = zoomed,
                PageOffset = pageOffset,
                OriginalDocTop = originalDocTop
            };

            string msg = $"已隐藏界面（窗口 {rf.Left},{rf.Top} {rf.Right - rf.Left}x{rf.Bottom - rf.Top}，网页顶 y={docTop}，屏幕 {monW}x{monH}）";
            Log.log("ChromeUiToggle: " + msg);
            return msg;
        }

        /// <summary>把窗口摆回隐藏前的位置（最大化会一并还原），并核对网页顶回到原位。</summary>
        private static string Restore()
        {
            Snapshot s = _hidden;
            if (s == null) return "当前没有可恢复的状态";
            if (!IsWindow(s.Hwnd))
            {
                _hidden = null;
                return "浏览器窗口已经关闭";
            }

            SetWindowPos(s.Hwnd, IntPtr.Zero, s.Bounds.Left, s.Bounds.Top,
                s.Bounds.Right - s.Bounds.Left, s.Bounds.Bottom - s.Bounds.Top,
                SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
            Sleep(250);

            if (s.Zoomed)
            {
                ShowWindow(s.Hwnd, SW.SW_SHOWMAXIMIZED);
                Sleep(300);
            }
            if (!IsWindowVisible(s.Hwnd)) ShowWindow(s.Hwnd, SW.SW_SHOWNOACTIVATE);

            RECT r;
            GetWindowRect(s.Hwnd, out r);
            int docTop = PageTop(s.Hwnd);
            int expected = s.OriginalDocTop;

            _hidden = null;

            string msg = $"已恢复界面（窗口 {r.Left},{r.Top} {r.Right - r.Left}x{r.Bottom - r.Top}，网页顶 y={docTop}）";
            if (docTop != int.MinValue && Math.Abs(docTop - expected) > 3)
                msg += $"；注意：网页顶与原来差 {docTop - expected}px";
            Log.log("ChromeUiToggle: " + msg);
            return msg;
        }

        private static void RestoreZoomIfNeeded(IntPtr hwnd, bool zoomed)
        {
            if (zoomed) ShowWindow(hwnd, SW.SW_SHOWMAXIMIZED);
        }

        /// <summary>网页顶 - 窗口顶。浏览器自己的标签栏+工具栏+标题栏就占这一段。</summary>
        private static int MeasurePageOffset(IntPtr hwnd, int windowTop)
        {
            int top = PageTop(hwnd);
            if (top == int.MinValue) return -1;
            return top - windowTop;
        }

        /// <summary>UIA 取网页可见区的顶坐标，取不到返回 int.MinValue。</summary>
        private static int PageTop(IntPtr hwnd)
        {
            try
            {
                AutomationElement root = AutomationElement.FromHandle(hwnd);
                if (root == null) return int.MinValue;

                // 首选：网页内容容器，Chrome/Edge 的 UIA 类名都是 WebView，顶边就是网页可见区起点
                AutomationElement web = FindByClass(root, "WebView");
                if (web != null)
                {
                    int t = TopOf(web);
                    if (t != int.MinValue) return t;
                }

                // 次选：工具栏与网页之间那条分隔线，它的底边等于网页顶
                AutomationElement sep = FindByClass(root, "ContentsSeparator");
                if (sep != null)
                {
                    int b = BottomOf(sep);
                    if (b != int.MinValue) return b;
                }

                // 兜底：任意一个不是 DevTools 的 Document
                var cond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document);
                foreach (AutomationElement e in root.FindAll(TreeScope.Descendants, cond))
                {
                    if (e.Current.ClassName == "DevTools") continue;
                    int t = TopOf(e);
                    if (t != int.MinValue) return t;
                }
                return int.MinValue;
            }
            catch (Exception ex)
            {
                Log.log("ChromeUiToggle: UIA 取页面位置失败 " + ex.Message);
                return int.MinValue;
            }
        }

        private static AutomationElement FindByClass(AutomationElement root, string className)
        {
            return root.FindFirst(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ClassNameProperty, className));
        }

        private static int TopOf(AutomationElement e)
        {
            System.Windows.Rect box = e.Current.BoundingRectangle;
            if (box.IsEmpty || double.IsNaN(box.Top)) return int.MinValue;
            return (int)Math.Round(box.Top);
        }

        private static int BottomOf(AutomationElement e)
        {
            System.Windows.Rect box = e.Current.BoundingRectangle;
            if (box.IsEmpty || double.IsNaN(box.Bottom)) return int.MinValue;
            return (int)Math.Round(box.Bottom);
        }

        private static MONITORINFO MonitorOf(IntPtr hwnd)
        {
            IntPtr mon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            MONITORINFO mi = new MONITORINFO();
            mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
            if (mon == IntPtr.Zero || !GetMonitorInfo(mon, ref mi))
            {
                // 兜底：主屏
                mi.rcMonitor = new RECT { Left = 0, Top = 0, Right = 2560, Bottom = 1440 };
                mi.rcWork = mi.rcMonitor;
            }
            return mi;
        }

        private static readonly string[] ChromiumProcesses = { "chrome", "msedge", "brave", "vivaldi", "opera" };

        /// <summary>
        /// 找目标浏览器窗口：Chrome 优先，没有 Chrome 再退到其它 Chromium 内核浏览器；
        /// 同等级下优先前台窗口，其次面积最大的（跳过那些 0 尺寸的宿主窗口）。
        /// </summary>
        private static IntPtr FindChromeWindow(string keyword)
        {
            IntPtr foreground = GetForegroundWindow();
            IntPtr best = IntPtr.Zero;
            int bestRank = int.MaxValue;
            long bestArea = -1;

            EnumWindows((hWnd, lParam) =>
            {
                if (!IsWindowVisible(hWnd)) return true;

                StringBuilder cls = new StringBuilder(256);
                GetClassName(hWnd, cls, cls.Capacity);
                if (cls.ToString() != "Chrome_WidgetWin_1") return true;

                RECT rect;
                if (!GetWindowRect(hWnd, out rect)) return true;
                if (rect.Right - rect.Left < 200 || rect.Bottom - rect.Top < 200) return true;

                uint pid = 0;
                GetWindowThreadProcessId(hWnd, out pid);
                string name;
                try
                {
                    name = Process.GetProcessById((int)pid).ProcessName;
                }
                catch
                {
                    return true;
                }
                int rank = Array.FindIndex(ChromiumProcesses, p => string.Equals(p, name, StringComparison.OrdinalIgnoreCase));
                if (rank < 0) return true;

                if (!string.IsNullOrEmpty(keyword))
                {
                    StringBuilder title = new StringBuilder(512);
                    GetWindowText(hWnd, title, title.Capacity);
                    if (!title.ToString().Contains(keyword, StringComparison.OrdinalIgnoreCase)) return true;
                }

                long area = Math.Max(0, rect.Right - rect.Left) * (long)Math.Max(0, rect.Bottom - rect.Top);
                int effectiveRank = rank * 2 + (hWnd == foreground ? 0 : 1);
                if (effectiveRank < bestRank || (effectiveRank == bestRank && area > bestArea))
                {
                    bestRank = effectiveRank;
                    bestArea = area;
                    best = hWnd;
                }
                return true;
            }, IntPtr.Zero);

            return best;
        }

        #region Win32 补充（Native.cs 里没有的部分）

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hWnd, uint dwFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        private static void Sleep(int ms) => System.Threading.Thread.Sleep(ms);

        #endregion
    }

    public partial class Common
    {
        /// <summary>切换浏览器（Chrome / Edge 等 Chromium 内核）的界面行显示，返回中文状态。</summary>
        public static string ToggleChromeUi(string keyword = "")
        {
            return ChromeUiToggle.Toggle(keyword);
        }
    }
}
