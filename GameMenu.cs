using System.Drawing;
using System.Runtime.InteropServices;

/*  [更新记录]
 *    版本 0.01 : 2026/12/19 : 初始创建
*/

/*
 * 版本：2019 年 10 月、2019 年 11 月。CBWIN_PRECB1.2.0
 * 已测试：265662_265694
 */

public sealed partial class GameMenu : IDisposable
{
    public enum Mode { Auto = -1, Hidden = 0, Pinned = 1 }
    public Mode State { get; private set; } = Mode.Pinned;
    public bool Visible => GetMenu(hwnd) == bar;
    public nint MenuHandle => bar;
    readonly nint hwnd, bar;
    bool fromCaption, tracking, disposed, rightDown, keepOpen;
    const int Toggle = 4100, FirstMode = 4110;
    const uint Right = 0x4000, Popup = 0x10;

    readonly nint system, systemModes;

    public GameMenu(nint window, ClientBuild client = null)
    {
        hwnd = window;
        this.client = client;
        if (GetMenu(hwnd) != 0) throw new InvalidOperationException("Window already has a menu.");
        bar = CreateMenu();
        Require(bar != 0);
        try
        {
            Populate();
            system = GetSystemMenu(hwnd, false);
            if (system != 0)
            {
                systemModes = Modes();
                Add(system, Popup, systemModes, "Menu bar");
            }
            SetMode(State);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    int SystemIndex()
    {
        for (int i = GetMenuItemCount(system) - 1; i >= 0; i--)
            if (GetSubMenu(system, i) == systemModes) return i;
        return -1;
    }

    string ModeLabel(int i) => i switch
    {
        0 => T("Always show", "始终显示"),
        1 => T("Always hide", "始终隐藏"),
        _ => T("Auto-hide", "自动隐藏")
    };

    nint Modes()
    {
        var list = NewPopup();
        try
        {
            for (int i = 0; i < 3; i++)
                Add(list, i == 1-(int)State ? 8u : 0u, FirstMode+i, ModeLabel(i));
            return list;
        }
        catch
        {
            DestroyMenu(list);
            throw;
        }
    }
    public void SetMode(Mode mode)
    {
        State = mode;
        fromCaption = false;
        Require(ModifyMenu(bar, Toggle, Right, Toggle, mode == Mode.Pinned ? "x" : "+"));
        RefreshChecks();
        Show(mode == Mode.Pinned);
    }

    void Show(bool visible)
    {
        if (Visible != visible && !SetMenu(hwnd, visible ? bar : 0))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        DrawMenuBar(hwnd);
    }

    void ToggleMode() => SetMode(State == Mode.Pinned ? Mode.Auto : Mode.Pinned);

    public bool Handle(int message, nint wParam, nint lParam)
    {
        int hit = (int)wParam;
        int id = hit & 65535;
        switch (message)
        {
            case 0x116: RefreshChecks(); break; // WM_INITMENU
            case 0x111: // 处理菜单命令
                if (lParam != 0 || hit != id) break;
                if (id == Toggle) { ToggleMode(); return true; }
                return Execute((Command)id);
            case 0x112: // 处理系统菜单命令
                if (id >= FirstMode && id <= FirstMode+2)
                { SetMode((Mode)(1-(id-FirstMode))); return true; }
                break;
            case 0xA7 when hit == 2: // 在标题栏按下鼠标中键
                ToggleMode(); return true;
            case 0xA4: rightDown = hit == 5; return rightDown;
            case 0xA5 when hit == 5 && rightDown: // 在菜单栏松开鼠标右键
                rightDown = false;
                if (!GetCursorPos(out var p)) break;
                var list = Modes();
                int choice = TrackPopupMenu(list, 0x102, p.X, p.Y, 0, hwnd, 0);
                DestroyMenu(list);
                if (choice != 0) SetMode((Mode)(1-(choice-FirstMode)));
                return true;
            case 0x11F when Visible && lParam == 0: keepOpen = true; break;
            case 0x211: keepOpen = false; tracking = true; break; // 进入菜单消息循环
            case 0x212: tracking = false; if (!keepOpen) Dismiss(); break;
            case 0xA0 when State == Mode.Auto: // 鼠标在窗口非客户区内移动
                var watch = new MouseTrack { size = Marshal.SizeOf<MouseTrack>(), flags = 0x12, window = hwnd };
                TrackMouseEvent(ref watch);
                fromCaption = hit is 2 or 3;
                if (hit != 5) Dismiss();
                break;
            case 0x200 when State == Mode.Auto && Visible:
            case 0x2A2 when State == Mode.Auto: // 鼠标离开窗口非客户区
            case 0x2A3 when State == Mode.Auto:
                if (GetCursorPos(out var position)) CheckLeave(position);
                break;
        }
        return false;
    }

    void CheckLeave(Point cursor)
    {
        bool caption = fromCaption;
        fromCaption = false;
        if (Visible)
        {
            int packed = (cursor.X & 65535) | (cursor.Y << 16);
            if (SendMessage(hwnd, 0x84, 0, packed) != 5) Dismiss();
        }
        else if (caption && GetClientRect(hwnd, out var rect))
        {
            ScreenToClient(hwnd, ref cursor);
            if (cursor.X >= 0 && cursor.X < rect.right && cursor.Y >= 0 &&
                cursor.Y < GetSystemMetricsForDpi(15, GetDpiForWindow(hwnd)))
                Show(true);
        }
    }

    void Dismiss() { if (!tracking && State == Mode.Auto && Visible) Show(false); }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        if (Visible) SetMenu(hwnd, 0);
        DestroyMenu(bar);
        if (systemModes != 0)
        {
            int index = SystemIndex();
            if (index >= 0) DeleteMenu(system, (uint)index, 0x400);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    struct MouseTrack { public int size, flags; public nint window; public int time; }
    [DllImport(U)] static extern bool TrackMouseEvent(ref MouseTrack data);
    [StructLayout(LayoutKind.Sequential)]
    struct Rect { public int left, top, right, bottom; }
    [DllImport(U)] static extern bool GetClientRect(nint window, out Rect rect);
    [DllImport(U)] static extern bool ScreenToClient(nint window, ref Point point);
    [DllImport(U)] static extern nint SendMessage(nint window,int msg,nint w,nint l);
    [DllImport(U)] static extern bool GetCursorPos(out Point point);
    const string U = "user32.dll";
    [DllImport(U,SetLastError=true)] static extern nint CreateMenu();
    [DllImport(U,SetLastError=true)] static extern nint CreatePopupMenu();
    [DllImport(U)] static extern nint GetMenu(nint window);
    [DllImport(U)] static extern nint GetSystemMenu(nint window, bool reset);
    [DllImport(U, SetLastError=true)] static extern bool SetMenu(nint window,nint menu);
    [DllImport(U)] static extern bool DrawMenuBar(nint window);
    [DllImport(U)] static extern bool DestroyMenu(nint menu);
    [DllImport(U,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool AppendMenu(nint menu,uint flags,nint id,string caption);
    [DllImport(U,SetLastError=true,CharSet=CharSet.Unicode)] static extern bool ModifyMenu(nint menu,uint item,uint flags,nint id,string caption);
    [DllImport(U)] static extern int TrackPopupMenu(nint menu,uint flags,int x,int y,int reserved,nint window,nint rect);
    [DllImport(U)] static extern int GetSystemMetricsForDpi(int index,uint dpi);
    [DllImport(U)] static extern uint GetDpiForWindow(nint window);
}
