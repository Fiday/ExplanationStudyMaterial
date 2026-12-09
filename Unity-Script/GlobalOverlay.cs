using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class GlobalOverlay : MonoBehaviour
{
    const int GWL_EXSTYLE = -20;
    const uint WS_EX_LAYERED     = 0x00080000;
    const uint WS_EX_TRANSPARENT = 0x00000020;
    const uint WS_EX_TOOLWINDOW  = 0x00000080;

    const uint LWA_COLORKEY = 0x1;
    const uint LWA_ALPHA    = 0x2;

    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
    const uint SWP_NOSIZE=0x0001, SWP_NOMOVE=0x0002, SWP_NOACTIVATE=0x0010, SWP_SHOWWINDOW=0x0040;

    [DllImport("user32.dll", SetLastError=true)]
    static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint="SetWindowLong", SetLastError=true)]
    static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll", EntryPoint="SetWindowLongPtr", SetLastError=true)]
    static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong)
        => IntPtr.Size == 8
           ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
           : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));

    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);

    [DllImport("user32.dll", SetLastError=true)]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int X, int Y, int cx, int cy, uint uFlags);

    IntPtr _hWnd = IntPtr.Zero;

    [Header("Options")]
    public bool topMost = true;
    public bool clickThroughEverywhere = true;
    public Color32 chromaKey = new Color32(255,0,255,255);

    void Awake()
    {
        // keep running even when unfocused
        Application.runInBackground = true;

        // ensure EXACT magenta and no pipeline surprises
        var cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color32(255,0,255,255);
            cam.allowHDR = false;
        }
        QualitySettings.antiAliasing = 0;
    }

    void Start()
    {
#if UNITY_EDITOR
        Debug.LogWarning("Build and run a Windows player; colorkey won’t apply in the Editor window.");
#endif
        // Robust: get our real window handle from the process
        try
        {
            _hWnd = Process.GetCurrentProcess().MainWindowHandle;
        }
        catch (Exception e)
        {
            Debug.LogError("Failed to get MainWindowHandle: " + e);
        }

        if (_hWnd == IntPtr.Zero)
        {
            Debug.LogError("GlobalOverlay: window handle is 0. Are you running a Windows build?");
            return;
        }

        // Apply extended styles
        int ex = GetWindowLong(_hWnd, GWL_EXSTYLE);
        ex |= (int)WS_EX_LAYERED | (int)WS_EX_TOOLWINDOW;
        if (clickThroughEverywhere) ex |= (int)WS_EX_TRANSPARENT;

        var prev = SetWindowLongPtr(_hWnd, GWL_EXSTYLE, new IntPtr(ex));
        if (prev == IntPtr.Zero && Marshal.GetLastWin32Error() != 0)
            Debug.LogError("SetWindowLongPtr failed: " + Marshal.GetLastWin32Error());

        // COLORREF is 0x00BBGGRR (low byte = R). This packs to RGB(r,g,b).
        uint crKey = (uint)(chromaKey.r | (chromaKey.g << 8) | (chromaKey.b << 16));
        if (!SetLayeredWindowAttributes(_hWnd, crKey, 255, LWA_COLORKEY))
        {
            Debug.LogError("SetLayeredWindowAttributes failed: " + Marshal.GetLastWin32Error());
        }

        if (topMost)
        {
            if (!SetWindowPos(_hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW))
                Debug.LogError("SetWindowPos(topmost) failed: " + Marshal.GetLastWin32Error());
        }
    }
}
