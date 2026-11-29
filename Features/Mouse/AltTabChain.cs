using static keyupMusic4.Common;

namespace keyupMusic4
{
    /// <summary>
    /// 右键画线左右滑的「累计切换窗口」链。
    /// 每次右滑：Alt 按住不放、只按一下 Tab 再松开 → 选择器只往前推进，不会退回当前窗口。
    /// 第 1 次推进 1 格，第 2 次在同一个选择器里再推进 1 格（累计 2 格），第 3 次累计 3 格……
    /// 左滑：在同一个选择器里临时按住 Shift+Tab 反向退一格，可以左右来回微调。
    /// Alt 不按时间自动松开：只有出现非画线动作（键盘输入、左键/滚轮等、上下滑）或停止监听时才提交。
    /// </summary>
    public static class AltTabChain
    {
        private static readonly object _lock = new object();
        private static bool _active;
        private static bool _shiftHeld;
        private static int _steps;

        /// <summary>链是否处于按住状态（Alt 尚未松开）。</summary>
        public static bool Active => _active;

        /// <summary>本次连续滑动累计的 Tab 次数。</summary>
        public static int Steps => _steps;

        /// <summary>
        /// 右滑（backward=false）前进一个窗口；左滑（backward=true）反向退一个窗口。
        /// 第一次调用按住 Alt，之后只在同一个选择器里补一个 Tab（Tab 按下即松开，Alt 始终不放）。
        /// </summary>
        public static void Step(bool backward)
        {
            lock (_lock)
            {
                if (!_active)
                {
                    down_press(Keys.LMenu);
                    _active = true;
                    _shiftHeld = false;
                    _steps = 0;
                }
                if (backward && !_shiftHeld)
                {
                    down_press(Keys.LShiftKey);
                    _shiftHeld = true;
                }
                else if (!backward && _shiftHeld)
                {
                    up_press(Keys.LShiftKey);
                    _shiftHeld = false;
                }

                Thread.Sleep(10);
                press(Keys.Tab);      // 按下 + 松开 Tab，Alt 保持按住
                _steps++;
            }
        }

        /// <summary>立即提交：松开 Shift/Alt 让选择器落定；没有活动时什么都不做。</summary>
        public static void Commit()
        {
            lock (_lock)
            {
                if (!_active) return;

                _active = false;
                if (_shiftHeld)
                {
                    up_press(Keys.LShiftKey);
                    _shiftHeld = false;
                }
                up_press(Keys.LMenu);
                _steps = 0;
            }
        }

        /// <summary>供键盘/鼠标高频入口调用：只在链活动时才提交，避免无谓开销。</summary>
        public static void CommitIfActive()
        {
            if (!_active) return;
            Commit();
        }
    }
}
