using System.Windows.Forms;
using static keyupMusic4.Common;
using static keyupMusic4.KeyboardMouseHook;
using static keyupMusic4.Native;
using static keyupMusic4.Simulate;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;

namespace keyupMusic4
{
    public partial class biu
    {
        public bool judge_handled(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move && Common.no_move && !is_down(LButton)) return true;
            if (e.Msg == MouseMsg.move) return false;
            if (e.Msg == MouseMsg.click) return false;
            if (e.Msg == MouseMsg.click_up) return false;
            if (e.Msg == MouseMsg.middle) return true;
            if (e.Msg == MouseMsg.middle_up) return true;

            if (go_back_keys.Contains(e.Msg)) return true;
            if (e.Msg == MouseMsg.wheel)
            {
                if (is_lbutton()) return false;
                if (e.X == screenWidth1) return true;
                if (is_douyin()) return true;
                if (IsFullScreen() && e.Y == screenHeight1) return true;
                if (GetPointName() == Common.mhmain && ProcessName == Common.mhtab) return true;
            }
            return false;
        }

        public void MouseHookProc(KeyboardMouseHook.MouseEventArgs e)
        {
            // F3+Z 框选进行中：跳过全部鼠标功能。注意这里只 return、不设置 e.Handled——
            // 一旦吞掉事件，框选窗口自己也收不到左键，拖框会直接失效。
            if (CropRegionSelector.IsSelecting) return;

            // 非画线动作（左键/中键/滚轮/侧键等）先结束"连续右滑切换窗口"，松开 Alt
            // 右键按下/抬起是画线自身的事件，不能在这里提交，否则连续右滑会被打断
            if (e.Msg != MouseMsg.move && e.Msg != MouseMsg.click_r && e.Msg != MouseMsg.click_r_up)
                AltTabChain.CommitIfActive();

            //need point hwnd and process name
            var handleddd = judge_handled(e);
            if (handleddd) { e.Handled = true; VirKeyState(e.Msg); }
            // 例外：镜像窗正在被拖动/缩放时不能抢它的捕获。原生 move/size 循环靠 SetCapture 维持，
            // 而那个捕获属于本进程线程，这里多调一次 ReleaseCapture 就会让窗口拖到一半停住。
            if (!handleddd && !huan.Focused && !ThumbnailCrop.AnyCaptureHeld()) Native.ReleaseCapture();

            // easy_read 内部已限频(200ms + hwnd 缓存)；Area 保持每帧保证边缘检测精度；Other 保持每帧（PowerToysCropAndLock 拖窗依赖 move）
            if (e.Msg == MouseMsg.move)
            {
                easy_read(e);
                // 配置的区域规则命中时跳过内置 Area/Other（不吞 move，光标不受影响）
                if (RuleEngine.HandleMouse(e)) return;
                Area(e);
                Other(e);
                return;
            }

            // 配置规则优先：命中且勾选"吞掉事件"时不再走内置流程
            if (RuleEngine.HandleMouse(e)) return;

            Task.Run(() =>
            {
                if (!NoUp.Contains(e.Msg))
                {
                    FreshProcessName2();
                    if (huan.deal_handilngkey(mousekeymap[e.Msg], !IsUpEvent(e.Msg))) return;
                }

                easy_read(e);

                Area(e);
                Other(e);

                Glass(e);

                GoBack(e);
                GoBack2(e);
                All(e);
            });
        }

        private void All(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e.Msg == MouseMsg.move) return;

            if (e.Msg == MouseMsg.middle)
            {
                if (ProcessName == b1) mouse_middle();
                else
                {
                    neinei();
                    press(Keys.MediaPlayPause);
                    // 中键=播放暂停，同步点亮微亮键盘右上角旋钮
                    VirtualKeyboardForm.Instance?.TriggerKnob("play");
                }
            }
            else if (e.Msg == MouseMsg.wheel)
            {
                if (ProcessName == Common.mhtab && GetPointName() == Common.mhtab && e.data > 0)
                    press(Keys.Tab);
                else if (ProcessName == Common.mhtab && GetPointName() == Common.mhtab && e.data < 0)
                    press([LMenu, K]);
                else if (ProcessName == Common.mhtab && GetPointName() == Common.mhmain && e.data > 0)
                    press_s(LControlKey, Keys.Tab, 4, 1);
                else if (ProcessName == Common.mhtab && GetPointName() == Common.mhmain && e.data < 0)
                    press([LControlKey, Keys.Tab]);
                else if (e.Y == 0 && e.X == 0)
                    press([LControlKey, e.data > 0 ? Keys.Oemplus : OemMinus]);
                else if (e.Y == 0 && e.X < 200)
                    press([LControlKey, e.data > 0 ? F8 : F7]);
                else if (e.Y == 0)
                    press([e.data > 0 ? F8 : F7]);
                else if (e.X == screenWidth1 && e.Y < screenHeight1)
                    press(e.data > 0 ? VolumeUp : VolumeDown);
                else if (is_douyin() && (e.X == 0))
                    press(e.data > 0 ? Left : Right);
                else if (is_douyin())
                    press(e.data > 0 ? Keys.Up : Keys.Down);
                else if (ProcessName == msedge && e.Y == screenHeight1)
                    press(e.data > 0 ? Keys.PageUp : Keys.PageDown);
                else if (IsFullVedio() && !GetPointTitle().Contains("设置"))
                    press(e.data > 0 ? Left : Right);
                else if (Common.leftright.Contains(ProcessName))
                    press(e.data > 0 ? Left : Right);
                else if (ProcessName == Common.ApplicationFrameHost && (ProcessTitle.Contains("png") || GetPointName() == PhotoApps))
                    press(e.data > 0 ? Left : Right);
                else if (ProcessTitle == kmRead && e.Y == screenHeight1)
                    press(e.data > 0 ? Keys.PageUp : Keys.PageDown);
                else if (e.Y == screenHeight1 && IsFullScreen())
                    press(e.data > 0 ? Left : Right);
                else if (is_tran_process == ProcessName && e.X == screenWidth1)
                    SetTransparency(e.data > 0 ? 16 : -16);
                else if (IsDesktopFocused() && e.X == 0)
                    SetDesktopWallpaper(e.data > 0 ? SwitchWallpaperFolder(-1) : SwitchWallpaperFolder(1), WallpaperStyle.Fit, true);
                else if (IsDesktopFocused())
                    SetDesktopWallpaper(e.data > 0 ? GetPreviousWallpaper() : GetNextWallpaper(), WallpaperStyle.Fit, true);
            }
            else if (e.Msg == MouseMsg.wheel_h)
                press(e.data > 0 ? VolumeDown : VolumeUp);
            else if ((e.Msg == MouseMsg.click_r || e.Msg == MouseMsg.click) && Common.no_move)
                Common.no_move = false;
            else if (e.Msg == MouseMsg.click_r)
                click_r_point = e.Pos;
            else if (e.Msg == MouseMsg.click_up && LongPressClass.long_press_lbutton)
                LongPressClass.long_press_lbutton = false;
            else if (e.Msg == MouseMsg.click_r_up && LongPressClass.long_press_rbutton)
                LongPressClass.long_press_rbutton = false;

            if (catch_state && catch_key == e.Msg) catch_ed = true;
            if(e.Msg == MouseMsg.click_up && is_down_vir(LMenu)) up_press(LMenu);
        }

    }
}
