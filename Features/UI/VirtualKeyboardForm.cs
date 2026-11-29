using Microsoft.Web.WebView2.WinForms;
using System.Text.Json;

namespace keyupMusic4
{
    public partial class VirtualKeyboardForm : Form
    {
        private static VirtualKeyboardForm _instance;
        public static VirtualKeyboardForm Instance => _instance;
        private WebView2 webView;
        private System.Windows.Forms.Timer knobTimer;   // 定时刷新旋钮音量进度
        private string url = "http://localhost/fantasy/moon/keyboardlight.html";
        private string url2 = "C:\\Users\\bu\\Documents\\fantasy\\fantasy\\moon\\keyboardlight.html";

        public VirtualKeyboardForm()
        {
            _instance = this;
            FormBorderStyle = FormBorderStyle.None;
            TransparencyKey = Color.Fuchsia;
            BackColor = Color.Fuchsia;
            TopMost = true;
            ShowInTaskbar = false;
            this.Text = "微亮键盘";
            this.Width = 2560;
            this.Height = 1100;

            this.StartPosition = FormStartPosition.Manual;
            this.Location = new Point(0, 360);

            webView = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.Transparent
            };
            this.Controls.Add(webView);

            this.Load += VirtualKeyboardForm_Load;

        }
        public static void vkMenuItem_Click(object sender, EventArgs e)
        {
            VirtualKeyboardForm.Instance.Visible = !VirtualKeyboardForm.Instance.Visible;
        }
        public static void vkMenuItem_DoubleClick(object sender, EventArgs e)
        {
            VirtualKeyboardForm.Instance.Dispose();
            new VirtualKeyboardForm().Show();
        }
        private async void VirtualKeyboardForm_Load(object sender, EventArgs e)
        {
            await webView.EnsureCoreWebView2Async(null);

            // 旋钮音量进度：系统音量随时可能被旋钮或系统本身改变，定时拉取刷新
            knobTimer = new System.Windows.Forms.Timer { Interval = 700 };
            knobTimer.Tick += (s2, e2) =>
            {
                try { SetVolumeKnob(keyupMusic4.Common.GetSystemVolume()); } catch { }
            };
            knobTimer.Start();

            // 先加载本地文件
            webView.CoreWebView2.Navigate(url2);
            webView.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F3 || e.KeyCode == Keys.F9)
                {
                    e.Handled = true; // 阻止继续传递
                }
            };

            // 尝试加载远程url，只有成功才切换
            webView.CoreWebView2.NavigationCompleted += async (s, args) =>
            {
                // 只在本地页面加载完成后尝试远程
                if (args.IsSuccess && webView.Source.AbsoluteUri == new Uri(url2).AbsoluteUri)
                {
                    // 新开一个WebView2环境尝试远程加载
                    var testWebView = new WebView2();
                    await testWebView.EnsureCoreWebView2Async(null);
                    testWebView.CoreWebView2.NavigationCompleted += (sender2, args2) =>
                    {
                        if (args2.IsSuccess)
                        {
                            // 远程url可用，切换主webView显示
                            webView.CoreWebView2.Navigate(url);
                        }
                        testWebView.Dispose();
                    };
                    testWebView.CoreWebView2.Navigate(url);
                }
            };
        }

        private string KeyCodeToId(Keys keyCode, Keys modifiers = Keys.None)
        {
            switch (keyCode)
            {
                case Keys.Space: return "SPACE";
                case Keys.Back: return "BACK";
                case Keys.Tab: return "TAB";
                case Keys.CapsLock: return "CAPS";
                case Keys.Enter: return "ENTER";
                case Keys.PageUp: return "PGUP";
                case Keys.PageDown: return "PGDN";
                case Keys.End: return "END";
                case Keys.Home: return "HOME";
                case Keys.Delete: return "DEL";
                case Keys.Escape: return "ESC";
                case Keys.Up: return "UP";
                case Keys.Down: return "DOWN";
                case Keys.Left: return "LEFT";
                case Keys.Right: return "RIGHT";
                case Keys.Oemcomma: return "COMMA";
                case Keys.OemPeriod: return "PERIOD";
                case Keys.OemMinus: return "MINUS";
                case Keys.Oemplus: return "EQUAL";
                case Keys.OemOpenBrackets: return "LBRACKET";
                case Keys.Oem6: return "RBRACKET";
                case Keys.Oem5: return "BACKSLASH";
                case Keys.OemQuestion: return "SLASH";
                case Keys.Oem1: return "SEMICOLON";
                case Keys.Oem7: return "QUOTE";
                case Keys.Oemtilde: return "BACKQUOTE";
                case Keys.LShiftKey: return "LSHIFT";
                case Keys.RShiftKey: return "RSHIFT";
                case Keys.LControlKey: return "LCTRL";
                case Keys.RControlKey: return "RCTRL";
                case Keys.LMenu: return "LALT";
                case Keys.RMenu: return "RALT";
                case Keys.LWin: return "LWIN";
                case Keys.RWin: return "FN"; // 或 "RWIN"，根据你的 HTML id
                // 功能键 F1~F12
                case Keys.F1: return "F1";
                case Keys.F2: return "F2";
                case Keys.F3: return "F3";
                case Keys.F4: return "F4";
                case Keys.F5: return "F5";
                case Keys.F6: return "F6";
                case Keys.F7: return "F7";
                case Keys.F8: return "F8";
                case Keys.F9: return "F9";
                case Keys.F10: return "F10";
                case Keys.F11: return "F11";
                case Keys.F12: return "F12";
                // 数字键 0~9
                case Keys.D0: return "0";
                case Keys.D1: return "1";
                case Keys.D2: return "2";
                case Keys.D3: return "3";
                case Keys.D4: return "4";
                case Keys.D5: return "5";
                case Keys.D6: return "6";
                case Keys.D7: return "7";
                case Keys.D8: return "8";
                case Keys.D9: return "9";
                // 其它字母和数字
                default:
                    return keyCode.ToString().ToUpper();
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= 0x80;          // WS_EX_TOOLWINDOW：不进 Alt+Tab、不占任务栏
                cp.ExStyle |= 0x08000000;    // WS_EX_NOACTIVATE：纯叠加层，永远不抢前台。
                                             // 否则前台程序一关，Windows 会把前台交给这层全屏透明窗，
                                             // 用户看到的就是"焦点掉到桌面"。
                return cp;
            }
        }

        private void VirtualKeyboardForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (webView.CoreWebView2 == null) return;
            string id = KeyCodeToId(e.KeyCode, e.Modifiers);
            string js = $"highlightKeyAndNeighbors('{id}')";
            webView.Invoke(new Action(() => webView.CoreWebView2?.ExecuteScriptAsync(js)));
        }

        private void VirtualKeyboardForm_KeyUp(object sender, KeyEventArgs e)
        {
            webView.Invoke(new Action(() => { if (webView.CoreWebView2 == null) return;
            string id = KeyCodeToId(e.KeyCode, e.Modifiers);
            string js = $"unhighlightKeyAndNeighbors('{id}')";
            webView.CoreWebView2?.ExecuteScriptAsync(js);}) );
        }

        public void TriggerKey(Keys k, bool up = false)
        {
            // 异步投递到 UI 线程：模拟按键可能从钩子工作线程调用，绝不能在这里同步等 UI，
            // 否则高频按键序列会被拖慢，甚至和 UI 线程上的 Invoke 互相等待。
            try
            {
                var wv = webView;
                if (wv == null || !wv.IsHandleCreated) return;

                string id = KeyCodeToId(k);
                string js = up
                    ? $"unhighlightKeyAndNeighbors('{id}')"
                    : $"highlightKeyAndNeighbors('{id}')";

                wv.BeginInvoke(new Action(() =>
                {
                    try { wv.CoreWebView2?.ExecuteScriptAsync(js); } catch { }
                }));
            }
            catch { }
        }// 在 C# 中调用 JS 的方法
        public void SetInitClean()
        {
            if (webView.CoreWebView2 == null) return;
            string js = $"clean();";
            webView.Invoke(new Action(() => webView.CoreWebView2.ExecuteScriptAsync(js)));
        }

        /// <summary>
        /// 右上角媒体旋钮事件：up=音量+、down=音量-、play=播放/暂停。
        /// 触发旋钮高亮动画，并同步最新系统音量进度。
        /// </summary>
        public void TriggerKnob(string dir)
        {
            try
            {
                var wv = webView;
                if (wv == null || !wv.IsHandleCreated) return;

                float vol = 0f;
                try { vol = keyupMusic4.Common.GetSystemVolume(); } catch { }

                string js = $"knobEvent('{dir}')";
                string jsVol = "setKnobVolume(" +
                    vol.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";

                wv.BeginInvoke(new Action(() =>
                {
                    try { wv.CoreWebView2?.ExecuteScriptAsync(js); } catch { }
                    try { wv.CoreWebView2?.ExecuteScriptAsync(jsVol); } catch { }
                }));
            }
            catch { }
        }

        /// <summary>更新旋钮音量进度（0.0 ~ 1.0）</summary>
        public void SetVolumeKnob(float volume)
        {
            try
            {
                var wv = webView;
                if (wv == null || !wv.IsHandleCreated || wv.CoreWebView2 == null) return;
                string js = "setKnobVolume(" +
                    volume.ToString(System.Globalization.CultureInfo.InvariantCulture) + ")";
                wv.BeginInvoke(new Action(() =>
                {
                    try { wv.CoreWebView2?.ExecuteScriptAsync(js); } catch { }
                }));
            }
            catch { }
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            try { knobTimer?.Stop(); knobTimer?.Dispose(); } catch { }
            base.OnFormClosed(e);
        }
    }
}