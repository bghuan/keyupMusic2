// ============================================================================
// ScreenGestureIcon.cs
// ----------------------------------------------------------------------------
// 手势图示，两种显示：
//   ① 实时（画的过程中）：就画在主屏正中，每移动一次就按当前轨迹重算一次，
//      一眼就能看出"现在是上"还是"上→下"，不用等松手。
//   ② 结果（松手时）：同一位置再画一次，200ms 后自动消失（位置相同，看起来不跳）。
//
//   Up / Down / Left / Right  → 一条带起点圆点的箭头
//   UpDown 这类两段           → 折线（折返的如 ↑↓ 画成两条平行线）
//   Hold                      → 同心圆（按住不动）
//   乱画                      → 不画（就当没识别）    圆圈 → 一个圆环
//
// 复用 ScreenLineDrawer 已有的全屏透明画布（OverlayCanvas），不新建窗口：
//   画布坐标原点 = 虚拟屏左上角（GetSystemMetrics SM_XVIRTUALSCREEN），
//   所以屏幕坐标要先减去 SystemInformation.VirtualScreen 的偏移。
// 绘制失败会往 exe 同级目录的 gesture-icon.log 追加一行，不再静默吞异常。
// ============================================================================

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;

namespace keyupMusic4
{
    public partial class ScreenLineDrawer
    {
        /// <summary>结果图示显示时长（毫秒）。</summary>
        private const int IconShowMs = 200;

        /// <summary>单段长度（像素）。</summary>
        private const float IconSegLen = 110f;

        /// <summary>折返手势（↑↓）两条平行线的间距。</summary>
        private const float IconFoldGap = 40f;

        /// <summary>图标线宽（像素）。</summary>
        private const float IconWidth = 4f;

        private System.Threading.Timer _iconTimer;
        private long _iconHideAt;

        // ===================== 结果图示（主屏正中） =====================

        /// <summary>识别完成后在主屏正中显示当前手势图示（pattern 没有结论时不画）。</summary>
        private void ShowGestureIcon(LineGesturePattern.Result pattern)
        {
            if (pattern == null || !pattern.HasFeedback) return;

            try
            {
                if (!_canvas.Started) return;

                var c = IconCenter();
                var g = _canvas.BeginDraw();
                g.Clear(Color.Transparent);
                DrawGestureIcon(g, c.X, c.Y, pattern);
                g.Flush();
                _canvas.EndDraw();
                _canvas.Present();

                // 200ms 后自动清掉；期间若又出手势，就以新的时间为准（旧回调自己顺延）
                _iconHideAt = Environment.TickCount64 + IconShowMs;
                if (_iconTimer == null)
                    _iconTimer = new System.Threading.Timer(OnIconTimer, null, IconShowMs, System.Threading.Timeout.Infinite);
                else
                    _iconTimer.Change(IconShowMs, System.Threading.Timeout.Infinite);
            }
            catch (Exception ex)
            {
                LogIconError(ex);
            }
        }

        /// <summary>原地长按的手势图示（它不来自轨迹，单独构造一个结果）。</summary>
        private void ShowHoldIcon()
        {
            try
            {
                lock (_gestureLock)
                    ShowGestureIcon(new LineGesturePattern.Result { Name = "Hold", HasFeedback = true });
            }
            catch { }
        }

        private void OnIconTimer(object state)
        {
            try
            {
                // 与钩子线程串行：画布由 Redraw / TryClearCanvas 共用，不能在绘制中途插一脚
                lock (_gestureLock)
                {
                    var remain = _iconHideAt - Environment.TickCount64;
                    if (remain > 0)
                    {
                        if (_iconTimer != null) _iconTimer.Change(remain, System.Threading.Timeout.Infinite);
                        return;
                    }
                    if (_drawing)
                    {
                        // 右键还按着（画线或长按中）：画布归画笔用，250ms 后再来清一次
                        if (_iconTimer != null) _iconTimer.Change(250, System.Threading.Timeout.Infinite);
                        return;
                    }
                    TryClearCanvas();
                }
            }
            catch { }
        }

        // ===================== 实时图示（主屏正中） =====================

        /// <summary>画的过程中调用：按当前点集实时重算，画在主屏正中（与松手后同一位置，不会跳）。</summary>
        private void DrawLiveGesture(Graphics g)
        {
            LineGesturePattern.Result pattern;
            try { pattern = LineGesturePattern.Analyze(_points); }
            catch { return; }

            if (pattern == null || !pattern.HasFeedback) return;

            var c = IconCenter();
            DrawGestureIcon(g, c.X, c.Y, pattern);
        }

        /// <summary>主屏正中（画布坐标）。</summary>
        private static PointF IconCenter()
        {
            // 用 Common.ScreenPrimary，与钩子回调里的 e.X/e.Y 同一坐标口径，
            // 不用 WinForms 的 Screen.FromPoint，避免高 DPI 缩放下与钩子坐标对不上
            var vs = SystemInformation.VirtualScreen;
            var screen = Common.ScreenPrimary;
            return new PointF(
                screen.Left + screen.Width / 2f - vs.Left,
                screen.Top + screen.Height / 2f - vs.Top);
        }

        // ===================== 绘制 =====================

        /// <summary>按手势名画图示（纯绘制，不碰画布状态）。</summary>
        private static void DrawGestureIcon(Graphics g, float cx, float cy, LineGesturePattern.Result pattern)
        {
            var color = Color.FromArgb(0x32, 0xC8, 0x64);   // 与画线同色，完全不透明，保证看得见
            using (var pen = new Pen(color, IconWidth) { StartCap = LineCap.Round })
            using (var cap = new AdjustableArrowCap(3.5f, 6f, false))   // 箭头那两条斜线做长一点（空心 V）
            using (var arrow = new Pen(color, IconWidth) { StartCap = LineCap.Round })
            using (var dot = new SolidBrush(color))
            {
                arrow.CustomEndCap = cap;

                if (pattern.Circle)
                {
                    g.DrawEllipse(pen, cx - 56, cy - 56, 112, 112);
                    return;
                }

                // 乱画不再画叉：没有结论就当不存在，只留状态栏文字
                if (!pattern.Recognized) return;

                if (pattern.Name == "Hold")
                {
                    // 原地长按：两个同心圆 + 中心点
                    g.DrawEllipse(pen, cx - 44, cy - 44, 88, 88);
                    g.DrawEllipse(pen, cx - 20, cy - 20, 40, 40);
                    g.FillEllipse(dot, cx - 4, cy - 4, 8, 8);
                    return;
                }

                var segs = ParseSegments(pattern.Name);
                if (segs.Length == 1)
                {
                    var v = Unit(segs[0]);
                    var from = new PointF(cx - v.X * IconSegLen / 2, cy - v.Y * IconSegLen / 2);
                    var to = new PointF(cx + v.X * IconSegLen / 2, cy + v.Y * IconSegLen / 2);
                    g.DrawLine(arrow, from, to);
                    g.FillEllipse(dot, from.X - 3, from.Y - 3, 6, 6);   // 起点圆点，箭头在终点
                    return;
                }

                if (segs.Length != 2) return;

                var v1 = Unit(segs[0]);
                var v2 = Unit(segs[1]);
                var a0 = new PointF(cx - v1.X * IconSegLen / 2, cy - v1.Y * IconSegLen / 2);
                var a1 = new PointF(cx + v1.X * IconSegLen / 2, cy + v1.Y * IconSegLen / 2);

                // 折返（↑↓ / ↓↑ / ←→ / →←）：第一段整体侧移半格，第二段从旁边折回来，两条平行线才分得开
                var fold = v1.X == -v2.X && v1.Y == -v2.Y;
                var perp = fold ? new PointF(-v1.Y, v1.X) : new PointF(0, 0);
                if (fold)
                {
                    var shift = new PointF(-perp.X * IconFoldGap / 2, -perp.Y * IconFoldGap / 2);
                    a0 = new PointF(a0.X + shift.X, a0.Y + shift.Y);
                    a1 = new PointF(a1.X + shift.X, a1.Y + shift.Y);
                }

                if (fold)
                {
                    // 两段方向相反，画成两条平行的箭头（各自带箭头）才不会糊成一条线
                    g.DrawLine(arrow, a0, a1);
                    var b0f = new PointF(a1.X + perp.X * IconFoldGap, a1.Y + perp.Y * IconFoldGap);
                    var b1f = new PointF(b0f.X + v2.X * IconSegLen, b0f.Y + v2.Y * IconSegLen);
                    g.DrawLine(arrow, b0f, b1f);
                    g.FillEllipse(dot, a0.X - 3, a0.Y - 3, 6, 6);   // 起点圆点
                    return;
                }

                g.DrawLine(pen, a0, a1);                        // 第一段不带箭头
                g.FillEllipse(dot, a0.X - 3, a0.Y - 3, 6, 6);    // 起点圆点
                g.FillEllipse(dot, a1.X - 3, a1.Y - 3, 6, 6);    // 转折点

                // 第二段从转折点继续，箭头指出最终方向
                var b1 = new PointF(a1.X + v2.X * IconSegLen, a1.Y + v2.Y * IconSegLen);
                g.DrawLine(arrow, a1, b1);
            }
        }

        /// <summary>手势名 → 方向段（"Up"、"UpDown"…）。</summary>
        private static LineGestureAnalyzer.Direction[] ParseSegments(string name)
        {
            var list = new System.Collections.Generic.List<LineGestureAnalyzer.Direction>();
            var s = name ?? "";
            while (s.Length > 0)
            {
                if (s.StartsWith("Up")) { list.Add(LineGestureAnalyzer.Direction.Up); s = s.Substring(2); }
                else if (s.StartsWith("Down")) { list.Add(LineGestureAnalyzer.Direction.Down); s = s.Substring(4); }
                else if (s.StartsWith("Left")) { list.Add(LineGestureAnalyzer.Direction.Left); s = s.Substring(4); }
                else if (s.StartsWith("Right")) { list.Add(LineGestureAnalyzer.Direction.Right); s = s.Substring(5); }
                else break;
            }
            return list.ToArray();
        }

        /// <summary>方向的单位向量（屏幕坐标 y 轴向下）。</summary>
        private static PointF Unit(LineGestureAnalyzer.Direction d)
        {
            switch (d)
            {
                case LineGestureAnalyzer.Direction.Up: return new PointF(0, -1);
                case LineGestureAnalyzer.Direction.Down: return new PointF(0, 1);
                case LineGestureAnalyzer.Direction.Left: return new PointF(-1, 0);
                default: return new PointF(1, 0);
            }
        }

        /// <summary>图示绘制异常落盘，避免"看不见也没法查"。</summary>
        private static void LogIconError(Exception ex)
        {
            try
            {
                File.AppendAllText(
                    Path.Combine(AppContext.BaseDirectory, "gesture-icon.log"),
                    DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + "  " + ex + Environment.NewLine);
            }
            catch { }
        }
    }
}
