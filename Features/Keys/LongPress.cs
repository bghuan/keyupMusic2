using System;
using System.Drawing.Imaging;
using System.Text;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    public class LongPressClass
    {
        public static int long_press_tick = 300;
        public static int long_press_tick2 = 1500;
        public static int long_press_tick3 = 4000;
        public static bool long_press_lbutton = false;
        public static bool long_press_rbutton = false;
        public static bool long_press_esc = false;

        /// <summary>长按右键进入锁光标模式允许的最大漂移（像素）：按下后位移不超过它才算“没移动”。</summary>
        public static int NoMoveMaxDrift = 3;
        public static void Every100msHandler()
        {
            if (Huan.handling_keys.Count == 0) return;

            var handling_keys = Huan.handling_keys;
            foreach (var key in handling_keys)
            {
                if (DateTime.Now - key.Value > TimeSpan.FromMilliseconds(LongPressClass.long_press_tick))
                {
                    deal(key.Key);
                    handling_keys[key.Key] = DateTime.Now.AddDays(1);
                }
                if (key.Value.Day == DateTime.Now.AddDays(1).Day && DateTime.Now.AddDays(1) - key.Value > TimeSpan.FromMilliseconds(long_press_tick2))
                {
                    deal2(key.Key);
                    handling_keys[key.Key] = DateTime.Now.AddDays(2);
                }
                if (key.Value.Day == DateTime.Now.AddDays(2).Day && DateTime.Now.AddDays(2) - key.Value > TimeSpan.FromMilliseconds(long_press_tick3 - long_press_tick2))
                {
                    deal3(key.Key);
                    handling_keys[key.Key] = DateTime.Now.AddDays(3);
                }
            }
        }
        public static void deal(Keys keys)
        {
            huan.Invoke2(() => { huan.label1.Text = ProcessName + " longpress " + keys; });

            if (keys == Keys.F3)
                huan.Invoke(() => { if (!huan.Visible) huan.Show(); else huan.Hide(); });
            else if (keys == Keys.F4 && !lock_err)
            {
                if (ProcessName == explorer && GetPointName() != ProcessName) { }
                else CloseProcess();
            }

            else if (keys == Keys.Escape)
            {
                HideSomething();
                //SetDesktopToBlack();
                long_press_esc = true;
            }

            else if (keys == Keys.LButton)
                long_press_lbutton = true;
            else if (keys == Keys.RButton)
                long_press_rbutton = true;
            else if (keys == Keys.OemPeriod)
            {
                press(MediaStop); Native.LockWorkStation();
            }

            if (IsDesktopFocused())
                play_sound_di();

            KeyFunc.LongPressFlag(keys);

            LongPressKey = keys;
        }
        public static void deal2(Keys keys)
        {
            huan.Invoke2(() => { huan.label1.Text = ProcessName + " longlongpress " + keys; });

            if (keys == Keys.RButton)
            {
                if (is_steam_game()) return;
                if (ProcessName == Common.mhtab) return;
                play_sound_di2();

                // 只有“按下右键后没有移动位置”才进入锁光标模式：
                // 按住右键移动（画线/拖拽）时不动光标，避免误锁。
                var downAt = ScreenLineDrawer.Instance.RightDownPoint;
                var curAt = Common.Position;
                if (Math.Abs(curAt.X - downAt.X) <= NoMoveMaxDrift &&
                    Math.Abs(curAt.Y - downAt.Y) <= NoMoveMaxDrift)
                {
                    Common.no_move = true;
                }
            }

            if (keys == Keys.Escape)
            {
                play_sound_di2();
                huan.Invoke(() => huan._mouseKbdHook.ChangeMouseHooks());
                // 长按 ESC：关闭壁纸自动设置开关（配合 Super+F6 重新打开）
                //WallpaperEnabled = false;
            }
            //if (keys == Keys.F3 && ProcessName == Common.mhtab)
            //{
            //    play_sound_di2();
            //    CloseProcessFoce(Common.mhtab);
            //}
            if (keys == Keys.F9)
            {
                //CloseProcessFoce(Common.mhtab);
                //system_hard_sleep();
                huan.system_sleep();
            }



            if (keys == Keys.Delete)
            {
                play_sound_di2();
                IEnumerable<Keys> pressedKeys = GetPressedKeys();
                Sleep(300);
                Show(pressedKeys.Count() + "-" + string.Join(",", pressedKeys), 2);
                Sleep(2200);
                var keysA = new List<Keys>();
                for (int i = 0; i < 256; i++)
                    keysA.Add((Keys)i);
                foreach (var key in keysA)
                {
                    if (key == Keys.Apps) continue;
                    huan.Invoke(() => { huan.label1.Text = ProcessName + " " + key.ToString(); });
                    SS(10).KeyUp(key);
                }
            }
        }
        public static void deal3(Keys keys)
        {
            huan.Invoke2(() => { huan.label1.Text = ProcessName + " longlonglongpress " + keys; });

            if (keys == Keys.Escape)
            {
                play_sound_di2();
                Environment.Exit(0);
            }

            if (keys == LWin) return;
            VirtualKeyboardForm.Instance?.TriggerKey(keys, true);
        }

    }
}
