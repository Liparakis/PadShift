using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using PadShift.Platform.Windows.Updates;
using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace PadShift.Platform.Windows.Tests.Updates;

/// <summary>
///     Against the real GitHub reader of Velopack, with a made-up GitHub behind it. Nothing goes online or is
///     installed.
/// </summary>
public sealed class AppUpdatesTests : IDisposable {
    private readonly string _folder = Directory.CreateTempSubdirectory("padshift-updates-").FullName;
    private readonly FakeGitHub _github = new();
    private bool _isBusy;

    public void Dispose() {
        Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData(UpdateChannel.Off, "1.0.0", null)]
    [InlineData(UpdateChannel.Release, "1.0.0", "1.1.0")]
    [InlineData(UpdateChannel.Beta, "1.0.0", "1.2.0-beta.2")]
    [InlineData(UpdateChannel.Release, "1.2.0-beta.1", null)]
    public async Task EachChannelGetsItsOwnVersions(UpdateChannel channel, string installed, string? expected) {
        _github.Publish("1.1.0", false);
        _github.Publish("1.2.0-beta.1", true);
        _github.Publish("1.2.0-beta.2", true);
        var updates = Create(installed, channel);
        await updates.CheckIfDue();
        Assert.Equal(expected, updates.State.Ready);
        Assert.False(updates.State.HasFailed);
        if (channel == UpdateChannel.Off) Assert.Equal(0, _github.Requests);
    }

    [Fact]
    public async Task ABetaMovesOnToTheFinishedVersionOnceTheBetasAreGone() {
        _github.Publish("1.2.0", false);
        var updates = Create("1.2.0-beta.2", UpdateChannel.Beta);
        await updates.CheckIfDue();
        Assert.Equal("1.2.0", updates.State.Ready);
    }

    [Fact]
    public async Task ManyBetasDoNotHideTheFinishedVersion() {
        _github.Publish("1.1.0", false);
        for (var i = 1; i <= 30; i++) _github.Publish($"1.2.0-beta.{i}", true);
        var updates = Create("1.0.0", UpdateChannel.Release);
        await updates.CheckIfDue();
        Assert.Equal("1.1.0", updates.State.Ready);
        updates = Create("1.0.0", UpdateChannel.Beta);
        await updates.CheckIfDue();
        Assert.Equal("1.2.0-beta.30", updates.State.Ready);
    }

    [Fact]
    public async Task AnotherChannelForgetsWhatWasDownloaded() {
        _github.Publish("1.2.0-beta.1", true);
        var updates = Create("1.0.0", UpdateChannel.Beta);
        await updates.CheckIfDue();
        updates.Channel = UpdateChannel.Release;
        Assert.Null(updates.State.Ready);
    }

    [Fact]
    public async Task AGameAndALostConnectionOnlyDelayIt() {
        _github.Publish("1.1.0", false);
        var updates = Create("1.0.0", UpdateChannel.Release);
        _isBusy = true;
        await updates.CheckIfDue();
        Assert.Equal(0, _github.Requests);
        (_isBusy, _github.IsDown) = (false, true);
        await updates.CheckIfDue();
        Assert.True(updates.State.HasFailed);
        _github.IsDown = false;
        await updates.CheckIfDue();
        Assert.Equal(("1.1.0", false), (updates.State.Ready, updates.State.HasFailed));
        var before = _github.Requests;
        await updates.CheckIfDue();
        Assert.Equal(before, _github.Requests);
    }

    [Fact]
    public async Task ADamagedDownloadIsNotUsed() {
        _github.Publish("1.1.0", false);
        _github.IsDamaged = true;
        var updates = Create("1.0.0", UpdateChannel.Release);
        await updates.CheckIfDue();
        Assert.Equal((null, true), (updates.State.Ready, updates.State.HasFailed));
    }

    [Fact]
    public async Task AskingLooksAgainAtOnceAndEvenDuringAGame() {
        var updates = Create("1.0.0", UpdateChannel.Release);
        await updates.CheckIfDue();
        _github.Publish("1.1.0", false);
        _isBusy = true;
        await updates.Check(true);
        Assert.Equal("1.1.0", updates.State.Ready);
        Assert.Equal((false, null), (updates.State.IsChecking, updates.State.Progress));
    }

    [Fact]
    public async Task InstallingFetchesTheVersionFirstAndThenRestarts() {
        var updates = Create("1.0.0", UpdateChannel.Release);
        var restarts = 0;
        updates.Restarting += () => restarts++;
        await Finish(updates.Install);
        Assert.Equal(0, restarts);

        // The wish ended with that check, so a later version does not close PadShift by surprise.
        _github.Publish("1.1.0", false);
        await updates.Check(true);
        Assert.Equal(0, restarts);
        updates.Install();
        Assert.Equal(1, restarts);

        updates = Create("1.0.0", UpdateChannel.Release);
        updates.Restarting += () => restarts++;
        await Finish(updates.Install);
        Assert.Equal(2, restarts);

        async Task Finish(Action start) {
            var done = new TaskCompletionSource();
            updates.Changed += Look;
            start();
            Look();
            await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await Task.Delay(50);

            void Look() {
                if (!updates.State.IsChecking) done.TrySetResult();
            }
        }
    }

    // Not disposed with a version ready, since that starts the real updater.
    private AppUpdates Create(string installed, UpdateChannel channel) {
        return new AppUpdates(
            () => _isBusy,
            betas => new UpdateManager(
                new ReleaseSource(AppUpdates.Repository, betas, _github), null,
                new TestVelopackLocator("PadShift", installed, _folder)
            ), new StoppedTime()
        ) { Channel = channel };
    }

    /// <summary>Its timers never fire, so only the test decides when to check.</summary>
    private sealed class StoppedTime : TimeProvider {
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) {
            return new NoTimer();
        }

        private sealed class NoTimer : ITimer {
            public bool Change(TimeSpan dueTime, TimeSpan period) {
                return true;
            }

            public void Dispose() {
            }

            public ValueTask DisposeAsync() {
                return ValueTask.CompletedTask;
            }
        }
    }

    private sealed class FakeGitHub : IFileDownloader {
        private readonly List<(string Version, bool IsBeta, byte[] Package, DateTime At)> _releases = [];

        public int Requests { get; private set; }
        public bool IsDown { get; set; }
        public bool IsDamaged { get; set; }

        public Task DownloadFile(
            string url,
            string targetFile,
            Action<int> progress,
            IDictionary<string, string>? headers,
            double timeout,
            CancellationToken cancelToken
        ) {
            var package = Find(url).Package;
            return File.WriteAllBytesAsync(targetFile, IsDamaged ? new byte[package.Length] : package, cancelToken);
        }

        public Task<byte[]> DownloadBytes(string url, IDictionary<string, string>? headers, double timeout) {
            var (version, _, package, _) = Find(url);
            return Task.FromResult(
                JsonSerializer.SerializeToUtf8Bytes(
                    new {
                        Assets = new[] {
                            new {
                                PackageId = "PadShift", Version = version, Type = "Full", FileName = NameOf(version),
                                SHA1 = Convert.ToHexString(SHA1.HashData(package)),
                                SHA256 = Convert.ToHexString(SHA256.HashData(package)), Size = package.Length
                            }
                        }
                    }
                )
            );
        }

        public Task<string> DownloadString(string url, IDictionary<string, string>? headers, double timeout) {
            Count();
            Assert.StartsWith("https://api.github.com/repos/Liparakis/PadShift/releases?", url);
            var most = int.Parse(url.Split("per_page=")[1].Split('&')[0]);
            // GitHub does not list the newest first: on 2026-12-27 it put beta.10 below beta.7.
            return Task.FromResult(
                JsonSerializer.Serialize(
                    _releases.OrderByDescending(r => r.Version, StringComparer.Ordinal).Take(most).Select(r => new {
                            name = r.Version, prerelease = r.IsBeta, published_at = r.At,
                            assets = new[] { "releases.win.json", NameOf(r.Version) }.Select(n => new {
                                    name = n, url = $"https://x/{r.Version}/{n}",
                                    browser_download_url = $"https://x/{r.Version}/{n}", content_type = "x"
                                }
                            )
                        }
                    )
                )
            );
        }

        public void Publish(string version, bool isBeta) {
            _releases.Add(
                (version, isBeta, Encoding.UTF8.GetBytes("package " + version),
                    new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc).AddHours(_releases.Count))
            );
        }

        private static string NameOf(string version) {
            return $"PadShift-{version}-full.nupkg";
        }

        private (string Version, bool IsBeta, byte[] Package, DateTime At) Find(string url) {
            Count();
            return _releases.Single(r => url.Contains($"/{r.Version}/", StringComparison.Ordinal));
        }

        private void Count() {
            if (IsDown) throw new HttpRequestException("down");
            Requests++;
        }
    }
}
