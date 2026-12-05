using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows.Forms;
using static keyupMusic4.Common;

namespace keyupMusic4
{
    /// <summary>
    /// 手柄（XInput）→ 键鼠映射。
    ///
    /// 开关：超级键 F3 + A（沿用项目现有 super 组合体系，见 SuperClass.HookEvent）。
    /// 注入：所有键鼠事件都带 isVirConst 标记，自家低级钩子会直接过滤，不会二次触发、
    ///       也不会反向进入手势/区域逻辑。
    /// 配置：log\gamepad.json，每次开启时重读；文件不存在会写一份默认配置。
    ///
    /// 默认映射：
    ///   左摇杆 = 鼠标移动（快）        右摇杆 = 鼠标移动（慢、便于精确定位）
    ///   A = 左键（按住可拖拽）         B = 右键
    ///   X = 后退（鼠标侧键 1）         Y = 前进（鼠标侧键 2）
    ///   LB = ←  按住连发              RB = →  按住连发
    ///   ↑ = 最大化/还原                ↓ = 显示桌面（Win+D）
    ///   → = 右键画手势「向右」的切换窗口（前进一格，按住累计）
    ///   ← = 右键画手势「向左」的切换窗口（后退一格，按住累计）
    /// </summary>
    public static class GamepadMapper
    {
        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        public class Config
        {
            public string Note { get; set; } = "左摇杆快/右摇杆慢；LbKey、RbKey 填 Keys 枚举名（Left/Right/PageUp/PageDown/OemMinus 等）";
            public double LeftStickSpeed { get; set; } = 1500;
            public double RightStickSpeed { get; set; } = 500;
            public double DeadZone { get; set; } = 0.16;
            public double StickExponent { get; set; } = 1.7;
            public double StickSmoothingMs { get; set; } = 20;
            public int PollIntervalMs { get; set; } = 5;
            public string LbKey { get; set; } = "Left";
            public string RbKey { get; set; } = "Right";
            public int KeyRepeatDelayMs { get; set; } = 380;
            public int KeyRepeatIntervalMs { get; set; } = 90;
            public int DpadRepeatDelayMs { get; set; } = 450;
            public int DpadRepeatIntervalMs { get; set; } = 650;
        }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        private static readonly object _lock = new object();

        private static volatile bool _enabled;
        private static volatile bool _stop;
        private static Thread _thread;

        private static Config _cfg = new Config();
        private static Keys _lbKey = Keys.Left;
        private static Keys _rbKey = Keys.Right;

        private static ushort _prevButtons;
        private static bool _leftDown;
        private static bool _rightDown;
        private static double _accX;
        private static double _accY;
        private static double _vxSmooth;   // 平滑后的光标速度（px/s），去掉摇杆抖动造成的忽快忽慢
        private static double _vySmooth;
        private static bool _timerFast;
        private static Rectangle _virtualScreen = Rectangle.Empty;   // 缓存虚拟桌面范围，别每帧去枚举显示器
        private static long _lbNext;
        private static long _rbNext;
        private static long _dpadLeftNext;
        private static long _dpadRightNext;

        private static int _padIndex = -1;
        private static bool _missingNotified;

        public static bool Enabled => _enabled;

        public static string ConfigPath => Path.Combine(Directory.GetCurrentDirectory(), "log", "gamepad.json");

        /// <summary>启动常驻轮询线程（关闭状态下 200ms 轮一次，开销可忽略）。</summary>
        public static void Start()
        {
            if (_thread != null) return;
            _stop = false;
            _thread = new Thread(PollLoop) { IsBackground = true, Name = "GamepadMapper" };
            _thread.Start();
            Log.log("手柄映射：监听线程已启动（F3+A 开关）");
        }

        /// <summary>退出程序时静默停止，不播放提示音。</summary>
        public static void Stop()
        {
            _stop = true;
            if (_enabled)
            {
                _enabled = false;
                lock (_lock) ReleaseHeldButtons();
            }
            AltTabChain.CommitIfActive();
            SetFastTimer(false);
        }

        /// <summary>映射开启期间把系统定时器精度提到 1ms（退出/关闭时恢复）。</summary>
        private static void SetFastTimer(bool on)
        {
            if (on == _timerFast) return;
            _timerFast = on;
            try
            {
                if (on) timeBeginPeriod(1);
                else timeEndPeriod(1);
            }
            catch { }
        }

        public static bool Toggle()
        {
            SetEnabled(!_enabled);
            return _enabled;
        }

        public static void SetEnabled(bool on)
        {
            if (on == _enabled) return;
            _enabled = on;

            lock (_lock)
            {
                ReleaseHeldButtons();
                _prevButtons = 0;
                _accX = _accY = 0;
                _vxSmooth = _vySmooth = 0;
                _lbNext = _rbNext = _dpadLeftNext = _dpadRightNext = 0;
                _padIndex = -1;
            }

            AltTabChain.CommitIfActive();   // 开关切换时把还按着的 Alt 松开，避免卡键
            SetFastTimer(on);               // 开映射时把系统定时器精度提到 1ms，Sleep 才真的是 6ms 而不是 15.6ms

            if (on)
            {
                LoadConfig();
                bool connected = XInputNative.AnyConnected();
                Feedback(connected ? "手柄映射：开" : "手柄映射：开（未检测到手柄）");
                if (!connected)
                    SuperClass.notify("手柄映射", "已开启，但没检测到手柄。请确认手柄工作在 Xbox/XInput 模式。");

                Log.log($"手柄映射：开（左杆{_cfg.LeftStickSpeed:0}px/s，右杆{_cfg.RightStickSpeed:0}px/s，LB={_lbKey}，RB={_rbKey}）");
            }
            else
            {
                Feedback("手柄映射：关");
                Log.log("手柄映射：关");
            }
        }

        #region 轮询

        private static void PollLoop()
        {
            var sw = Stopwatch.StartNew();
            long prev = sw.ElapsedMilliseconds;

            while (!_stop)
            {
                int sleep = 200;
                try
                {
                    long now = sw.ElapsedMilliseconds;
                    double dt = (now - prev) / 1000.0;
                    prev = now;

                    if (!_enabled)
                    {
                        lock (_lock)
                        {
                            ReleaseHeldButtons();
                            _prevButtons = 0;
                            _accX = _accY = 0;
                            _vxSmooth = _vySmooth = 0;
                            _padIndex = -1;
                        }
                    }
                    else
                    {
                        if (EnsurePad())
                        {
                            XInputNative.XINPUT_STATE state;
                            if (XInputNative.TryGetState((uint)_padIndex, out state))
                            {
                                _missingNotified = false;
                                lock (_lock)
                                {
                                    ProcessButtons(state.Gamepad, now);
                                    ProcessSticks(state.Gamepad, Math.Clamp(dt, 0.001, 0.05));
                                }
                                sleep = Math.Max(2, _cfg.PollIntervalMs); // 默认 6ms ≈ 150Hz（配 1ms 定时器精度）
                            }
                            else
                            {
                                DropPad("手柄读取失败");
                                sleep = 150;
                            }
                        }
                        else
                        {
                            sleep = 150;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log.log("GamepadMapper 轮询异常：" + ex.Message);
                    sleep = 250;
                }

                Thread.Sleep(sleep);
            }
        }

        private static bool EnsurePad()
        {
            if (_padIndex >= 0) return true;

            for (uint i = 0; i < 4; i++)
            {
                XInputNative.XINPUT_STATE state;
                if (!XInputNative.TryGetState(i, out state)) continue;

                _padIndex = (int)i;
                Log.log($"手柄映射：已连接手柄 #{i}");
                Feedback($"手柄已连接 #{i}");
                return true;
            }

            if (!_missingNotified)
            {
                _missingNotified = true;
                Log.log("手柄映射：未检测到手柄（等待连接）");
            }
            return false;
        }

        private static void DropPad(string reason)
        {
            if (_padIndex >= 0) Log.log("手柄映射：" + reason + "，释放所有映射按键");
            lock (_lock)
            {
                ReleaseHeldButtons();
                _prevButtons = 0;
                _accX = _accY = 0;
                _padIndex = -1;
            }
        }

        #endregion

        #region 按键

        private static void ProcessButtons(XInputNative.XINPUT_GAMEPAD g, long now)
        {
            ushort buttons = g.wButtons;
            ushort pressed = (ushort)(buttons & ~_prevButtons);
            ushort released = (ushort)(~buttons & _prevButtons);
            _prevButtons = buttons;

            // A = 左键，按住保持按下（可拖拽/框选）
            if ((pressed & XInputNative.BUTTON_A) != 0) { _leftDown = true; down_mouse(0); }
            if ((released & XInputNative.BUTTON_A) != 0) { _leftDown = false; up_mouse(0); }

            // B = 右键
            if ((pressed & XInputNative.BUTTON_B) != 0) { _rightDown = true; down_mouseR(0); }
            if ((released & XInputNative.BUTTON_B) != 0) { _rightDown = false; up_mouseR(0); }

            // X = 后退（鼠标侧键1）Y = 前进（鼠标侧键2）
            if ((pressed & XInputNative.BUTTON_X) != 0) mouseback();
            if ((pressed & XInputNative.BUTTON_Y) != 0) mousego();

            // LB/RB = ← / →，按下先发一次，按住按配置的间隔连发
            if ((pressed & XInputNative.BUTTON_LB) != 0)
            {
                press(_lbKey);
                _lbNext = now + Math.Max(0, _cfg.KeyRepeatDelayMs);
            }
            else if ((buttons & XInputNative.BUTTON_LB) != 0 && now >= _lbNext)
            {
                press(_lbKey);
                _lbNext = now + Math.Max(30, _cfg.KeyRepeatIntervalMs);
            }

            if ((pressed & XInputNative.BUTTON_RB) != 0)
            {
                press(_rbKey);
                _rbNext = now + Math.Max(0, _cfg.KeyRepeatDelayMs);
            }
            else if ((buttons & XInputNative.BUTTON_RB) != 0 && now >= _rbNext)
            {
                press(_rbKey);
                _rbNext = now + Math.Max(30, _cfg.KeyRepeatIntervalMs);
            }

            // 方向键：↑ 最大化/还原，↓ 显示桌面（只在按下沿触发一次）
            if ((pressed & XInputNative.BUTTON_DPAD_UP) != 0) QuickMaxMin();
            if ((pressed & XInputNative.BUTTON_DPAD_DOWN) != 0) press(new[] { Keys.LWin, Keys.D });

            // 方向键 ←/→ = 右键画手势的「向左」/「向右」切换窗口（同一条 Alt+Tab 累计链，按住继续走）
            bool dpadLeft = (buttons & XInputNative.BUTTON_DPAD_LEFT) != 0;
            bool dpadRight = (buttons & XInputNative.BUTTON_DPAD_RIGHT) != 0;

            if ((pressed & XInputNative.BUTTON_DPAD_LEFT) != 0)
            {
                DpadStep(true);
                _dpadLeftNext = now + Math.Max(0, _cfg.DpadRepeatDelayMs);
            }
            else if (dpadLeft && !dpadRight && now >= _dpadLeftNext)
            {
                DpadStep(true);
                _dpadLeftNext = now + Math.Max(100, _cfg.DpadRepeatIntervalMs);
            }

            if ((pressed & XInputNative.BUTTON_DPAD_RIGHT) != 0)
            {
                DpadStep(false);
                _dpadRightNext = now + Math.Max(0, _cfg.DpadRepeatDelayMs);
            }
            else if (dpadRight && !dpadLeft && now >= _dpadRightNext)
            {
                DpadStep(false);
                _dpadRightNext = now + Math.Max(100, _cfg.DpadRepeatIntervalMs);
            }

            // 松手即落定：松开一直按着的 Alt/Shift，选择器切到目标窗口
            if ((released & (XInputNative.BUTTON_DPAD_LEFT | XInputNative.BUTTON_DPAD_RIGHT)) != 0)
                AltTabChain.CommitIfActive();
        }

        /// <summary>
        /// 与右键画手势的左右滑走同一套逻辑：先让规则引擎认领（log\rules.json 里配了同名手势就执行规则），
        /// 没命中规则再交给 AltTabChain 累计切换窗口（相当于手势里的 altab / Alt按住+Tab）。
        /// 唯一区别：不做“光标贴着屏幕最左/最右就旋转屏幕”的边缘动作——手柄不该因为光标恰好在边上就转屏。
        /// </summary>
        private static void DpadStep(bool backward)
        {
            if (RuleEngine.HandleGesture(backward ? "Left" : "Right")) return;
            AltTabChain.Step(backward);
        }

        /// <summary>松开所有由手柄按下的鼠标键（关闭映射、断连、退出时必须调用）。</summary>
        private static void ReleaseHeldButtons()
        {
            try
            {
                if (_leftDown) { _leftDown = false; up_mouse(0); }
                if (_rightDown) { _rightDown = false; up_mouseR(0); }
            }
            catch { }
        }

        #endregion

        #region 摇杆

        private static void ProcessSticks(XInputNative.XINPUT_GAMEPAD g, double dt)
        {
            double dz = Math.Clamp(_cfg.DeadZone, 0.0, 0.9);
            var left = Normalize(g.sThumbLX, g.sThumbLY, dz);
            var right = Normalize(g.sThumbRX, g.sThumbRY, dz);

            double vx = left.dx * left.mag * _cfg.LeftStickSpeed
                      + right.dx * right.mag * _cfg.RightStickSpeed;
            double vy = -left.dy * left.mag * _cfg.LeftStickSpeed
                      - right.dy * right.mag * _cfg.RightStickSpeed;

            // 速度平滑：摇杆读数每帧都在小幅抖动，直接按帧积分会忽快忽慢显得“一顿一顿”；
            // 先对速度做一阶低通（时间常数 StickSmoothingMs），再按真实 dt 积分，位移仍精确、不拖影。
            double tau = Math.Max(0, _cfg.StickSmoothingMs) / 1000.0;
            if (tau <= 0.0005)
            {
                _vxSmooth = vx;
                _vySmooth = vy;
            }
            else
            {
                double a = 1.0 - Math.Exp(-dt / tau);
                _vxSmooth += (vx - _vxSmooth) * a;
                _vySmooth += (vy - _vySmooth) * a;
            }

            // 摇杆已回中：残留速度收到 0，松手后光标不会再多滑一段
            if (vx == 0 && vy == 0)
            {
                if (Math.Abs(_vxSmooth) < 3) _vxSmooth = 0;
                if (Math.Abs(_vySmooth) < 3) _vySmooth = 0;
            }

            _accX += _vxSmooth * dt;
            _accY += _vySmooth * dt;

            int mx = (int)_accX;
            int my = (int)_accY;
            if (mx == 0 && my == 0) return;

            Point cur;
            if (!Native.GetCursorPos(out cur)) return;

            var vs = _virtualScreen;
            if (vs.Width <= 0) vs = _virtualScreen = SystemInformation.VirtualScreen;
            int nx = Math.Clamp(cur.X + mx, vs.Left, vs.Right - 1);
            int ny = Math.Clamp(cur.Y + my, vs.Top, vs.Bottom - 1);

            if (nx != cur.X || ny != cur.Y)
            {
                Native.SetCursorPos(nx, ny);
                _accX -= nx - cur.X; // 只扣掉真正走掉的像素，余下的小数继续累积
                _accY -= ny - cur.Y;
            }

            // 防止光标顶到屏幕边缘时小数累加器无限增长（上限按一帧最大位移预留）
            if (Math.Abs(_accX) > 64) _accX = Math.Sign(_accX) * 64;
            if (Math.Abs(_accY) > 64) _accY = Math.Sign(_accY) * 64;
        }

        /// <summary>归一化摇杆：返回单位方向 + 死区外按指数曲线压过的力度（0~1）。</summary>
        private static (double dx, double dy, double mag) Normalize(short rawX, short rawY, double deadZone)
        {
            double x = rawX / 32767.0;
            double y = rawY / 32767.0;
            double len = Math.Sqrt(x * x + y * y);

            if (len <= deadZone || len <= 0.0001) return (0, 0, 0);

            double mag = (len - deadZone) / (1.0 - deadZone);
            if (mag > 1) mag = 1;
            mag = Math.Pow(mag, Math.Max(0.2, _cfg.StickExponent));

            return (x / len, y / len, mag);
        }

        #endregion

        #region 配置与反馈

        private static void LoadConfig()
        {
            var cfg = new Config();
            try
            {
                var dir = Path.GetDirectoryName(ConfigPath);
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                if (!File.Exists(ConfigPath))
                {
                    File.WriteAllText(ConfigPath, JsonSerializer.Serialize(cfg, JsonOptions));
                    Log.log("手柄映射：已生成默认配置 " + ConfigPath);
                }
                else
                {
                    var json = File.ReadAllText(ConfigPath);
                    var loaded = JsonSerializer.Deserialize<Config>(json, JsonOptions);
                    if (loaded != null) cfg = loaded;
                }
            }
            catch (Exception ex)
            {
                Log.log("手柄映射：读取配置失败，使用默认值。" + ex.Message);
            }

            cfg.LeftStickSpeed = Math.Clamp(cfg.LeftStickSpeed, 100, 6000);
            cfg.RightStickSpeed = Math.Clamp(cfg.RightStickSpeed, 20, 6000);
            cfg.DeadZone = Math.Clamp(cfg.DeadZone, 0.0, 0.9);
            cfg.StickExponent = Math.Clamp(cfg.StickExponent, 0.5, 3.0);
            cfg.StickSmoothingMs = Math.Clamp(cfg.StickSmoothingMs, 0, 200);
            cfg.PollIntervalMs = Math.Clamp(cfg.PollIntervalMs, 2, 16);
            cfg.KeyRepeatDelayMs = Math.Max(0, cfg.KeyRepeatDelayMs);
            cfg.KeyRepeatIntervalMs = Math.Max(30, cfg.KeyRepeatIntervalMs);
            cfg.DpadRepeatDelayMs = Math.Max(0, cfg.DpadRepeatDelayMs);
            cfg.DpadRepeatIntervalMs = Math.Max(100, cfg.DpadRepeatIntervalMs);

            _cfg = cfg;
            _lbKey = ParseKey(cfg.LbKey, Keys.Left);
            _rbKey = ParseKey(cfg.RbKey, Keys.Right);

            // 代码里新增了字段时把补全后的配置写回去，保证用户看得见新参数（内容没变就不动文件）
            try
            {
                var text = JsonSerializer.Serialize(cfg, JsonOptions);
                if (!File.Exists(ConfigPath) || File.ReadAllText(ConfigPath) != text)
                    File.WriteAllText(ConfigPath, text);
            }
            catch { }
        }

        private static Keys ParseKey(string name, Keys fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            return Enum.TryParse(name.Trim(), true, out Keys key) && key != Keys.None ? key : fallback;
        }

        private static void Feedback(string message)
        {
            try { play_sound_di(); } catch { }
            try
            {
                var form = Huan.Instance;
                form?.Invoke(() => { form.label1.Text = message; });
            }
            catch { }
        }

        #endregion
    }
}
