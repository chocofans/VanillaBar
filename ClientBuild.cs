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
        string directory = Path.GetFullPath(clientPath);
        if (File.Exists(directory))
            directory = Path.Combine(Path.GetDirectoryName(directory)!, Path.GetFileNameWithoutExtension(directory) + "_Data");
        if (!File.Exists(Path.Combine(directory, "globalgamemanagers")))
            directory = Directory.EnumerateDirectories(directory, "*_Data")
                .Single(d => File.Exists(Path.Combine(d, "globalgamemanagers")));

        return ReadMetadata(File.ReadAllBytes(Path.Combine(directory, "globalgamemanagers")));
    }

    static ClientBuild ReadMetadata(ReadOnlySpan<byte> data)
    {
        ClientBuild result = null;
        // Unity 字符串以小端字节长度开头，起始位置按四字节对齐。
        for (int i = 0; i <= data.Length - 4; i += 4)
        {
            int length = BinaryPrimitives.ReadInt32LittleEndian(data[i..]);
            if (length is < 11 or > 15 || length > data.Length - i - 4) continue;
            var value = data.Slice(i + 4, length);
            int split = value.IndexOf((byte)'_');
            if (split is < 5 or > 7 || length - split - 1 is < 5 or > 7) continue;
            if (value[..split].ContainsAnyExceptInRange((byte)'0', (byte)'9') ||
                value[(split + 1)..].ContainsAnyExceptInRange((byte)'0', (byte)'9')) continue;
            var candidate = Parse(Encoding.ASCII.GetString(value));
            if (result != null && candidate != result)
                throw new InvalidDataException("发现多个不同的版本号。");
            result = candidate;
        }
        return result ?? throw new InvalidDataException("未找到客户端版本号。");
    }
}
