using System.Runtime.InteropServices;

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
    }
}
