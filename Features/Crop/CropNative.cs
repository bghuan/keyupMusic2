using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace keyupMusic4
{
    /// <summary>
    /// DWM 缩略图的原生封装。
    /// 对应 PowerToys src\modules\CropAndLock\CropAndLock\ThumbnailCropAndLockWindow.cpp 里用到的
    /// DwmRegisterThumbnail / DwmUpdateThumbnailProperties / DwmUnregisterThumbnail。
    /// </summary>
    public static class CropNative
    {
        /// <summary>
        /// DWM_THUMBNAIL_PROPERTIES。字段顺序与 dwmapi.h 完全一致：
        /// DWORD dwFlags; RECT rcDestination; RECT rcSource; BYTE opacity; BOOL fVisible; BOOL fSourceClientAreaOnly;
        /// BOOL 用 int 表示（4 字节），避免 marshaller 对 bool 宽度做额外推断。
        /// </summary>
        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public uint dwFlags;
            public Native.RECT rcDestination;
            public Native.RECT rcSource;
            public byte opacity;
            public int fVisible;
            public int fSourceClientAreaOnly;
        }

        public const uint DWM_TNP_RECTDESTINATION = 0x00000001;
        public const uint DWM_TNP_RECTSOURCE = 0x00000002;
        public const uint DWM_TNP_OPACITY = 0x00000004;
        public const uint DWM_TNP_VISIBLE = 0x00000008;
        public const uint DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;

        /// <summary>把源窗口（hwndSource）的实时画面挂到目标窗口（hwndDestination）上，返回缩略图句柄。</summary>
        [DllImport("dwmapi.dll")]
        public static extern int DwmRegisterThumbnail(IntPtr hwndDestination, IntPtr hwndSource, out IntPtr phThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUnregisterThumbnail(IntPtr hThumbnailId);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUpdateThumbnailProperties(IntPtr hThumbnailId, ref DWM_THUMBNAIL_PROPERTIES ptnProperties);

        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out Native.RECT pvAttribute, int cbAttribute);

        /// <summary>窗口自带的那圈 1px 边框颜色（Win11 才有）。</summary>
        public const int DWMWA_BORDER_COLOR = 34;

        /// <summary>把边框色设成这个值 = 让 DWM 干脆不画边框。</summary>
        public const int DWMWA_COLOR_NONE = unchecked((int)0xFFFFFFFE);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        /// <summary>窗口所属进程 ID（恢复存档时用来确认句柄没被别的窗口复用）。</summary>
        public static int WindowProcessId(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 0;

            try
            {
                uint pid = 0;
                Native.GetWindowThreadProcessId(hwnd, out pid);
                return (int)pid;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>读窗口标题（原窗口的标题会被镜像窗抄过去）；读不到返回空串。</summary>
        public static string WindowTitle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;

            try
            {
                var sb = new StringBuilder(512);
                Native.GetWindowText(hwnd, sb, sb.Capacity);
                return sb.ToString().Trim();
            }
            catch
            {
                return string.Empty;
            }
        }

        /// <summary>
        /// 去掉窗口自带的那条 1px 亮边框。Win11 会给每扇窗口描一圈高光边，客户区全黑时
        /// 看着就是"四周一条淡淡的白边"，改 FormBorderStyle 也去不掉（那是 DWM 画的，
        /// 不属于非客户区），只能让它别画。老系统没这个属性，调用失败忽略即可。
        /// </summary>
        public static void RemoveWindowBorder(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int color = DWMWA_COLOR_NONE;
            DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref color, sizeof(int));
        }

        /// <summary>窗口标题栏/边框用暗色（否则系统按浅色主题画，黑画面顶上会顶一条白条）。</summary>
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        /// <summary>
        /// 让窗口按暗色主题画非客户区。有边框状态下，系统默认用浅色画标题栏和边框的外描边，
        /// 客户区是全黑的画面，一圈浅色框在边上很扎眼。
        /// </summary>
        public static void UseDarkFrame(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            int on = 1;
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref on, sizeof(int));
        }

        /// <summary>一起去掉窗口外观上多余的白：暗色非客户区 + 不画 1px 高光边。</summary>
        public static void CleanFrame(IntPtr hwnd)
        {
            UseDarkFrame(hwnd);
            RemoveWindowBorder(hwnd);
        }

        // ---------------- 抄源窗口的图标 ----------------

        private const uint WM_GETICON = 0x007F;
        private const int ICON_SMALL = 0;
        private const int ICON_BIG = 1;
        private const int ICON_SMALL2 = 2;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private const int GCLP_HICON = -14;
        private const int GCLP_HICONSM = -34;
        private const uint DI_NORMAL = 0x0003;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam,
            uint flags, uint timeout, out IntPtr result);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int index);

        [DllImport("user32.dll", EntryPoint = "GetClassLongW")]
        private static extern uint GetClassLong32(IntPtr hWnd, int index);

        [DllImport("user32.dll")]
        private static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        private static extern bool DrawIconEx(IntPtr hdc, int x, int y, IntPtr hIcon, int cx, int cy,
            uint istepIfAniCur, IntPtr hbrFlickerFreeDraw, uint diFlags);

        /// <summary>取窗口的图标句柄：先问窗口（WM_GETICON），再问窗口类。取不到返回 0。</summary>
        public static IntPtr WindowIconHandle(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;

            try
            {
                IntPtr r;
                foreach (var which in new[] { ICON_BIG, ICON_SMALL2, ICON_SMALL })
                {
                    r = IntPtr.Zero;
                    if (SendMessageTimeout(hwnd, WM_GETICON, (IntPtr)which, IntPtr.Zero,
                            SMTO_ABORTIFHUNG, 500, out r) != IntPtr.Zero && r != IntPtr.Zero)
                        return r;
                }

                // 绝大多数普通程序把图标挂在窗口类上
                if (IntPtr.Size == 8)
                {
                    var h = GetClassLongPtr64(hwnd, GCLP_HICON);
                    if (h != IntPtr.Zero) return h;
                    h = GetClassLongPtr64(hwnd, GCLP_HICONSM);
                    if (h != IntPtr.Zero) return h;
                }
                else
                {
                    var h = (IntPtr)GetClassLong32(hwnd, GCLP_HICON);
                    if (h != IntPtr.Zero) return h;
                    h = (IntPtr)GetClassLong32(hwnd, GCLP_HICONSM);
                    if (h != IntPtr.Zero) return h;
                }
            }
            catch { }

            return IntPtr.Zero;
        }

        /// <summary>
        /// 把源窗口的图标按 size×size 画成一张“淡一点”的位图（整体按 IconAlpha 半透明），
        /// 不再往图标里叠任何符号，保持原图标的形状。取不到图标返回 null。
        /// </summary>
        public static Bitmap FadedIcon(IntPtr hwnd, int size)
        {
            if (size <= 0) return null;
            var hIcon = WindowIconHandle(hwnd);
            if (hIcon == IntPtr.Zero) return null;

            Bitmap bmp = null, raw = null;
            try
            {
                // 先把原图标按原色画进一张临时图（半透明是贴上去时整体一次性乘 alpha，
                // 不能靠画笔透明度，否则图标里本来就是半透明的地方会叠两次）
                raw = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g0 = Graphics.FromImage(raw))
                {
                    g0.Clear(Color.Transparent);
                    var hdc0 = g0.GetHdc();
                    try { DrawIconEx(hdc0, 0, 0, hIcon, size, size, 0, IntPtr.Zero, DI_NORMAL); }
                    finally { g0.ReleaseHdc(hdc0); }
                }

                bmp = new Bitmap(size, size, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(bmp))
                {
                    g.Clear(Color.Transparent);
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

                    // 图标淡一点（像半透明的“副本”）
                    var matrix = new System.Drawing.Imaging.ColorMatrix { Matrix33 = IconAlpha };
                    using (var attrs = new System.Drawing.Imaging.ImageAttributes())
                    {
                        attrs.SetColorMatrix(matrix, System.Drawing.Imaging.ColorMatrixFlag.Default,
                            System.Drawing.Imaging.ColorAdjustType.Bitmap);
                        g.DrawImage(raw, new Rectangle(0, 0, size, size), 0, 0, size, size,
                            System.Drawing.GraphicsUnit.Pixel, attrs);
                    }
                }
                return bmp;
            }
            catch
            {
                bmp?.Dispose();
                raw?.Dispose();
                return null;
            }
        }

        /// <summary>图标整体乘上的透明度（1=原色，越小越淡）。</summary>
        private const float IconAlpha = 0.72f;

        /// <summary>销毁自己用 GetHicon() 造出来的图标句柄（别人的图标句柄不能碰）。</summary>
        public static void DestroyIconSafe(IntPtr hIcon)
        {
            if (hIcon == IntPtr.Zero) return;
            try { DestroyIcon(hIcon); } catch { }
        }

        private const uint WM_SETICON = 0x0080;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        /// <summary>单独设标题栏用的“小图标”（16px）。系统默认是把大图标缩下去，缩完“+”会发灰。</summary>
        public static void SetSmallIcon(IntPtr hwnd, IntPtr hIcon)
        {
            if (hwnd == IntPtr.Zero || hIcon == IntPtr.Zero) return;
            try { SendMessage(hwnd, WM_SETICON, (IntPtr)ICON_SMALL, hIcon); } catch { }
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_NOOWNERZORDER = 0x0200;

        /// <summary>
        /// 把镜像窗插到源窗口的“下面一格”（z 序紧贴源窗口之下，其它窗口之上）。
        ///
        /// 为什么必须这样：DWM 缩略图取的是源窗口的合成表面，而 Chrome 走 DirectComposition，
        /// 一旦被别的不透明窗口（尤其 topmost 的镜像窗）整块盖住，它就不再提交新帧，
        /// 缩略图就冻住 —— 用户看到的就是“遮挡了画面就不动了”。
        /// 插到源窗口下面：源窗口永远不会被镜像窗挡；源窗口自己是 topmost 时，
        /// 插在它后面的窗口同样落在 topmost 带里，所以镜像窗依旧压住普通窗口、看得见。
        /// </summary>
        public static bool SetBelow(IntPtr hwnd, IntPtr source)
        {
            if (hwnd == IntPtr.Zero || source == IntPtr.Zero || hwnd == source) return false;
            return SetWindowPos(hwnd, source, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);
        }

        /// <summary>
        /// 窗口真正看得见的那块（不含 Win10/11 那圈不可见的缩放/阴影边）。
        /// 返回的是"相对 GetWindowRect 左上角"的矩形，可直接和 DWM 缩略图的 rcSource 坐标系对齐。
        /// 取景框一旦越过这条线，缩略图源里采到的就是窗口阴影 —— 显示出来是一圈黑边。
        /// 取不到就用窗口矩形兜底。
        /// </summary>
        public static Rectangle VisibleFrame(IntPtr hwnd)
        {
            Native.RECT wr = default;
            if (!Native.GetWindowRect(hwnd, out wr)) return Rectangle.Empty;

            Native.RECT ext = default;
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out ext,
                    Marshal.SizeOf(typeof(Native.RECT))) != 0 ||
                ext.Right <= ext.Left || ext.Bottom <= ext.Top)
            {
                return new Rectangle(0, 0, wr.Right - wr.Left, wr.Bottom - wr.Top);
            }

            return new Rectangle(
                ext.Left - wr.Left,
                ext.Top - wr.Top,
                ext.Right - ext.Left,
                ext.Bottom - ext.Top);
        }

        /// <summary>
        /// 窗口真正有画面那一块在屏幕坐标下（= 窗口矩形 + 可见框偏移，去掉了不可见的缩放边/阴影）。
        /// 判"窗口还在不在屏幕里"要用它，用 GetWindowRect 会把那圈看不见的边也算进去。
        /// </summary>
        public static Rectangle VisibleFrameScreen(IntPtr hwnd)
        {
            Native.RECT wr = default;
            if (!Native.GetWindowRect(hwnd, out wr)) return Rectangle.Empty;

            var off = VisibleFrame(hwnd);
            if (off.Width <= 0 || off.Height <= 0) return Rectangle.Empty;

            return new Rectangle(
                wr.Left + off.X,
                wr.Top + off.Y,
                off.Width,
                off.Height);
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [DllImport("user32.dll")]
        public static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern bool GetClientRect(IntPtr hWnd, out Native.RECT lpRect);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        /// <summary>本线程当前持有鼠标捕获的窗口（拖动/缩放循环期间就是被拖的那个窗口）。</summary>
        [DllImport("user32.dll")]
        public static extern IntPtr GetCapture();

        /// <summary>把鼠标消息锁到指定窗口（右键拖动平移取景框时用，光标跑出窗口画面也不会断）。</summary>
        [DllImport("user32.dll")]
        public static extern IntPtr SetCapture(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        /// <summary>客户区在屏幕坐标系下的矩形（= PowerToys WindowRectUtil.h 的 ClientAreaInScreenSpace）。</summary>
        public static Rectangle ClientAreaInScreenSpace(IntPtr hwnd)
        {
            Native.RECT clientRect = default;
            if (!GetClientRect(hwnd, out clientRect)) return Rectangle.Empty;

            var origin = new POINT();
            if (!ClientToScreen(hwnd, ref origin)) return Rectangle.Empty;

            return new Rectangle(
                clientRect.Left + origin.X,
                clientRect.Top + origin.Y,
                clientRect.Right - clientRect.Left,
                clientRect.Bottom - clientRect.Top);
        }

        public static Native.RECT ToRect(Rectangle r)
        {
            return new Native.RECT { Left = r.Left, Top = r.Top, Right = r.Right, Bottom = r.Bottom };
        }

        public static Rectangle ToRectangle(Native.RECT r)
        {
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }

        [DllImport("user32.dll", EntryPoint = "ClipCursor", SetLastError = true)]
        private static extern bool ClipCursorRect(ref Native.RECT rect);

        [DllImport("user32.dll", EntryPoint = "ClipCursor", SetLastError = true)]
        private static extern bool ClipCursorNone(IntPtr rect);

        /// <summary>
        /// 把鼠标锁在一块屏幕矩形里（屏幕坐标）。裁剪框选期间用它，光标就真的出不了目标画面，
        /// 而不是只把选框夹住——等于 PowerToys“鼠标到不了边框”的效果。
        /// 注意它锁的是整个系统的光标：用完必须调用 <see cref="ReleaseCursorClip"/>。
        /// </summary>
        public static bool ClipCursorTo(Rectangle screenRect)
        {
            if (screenRect.Width <= 0 || screenRect.Height <= 0) return false;
            // 目标窗口可能有一部分在屏幕外（多屏/贴边），ClipCursor 只接受有效范围，先和虚拟屏求交
            var r = Rectangle.Intersect(screenRect, SystemInformation.VirtualScreen);
            if (r.Width <= 0 || r.Height <= 0) return false;
            Native.RECT rect = ToRect(r);
            return ClipCursorRect(ref rect);
        }

        /// <summary>解除光标限制。任何时候都能安全重复调用。</summary>
        public static void ReleaseCursorClip()
        {
            ClipCursorNone(IntPtr.Zero);
        }
    }
}
