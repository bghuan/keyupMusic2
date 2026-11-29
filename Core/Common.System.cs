using Microsoft.Win32;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using static keyupMusic4.Native;
using Point = System.Drawing.Point;
using RECT = keyupMusic4.Native.RECT;
namespace keyupMusic4
{
    public partial class Common
    {
        public static bool ProcessRun(string str, string arg = "", bool waitForExit = false)
        {
            Process process = null;
            try
            {
                if (!(str.Contains(".") || str.Contains("exe")))
                    str = ProcessMap.Where(o => o.Value.name == str).First().Value.path;

                ProcessStartInfo startInfo = new ProcessStartInfo(str)
                {
                    UseShellExecute = true,
                    Verb = "open" // 请求管理员权限
                };

                if (!string.IsNullOrEmpty(arg))
                    startInfo.Arguments = arg;

                process = Process.Start(startInfo);

                if (process != null && waitForExit)
                {
                    process.WaitForExit(); // 等待进程退出
                    return process.ExitCode == 0; // 返回进程退出状态
                }

                return true; // 不等待时默认返回成功
            }
            catch (Exception ex)
            {
                Console2.WriteLine($"启动进程时出错: {ex.Message}");
                return false;
            }
            finally
            {
                // 释放资源
                process?.Dispose();
            }
        }

        public static bool IsAdministrator()
        {
            WindowsIdentity identity = WindowsIdentity.GetCurrent();
            WindowsPrincipal principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }

        public static void LossScale()
        {

            if (!ExistProcess(LosslessScaling))
            {
                ProcessRun(LosslessScalingexe);
                play_sound_bongocat(D9);
            }


            press([Keys.LControlKey, Keys.F2]);

        }
        // 让系统真正进入睡眠（本机支持 S3）
        [DllImport("powrprof.dll", SetLastError = true)]
        private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        // 原来这里是空实现（被 return 截断后一直没恢复），长按 F9 只会收起界面、并不会让系统睡眠。
        // hibernate=false 走睡眠；forceCritical=false 才不会因为“休眠已开启”而变成休眠。
        public static void system_hard_sleep()
        {
            try
            {
                Log.log("system_hard_sleep: SetSuspendState(hibernate=false)");
                var start = DateTime.Now;
                bool ok = SetSuspendState(false, false, false);
                int elapsed = (int)(DateTime.Now - start).TotalMilliseconds;

                if (!ok)
                {
                    int err = Marshal.GetLastWin32Error();
                    Log.log("system_hard_sleep: SetSuspendState 返回失败 err=" + err);
                    // 退路：策略/权限挡住时交给 powercfg 自己睡
                    Process.Start(new ProcessStartInfo("rundll32.exe", "powrprof.dll,SetSuspendState 0,0,0")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                }
                else if (elapsed < 300)
                {
                    // 瞬间返回说明根本没睡下去：多半有程序在阻止睡眠（powercfg /requests 可查）
                    Log.log("system_hard_sleep: 调用 " + elapsed + "ms 就返回了，系统没有真的进入睡眠");
                }
                else
                {
                    // 这行是醒来之后才写进去的，日志里出现它就代表真的睡过一次
                    Log.log("system_hard_sleep: 已从睡眠恢复（睡眠时长 " + elapsed + "ms）");
                }
            }
            catch (Exception ex)
            {
                Log.log("system_hard_sleep 异常: " + ex.Message);
            }
        }


        public static void changeClash()
        {
            press([Keys.LControlKey, Keys.F1]);
            bool isProxyOn = Common.IsClashVergeSystemProxyOn().GetAwaiter().GetResult();
            Keys keys = isProxyOn ? Keys.D0 : D1;
            play_sound_bongocat(keys);
            if (iswinopen)
                press(LWin);
        }

        public static bool IsAnyMusicPlayerRunning()
        {
            // 可根据实际需求添加更多音乐软件进程名
            string[] musicProcesses = { "cloudmusic", "QQMusic", "KuGou", "酷我音乐" };
            foreach (var proc in System.Diagnostics.Process.GetProcesses())
            {
                foreach (var name in musicProcesses)
                {
                    if (proc.ProcessName.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0)
                        return true;
                }
            }
            return false;
        }

        // 启动网易云音乐
        public static void StartNeteaseCloudMusic()
        {
            ProcessRun(cloudmusicexe);
        }
        public static void record_screen()
        {
            press([LControlKey, LMenu, S]);
        }

        public static void HideSomething()
        {
            //SetDesktopToBlack();
            HideProcess(PowerToysCropAndLock);
            HideProcess(chrome);
        }
    }
}
