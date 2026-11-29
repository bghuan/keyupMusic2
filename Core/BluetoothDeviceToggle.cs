using System;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;

namespace keyupMusic4
{
    /// <summary>
    /// 通过 Windows 设置页（ms-settings:bluetooth）的 UI 自动化，对指定蓝牙设备执行"断开连接/连接"。
    ///
    /// 说明：Windows 没有公开 API 能断开经典蓝牙（A2DP）设备——
    /// bthprops.cpl 的 BluetoothGetDeviceInfo/BluetoothSetServiceState 在本机一律返回 1306，
    /// pnputil /disable-device 报"该操作系统产品不支持此命令"，CM_Disable_DevNode 返回 23。
    /// 设置页的设备卡片上有真正的"断开连接"/"连接"按钮（InvokePattern），只能从这里点了。
    /// </summary>
    public static class BluetoothDeviceToggle
    {
        private const string SettingsWindowClass = "ApplicationFrameWindow";
        private const string SettingsWindowName = "设置";
        private const string SettingsProcessName = "SystemSettings";
        private const string DisconnectText = "断开连接";
        private const string ConnectText = "连接";

        /// <summary>
        /// 对名字含 keyword 的蓝牙设备切换连接状态。
        /// 返回 "已断开" / "已连接" / "未找到设备" / "设置页未就绪"。
        /// </summary>
        public static string Run(string keyword)
        {
            try
            {
                bool openedHere = false;
                AutomationElement window = null;
                AutomationElement card = null;

                // 阶段1：设置页已开着，就直接等卡片（断开/连接后页面会重建卡片，这里自愈）
                for (int i = 0; i < 8; i++)
                {
                    window = FindSettingsWindowSafe();
                    if (window != null) card = FindDeviceCardSafe(window, keyword);
                    if (card != null) break;
                    Thread.Sleep(250);
                }

                // 阶段2：还没有，说明没停在蓝牙页或没打开，导航过去再等（最多 12 秒）
                if (card == null)
                {
                    openedHere = window == null;
                    Process.Start(new ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true });

                    for (int i = 0; i < 48; i++)
                    {
                        Thread.Sleep(250);
                        window = FindSettingsWindowSafe() ?? window;
                        if (window != null) card = FindDeviceCardSafe(window, keyword);
                        if (card != null) break;
                    }
                }

                if (card == null) return window == null ? "设置页未就绪" : "未找到设备";

                AutomationElement disconnectBtn = FindButton(card, DisconnectText);
                AutomationElement connectBtn = FindButton(card, ConnectText);

                string result;
                if (disconnectBtn != null)
                {
                    Invoke(disconnectBtn);
                    result = "已断开";
                }
                else if (connectBtn != null)
                {
                    Invoke(connectBtn);
                    result = "已连接";
                }
                else
                {
                    result = "未找到连接按钮";
                }

                Thread.Sleep(1200);
                if (openedHere) TryClose(window);
                return result;
            }
            catch (Exception)
            {
                return "设置页未就绪";
            }
        }

        private static AutomationElement FindSettingsWindowSafe()
        {
            try { return FindSettingsWindow(); }
            catch (Exception) { return null; }
        }

        private static AutomationElement FindDeviceCardSafe(AutomationElement window, string keyword)
        {
            try { return FindDeviceCard(window, keyword); }
            catch (Exception) { return null; }
        }

        private static AutomationElement FindSettingsWindow()
        {
            var condition = new PropertyCondition(AutomationElement.ClassNameProperty, SettingsWindowClass);
            var windows = AutomationElement.RootElement.FindAll(TreeScope.Children, condition);

            foreach (AutomationElement candidate in windows)
            {
                try
                {
                    // 设置页的标题会随子页变化（"设置"→"蓝牙和其他设备"），不能只靠名称
                    string name = candidate.Current.Name ?? string.Empty;
                    if (name.Contains(SettingsWindowName)) return candidate;

                    int pid = candidate.Current.ProcessId;
                    using (var process = Process.GetProcessById(pid))
                    {
                        if (string.Equals(process.ProcessName, SettingsProcessName, StringComparison.OrdinalIgnoreCase))
                            return candidate;
                    }
                }
                catch (Exception) { }
            }
            return null;
        }

        private static AutomationElement FindDeviceCard(AutomationElement window, string keyword)
        {
            var groups = window.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Group));

            foreach (AutomationElement group in groups)
            {
                string name = SafeName(group);
                if (!string.IsNullOrEmpty(name) && name.Contains(keyword)) return group;
            }
            return null;
        }

        private static AutomationElement FindButton(AutomationElement scope, string buttonName)
        {
            var buttons = scope.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));

            foreach (AutomationElement button in buttons)
            {
                string name = SafeName(button);
                if (string.Equals(name, buttonName, StringComparison.Ordinal)) return button;
            }
            return null;
        }

        private static string SafeName(AutomationElement element)
        {
            try { return element.Current.Name ?? string.Empty; }
            catch (Exception) { return string.Empty; }
        }

        private static void Invoke(AutomationElement button)
        {
            var pattern = (InvokePattern)button.GetCurrentPattern(InvokePattern.Pattern);
            pattern.Invoke();
        }

        private static void TryClose(AutomationElement window)
        {
            try
            {
                var pattern = (WindowPattern)window.GetCurrentPattern(WindowPattern.Pattern);
                pattern.Close();
            }
            catch (Exception) { }
        }
    }
}
