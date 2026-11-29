// ============================================================================
// LineGesturePattern.cs
// ----------------------------------------------------------------------------
// 轨迹 → 手势名（四方向单段 / 两段组合 / 乱画不识别）
//
//   "Up" / "Down" / "Left" / "Right"            —— 一段
//   "UpDown" / "LeftUp" / "RightDown" …（16 种） —— 两段，如“先向上再向下”
//   null                                        —— 不识别（乱画、三段及以上、斜线、太短、圆圈）
//
// 与 LineGestureAnalyzer 的分工：
//   LineGestureAnalyzer 判“整体方向 / 是否闭环”，本类判“分几段、每段朝哪”。
//
// 切段方法（比 WGestures 的模板匹配省事，也够把四方向 / 两段分开）：
//   1. 每累计 18px 位移才判一次方向 —— 抗手抖，短噪声不参与；
//   2. 主轴要比副轴大 25% 才定性 —— 斜着画（两轴接近）继续累积，累积过多判乱画；
//   3. 一段累计不够 30px 视为噪声直接丢弃 —— 直线末端的小钩子不会把 "Up" 变成 "UpDown"。
// ============================================================================

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace keyupMusic4
{
    /// <summary>画线手势的“段”识别（纯静态，无状态）。</summary>
    public static class LineGesturePattern
    {
        /// <summary>每累计这么多位移判一次方向。</summary>
        public const int StepPx = 18;

        /// <summary>一段的最短长度，短于此当噪声丢弃。</summary>
        public const int MinSegPx = 30;

        /// <summary>最多认两段；三段及以上一律按乱画处理。</summary>
        public const int MaxSegments = 2;

        /// <summary>主轴要比副轴大这么多才算方向明确（1.25 = 25%）。</summary>
        public const double AxisRatio = 1.25;

        /// <summary>方向一直不明确、累计位移超过这个值 → 判乱画。</summary>
        private const double AmbiguousMaxPx = 80;

        /// <summary>识别结果。</summary>
        public sealed class Result
        {
            /// <summary>手势名（"Up"/"UpDown"/…）；null 表示不识别。</summary>
            public string Name;

            /// <summary>状态栏提示文案。</summary>
            public string Text = "手势：未识别";

            /// <summary>是否为闭环圆圈（圆圈不执行）。</summary>
            public bool Circle;

            /// <summary>是否有结论可提示（识别成功 / 乱画 / 圆圈）；“未识别”不刷状态栏。</summary>
            public bool HasFeedback;

            public bool Recognized => !string.IsNullOrEmpty(Name);
        }

        /// <summary>把轨迹点切成手势名。points 为 ScreenLineDrawer 采集的屏幕坐标。</summary>
        public static Result Analyze(List<Point> points)
        {
            var result = new Result();
            if (points == null || points.Count < 2) return result;

            // 闭环圆圈：沿用原判定，不执行（画个圈手一抖很容易闭合，不该当成方向动作）
            if (LineGestureAnalyzer.IsClosedCircle(points))
            {
                result.Circle = true;
                result.Text = "手势：圆圈（不执行）";
                result.HasFeedback = true;
                return result;
            }

            var segs = Extract(points);
            // 乱画（段数过多 / 方向一直不明确）一律当“没识别”：不出图示、不执行、不刷状态栏
            if (segs == null) return result;
            if (segs.Count == 0) return result;

            result.Name = string.Concat(segs.Select(d => d.ToString()));
            result.Text = "手势：" + string.Join("→", segs.Select(LineGestureAnalyzer.DirectionText));
            result.HasFeedback = true;
            return result;
        }

        /// <summary>
        /// 切段：返回每段方向；空列表=没画出有效段；null=乱画（段数过多或方向一直不明确）。
        /// </summary>
        private static List<LineGestureAnalyzer.Direction> Extract(List<Point> points)
        {
            var segs = new List<LineGestureAnalyzer.Direction>();

            // 总路径太短：原地抖动，什么都算不上
            if (LineGestureAnalyzer.TotalLength(points) < LineGestureAnalyzer.MinPathLength)
                return segs;

            var cur = LineGestureAnalyzer.Direction.None;   // 当前段方向
            double segLen = 0;                              // 当前段已累计的路径长度
            double accX = 0, accY = 0, accPath = 0;         // 距上一次判定点的累积位移/路径
            var prev = points[0];

            for (int i = 1; i < points.Count; i++)
            {
                var p = points[i];
                if (p == prev) continue;

                accX += p.X - prev.X;
                accY += p.Y - prev.Y;
                accPath += Hypot(p.X - prev.X, p.Y - prev.Y);
                prev = p;

                // 累积还不够一次判定：继续
                if (Math.Abs(accX) < StepPx && Math.Abs(accY) < StepPx) continue;

                var dir = Quantize(accX, accY);
                if (dir == LineGestureAnalyzer.Direction.None)
                {
                    // 两轴接近（斜线/手抖）：不切段，继续累积；累计太多仍说不清方向就是乱画
                    if (accPath > AmbiguousMaxPx) return null;
                    continue;
                }

                if (cur == LineGestureAnalyzer.Direction.None)
                {
                    cur = dir;
                    segLen = accPath;
                }
                else if (dir == cur)
                {
                    segLen += accPath;          // 同向：并进当前段
                }
                else if (segLen >= MinSegPx)
                {
                    segs.Add(cur);              // 方向变了且上一段够长 → 收束一段
                    if (segs.Count > MaxSegments) return null;   // 三段及以上：乱画
                    cur = dir;
                    segLen = accPath;
                }
                else
                {
                    // 上一段太短（起步抖动）→ 直接改成新方向，不占一段
                    cur = dir;
                    segLen = accPath;
                }

                accX = accY = accPath = 0;
            }

            // 收尾：最后一段够长才认（末端小钩子会被丢掉）
            if (cur != LineGestureAnalyzer.Direction.None && segLen >= MinSegPx)
                segs.Add(cur);

            // 收尾也可能凑出第三段（如 ↑↓↑）：同样是乱画，不能拼成 "UpDownUp"
            if (segs.Count > MaxSegments) return null;

            // 单段还要过“首尾位移”这道线（和旧版 GetDirection 一致）
            if (segs.Count == 1)
            {
                var first = points[0];
                var last = points[points.Count - 1];
                if (Math.Abs(last.X - first.X) < LineGestureAnalyzer.MinGestureDistance &&
                    Math.Abs(last.Y - first.Y) < LineGestureAnalyzer.MinGestureDistance)
                    segs.Clear();
            }

            return segs;
        }

        /// <summary>位移向量 → 方向；主轴不够占优时返回 None（等更多位移再判）。</summary>
        private static LineGestureAnalyzer.Direction Quantize(double dx, double dy)
        {
            double ax = Math.Abs(dx), ay = Math.Abs(dy);
            if (ax >= ay * AxisRatio) return dx > 0 ? LineGestureAnalyzer.Direction.Right : LineGestureAnalyzer.Direction.Left;
            if (ay >= ax * AxisRatio) return dy > 0 ? LineGestureAnalyzer.Direction.Down : LineGestureAnalyzer.Direction.Up;
            return LineGestureAnalyzer.Direction.None;
        }

        private static double Hypot(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);
    }
}
