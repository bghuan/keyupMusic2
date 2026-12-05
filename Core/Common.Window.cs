using Microsoft.Win32;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static keyupMusic4.Native;
using Point = System.Drawing.Point;
using RECT = keyupMusic4.Native.RECT;
namespace keyupMusic4
{
    public partial class Common
    {
        public static Point ProcessLocation(string pro)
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
        public static int WindowWidth(IntPtr hWnd = 0)
        {
            if (hWnd == 0)
                hWnd = Native.GetForegroundWindow();
            Native.RECT windowRect;
            if (!Native.GetWindowRect(hWnd, out windowRect))
            {
                return 0;
            }
            return windowRect.Right - windowRect.Left;
        }
        public static bool IsFullScreen(IntPtr hWnd = 0)
        {
            if (ProcessName == explorer) return false;
            if (hWnd == 0)
                hWnd = Native.GetForegroundWindow();
            Native.RECT windowRect;
            if (!Native.GetWindowRect(hWnd, out windowRect))
            {
                return false;
            }
            if (windowRect.Left < 0)
            {
                return windowRect.Left == screen2Width1 &&
                   windowRect.Top == 0 &&
                   windowRect.Right == 0 &&
                   windowRect.Bottom >= screen2Height;
            }
            if (windowRect.Left > Common.screenWidth)
            {
                return windowRect.Left == screen2X &&
                   windowRect.Top == 0 &&
                   windowRect.Right >= screen2Width1 &&
                   windowRect.Bottom >= screen2Height1;
            }
            // Check if the window covers the entire screen  
            return windowRect.Left == 0 &&
                   windowRect.Top == 0 &&
                   windowRect.Right >= screenWidth1 &&
                   windowRect.Bottom >= screenHeight1;
        }
        public static List<string> FullVedioTitles = new List<string>() { "nhub", "bilibili", "多多自走棋 梦境", "vip:88", "视频", "mster", "抖音", };
        public static bool IsFullVedio() => (ProcessName == msedge || ProcessName == chrome) && FullVedioTitles.Where(e => ProcessTitle.Contains(e)).Count() > 0 && IsFullScreen() && !judge_color(890, 38, Color.FromArgb(27, 33, 26), 1) && !judge_color(1336, 13, Color.FromArgb(0, 0, 0), 1);

        /// <summary>96 DPI 下 Chrome「客户区顶 → 网页画面顶」的距离（标签页 + 地址栏 + 分隔线），实测 87px。</summary>
        public const int ChromeToolbarPx96 = 87;

        /// <summary>多个 Chrome 依次摆位时的纵向间距（第 1 个 300、第 2 个 400、第 3 个 500）。</summary>
        public const int ChromeStackOffsetPx = 100;

        /// <summary>客户区在屏幕坐标系下的矩形（Core 里自己算一份，不依赖 CropNative）。</summary>
        public static System.Drawing.Rectangle ClientAreaInScreen(IntPtr hwnd)
        {
            RECT cr;
            if (!GetClientRect(hwnd, out cr)) return System.Drawing.Rectangle.Empty;
            var origin = new Native.POINT();
            if (!ClientToScreen(hwnd, ref origin)) return System.Drawing.Rectangle.Empty;
            return new System.Drawing.Rectangle(origin.X, origin.Y, cr.Right - cr.Left, cr.Bottom - cr.Top);
        }

        /// <summary>按窗口 DPI 缩放后的 Chrome 工具栏高度（96 DPI 时 87px）。</summary>
        public static int ChromeToolbarHeight(IntPtr hwnd)
        {
            uint dpi = GetDpiForWindow(hwnd);
            if (dpi == 0) dpi = 96;
            return (int)Math.Round(ChromeToolbarPx96 * dpi / 96.0);
        }

        /// <summary>
        /// Chrome 网页内容区（屏幕坐标）：客户区去掉最上面那条（标签页 + 地址栏 + 分隔线）。
        /// 非 Chrome、或量不出来时返回 Empty（调用方继续用整个客户区）。
        /// 优先用 Chrome 的渲染子窗口 Chrome_RenderWidgetHostHWND——它正好是网页画面；
        /// 取不到时按 DPI 缩放的固定工具栏高度兜底。
        /// </summary>
        public static System.Drawing.Rectangle GetChromeContentArea(IntPtr hwnd)
        {
            try
            {
                if (hwnd == IntPtr.Zero) return System.Drawing.Rectangle.Empty;
                // Electron 应用也用 Chrome_WidgetWin_1 这个类名，必须按进程名确认是真 Chrome
                if (GetWindowName(hwnd) != chrome) return System.Drawing.Rectangle.Empty;

                var client = ClientAreaInScreen(hwnd);
                if (client.Width <= 8 || client.Height <= 8) return System.Drawing.Rectangle.Empty;

                var render = FindChildByClass(hwnd, "Chrome_RenderWidgetHostHWND");
                if (render != IntPtr.Zero)
                {
                    RECT r;
                    if (GetWindowRect(render, out r))
                    {
                        var rect = System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
                        // 校验：宽度接近客户区、明显在客户区顶部之下（排除 1×1 的隐藏窗口）。
                        // 宽度和高度都用客户区兜底：Chrome 刚被 SetWindowPos 改完尺寸时，渲染子窗口
                        // 会滞后几帧（实测滞后到 1276×720），信它就会算出“缺 4px”，然后再补移一次
                        // ——用户看到的就是窗口抖一下。工具栏高度只取它的 Top（那条不会随窗口缩放变）。
                        if (rect.Width >= client.Width - 16 &&
                            rect.Height >= client.Height / 2 &&
                            rect.Top > client.Top + 8 &&
                            rect.Top < client.Bottom - 40)
                        {
                            return new System.Drawing.Rectangle(client.X, rect.Top, client.Width,
                                Math.Max(1, client.Bottom - rect.Top));
                        }
                    }
                }

                int toolbar = ChromeToolbarHeight(hwnd);
                if (toolbar >= client.Height - 8) return System.Drawing.Rectangle.Empty;
                return new System.Drawing.Rectangle(client.X, client.Y + toolbar, client.Width, client.Height - toolbar);
            }
            catch
            {
                return System.Drawing.Rectangle.Empty;
            }
        }

        /// <summary>Chrome 窗口编号缓存文件（exe 同级），每行“句柄|编号”。编号一旦发出就只跟着那个窗口。</summary>
        public static readonly string ChromeStackFile =
            System.IO.Path.Combine(AppContext.BaseDirectory, "chrome_stack.txt");

        private static readonly object ChromeStackLock = new object();

        private static System.Collections.Generic.Dictionary<long, int> LoadChromeStack()
        {
            var map = new System.Collections.Generic.Dictionary<long, int>();
            try
            {
                if (!System.IO.File.Exists(ChromeStackFile)) return map;
                foreach (var line in System.IO.File.ReadAllLines(ChromeStackFile))
                {
                    var parts = line.Split('|');
                    if (parts.Length != 2) continue;
                    long h; int i;
                    if (long.TryParse(parts[0], out h) && int.TryParse(parts[1], out i) && i >= 0)
                        map[h] = i;
                }
            }
            catch { }
            return map;
        }

        private static void SaveChromeStack(System.Collections.Generic.Dictionary<long, int> map)
        {
            try
            {
                var lines = new System.Collections.Generic.List<string>(map.Count);
                foreach (var kv in map) lines.Add(kv.Key + "|" + kv.Value);
                System.IO.File.WriteAllLines(ChromeStackFile, lines);
            }
            catch { }   // 写不进去就算了，下次按 y 现算，不影响摆位
        }

        /// <summary>
        /// 当前 Chrome 窗口的固定编号（0 起）：第 1 个 y=300、第 2 个 y=400、第 3 个 y=500。
        /// 编号**缓存在 exe 同级的 chrome_stack.txt 里，跟窗口句柄绑定**——窗口挪到哪都还是那个号，
        /// 关掉它以后号才空出来给新窗口。文件里没有的窗口按当前 y 一次分配空号（同 y 按句柄）。
        /// 不是 Chrome 返回 0。
        /// </summary>
        public static int ChromeWindowIndex(IntPtr target)
        {
            try
            {
                if (target == IntPtr.Zero || GetWindowName(target) != chrome) return 0;

                var list = new System.Collections.Generic.List<(IntPtr h, int top)>();
                EnumWindows((h, l) =>
                {
                    if (!IsWindowVisible(h)) return true;

                    RECT r;
                    if (!GetWindowRect(h, out r)) return true;
                    if (r.Right - r.Left < 400 || r.Bottom - r.Top < 300) return true;   // 托盘/小窗不算

                    // 被 Space 甩到屏幕外的那半个窗口（裁剪的源窗口）不新领号；
                    // 已经领过号的照旧保留，它还是同一个窗口。
                    var scr = ScreenPrimary;
                    int vw = Math.Min(r.Right, scr.Right) - Math.Max(r.Left, scr.Left);
                    int vh = Math.Min(r.Bottom, scr.Bottom) - Math.Max(r.Top, scr.Top);
                    if (vw < (r.Right - r.Left) / 2 || vh < (r.Bottom - r.Top) / 2) return true;

                    var sb = new StringBuilder(256);
                    if (GetClassName(h, sb, 256) <= 0) return true;
                    if (sb.ToString() != "Chrome_WidgetWin_1") return true;              // Chromium 系应用也用它，再按进程名确认

                    if (GetWindowName(h) != chrome) return true;

                    list.Add((h, r.Top));
                    return true;
                }, IntPtr.Zero);

                lock (ChromeStackLock)
                {
                    var map = LoadChromeStack();

                    // 句柄已经不存在（窗口关掉了）→ 号释放。最小化/甩到屏外的仍然保留，句柄活着就还是它。
                    var dead = new System.Collections.Generic.List<long>();
                    foreach (var key in map.Keys)
                        if (!Native.IsWindow((IntPtr)key)) dead.Add(key);
                    foreach (var key in dead) map.Remove(key);

                    int idx;
                    if (map.TryGetValue(target.ToInt64(), out idx)) return idx;   // 已经是登记过的窗口，号跟着它

                    // 新窗口：还没登记的一起按 y 从高到低发号（同 y 按句柄），保证第一次就按看到的上下顺序排
                    list.Sort((a, b) =>
                    {
                        if (a.top != b.top) return a.top - b.top;
                        return a.h.ToInt64().CompareTo(b.h.ToInt64());
                    });

                    var used = new System.Collections.Generic.HashSet<int>(map.Values);
                    int next = 0;
                    foreach (var w in list)
                    {
                        long key = w.h.ToInt64();
                        if (map.ContainsKey(key)) continue;
                        while (used.Contains(next)) next++;
                        map[key] = next;
                        used.Add(next);
                    }
                    SaveChromeStack(map);

                    return map.TryGetValue(target.ToInt64(), out idx) ? idx : 0;
                }
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>在子窗口里按类名找一个（找不到返回 0）。</summary>
        private static IntPtr FindChildByClass(IntPtr parent, string className)
        {
            IntPtr found = IntPtr.Zero;
            try
            {
                Native.EnumChildWindows(parent, (h, l) =>
                {
                    var sb = new StringBuilder(128);
                    Native.GetClassName(h, sb, sb.Capacity);
                    if (string.Equals(sb.ToString(), className, StringComparison.OrdinalIgnoreCase))
                    {
                        found = h;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return found;
        }

        public static void quick_max_chrome(Point point = new Point())
        {
            // 原判断是"PowerToys 的裁剪窗在跑"，现在自建镜像窗（ThumbnailCrop）也算，两者都支持
            if (!ExistProcess(PowerToysCropAndLock, true) && !ThumbnailCrop.AnyWindow()) return;
            if (point == new Point()) point = Position;
            if (ProcessName == chrome)
            {
                if (GetPointName() != chrome) return;
                press(Keys.F11);
                CenterWindowOnScreen(chrome, true);
                altabtab();
                if (ExistProcess(cs2)) { Sleep(10); mouse_click(); }
            }
            else
            {
                //放大
                if (ProcessName == cs2) point = PositionMiddle;
                var pp = new Point(point.X - 450, point.Y - 450);
                MoveProcessWindow(chrome, pp);
                IntPtr targetWindowHandle = GetProcessID(chrome);
                FocusProcess(targetWindowHandle);
                mouse_click2(2);
                CenterWindowOnScreen(chrome, true);
                press(Keys.F11);
                if (ExistProcess(cs2)) { press_middle_bottom(); }
            }
        }
        public static uint isVir = 3;
        public const uint isVirConst = 3;

        public static bool is_no_title(string targetWindowTitle)
        {
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);

            if (targetWindowHandle != IntPtr.Zero)
            {
                int currentStyle = GetWindowLong(targetWindowHandle, GWL_STYLE);
                bool hasCaption = (currentStyle & WS_CAPTION) != 0;

                if (!hasCaption)
                    return true;
                return false;
            }
            return false;
        }
        public static int PowerToysCropAndLock_Height = 0;
        public static int PowerToysCropAndLock_Wight = 0;
        public static double PowerToysCropAndLock_delta = 1;
        public static bool hideProcessTitle(string targetWindowTitle)
        {
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);

            if (targetWindowHandle != IntPtr.Zero)
            {
                // 获取当前窗口样式
                int currentStyle = GetWindowLong(targetWindowHandle, GWL_STYLE);
                bool hasCaption = (currentStyle & WS_CAPTION) != 0;

                if (!hasCaption)
                    return false;
                // 移除标题栏、边框和调整大小边框的样式
                int newStyle = currentStyle & ~(WS_CAPTION | WS_BORDER | WS_THICKFRAME);

                // 设置新的窗口样式
                SetWindowLong(targetWindowHandle, GWL_STYLE, newStyle);

                // 获取当前窗口的位置和大小
                RECT rect;
                GetWindowRect(targetWindowHandle, out rect);


                // 动态计算调整值（根据DPI和窗口类型自适应）
                var dpiScale = GetWindowScalingFactor(targetWindowHandle);
                int borderAdjust = (int)Math.Ceiling(2 * dpiScale); // 基础边框调整
                int captionAdjust = (int)Math.Ceiling(30 * dpiScale); // 标题栏高度调整

                // 计算新尺寸（核心优化：更精确的尺寸补偿）
                int newWidth = rect.Right - rect.Left - borderAdjust - 18;
                int newHeight = rect.Bottom - rect.Top - (captionAdjust + borderAdjust / 2) - 8;

                var top = rect.Top;
                if (targetWindowTitle == Common.chrome)
                {
                    top += 80;
                    newHeight -= 80;
                }

                // 更新窗口布局，使修改生效，并调整窗口大小
                SetWindowPos(targetWindowHandle, IntPtr.Zero, rect.Left, top, newWidth, newHeight, SWP_FRAMECHANGED | SWP_NOMOVE);
                Console2.WriteLine("标题栏和边框已隐藏");
                return true;
            }
            else
            {
                Console2.WriteLine("未找到目标窗口");
            }
            return false;
        }
        public static void change_process_size(double delta)
        {
            IntPtr targetWindowHandle = GetProcessID(ProcessName);
            if (targetWindowHandle != IntPtr.Zero)
            {
                // 获取当前窗口的矩形
                RECT rect;
                Native.GetWindowRect(targetWindowHandle, out rect);

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (PowerToysCropAndLock_Wight != 0)
                {
                    width = PowerToysCropAndLock_Wight;
                    height = PowerToysCropAndLock_Height;
                }
                else
                {
                    PowerToysCropAndLock_Wight = width;
                    PowerToysCropAndLock_Height = height;
                }

                double aspectRatio = (double)width / height; // 计算原始宽高比

                int newWidth, newHeight;

                newWidth = (int)(width / delta);
                newHeight = (int)(newWidth / delta);

                // 计算新的左上角位置，以左下角为基准
                int newLeft = rect.Left;
                int newTop = rect.Bottom - newHeight;

                // 移动窗口并调整大小
                Native.MoveWindow(targetWindowHandle, newLeft, newTop, newWidth, newHeight, true);
            }
        }
        public static void CenterWindowOnScreen(string targetWindowTitle, bool right = false, bool hideOffScreen = false, bool leftSide = false)
        {
            // 查找目标窗口的句柄
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);
            CenterWindowOnScreen(targetWindowHandle, right, hideOffScreen, leftSide);
        }
        /// <summary>
        /// 等到窗口矩形连续两次采样完全一致（还原/缩放动画结束）再返回，最多等 250ms。
        /// 还原动画途中量到的矩形是中间值，会算出错误的边框厚度，导致第一次落点偏。
        /// </summary>
        private static RECT WaitStableRect(IntPtr hwnd)
        {
            RECT last = default;
            bool has = false;
            int start = Environment.TickCount;
            while (Environment.TickCount - start < 250)
            {
                RECT now;
                if (GetWindowRect(hwnd, out now))
                {
                    if (has && now.Left == last.Left && now.Top == last.Top &&
                        now.Right == last.Right && now.Bottom == last.Bottom)
                        return now;
                    last = now;
                    has = true;
                }
                Sleep(25);
            }
            return last;
        }

        /// <summary>
        /// "甩到屏幕外"的横向落点：右边 → x = screenWidth1 - 7（沿用原来的右藏位置）；
        /// 左边 → 窗口整块左移出屏，只在屏幕左边线上留 7px 挂着。
        /// 两侧都是"藏起来但还露一条边"，和窗口被关掉/最小化区分得开。
        /// </summary>
        private static int OffScreenLeft(bool right, int windowWidth)
        {
            if (right) return screenWidth1 - 7;
            return ScreenPrimary.Left - windowWidth + 7;
        }

        /// <summary>
        /// 把目标窗口按 1280×720 画面摆到屏幕边上。
        /// right=true 贴右、false 贴左（但完整落在屏幕内）。
        /// hideOffScreen=true 时改成"甩到屏幕外"：只留 7px 挂在屏幕边线上，方向由 right 决定——
        /// 裁剪镜像窗浮到最上层时靠它躲开源窗口（Chrome 被整块盖住会停止出帧，缩略图就冻住）。
        /// leftSide=true（且没甩到屏外）时改成整窗贴左上显示 —— 从左边藏起来的状态召回时用它，
        /// 否则会落回右侧（原来 right=false 的默认是右对齐）。
        /// </summary>
        public static void CenterWindowOnScreen(IntPtr targetWindowHandle, bool right = false, bool hideOffScreen = false, bool leftSide = false)
        {
            if (targetWindowHandle == IntPtr.Zero || !Native.IsWindow(targetWindowHandle))
            {
                Console2.WriteLine($"未找到窗口。");
                return;
            }

            // 获取目标窗口的矩形信息
            RECT windowRect;
            if (!GetWindowRect(targetWindowHandle, out windowRect))
            {
                Console2.WriteLine("无法获取窗口的矩形信息。");
                return;
            }

            if (windowRect.Left == 2515 && windowRect.Top == 304)
            {
                ShowWindow((targetWindowHandle), SW.SW_SHOWMAXIMIZED);
                return;
            }

            if (IsFullScreen())
            {
                QuickMaxMin();
            }

            // 最大化/最小化状态下 MoveWindow/SetWindowPos 只改“还原矩形”，窗口本身不动，
            // 表现就是“按了没反应/位置偏”（最小化时矩形甚至是 -32000）。先还原再读矩形。
            if (Native.IsZoomed(targetWindowHandle) || Native.IsIconic(targetWindowHandle))
            {
                ShowWindow(targetWindowHandle, SW.SW_RESTORE);
                for (int i = 0; i < 12; i++)
                {
                    if (!Native.IsZoomed(targetWindowHandle) && !Native.IsIconic(targetWindowHandle)) break;
                    Sleep(30);
                }
                // Win11 的“还原”是一段 ~150ms 的插值动画，IsZoomed 已经是 false 了，GetWindowRect
                // 还在变。这时算出来的边框是中间值 → 第一次落点偏、第二次才补正，看着就是抖一下。
                // 先等矩形连续两次相同再量，后面就能一次到位。
                windowRect = WaitStableRect(targetWindowHandle);
            }

            // 先确定最终尺寸，再算坐标。
            // 原来是先按窗口“当前”尺寸算 x，随后又把宽高强行改成 1301x817：
            // 窗口当前不是这个宽度时（最大化过、被手动拉过），算出来的 x 必然是偏的。
            int windowWidth = windowRect.Right - windowRect.Left;
            int windowHeight = windowRect.Bottom - windowRect.Top;

            // 目标：画面宽 1280、高 720——Chrome 的“画面”指网页内容区（不含标签页/地址栏那条），
            // 其它窗口指客户区。旧代码手写 1301×817，是拿微信截屏一点点试出来的，换皮肤/DPI/窗口后就不准。
            // 现在用窗口自身的边框厚度反推外框尺寸，画面尺寸始终是 1280×720。
            const int wantClientWidth = 1280;
            const int wantClientHeight = 720;

            int chromeToolbar = 0;
            if (GetWindowName(targetWindowHandle) == chrome)
            {
                var content = GetChromeContentArea(targetWindowHandle);
                var clientNow = ClientAreaInScreen(targetWindowHandle);
                if (!content.IsEmpty && !clientNow.IsEmpty && content.Top > clientNow.Top)
                    chromeToolbar = content.Top - clientNow.Top;
                else
                    chromeToolbar = ChromeToolbarHeight(targetWindowHandle);
            }

            int frameWidth = 0, frameHeight = 0;
            RECT clientRect;
            if (GetClientRect(targetWindowHandle, out clientRect))
            {
                frameWidth = windowWidth - (clientRect.Right - clientRect.Left);
                frameHeight = windowHeight - (clientRect.Bottom - clientRect.Top);
                // 最大化/异常状态下量不出正常边框，按无边框算，避免越算越大
                if (frameWidth < 0 || frameWidth > 80) frameWidth = 0;
                if (frameHeight < 0 || frameHeight > 160) frameHeight = 0;
            }

            windowWidth = wantClientWidth + frameWidth;
            windowHeight = wantClientHeight + chromeToolbar + frameHeight;

            // 计算窗口在屏幕上的位置
            int newX = (screenWidth - windowWidth);//+ 12;
            // 开了好几个 Chrome 时把摆位错开：第 1 个 y=300、第 2 个 y=400、第 3 个 y=500……
            int stackIndex = ChromeWindowIndex(targetWindowHandle);
            int baseY = 300 + ChromeStackOffsetPx * stackIndex;
            int newY = baseY;
            if (hideOffScreen) newX = OffScreenLeft(right, windowWidth);
            else if (right) newX = screenWidth1 - 7;
            else if (leftSide) newX = ScreenPrimary.Left;
            ToggleTopMost(true);

            // 量“真正想要的画面”：Chrome 取内容区（不含标签页/地址栏），其它窗口取客户区。
            Rectangle MeasureContent(IntPtr hwnd)
            {
                if (GetWindowName(hwnd) == chrome)
                {
                    var content = GetChromeContentArea(hwnd);
                    if (!content.IsEmpty) return content;
                }
                return ClientAreaInScreen(hwnd);
            }

            // 闭合校正：目标不是“窗口外框等于多少”，而是“画面正好 1280×720”。
            // 有的窗口/DPI/贴边状态下 SetWindowPos 拿到的客户区会比请求少几像素（实测出现过 1276×720），
            // 所以每移一次就量一次实际画面，把差值加回外框再移，最多 4 次。
            //
            // 关键：中间这几次一律 NOREDRAW（不动画面重绘）。否则用户看到的是
            // “先跳到第一次的错误位置/尺寸，再补一次”，也就是抖一下。现在只有收敛后的
            // 最后一次才重绘，视觉上就是一步到位。
            bool sized = false;
            uint moveFlags = Native.SWP_NOZORDER | Native.SWP_NOACTIVATE;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                Native.SetWindowPos(targetWindowHandle, IntPtr.Zero, newX, newY, windowWidth, windowHeight,
                    moveFlags | Native.SWP_NOREDRAW);

                Sleep(70);
                if (!Native.IsWindow(targetWindowHandle)) break;

                var content = MeasureContent(targetWindowHandle);
                if (content.IsEmpty) break;

                int dw = wantClientWidth - content.Width;
                int dh = wantClientHeight - content.Height;
                if (dw == 0 && dh == 0)
                {
                    sized = true;
                    break;
                }

                Console2.WriteLine($"画面尺寸 {content.Width}×{content.Height}，修正外框 {dw:+0;-0}×{dh:+0;-0}");
                windowWidth += dw;
                windowHeight += dh;
                // 右边贴边保持右侧对齐；左侧放置保持左边界，竖向上按光标居中的原公式
                if (hideOffScreen) newX = OffScreenLeft(right, windowWidth);
                else if (right) newX = screenWidth1 - 7;
                else if (leftSide) newX = ScreenPrimary.Left;
                else newX = (screenWidth - windowWidth) + 12;
                newY = baseY;   // 高度变了也保持顶部对齐，不再按光标重新居中
            }

            // 左侧放置公式带 +12，会把画面右边挤出屏幕 4~12px；裁剪时只能框到屏幕以内存活的那一块，
            // 就会变成 1276×720。这里把落点直接挪到“画面完整落在主屏内”，宽高不动。
            // 注意：这一步也要在重绘之前算完，否则又是“先到一次、再挪一次”的两段动作。
            if (sized && !right && !hideOffScreen)
            {
                var content = MeasureContent(targetWindowHandle);
                if (!content.IsEmpty)
                {
                    var screen = ScreenPrimary;   // 已经是屏幕矩形（主屏 bounds）
                    if (content.Right > screen.Right) newX += screen.Right - content.Right;
                    if (content.Left < screen.Left) newX += screen.Left - content.Left;
                    if (content.Bottom > screen.Bottom) newY += screen.Bottom - content.Bottom;
                    if (content.Top < screen.Top) newY += screen.Top - content.Top;
                }
            }

            // 只在最终几何上重绘一次（NOREDRAW 期间屏幕上是旧画面，到这里一次性刷成新位置）
            Native.SetWindowPos(targetWindowHandle, IntPtr.Zero, newX, newY, windowWidth, windowHeight, moveFlags);
            Sleep(30);

            if (!sized)
                Console2.WriteLine("无法把窗口画面调整到 1280×720。");
            else if (!right && !hideOffScreen)
            {
                var shifted = MeasureContent(targetWindowHandle);
                if (!shifted.IsEmpty && (shifted.Width != wantClientWidth || shifted.Height != wantClientHeight))
                    Console2.WriteLine($"移入屏幕后画面变成 {shifted.Width}×{shifted.Height}");
            }
        }
        public static void CenterWindowOnScreen2(string targetWindowTitle, bool right = false)
        {
            // 查找目标窗口的句柄
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);
            if (targetWindowHandle == IntPtr.Zero)
            {
                Console2.WriteLine($"未找到标题为 '{targetWindowTitle}' 的窗口。");
                return;
            }
            //// 获取当前窗口样式

            // 获取目标窗口的矩形信息
            RECT windowRect;
            if (!GetWindowRect(targetWindowHandle, out windowRect))
            {
                Console2.WriteLine("无法获取窗口的矩形信息。");
                return;
            }


            double windowWidth = 2904;
            double windowHeight = 1762;

            // 更新窗口布局，使修改生效，并调整窗口大小
            SetWindowPos(targetWindowHandle, IntPtr.Zero, 0, 0, (int)windowWidth, (int)windowHeight, SWP_FRAMECHANGED | SWP_NOMOVE);
            //// 移动窗口到屏幕中间
        }
        public static void MoveProcessWindow(IntPtr targetWindowHandle, Point point)
        {
            RECT windowRect;
            GetWindowRect(targetWindowHandle, out windowRect);

            int windowWidth = windowRect.Right - windowRect.Left;
            int windowHeight = windowRect.Bottom - windowRect.Top;

            MoveWindow(targetWindowHandle, point.X, point.Y, windowWidth, windowHeight, true);
        }
        public static void MoveProcessWindow(string targetWindowTitle, Point point)
        {
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);
            RECT windowRect;
            GetWindowRect(targetWindowHandle, out windowRect);

            int windowWidth = windowRect.Right - windowRect.Left;
            int windowHeight = windowRect.Bottom - windowRect.Top;

            MoveWindow(targetWindowHandle, point.X, point.Y, windowWidth, windowHeight, true);
            SetWindowPos(
                targetWindowHandle,
                HWND_TOPMOST,
                0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW
            );
        }
        public static void MoveProcessWindow2(string targetWindowTitle, Keys key = Keys.None)
        {
            IntPtr targetWindowHandle = GetProcessID(targetWindowTitle);
            RECT windowRect;
            GetWindowRect(targetWindowHandle, out windowRect);

            int windowWidth = windowRect.Right - windowRect.Left;
            int windowHeight = windowRect.Bottom - windowRect.Top;
            int x = 20;
            if (Position.X == screenWidth1)
                x = screenWidth - windowWidth - 20;
            int y = screenHeight - windowHeight;
            if (key != None)
            {
                x = windowRect.Left;
                y = windowRect.Top;
                if (key == Left) x = windowRect.Left - 1;
                if (key == Right) x = windowRect.Left + 1;
                if (key == Up) y = windowRect.Top - 1;
                if (key == Down) y = windowRect.Top + 1;
            }

            MoveWindow(targetWindowHandle, x, y, windowWidth, windowHeight, true);
        }
        // 系统指标常量
        private const int SM_CYCAPTION = 4;
        public static bool IsClickOnTitleBar(string ProcessName, Point clickPosition)
        {
            // 查找目标窗口的句柄
            IntPtr windowHandle = GetProcessID(ProcessName);
            // 获取窗口的矩形信息
            RECT windowRect;
            if (!GetWindowRect(windowHandle, out windowRect))
            {
                return false;
            }

            // 获取标题栏的高度
            int captionHeight = GetSystemMetrics(SM_CYCAPTION);

            // 将鼠标点击的屏幕坐标转换为窗口的客户区坐标
            Point clientPoint = clickPosition;
            ScreenToClient(windowHandle, ref clientPoint);

            // 判断点击位置是否在标题栏内
            return clientPoint.Y >= 0 && clientPoint.Y < captionHeight;
        }

        public static void SendMessageToWindow(string procName, string message)
        {
            int currentProcessId = Process.GetCurrentProcess().Id;
            Process[] processes = Process.GetProcessesByName(procName);
            foreach (Process process in processes)
            {
                if (process.Id != currentProcessId && !process.MainWindowHandle.Equals(IntPtr.Zero))
                {
                    // 获取主窗口句柄
                    IntPtr hWnd = process.MainWindowHandle;

                    // 发送消息
                    IntPtr lParam = Marshal.StringToHGlobalUni(message);
                    PostMessage(hWnd, CUSTOM_MESSAGE, IntPtr.Zero, lParam);
                    Marshal.FreeHGlobal(lParam);
                }
            }
        }
        public static bool lock_err
        {
            get
            {
                var aaa =
                 ProcessName == err || ProcessName == LockApp || GetWindowTitle() == UnlockingWindow;
                if (aaa)
                {
                    string _ProcessName = ProcessName;
                    if (_ProcessName == "err")
                    {
                        uint processId = 0;
                        Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out processId);
                        _ProcessName = "err,processId:" + processId;
                    }
                    Log.log("GetWindowTitle():" + GetWindowTitle() + ",ProcessName:" + ProcessName);
                    if (ProcessName == err)
                        play_sound_di2();
                }
                return aaa;
            }
        }
        // 获取当前窗口的缩放比例
        public static double GetWindowScalingFactor(Form form)
        {
            uint dpi = GetDpiForWindow(form.Handle);
            return dpi / 96.0;
        }
        // 获取当前窗口的缩放比例
        public static double GetWindowScalingFactor(IntPtr form)
        {
            uint dpi = GetDpiForWindow(form);
            return dpi / 96.0;
        }
        public static int LabelTick { get => AppState.LabelTick; set => AppState.LabelTick = value; }
        public static bool LabelTicking { get => AppState.LabelTicking; set => AppState.LabelTicking = value; }
        public static void Show(string msg, int tick = 0)
        {
            Common.LabelTick = tick;
            Common.LabelTicking = true;
            huan.Invoke(() => { huan.label1.Text = msg; });
        }

        //顺便进入睡眠
        public static void CloseDesktopWindow()
        {
            IntPtr desktopHwnd = FindWindow("Progman", null);
            if (desktopHwnd != IntPtr.Zero)
            {
                PostMessage(desktopHwnd, (uint)WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
        }// 判断是否有音乐播放软件在运行

        public static bool SetWindowTransparency(string proname, byte alpha)
        {
            // 1. 获取目标窗口句柄（根据窗口标题）
            IntPtr hWnd = GetProcessID(proname);
            if (hWnd == IntPtr.Zero)
                return false;

            // 2. 获取当前扩展样式
            int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);

            // 3. 设置分层样式
            exStyle |= WS_EX_LAYERED;

            // 4. 根据透明度决定是否添加/移除穿透样式
            if (alpha < 255)
                exStyle |= WS_EX_TRANSPARENT; // 添加穿透
            else
                exStyle &= ~WS_EX_TRANSPARENT; // 移除穿透

            SetWindowLong(hWnd, GWL_EXSTYLE, exStyle);

            // 5. 设置透明度
            return SetLayeredWindowAttributes(hWnd, 0, alpha, LWA_ALPHA);
        }

        public static void SetTransparency(int num = 0)
        {
            is_tran_alpha = (byte)Math.Clamp(is_tran_alpha + num, 0, 255);
            if (num == 0) is_tran_alpha = 127;

            byte alpha = (byte)is_tran_alpha; // 半透明效果

            if (num == 0 && is_tran_powertoy2)
                alpha = 255;
            is_tran_powertoy2 = !is_tran_powertoy2;

            IntPtr hwnd = Native.GetForegroundWindow();
            int exStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            exStyle |= WS_EX_LAYERED;
            if (alpha < 255)
            {
                exStyle |= WS_EX_TRANSPARENT; // 添加穿透
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); // 置顶
                is_tran_process = ProcessName;
            }
            else
            {
                exStyle &= ~WS_EX_TRANSPARENT; // 移除穿透
                SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); // 取消置顶
                is_tran_process = "";
            }
            SetWindowLong(hwnd, GWL_EXSTYLE, exStyle);
            SetLayeredWindowAttributes(hwnd, 0, alpha, LWA_ALPHA);
        }

        public static bool IsWindowTopMost(IntPtr hWnd)
        {
            int exStyle = GetWindowLong(hWnd, GWL_EXSTYLE);
            return (exStyle & WS_EX_TOPMOST) == WS_EX_TOPMOST;
        }
        /// <summary>
        /// 切换置顶状态（Toggle）
        /// </summary>
        public static void ToggleTopMost()
        {
            IntPtr hWnd = Native.GetForegroundWindow();
            if (IsWindowTopMost(hWnd))
            {
                // 取消置顶
                SetWindowPos(hWnd, HWND_NOTOPMOST, 0, 0, 0, 0, TOPMOST_FLAGS);
                Console.WriteLine("已取消置顶");
            }
            else
            {
                // 设置置顶
                SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, TOPMOST_FLAGS);
                Console.WriteLine("已设置置顶");
            }
        }
        /// <summary>
        /// 切换置顶状态（Toggle）
        /// </summary>
        public static void ToggleTopMost(bool right)
        {
            IntPtr hWnd = Native.GetForegroundWindow();
            if (!right)
            {
                // 取消置顶
                SetWindowPos(hWnd, HWND_NOTOPMOST, 0, 0, 0, 0, TOPMOST_FLAGS);
                Console.WriteLine("已取消置顶");
            }
            else
            {
                // 设置置顶
                SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, TOPMOST_FLAGS);
                Console.WriteLine("已设置置顶");
            }
        }

    }
}
