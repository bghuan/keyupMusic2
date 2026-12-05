// ============================================================================
// ScreenLineDrawer.cs
// ----------------------------------------------------------------------------
// 从 WGestures 项目中提炼的「按住鼠标右键移动 → 在屏幕上画线」实现，
// 已集成进 keyupMusic4：
//   - 复用现有 KeyboardMouseHook.MouseEvent（不新增 WH_MOUSE_LL 钩子，避免双钩子 CPU 开销）
//   - 只“观察”鼠标事件不拦截：右键菜单等原行为不受影响
//   - 按住右键并移动 >= MinMoveToStart 像素即开始画线；松开右键清除
// ============================================================================

using System.Diagnostics;
using System.Text;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    /// <summary>右键按住移动画线（单例，由 Huan.startListen 注册到 MouseEvent）。</summary>
    public partial class ScreenLineDrawer : IDisposable
    {
        /// <summary>
        /// 手势动作分发，gesture 为 LineGesturePattern 产出的手势名（"Up"、"UpDown"、"Hold"…）。
        /// 顺序：① 规则优先（Trigger.Kind=gesture，用户在规则页给同名手势配的动作）
        ///      ② 没命中规则时，只对四方向单段沿用原来的内置动作；两段组合与长按没有内置动作，
        ///         不做任何事，避免给出用户没预期的结果。
        /// 放到工作线程执行：按键模拟内部有 Sleep，低级钩子回调里长时间阻塞会被系统摘钩子。
        /// </summary>
        private void ExecuteGestureAction(string gesture)
        {
            if (string.IsNullOrEmpty(gesture)) return;

            // 配置规则优先（Trigger.Kind=gesture）：命中并消费时不再执行内置方向动作
            if (RuleEngine.HandleGesture(gesture))
            {
                AltTabChain.CommitIfActive();
                return;
            }

            // 两段组合 / 长按：先看有没有内置组合动作，没有就什么都不做（规则仍是更高优先级）
            var dir = ParseDirection(gesture);
            if (dir == LineGestureAnalyzer.Direction.None)
            {
                switch (gesture)
                {
                    case "UpLeft":
                        ThumbnailCrop.Trigger();
                        break;
                    case "LeftRight":
                        // 识别层已把“左→右”归一成 RightLeft（见 LineGesturePattern.Analyze），
                        // 这里保留着，将来若要区分起手方向直接去掉归一即可。
                        press([LControlKey, LShiftKey, Keys.T]);
                        break;
                    case "RightLeft":
                        press([LControlKey, Keys.T]);
                        break;
                        //case "UpDown":
                        //    ToggleTopMost();
                        //    break;
                        // 其余组合按同样格式往下加，例如：
                        // case "UpRight": UpRight(); break;
                        // case "UpDown":  UpDown();  break;
                }
                return;
            }

            Task.Run(() =>
            {
                try
                {
                    // 上下滑不是切换窗口：先把仍按着的 Alt/Shift 松掉，避免干扰后续动作
                    if (dir != LineGestureAnalyzer.Direction.Right && dir != LineGestureAnalyzer.Direction.Left)
                        AltTabChain.CommitIfActive();

                    switch (dir)
                    {
                        case LineGestureAnalyzer.Direction.Left:
                            if (Position.X == 0) { ScreenToPortrait(); break; }
                            down_press(Keys.LMenu);
                            down_press(Keys.Tab);
                            up_press(Keys.Tab);
                            break;
                        case LineGestureAnalyzer.Direction.Right:
                            if (Position.X == screenWidth1) { ScreenToLandscape(); break; }
                            altab();
                            break;
                        case LineGestureAnalyzer.Direction.Down:
                            if (Position.Y == screenHeight1) { press([LWin, Keys.D]); break; }
                            press([LControlKey, Keys.W]);
                            break;
                        case LineGestureAnalyzer.Direction.Up:
                            if (Position.Y == 0) { ToggleTopMost(); break; }
                            if (ProcessName == chrome) { press(M); break; }
                            if (ProcessName == mhtab) { press(Tab); break; }
                            QuickMaxMin();
                            break;
                    }
                }
                catch { }
            });
        }

        /// <summary>
        /// 两段组合手势的内置动作入口（"UpLeft"、"UpRight"、"UpDown"……共 16 种）。
        /// 规则命中时不会走到这里；这里只在“规则没配”时兜底。
        /// 加一个新动作 = 加一行 case + 在下面写一个同名方法，别把按键模拟写在钩子线程里。
        /// </summary>
        private void ExecuteComboAction(string gesture)
        {

        }
        /// <summary>手势名 → 四方向单段；两段组合与 "Hold" 返回 None（它们只走规则）。</summary>
        private static LineGestureAnalyzer.Direction ParseDirection(string gesture)
        {
            switch (gesture)
            {
                case "Up": return LineGestureAnalyzer.Direction.Up;
                case "Down": return LineGestureAnalyzer.Direction.Down;
                case "Left": return LineGestureAnalyzer.Direction.Left;
                case "Right": return LineGestureAnalyzer.Direction.Right;
                default: return LineGestureAnalyzer.Direction.None;
            }
        }

        /// <summary>
        /// 任务栏图标上「按下与抬起在同一位置」的右键点击：强制结束图标对应的程序。
        /// 触发条件（全部满足才动手）：
        ///   1. 抬起点落在主屏任务栏区域（工作区底边以下）；
        ///   2. 按下与抬起坐标完全相同（拖拽/划动不触发）；
        ///   3. 鼠标下是任务栏本身（explorer 宿主）且取得到非空的程序标题（图标悬停提示标题）；
        ///   4. 该标题能定位到具体顶层窗口，且不是本程序；
        ///   5. 若该窗口不是当前前台窗口，先把它切到前台，再执行关闭。
        /// 返回 true 表示已执行强杀（调用方不要再补发右键，避免弹出任务栏菜单）；
        /// 任何异常都返回 false，退回正常右键补发，绝不吞点击。
        /// </summary>
        private bool TryTaskbarForceClose(KeyboardMouseHook.MouseEventArgs e)
        {
            try
            {
                // 1) 是否在任务栏区域：正常任务栏在工作区底边以下；
                //    任务栏设为自动隐藏时工作区等于整屏，退化为屏幕最底部若干像素
                //int workBottom = System.Windows.Forms.SystemInformation.WorkingArea.Bottom;
                //bool inTaskbar = e.Y >= workBottom;
                //if (!inTaskbar && workBottom >= ScreenPrimary.Bottom)
                //    inTaskbar = e.Y >= ScreenPrimary.Bottom - 4;
                //if (!inTaskbar) return false;
                if (e.Y != screenHeight1) return false;

                // 2) 按下抬起必须同一位置
                if (e.X != _downPoint.X || e.Y != _downPoint.Y) return false;

                // 3) 鼠标下必须是任务栏（explorer 宿主）。任务栏空白处取不到图标标题 → 不触发
                if (GetPointName() != explorer) return false;
                up_mouseR(10);
                mouse_click2(20);


                CloseProcess();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
