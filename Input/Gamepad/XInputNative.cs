using System.Runtime.InteropServices;

namespace keyupMusic4
{
    /// <summary>
    /// XInput 的极简只读封装：按 xinput1_4 → xinput1_3 → xinput9_1_0 顺序探测可用 DLL，
    /// 只调用 XInputGetState 读状态，不改系统设置、不占用独占模式。
    /// 手柄需要工作在 Xbox / XInput 模式（飞智等手柄在 PC 上一般默认就是这个模式）。
    /// </summary>
    internal static class XInputNative
    {
        // 按键位（与 XINPUT_GAMEPAD.wButtons 对应）
        internal const ushort BUTTON_DPAD_UP = 0x0001;
        internal const ushort BUTTON_DPAD_DOWN = 0x0002;
        internal const ushort BUTTON_DPAD_LEFT = 0x0004;
        internal const ushort BUTTON_DPAD_RIGHT = 0x0008;
        internal const ushort BUTTON_START = 0x0010;
        internal const ushort BUTTON_BACK = 0x0020;
        internal const ushort BUTTON_LEFT_THUMB = 0x0040;
        internal const ushort BUTTON_RIGHT_THUMB = 0x0080;
        internal const ushort BUTTON_LB = 0x0100;
        internal const ushort BUTTON_RB = 0x0200;
        internal const ushort BUTTON_A = 0x1000;
        internal const ushort BUTTON_B = 0x2000;
        internal const ushort BUTTON_X = 0x4000;
        internal const ushort BUTTON_Y = 0x8000;

        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        private delegate int GetStateProc(uint dwUserIndex, out XINPUT_STATE pState);

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState14(uint dwUserIndex, out XINPUT_STATE pState);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState13(uint dwUserIndex, out XINPUT_STATE pState);

        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        private static extern int XInputGetState910(uint dwUserIndex, out XINPUT_STATE pState);

        private static GetStateProc _getState;
        private static sbyte _probe; // 0 = 未探测，1 = 可用，-1 = 不可用

        private static bool EnsureLoaded()
        {
            if (_probe != 0) return _probe > 0;

            foreach (var candidate in new GetStateProc[] { XInputGetState14, XInputGetState13, XInputGetState910 })
            {
                try
                {
                    XINPUT_STATE probe;
                    candidate(0, out probe); // 不抛异常就说明这个 DLL 能加载、入口点存在
                    _getState = candidate;
                    _probe = 1;
                    return true;
                }
                catch (DllNotFoundException) { }
                catch (EntryPointNotFoundException) { }
                catch (BadImageFormatException) { }
            }

            _probe = -1;
            return false;
        }

        internal static bool TryGetState(uint index, out XINPUT_STATE state)
        {
            state = default;
            if (!EnsureLoaded()) return false;
            try { return _getState(index, out state) == 0; } // ERROR_SUCCESS
            catch { return false; }
        }

        /// <summary>0~3 号槽位里是否有任一已连接手柄。</summary>
        internal static bool AnyConnected()
        {
            for (uint i = 0; i < 4; i++)
            {
                XINPUT_STATE state;
                if (TryGetState(i, out state)) return true;
            }
            return false;
        }
    }
}
