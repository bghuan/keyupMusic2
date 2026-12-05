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
//   4. 第 2 段还要求 ≥ 第一段长度 × 40%（向上 500px 时向右不足 200px 只算 "Up"）——
//      小回摆/小手势不会被拼成组合手势；被丢掉的小段由相邻同向段吸收。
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

        /// <summary>
        /// 第 2 段起还必须达到“第一段长度 × 这个比例”才算组合手势；不足就当手抖。
        /// 0.4 = 第一段向上 500px 时，向右要 ≥200px 才算“上→右”，不足 200px 只算单一“上”。
        /// </summary>
        public const double SecondSegRatio = 0.4;

        /// <summary>最多认两段；三段及以上一律按乱画处理。</summary>
        public const int MaxSegments = 2;

        /// <summary>主轴要比副轴大这么多才算方向明确（1.25 = 25%）。</summary>
        public const double AxisRatio = 1.25;

        /// <summary>
        /// 段数过多时，一对相反方向的段合计达到总长度的这个比例，就收缩成“去→回”两段。
        /// 0.7 = 右 300 + 左 300 占 660 里的 90%；而真正的圆圈四段各占 1/4，收缩不了。
        /// </summary>
        public const double BackForthRatio = 0.7;

        /// <summary>“去又回”两条线之间允许的最大错位（像素）。超过这个宽度更像圈，不收缩。</summary>
        public const int MaxBackForthOffset = 70;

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

            // 先按段识别：右→左、上→下这种“去又回”轨迹首尾几乎重合，
            // 先判圆圈就会被吃掉（以前“右左”偶尔变成圆圈就是这个原因）。
            var segs = Extract(points);
            // 段识别没结论时，再看是不是闭环圆圈
            if (segs == null || segs.Count == 0)
            {
                // 圆圈：沿用原判定，不执行（画个圈手一抖很容易闭合，不该当成方向动作）
                if (LineGestureAnalyzer.IsClosedCircle(points))
                {
                    result.Circle = true;
                    result.Text = "手势：圆圈（不执行）";
                    result.HasFeedback = true;
                }
                return result;
            }

            // “左→右”和“右→左”是同一个来回手势（画出来都是 > 那个折返形），统一判成 RightLeft：
            // 规则里只配一条就够，不会因为起手方向相反就漏掉。
            if (segs.Count == 2 &&
                segs[0] == LineGestureAnalyzer.Direction.Left &&
                segs[1] == LineGestureAnalyzer.Direction.Right)
            {
                segs[0] = LineGestureAnalyzer.Direction.Right;
                segs[1] = LineGestureAnalyzer.Direction.Left;
            }

            result.Name = string.Concat(segs.Select(d => d.ToString()));
            result.Text = "手势：" + string.Join("→", segs.Select(LineGestureAnalyzer.DirectionText));
            result.HasFeedback = true;
            return result;
        }

        /// <summary>
        /// 切段：返回每段方向；空列表=没画出有效段；null=乱画（段数过多或方向一直不明确）。
        /// 两遍处理：
        ///   ① 按方向变化把轨迹切成原始段（同向合并，斜线/说不清方向的算乱画）；
        ///   ② 再过滤小段：每段自己至少 MinSegPx，第 2 段起还至少要达到
        ///      第一段长度 × SecondSegRatio（例：向上 500px，向右需 ≥200px 才算“上→右”，
        ///      不足 200px 视为手抖，结果仍是单一“向上”）；被丢掉的小段由相邻同向段吸收，
        ///      所以“上 → 小右抖 → 上”仍然是一个“上”。
        /// </summary>
        private static List<LineGestureAnalyzer.Direction> Extract(List<Point> points)
        {
            var segs = new List<LineGestureAnalyzer.Direction>();

            // 总路径太短：原地抖动，什么都算不上
            if (LineGestureAnalyzer.TotalLength(points) < LineGestureAnalyzer.MinPathLength)
                return segs;

            // ---------- 第一遍：按方向变化切成原始段 ----------
            var rawDirs = new List<LineGestureAnalyzer.Direction>();
            var rawLens = new List<double>();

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
                else
                {
                    rawDirs.Add(cur);           // 方向变了：上一段先原样记下（长短留到第二遍判断）
                    rawLens.Add(segLen);
                    cur = dir;
                    segLen = accPath;
                }

                accX = accY = accPath = 0;
            }

            if (cur != LineGestureAnalyzer.Direction.None)
            {
                rawDirs.Add(cur);
                rawLens.Add(segLen);
            }

            if (rawDirs.Count == 0) return segs;

            // ---------- 第二遍：过滤小段 + 合并被丢掉后相邻的同向段 ----------
            var keptDirs = new List<LineGestureAnalyzer.Direction>();
            var keptLens = new List<double>();

            for (int i = 0; i < rawDirs.Count; i++)
            {
                // 第一段只要求 MinSegPx；之后各段按“第一段长度 × 比例”抬高门槛
                double need = keptDirs.Count == 0
                    ? MinSegPx
                    : Math.Max(MinSegPx, keptLens[0] * SecondSegRatio);

                if (rawLens[i] < need) continue;    // 小手势：直接丢掉，不算一段

                if (keptDirs.Count > 0 && keptDirs[keptDirs.Count - 1] == rawDirs[i])
                    keptLens[keptLens.Count - 1] += rawLens[i];   // 中间小段被丢掉后两段同向 → 合并
                else
                {
                    keptDirs.Add(rawDirs[i]);
                    keptLens.Add(rawLens[i]);
                }
            }

            segs.AddRange(keptDirs);

            // 折返收缩：段数 >2 时，如果存在一对“方向相反、长度合计 ≥ 总长 70%”的段，
            // 就当成“去 → 回”（右 → 折返处划个小弧 → 左 这类），只留这两段。
            // 以前这种轨迹会变成 Right,Up,Left（3 段）→ 判乱画，或者干脆被 IsClosedCircle 当成圆圈。
            if (segs.Count > MaxSegments)
            {
                double total = keptLens.Sum();
                int bi = -1, bj = -1;
                double best = 0;
                for (int i = 0; i < keptDirs.Count; i++)
                {
                    for (int j = i + 1; j < keptDirs.Count; j++)
                    {
                        if (!Opposite(keptDirs[i], keptDirs[j])) continue;
                        double sum = keptLens[i] + keptLens[j];
                        if (sum > best) { best = sum; bi = i; bj = j; }
                    }
                }
                if (bi >= 0 && best >= total * BackForthRatio)
                {
                    // 还得“贴得够近”：去和回两条线之间的宽度不能太大。
                    // 右300→左300 这种来回轨迹只有几十像素的错位；而 300×90 的扁椭圆
                    // 也能凑出“左右各 300”，但它其实是个圈，不该被执行。
                    var box = LineGestureAnalyzer.BoundingBox(points);
                    bool horizontal = keptDirs[bi] == LineGestureAnalyzer.Direction.Left ||
                                      keptDirs[bi] == LineGestureAnalyzer.Direction.Right;
                    int spread = horizontal ? box.Height : box.Width;
                    if (spread <= MaxBackForthOffset)
                    {
                        segs.Clear();
                        segs.Add(keptDirs[bi]);
                        segs.Add(keptDirs[bj]);
                    }
                }
            }

            // 两段正好相反（右→左 / 上→下）：要求“去和回贴得够近”。
            // 右300→左300 的来回只有几十像素错位；而 300×90 的扁椭圆靠两段小上下就能凑成
            // “左→右”，它不是手势而是个圈，这里直接判不识别（不执行），避免意外动作。
            if (segs.Count == 2 && Opposite(segs[0], segs[1]))
            {
                var box = LineGestureAnalyzer.BoundingBox(points);
                bool horizontal = segs[0] == LineGestureAnalyzer.Direction.Left ||
                                  segs[0] == LineGestureAnalyzer.Direction.Right;
                int spread = horizontal ? box.Height : box.Width;
                if (spread > MaxBackForthOffset) return null;
            }

            // 三段及以上：乱画，不能拼成 "UpDownUp"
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

        /// <summary>两个方向是否正好相反（上↔下、左↔右）。</summary>
        private static bool Opposite(LineGestureAnalyzer.Direction a, LineGestureAnalyzer.Direction b)
        {
            if (a == LineGestureAnalyzer.Direction.Up) return b == LineGestureAnalyzer.Direction.Down;
            if (a == LineGestureAnalyzer.Direction.Down) return b == LineGestureAnalyzer.Direction.Up;
            if (a == LineGestureAnalyzer.Direction.Left) return b == LineGestureAnalyzer.Direction.Right;
            if (a == LineGestureAnalyzer.Direction.Right) return b == LineGestureAnalyzer.Direction.Left;
            return false;
        }

        /// <summary>位移向量 → 方向；主轴不够占优时返回 None（等更多位移再判）。</summary>
        private static LineGestureAnalyzer.Direction Quantize(double dx, double dy)        {
            double ax = Math.Abs(dx), ay = Math.Abs(dy);
            if (ax >= ay * AxisRatio) return dx > 0 ? LineGestureAnalyzer.Direction.Right : LineGestureAnalyzer.Direction.Left;
            if (ay >= ax * AxisRatio) return dy > 0 ? LineGestureAnalyzer.Direction.Down : LineGestureAnalyzer.Direction.Up;
            return LineGestureAnalyzer.Direction.None;
        }

        private static double Hypot(double dx, double dy) => Math.Sqrt(dx * dx + dy * dy);
    }
}
