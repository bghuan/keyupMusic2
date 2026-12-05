using System.Diagnostics;
using System.Security.Policy;
using System.Windows.Forms;
using static keyupMusic4.Common;
using static keyupMusic4.KeyboardMouseHook;

namespace keyupMusic4
{
    partial class biu
    {

        Dictionary<MouseMsg, DateTime> MouseMsgTime = new Dictionary<MouseMsg, DateTime>();
        static bool is_PowerToysCropAndLock_down = false;
        // Chrome 左边缘甩屏用：记录按下时的鼠标 X，判断这次抬起是不是真在"拖窗口"
        private int _chromeDownX = -1;
        // Shape of Dreams：鼠标最后移动时间 / 上次自动点击时间（静止1秒自动点击）
        public static DateTime ShapeLastMove = DateTime.Now;
        public static DateTime ShapeLastClick = DateTime.MinValue;
        public void Other(KeyboardMouseHook.MouseEventArgs e)
        {

            // 自建裁剪镜像窗（ThumbnailCrop）是前台时，走移植过来的那套鼠标手势
            // （左/右边缘松手归位、底边松手关闭、右键切 Chrome）。
            // 原版是 ProcessName == PowerToysCropAndLock 才进来，自建窗口和主程序同进程，改成按前台窗口判断。
            if (ThumbnailCrop.HandleMouse(e)) return;

            if (ProcessName == Common.PowerToysCropAndLock)
                PowerToysCropAndLock(e);
            else if (ProcessName == Common.ShapeofDreams)
                S_hapeofDreams(e);
            else if (ProcessName == Common.TrialsSurvivors)
                TTrialsSurvivors(e);
            else if (ProcessName == Common.mhtab)
                mhtab(e);
            else if (ProcessName == Common.chrome)
                Chrome(e);
            else if (ProcessName == Common.cs2)
                Cs2(e);
            else if (ProcessName == Common.devenv)
                Devenv(e);
            else if (ProcessName == Common.msedge)
                Msedge(e);
            else if (ProcessName == Common.RSG)
                _Rsg(e);
            else if (ProcessName == Common.b1)
                _Rsg(e);
            else if (ProcessName.Contains(KingdomRush))
                _KingdomRush(e);
            else if (ProcessName == Common.BandiView)
                HandleBandiView(e);
            else if (ProcessName == Common.explorer)
                Handleexplorer(e);
            else if (ProcessName == Common._哔哩哔哩)
                Handle_哔哩哔哩(e);

            //if (e.Msg != MouseMsg.move)
            //    if (IsDesktopFocused())
            //        change_image(e);
        }

        private void TTrialsSurvivors(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move) return;
            if (isctrl()) return;
            if (e.Msg == MouseMsg.click_r_up && !is_down_vir(LButton))
            {
                down_mouse();
            }
            else if (e.Msg == MouseMsg.click_r_up)
            {
                up_mouse();
            }
        }

        private void mhtab(KeyboardMouseHook.MouseEventArgs e)
        {

        }

        private void S_hapeofDreams(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move)
            {
                ShapeLastMove = DateTime.Now;              // 记录移动时间
                ShapeLastClick = DateTime.MinValue;        // 动了才重置：允许下一次静止时再点一下
                return;
            }
            if (e.Msg == MouseMsg.click/* && !is_down(RButton)*/)
            {
                if (is_shift())
                    for (global::System.Int32 i = 0; i < 1000 && is_shift(); i++)
                        mouse_click(1);
            }
        }

        private void Handle_哔哩哔哩(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move) return;
            if (e.Msg == MouseMsg.click_r_up)
            {
                if (!is_down(LButton))
                    press([LControlKey, C]);
                else
                    press([Space, LControlKey, V]);
            }
        }

        private void Handleexplorer(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move) return;
            if (e.Msg == MouseMsg.click_up)
            {
                if (LongPressClass.long_press_lbutton && (e.Y == screenHeight1 || e.Y == 0))
                    press(Delete);
            }
        }

        private void HandleBandiView(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move) return;
            if (GetPointName() != Honeyview) return;

            if (e.Msg == MouseMsg.click_r)
            {
                press(Delete);
                var judge = () => { return GetPointTitle() == ""; };
                var run = () => { press(Escape); };
                DelayRun(judge, run, 1000, 1);
            }
        }

        private static void change_image(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.wheel)
            {
                string nextWallpaper = "";
                if (e.data < 0 && (e.X == 0 || e.X == screen2Width1)) { } /*nextWallpaper = GetNextIdFolder();*/
                else if (e.data > 0 && e.X == 0) { }/* nextWallpaper = GetPreviousIdFolder();*/
                else if (e.data < 0) nextWallpaper = GetNextWallpaper();
                else if (e.data > 0) nextWallpaper = GetPreviousWallpaper();
                SetDesktopWallpaper(nextWallpaper, WallpaperStyle.Fit);
            }
            //if (e.Msg == MouseMsg.click_r_up)
            //{
            //    if (e.Y == 0)
            //    {
            //        DeleteCurrentWallpaper();
            //        Sleep(20);
            //        press(Escape);
            //    }
            //    else if (e.X == 0 || e.X == screen2Width1)
            //    {
            //        Sleep(20);
            //        press(Escape);
            //        SetDesktopWallpaperAli(GetCurrentWallpaperPath());
            //    }
            //}
        }

        private void _KingdomRush(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.click_r_up)
            {
                press(Keys.D2);
            }
        }

        private void _Rsg(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.middle)
            {
                mouse_middle();
            }
        }



        private void Msedge(KeyboardMouseHook.MouseEventArgs e)
        {
        }

        private void Cs2(KeyboardMouseHook.MouseEventArgs e)
        {
        }
        private void Devenv(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.click_up)
                if (is_down_vir(Keys.RButton))
                {
                    press(Keys.F12);
                    {
                        var judge = () => { return GetPointTitle() == ""; };
                        var run = () => { press(Escape); };
                        DelayRun(judge, run, 1000, 1);
                    }
                }
        }
        private void PowerToysCropAndLock(KeyboardMouseHook.MouseEventArgs e)
        {
            if (is_down(Keys.LWin)) return;
            if (e.Msg == MouseMsg.click)
                is_PowerToysCropAndLock_down = true;
            else if (e.Msg == MouseMsg.click_up)
            {
                if (e.X == 0 || e.X == screenWidth1)
                {
                    hideProcessTitle(Common.PowerToysCropAndLock);
                    MoveProcessWindow2(Common.PowerToysCropAndLock);
                    CenterWindowOnScreen(chrome, true);
                    return;
                }
                if (e.Y == screenHeight1)
                {
                    CloseProcess(Common.PowerToysCropAndLock);
                    return;
                }
                is_PowerToysCropAndLock_down = false;
            }
            else if (e.Msg == MouseMsg.move && is_PowerToysCropAndLock_down)
            {
                IntPtr targetWindowHandle = GetProcessID(ProcessName);
                var lastCursor = e.Pos;
                Native.ScreenToClient(targetWindowHandle, ref lastCursor);
                IntPtr lParam = ((lastCursor.Y << 16) | lastCursor.X);
                Native.SendMessage(targetWindowHandle, Native.WM_NCLBUTTONDOWN, Native.HTCAPTION, lParam);
            }
            else if (e.Msg == MouseMsg.wheel)
            {
            }
        }
        private void Chrome(KeyboardMouseHook.MouseEventArgs e)
        {
            if (is_douyin()) return;

            // 按下的起点：用来区分"拖着窗口过来"和"就在最左边那条像素上点了一下"。
            // 最大化 Chrome 的网页左边沿就在 x=0，点一下链接/播放器控件也会在 x=0 抬起，
            // 不加这道判断的话会把 Chrome 直接甩出屏幕。
            if (e.Msg == MouseMsg.click) _chromeDownX = e.X;

            // Chrome 已经整块挂在屏幕左边外、只剩 7px 露在边线上时，点这条边就是"把它拉回来"：
            // 这时按下的起点必然也是 x=0，不能再用上面那道 >=40 的判断挡（那是防最大化网页误触的）。
            var parkedLeft = ChromeParkedOnLeft();

            // 拖 Chrome 到屏幕左边缘松手 → 整块甩到左边屏幕外（只留 7px 挂在边线上）。
            // 但那个位置通常是"镜像窗沉右边"时 Chrome 的藏身位，点它就能召回。
            if (IsFullScreen()) return;
            if (e.Msg == MouseMsg.click_up && e.X == 0 && parkedLeft && e.Y != screenHeight1)
                CenterWindowOnScreen(SGetWindowTitle(), false, false, true);   // 点藏起来的左边那条边 → 整窗贴左显示
            else if (e.Msg == MouseMsg.click_up && e.X == 0 && _chromeDownX >= 40 && e.Y != screenHeight1)
                CenterWindowOnScreen(SGetWindowTitle(), false, true);          // 拖到左边缘松手 → 藏到左边
            else if (e.Msg == MouseMsg.click_up && (e.X == screenWidth1))
            {
                // 拖到右边缘松手 → 藏到右边（方向跟着鼠标当时所在的那条边）。
                // 按下点本来就在右边线上（不是从屏内拖过来的）→ 保持原来的点击语义：下半屏藏右、上半屏整窗右贴边显示。
                if (_chromeDownX <= screenWidth1 - 40)
                    CenterWindowOnScreen(SGetWindowTitle(), true, true);
                else
                    CenterWindowOnScreen(SGetWindowTitle(), e.Y >= screenHeight / 2);
            }
            //else if (e.Msg == MouseMsg.click_r_up && e.Y < 200 && (ProcessTitle.Contains("荔枝") && ProcessTitle.Contains("详情")))
            //{
            //    var pos = Position;
            //    mouse_move_to(80, 80, 10);
            //    mouse_click(500);
            //    press(Enter);
            //    mouse_move(pos, 10);
            //}
        }

        /// <summary>
        /// Chrome 是不是已经"挂在屏幕左边外"（整块挪出屏幕，只留右边缘 7px 在屏内）。
        /// 用来区分"点到了挂在屏外的那条边"（应该召回）和"最大化网页里点到 x=0 的控件"（不该动窗口）。
        /// </summary>
        private static bool ChromeParkedOnLeft()
        {
            try
            {
                var h = SGetWindowTitle();
                Native.RECT r;
                return h != IntPtr.Zero && Native.GetWindowRect(h, out r) && r.Left < -10;
            }
            catch { return false; }
        }

        public static void wheelleftright(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.wheel) press(e.data > 0 ? Keys.Left : Keys.Right);
        }
    }
}
