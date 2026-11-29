using System.Diagnostics;
using System.Runtime.InteropServices;
using static keyupMusic4.Common;
using static keyupMusic4.KeyboardMouseHook;

namespace keyupMusic4
{
    partial class biu
    {
        //下
        private int _line2(KeyboardMouseHook.MouseEventArgs e)
        {
            if (IsFullScreen() && e.X == screenWidth1)
                return _corner4(e);
            if (ProcessName == Common.chrome && ProcessTitle.Contains("YouTube"))
            {
            }
            else if (ProcessName == Common.chrome)
            {
                if (is_douyin()) return 0;
                if (is_lizhi && GetPointName() != explorer) return 0;
                if (chrome_red()) press(Keys.F);
                //var pos = ProcessPosition(chrome);
                if (e.X < screenWidth / 2 && IsFullScreen())
                {
                    if (!judge_color(1840, 51, Color.FromArgb(162, 37, 45)) && e.X < screenWidth / 2)
                        press(Keys.F, 51);
                    SS().MouseWhell(-1440);
                }
                if (e.X > screenWidth)
                {
                    mouse_click2(0);
                    return e.data;
                }
            }
            else if (IsDesktopFocused() && e.X < screenWidth / 3)
            {
                press(LWin);
                return e.data;
            }
            if (IsFullScreen()/* && GetPointName() != explorer*/) return 0;
            mouse_click2(0);
            return e.data;
        }
        //左
        private int _line3(KeyboardMouseHook.MouseEventArgs e)
        {
            if (is_douyin())
                return 0;
            else if (ProcessName == Common.chrome)
            {
                if (chrome_red()) press(Keys.F);
                if (ProcessTitle.Contains("YouTube")) return 0;
                var pos = ProcessPosition(chrome).X;
                if (pos < screenWidth / 2 && IsFullScreen())
                {
                    press(Keys.F, 51);
                }
            }
            else if (ProcessName == Common.vlc)
            {
                press(Keys.Space, 11);
            }
            else if (GetPointName() == Common.PowerToysCropAndLock) return 0;
            if (IsDiffProcess() && GetPointTitle() != Common.FolderView)
            {
                mouse_click2(0);
                return e.data;
            }
            return 0;
        }
        //二 下
        private int _line6(KeyboardMouseHook.MouseEventArgs e)
        {
            if (IsDiffProcess())
                mouse_click2(0);
            if (ProcessName != chrome && GetPointName() != chrome) return 0;
            if (!chrome_red())
                press(Keys.F, 50);
            SS().MouseWhell(-1440);
            return e.data;
        }
        //二 上
        private int _line7(KeyboardMouseHook.MouseEventArgs e)
        {
            if (IsDiffProcess())
                mouse_click2(0);
            if (ProcessName != chrome && GetPointName() != chrome) return 0;
            press(Keys.F, 50);
            SS().MouseWhell(1440);
            return e.data;
        }

    }
}
