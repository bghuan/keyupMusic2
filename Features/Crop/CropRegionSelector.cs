using System.Drawing.Imaging;
using System.Windows.Forms;

namespace keyupMusic4
{
    /// <summary>
    /// 全屏框选层。等价于 PowerToys CropAndLock 的 OverlayWindow：
    /// 目标窗口以外的区域压暗（黑色 60%），目标窗口客户区保持原亮度，鼠标在里面拖出一个红色选框。
    ///
    /// 实现差异：PowerToys 用 Windows.UI.Composition 的九宫格画笔做"中间镂空"，
    /// 这里改成先把虚拟屏幕截成一张图、把「目标窗口以外」直接烘焙成暗色，再把这张图当整窗背景。
    /// 好处是普通 WinForms 窗体即可（无需分层窗口/逐像素 alpha，也不会有 alpha 预乘的坑），
    /// 代价是框选期间画面是静态的（目标窗口停在那 1~2 秒，视觉上无差别）。
    /// </summary>
    internal sealed class CropRegionSelector : Form
    {
        /// <summary>框选进行中。其它鼠标功能据此跳过自己的逻辑（注意：不吞事件，事件仍要到达本窗口）。</summary>
        public static bool IsSelecting { get; private set; }

        private const int BandThickness = 4;
        private const int MinCropSize = 8;
        private static readonly Color BandColor = Color.FromArgb(255, 64, 64);
        private static readonly Color DimColor = Color.FromArgb(150, 0, 0, 0);

        private readonly Rectangle _virtualScreen;
        private readonly Rectangle _targetClientLocal;   // 目标客户区（本窗口坐标）
        private readonly Rectangle _targetClientScreen;  // 目标客户区（屏幕坐标）
        private readonly Action<Rectangle?> _onFinished;  // 完成给矩形（屏幕坐标），取消给 null
        private readonly Bitmap _backdrop;

        private bool _finished;
        private bool _dragging;
        private Point _start;
        private Rectangle _band;

        public CropRegionSelector(IntPtr targetWindow, Rectangle targetClientScreen, Action<Rectangle?> onFinished)
        {
            _targetClientScreen = targetClientScreen;
            _onFinished = onFinished;
            _virtualScreen = SystemInformation.VirtualScreen;

            _targetClientLocal = new Rectangle(
                targetClientScreen.X - _virtualScreen.X,
                targetClientScreen.Y - _virtualScreen.Y,
                targetClientScreen.Width,
                targetClientScreen.Height);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            Bounds = _virtualScreen;
            TopMost = true;
            ShowInTaskbar = false;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            BackColor = Color.Black;
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

            _backdrop = CaptureBackdrop();

            // 鼠标钩子里的其它功能（边缘手势 biu.Area、右键画线 ScreenLineDrawer 等）看到这个标记就跳过自己，
            // 但不吞事件——左键事件必须原样送到本窗口，否则框选收不到点击。
            IsSelecting = true;
        }

        /// <summary>截虚拟屏幕并按目标窗口客户区镂空压暗。</summary>
        private Bitmap CaptureBackdrop()
        {
            var bmp = new Bitmap(Math.Max(1, _virtualScreen.Width), Math.Max(1, _virtualScreen.Height), PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                try
                {
                    g.CopyFromScreen(_virtualScreen.X, _virtualScreen.Y, 0, 0, _virtualScreen.Size, CopyPixelOperation.SourceCopy);
                }
                catch (Exception ex)
                {
                    // 锁屏/远程桌面等场景截不到屏：退化成纯黑底，框选功能本身不受影响
                    Log.log("CropRegionSelector 截屏失败：" + ex.Message);
                    g.Clear(Color.Black);
                }

                var hole = Rectangle.Intersect(_targetClientLocal, new Rectangle(0, 0, bmp.Width, bmp.Height));
                if (hole.Width > 0 && hole.Height > 0)
                {
                    using (var dim = new SolidBrush(DimColor))
                    {
                        // 目标窗口以外压暗：上、下、左、右四块（等价于 NineGridBrush + IsCenterHollow）
                        g.FillRectangle(dim, 0, 0, bmp.Width, hole.Top);
                        g.FillRectangle(dim, 0, hole.Bottom, bmp.Width, bmp.Height - hole.Bottom);
                        g.FillRectangle(dim, 0, hole.Top, hole.Left, hole.Height);
                        g.FillRectangle(dim, hole.Right, hole.Top, bmp.Width - hole.Right, hole.Height);
                    }
                }
                else
                {
                    // 目标窗口不在屏幕可见范围内：整屏压暗，仍然允许框选（结果会被裁到窗口客户区）
                    using (var dim = new SolidBrush(DimColor))
                        g.FillRectangle(dim, 0, 0, bmp.Width, bmp.Height);
                }
            }

            return bmp;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Activate();   // 抢到焦点，ESC 才能取消（右键取消不依赖焦点）
            ApplyCursorClip();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            // 切出去再切回来（Deactivate 里已解除限制）要重新锁上
            ApplyCursorClip();
        }

        protected override void OnDeactivate(EventArgs e)
        {
            // 失去焦点就无法再框选，别把整个系统的光标继续锁着
            CropNative.ReleaseCursorClip();
            base.OnDeactivate(e);
        }

        /// <summary>
        /// 框选期间把鼠标锁在目标画面内：勾到的只是目标客户区的矩形，光标物理上出不去，
        /// 不会出现“框选夹住了但鼠标还能跑到压暗区/工具栏上”的感觉。
        /// 目标画面以外不放行，这与 PowerToys 一致；取消用右键（画面内）或 ESC。
        /// </summary>
        private void ApplyCursorClip()
        {
            CropNative.ClipCursorTo(_targetClientScreen);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            // 不管走哪条路径（框选完成/右键/ESC/异常），一定要把系统光标限制解除
            CropNative.ReleaseCursorClip();
            IsSelecting = false;
            _backdrop?.Dispose();
            base.OnFormClosed(e);

            if (!_finished)
            {
                _finished = true;
                _onFinished?.Invoke(null);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (_backdrop != null)
                e.Graphics.DrawImageUnscaled(_backdrop, 0, 0);

            if (_band.Width > 0 && _band.Height > 0)
                DrawBand(e.Graphics, _band);

            base.OnPaint(e);
        }

        private void DrawBand(Graphics g, Rectangle band)
        {
            using (var brush = new SolidBrush(BandColor))
            {
                g.FillRectangle(brush, band.Left, band.Top, band.Width, BandThickness);
                g.FillRectangle(brush, band.Left, band.Bottom - BandThickness, band.Width, BandThickness);
                g.FillRectangle(brush, band.Left, band.Top, BandThickness, band.Height);
                g.FillRectangle(brush, band.Right - BandThickness, band.Top, BandThickness, band.Height);
            }

            // 尺寸提示（PowerToys 没有，这里加一条，方便判断裁出来的像素大小）
            var text = $"{band.Width} × {band.Height}";
            var size = TextRenderer.MeasureText(text, Font);
            var label = new Rectangle(band.Left, band.Top - size.Height - 6, size.Width + 8, size.Height + 2);
            if (label.Top < 0)
                label = new Rectangle(band.Left, band.Top + 6, size.Width + 8, size.Height + 2);

            using (var back = new SolidBrush(Color.FromArgb(200, 0, 0, 0)))
                g.FillRectangle(back, label);
            TextRenderer.DrawText(g, text, Font, label, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);

            if (e.Button == MouseButtons.Right)
            {
                Cancel();
                return;
            }

            if (e.Button != MouseButtons.Left) return;

            // 点目标窗口以外 = 取消（与 PowerToys 一致：起点必须在目标客户区内）
            if (!_targetClientLocal.Contains(e.Location))
            {
                Cancel();
                return;
            }

            _dragging = true;
            _start = ClampToTarget(e.Location);
            _band = Rectangle.Empty;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging) return;

            var current = ClampToTarget(e.Location);
            var band = Normalize(_start, current);
            if (band == _band) return;

            InvalidateBand(_band);
            _band = band;
            InvalidateBand(_band);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging) return;

            _dragging = false;
            var current = ClampToTarget(e.Location);
            var band = Normalize(_start, current);

            if (band.Width < MinCropSize || band.Height < MinCropSize)
            {
                Cancel();
                return;
            }

            _finished = true;
            var screenRect = new Rectangle(
                band.X + _virtualScreen.X,
                band.Y + _virtualScreen.Y,
                band.Width,
                band.Height);

            Log.log($"CropRegionSelector 框选 start={_start} end={current} band={band.Width}×{band.Height} 虚拟屏={_virtualScreen} 屏幕坐标={screenRect}");
            Close();
            _onFinished?.Invoke(screenRect);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Cancel();
        }

        private void Cancel()
        {
            Close();
        }

        /// <summary>
        /// 目标画面边缘的吸附距离（屏幕像素）。
        /// 光标能到的最大坐标是 screen.Right-1 / screen.Bottom-1，从左上角拉满整个画面时
        /// 松手只能得到 1279×719；差 1~2px 就当作已经贴到那条边，才能框出正好 1280×720。
        /// </summary>
        private const int EdgeSnapPx = 2;

        private Point ClampToTarget(Point p)
        {
            var h = _targetClientLocal;
            int x = Math.Min(Math.Max(p.X, h.Left), h.Right);
            int y = Math.Min(Math.Max(p.Y, h.Top), h.Bottom);

            if (Math.Abs(p.X - h.Left) <= EdgeSnapPx) x = h.Left;
            else if (Math.Abs(p.X - h.Right) <= EdgeSnapPx) x = h.Right;
            if (Math.Abs(p.Y - h.Top) <= EdgeSnapPx) y = h.Top;
            else if (Math.Abs(p.Y - h.Bottom) <= EdgeSnapPx) y = h.Bottom;

            return new Point(x, y);
        }

        private static Rectangle Normalize(Point a, Point b)
        {
            return Rectangle.FromLTRB(
                Math.Min(a.X, b.X),
                Math.Min(a.Y, b.Y),
                Math.Max(a.X, b.X),
                Math.Max(a.Y, b.Y));
        }

        private void InvalidateBand(Rectangle band)
        {
            if (band.Width <= 0 || band.Height <= 0) return;
            band.Inflate(BandThickness + 2, BandThickness + 2);
            Invalidate(band);
        }
    }
}
