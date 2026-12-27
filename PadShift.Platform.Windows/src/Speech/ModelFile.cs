using System.Security.Cryptography;

namespace PadShift.Platform.Windows.Speech;

/// <summary>A file to download, of which every byte is known before.</summary>
/// <param name="Sha256">Of exactly this file. Anything else is thrown away.</param>
internal sealed record ModelFile(string Name, string Address, long Size, string Sha256) {
    /// <summary>Downloads it into a folder, where it only appears when it is complete and the right one.</summary>
    /// <param name="report">Gets how many bytes have arrived so far.</param>
    /// <exception cref="InvalidDataException">This is another file.</exception>
    public async Task Fetch(
        Func<ModelFile, CancellationToken, Task<Stream>> open,
        string folder,
        Action<long> report,
        CancellationToken stop
    ) {
        Directory.CreateDirectory(folder);
        var (finished, unfinished) = (Path.Combine(folder, Name), Path.Combine(folder, Name + ".part"));
        try {
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var source = await open(this, stop).ConfigureAwait(false))
            await using (var target = File.Create(unfinished)) {
                var buffer = new byte[1 << 17];
                var size = 0L;
                for (int read; (read = await source.ReadAsync(buffer, stop).ConfigureAwait(false)) > 0;) {
                    if ((size += read) > Size) throw new InvalidDataException("The file is larger than it should be.");
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), stop).ConfigureAwait(false);
                    report(size);
                }
            }

            if (Convert.ToHexStringLower(hash.GetHashAndReset()) != Sha256)
                throw new InvalidDataException("This is not the expected file.");
            File.Move(unfinished, finished, overwrite: true);
        } finally {
            File.Delete(unfinished);
        }
    }

    public static async Task<Stream> OpenOnline(ModelFile file, CancellationToken stop) {
        // Kept until the process ends, as it is used once or twice ever.
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        var answer = await client.GetAsync(
            new Uri(file.Address + file.Name), HttpCompletionOption.ResponseHeadersRead, stop
        ).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadAsStreamAsync(stop).ConfigureAwait(false);
    }
}
