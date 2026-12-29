using System.IO.Compression;
using System.Text.Json;

namespace PadShift.Lab.Sharing;

/// <summary>Several files in one, as a zip.</summary>
/// <remarks>
///     One from outside is only read into memory. The names in it are never used as paths, and what it says about its
///     own size is not believed.
/// </remarks>
internal static class Package {
    private const int MostFiles = 1000;
    private const int LargestUnpacked = 40 * 1024 * 1024;

    // The same content always gives the same file, and it does not say when it was made.
    private static readonly DateTimeOffset NoTime = new(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static bool IsOne(ReadOnlySpan<byte> content) => content.StartsWith("PK\u0003\u0004"u8);

    public static byte[] Pack(IEnumerable<(string Name, byte[] Content)> files) {
        var packed = new MemoryStream();
        using (var zip = new ZipArchive(packed, ZipArchiveMode.Create, true)) {
            foreach (var (name, content) in files) {
                // Pictures are packed already.
                var entry = zip.CreateEntry(
                    name, name.EndsWith(".json", StringComparison.Ordinal)
                        ? CompressionLevel.Optimal
                        : CompressionLevel.NoCompression
                );
                entry.LastWriteTime = NoTime;
                using var stream = entry.Open();
                stream.Write(content);
            }
        }

        return packed.ToArray();
    }

    /// <returns>What is in it, by name.</returns>
    /// <exception cref="JsonException">It is damaged, or holds more than any theme does.</exception>
    public static Dictionary<string, byte[]> Unpack(ReadOnlySpan<byte> content) {
        try {
            using var zip = new ZipArchive(new MemoryStream(content.ToArray()));
            if (zip.Entries.Count > MostFiles) throw new JsonException();
            var files = new Dictionary<string, byte[]>();
            var part = new byte[64 * 1024];
            var room = LargestUnpacked;
            foreach (var entry in zip.Entries) {
                using var stream = entry.Open();
                var whole = new MemoryStream();
                for (int length; (length = stream.Read(part)) > 0;) {
                    if ((room -= length) < 0) throw new JsonException();
                    whole.Write(part, 0, length);
                }

                if (!files.TryAdd(entry.FullName, whole.ToArray())) throw new JsonException();
            }

            return files;
        } catch (Exception e) when (e is InvalidDataException or IOException or NotSupportedException
            or ArgumentException) {
            throw new JsonException(null, e);
        }
    }
}
