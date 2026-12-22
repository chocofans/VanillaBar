# VanillaBar

Windows 原生菜单栏，包含 .NET 10 WinForms 示例和 .NET 8 win-x64 NativeAOT 插件。

## 构建和运行

在 Windows x64 上使用支持 .NET 10 的 SDK 和 MSVC x64 工具链。插件通过 NuGet 还原 Windows SDK 链接库。

```powershell
dotnet build GameBar.slnx
dotnet run --project GameBar.csproj
dotnet publish Plugin/Vanilla.csproj -c Release
```

插件位于 `Plugin/bin/Release/net8.0/win-x64/publish/Vanilla.dll`。

| 菜单 | 功能 |
| --- | --- |
| File | 向宿主发送 WM_CLOSE，由宿主决定是否退出 |
| Display | 切换置顶、最小化、最大化、还原 |
| Text Language | 在英文和简体中文之间切换，仅影响当前窗口的 VanillaBar 菜单和对话框 |
| Controls | 固定、隐藏或自动隐藏菜单栏 |
| Help | 操作说明、关于 |
| Debug | 查看客户端版本、窗口句柄、客户区尺寸、DPI、菜单模式和置顶状态 |

中键单击标题栏切换固定与自动隐藏，右键单击菜单栏选择模式。自动隐藏时，从标题栏移入客户区顶端可唤出。隐藏后可用 Alt+空格 → Menu bar 恢复。

## 识别客户端

```powershell
dotnet run --project GameBar.csproj -- --identify 'D:\Example\WindowsBuild.exe'
```

可传入 exe、客户端根目录、数据目录或 globalgamemanagers 文件。遇到多个数据目录时请指定具体路径。
按四字节对齐扫描带长度前缀的数字字符串，优先采用组合版本的右段，找不到组合版本时才接受唯一的单段候选。该方法属于启发式识别，其他数字字段可能造成误判。

退出码 0 表示已知构建，1 表示未知构建，2 表示路径、读取或数据错误。输出使用 UTF-8。

## 插件接口

在窗口所属线程调用。宿主需要转发窗口消息，包括 WM_DESTROY。返回 1 表示消息已处理，返回 0 时继续原有窗口处理。菜单使用命令 ID 4100、4110–4112 和 4200–4212。

```cpp
int VanillaClientBuild(); // 支持的构建号，失败返回 0
int VanillaInitialize(HWND hwnd); // 成功返回 1，失败返回 0
int VanillaMessage(HWND hwnd, int msg, WPARAM wp, LPARAM lp);
int VanillaGetLastError(wchar_t* buffer, int capacity);
```

初始化或识别失败后，在同一线程调用 `VanillaGetLastError(nullptr, 0)` 获取所需 UTF-16 代码单元数（含结尾 NUL），再传入足够大的缓冲区和容量。容量不足时不写入。空消息长度为 1，查询失败返回 0。下次初始化或识别会清空上次错误。普通未处理消息不会清空错误。
