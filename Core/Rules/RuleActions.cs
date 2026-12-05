namespace keyupMusic4
{
    /// <summary>
    /// 规则动作执行器：把规则里的动作词表翻译成程序已有的输入/窗口能力。
    /// 单条动作失败只记日志，不中断同一条规则的后续动作。
    /// </summary>
    public static class RuleActions
    {
        public static void Execute(RuleDefinition rule)
        {
            if (rule?.Actions == null) return;
            foreach (var a in rule.Actions)
            {
                try
                {
                    if (a.Delay > 0) Thread.Sleep(a.Delay);
                    RunOne(a);
                }
                catch (Exception ex)
                {
                    Log.log($"规则「{rule.Name}」动作 {a.Kind} 执行失败: {ex.Message}");
                }
            }
        }

        private static void RunOne(ActionDefinition a)
        {
            var kind = (a.Kind ?? "").Trim().ToLowerInvariant();
            var value = a.Value ?? "";
            switch (kind)
            {
                case "press":
                    Common.press(value, 10);
                    break;
                case "keydown":
                    Common.down_press(ParseKey(value));
                    break;
                case "keyup":
                    Common.up_press(ParseKey(value));
                    break;
                case "mouseclick":
                    switch (value.Trim().ToLowerInvariant())
                    {
                        case "right": Common.mouse_click_right(); break;
                        case "middle": Common.mouse_middle_click(); break;
                        case "double":
                            Common.mouse_click(); Thread.Sleep(80); Common.mouse_click();
                            break;
                        default: Common.mouse_click(); break;
                    }
                    break;
                case "mousemove":
                    if (value.Trim().ToLowerInvariant() == "center") Common.mouse_move_center();
                    else
                    {
                        var xy = value.Split(',');
                        if (xy.Length >= 2) Common.mouse_move(int.Parse(xy[0].Trim()), int.Parse(xy[1].Trim()));
                    }
                    break;
                case "wheel":
                    Common.mousewhell(int.Parse(value.Trim()));
                    break;
                case "go":
                    Common.mousego();
                    break;
                case "back":
                    Common.mouseback();
                    break;
                case "closewindow":
                    Common.CloseProcess();
                    break;
                case "forceclose":
                    Common.CloseProcessFoce(string.IsNullOrWhiteSpace(value) ? Common.ProcessName : value.Trim());
                    break;
                case "hidewindow":
                    Common.HideProcess();
                    break;
                case "max":
                    Common.press(new[] { Keys.LWin, Keys.Up }, 10);
                    break;
                case "min":
                    Common.press(new[] { Keys.LWin, Keys.Down }, 10);
                    break;
                case "restore":
                case "togglemax":
                    Common.QuickMaxMin();
                    break;
                case "center":
                    if (!string.IsNullOrWhiteSpace(Common.ProcessTitle))
                        Common.CenterWindowOnScreen(Common.ProcessTitle);
                    else Common.mouse_move_center();
                    break;
                case "run":
                    Common.ProcessRun(value);
                    break;
                case "notify":
                    SuperClass.notify("keyupMusic4 规则", string.IsNullOrWhiteSpace(value) ? "规则已触发" : value);
                    break;
                case "media":
                    switch (value.Trim().ToLowerInvariant())
                    {
                        case "play": Common.press(Keys.MediaPlayPause); break;
                        case "next": Common.press(Keys.MediaNextTrack); break;
                        case "prev": Common.press(Keys.MediaPreviousTrack); break;
                        case "volup": Common.press(Keys.VolumeUp); break;
                        case "voldown": Common.press(Keys.VolumeDown); break;
                        case "mute": Common.press(Keys.VolumeMute); break;
                    }
                    break;
                case "wallpapernext":
                    Common.SetDesktopWallpaper(Common.GetNextWallpaper(), WallpaperStyle.Fit, true);
                    break;
                case "wallpaperprev":
                    Common.SetDesktopWallpaper(Common.GetPreviousWallpaper(), WallpaperStyle.Fit, true);
                    break;
                case "wallpaperfoldernext":
                    Common.SwitchWallpaperFolder(1);
                    Common.SetDesktopWallpaperFull();
                    break;
                case "wallpaperfolderprev":
                    Common.SwitchWallpaperFolder(-1);
                    Common.SetDesktopWallpaperFull();
                    break;
                case "desktopblack":
                    Common.SetDesktopToBlack();
                    break;
                case "sleep":
                    Thread.Sleep(Math.Max(0, int.Parse(value.Trim())));
                    break;
                case "builtin":
                    RunBuiltin(value.Trim().ToLowerInvariant());
                    break;
                default:
                    Log.log("未知规则动作：" + a.Kind);
                    break;
            }
        }

        /// <summary>内置复合动作：把程序既有能力直接暴露给网页选择。</summary>
        private static void RunBuiltin(string name)
        {
            switch (name)
            {
                case "altab": Common.altab(); break;
                case "altshiftab": Common.altshiftab(); break;
                case "wind": Common.press(new[] { Keys.LWin, Keys.D }, 10); break;
                case "winup": Common.press(new[] { Keys.LWin, Keys.Up }, 10); break;
                case "windown": Common.press(new[] { Keys.LWin, Keys.Down }, 10); break;
                case "maxtoggle": Common.QuickMaxMin(); break;
                case "screenshot": Common.copy_screen(); break;
                case "screenshot2": Common.copy_secoed_screen(); break;
                case "copycolor": SuperClass.get_point_color(); break;
                case "hidesomething": Common.HideSomething(); break;
                case "chromeui": Common.ToggleChromeUi(); break;
                case "desktopblack": Common.SetDesktopToBlack(); break;
                case "volumeup": Common.press(Keys.VolumeUp); break;
                case "volumedown": Common.press(Keys.VolumeDown); break;
                case "mute": Common.press(Keys.VolumeMute); break;
                case "mediaplay": Common.press(Keys.MediaPlayPause); break;
                case "medianext": Common.press(Keys.MediaNextTrack); break;
                case "mediaprev": Common.press(Keys.MediaPreviousTrack); break;
                case "lock":
                    Common.press(new[] { Keys.LWin, Keys.L }, 10);
                    break;
                default:
                    Log.log("未知内置动作：" + name);
                    break;
            }
        }

        /// <summary>解析单个按键名（支持 Ctrl/Control、Esc、Del、Enter、Space 等常见写法）。</summary>
        public static Keys ParseKey(string text)
        {
            var t = (text ?? "").Trim();
            if (string.IsNullOrEmpty(t)) return Keys.None;
            t = t.Replace(" ", "");
            var alias = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["ctrl"] = "ControlKey",
                ["control"] = "ControlKey",
                ["shift"] = "ShiftKey",
                ["alt"] = "Menu",
                ["win"] = "LWin",
                ["esc"] = "Escape",
                ["del"] = "Delete",
                ["enter"] = "Return",
                ["space"] = "Space",
                ["tab"] = "Tab",
                ["backspace"] = "Back",
                ["pgup"] = "PageUp",
                ["pgdn"] = "PageDown",
            };
            var name = alias.TryGetValue(t, out var v) ? v : t;
            if (Enum.TryParse(typeof(Keys), name, true, out var parsed)) return (Keys)parsed;
            return Keys.None;
        }
    }
}
