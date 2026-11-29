using System.Collections.Concurrent;
using System.Text;

namespace keyupMusic4
{
    /// <summary>
    /// Super(=F3) + Z 的入口：对当前前台窗口框选一块区域，生成一个 DWM 缩略图镜像窗口。
    /// 流程与 PowerToys CropAndLock 的 Thumbnail 模式一致：
    /// 取前台窗口 -> 全屏框选（限制在目标客户区内）-> 新建窗口挂 DwmRegisterThumbnail。
    /// </summary>
    internal static class ThumbnailCrop
    {
        // 键鼠钩子跑在非 UI 线程，查询句柄走这张线程安全的表；窗口关闭时自己摘掉
        private static readonly ConcurrentDictionary<IntPtr, ThumbnailCropWindow> _byHandle =
            new ConcurrentDictionary<IntPtr, ThumbnailCropWindow>();

        private static CropRegionSelector _selector;

        /// <summary>由 SuperClass 的 case Keys.Z 调用（注意：可能运行在键盘钩子线程）。</summary>
        public static void Trigger()
        {
            var huan = Huan.Instance;
            if (huan == null || huan.IsDisposed) return;

            try
            {
                // 框选要建窗口、要读屏幕，必须在 UI 线程
                huan.BeginInvoke(new Action(TriggerOnUiThread));
            }
            catch (Exception ex)
            {
                //Log.log("ThumbnailCrop.Trigger 失败：" + ex.Message);
            }
        }

        private static void TriggerOnUiThread()
        {
            try
            {
                if (_selector != null) return;   // 已经在框选中

                var target = Native.GetForegroundWindow();
                if (target == IntPtr.Zero || !CropNative.IsWindow(target))
                {
                    //Log.log("ThumbnailCrop 跳过：前台窗口无效");
                    return;
                }

                // 前台就是自己裁出来的镜像窗：再按一次无意义（PowerToys 同样跳过）
                if (IsCropWindow(target))
                {
                    //Log.log("ThumbnailCrop 跳过：前台是本程序的镜像窗");
                    return;
                }

                var client = CropNative.ClientAreaInScreenSpace(target);
                if (client.Width <= 8 || client.Height <= 8)
                {
                    //Log.log($"ThumbnailCrop 跳过：客户区太小 {client.Width}×{client.Height} hwnd=0x{target.ToInt64():X}");
                    return;
                }

                Native.GetWindowRect(target, out var windowRect);
                var targetWindowRect = CropNative.ToRectangle(windowRect);
                //Log.log($"ThumbnailCrop 开始框选 目标=0x{target.ToInt64():X} 客户区={client} 窗口={targetWindowRect}");

                _selector = new CropRegionSelector(target, client, screenRect =>
                {
                    _selector = null;
                    if (screenRect.HasValue)
                        CreateCropWindow(target, screenRect.Value, targetWindowRect);
                    //else
                        //Log.log("ThumbnailCrop 取消框选");
                });

                _selector.Show();
            }
            catch (Exception ex)
            {
                _selector = null;
                Log.log("ThumbnailCrop 启动框选失败：" + ex.Message);
            }
        }

        private static void CreateCropWindow(IntPtr target, Rectangle screenRect, Rectangle targetWindowRect)
        {
            try
            {
                // 选框是屏幕坐标，DWM 的 rcSource 要的是"以窗口左上角（含非客户区）为原点"的窗口坐标，
                // 所以减掉 GetWindowRect 的原点（PowerToys 里是加上 clientRect - windowRect 的 diff）
                var source = new Rectangle(
                    screenRect.X - targetWindowRect.X,
                    screenRect.Y - targetWindowRect.Y,
                    screenRect.Width,
                    screenRect.Height);

                var title = GetWindowTitle(target) + " (Cropped)";
                var window = new ThumbnailCropWindow(target, source, screenRect, title, screenRect.Size);
                window.Show();

                var handle = window.Handle;
                _byHandle[handle] = window;
                window.FormClosed += (s, e) => _byHandle.TryRemove(handle, out _);

                Log.log($"ThumbnailCrop 创建镜像窗 {screenRect.Width}×{screenRect.Height} src=0x{target.ToInt64():X}");
            }
            catch (Exception ex)
            {
                Log.log("ThumbnailCrop 创建镜像窗失败：" + ex.Message);
            }
        }

        private static bool IsCropWindow(IntPtr hwnd) => hwnd != IntPtr.Zero && _byHandle.ContainsKey(hwnd);

        private static ThumbnailCropWindow FindByHandle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return null;
            ThumbnailCropWindow window;
            return _byHandle.TryGetValue(hwnd, out window) ? window : null;
        }

        /// <summary>把动作切回 UI 线程执行（钩子回调不在 UI 线程，直接改 Form 会触发跨线程异常）。</summary>
        private static void BeginInvokeOnUi(Action action)
        {
            var huan = Huan.Instance;
            if (huan == null || huan.IsDisposed) return;

            try
            {
                huan.BeginInvoke(action);
            }
            catch (Exception ex)
            {
                Log.log("ThumbnailCrop 切回 UI 线程失败：" + ex.Message);
            }
        }

        /// <summary>
        /// 是否有镜像窗正持有鼠标捕获（= 用户正在拖动或缩放它）。
        /// 拖动窗口走的是原生 move/size 循环，靠 SetCapture 维持；一旦被别人 ReleaseCapture，拖动会立刻中断。
        /// </summary>
        public static bool AnyCaptureHeld()
        {
            var capture = CropNative.GetCapture();
            return capture != IntPtr.Zero && _byHandle.ContainsKey(capture);
        }

        /// <summary>当前是否还有镜像窗（替代原来 ExistProcess(PowerToysCropAndLock) 的前置判断）。</summary>
        public static bool AnyWindow() => !_byHandle.IsEmpty;

        private static bool IsArrowKey(Keys key) =>
            key == Keys.Up || key == Keys.Down || key == Keys.Left || key == Keys.Right;

        /// <summary>
        /// 键盘部分，移植自 Features\Keys\Other.cs 原来的 case Common.PowerToysCropAndLock：
        ///   Space → hideProcessTitle + MoveProcessWindow2 + CenterWindowOnScreen(chrome, true)
        ///   方向键 → MoveProcessWindow2(proc, key)（1px 微调）
        /// 由 OtherClass.HookEvent 在钩子链里调用；返回 true 表示这个键归镜像窗处理。
        /// 这里只做只读判断，真正的窗口动作切回 UI 线程。
        /// </summary>
        public static bool HandleKey(KeyboardMouseHook.KeyEventArgs e)
        {
            var foreground = Native.GetForegroundWindow();
            if (!IsCropWindow(foreground)) return false;
            if (e.key != Keys.Space && !IsArrowKey(e.key)) return false;

            var key = e.key;
            BeginInvokeOnUi(() =>
            {
                var window = FindByHandle(foreground);
                if (window == null || window.IsDisposed) return;

                if (key == Keys.Space)
                {
                    window.GoBorderless();
                    window.DockToBottom();
                    Common.CenterWindowOnScreen(Common.chrome, true);
                    Log.log("ThumbnailCrop 镜像窗 Space：去标题栏 + 沉底 + Chrome 居中");
                }
                else
                {
                    window.Nudge(key);
                }
            });

            // 原逻辑：方向键处理完要从 handling_keys 里摘掉，免得 LongPress 把它判成长按连发
            if (key != Keys.Space) Huan.handling_keys.TryRemove(key, out _);

            return true;
        }

        /// <summary>
        /// 鼠标部分，移植自 Features\Mouse\Other.cs 原来的 PowerToysCropAndLock(e)：
        ///   左键在屏幕左/右边缘松手 → 去标题栏 + 沉底 + Chrome 居中
        ///   左键在屏幕底边松手     → 关掉这个镜像窗
        ///   右键                  → quick_max_chrome(e.Pos)；光标在最左边时再翻页到顶部
        /// 原来的 move 分支靠反复 SendMessage(WM_NCLBUTTONDOWN, HTCAPTION) 让窗口能拖，
        /// 现在是自建窗口，客户区命中测试已经返回 HTCAPTION，系统原生拖动更跟手，
        /// 不再重复发（每帧重发会重启移动循环，反而抖）。
        /// </summary>
        public static bool HandleMouse(KeyboardMouseHook.MouseEventArgs e)
        {
            var foreground = Native.GetForegroundWindow();
            if (!IsCropWindow(foreground)) return false;

            var screen = Screen.PrimaryScreen.Bounds;

            var isEdgeRelease = e.Msg == MouseMsg.click_up && (e.X == 0 || e.X == screen.Right - 1);
            var isBottomRelease = e.Msg == MouseMsg.click_up && e.Y == screen.Bottom - 1;
            var isRightUp = e.Msg == MouseMsg.click_r_up;

            if (!isEdgeRelease && !isBottomRelease && !isRightUp) return false;

            var point = e.Pos;
            var atLeftEdge = e.X == 0;

            BeginInvokeOnUi(() =>
            {
                var window = FindByHandle(foreground);
                if (window == null || window.IsDisposed) return;

                if (isEdgeRelease)
                {
                    // 和原代码顺序一致：左右边缘优先判断，角落同时命中两边时按归位处理。
                    // 必须延后执行：松手那刻原生 move 循环还会做最后一次 SetWindowPos，当场摆位会被它盖回去（闪一下）。
                    var rightEdge = e.X != 0;
                    window.RunAfterDrag(() =>
                    {
                        window.GoBorderless();
                        window.DockToBottom(rightEdge);
                    });
                    Common.CenterWindowOnScreen(Common.chrome, true);
                }
                else if (isBottomRelease)
                {
                    Log.log("ThumbnailCrop 镜像窗 底边松手 → 关闭");
                    window.RunAfterDrag(() => window.Close());
                }
                else
                {
                    Common.quick_max_chrome(point);
                    if (atLeftEdge)
                    {
                        Common.SS().KeyPress(Keys.F);
                        Common.SS().MouseWhell(-120 * 9);
                    }
                }
            });

            return true;
        }

        private static string GetWindowTitle(IntPtr hwnd)
        {
            try
            {
                var sb = new StringBuilder(512);
                Native.GetWindowText(hwnd, sb, sb.Capacity);
                var title = sb.ToString().Trim();
                return string.IsNullOrEmpty(title) ? "Window" : title;
            }
            catch
            {
                return "Window";
            }
        }
    }
}
