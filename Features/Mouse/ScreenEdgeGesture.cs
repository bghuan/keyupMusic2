// ============================================================================
// ScreenEdgeGesture.cs
// ----------------------------------------------------------------------------
// ScreenLineDrawer 的两个补充手势（partial，复用同一套右键捕获账本）：
//
//   ① 屏幕边缘起手拖动
//      · 屏幕最右边竖向拖动 → 音量，按拖动距离连续调节（SetSystemVolume，无按键 OSD 刷屏）
//      · 屏幕最上边横向拖动 → 亮度，按拖动距离发 F7/F8 快捷键（与 biu 滚轮边缘逻辑一致）
//      每拖动 EdgeStepPx 像素算一档，方向决定增减。
//
//   ② 原地长按右键（按下后没移动）
//      识别为手势 "Hold"，交给 RuleEngine 按手势名匹配规则；没配规则就只提示，不猜动作。
//
// 边缘手势优先于画线手势：起手点落在边缘区域内时，全程不画线、不参与方向/两段手势判定。
// ============================================================================

using System;
using System.Drawing;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    public partial class ScreenLineDrawer
    {
        // ---- 边缘拖动 ----
        /// <summary>起手点距屏幕右边缘多少像素内算“右边缘”（调音量）。</summary>
        private const int EdgeZonePx = 36;

        /// <summary>
        /// 起手点距屏幕上边缘多少像素内算“上边缘”（调亮度）。
        /// 比右边缘窄：窗口标题栏就在最上面 30~40px，区域太大容易把“标题栏上的右键拖动”抢走。
        /// </summary>
        private const int TopEdgeZonePx = 20;

        /// <summary>右边缘每拖动多少像素调一档音量（20px = 一次音量键的量）。</summary>
        private const int VolumeStepPx = 20;

        /// <summary>上边缘每拖动多少像素发一次 F8/F7（150px 一次，慢慢拖也不会刷屏）。</summary>
        private const int BrightnessStepPx = 150;

        /// <summary>判定“确实拖动了”/“方向换轴”的最小位移，避免 4~29px 的小抖动把右键菜单吃掉。</summary>
        private const int EdgeSwapPx = 30;

        /// <summary>偏离边缘方向多少像素、且压倒性占优，才认为“其实是想画线”（滑出去一点点不算）。</summary>
        private const int EdgeEscapePx = 60;

        /// <summary>音量每档变化量（0~1）。</summary>
        private const float VolumeStep = 0.02f;

        private enum EdgeZone { None, RightVolume, TopBrightness }

        private EdgeZone _edgeZone = EdgeZone.None;
        private Point _edgeAnchor;
        private int _edgeStepsApplied;
        private bool _edgeMoved;    // 本次按下在边缘区域内移动过（≥ MinMoveToStart）

        /// <summary>音量/亮度动作串行执行：拖动快时会连着来好几档，不能并发抢同一个设备/按键。</summary>
        private static readonly object _edgeActionLock = new object();

        // ---- 原地长按 ----
        /// <summary>按下后多久没移动算“原地长按”（毫秒）。</summary>
        private const int NoMoveHoldMs = 600;

        private System.Threading.Timer _noMoveTimer;
        private bool _noMoveFired;

        // ===================== 边缘拖动 =====================

        /// <summary>右键按下时调用：判定起手点是否在边缘区域内。</summary>
        private void EdgeBegin(Point p)
        {
            _edgeZone = EdgeZone.None;
            _edgeStepsApplied = 0;
            _edgeMoved = false;
            _edgeAnchor = p;

            if (!CaptureRight) return;

            // 用光标所在那块屏幕的边界，多显示器时不会把副屏右边缘当成主屏
            var bounds = System.Windows.Forms.Screen.FromPoint(p).Bounds;

            if (p.X >= bounds.Right - EdgeZonePx) _edgeZone = EdgeZone.RightVolume;         // 最右边：上下滑调音量
            else if (p.Y <= bounds.Top + TopEdgeZonePx) _edgeZone = EdgeZone.TopBrightness; // 最上边：左右滑调亮度
        }

        /// <summary>
        /// 拖动中调用。返回 true 表示处于边缘手势：调用方不要再画线、不要参与手势判定。
        /// </summary>
        private bool EdgeMove(Point p)
        {
            if (_edgeZone == EdgeZone.None) return false;

            // 真拖动过（≥30px）才算手势：4~29px 的小抖动仍按普通右键点击处理，别把菜单吃掉
            if (!_edgeMoved && Distance(_downPoint, p) >= EdgeSwapPx) _edgeMoved = true;

            if (_edgeZone == EdgeZone.RightVolume)
            {
                var dy = p.Y - _edgeAnchor.Y;
                var dx = p.X - _downPoint.X;

                // 只有“还没调过音量、而且横向压倒性占优（≥2 倍且 ≥60px）”才判成想画线，
                // 交还给画线手势（从右边缘起手往左划）。
                // 已经调过一档就锁死成音量手势：手往屏幕里偏出去一点、或斜着滑，都继续按纵向距离调。
                if (_edgeStepsApplied == 0 && Math.Abs(dx) >= Math.Abs(dy) * 2.0 && Math.Abs(dx) >= EdgeEscapePx)
                {
                    CancelEdge();
                    return false;
                }

                var steps = dy / VolumeStepPx;        // 每 10px 一档
                if (steps != 0)
                {
                    _edgeAnchor = new Point(_edgeAnchor.X, _edgeAnchor.Y + steps * VolumeStepPx);
                    _edgeStepsApplied += Math.Abs(steps);
                    ApplyVolume(-steps);
                }
            }
            else
            {
                var dx = p.X - _edgeAnchor.X;
                var dy = p.Y - _downPoint.Y;

                // 同上：还没调过亮度、且纵向压倒性占优才交还给画线；调过一档就锁死成亮度手势
                if (_edgeStepsApplied == 0 && Math.Abs(dy) >= Math.Abs(dx) * 2.0 && Math.Abs(dy) >= EdgeEscapePx)
                {
                    CancelEdge();
                    return false;
                }

                var steps = dx / BrightnessStepPx;    // 每 150px 一次
                if (steps != 0)
                {
                    _edgeAnchor = new Point(_edgeAnchor.X + steps * BrightnessStepPx, _edgeAnchor.Y);
                    _edgeStepsApplied += Math.Abs(steps);
                    ApplyBrightness(steps);
                }
            }

            return true;
        }

        /// <summary>放弃本次边缘手势：状态清空，后续 move 回到正常画线路径。</summary>
        private void CancelEdge()
        {
            _edgeZone = EdgeZone.None;
            _edgeStepsApplied = 0;
            _edgeMoved = false;
        }

        /// <summary>
        /// 右键抬起时调用。返回 true 表示本次按边缘手势处理：
        /// 调用方吞掉抬起、不补发右键点击。判定：
        ///   · 调过音量/亮度 → 一定是手势；
        ///   · 沿正确轴拖了但不足一档 → 也算手势，缩手时不该弹菜单；
        ///   · 沿错轴拖（会被 CancelEdge 交还给画线手势）→ 这里已不是边缘手势；
        ///   · 原地右键点击（没移动）→ 返回 false，照常补发右键。
        /// </summary>
        private bool EdgeEnd()
        {
            var handled = _edgeZone != EdgeZone.None && (_edgeStepsApplied > 0 || _edgeMoved);
            _edgeZone = EdgeZone.None;
            _edgeStepsApplied = 0;
            _edgeMoved = false;
            return handled;
        }

        /// <summary>调节系统音量（steps>0 增大）。</summary>
        private static void ApplyVolume(int steps)
        {
            press(steps < 0 ? VolumeDown : VolumeUp);
            //Task.Run(() =>
            //{
            //    try
            //    {
            //        int percent;
            //        lock (_edgeActionLock)
            //        {
            //            Common.SetSystemVolume(Common.GetSystemVolume() + steps * VolumeStep);
            //            percent = (int)Math.Round(Common.GetSystemVolume() * 100);
            //        }
            //        ShowEdgeStatus("音量 " + percent + "%");   // 提示放锁外：Invoke 会等 UI 线程
            //    }
            //    catch { }
            //});
        }

        /// <summary>
        /// 调节亮度：直接发 F7/F8 快捷键（steps>0 增亮）。
        /// 与 biu 里“屏幕最上边滚轮 = F8/F7”的映射保持一致。
        /// 每次按键之间留 15ms：连发太快会被系统/OEM 亮度驱动吞掉。
        /// </summary>
        private static void ApplyBrightness(int steps)
        {
            var key = steps > 0 ? Keys.F8 : Keys.F7;
            var times = Math.Abs(steps);

            Task.Run(() =>
            {
                try
                {
                    lock (_edgeActionLock)
                    {
                        for (var i = 0; i < times; i++)
                        {
                            press(key, 1, 0);
                            Thread.Sleep(15);
                        }
                    }
                    ShowEdgeStatus("亮度" + (key == Keys.F8 ? " ＋" : " －") + times);
                }
                catch { }
            });
        }

        private static void ShowEdgeStatus(string text)
        {
            try
            {
                Common.LabelTick = 1;
                Common.LabelTicking = true;
                huan?.Invoke2(() => huan.label1.Text = text);
            }
            catch { }
        }

        // ===================== 原地长按 =====================

        /// <summary>右键按下时调用：起算“按住不动”定时器。</summary>
        private void StartNoMoveHoldTimer()
        {
            _noMoveFired = false;
            if (_noMoveTimer == null)
                _noMoveTimer = new System.Threading.Timer(OnNoMoveHold, null, NoMoveHoldMs, System.Threading.Timeout.Infinite);
            else
                _noMoveTimer.Change(NoMoveHoldMs, System.Threading.Timeout.Infinite);
        }

        private void StopNoMoveHoldTimer()
        {
            if (_noMoveTimer != null) _noMoveTimer.Change(System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
        }

        /// <summary>
        /// 按住右键不动满 NoMoveHoldMs：识别为 "Hold" 手势。
        /// 只查规则（规则页把 gesture 填 Hold 即可绑定动作），没配就只提示；
        /// 触发后由 OnRightUp 吞掉抬起，不再补发右键点击，避免弹菜单。
        /// </summary>
        private void OnNoMoveHold(object state)
        {
            var fired = false;
            try
            {
                lock (_gestureLock)
                {
                    if (!_captured || _noMoveFired || _gesture) return;
                    if (_points.Count > 1) return;              // 记录到第二个点 = 已经移动过
                    if (_edgeZone != EdgeZone.None) return;     // 边缘区域优先走音量/亮度

                    _noMoveFired = true;
                    fired = true;
                }
            }
            catch
            {
                // 定时器线程异常不影响捕获账本：抬手事件仍会把状态清干净
            }

            // 规则查询与状态栏提示放到锁外：Invoke 会等 UI 线程，别让钩子回调跟着一起等
            if (!fired) return;
            try
            {
                // 原 LongPressClass.deal 的 RButton 分支迁到这里：mhtab 里右键长按 = 按一下 Tab
                if (ProcessName == mhtab) press(Keys.Tab);

                RuleEngine.HandleGesture("Hold");
                ShowHoldIcon();                        // 屏幕正中显示同心圆图示
                ShowEdgeStatus("手势：长按右键");
            }
            catch { }
        }
    }
}
