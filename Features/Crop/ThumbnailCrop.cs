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

        // 右键按下时的屏幕坐标（钩子线程写、钩子线程读）：抬起时用它区分"点击"和"拖动平移"。
        private static bool _rightDownValid;
        private static Point _rightDownPos;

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

                // 上次框选若异常退出，系统光标可能还锁着，开新的一次前先解除
                CropNative.ReleaseCursorClip();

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

                // Chrome：把最上面那条（标签页 + 地址栏 + 分隔线）也刨掉，框选只能落在网页画面里，
                // 效果和 PowerToys 一样——鼠标到不了窗口边框/工具栏，压暗的工具栏也提示了“这里不能选”。
                // 其它窗口仍然用整个客户区。
                var chromeContent = Common.GetChromeContentArea(target);
                if (!chromeContent.IsEmpty) client = chromeContent;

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

                // 镜像窗的标题由窗口自己抄源窗口（见 ThumbnailCropWindow.SyncTitle）；
                // 这里传的只是读不到标题时的兜底名
                var title = GetWindowTitle(target);

                // 取景/缩放的可活动范围 = 源窗口“真正有画面”的那块（Chrome 是网页内容区，其它是客户区），
                // 同样换算到窗口坐标。右键平移、拖边框放大都夹在这个范围里：
                // 完全裁剪时范围正好等于选框 → 一格都拖不动；否则多出来的只会是窗口阴影/黑边。
                var boundScreen = Common.GetChromeContentArea(target);
                if (boundScreen.IsEmpty || boundScreen.Width <= 0)
                    boundScreen = CropNative.ClientAreaInScreenSpace(target);
                var bound = new Rectangle(
                    boundScreen.X - targetWindowRect.X,
                    boundScreen.Y - targetWindowRect.Y,
                    boundScreen.Width,
                    boundScreen.Height);

                var window = new ThumbnailCropWindow(target, source, screenRect, title, screenRect.Size, bound);
                window.Show();

                var handle = window.Handle;
                _byHandle[handle] = window;
                window.FormClosed += (s, e) =>
                {
                    _byHandle.TryRemove(handle, out _);
                    SaveAll();          // 关掉一扇就从存档里划掉，免得重启后又冒出来
                };

                SaveAll();

                Log.log($"ThumbnailCrop 创建镜像窗 {screenRect.Width}×{screenRect.Height} src=0x{target.ToInt64():X} 可活动范围={bound.Width}×{bound.Height}");
            }
            catch (Exception ex)
            {
                Log.log("ThumbnailCrop 创建镜像窗失败：" + ex.Message);
            }
        }

        private static bool IsCropWindow(IntPtr hwnd) => hwnd != IntPtr.Zero && _byHandle.ContainsKey(hwnd);

        /// <summary>这扇窗口是不是本模块的裁剪镜像窗（置顶描边要跳过它：它自己管边框色）。</summary>
        public static bool OwnsWindow(IntPtr hwnd) => IsCropWindow(hwnd);

        // 上次写盘的内容：不一致才写，避免每秒都在动磁盘
        private static string _lastSavedJson;

        /// <summary>
        /// 把当前所有镜像窗的状态存进 log\crop_windows.json。
        /// 由镜像窗的 1 秒定时器调（窗口动了/拖了边框/右键平移过都会自然反映进去），创建和关闭时也各存一次。
        /// </summary>
        public static void SaveAll()
        {
            try
            {
                var layouts = new List<CropLayout>();
                foreach (var window in _byHandle.Values)
                {
                    if (window == null || window.IsDisposed || !window.IsHandleCreated) continue;
                    layouts.Add(window.CaptureLayout());
                }

                var json = CropSession.Serialize(layouts);
                if (string.IsNullOrEmpty(json)) return;

                // 内容没变就不重复写盘；但存档文件被删掉过（清理、被别的程序动了）时必须补写回来，
                // 否则内存里认着"上次存的还是这个样子"，文件却一直不存在，重启就恢复不出窗口。
                if (json == _lastSavedJson && CropSession.Exists) return;

                CropSession.Write(json);
                _lastSavedJson = json;
            }
            catch (Exception ex)
            {
                Log.log("ThumbnailCrop.SaveAll 失败：" + ex.Message);
            }
        }

        /// <summary>
        /// 程序刚启动时把上次留下的镜像窗摆回来（等价"重启本程序，裁剪窗口不关"）。
        /// 只恢复源窗口还活着、进程 ID 也对的：窗口句柄在重启间隔里可能已经被别的窗口复用。
        /// </summary>
        public static void RestoreSaved()
        {
            try
            {
                var saved = CropSession.Load();
                if (saved.Count == 0)
                {
                    Log.log($"ThumbnailCrop 重启恢复镜像窗 0 扇（没有存档：{CropSession.Path}）");
                    return;
                }

                _lastSavedJson = CropSession.Serialize(saved);   // 先认下来，免得启动瞬间又写一遍

                var restored = 0;
                foreach (var layout in saved)
                {
                    if (layout == null) continue;

                    var source = new IntPtr(layout.Source);
                    if (source == IntPtr.Zero || !CropNative.IsWindow(source)) continue;

                    var pid = CropNative.WindowProcessId(source);
                    if (pid == 0) continue;
                    if (layout.SourcePid != 0 && pid != layout.SourcePid) continue;   // 句柄被别人复用了
                    if (pid == Environment.ProcessId) continue;                        // 别拿自己的窗口当源

                    if (layout.SrcW <= 0 || layout.SrcH <= 0) continue;
                    if (layout.ClientW <= 0 || layout.ClientH <= 0) continue;
                    if (layout.BndW <= 0 || layout.BndH <= 0) continue;

                    var window = new ThumbnailCropWindow(
                        source,
                        new Rectangle(layout.SrcX, layout.SrcY, layout.SrcW, layout.SrcH),
                        new Rectangle(layout.TgtX, layout.TgtY, layout.TgtW, layout.TgtH),
                        string.IsNullOrEmpty(layout.Title) ? "窗口" : layout.Title,
                        new Size(layout.ClientW, layout.ClientH),
                        new Rectangle(layout.BndX, layout.BndY, layout.BndW, layout.BndH));

                    window.Show();
                    window.RestoreLayout(layout);

                    var handle = window.Handle;
                    _byHandle[handle] = window;
                    window.FormClosed += (s, e) =>
                    {
                        _byHandle.TryRemove(handle, out _);
                        SaveAll();
                    };

                    restored++;
                }

                if (restored > 0)
                {
                    Log.log($"ThumbnailCrop 重启恢复镜像窗 {restored} 扇");
                    SaveAll();
                }
                else
                {
                    Log.log($"ThumbnailCrop 重启恢复镜像窗 0 扇（存档 {saved.Count} 条，源窗口已关或句柄失效）");
                    _lastSavedJson = null;   // 全是废记录：清掉存档，别每次启动都拿它再试一遍
                    SaveAll();
                }
            }
            catch (Exception ex)
            {
                Log.log("ThumbnailCrop.RestoreSaved 失败：" + ex.Message);
            }
        }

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

                    // 从镜像窗触发的隐藏一律把 Chrome 甩到屏幕右边（不从裁剪窗这边跟着换方向）。
                    // 裁剪窗沉右边时它会压住那 8px，那种情况点右边缘是镜像窗自己的沉底手势。
                    var screen = Screen.PrimaryScreen.Bounds;
                    var dockRight = window.Left >= screen.Right - window.Width;
                    Common.CenterWindowOnScreen(Common.chrome, true, true);

                    window.ApplyZOrder();   // Chrome 刚被甩到屏幕外，置顶状态当场切过去
                    Log.log($"ThumbnailCrop 镜像窗 Space：去标题栏 + 沉{(dockRight ? "右" : "左")}底 + Chrome 甩到右边屏幕外");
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
        ///   右键拖动               → 平移取景框（窗口自己处理）
        ///   右键单击               → 不做事（原来“在裁剪窗和 Chrome 之间切换/最大化”的右键动作已取消）
        /// 原来的 move 分支靠反复 SendMessage(WM_NCLBUTTONDOWN, HTCAPTION) 让窗口能拖，
        /// 现在是自建窗口，客户区命中测试已经返回 HTCAPTION，系统原生拖动更跟手，
        /// 不再重复发（每帧重发会重启移动循环，反而抖）。
        /// </summary>
        public static bool HandleMouse(KeyboardMouseHook.MouseEventArgs e)
        {
            var foreground = Native.GetForegroundWindow();
            if (!IsCropWindow(foreground)) return false;

            var screen = Screen.PrimaryScreen.Bounds;

            // 右键按下先记个起点：抬起时比位移，判断这次右键到底是"点击"还是"拖动画框"。
            if (e.Msg == MouseMsg.click_r)
            {
                _rightDownPos = e.Pos;
                _rightDownValid = true;
                return false;
            }

            var isEdgeRelease = e.Msg == MouseMsg.click_up && (e.X == 0 || e.X == screen.Right - 1);
            var isBottomRelease = e.Msg == MouseMsg.click_up && e.Y == screen.Bottom - 1;
            var isRightUp = e.Msg == MouseMsg.click_r_up;

            var rightDragged = isRightUp && _rightDownValid &&
                (Math.Abs(e.X - _rightDownPos.X) > 3 || Math.Abs(e.Y - _rightDownPos.Y) > 3);
            if (isRightUp) _rightDownValid = false;

            if (!isEdgeRelease && !isBottomRelease && !isRightUp) return false;

            // 右键拖动 = 平移镜像窗的取景框（窗口自己已经处理了画面），别再顺手把 Chrome 最大化
            if (rightDragged)
            {
                Log.log($"ThumbnailCrop 右键拖动({_rightDownPos.X},{_rightDownPos.Y})→({e.X},{e.Y}) → 跳过右键点击动作");
                return true;
            }

            // 必须在钩子线程当场取：切回 UI 线程时缩放循环多半已经退出（WM_EXITSIZEMOVE 已处理），
            // 那时再问 IsResizing 就永远是 false，底边松手会把刚拖过边框的窗口直接关掉。
            var windowNow = FindByHandle(foreground);
            var wasResizing = windowNow != null && !windowNow.IsDisposed && windowNow.IsResizing;

            BeginInvokeOnUi(() =>
            {
                var window = FindByHandle(foreground);
                if (window == null || window.IsDisposed) return;

                // 拖边框改大小也会在屏幕边缘/底边松手，别把它当成"沉底"或"关闭"的手势
                if (wasResizing)
                {
                    Log.log("ThumbnailCrop 拖边框缩放结束 → 跳过沉底/关闭手势");
                    return;
                }

                if (isEdgeRelease)
                {
                    // 和原代码顺序一致：左右边缘优先判断，角落同时命中两边时按归位处理。
                    // 必须延后执行：松手那刻原生 move 循环还会做最后一次 SetWindowPos，当场摆位会被它盖回去（闪一下）。
                    var rightEdge = e.X != 0;
                    window.RunAfterDrag(() =>
                    {
                        window.GoBorderless();
                        window.DockToBottom(rightEdge);
                        window.ApplyZOrder();   // Chrome 已经甩到屏幕外（下面那行 CenterWindowOnScreen 先执行）
                    });
                    // 从镜像窗触发的隐藏一律把 Chrome 甩到屏幕右边（与 Space 一致），
                    // 不管镜像窗沉在哪一边
                    Common.CenterWindowOnScreen(Common.chrome, true, true);
                }
                else if (isBottomRelease)
                {
                    Log.log("ThumbnailCrop 镜像窗 底边松手 → 关闭");
                    window.RunAfterDrag(() => window.Close());
                }
                // 右键单击（未拖动）不做事：原来在这里 quick_max_chrome 切到 Chrome 的功能已取消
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
