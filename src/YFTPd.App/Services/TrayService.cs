using System.Diagnostics;
using System.Runtime.InteropServices;
using YFTPd.Core.Models;

namespace YFTPd.App.Services;

/// <summary>
/// Icono de bandeja nativo (Shell_NotifyIcon). Usa una ventana de mensajes
/// propia para no depender de WinForms ni de un segundo bucle de mensajes.
/// </summary>
public sealed class TrayService : IDisposable
{
    private const uint WmApp = 0x8000;
    private const uint WmTray = WmApp + 1;
    private const uint WmContextMenu = 0x007B;
    private const uint WmRButtonUp = 0x0205;
    private const uint WmLButtonDblClk = 0x0203;
    private const uint WmNull = 0x0000;
    private const uint WmDestroy = 0x0002;

    private const uint NifMessage = 0x00000001;
    private const uint NifIcon = 0x00000002;
    private const uint NifTip = 0x00000004;
    private const uint NifInfo = 0x00000010;
    private const uint NimAdd = 0x00000000;
    private const uint NimModify = 0x00000001;
    private const uint NimDelete = 0x00000002;
    private const uint NiifInfo = 0x00000001;
    private const uint NiifError = 0x00000003;

    private const uint MfString = 0x00000000;
    private const uint MfSeparator = 0x00000800;
    private const uint MfByCommand = 0x00000000;
    private const uint MfEnabled = 0x00000000;
    private const uint MfGrayed = 0x00000001;
    private const uint TpmRightButton = 0x0002;
    private const uint TpmNoNotify = 0x0080;
    private const uint TpmReturnCmd = 0x0100;

    private const uint ImageIcon = 1;
    private const uint LrLoadFromFile = 0x00000010;
    private const uint LrDefaultSize = 0x00000040;
    private static readonly IntPtr HwndMessage = IntPtr.Zero;

    private const uint IdShow = 1;
    private const uint IdStart = 2;
    private const uint IdStop = 3;
    private const uint IdRestart = 4;
    private const uint IdOpenRoot = 5;
    private const uint IdExit = 6;

    private readonly Action _show;
    private readonly Action _exit;
    private readonly Action _openRoot;
    private readonly Func<Task> _start;
    private readonly Func<Task> _stop;
    private readonly Func<Task> _restart;
    private readonly Func<ServerSnapshot> _snapshot;
    private readonly WndProcDelegate _wndProc;

    private IntPtr _hwnd;
    private IntPtr _icon;
    private string? _className;
    private bool _iconAdded;
    private bool _disposed;

    public TrayService(
        Action show,
        Action exit,
        Action openRoot,
        Func<Task> start,
        Func<Task> stop,
        Func<Task> restart,
        Func<ServerSnapshot> snapshot)
    {
        _show = show;
        _exit = exit;
        _openRoot = openRoot;
        _start = start;
        _stop = stop;
        _restart = restart;
        _snapshot = snapshot;
        _wndProc = WindowProc;
    }

    public bool Initialize()
    {
        if (_hwnd != IntPtr.Zero)
        {
            return true;
        }

        var instance = GetModuleHandleW(null);
        _className = "YFTPdTray_" + Environment.ProcessId;

        var windowClass = new WndClassEx
        {
            cbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = instance,
            lpszClassName = _className,
        };

        if (RegisterClassExW(ref windowClass) == 0)
        {
            StartupDiagnostics.Log("No se pudo registrar la ventana de bandeja: " + Marshal.GetLastWin32Error());
            return false;
        }

        _hwnd = CreateWindowExW(
            0,
            _className,
            "YFTPd",
            0,
            0,
            0,
            0,
            0,
            HwndMessage,
            IntPtr.Zero,
            instance,
            IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
        {
            StartupDiagnostics.Log("No se pudo crear la ventana de bandeja: " + Marshal.GetLastWin32Error());
            UnregisterClassW(_className, instance);
            _className = null;
            return false;
        }

        var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
        _icon = File.Exists(iconPath)
            ? LoadImageW(IntPtr.Zero, iconPath, ImageIcon, 16, 16, LrLoadFromFile)
            : IntPtr.Zero;

        if (_icon == IntPtr.Zero)
        {
            _icon = LoadIconW(IntPtr.Zero, new IntPtr(32512));
        }

        var data = CreateData();
        data.uFlags = NifMessage | NifIcon | NifTip;
        data.uCallbackMessage = WmTray;
        data.hIcon = _icon;
        data.szTip = "YFTPd — FTP y SFTP";

        _iconAdded = ShellNotifyIconW(NimAdd, ref data);
        if (!_iconAdded)
        {
            YFTPd.App.StartupDiagnostics.Log("Shell_NotifyIcon falló: " + Marshal.GetLastWin32Error());
            return false;
        }

        YFTPd.App.StartupDiagnostics.Log("Bandeja: icono creado.");
        return true;
    }

    public void ShowBalloon(string title, string message, bool error = false)
    {
        if (_disposed || !_iconAdded)
        {
            return;
        }

        var data = CreateData();
        data.uFlags = NifInfo;
        data.szInfoTitle = title;
        data.szInfo = message;
        data.dwInfoFlags = error ? NiifError : NiifInfo;
        data.uTimeoutOrVersion = 4000;
        ShellNotifyIconW(NimModify, ref data);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        if (_iconAdded)
        {
            var data = CreateData();
            ShellNotifyIconW(NimDelete, ref data);
            _iconAdded = false;
        }

        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        if (_className is not null)
        {
            UnregisterClassW(_className, GetModuleHandleW(null));
            _className = null;
        }

        if (_icon != IntPtr.Zero)
        {
            DestroyIcon(_icon);
            _icon = IntPtr.Zero;
        }
    }

    private NotifyIconData CreateData()
    {
        return new NotifyIconData
        {
            cbSize = (uint)Marshal.SizeOf<NotifyIconData>(),
            hWnd = _hwnd,
            uID = 1,
            szTip = string.Empty,
            szInfo = string.Empty,
            szInfoTitle = string.Empty,
        };
    }

    private IntPtr WindowProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WmTray)
        {
            var mouseMessage = (uint)lParam.ToInt64() & 0xFFFF;
            if (mouseMessage is WmRButtonUp or WmContextMenu)
            {
                ShowMenu();
                return IntPtr.Zero;
            }

            if (mouseMessage == WmLButtonDblClk)
            {
                _show();
                return IntPtr.Zero;
            }
        }

        if (msg == WmDestroy)
        {
            return IntPtr.Zero;
        }

        return DefWindowProcW(hWnd, msg, wParam, lParam);
    }

    private void ShowMenu()
    {
        var snapshot = _snapshot();
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero)
        {
            return;
        }

        AppendMenuW(menu, MfString, (UIntPtr)IdShow, Translate("Abrir YFTPd"));
        AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);

        AppendMenuW(menu, MfString, (UIntPtr)IdStart, Translate("Iniciar servidores"));
        AppendMenuW(menu, MfString, (UIntPtr)IdStop, Translate("Detener servidores"));
        AppendMenuW(menu, MfString, (UIntPtr)IdRestart, Translate("Reiniciar servidores"));
        EnableMenuItem(menu, IdStart, MfByCommand | (snapshot.AnyRunning ? MfGrayed : MfEnabled));
        EnableMenuItem(menu, IdStop, MfByCommand | (snapshot.AnyRunning ? MfEnabled : MfGrayed));
        EnableMenuItem(menu, IdRestart, MfByCommand | (snapshot.AnyRunning ? MfEnabled : MfGrayed));

        AppendMenuW(menu, MfString, (UIntPtr)IdOpenRoot, Translate("Abrir carpeta raíz"));
        AppendMenuW(menu, MfSeparator, UIntPtr.Zero, null);
        AppendMenuW(menu, MfString, (UIntPtr)IdExit, Translate("Salir"));

        GetCursorPos(out var point);
        SetForegroundWindow(_hwnd);
        var command = TrackPopupMenu(
            menu,
            TpmReturnCmd | TpmRightButton | TpmNoNotify,
            point.X,
            point.Y,
            0,
            _hwnd,
            IntPtr.Zero);
        PostMessageW(_hwnd, WmNull, IntPtr.Zero, IntPtr.Zero);
        DestroyMenu(menu);

        switch ((uint)command)
        {
            case IdShow:
                _show();
                break;
            case IdStart:
                _ = InvokeAsync(_start, "Servidores iniciados", "Los servidores están en marcha.");
                break;
            case IdStop:
                _ = InvokeAsync(_stop, "Servidores detenidos", "Los servidores se han detenido.");
                break;
            case IdRestart:
                _ = InvokeAsync(_restart, "Servidores reiniciados", "Los cambios se han aplicado.");
                break;
            case IdOpenRoot:
                _openRoot();
                break;
            case IdExit:
                _exit();
                break;
        }
    }

    private async Task InvokeAsync(Func<Task> action, string successTitle, string successMessage)
    {
        try
        {
            await action();
            ShowBalloon(Translate(successTitle), Translate(successMessage));
        }
        catch (Exception ex)
        {
            ShowBalloon(Translate("YFTPd"), ex.Message, error: true);
        }
    }

    private static string Translate(string text)
    {
        return App.Instance.Localization.Translate(text);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NotifyIconData
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szTip;

        public uint dwState;
        public uint dwStateMask;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)]
        public string szInfo;

        public uint uTimeoutOrVersion;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string szInfoTitle;

        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WndClassEx
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("shell32.dll", EntryPoint = "Shell_NotifyIconW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool ShellNotifyIconW(uint message, ref NotifyIconData data);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern ushort RegisterClassExW(ref WndClassEx windowClass);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        uint exStyle,
        string className,
        string windowName,
        uint style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr param);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool UnregisterClassW(string className, IntPtr instance);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandleW(string? moduleName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImageW(IntPtr instance, string name, uint type, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr iconName);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool AppendMenuW(IntPtr menu, uint flags, UIntPtr itemId, string? text);

    [DllImport("user32.dll")]
    private static extern bool EnableMenuItem(IntPtr menu, uint itemId, uint enableFlags);

    [DllImport("user32.dll")]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll")]
    private static extern int TrackPopupMenu(
        IntPtr menu,
        uint flags,
        int x,
        int y,
        int reserved,
        IntPtr owner,
        IntPtr rect);

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out Point point);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
}
