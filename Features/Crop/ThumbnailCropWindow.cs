using System.Windows.Forms;

namespace keyupMusic4
{
    /// <summary>
    /// 一个挂着 DWM 缩略图的窗口：把源窗口的指定区域实时镜像到本窗口客户区。
    /// 对应 PowerToys ThumbnailCropAndLockWindow：DwmRegisterThumbnail + 等比 contain 居中。
    ///
    /// 特点（也是 DWM 缩略图这个方案的原理）：
    /// - 画面由 DWM 合成器直接采样源窗口表面，零拷贝、几乎不吃 CPU，源窗口被遮挡也照样更新；
    /// - 完全不可交互，只是"活的贴图"；
    /// - 源窗口最小化后没有内容；源窗口销毁后缩略图失效（本类会顺手关掉自己）。
    /// </summary>
    internal sealed class ThumbnailCropWindow : Form
    {
        private readonly IntPtr _sourceWindow;
        private readonly Rectangle _sourceRect;        // 源窗口坐标（含非客户区原点的"窗口坐标"）
        private readonly Rectangle _targetScreenRect;  // 源窗口在屏幕上的矩形，仅用于初始摆放
        private readonly System.Windows.Forms.Timer _aliveTimer;

        private IntPtr _thumbnail = IntPtr.Zero;

        public ThumbnailCropWindow(IntPtr sourceWindow, Rectangle sourceRect, Rectangle targetScreenRect, string title, Size initialClientSize)
        {
            _sourceWindow = sourceWindow;
            _sourceRect = sourceRect;
            _targetScreenRect = targetScreenRect;

            Text = title;
            FormBorderStyle = FormBorderStyle.Sizable;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            ShowInTaskbar = true;
            BackColor = Color.Black;
            DoubleBuffered = true;
            MinimumSize = new Size(120, 90);

            // 初始按 1:1 显示裁剪区（和 PowerToys 一样），但不超过源窗口所在显示器的可用区域
            var wa = Screen.FromRectangle(targetScreenRect).WorkingArea;
            var w = Math.Min(initialClientSize.Width, (int)(wa.Width * 0.9));
            var h = Math.Min(initialClientSize.Height, (int)(wa.Height * 0.9));
            ClientSize = new Size(Math.Max(MinimumSize.Width, w), Math.Max(MinimumSize.Height, h));

            PlaceBesideTarget(wa);

            // 源窗口被关掉后缩略图就没意义了，顺手把镜像窗也关掉
            _aliveTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _aliveTimer.Tick += (s, e) =>
            {
                if (!CropNative.IsWindow(_sourceWindow)) Close();
            };
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            RegisterThumbnail();
        }

        private const int WM_NCHITTEST = 0x0084;
        private const int HTCLIENT = 1;
        private const int HTCAPTION = 2;

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            // 客户区就是那块缩略图，本来就不可交互，所以让整块客户区都能拖窗：
            // 命中测试返回 HTCAPTION，系统直接走原生拖窗/双击最大化，不用自己实现拖拽。
            if (m.Msg == WM_NCHITTEST && (int)m.Result == HTCLIENT)
                m.Result = (IntPtr)HTCAPTION;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateThumbnail();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _aliveTimer.Stop();
            _deferTimer?.Stop();
            UnregisterThumbnail();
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
        /// 猜不准客户区就和裁剪区域比例不符，DWM 缩略图按 contain 凑进去就多出一圈黑边。
        /// 这里先记住客户区尺寸（客户区就是缩略图本身），切完样式立刻钉回去，
        /// 客户区尺寸一模一样 → 缩略图不用重算比例 → 不会冒黑边。
        /// </summary>
        public void GoBorderless()
        {
            if (_borderless) return;

            var client = ClientSize;

            _borderless = true;
            FormBorderStyle = FormBorderStyle.None;
            ClientSize = client;      // 关键：切样式会改变非客户区，这里把它钉回原客户区
            UpdateThumbnail();

            Log.log($"ThumbnailCrop 镜像窗去标题栏 client={client.Width}×{client.Height}");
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

            var x = rightEdge ? screen.Right - Width : screen.Left;
            var y = screen.Bottom - Height;

            Location = new Point(x, y);
            Log.log($"ThumbnailCrop 镜像窗沉底 → ({x},{y}) {Width}×{Height} {(rightEdge ? "右下" : "左下")}");
        }

        /// <summary>方向键 1px 微调位置（等价 MoveProcessWindow2(proc, key)）。</summary>
        public void Nudge(Keys key)
        {
            var dx = key == Keys.Left ? -1 : key == Keys.Right ? 1 : 0;
            var dy = key == Keys.Up ? -1 : key == Keys.Down ? 1 : 0;
            if (dx == 0 && dy == 0) return;

            Location = new Point(Left + dx, Top + dy);
        }

        /// <summary>把源窗口的 _sourceRect 映射到客户区里：等比缩放 + 居中留黑边（contain）。</summary>
        private void UpdateThumbnail()
        {
            if (_thumbnail == IntPtr.Zero) return;

            var client = ClientRectangle;
            if (client.Width <= 0 || client.Height <= 0) return;

            var dest = ContainFit(client.Size, _sourceRect.Size);

            var props = new CropNative.DWM_THUMBNAIL_PROPERTIES
            {
                dwFlags = CropNative.DWM_TNP_RECTDESTINATION
                        | CropNative.DWM_TNP_RECTSOURCE
                        | CropNative.DWM_TNP_OPACITY
                        | CropNative.DWM_TNP_VISIBLE
                        | CropNative.DWM_TNP_SOURCECLIENTAREAONLY,
                rcDestination = CropNative.ToRect(dest),
                rcSource = CropNative.ToRect(_sourceRect),
                opacity = 255,
                fVisible = 1,
                fSourceClientAreaOnly = 0
            };

            var hr = CropNative.DwmUpdateThumbnailProperties(_thumbnail, ref props);
            if (hr != 0)
                Log.log($"ThumbnailCropWindow: DwmUpdateThumbnailProperties 失败 hr=0x{hr:X8}");
        }

        /// <summary>等比缩放后居中（= PowerToys ComputeScaleFactor + ComputeDestRect）。</summary>
        private static Rectangle ContainFit(Size clientSize, Size sourceSize)
        {
            if (sourceSize.Width <= 0 || sourceSize.Height <= 0)
                return new Rectangle(Point.Empty, clientSize);

            var scale = Math.Min(
                (float)clientSize.Width / sourceSize.Width,
                (float)clientSize.Height / sourceSize.Height);

            var w = Math.Max(1, (int)(sourceSize.Width * scale));
            var h = Math.Max(1, (int)(sourceSize.Height * scale));

            return new Rectangle((clientSize.Width - w) / 2, (clientSize.Height - h) / 2, w, h);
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
