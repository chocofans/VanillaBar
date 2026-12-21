using System.Runtime.InteropServices;

internal static class Plugin
{
    [ThreadStatic] static GameMenu menu;
    [ThreadStatic] static nint window;

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    // 由宿主在窗口所属线程调用。
    [UnmanagedCallersOnly(EntryPoint = "VanillaInitialize")]
    static int Initialize(nint hwnd)
    {
        try
        {
            if (GetWindowThreadProcessId(hwnd, out uint pid) != GetCurrentThreadId() || pid != Environment.ProcessId)
                return 0;
            if (menu != null) return window == hwnd ? 1 : 0;
            if (DetectBuild() == 0) return 0;
            menu = new GameMenu(hwnd);
            window = hwnd;
            return 1;
        }
        catch { return 0; }
    }

    // 返回 1 表示消息已处理。
    [UnmanagedCallersOnly(EntryPoint = "VanillaMessage")]
    static int Message(nint hwnd, int msg, nint wp, nint lp)
    {
        try
        {
            if (window != hwnd || menu == null) return 0;
            if (msg == 2)
            {
                var old = menu;
                menu = null;
                window = 0;
                old.Dispose();
                return 0;
            }
            return menu.Handle(msg, wp, lp) ? 1 : 0;
        }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(EntryPoint = "VanillaClientBuild")]
    static int Build() => DetectBuild();
    static int DetectBuild()
    {
        try
        {
            var path = Environment.ProcessPath;
            if (path == null || !new[]{"YuanShen","Genshin","WindowsBuild","GS","YS"}.Contains(
                Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase)) return 0;
            var client = ClientBuild.Read(path);
            return client.Identifier == "cb02" ? client.Build : 0;
        }
        catch { return 0; }
    }
}

