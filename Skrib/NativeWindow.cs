using System;
using System.Runtime.InteropServices;

namespace Skrib;

/// <summary>
/// The one window query AppWindow does not expose: the normal (restore) bounds. AppWindow.Size
/// reports the maximized size while the window is maximized, so saving it would remember a
/// window that fills the screen as its restorable size.
/// </summary>
internal static class NativeWindow
{
    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Placement
    {
        public int Length;
        public int Flags;
        public int ShowCmd;

        public Point MinPosition;
        public Point MaxPosition;
        public Rect NormalPosition;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowPlacement(IntPtr hWnd, ref Placement placement);

    /// <summary>
    /// Placement of the window, with its normal bounds. False when the call fails (the window
    /// is gone), so the caller keeps what it already has.
    /// </summary>
    public static bool TryGetPlacement(IntPtr hWnd, out Placement placement)
    {
        placement = new Placement { Length = Marshal.SizeOf<Placement>() };
        return hWnd != IntPtr.Zero && GetWindowPlacement(hWnd, ref placement);
    }
}
