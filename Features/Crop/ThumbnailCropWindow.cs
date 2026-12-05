using System.Runtime.InteropServices;
using System.Windows.Forms;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    /// <summary>
    /// 一个挂着 DWM 缩略图的窗口：把源窗口的指定区域实时镜像到本窗口客户区。
    /// 对应 PowerToys ThumbnailCropAndLockWindow，但缩放规则改成了"固定比例、改大小只改取景范围"。
    ///
    /// 特点（也是 DWM 缩略图这个方案的原理）：
    /// - 画面由 DWM 合成器直接采样源窗口表面，零拷贝、几乎不吃 CPU，源窗口被遮挡也照样更新；
    /// - 画面像素不随窗口大小变化（_scale 在创建时算定），拖边框放大 = 露出源窗口更多相邻区域；
    /// - 源窗口最小化后没有内容；源窗口销毁后缩略图失效（本类会顺手关掉自己）。
    /// </summary>
    internal sealed class ThumbnailCropWindow : Form
    {
        private readonly IntPtr _sourceWindow;
        private readonly Rectangle _sourceRect;        // 初始裁剪区（源窗口坐标，含非客户区原点）
        private readonly Rectangle _targetScreenRect;  // 源窗口在屏幕上的矩形，仅用于初始摆放
        /// <summary>
        /// 取景/缩放的可活动范围（窗口坐标）：源窗口真正有画面的那块。
        /// Chrome 是网页内容区，其它窗口是客户区。右键平移与拖边框都夹在这里，
        /// 完全裁剪时它正好等于选框 → 拖不动，也不会出现黑边。
        /// </summary>
        private readonly Rectangle _contentBound;
        private readonly System.Windows.Forms.Timer _aliveTimer;

        private IntPtr _thumbnail = IntPtr.Zero;
        private IntPtr _iconSource = IntPtr.Zero;   // 上次抄的源窗口图标句柄（变了才重建）
        private IntPtr _ownIcon = IntPtr.Zero;      // 自己合成出来的大图标（换的时候要销毁）
        private IntPtr _ownIconSmall = IntPtr.Zero; // 自己合成出来的 16px 小图标（标题栏用）

        /// <summary>
        /// 画面缩放比例：创建时算一次就固定，之后窗口怎么拖都不变（1 = 原始像素 1:1）。
        /// 只有"选中的区域比屏幕还大"时才会小于 1，保证初次就能看到完整的框选范围。
        /// </summary>
        private double _scale;

        /// <summary>
        /// 当前可见区域左上角（源窗口坐标，浮点以吃下拉伸时的亚像素偏移）。
        /// 往右/下拖边框变大 → 露出右边/下边的相邻画面；拖左/上边框 → 取景框跟着往左/上移，
        /// 这样被拖的那条边下面始终是同一块源画面，不会"画面整体跟着窗口跑"。
        /// </summary>
        private float _originX;
        private float _originY;

        private bool _track;
        private Point _lastClientOrigin;
        private Size _lastClientSize;
        private bool _resizing;

        /// <summary>镜像窗标题的前缀：一眼看出这扇窗是"裁剪复制"出来的，不是原程序本体。</summary>
        private const string MirrorTag = "+ ";

        /// <summary>源窗口读不到标题时用的兜底名字（创建时传进来的那个）。</summary>
        private readonly string _fallbackTitle;

        public ThumbnailCropWindow(IntPtr sourceWindow, Rectangle sourceRect, Rectangle targetScreenRect, string title,
            Size initialClientSize, Rectangle contentBound)
        {
            _sourceWindow = sourceWindow;
            _sourceRect = sourceRect;
            _targetScreenRect = targetScreenRect;
            _contentBound = contentBound;
            _fallbackTitle = title;
            _originX = sourceRect.X;
            _originY = sourceRect.Y;

            SyncTitle();
            SyncIcon();
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.Manual;
            // 源窗口被甩到屏幕外时镜像窗置顶；源窗口在屏内看得见时撤掉置顶、待它下面（别盖到召回来的 Chrome）。
            // 具体在 ApplyZOrder() 里按"源窗口还在不在屏幕里"实时算。
            TopMost = false;   // 显示(OnShown)时由 ApplyZOrder() 定下来，先不置顶免得闪一下
            ShowInTaskbar = true;
            BackColor = Color.Black;
            DoubleBuffered = true;
            MinimumSize = new Size(120, 90);
            MaximizeBox = false;   // 没有最大化的意义，双击也只吞掉（见 WndProc 的 WM_NCLBUTTONDBLCLK）

            // 初始按 1:1 显示裁剪区（和 PowerToys 一样），但不超过源窗口所在显示器的可用区域
            var wa = Screen.FromRectangle(targetScreenRect).WorkingArea;
            var w = Math.Min(initialClientSize.Width, (int)(wa.Width * 0.9));
            var h = Math.Min(initialClientSize.Height, (int)(wa.Height * 0.9));
            ClientSize = new Size(Math.Max(MinimumSize.Width, w), Math.Max(MinimumSize.Height, h));

            // 装得下就 1:1；装不下就整体缩小到能装下，这个比例之后固定
            var client = ClientSize;
            _scale = Math.Min(1.0, Math.Min(
                sourceRect.Width > 0 ? (double)client.Width / sourceRect.Width : 1.0,
                sourceRect.Height > 0 ? (double)client.Height / sourceRect.Height : 1.0));
            if (_scale <= 0) _scale = 1.0;

            PlaceBesideTarget(wa);

            // 源窗口被关掉后缩略图就没意义了，顺手把镜像窗也关掉
            _aliveTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _aliveTimer.Tick += (s, e) =>
            {
                if (!CropNative.IsWindow(_sourceWindow))
                {
                    Close();
                    return;
                }

                // 原窗口标题会变（浏览器换标签、未读数变化），标题跟着抄，才不会显得是死标题
                SyncTitle();
                SyncIcon();

                // 源窗口被甩到屏幕外／又挪回来时，置顶状态跟着切换
                ApplyZOrder();

                // 顺手把"窗口现在长什么样"存盘（和上次一样就不写），下次重启程序好摆回来
                ThumbnailCrop.SaveAll();
            };
        }

        /// <summary>把当前状态打包成可存盘的一行（重启后照着恢复）。</summary>
        public CropLayout CaptureLayout()
        {
            return new CropLayout
            {
                Source = _sourceWindow.ToInt64(),
                SourcePid = CropNative.WindowProcessId(_sourceWindow),
                SrcX = _sourceRect.X,
                SrcY = _sourceRect.Y,
                SrcW = _sourceRect.Width,
                SrcH = _sourceRect.Height,
                BndX = _contentBound.X,
                BndY = _contentBound.Y,
                BndW = _contentBound.Width,
                BndH = _contentBound.Height,
                TgtX = _targetScreenRect.X,
                TgtY = _targetScreenRect.Y,
                TgtW = _targetScreenRect.Width,
                TgtH = _targetScreenRect.Height,
                Left = Left,
                Top = Top,
                ClientW = ClientSize.Width,
                ClientH = ClientSize.Height,
                OriginX = _originX,
                OriginY = _originY,
                Scale = _scale,
                Borderless = _borderless,
                Title = _fallbackTitle
            };
        }

        /// <summary>
        /// 按存盘记录把窗口摆回来：位置、客户区尺寸、是否无边框、固定的缩放比例、取景原点。
        /// Show() 之后调用（那时缩略图已经注册好）。
        /// </summary>
        public void RestoreLayout(CropLayout layout)
        {
            if (layout == null) return;

            _track = false;

            if (layout.Borderless && !_borderless)
            {
                _borderless = true;
                FormBorderStyle = FormBorderStyle.None;
                CropNative.CleanFrame(Handle);
            }

            // 上次摆的位置可能已经不在任何显示器上了（拔了外接屏/分辨率变了），
            // 那种情况挪回主屏，别让窗口恢复出来却看不见
            var want = new Rectangle(layout.Left, layout.Top, Math.Max(1, layout.ClientW), Math.Max(1, layout.ClientH));
            if (!Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(want)))
            {
                var wa = Screen.PrimaryScreen.WorkingArea;
                want.X = Math.Max(wa.Left, Math.Min(want.X, wa.Right - 60));
                want.Y = Math.Max(wa.Top, Math.Min(want.Y, wa.Bottom - 60));
            }
            Location = new Point(want.X, want.Y);
            if (layout.ClientW > 0 && layout.ClientH > 0)
                ClientSize = new Size(layout.ClientW, layout.ClientH);

            if (layout.Scale > 0) _scale = layout.Scale;
            _originX = layout.OriginX;
            _originY = layout.OriginY;

            ClampOrigin();          // 源窗口这会儿尺寸可能变了，先夹进可活动范围
            UpdateThumbnail();

            _lastClientOrigin = PointToScreen(Point.Empty);
            _lastClientSize = ClientSize;
            _track = true;

            ApplyZOrder();   // 恢复出来的窗口也要按当前源窗口位置决定置不置顶
        }

        /// <summary>
        /// 标题 = 原窗口标题（实时抄过来）+ 前缀标记。
        /// "复制原窗口"的标题，但前面挂一个 "+"，跟原窗口摆在一起时不会认错。
        /// </summary>
        private void SyncTitle()
        {
            var source = CropNative.WindowTitle(_sourceWindow);
            if (string.IsNullOrWhiteSpace(source)) source = _fallbackTitle;

            var want = MirrorTag + source;
            if (Text != want) Text = want;
        }

        /// <summary>
        /// 图标也抄源窗口，但整体按半透明画淡一点：和原窗口并排放在任务栏/Alt-Tab 里
        /// 一眼能看出哪扇是复制出来的，又不会抢原图标的眼。
        /// 只在源窗口图标句柄变了才重建，免得每秒重画一次图标。
        /// </summary>
        private void SyncIcon()
        {
            var want = CropNative.WindowIconHandle(_sourceWindow);
            if (want == IntPtr.Zero) return;      // 源窗口没有图标（控制台、部分 UWP），保留默认图标
            if (want == _iconSource) return;      // 没变

            // 32px 给任务栏/Alt-Tab，16px 给标题栏：小图标单独按 16px 画，
            // 不然系统把 32px 缩下来会糊。
            IntPtr made = IntPtr.Zero, madeSmall = IntPtr.Zero;
            var big = CropNative.FadedIcon(_sourceWindow, 32);
            if (big != null) { made = big.GetHicon(); big.Dispose(); }
            var small = CropNative.FadedIcon(_sourceWindow, 16);
            if (small != null) { madeSmall = small.GetHicon(); small.Dispose(); }

            if (made == IntPtr.Zero && madeSmall == IntPtr.Zero) return;

            var oldBig = _ownIcon;
            var oldSmall = _ownIconSmall;
            if (made != IntPtr.Zero) _ownIcon = made;
            if (madeSmall != IntPtr.Zero) _ownIconSmall = madeSmall;
            _iconSource = want;

            if (made != IntPtr.Zero)
            {
                try { Icon = System.Drawing.Icon.FromHandle(made); }
                catch { }
            }

            ApplySmallIcon();

            CropNative.DestroyIconSafe(oldBig);
            CropNative.DestroyIconSafe(oldSmall);
        }

        /// <summary>标题栏那枚 16px 小图标要单独设（系统自己缩大图标会发灰）。窗口句柄重建后要重设。</summary>
        private void ApplySmallIcon()
        {
            if (!IsHandleCreated || _ownIconSmall == IntPtr.Zero) return;
            CropNative.SetSmallIcon(Handle, _ownIconSmall);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplySmallIcon();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RegisterThumbnail();

            // 客户区整块就是画面：窗口自带的浅色标题栏/边框和 1px 高光边都会在画面四周描一圈白，
            // 让系统按暗色主题画、而且不描边
            CropNative.CleanFrame(Handle);

            ApplyZOrder();

            _lastClientOrigin = PointToScreen(Point.Empty);
            _lastClientSize = ClientSize;
            _track = true;
        }

        /// <summary>
        /// 源窗口是不是被甩到屏幕外面了：Space 的 CenterWindowOnScreen(chrome, true) 会把 Chrome 摆到
        /// 屏幕右边缘之外（x = 屏宽 - 7），只剩一条几像素的边挂在屏内。
        /// 以"可见画面有多少落在显示器里"来判，不认得那么死：屏内面积 ≤ 10% 就算在屏幕外。
        /// </summary>
        private bool SourceParkedOffScreen()
        {
            if (!CropNative.IsWindow(_sourceWindow)) return false;

            var frame = CropNative.VisibleFrameScreen(_sourceWindow);
            if (frame.Width <= 0 || frame.Height <= 0) return false;

            long area = (long)frame.Width * frame.Height;
            long onScreen = 0;
            foreach (var screen in Screen.AllScreens)
            {
                var hit = Rectangle.Intersect(frame, screen.Bounds);
                if (hit.Width > 0 && hit.Height > 0) onScreen += (long)hit.Width * hit.Height;
            }

            return onScreen * 10 <= area;
        }

        /// <summary>
        /// 源窗口的可见画面和镜像窗矩形有没有交叠。
        /// 源窗口在屏内、而且真的压在镜像窗上时，镜像窗才需要让位（否则一直置顶没影响）。
        /// </summary>
        private bool OverlapsSource()
        {
            if (!CropNative.IsWindow(_sourceWindow)) return false;

            var frame = CropNative.VisibleFrameScreen(_sourceWindow);
            if (frame.Width <= 0 || frame.Height <= 0) return false;

            var hit = Rectangle.Intersect(frame, Bounds);
            return hit.Width > 0 && hit.Height > 0;
        }

        /// <summary>
        /// z 序：
        ///   源窗口被甩到屏幕外 → 镜像窗置顶（源窗口一片空白，镜像窗要一直看得见）；
        ///   源窗口在屏内、但没压到镜像窗 → 照样置顶；
        ///   源窗口在屏内且压在镜像窗上 → 撤掉置顶并待它下面，不能盖到刚召回来的 Chrome 上。
        /// 每次激活、显示、去标题栏、沉底和定时器 tick 都重算一遍，源窗口状态一变就跟着切。
        /// </summary>
        public void ApplyZOrder()
        {
            if (!IsHandleCreated || IsDisposed) return;
            if (!CropNative.IsWindow(_sourceWindow)) return;

            // 以窗口真实 exstyle 为准：Form.TopMost 属性可能和实际状态对不上
            //（构造时设的 false，后来被别的路径置了顶，属性还是 false，那分支就再也不会去撤销）。
            bool realTop = Common.IsWindowTopMost(Handle);
            bool wantTop = SourceParkedOffScreen() || !OverlapsSource();
            // 源窗口自己是不是置顶层：CenterWindowOnScreen 会把它 SetWindowPos(HWND_TOPMOST)。
            // 置顶层的窗口只能被同在置顶层的窗口按"插在它后面"排到下面，
            // 所以源窗口自己置顶时不能撤我们的置顶（撤了反而被其它普通窗口盖住，而且每秒一撤一插会闪）。
            bool sourceTop = Common.IsWindowTopMost(_sourceWindow);

            if (wantTop)
            {
                if (!realTop) SetRealTopMost(true);
                if (!TopMost) TopMost = true;
            }
            else
            {
                if (!sourceTop)
                {
                    if (realTop) SetRealTopMost(false);
                    if (TopMost) TopMost = false;
                }
                KeepBelowSource();
            }
        }

        /// <summary>
        /// 直接按 Win32 的 WS_EX_TOPMOST 打一次，绕过 Form.TopMost 属性和实际状态可能脱钩的问题。
        /// HWND_NOTOPMOST 会把它插到所有非置顶窗口之上，所以这里必须紧跟着 KeepBelowSource()。
        /// </summary>
        private void SetRealTopMost(bool on)
        {
            try
            {
                Native.SetWindowPos(Handle, on ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST,
                    0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            catch { }
        }

        /// <summary>
        /// 把镜像窗插到源窗口"下面一格"：源窗口绝不被挡（Chrome 被整块盖住会停止出帧，
        /// DWM 缩略图就冻结）。只在源窗口跑到屏幕外、镜像窗不置顶时用得上。
        /// </summary>
        public void KeepBelowSource()
        {
            try
            {
                if (!IsHandleCreated) return;
                if (!CropNative.IsWindow(_sourceWindow)) return;
                CropNative.SetBelow(Handle, _sourceWindow);
            }
            catch { }
        }

        private const int WM_NCHITTEST = 0x0084;
        private const int WM_NCMOUSEMOVE = 0x00A0;
        private const int WM_NCLBUTTONDBLCLK = 0x00A3;
        private const int WM_NCRBUTTONDOWN = 0x00A4;
        private const int WM_NCRBUTTONUP = 0x00A5;
        private const int WM_MOUSEMOVE = 0x0200;
        private const int WM_RBUTTONDOWN = 0x0204;
        private const int WM_RBUTTONUP = 0x0205;
        private const int WM_CAPTURECHANGED = 0x0215;
        private const int WM_SIZING = 0x0214;
        private const int WM_ENTERSIZEMOVE = 0x0231;
        private const int WM_EXITSIZEMOVE = 0x0232;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;
        private const int HTLEFT = 10;
        private const int HTRIGHT = 11;
        private const int HTTOP = 12;
        private const int HTTOPLEFT = 13;
        private const int HTTOPRIGHT = 14;
        private const int HTBOTTOM = 15;
        private const int HTBOTTOMLEFT = 16;
        private const int HTBOTTOMRIGHT = 17;

        private const int WM_GETMINMAXINFO = 0x0024;
        private const int WM_ACTIVATE = 0x0006;

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public CropNative.POINT ptReserved;
            public CropNative.POINT ptMaxSize;
            public CropNative.POINT ptMaxPosition;
            public CropNative.POINT ptMinTrackSize;
            public CropNative.POINT ptMaxTrackSize;
        }

        /// <summary>
        /// 把可拖拽的最大尺寸钉死为"源窗口有画面的那块"。
        /// 客户区最多就是这个范围，所以拖边框再用力也只会停在满格，不会在画面四周露出纯黑。
        /// 上限是窗口外框，要加上当前非客户区厚度（无边框时就是 0）。
        /// </summary>
        private void LimitMaxTrackSize(IntPtr lParam)
        {
            var bound = SourceBound();
            if (bound.Width <= 0 || bound.Height <= 0) return;

            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);

            int nonClientW = Math.Max(0, Width - ClientSize.Width);
            int nonClientH = Math.Max(0, Height - ClientSize.Height);
            int maxW = (int)Math.Round(bound.Width * _scale) + nonClientW;
            int maxH = (int)Math.Round(bound.Height * _scale) + nonClientH;

            mmi.ptMaxTrackSize.X = Math.Max(mmi.ptMinTrackSize.X, maxW);
            mmi.ptMaxTrackSize.Y = Math.Max(mmi.ptMinTrackSize.Y, maxH);
            Marshal.StructureToPtr(mmi, lParam, false);
        }

        protected override void WndProc(ref Message m)
        {
            // 拖边框放大的上限 = 源窗口有画面的那块（见 LimitMaxTrackSize）：
            // 超过它就只是把窗口拉大、画面周围填纯黑，没有意义。
            if (m.Msg == WM_GETMINMAXINFO)
            {
                LimitMaxTrackSize(m.LParam);
                return;
            }

            // 被点一下 Windows 会把窗口提到最前 —— 平时正是我们想要的（简单置顶），
            // 但源窗口在屏幕外时得让它回到源窗口下面（见 ApplyZOrder）。
            if (m.Msg == WM_ACTIVATE)
            {
                base.WndProc(ref m);
                if ((int)m.WParam != 0) BeginInvoke(new Action(ApplyZOrder));
                return;
            }

            // 右键拖动要自己处理：必须先截住 WM_RBUTTONDOWN，不能交给 DefWindowProc，
            // 否则它会按 HTCAPTION 起一个原生"移动窗口"循环，画面就变成窗口在跑而不是取景框在跑。
            if (HandleRightPan(ref m)) return;

            // 双击客户区（命中 HTCAPTION）系统会最大化/还原：窗口一下子铺满屏幕，取景范围被夹到
            // 源窗口边界；再双击还原时原点已经被夹走 → 画面看着"跳了位置"。镜像窗没有最大化的意义，
            // 直接吞掉这个双击（最大化按钮也关了，见 ctor 的 MaximizeBox）。
            if (m.Msg == WM_NCLBUTTONDBLCLK) return;

            base.WndProc(ref m);

            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                _resizing = false;
                return;
            }
            if (m.Msg == WM_SIZING)
            {
                _resizing = true;
                return;
            }
            if (m.Msg == WM_EXITSIZEMOVE)
            {
                _resizing = false;
                Log.log($"ThumbnailCrop 缩放/移动结束 client={ClientSize.Width}×{ClientSize.Height} origin=({_originX:F0},{_originY:F0}) at=({Left},{Top})");
                return;
            }

            if (m.Msg != WM_NCHITTEST) return;
            if ((int)m.Result != HTCLIENT) return;

            // 客户区就是那块缩略图，本来就不可交互，所以让整块客户区都能拖窗：
            // 命中测试返回 HTCAPTION，系统直接走原生拖窗/双击最大化，不用自己实现拖拽。
            // 但去标题栏（Space）之后系统没有缩放边了，得自己划一圈热区出来，边框才拖得动。
            if (!_borderless)
            {
                m.Result = (IntPtr)HTCAPTION;
                return;
            }

            var screen = new Point(
                (short)((long)m.LParam & 0xFFFF),
                (short)(((long)m.LParam >> 16) & 0xFFFF));
            m.Result = (IntPtr)ClientHitTest(PointToClient(screen));
        }

        // ---------------- 右键拖动：平移取景框 ----------------

        private bool _rightPanning;
        private Point _panStartScreen;
        private float _panOriginX;
        private float _panOriginY;

        /// <summary>是否正在右键拖动平移（钩子那边据此判断"这次右键是拖动，不是点击"）。</summary>
        public bool IsRightPanning => _rightPanning;

        /// <summary>
        /// 右键按住并移动 = 平移取景原点：画面跟手走，能看到源窗口的其他区域；
        /// 右键按下不动仍是原来的右键点击（快速最大化 Chrome），由鼠标钩子按位移判定，这里无脑支持拖动。
        ///
        /// 客户区命中测试返回 HTCAPTION（为了左键能拖窗体），所以系统派发的是"非客户区"右键消息，
        /// 而且 DefWindowProc 会弹窗口系统菜单 —— 因此连 base.WndProc 都不能走，必须自己吞掉。
        /// 坐标统一用屏幕坐标，窗口自己有没有移动都不影响换算。
        /// </summary>
        private bool HandleRightPan(ref Message m)
        {
            switch (m.Msg)
            {
                case WM_NCRBUTTONDOWN:
                    // 只有 HTCAPTION（整块客户区）才平移；边框/标题栏上的右键还给系统
                    if ((int)m.WParam != HTCAPTION) return false;
                    BeginPan(MsgPoint(m.LParam));
                    return true;

                case WM_NCRBUTTONUP:
                    if (!_rightPanning) return false;
                    EndPan();
                    return true;

                case WM_NCMOUSEMOVE:
                    if (!_rightPanning) return false;
                    PanTo(MsgPoint(m.LParam));
                    return true;

                // 命中测试万一返回 HTCLIENT（边上或异常情况），客户端消息这条路也照样支持
                case WM_RBUTTONDOWN:
                    BeginPan(PointToScreen(MsgPoint(m.LParam)));
                    return true;

                case WM_RBUTTONUP:
                    if (!_rightPanning) return false;
                    EndPan();
                    return true;

                case WM_MOUSEMOVE:
                    if (!_rightPanning) return false;
                    PanTo(PointToScreen(MsgPoint(m.LParam)));
                    return true;

                case WM_CAPTURECHANGED:
                    if (!_rightPanning) return false;
                    _rightPanning = false;   // 捕获被抢走（切窗等）就结束，别卡在拖动状态
                    return false;
            }
            return false;
        }

        private void BeginPan(Point screen)
        {
            _rightPanning = true;
            _panStartScreen = screen;
            _panOriginX = _originX;
            _panOriginY = _originY;
            CropNative.SetCapture(Handle);
        }

        private void EndPan()
        {
            _rightPanning = false;
            CropNative.ReleaseCapture();
            Log.log($"ThumbnailCrop 右键平移结束 origin=({_originX:F0},{_originY:F0}) client={ClientSize.Width}×{ClientSize.Height}");
        }

        /// <summary>画面跟手：往右拖 → 取景框往左移，露出源窗口左边的内容。</summary>
        private void PanTo(Point screen)
        {
            var dx = screen.X - _panStartScreen.X;
            var dy = screen.Y - _panStartScreen.Y;
            if (Math.Abs(dx) < 2 && Math.Abs(dy) < 2) return;

            _originX = _panOriginX - (float)(dx / _scale);
            _originY = _panOriginY - (float)(dy / _scale);
            ClampOrigin();
            UpdateThumbnail();
        }

        private static Point MsgPoint(IntPtr lParam)
        {
            var lp = lParam.ToInt64();
            return new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
        }

        /// <summary>无边框模式下自己判定缩放热区：四条边各 6 个 DPI 像素，四角 45°。</summary>
        private int ClientHitTest(Point p)
        {
            var edge = (int)Math.Round(6 * DeviceDpi / 96.0);
            if (edge < 2) edge = 2;

            var cw = ClientSize.Width;
            var ch = ClientSize.Height;
            var left = p.X < edge;
            var right = p.X >= cw - edge;
            var top = p.Y < edge;
            var bottom = p.Y >= ch - edge;

            if (top && left) return HTTOPLEFT;
            if (top && right) return HTTOPRIGHT;
            if (bottom && left) return HTBOTTOMLEFT;
            if (bottom && right) return HTBOTTOMRIGHT;
            if (left) return HTLEFT;
            if (right) return HTRIGHT;
            if (top) return HTTOP;
            if (bottom) return HTBOTTOM;
            return HTCAPTION;
        }

        // 画面直接铺满客户区，不再自绘任何边线：窗口四周不留白线，
        // 拖拽热区仍然存在（见 ClientHitTest），只是不再画出来。

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampClientSizeToBound();
            SyncOriginWithResize();
            UpdateThumbnail();
        }

        private bool _sizeClamping;

        /// <summary>
        /// 兜底：程序化改大小（双击标题栏最大化、别的代码 SetBounds）绕过了 WM_GETMINMAXINFO，
        /// 这里把客户区收回"源画面范围"内，避免出现四周纯黑。
        /// </summary>
        private void ClampClientSizeToBound()
        {
            if (_sizeClamping || _scale <= 0) return;

            var bound = SourceBound();
            if (bound.Width <= 0 || bound.Height <= 0) return;

            int maxW = Math.Max(1, (int)Math.Round(bound.Width * _scale));
            int maxH = Math.Max(1, (int)Math.Round(bound.Height * _scale));
            var c = ClientSize;
            if (c.Width <= maxW && c.Height <= maxH) return;

            _sizeClamping = true;
            try
            {
                ClientSize = new Size(Math.Min(c.Width, maxW), Math.Min(c.Height, maxH));
            }
            finally
            {
                _sizeClamping = false;
            }
        }

        /// <summary>
        /// 窗口被整体移动（拖窗体、沉底、方向键微调）不是"改大小"，取景原点不该动，
        /// 但基准必须跟着走 —— 否则下一次拖边框会把这段位移当成"用户拖了左边框"，
        /// 取景原点被平移到位移量再夹到 0，表现就是画面突然跳到源窗口最左边。
        ///
        /// 拖边框期间系统也会发 WM_MOVE（左边框是一边移动一边变宽），那时要保留旧基准，
        /// 交给 SyncOriginWithResize 计算，所以 _resizing 为真时直接跳过。
        /// </summary>
        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (!_track || _resizing) return;

            _lastClientOrigin = PointToScreen(Point.Empty);
            _lastClientSize = ClientSize;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _aliveTimer.Stop();
            _deferTimer?.Stop();
            UnregisterThumbnail();

            // 合成的图标句柄是自己造的，窗口没了就销毁（不销毁会漏 GDI 句柄）
            Icon = null;
            if (_ownIcon != IntPtr.Zero)
            {
                CropNative.DestroyIconSafe(_ownIcon);
                _ownIcon = IntPtr.Zero;
            }
            if (_ownIconSmall != IntPtr.Zero)
            {
                CropNative.DestroyIconSafe(_ownIconSmall);
                _ownIconSmall = IntPtr.Zero;
            }
            _iconSource = IntPtr.Zero;

            base.OnFormClosing(e);
        }

        private void RegisterThumbnail()
        {
            if (_thumbnail != IntPtr.Zero) return;

            var hr = CropNative.DwmRegisterThumbnail(Handle, _sourceWindow, out _thumbnail);
            if (hr != 0 || _thumbnail == IntPtr.Zero)
            {
                Log.log($"ThumbnailCropWindow: DwmRegisterThumbnail 失败 hr=0x{hr:X8} src=0x{_sourceWindow.ToInt64():X}");
                _thumbnail = IntPtr.Zero;
                return;
            }

            UpdateThumbnail();
            _aliveTimer.Start();
        }

        private void UnregisterThumbnail()
        {
            if (_thumbnail == IntPtr.Zero) return;
            CropNative.DwmUnregisterThumbnail(_thumbnail);
            _thumbnail = IntPtr.Zero;
        }

        private bool _borderless;
        private System.Windows.Forms.Timer _deferTimer;
        private Action _deferredAction;

        /// <summary>是否已经去掉标题栏（等价原来的 is_no_title()）。</summary>
        public bool IsBorderless => _borderless;

        /// <summary>用户是否正在拖边框改窗口大小（拖窗移动时为 false，两者靠 WM_SIZING 区分）。</summary>
        public bool IsResizing => _resizing;

        /// <summary>
        /// 等原生移动/缩放循环彻底退出后再执行窗口动作。
        ///
        /// 鼠标拖动窗口走的是系统的模态 move 循环，松手那一刻它还会做最后一次 SetWindowPos
        /// （吸附对齐），此时在 WM_LBUTTONUP 里改 Location 会被它覆盖 —— 表现就是"闪一下又跳回原处"。
        /// 所以把摆放动作延后到循环结束之后（150ms 足够，循环在松手后几毫秒内就退出了）。
        /// </summary>
        public void RunAfterDrag(Action action)
        {
            if (_deferTimer == null)
            {
                _deferTimer = new System.Windows.Forms.Timer { Interval = 150 };
                _deferTimer.Tick += (s, e) =>
                {
                    _deferTimer.Stop();
                    var todo = _deferredAction;
                    _deferredAction = null;
                    if (todo != null && !IsDisposed) todo();
                };
            }

            _deferredAction = action;
            _deferTimer.Stop();
            _deferTimer.Start();
        }

        /// <summary>
        /// 去掉标题栏和边框（等价原来的 hideProcessTitle()）。
        ///
        /// 原实现改完样式后用固定数字硬减窗口尺寸（-18、-8、30*dpi）去"猜"非客户区宽度，
        /// 猜不准客户区就和裁剪区域比例不符。这里先记住客户区尺寸（客户区就是缩略图本身），
        /// 切完样式立刻钉回去 —— 客户区尺寸一模一样 → 取景范围不用重算 → 不会跳画面。
        /// </summary>
        public void GoBorderless()
        {
            if (_borderless) return;

            var client = ClientSize;

            // 切样式会让非客户区归零，客户区左上角在屏幕上整体上移一段（= 边框 + 标题栏）。
            // 那不是用户拖边框，不能折进取景原点，否则画面会整体跳一段。这里先关掉同步，
            // 改完样式再重新记基准。
            _track = false;

            _borderless = true;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = client;      // 关键：切样式会改变非客户区，这里把它钉回原客户区
            CropNative.CleanFrame(Handle);   // 换样式后 DWM 可能会把边框色重置回来
            ApplyZOrder();
            UpdateThumbnail();
            Invalidate();

            _lastClientOrigin = PointToScreen(Point.Empty);
            _lastClientSize = ClientSize;
            _track = true;

            Log.log($"ThumbnailCrop 镜像窗去标题栏 client={client.Width}×{client.Height} scale={_scale:F3}");
        }

        /// <summary>
        /// 沉到屏幕左下角（等价 MoveProcessWindow2(proc) 不带方向键时）。
        /// 光标正好压在最右边缘时沉到右下角，和原来 Position.X == screenWidth1 的判定一致。
        /// atRightEdge 传值是为了延时执行时不受"松手后光标又动了"影响。
        /// </summary>
        public void DockToBottom(bool? atRightEdge = null)
        {
            var screen = Screen.PrimaryScreen.Bounds;
            var rightEdge = atRightEdge ?? (Cursor.Position.X >= screen.Right - 1);
            var upEdge = Position.Y < screenHeight / 2;

            // 贴边就是贴死：不留那 1px（原来是 +1 / -1，贴到屏幕边上一圈能看到一条缝）
            var x = rightEdge ? screen.Right - Width : screen.Left;
            var y = upEdge ? screen.Top : screen.Bottom - Height;

            Location = new Point(x, y);
            //Log.log($"ThumbnailCrop 镜像窗沉底 → ({x},{y}) {Width}×{Height} {(rightEdge ? "右下" : "左下")}");
        }

        /// <summary>方向键 1px 微调位置（等价 MoveProcessWindow2(proc, key)）。</summary>
        public void Nudge(Keys key)
        {
            var dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0;
            var dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
            if (dx == 0 && dy == 0) return;

            Location = new Point(Left + dx, Top + dy);
        }

        /// <summary>
        /// 拖边框改大小时把取景框钉在被拖的那条边上。
        ///
        /// 客户区左上角在屏幕上移动了 dx/dy（屏幕像素），换算回源坐标后取景原点同步平移，
        /// 于是"左边框往左拖"看到的是源窗口左侧更多内容，"右边框往右拖"看到的是右侧更多内容，
        /// 而画面上每个像素在原地不动 —— 这就是"改窗口大小不改画面大小"。
        ///
        /// 只在用户真的拖边框时才算（收到过 WM_SIZING）。去标题栏、最大化这类系统改几何时
        /// 客户区原点也会移动，那是"窗口变了"不是"用户拖了边"，折进原点会让画面整体跳一段。
        /// </summary>
        private void SyncOriginWithResize()
        {
            if (!_track) return;

            var originNow = PointToScreen(Point.Empty);
            var sizeNow = ClientSize;

            var sizeChanged = sizeNow != _lastClientSize;
            var dx = originNow.X - _lastClientOrigin.X;
            var dy = originNow.Y - _lastClientOrigin.Y;

            if (sizeChanged && _resizing && _scale > 0 && (dx != 0 || dy != 0))
            {
                _originX += (float)(dx / _scale);
                _originY += (float)(dy / _scale);
            }

            _lastClientOrigin = originNow;
            _lastClientSize = sizeNow;

            // 只有用户真的拖边框（收过 WM_SIZING）才夹原点：程序改几何（最大化/还原、钉客户区）
            // 时客户区是临时值，按它夹一次就把原点永久挪走，画面从此回不去。
            if (_resizing) ClampOrigin();
        }

        /// <summary>
        /// 把取景原点夹回源窗口内。只在几何确定的时刻调用（拖边框、右键平移），
        /// 绝不在 UpdateThumbnail 里写回 —— 否则样式切换的瞬时尺寸会把原点永久夹偏。
        /// </summary>
        private void ClampOrigin()
        {
            var frame = SourceBound();

            var srcW = Math.Max(1, (int)Math.Round(ClientSize.Width / _scale));
            var srcH = Math.Max(1, (int)Math.Round(ClientSize.Height / _scale));
            srcW = Math.Min(srcW, frame.Width);
            srcH = Math.Min(srcH, frame.Height);

            _originX = Math.Max(frame.Left, Math.Min(_originX, frame.Left + Math.Max(0, frame.Width - srcW)));
            _originY = Math.Max(frame.Top, Math.Min(_originY, frame.Top + Math.Max(0, frame.Height - srcH)));
        }

        /// <summary>
        /// 把"当前取景范围"贴到客户区：比例固定，destination 铺满客户区，
        /// source 尺寸 = 客户区 / _scale —— 窗口变大就是源窗口露出得更多，而不是把画面拉大。
        /// </summary>
        private void UpdateThumbnail()
        {
            if (_thumbnail == IntPtr.Zero) return;

            // 画面直接铺满整个客户区，四周不留 1px 边线（边线在窗口四周看着就是一条白边）
            var area = ClientRectangle;
            if (area.Width <= 0 || area.Height <= 0) return;

            // 只取"有画面"的那块：Win10/11 窗口外面那圈不可见的缩放/阴影边采出来就是黑边；
            // Chrome 再往内一层还有工具栏，所以直接用创建时量定的内容区。
            var frame = SourceBound();

            var srcW = (int)Math.Round(area.Width / _scale);
            var srcH = (int)Math.Round(area.Height / _scale);
            srcW = Math.Max(1, Math.Min(srcW, frame.Width));
            srcH = Math.Max(1, Math.Min(srcH, frame.Height));

            var ox = _originX;
            var oy = _originY;

            // 取景框不能出可见范围；顶到边就夹住，多出来的部分客户区留黑（比例不变，不拉伸）。
            // 注意这里只夹"这一次画出来的矩形"，不写回 _originX/_originY —— 切换无边框的瞬间
            // 客户区会临时变大（边框还没钉回去，实测 400x500 → 416x539），那时按临时尺寸写回原点，
            // 会把贴在源窗口右下角的取景框永久夹偏，画面整体平移几十像素。
            // 原点只在真正拖边框/右键平移时修正（ClampOrigin）。
            ox = Math.Max(frame.Left, Math.Min(ox, frame.Left + Math.Max(0, frame.Width - srcW)));
            oy = Math.Max(frame.Top, Math.Min(oy, frame.Top + Math.Max(0, frame.Height - srcH)));

            var src = new Rectangle((int)Math.Round(ox), (int)Math.Round(oy), srcW, srcH);
            var dest = new Rectangle(
                area.Left,
                area.Top,
                Math.Min(area.Width, (int)Math.Round(srcW * _scale)),
                Math.Min(area.Height, (int)Math.Round(srcH * _scale)));

            var props = new CropNative.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = CropNative.DWM_TNP_RECTDESTINATION
                        | CropNative.DWM_TNP_RECTSOURCE
                        | CropNative.DWM_TNP_OPACITY
                        | CropNative.DWM_TNP_VISIBLE
                        | CropNative.DWM_TNP_SOURCECLIENTAREAONLY,
                rcDestination = CropNative.ToRect(dest),
                rcSource = CropNative.ToRect(src),
                opacity = 255,
                fVisible = 1,
                fSourceClientAreaOnly = 0
            };

            var hr = CropNative.DwmUpdateThumbnailProperties(_thumbnail, ref props);
            if (hr != 0)
                Log.log($"ThumbnailCropWindow: DwmUpdateThumbnailProperties 失败 hr=0x{hr:X8}");
        }

        /// <summary>
        /// 源窗口"看得见的那块"（相对窗口左上角的矩形）。
        /// Win10/11 每扇窗口外面都裹着一圈不可见的缩放/阴影边（Chrome 上下左右各约 7px），
        /// GetWindowRect 把这一圈也算进去了；缩略图 rcSource 一旦越过可见边界，采到的是窗口阴影，
        /// 显示出来就是贴边的一圈黑边。所以取景范围要按 VisibleFrame 夹。
        /// </summary>
        /// <summary>
        /// 取景/缩放的可活动范围：优先用创建时传进来的"真正有画面"的矩形（Chrome 是网页内容区）。
        /// 拿不到（全 0）才退到 DWM 可见边框——那条比内容大几像素，会让完全裁剪后还能左右挪一点点、露出阴影。
        /// </summary>
        private Rectangle SourceBound()
        {
            if (_contentBound.Width > 0 && _contentBound.Height > 0) return _contentBound;

            var frame = CropNative.VisibleFrame(_sourceWindow);
            if (frame.Width > 0 && frame.Height > 0) return frame;

            return new Rectangle(0, 0, Math.Max(1, _sourceRect.Right), Math.Max(1, _sourceRect.Bottom));
        }

        private Rectangle SourceVisibleFrame()
        {
            var frame = CropNative.VisibleFrame(_sourceWindow);
            if (frame.Width > 0 && frame.Height > 0) return frame;

            return new Rectangle(0, 0, Math.Max(1, _sourceRect.Right), Math.Max(1, _sourceRect.Bottom));
        }

        /// <summary>优先摆到源窗口右侧，没地方就放下方，再不行叠在源窗口左上角，最后夹进工作区。</summary>
        private void PlaceBesideTarget(Rectangle wa)
        {
            var w = Width;
            var h = Height;

            var x = _targetScreenRect.Right + 8;
            var y = _targetScreenRect.Top;
            if (x + w > wa.Right)
            {
                x = _targetScreenRect.Left;
                y = _targetScreenRect.Bottom + 8;
            }
            if (y + h > wa.Bottom)
            {
                x = _targetScreenRect.Left + 32;
                y = _targetScreenRect.Top + 32;
            }

            x = Math.Max(wa.Left, Math.Min(x, wa.Right - w));
            y = Math.Max(wa.Top, Math.Min(y, wa.Bottom - h));
            Location = new Point(x, y);
        }
    }
}
