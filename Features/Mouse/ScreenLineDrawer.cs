// ============================================================================
// ScreenLineDrawer.cs
// ----------------------------------------------------------------------------
// 从 WGestures 项目中提炼的「按住鼠标右键移动 → 在屏幕上画线」实现，
// 已集成进 keyupMusic4：
//   - 复用现有 KeyboardMouseHook.MouseEvent（不新增 WH_MOUSE_LL 钩子，避免双钩子 CPU 开销）
//   - 只“观察”鼠标事件不拦截：右键菜单等原行为不受影响
//   - 按住右键并移动 >= MinMoveToStart 像素即开始画线；松开右键清除
// ============================================================================

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using static keyupMusic4.Common;
using static keyupMusic4.Simulate;

namespace keyupMusic4
{
    /// <summary>右键按住移动画线（单例，由 Huan.startListen 注册到 MouseEvent）。</summary>
    public partial class ScreenLineDrawer : IDisposable
    {
        private readonly OverlayCanvas _canvas = new OverlayCanvas();
        private readonly List<Point> _points = new List<Point>(1024);

        private Pen _linePen;
        private Pen _borderPen;
        private Point _downPoint;
        private bool _drawing;

        // ---- 右键接管状态机（账本式，保证“吞掉的按下一定有对应的释放”） ----
        // 只有本进程真正吞掉了右键 DOWN（_captured=true）才需要结算；系统与目标程序从未
        // 收到这个 DOWN，因此任何异常/退出路径都不会把系统留在“按下”状态。
        private bool _captured;      // 已吞下右键 DOWN，等待 UP 结算
        private bool _gesture;       // 已越过起始阈值，画线手势成立

        /// <summary>
        /// 本次右键按下时光标下是本程序自己的窗口（裁剪镜像窗、主界面、微亮键盘…），
        /// 整次右键（按下/移动/抬起）一律不参与画线手势，交还给窗口自己用。
        /// 只在 RIGHT DOWN 时算一次，之后的事件直接复用，避免每帧查窗口。
        /// </summary>
        private bool _ownWindowDown;

        // 画线手势的锁：点集 / 捕获账本 / 画布的读写都在它下面串行（钩子线程与各定时器共用）
        private readonly object _gestureLock = new object();

        /// <summary>
        /// 是否接管右键：true=吞掉右键按下/抬起（画线时不弹右键菜单、不拖拽、不选中）；
        /// false=只观察不拦截（右键菜单与拖拽保持原样，画线同时显示）。
        /// 配置项 Mouse.rightGestureCapture，默认 1。
        /// </summary>
        public bool CaptureRight { get; set; } = true;

        /// <summary>
        /// 不接管右键的进程名单（逗号分隔，进程名不含 .exe），用于游戏“按住右键瞄准”
        /// 或需要右键拖拽的程序。配置项 Mouse.rightGestureExclude，默认空。
        /// </summary>
        public string ExcludeProcesses { get; set; } = "";

        /// <summary>
        /// 任务栏右键“只关窗口、不结束进程”的进程名单（逗号分隔，默认 cloudmusic）。
        /// 这类程序（如网易云音乐）关窗后会缩回托盘继续播放，强杀会丢状态，改为投递 WM_CLOSE 走它自己的关闭流程。
        /// 配置项 Mouse.taskbarCloseGraceful。
        /// </summary>
        public string GracefulCloseProcesses { get; set; } = "cloudmusic";

        /// <summary>本次右键按下时的屏幕坐标（供长按右键判断“按下后是否移动过”）。</summary>
        public Point RightDownPoint => _downPoint;

        private static ScreenLineDrawer _instance;
        private static readonly object _lock = new object();

        /// <summary>全局单例（懒加载）。</summary>
        public static ScreenLineDrawer Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                            _instance = new ScreenLineDrawer();
                    }
                }
                return _instance;
            }
        }

        /// <summary>线条颜色（WGestures 默认的绿色轨迹）。</summary>
        public Color LineColor { get; set; }

        /// <summary>线条宽度（像素）。</summary>
        public float LineWidth { get; set; }

        /// <summary>按下后至少移动多少像素才开始画线（对应 WGestures 的 InitialValidMove）。</summary>
        public int MinMoveToStart { get; set; }

        public ScreenLineDrawer()
        {
            LineColor = Color.FromArgb(255, 50, 200, 100);
            LineWidth = 1.5f;
            MinMoveToStart = 4;

            _linePen = new Pen(LineColor, LineWidth)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
            // 白色描边，对应 WGestures 的 _borderPen，增强对比度
            _borderPen = new Pen(Color.White, LineWidth + 2.5f)
            {
                StartCap = LineCap.Round,
                EndCap = LineCap.Round,
                LineJoin = LineJoin.Round
            };
        }

        /// <summary>创建透明置顶画布（幂等），并刷新接管配置。</summary>
        public void Start()
        {
            CaptureRight = LoadCfgInt("Mouse.rightGestureCapture", 1) == 1;
            ExcludeProcesses = LoadCfgStr("Mouse.rightGestureExclude", "");
            GracefulCloseProcesses = LoadCfgStr("Mouse.taskbarCloseGraceful", "cloudmusic");
            if (!_canvas.Started) _canvas.Start();
        }

        /// <summary>销毁画布（幂等）。卸载/停止时无条件结算捕获账本，绝不残留按下态。</summary>
        public void Stop()
        {
            ReleaseCapture();
            if (_canvas.Started) _canvas.Stop();
        }

        /// <summary>无条件释放捕获状态（Stop/Pause/钩子卸载/异常兜底调用）。</summary>
        public void ReleaseCapture()
        {
            ResetCapture();
            TryClearCanvas();
        }

        /// <summary>键盘鼠标钩子分发入口（注册到 KeyboardMouseHook.MouseEvent）。</summary>
        public void MouseHookProc(KeyboardMouseHook.MouseEventArgs e)
        {
            // F3+Z 框选进行中不参与右键画线：右键在框选里是"取消"，否则会顺手画一条线/触发手势
            if (is_steam_game()) return;
            if (CropRegionSelector.IsSelecting) return;

            // 光标下的窗口是本程序自己的（裁剪镜像窗、主界面、微亮键盘…）→ 这次右键归窗口自己用：
            // 裁剪镜像窗靠右键平移取景框，不能让画线吞掉按下。
            // 不能再用“前台进程 == 本程序”判断：裁剪窗是无边框置顶窗，焦点常留在 Chrome/任务栏上，
            // 那样会在裁剪窗上照常画线（拖动被打断），反过来在自己窗口有焦点时又误伤别处的画线。
            if (e.Msg == MouseMsg.click_r)
                _ownWindowDown = IsOwnWindowAt(e.X, e.Y);
            if (_ownWindowDown)
            {
                // 正常情况这里早已复位；只有上一次接管的 UP 丢失才会残留，顺手清掉，绝不把系统留在按下态
                if (_captured) ResetCapture();
                return;
            }

            if (is_down(LButton) || is_down(LControlKey)) return;
            var p = new Point(e.X, e.Y);
            try
            {
                // 一把锁把点集/捕获账本/画布的读写串行：钩子线程与手势图示的定时器不能同时改状态或同画一帧
                lock (_gestureLock)
                {
                    switch (e.Msg)
                    {
                        case MouseMsg.click_r: OnRightDown(p, e); break;
                        case MouseMsg.move: OnMouseMove(p, e); break;
                        case MouseMsg.click_r_up: OnRightUp(p, e); break;
                    }
                }
            }
            catch
            {
                // fail-open：任何异常一律放行并复位账本，绝不让系统或目标程序停在按下态
                e.Handled = false;
                ResetCapture();
                TryClearCanvas();
            }
        }

        // ---- 事件处理（都在钩子线程上串行触发，无需加锁） ----

        private void OnRightDown(Point p, KeyboardMouseHook.MouseEventArgs e)
        {
            // 新的 DOWN 到来若仍处于捕获态：说明上一个 UP 丢失（极少见）→ 先复位再接管新的，
            // 状态机因此不可能永久卡死。这里不补发 UP：被吞的 DOWN 从未放行，系统本就不认为键已按下。
            if (_captured) ResetCapture();

            _drawing = true;   // 观察态沿用旧逻辑；接管态改用 _gesture/_captured 判定
            _gesture = false;
            _downPoint = p;
            _points.Clear();
            _points.Add(p);

            if (!CaptureRight || IsExcludedProcess()) return; // 不接管：保持旧“只观察”行为

            // 接管：吞掉右键按下。目标程序收不到 DOWN，既不会弹菜单、也不会进入拖拽/选中态。
            e.Handled = true;
            _captured = true;

            // 真实按键状态不会再置位（DOWN 被拦在输入队列之前），必须同步登记虚拟键状态，
            // 否则所有依赖 is_down_vir(Keys.RButton) 的功能（如 VS 里“右键按住+左键=F12”）会失效。
            VirKeyState(MouseMsg.click_r);

            // 屏幕边缘起手 = 边缘手势（右边缘竖向调音量 / 上边缘横向调亮度），全程不画线
            EdgeBegin(p);

            // 原地不动长按：识别为 Hold 手势（规则页 gesture 填 Hold 即可绑定动作）
            StartNoMoveHoldTimer();
        }

        private void OnMouseMove(Point p, KeyboardMouseHook.MouseEventArgs e)
        {
            // ---- 接管态：只画线，move 一律放行 ----
            // 目标程序因为没收到 DOWN，不会把这次移动识别为拖拽/选中，放行没有副作用；
            // 放行还能保证系统光标照常移动、其它基于 move 的功能不受影响。
            if (_captured)
            {
                // 长按（Hold）一旦触发就独占本次右键：后续移动不再画线、不再起边缘手势、
                // 也不再参与任何其它判定，直到这次右键抬起
                if (_noMoveFired) return;

                if (EdgeMove(p)) return;   // 边缘手势：按距离调音量/亮度，不画线、不参与手势判定

                if (!_gesture)
                {
                    if (Distance(_downPoint, p) < MinMoveToStart) return; // 未过阈值：不算手势
                    StopNoMoveHoldTimer();   // 动过了，不再算“原地长按”
                    _gesture = true; // 手势成立（首段从按下点画起，视觉连续）
                }
                else
                {
                    if (_points.Count == 0) _points.Add(_downPoint);   // 兜底：点集被清过也能续画
                    var lastG = _points[_points.Count - 1];
                    if (lastG == p) return;
                }

                _points.Add(p);
                Redraw();
                return;
            }

            // ---- 观察态（CaptureRight=false 或排除进程）：旧逻辑，不拦截 ----
            if (!_drawing) return;
            if (_points.Count == 1 && Distance(_downPoint, p) < MinMoveToStart) return;

            var last = _points[_points.Count - 1];
            if (last == p) return; // 同一点跳过

            _points.Add(p);
            Redraw();
        }

        private void OnRightUp(Point p, KeyboardMouseHook.MouseEventArgs e)
        {
            // ---- 观察态：事件放行，沿用旧行为 ----
            if (!_captured)
            {
                if (!_drawing) return;
                _drawing = false;
                AnalyzeAndShow(false);   // 观察模式：只识别不执行，避免正常右键拖拽被误触发
                AltTabChain.CommitIfActive();   // 不是画线手势 → 结束“连续右滑切换窗口”
                return;
            }

            // ---- 接管态：吞掉抬起，目标程序不会收到“无 DOWN 配对的孤立 UP” ----
            e.Handled = true;

            // 注销虚拟右键状态（与 DOWN 时的 VirKeyState(click_r) 成对）
            VirKeyState(MouseMsg.click_r_up);

            StopNoMoveHoldTimer();

            // 边缘手势已实际调节音量/亮度：吞掉抬起，不补发右键（否则边缘会弹右键菜单）
            if (EdgeEnd())
            {
                AltTabChain.CommitIfActive();
                TryClearCanvas();
                ResetCapture();
                return;
            }

            // 原地长按已触发 → 优先级最高：吞掉抬起，不再走任何其它分支
            bool holdFired = _noMoveFired;
            bool gesture = _gesture;

            // 把手势最后一个点补上松开时的坐标，让路径完整
            if (gesture && _points.Count > 0 && _points[_points.Count - 1] != p)
                _points.Add(p);

            if (holdFired)
            {
                // 原地长按（Hold）已经触发：本次右键到此为止——不补发右键点击、不判任务栏强关、
                // 不起手势动作；画布上的同心圆留给图示定时器清，免得图标刚画就被抹掉
                AltTabChain.CommitIfActive();
            }
            else if (gesture)
            {
                // 手势成立优先结算：不补发点击（右键菜单不弹出），识别 + 出图示 + 执行方向动作。
                // 放在 long_press_rbutton 之前——那个标志只用来抑制“点击类”行为（长按右键锁光标），
                // 而画过线的手势必须一律走识别，否则长按标志一残留就会把整条手势吞掉（既无图示也无动作）。
                AnalyzeAndShow(true);
            }
            else if (LongPressClass.long_press_rbutton)
            {
                TryClearCanvas();
            }
            else if (TryTaskbarForceClose(e))
            {
                // 任务栏图标上原地右键点击：已强制结束该程序，本次右键不再补发（不弹任务栏菜单）
                AltTabChain.CommitIfActive();
                TryClearCanvas();
            }
            else
            {
                // 未构成手势 = 用户只是普通右键点击 → 补发一次完整 DOWN+UP，还原原右键点击/菜单
                // 非画线动作 → 结束“连续右滑切换窗口”，松开 Alt
                AltTabChain.CommitIfActive();
                ReplayRightClick();
                TryClearCanvas();
            }

            ResetCapture();
        }



        /// <summary>进程名是否在“只关窗口、不结束进程”名单内（逗号分隔、大小写不敏感）。</summary>
        private bool IsGracefulCloseProcess(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(GracefulCloseProcesses)) return false;
            foreach (var item in GracefulCloseProcesses.Split(','))
            {
                var t = item.Trim();
                if (t.Length > 0 && string.Equals(t, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>只关闭窗口、不结束进程：优先关标题匹配到的那个窗口，兜底关进程主窗口。</summary>
        private static bool CloseWindowOnly(IntPtr targetHwnd, Process proc)
        {
            try
            {
                if (targetHwnd != IntPtr.Zero && Native.IsWindowVisible(targetHwnd))
                {
                    Native.PostMessage(targetHwnd, (uint)Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    return true;
                }
                IntPtr main = proc.MainWindowHandle;
                if (main != IntPtr.Zero)
                {
                    Native.PostMessage(main, (uint)Native.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                    return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>按窗口标题查找所属进程 pid（并带出匹配到的窗口）：标题完全相同，或窗口标题以提示标题开头（兼容提示被截断）。</summary>
        private static int FindPidByWindowTitle(string title, out IntPtr hwnd)
        {
            hwnd = IntPtr.Zero;
            IntPtr found = IntPtr.Zero;
            try
            {
                Native.EnumWindows((hWnd, lParam) =>
                {
                    try
                    {
                        string t = GetWindowTitle(hWnd);
                        if (string.IsNullOrEmpty(t)) return true;
                        if (t == title || (title.Length >= 4 && t.StartsWith(title, StringComparison.Ordinal)))
                        {
                            found = hWnd;
                            return false;
                        }
                    }
                    catch { }
                    return true;
                }, IntPtr.Zero);

                if (found == IntPtr.Zero) return 0;
                hwnd = found;
                Native.GetWindowThreadProcessId(found, out uint pid);
                return (int)pid;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>
        /// 安全补发一次完整右键点击：DOWN/UP 成对，try/finally 保证 UP 必发，
        /// 即使补发过程中出现异常也不会把系统留在按下状态。
        /// 补发事件带 isVir 标记（mouse_event 内部自动写入），钩子回调会过滤，不会自触发。
        /// </summary>
        private void ReplayRightClick()
        {
            Task.Run(() =>
            {
                try
                {
                    mouse_event(Native.MOUSEEVENTF_RIGHTDOWN, 0, 0, 0, 0);
                    Thread.Sleep(15);
                }
                finally
                {
                    mouse_event(Native.MOUSEEVENTF_RIGHTUP, 0, 0, 0, 0);
                }
            });
        }

        /// <summary>无条件复位捕获账本（Stop/Dispose/异常/新 DOWN / 钩子卸载时调用）。</summary>
        private void ResetCapture()
        {
            // 虚拟右键状态一并清掉：吞掉的 DOWN 若没有 UP 结算，不能把“已按下”留在记录里
            if (_captured) VirKeyState(MouseMsg.click_r_up);

            _captured = false;
            _gesture = false;
            _drawing = false;
            _points.Clear();
            StopNoMoveHoldTimer();
            _noMoveFired = false;
            _edgeZone = EdgeZone.None;
            _edgeStepsApplied = 0;
            _edgeMoved = false;
            // _ownWindowDown 不在这里清：它只在每次 RIGHT DOWN 时重算，
            // 若在这里清掉，跳过分支里的 ResetCapture 会把“本次右键归窗口”的状态弄丢。
        }

        /// <summary>
        /// 手势分析（清空点集前）+ 状态栏提示 + 清画布。
        /// executeAction=true 时按手势名执行动作：一段→"Up"/"Down"/"Left"/"Right"，
        /// 两段→"UpDown" 这类组合名，都先查规则；乱画/圆圈不执行。
        /// </summary>
        private void AnalyzeAndShow(bool executeAction)
        {
            LineGesturePattern.Result pattern = null;
            try { pattern = LineGesturePattern.Analyze(_points); }
            catch { }

            _points.Clear();

            Common.LabelTick = 1;
            Common.LabelTicking = true;
            if (pattern != null && pattern.HasFeedback)
                huan?.Invoke2(() => huan.label1.Text = pattern.Text);

            TryClearCanvas();

            // 屏幕正中显示当前手势图示（方向箭头 / 两折折线 / 长按同心圆 / 乱画的叉），0.7 秒后自动消失
            ShowGestureIcon(pattern);

            // 只在接管模式下、识别成立且不是闭环圆圈时执行动作（观察模式/圆圈/乱画一律不动作）
            if (executeAction && pattern != null && pattern.Recognized)
                ExecuteGestureAction(pattern.Name);
        }


        /// <summary>整条路径重绘；接管态顺手在光标旁画一个实时手势图示。</summary>
        private void Redraw()
        {
            try
            {
                if (_points.Count == 0 || !_canvas.Started) return;
                var g = _canvas.BeginDraw();
                g.Clear(Color.Transparent);

                // 画的过程中跟着光标实时显示当前手势（先画图标，轨迹盖在上面）
                if (_drawing && _points.Count >= 2)
                    DrawLiveGesture(g);

                if (_points.Count >= 2)
                {
                    using (var path = new GraphicsPath())
                    {
                        path.AddLines(_points.ToArray());
                        //g.DrawPath(_borderPen, path);
                        g.DrawPath(_linePen, path);
                    }
                }
                g.Flush();
                _canvas.EndDraw();
                _canvas.Present();
            }
            catch { }
        }

        /// <summary>清空画布（失败不影响状态机）。</summary>
        private void TryClearCanvas()
        {
            try
            {
                if (!_canvas.Started) return;
                var g = _canvas.BeginDraw();
                g.Clear(Color.Transparent);
                g.Flush();
                _canvas.EndDraw();
                _canvas.Present();
            }
            catch { }
        }

        /// <summary>当前进程是否在排除名单内（这些程序不接管右键，保留右键按住/拖拽语义）。</summary>
        /// <summary>
        /// 光标处的窗口是否属于本进程（裁剪镜像窗、主界面、微亮键盘等都是自己的窗口）。
        /// 只看几何位置、不看前台是谁，所以裁剪窗“没有焦点”时同样成立。
        /// 手势画布本身也是本进程的分层窗口，但它带 WS_EX_TRANSPARENT，WindowFromPoint 会跳过它。
        /// </summary>
        private static bool IsOwnWindowAt(int x, int y)
        {
            try
            {
                var hwnd = Native.WindowFromPoint(new Point(x, y));
                if (hwnd == IntPtr.Zero) return false;

                hwnd = Native.GetAncestor(hwnd, Native.GA_ROOT);   // 子控件归到顶层窗口再判
                if (hwnd == IntPtr.Zero) return false;

                uint pid;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                return pid == (uint)Environment.ProcessId;
            }
            catch
            {
                return false;
            }
        }

        private bool IsExcludedProcess()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ExcludeProcesses)) return false;
                var pn = Common.ProcessName;
                if (string.IsNullOrEmpty(pn)) return false;
                foreach (var s in ExcludeProcesses.Split(','))
                {
                    if (s.Length == 0) continue;
                    if (pn.Equals(s.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
                }
            }
            catch { }
            return false;
        }

        /// <summary>读整型配置（本类内用，避免依赖 Common 的 private 辅助方法）。</summary>
        private static int LoadCfgInt(string key, int def)
        {
            try
            {
                var v = GetConfigValue(key);
                if (string.IsNullOrWhiteSpace(v)) return def;
                return int.TryParse(v.Trim(), out var r) ? r : def;
            }
            catch { return def; }
        }

        /// <summary>读字符串配置。</summary>
        private static string LoadCfgStr(string key, string def)
        {
            try
            {
                var v = GetConfigValue(key);
                return string.IsNullOrWhiteSpace(v) ? def : v.Trim();
            }
            catch { return def; }
        }

        private static float Distance(Point a, Point b)
        {
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public void Dispose()
        {
            _linePen.Dispose();
            _borderPen.Dispose();
            Stop();
        }
    }

    // ==========================================================================
    // 全屏透明置顶画布（对应 WGestures 的 CanvasWindow + DiBitmap）
    //    - 分层窗口 WS_EX_LAYERED：可逐像素 alpha，实现透明画线。
    //    - WS_EX_TRANSPARENT：鼠标事件穿透（画布不挡点击）。
    //    - WS_EX_NOACTIVATE：不抢焦点。
    //    - 窗口在独立线程创建并跑消息泵（与 WGestures 的 CanvasWindow 线程一致）。
    //    - 绘制用 32bppArgb DIB + GDI+，再经 UpdateLayeredWindow 推到屏幕。
    // ==========================================================================
    internal class OverlayCanvas : IDisposable
    {
        private LineNative.WndProc _wndProc; // 保活
        private IntPtr _hwnd;
        private IntPtr _memDc;
        private IntPtr _hBitmap;
        private Graphics _graphics;
        private Rectangle _virtualScreen;
        private Thread _thread;
        private AutoResetEvent _ready = new AutoResetEvent(false);
        private Exception _initError;

        /// <summary>置顶看门狗间隔：内容显示期间每隔这么久把自己重新压到所有置顶窗口之上。</summary>
        private const int TopmostWatchdogMs = 400;
        private long _lastTopmostTick;

        public bool Started { get; private set; }

        public void Start()
        {
            if (Started) return;
            Started = true;

            _thread = new Thread(() =>
            {
                try
                {
                    // 多显示器：取整个虚拟屏幕范围
                    _virtualScreen = new Rectangle(
                        LineNative.GetSystemMetrics(LineNative.SM_XVIRTUALSCREEN),
                        LineNative.GetSystemMetrics(LineNative.SM_YVIRTUALSCREEN),
                        LineNative.GetSystemMetrics(LineNative.SM_CXVIRTUALSCREEN),
                        LineNative.GetSystemMetrics(LineNative.SM_CYVIRTUALSCREEN));

                    _wndProc = WndProc;
                    var wc = new LineNative.WNDCLASSEX
                    {
                        cbSize = (uint)Marshal.SizeOf(typeof(LineNative.WNDCLASSEX)),
                        style = 0,
                        lpfnWndProc = _wndProc,
                        hInstance = LineNative.GetModuleHandle(null),
                        lpszClassName = "ScreenLineOverlay"
                    };
                    LineNative.RegisterClassEx(ref wc);

                    _hwnd = LineNative.CreateWindowEx(
                        LineNative.WS_EX_LAYERED | LineNative.WS_EX_TOPMOST | LineNative.WS_EX_TOOLWINDOW
                        | LineNative.WS_EX_TRANSPARENT | LineNative.WS_EX_NOACTIVATE,
                        wc.lpszClassName, null, LineNative.WS_POPUP,
                        _virtualScreen.X, _virtualScreen.Y, _virtualScreen.Width, _virtualScreen.Height,
                        IntPtr.Zero, IntPtr.Zero, wc.hInstance, IntPtr.Zero);
                    if (_hwnd == IntPtr.Zero)
                        throw new InvalidOperationException("创建画布窗口失败: " + Marshal.GetLastWin32Error());

                    // 32bppArgb DIB 缓冲区（对应 DiBitmap）
                    _memDc = LineNative.CreateCompatibleDC(IntPtr.Zero);
                    var bmi = new LineNative.BITMAPINFO
                    {
                        bmiHeader = new LineNative.BITMAPINFOHEADER
                        {
                            biSize = (uint)Marshal.SizeOf(typeof(LineNative.BITMAPINFOHEADER)),
                            biWidth = _virtualScreen.Width,
                            biHeight = _virtualScreen.Height,
                            biPlanes = 1,
                            biBitCount = 32,
                            biCompression = 0
                        }
                    };
                    IntPtr bits;
                    _hBitmap = LineNative.CreateDIBSection(_memDc, ref bmi, LineNative.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
                    if (_hBitmap == IntPtr.Zero)
                        throw new InvalidOperationException("创建 DIB 失败: " + Marshal.GetLastWin32Error());

                    LineNative.SelectObject(_memDc, _hBitmap);
                    _graphics = Graphics.FromHdc(_memDc);
                    _graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    _graphics.CompositingMode = CompositingMode.SourceCopy;

                    LineNative.ShowWindow(_hwnd, LineNative.SW_SHOWNOACTIVATE);
                    RaiseTopmost();
                    // 看门狗：别的置顶窗口（任务栏、其它 overlay）后弹出会盖在自己上面，
                    // 只靠初始 WS_EX_TOPMOST 不够，定时重新插到置顶队列最前。
                    LineNative.SetTimer(_hwnd, (IntPtr)1, (uint)TopmostWatchdogMs, IntPtr.Zero);
                    _ready.Set();

                    LineNative.MSG msg;
                    while (LineNative.GetMessage(out msg, IntPtr.Zero, 0, 0) > 0)
                    {
                        LineNative.TranslateMessage(ref msg);
                        LineNative.DispatchMessage(ref msg);
                    }
                }
                catch (Exception e)
                {
                    _initError = e;
                    _ready.Set();
                }
            })
            {
                IsBackground = true,
                Name = "OverlayCanvas"
            };
            _thread.Start();

            _ready.WaitOne();
            if (_initError != null) throw _initError;
        }

        public Graphics BeginDraw()
        {
            LineNative.SelectObject(_memDc, _hBitmap);
            return _graphics;
        }

        public void EndDraw()
        {
            // GDI+ 绘制完成后重新选入位图，确保 UpdateLayeredWindow 读取最新内容
            LineNative.SelectObject(_memDc, _hBitmap);
        }

        /// <summary>把缓冲区整屏推送到分层窗口（对应 CanvasWindow.SetDiBitmap -> UpdateLayeredWindowIndirect）。</summary>
        public void Present()
        {
            var screenDc = LineNative.GetDC(IntPtr.Zero);
            try
            {
                LineNative.SelectObject(_memDc, _hBitmap);

                var dst = new LineNative.POINT { x = _virtualScreen.X, y = _virtualScreen.Y };
                var size = new LineNative.SIZE { cx = _virtualScreen.Width, cy = _virtualScreen.Height };
                var src = new LineNative.POINT { x = 0, y = 0 };
                var blend = new LineNative.BLENDFUNCTION
                {
                    BlendOp = LineNative.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = LineNative.AC_SRC_ALPHA
                };
                LineNative.UpdateLayeredWindow(_hwnd, screenDc, ref dst, ref size, _memDc, ref src, 0, ref blend, LineNative.ULW_ALPHA);

                // 画的过程中（鼠标移动很密）也顺便提一下层级，节流 120ms 防止过于频繁
                if (Environment.TickCount64 - _lastTopmostTick > 120) RaiseTopmost();
            }
            finally
            {
                LineNative.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        /// <summary>
        /// 重新插到所有置顶窗口的最前面（HWND_TOPMOST + 不移动/不改尺寸/不抢焦点）。
        /// 置顶窗口之间仍有先后顺序，后弹出的置顶窗口会盖住先前的，所以需要反复调用。
        /// </summary>
        public void RaiseTopmost()
        {
            if (_hwnd == IntPtr.Zero) return;
            LineNative.SetWindowPos(_hwnd, LineNative.HWND_TOPMOST, 0, 0, 0, 0,
                LineNative.SWP_NOMOVE | LineNative.SWP_NOSIZE | LineNative.SWP_NOACTIVATE | LineNative.SWP_NOOWNERZORDER);
            _lastTopmostTick = Environment.TickCount64;
        }

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case LineNative.WM_CLOSE:
                    LineNative.DestroyWindow(hWnd);
                    return IntPtr.Zero;
                case LineNative.WM_DESTROY:
                    LineNative.KillTimer(hWnd, (IntPtr)1);
                    LineNative.PostQuitMessage(0);
                    return IntPtr.Zero;
                case LineNative.WM_TIMER:
                    RaiseTopmost();
                    return IntPtr.Zero;
                default:
                    return LineNative.DefWindowProc(hWnd, msg, wParam, lParam);
            }
        }

        public void Stop()
        {
            if (!Started) return;
            if (_hwnd != IntPtr.Zero)
            {
                LineNative.PostMessage(_hwnd, LineNative.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                _hwnd = IntPtr.Zero;
            }
            if (_thread != null && _thread.IsAlive) _thread.Join(2000);
            _thread = null;
            Started = false;
        }

        public void Dispose()
        {
            Stop();
            if (_graphics != null) { _graphics.Dispose(); _graphics = null; }
            if (_memDc != IntPtr.Zero) { LineNative.DeleteDC(_memDc); _memDc = IntPtr.Zero; }
            if (_hBitmap != IntPtr.Zero) { LineNative.DeleteObject(_hBitmap); _hBitmap = IntPtr.Zero; }
            if (_ready != null) { _ready.Dispose(); _ready = null; }
        }
    }

    // ==========================================================================
    // Win32 P/Invoke 声明（改名 LineNative，避免与 Hooks\Native.cs 冲突）
    // ==========================================================================
    internal static class LineNative
    {
        internal delegate IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        internal const uint WM_RBUTTONDOWN = 0x0204;
        internal const uint WM_RBUTTONUP = 0x0205;
        internal const uint WM_MOUSEMOVE = 0x0200;
        internal const uint WM_TIMER = 0x0113;
        internal const uint WM_CLOSE = 0x0010;
        internal const uint WM_DESTROY = 0x0002;
        internal const uint WM_QUIT = 0x0012;

        internal const int WS_POPUP = unchecked((int)0x80000000);
        internal const int WS_EX_LAYERED = 0x00080000;
        internal const int WS_EX_TOPMOST = 0x00000008;
        internal const int WS_EX_TOOLWINDOW = 0x00000080;
        internal const int WS_EX_TRANSPARENT = 0x00000020;
        internal const int WS_EX_NOACTIVATE = 0x08000000;

        internal const int SW_SHOWNOACTIVATE = 4;

        internal static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        internal const uint SWP_NOSIZE = 0x0001;
        internal const uint SWP_NOMOVE = 0x0002;
        internal const uint SWP_NOACTIVATE = 0x0010;
        internal const uint SWP_NOOWNERZORDER = 0x0200;

        internal const int SM_XVIRTUALSCREEN = 76;
        internal const int SM_YVIRTUALSCREEN = 77;
        internal const int SM_CXVIRTUALSCREEN = 78;
        internal const int SM_CYVIRTUALSCREEN = 79;

        internal const uint ULW_ALPHA = 0x00000002;
        internal const byte AC_SRC_OVER = 0;
        internal const byte AC_SRC_ALPHA = 1;
        internal const uint DIB_RGB_COLORS = 0;

        [StructLayout(LayoutKind.Sequential)]
        internal struct POINT { public int x; public int y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct SIZE { public int cx; public int cy; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        internal struct WNDCLASSEX
        {
            public uint cbSize;
            public uint style;
            public WndProc lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            [MarshalAs(UnmanagedType.LPTStr)] public string lpszMenuName;
            [MarshalAs(UnmanagedType.LPTStr)] public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern ushort RegisterClassEx(ref WNDCLASSEX lpWndClass);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        internal static extern IntPtr CreateWindowEx(int dwExStyle, string lpClassName, string lpWindowName,
            int dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

        [DllImport("user32.dll")]
        internal static extern IntPtr DefWindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        internal static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern bool PostQuitMessage(int nExitCode);

        [DllImport("user32.dll")]
        internal static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern IntPtr SetTimer(IntPtr hWnd, IntPtr nIDEvent, uint uElapse, IntPtr lpTimerFunc);

        [DllImport("user32.dll", SetLastError = true)]
        internal static extern bool KillTimer(IntPtr hWnd, IntPtr uIDEvent);

        [DllImport("user32.dll")]
        internal static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        internal static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        internal static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        internal static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        internal static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        internal static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int nIndex);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto)]
        internal static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint usage, out IntPtr ppvBits, IntPtr hSection, uint offset);

        [DllImport("gdi32.dll")]
        internal static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        internal static extern bool DeleteObject(IntPtr hgdiobj);

        [DllImport("user32.dll")]
        internal static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, uint crKey, ref BLENDFUNCTION pblend, uint dwFlags);
    }
}
