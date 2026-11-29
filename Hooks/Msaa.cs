// ============================================================================
// Msaa.cs
// ----------------------------------------------------------------------------
// Windows 11 的任务栏按钮不在 UI Automation 树里：Shell_TrayWnd → ReBarWindow32
// → MSTaskSwWClass → MSTaskListWClass，最后一层用 ControlView / RawView 取子元素
// 都是 0 个，按 ControlType.Button 筛也是 0 个。所以 AutomationElement.FromPoint
// 在任务栏上只能命中微亮键盘那类 TopMost 覆盖窗，拿不到图标标题。
//
// 但任务列表窗口本身仍然实现了 MSAA（AccessibleObjectFromWindow 能拿到 IAccessible）。
// 这里用 IAccessible 的 accHitTest 直接命中鼠标下的按钮，再取它的 accName。
// ============================================================================

using System;
using System.Runtime.InteropServices;

namespace keyupMusic4
{
    internal static class Msaa
    {
        private const uint OBJID_CLIENT = 0xFFFFFFFC;

        [DllImport("oleacc.dll")]
        private static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint dwId, ref Guid riid,
            [MarshalAs(UnmanagedType.Interface)] out object ppvObject);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string windowTitle);

        /// <summary>取任务栏指定坐标下按钮的可访问名称；拿不到返回 null。</summary>
        public static string GetTaskbarButtonName(int x, int y)
        {
            IntPtr list = FindTaskListHwnd();
            if (list == IntPtr.Zero) return null;

            object accObj = null;
            var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");   // IID_IAccessible
            if (AccessibleObjectFromWindow(list, OBJID_CLIENT, ref iid, out accObj) != 0 || accObj == null)
                return null;

            try
            {
                var acc = (IAccessible)accObj;
                object hit = acc.accHitTest(x, y);

                if (hit is IAccessible child)
                    return Clean(child.get_accName(0));

                if (hit is int childId && childId != 0)
                    return Clean(acc.get_accName(childId));
            }
            catch { }
            return null;
        }

        private static string Clean(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return null;
            if (name == "运行中的应用程序" || name == "Running applications") return null;
            return name;
        }

        /// <summary>Shell_TrayWnd → ReBarWindow32 → MSTaskSwWClass → MSTaskListWClass</summary>
        private static IntPtr FindTaskListHwnd()
        {
            IntPtr tray = Native.FindWindow("Shell_TrayWnd", null);
            if (tray == IntPtr.Zero) return IntPtr.Zero;

            IntPtr rebar = FindWindowEx(tray, IntPtr.Zero, "ReBarWindow32", null);
            if (rebar == IntPtr.Zero) return IntPtr.Zero;

            IntPtr sw = FindWindowEx(rebar, IntPtr.Zero, "MSTaskSwWClass", null);
            if (sw == IntPtr.Zero) return IntPtr.Zero;

            return FindWindowEx(sw, IntPtr.Zero, "MSTaskListWClass", null);
        }
    }

    /// <summary>
    /// COM 的 IAccessible（vtable 顺序即 MSAA 规范顺序，不能调整）。
    /// 只用 accHitTest / get_accName，其余方法为占位，保证 vtable 槽位对得上。
    /// </summary>
    [ComImport, Guid("618736E0-3C3D-11CF-810C-00AA00389B71"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IAccessible
    {
        [return: MarshalAs(UnmanagedType.IDispatch)] object get_accParent();
        int get_accChildCount();
        [return: MarshalAs(UnmanagedType.IDispatch)] object get_accChild([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accName([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accValue([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accDescription([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accRole([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accState([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accHelp([MarshalAs(UnmanagedType.Struct)] object varChild);
        long get_accHelpTopic([MarshalAs(UnmanagedType.BStr)] out string pszHelpFile, [MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.BStr)] string get_accKeyboardShortcut([MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.Struct)] object get_accFocus();
        [return: MarshalAs(UnmanagedType.Struct)] object get_accSelection();
        [return: MarshalAs(UnmanagedType.BStr)] string get_accDefaultAction([MarshalAs(UnmanagedType.Struct)] object varChild);
        void accSelect(int flagsSelect, [MarshalAs(UnmanagedType.Struct)] object varChild);
        void accLocation(out int pxLeft, out int pyTop, out int pcxWidth, out int pcyHeight, [MarshalAs(UnmanagedType.Struct)] object varChild);
        [return: MarshalAs(UnmanagedType.Struct)] object accNavigate(int navDir, [MarshalAs(UnmanagedType.Struct)] object varStart);
        [return: MarshalAs(UnmanagedType.Struct)] object accHitTest(int xLeft, int yTop);
        void accDoDefaultAction([MarshalAs(UnmanagedType.Struct)] object varChild);
        void put_accName([MarshalAs(UnmanagedType.Struct)] object varChild, [MarshalAs(UnmanagedType.BStr)] string szName);
        void put_accValue([MarshalAs(UnmanagedType.Struct)] object varChild, [MarshalAs(UnmanagedType.BStr)] string szValue);
    }
}
