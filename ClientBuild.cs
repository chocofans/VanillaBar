using System.Buffers.Binary;
using System.Text;

public sealed record ClientBuild
{
    public string Version { get; }
    public int Build { get; }
    public string Identifier => Build is 256 or 260 or 261 or 263 or 264 or 265
        or 267 or 268 or 270 or 271 or 272 or 276 ? "cb02" : null;

    private ClientBuild(string version, int build) => (Version, Build) = (version, build);

    public static ClientBuild Parse(string version)
    {
        ArgumentNullException.ThrowIfNull(version);
        string[] parts = version.Split('_');
        if (parts.Length > 2 || parts.Any(s => s.Length is < 5 or > 7 || !s.All(char.IsAsciiDigit)))
            throw new FormatException("无效的构建号。");

        // 组合版本号以右侧编号为准。
        return new ClientBuild(version, int.Parse(parts[^1]) / 1000);
    }

    public static ClientBuild Read(string clientPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clientPath);
        const string metadata = "globalgamemanagers";
        string path = Path.GetFullPath(clientPath);
        if (File.Exists(path))
        {
            if (!Path.GetFileName(path).Equals(metadata, StringComparison.OrdinalIgnoreCase))
            {
                if (!Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("请选择客户端 exe、数据目录或 globalgamemanagers。");
                path = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + "_Data", metadata);
            }
        }
        else
        {
            if (!Directory.Exists(path)) throw new DirectoryNotFoundException($"路径不存在：{path}");
            var direct = Path.Combine(path, metadata);
            if (File.Exists(direct)) path = direct;
            else
            {
                var files = Directory.EnumerateDirectories(path, "*_Data")
                    .Select(d => Path.Combine(d, metadata)).Where(File.Exists).Take(2).ToArray();
                path = files.Length switch
                {
                    0 => throw new FileNotFoundException($"未找到 {metadata}：{path}"),
                    1 => files[0],
                    _ => throw new InvalidDataException("存在多个客户端，请指定具体的 exe 或 *_Data 目录。")
                };
            }
        }

        using var file = File.OpenRead(path);
        return ReadMetadata(file);
    }

    static ClientBuild ReadMetadata(Stream file)
    {
        ClientBuild pair = null, single = null;
        bool ambiguousSingle = false;
        // Unity 字符串按 4 字节对齐。保留跨块的最长记录尾部（4 + 15 字节）。
        const int block = 65536;
        byte[] buffer = new byte[block + 16];
        int retained = 0;
        while (true)
        {
            int size = retained + file.ReadAtLeast(buffer.AsSpan(retained), buffer.Length - retained, false);
            var data = buffer.AsSpan(0, size);
            for (int i = 0; i < block && i <= size - 4; i += 4)
            {
                int length = BinaryPrimitives.ReadInt32LittleEndian(data[i..]);
                if (length is not (>= 5 and <= 7 or >= 11 and <= 15) || length > size - i - 4) continue;
                var value = data.Slice(i + 4, length);
                if (length <= 7)
                {
                    if (pair != null || ambiguousSingle || !Digits(value)) continue;
                    var candidate = Parse(Encoding.ASCII.GetString(value));
                    ambiguousSingle = single != null && candidate != single;
                    single = candidate;
                    continue;
                }
                int split = value.IndexOf((byte)'_');
                if (split < 0 || !Digits(value[..split]) || !Digits(value[(split + 1)..])) continue;
                var version = Parse(Encoding.ASCII.GetString(value));
                if (pair != null && pair != version)
                    throw new InvalidDataException($"发现冲突的版本号：{pair.Version}、{version.Version}。");
                pair = version;
            }
            if (size <= block) break;
            retained = size - block;
            data[block..].CopyTo(buffer);
        }
        // 组合版本优先，避免普通数字字段干扰。
        if (pair != null) return pair;
        if (ambiguousSingle) throw new InvalidDataException("存在多个不同的单段版本号。");
        return single ?? throw new InvalidDataException("未找到客户端版本号，文件可能为空、截断或格式不支持。");
    }

    static bool Digits(ReadOnlySpan<byte> value) =>
        value.Length is >= 5 and <= 7 && !value.ContainsAnyExceptInRange((byte)'0', (byte)'9');
}
