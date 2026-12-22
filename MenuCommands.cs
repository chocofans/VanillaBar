using System.ComponentModel;
using System.Runtime.InteropServices;

public sealed partial class GameMenu
{
    enum Command
    {
        Close = 4200, Topmost, Minimize, Maximize, Restore, English, Chinese,
        Pin, Hide, Auto, Instructions, About, Diagnostics
    }

    static readonly (string en, string zh, (Command id, string en, string zh)[] items)[] Groups =
    [
        ("File", "文件", [(Command.Close, "Close window", "关闭窗口")]),
        ("Display", "显示", [
            (Command.Topmost, "Always on top", "窗口置顶"),
            (Command.Minimize, "Minimize", "最小化"),
            (Command.Maximize, "Maximize", "最大化"),
            (Command.Restore, "Restore", "还原")]),
        ("Text Language", "菜单语言", [
            (Command.English, "English", "English"), (Command.Chinese, "简体中文", "简体中文")]),
        ("Controls", "控制", [
            (Command.Pin, "Always show menu", "始终显示菜单栏"),
            (Command.Hide, "Always hide menu", "始终隐藏菜单栏"),
            (Command.Auto, "Auto-hide menu", "自动隐藏菜单栏")]),
        ("Help", "帮助", [
            (Command.Instructions, "How to use", "操作说明"), (Command.About, "About VanillaBar", "关于 VanillaBar")]),
        ("Debug", "调试", [(Command.Diagnostics, "Window and client info", "窗口与客户端信息")])
    ];

    readonly ClientBuild client;
    bool chinese;
    bool Topmost => (GetWindowLongW(hwnd, -20) & 8) != 0;
    string T(string en, string zh) => chinese ? zh : en;

    static void Require(bool success)
    {
        if (!success) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    static void Add(nint parent, uint flags, nint id, string text)
    {
        if (AppendMenu(parent, flags, id, text)) return;
        var error = new Win32Exception(Marshal.GetLastWin32Error());
        if ((flags & Popup) != 0) DestroyMenu(id);
        throw error;
    }

    static nint NewPopup()
    {
        var popup = CreatePopupMenu();
        Require(popup != 0);
        return popup;
    }

    void Populate()
    {
        foreach (var group in Groups)
        {
            var popup = NewPopup();
            Add(bar, Popup, popup, T(group.en, group.zh));
            foreach (var item in group.items)
                Add(popup, 0, (int)item.id, T(item.en, item.zh));
        }
        Add(bar, Right, Toggle, "x");
        RefreshChecks();
    }

    void RefreshChecks()
    {
        void Mark(Command command, bool value) => CheckMenuItem(bar, (uint)command, value ? 8u : 0);
        Mark(Command.Topmost, Topmost);
        Mark(Command.English, !chinese);
        Mark(Command.Chinese, chinese);
        Mark(Command.Pin, State == Mode.Pinned);
        Mark(Command.Hide, State == Mode.Hidden);
        Mark(Command.Auto, State == Mode.Auto);
        if (systemModes != 0)
            for (int i = 0; i < 3; i++)
                CheckMenuItem(systemModes, (uint)(FirstMode+i), i == 1-(int)State ? 8u : 0);
    }

    void SetLanguage(bool zh)
    {
        if (chinese == zh) return;
        chinese = zh;
        for (int i = 0; i < Groups.Length; i++)
        {
            var group = Groups[i];
            Rename(bar, i, T(group.en, group.zh));
            var popup = GetSubMenu(bar, i);
            for (int j = 0; j < group.items.Length; j++)
                Rename(popup, j, T(group.items[j].en, group.items[j].zh));
        }
        if (systemModes != 0)
        {
            int index = SystemIndex();
            if (index >= 0)
            {
                Rename(system, index, T("Menu bar", "菜单栏"));
                for (int i = 0; i < 3; i++) Rename(systemModes, i, ModeLabel(i));
            }
        }
        RefreshChecks();
        DrawMenuBar(hwnd);
    }

    static void Rename(nint menu, int position, string label)
    {
        var info = new MenuItemInfo { size = (uint)Marshal.SizeOf<MenuItemInfo>(), mask = 0x40, text = label };
        Require(SetMenuItemInfoW(menu, (uint)position, true, ref info));
    }

    bool Execute(Command command)
    {
        switch (command)
        {
            case Command.Close: Require(PostMessageW(hwnd, 0x10, 0, 0)); break;
            case Command.Minimize: ShowWindow(hwnd, 6); break;
            case Command.Maximize: ShowWindow(hwnd, 3); break;
            case Command.Restore: ShowWindow(hwnd, 9); break;
            case Command.Topmost:
                Require(SetWindowPos(hwnd, Topmost ? -2 : -1, 0, 0, 0, 0, 0x13));
                RefreshChecks();
                break;
            case Command.English: SetLanguage(false); break;
            case Command.Chinese: SetLanguage(true); break;
            case Command.Pin: SetMode(Mode.Pinned); break;
            case Command.Hide: SetMode(Mode.Hidden); break;
            case Command.Auto: SetMode(Mode.Auto); break;
            case Command.Instructions:
                Info(T("Middle-click the title bar to pin or auto-hide. Right-click the menu bar to select a mode.\nIn auto-hide, move from the title bar into the top edge of the window.\nIf hidden, press Alt+Space and choose Menu bar.",
                    "中键单击标题栏可切换固定与自动隐藏，右键单击菜单栏可选择模式。\n自动隐藏时，从标题栏移入窗口内容区顶端即可显示。\n隐藏后可按 Alt+空格，在系统菜单中选择“菜单栏”。"));
                break;
            case Command.About:
                Info(T("VanillaBar • Native Windows menu for CB02\nLanguage settings apply to this menu only.",
                    "VanillaBar • CB02 原生窗口菜单\n语言设置仅影响本菜单。"));
                break;
            case Command.Diagnostics:
                Require(GetClientRect(hwnd, out var rect));
                Info($"{T("Client","客户端")}: {client?.Version ?? "Demo"} {client?.Identifier}\n" +
                     $"HWND: 0x{hwnd:X}   DPI: {GetDpiForWindow(hwnd)}\n" +
                     $"{T("Client area","客户区")}: {rect.right} × {rect.bottom}\n" +
                     $"{T("Menu","菜单栏")}: {ModeLabel(1-(int)State)}\n" +
                     $"{T("Always on top","窗口置顶")}: {(Topmost ? T("Yes","是") : T("No","否"))}");
                break;
            default: return false;
        }
        return true;
    }

    void Info(string text) => MessageBoxW(hwnd, text, "VanillaBar", 0x40);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MenuItemInfo
    {
        public uint size, mask, type, state, id;
        public nint submenu, checkedBitmap, uncheckedBitmap, data;
        public string text;
        public uint length;
        public nint bitmap;
    }
    [DllImport(U, SetLastError=true)] static extern bool SetMenuItemInfoW(nint menu, uint pos, bool byPosition, [In] ref MenuItemInfo info);
    [DllImport(U)] static extern uint CheckMenuItem(nint menu, uint id, uint flags);
    [DllImport(U)] static extern nint GetSubMenu(nint menu, int pos);
    [DllImport(U)] static extern int GetMenuItemCount(nint menu);
    [DllImport(U)] static extern bool DeleteMenu(nint menu, uint pos, uint flags);
    [DllImport(U)] static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport(U, SetLastError=true)] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int cx, int cy, uint flags);
    [DllImport(U)] static extern bool ShowWindow(nint hwnd, int command);
    [DllImport(U, SetLastError=true)] static extern bool PostMessageW(nint hwnd, uint msg, nint wp, nint lp);
    [DllImport(U, CharSet=CharSet.Unicode, ExactSpelling=true)] static extern int MessageBoxW(nint hwnd, string text, string caption, uint type);
}
