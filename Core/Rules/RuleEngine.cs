using System.Text.RegularExpressions;

namespace keyupMusic4
{
    /// <summary>
    /// 规则引擎：把"进程 + 键盘/鼠标/区域/手势"事件匹配到配置规则并执行动作。
    /// 键盘接在 Huan.KeyBoardHookProc、鼠标接在 biu.MouseHookProc 的最前面，
    /// 因此规则优先级高于所有硬编码分支；规则未命中时完全不影响原有流程。
    /// </summary>
    public static class RuleEngine
    {
        private static RuleDocument _cachedDoc;
        private static List<RuleDefinition> _keyRules = new List<RuleDefinition>();
        private static List<RuleDefinition> _mouseRules = new List<RuleDefinition>();
        private static List<RuleDefinition> _regionRules = new List<RuleDefinition>();
        private static List<RuleDefinition> _gestureRules = new List<RuleDefinition>();

        /// <summary>区域去抖：记录每条区域规则上一次是否已在区域内。</summary>
        private static readonly Dictionary<string, bool> _regionInside = new Dictionary<string, bool>();

        private static void Rebuild()
        {
            var doc = RuleStore.Current;
            if (doc == _cachedDoc) return;

            var all = RuleStore.EnabledRules();
            _keyRules = all.Where(r => Eq(r.Trigger.Kind, "key")).ToList();
            _mouseRules = all.Where(r => Eq(r.Trigger.Kind, "mouse")).ToList();
            _regionRules = all.Where(r => Eq(r.Trigger.Kind, "region")).ToList();
            _gestureRules = all.Where(r => Eq(r.Trigger.Kind, "gesture")).ToList();
            _cachedDoc = doc;
        }

        private static bool Eq(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // ===================== 键盘 =====================

        /// <summary>返回 true 表示事件已被规则消费，调用方应直接 return。</summary>
        public static bool HandleKey(KeyboardMouseHook.KeyEventArgs e)
        {
            if (e == null || e.isVir) return false;
            if (!RuleStore.EnsureLoaded()) return false;
            Rebuild();

            foreach (var rule in _keyRules)
            {
                if (!ScopeMatch(rule.Scope)) continue;
                if (!KeyMatch(rule.Trigger, e)) continue;
                if (!ConditionsMatch(rule.Conditions, e.Pos)) continue;

                Task.Run(() => RuleActions.Execute(rule));
                if (rule.Consume)
                {
                    e.Handled = true;
                    Log.log($"规则命中（键盘）：{rule.Name} {e.key}");
                    return true;
                }
            }
            return false;
        }

        private static bool KeyMatch(TriggerDefinition t, KeyboardMouseHook.KeyEventArgs e)
        {
            var wantUp = Eq(t.Event, "up");
            if ((e.Type == KeyType.Up) != wantUp) return false;
            if (string.IsNullOrWhiteSpace(t.Key)) return false;

            var parts = t.Key.Split('+').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            var main = RuleActions.ParseKey(parts[^1]);
            if (main == Keys.None || e.key != main) return false;

            foreach (var m in parts.Take(parts.Count - 1))
            {
                var k = RuleActions.ParseKey(m);
                if (k == Keys.ControlKey && !Common.isctrl()) return false;
                if (k == Keys.ShiftKey && !Common.is_shift()) return false;
                if (k == Keys.Menu && !Common.is_alt()) return false;
                if ((k == Keys.LWin || k == Keys.RWin) && !Common.is_down(Keys.LWin) && !Common.is_down(Keys.RWin))
                    return false;
            }
            return true;
        }

        // ===================== 鼠标 =====================

        /// <summary>返回 true 表示事件已被规则消费，调用方应直接 return。</summary>
        public static bool HandleMouse(KeyboardMouseHook.MouseEventArgs e)
        {
            if (e == null || e.isVir) return false;
            if (!RuleStore.EnsureLoaded()) return false;
            Rebuild();

            if (e.Msg == MouseMsg.move)
                return HandleMove(e);

            var consumed = false;
            foreach (var rule in _mouseRules)
            {
                if (!ScopeMatch(rule.Scope)) continue;
                if (!MouseMatch(rule.Trigger, e)) continue;
                if (!ConditionsMatch(rule.Conditions, e.Pos)) continue;

                Task.Run(() => RuleActions.Execute(rule));
                if (rule.Consume)
                {
                    e.Handled = true;
                    consumed = true;
                    Log.log($"规则命中（鼠标）：{rule.Name} {e.Msg}");
                    break;
                }
            }
            return consumed;
        }

        /// <summary>鼠标移动只处理区域规则，并且按"进入区域"去抖，避免 move 连续触发。</summary>
        private static bool HandleMove(KeyboardMouseHook.MouseEventArgs e)
        {
            var matched = false;
            foreach (var rule in _regionRules)
            {
                if (!ScopeMatch(rule.Scope)) continue;
                if (!ConditionsMatch(rule.Conditions, e.Pos)) continue;

                var inside = IsInRegion(rule.Trigger.Region, e.Pos, 4);
                var wasInside = _regionInside.TryGetValue(rule.Id, out var v) && v;
                _regionInside[rule.Id] = inside;

                if (!inside) continue;
                if (rule.Trigger.OncePerEnter && wasInside) continue;

                Task.Run(() => RuleActions.Execute(rule));
                matched = true;
                Log.log($"规则命中（区域）：{rule.Name} {e.X},{e.Y}");
                // move 事件不吞（吞掉会让光标停住），只跳过内置 Area/Other，避免同一区域重复动作
                break;
            }
            return matched;
        }

        private static bool MouseMatch(TriggerDefinition t, KeyboardMouseHook.MouseEventArgs e)
        {
            var want = (t.Event ?? "").Trim().ToLowerInvariant();
            var actual = e.Msg.ToString().ToLowerInvariant();

            // wheel 方向过滤（data 由 Param_Data 归一化为 ±1 的倍数）
            if (want == "wheel" && Eq(t.WheelDir, "up") && e.data <= 0) return false;
            if (want == "wheel" && Eq(t.WheelDir, "down") && e.data >= 0) return false;

            return want == actual;
        }

        // ===================== 画线手势 =====================

        /// <summary>返回 true 表示该手势已被规则消费（ScreenLineFunc 不再执行默认动作）。</summary>
        public static bool HandleGesture(string gesture)
        {
            if (string.IsNullOrWhiteSpace(gesture)) return false;
            if (!RuleStore.EnsureLoaded()) return false;
            Rebuild();

            var consumed = false;
            var pos = Cursor.Position;
            foreach (var rule in _gestureRules)
            {
                if (!ScopeMatch(rule.Scope)) continue;
                if (!Eq(rule.Trigger.Gesture, gesture)) continue;
                if (!ConditionsMatch(rule.Conditions, pos)) continue;

                Task.Run(() => RuleActions.Execute(rule));
                if (rule.Consume) consumed = true;
            }
            return consumed;
        }

        // ===================== 范围与条件 =====================

        public static bool ScopeMatch(ScopeDefinition s)
        {
            if (s == null) return true;

            var process = Common.ProcessName ?? "";
            if (!string.IsNullOrWhiteSpace(s.Process))
            {
                if (!AnyTokenMatch(s.Process, process, s.ProcessRegex)) return false;
            }
            else if (!s.IncludeDesktop && Common.IsDesktopFocused())
            {
                return false;
            }

            if (!string.IsNullOrWhiteSpace(s.ExcludeProcess) &&
                AnyTokenMatch(s.ExcludeProcess, process, false)) return false;

            if (!string.IsNullOrWhiteSpace(s.Title))
            {
                var title = Common.ProcessTitle ?? "";
                if (s.TitleRegex)
                {
                    if (!Regex.IsMatch(title, s.Title, RegexOptions.IgnoreCase)) return false;
                }
                else if (!title.Contains(s.Title, StringComparison.OrdinalIgnoreCase)) return false;
            }
            return true;
        }

        /// <summary>逗号分隔的多个进程名匹配，支持 * 通配与正则。</summary>
        private static bool AnyTokenMatch(string list, string value, bool regex)
        {
            foreach (var token in list.Split(','))
            {
                var p = token.Trim();
                if (p.Length == 0) continue;
                if (regex)
                {
                    if (Regex.IsMatch(value, p, RegexOptions.IgnoreCase)) return true;
                }
                else if (WildcardMatch(p, value)) return true;
            }
            return false;
        }

        private static bool WildcardMatch(string pattern, string value)
        {
            if (pattern == "*") return true;
            if (!pattern.Contains("*") && !pattern.Contains("?"))
                return string.Equals(pattern, value, StringComparison.OrdinalIgnoreCase);

            var rx = "^" + Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".") + "$";
            return Regex.IsMatch(value, rx, RegexOptions.IgnoreCase);
        }

        public static bool ConditionsMatch(List<ConditionDefinition> conditions, Point pos)
        {
            if (conditions == null) return true;
            foreach (var c in conditions)
            {
                if (!ConditionMatch(c, pos)) return false;
            }
            return true;
        }

        private static bool ConditionMatch(ConditionDefinition c, Point pos)
        {
            var kind = (c.Kind ?? "").Trim().ToLowerInvariant();
            var value = (c.Value ?? "").Trim();
            switch (kind)
            {
                case "":
                case "always":
                    return true;
                case "fullscreen":
                    return Common.IsFullScreen() == (value.ToLowerInvariant() == "true");
                case "desktop":
                    return Common.IsDesktopFocused() == (value.ToLowerInvariant() == "true");
                case "modifier":
                    var neg = value.StartsWith("!");
                    var name = (neg ? value.Substring(1) : value).ToLowerInvariant();
                    bool down;
                    switch (name)
                    {
                        case "ctrl": down = Common.isctrl(); break;
                        case "shift": down = Common.is_shift(); break;
                        case "alt": down = Common.is_alt(); break;
                        case "win": down = Common.is_down(Keys.LWin) || Common.is_down(Keys.RWin); break;
                        default: return true;
                    }
                    return neg ? !down : down;
                case "mouseedge":
                    return IsInRegion(value, pos, c.Margin > 0 ? c.Margin : 4);
                case "pointprocess":
                    return string.Equals(Common.GetPointName(), value, StringComparison.OrdinalIgnoreCase);
                case "process":
                    return WildcardMatch(value, Common.ProcessName ?? "");
                default:
                    return true;
            }
        }

        /// <summary>判断坐标是否落在指定区域（边/角/自定义矩形）。</summary>
        public static bool IsInRegion(string region, Point p, int margin = 4)
        {
            if (string.IsNullOrWhiteSpace(region)) return false;
            var r = region.Trim();
            if (r.Contains(","))
            {
                var parts = r.Split(',');
                if (parts.Length < 4) return false;
                int[] v = new int[4];
                for (int i = 0; i < 4; i++) v[i] = int.Parse(parts[i].Trim());
                // 0-100 视为屏幕百分比，>100 视为像素
                float x1, y1, x2, y2;
                if (v.All(n => n >= 0 && n <= 100))
                {
                    x1 = Common.screenWidth * v[0] / 100f;
                    y1 = Common.screenHeight * v[1] / 100f;
                    x2 = Common.screenWidth * v[2] / 100f;
                    y2 = Common.screenHeight * v[3] / 100f;
                }
                else
                {
                    x1 = v[0]; y1 = v[1]; x2 = v[2]; y2 = v[3];
                }
                return p.X >= x1 && p.X <= x2 && p.Y >= y1 && p.Y <= y2;
            }

            // 主屏/副屏边界：鼠标落在哪块屏就用哪块屏的边界
            var screen = Screen.PrimaryScreen.Bounds;
            if (Common.screen2X != 0 && p.X >= Common.screen2X && p.X <= Common.screen2Width1)
                screen = new Rectangle(Common.screen2X, Common.screen2Y,
                                       Common.screen2Width1 - Common.screen2X,
                                       Common.screen2Height1 - Common.screen2Y);
            var right = screen.Right - 1;
            var bottom = screen.Bottom - 1;
            var left = screen.Left;
            var top = screen.Top;

            switch (r.ToLowerInvariant())
            {
                case "top": return p.Y <= top + margin;
                case "bottom": return p.Y >= bottom - margin;
                case "left": return p.X <= left + margin;
                case "right": return p.X >= right - margin;
                case "topleft": return p.X <= left + margin && p.Y <= top + margin;
                case "topright": return p.X >= right - margin && p.Y <= top + margin;
                case "bottomleft": return p.X <= left + margin && p.Y >= bottom - margin;
                case "bottomright": return p.X >= right - margin && p.Y >= bottom - margin;
                default: return false;
            }
        }
    }
}
