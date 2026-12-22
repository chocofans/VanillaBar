using System.Runtime.InteropServices;

internal static class Plugin
{
    [ThreadStatic] static GameMenu menu;
    [ThreadStatic] static nint window;
    [ThreadStatic] static string lastError;

    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint pid);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();

    static int Fail(string reason)
    {
        lastError = reason;
        return 0;
    }

    // UTF-16，返回所需字符数（包括末尾的 NUL）。先传空指针查询长度。
    [UnmanagedCallersOnly(EntryPoint = "VanillaGetLastError")]
    static int GetLastError(nint buffer, int capacity)
    {
        try
        {
            string text = lastError ?? "";
            if (buffer != 0 && capacity > text.Length)
                Marshal.Copy((text + '\0').ToCharArray(), 0, buffer, text.Length + 1);
            return text.Length + 1;
        }
        catch { return 0; }
    }

    [UnmanagedCallersOnly(EntryPoint = "VanillaInitialize")]
    static int Initialize(nint hwnd)
    {
        lastError = null;
        try
        {
            uint tid = GetWindowThreadProcessId(hwnd, out uint pid);
            if (tid == 0) return Fail("无效的窗口句柄。");
            if (pid != Environment.ProcessId) return Fail("窗口不属于当前进程。");
            if (tid != GetCurrentThreadId()) return Fail("请在窗口所属线程初始化。");
            if (menu != null) return window == hwnd ? 1 : Fail("当前线程已绑定其他窗口。");
            var client = DetectBuild();
            if (client == null) return 0;
            menu = new GameMenu(hwnd, client);
            window = hwnd;
            return 1;
        }
        catch (Exception e) { return Fail($"菜单初始化失败：{e.Message}"); }
    }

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
        catch (Exception e) { return Fail($"菜单消息 0x{msg:X}：{e.Message}"); }
    }

    [UnmanagedCallersOnly(EntryPoint = "VanillaClientBuild")]
    static int Build()
    {
        lastError = null;
        return DetectBuild()?.Build ?? 0;
    }

    static ClientBuild DetectBuild()
    {
        try
        {
            string path = Environment.ProcessPath;
            if (path == null || !new[]{"YuanShen","Genshin","WindowsBuild","GS","YS"}.Contains(
                Path.GetFileNameWithoutExtension(path), StringComparer.OrdinalIgnoreCase))
                Fail($"不支持的宿主：{Path.GetFileName(path)}");
            else
            {
                var client = ClientBuild.Read(path);
                if (client.Identifier == "cb02") return client;
                Fail($"不支持的客户端版本：{client.Version}");
            }
        }
        catch (Exception e) { Fail($"读取客户端版本失败：{e.Message}"); }
        return null;
    }
}
