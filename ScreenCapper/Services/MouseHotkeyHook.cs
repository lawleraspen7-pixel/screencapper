using System.Runtime.InteropServices;
using ScreenCapper.Models;

namespace ScreenCapper.Services;

public sealed class MouseHotkeyHook : IDisposable
{
    private const int WhMouseLl = 14;
    private const int WmMButtonDown = 0x0207;
    private const int WmMButtonUp = 0x0208;
    private const int WmXButtonDown = 0x020B;
    private const int WmXButtonUp = 0x020C;
    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    private readonly LowLevelMouseProc _callback;
    private IntPtr _hookHandle = IntPtr.Zero;

    public MouseHotkeyHook()
    {
        _callback = HookProc;
    }

    public event Action<MouseHotkeyButton, uint>? HotkeyPressed;

    public void Start()
    {
        if (_hookHandle != IntPtr.Zero)
        {
            return;
        }

        _hookHandle = SetWindowsHookEx(WhMouseLl, _callback, IntPtr.Zero, 0);
    }

    public void Stop()
    {
        if (_hookHandle == IntPtr.Zero)
        {
            return;
        }

        UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }

    private IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var message = wParam.ToInt32();
            var button = message switch
            {
                WmMButtonDown => MouseHotkeyButton.Middle,
                WmMButtonUp => MouseHotkeyButton.Middle,
                WmXButtonDown => GetXButton(lParam),
                WmXButtonUp => GetXButton(lParam),
                _ => MouseHotkeyButton.None
            };

            if (button != MouseHotkeyButton.None)
            {
                HotkeyPressed?.Invoke(button, GetCurrentModifiers());
            }
        }

        return CallNextHookEx(_hookHandle, code, wParam, lParam);
    }

    private static MouseHotkeyButton GetXButton(IntPtr lParam)
    {
        var hookStruct = Marshal.PtrToStructure<MsllHookStruct>(lParam);
        var buttonData = (hookStruct.mouseData >> 16) & 0xffff;
        return buttonData switch
        {
            1 => MouseHotkeyButton.XButton1,
            2 => MouseHotkeyButton.XButton2,
            _ => MouseHotkeyButton.None
        };
    }

    private static uint GetCurrentModifiers()
    {
        var modifiers = GlobalHotkeyModifiers.None;

        if (IsKeyDown(VkControl))
        {
            modifiers |= GlobalHotkeyModifiers.Control;
        }

        if (IsKeyDown(VkShift))
        {
            modifiers |= GlobalHotkeyModifiers.Shift;
        }

        if (IsKeyDown(VkMenu))
        {
            modifiers |= GlobalHotkeyModifiers.Alt;
        }

        if (IsKeyDown(VkLWin) || IsKeyDown(VkRWin))
        {
            modifiers |= GlobalHotkeyModifiers.Windows;
        }

        return (uint)modifiers;
    }

    private static bool IsKeyDown(int virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    private delegate IntPtr LowLevelMouseProc(int code, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MsllHookStruct
    {
        public PointStruct pt;
        public int mouseData;
        public int flags;
        public int time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hmod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
