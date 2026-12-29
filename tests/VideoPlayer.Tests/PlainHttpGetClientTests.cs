using System.Net;
using System.Net.Sockets;
using System.Text;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Shell;

namespace VideoPlayer.Tests;

/// <summary>다른 이름으로 저장 against a real local server: an existing file is only ever replaced by a complete one.</summary>
public class PlainHttpGetClientTests
{
    private static readonly byte[] Old = [1, 2, 3];

    [Fact]
    public async Task A_complete_download_replaces_the_file()
    {
        using var workspace = new TempWorkspace();
        var dest = workspace.File("video.mp4", Old);
        using var server = new OneShotServer("200 OK", declared: 400_000, sent: 400_000);

        var result = await new PlainHttpGetClient().GetAsync(server.Url, dest, null, CancellationToken.None);

        Assert.True(result.Success);
        Assert.Equal(400_000, new FileInfo(dest).Length);
        AssertNoLeftovers(dest);
    }

    [Theory]
    [InlineData("401 Unauthorized", 10, 10, true)]
    [InlineData("500 Internal Server Error", 10, 10, false)]
    [InlineData("200 OK", 400_000, 1_000, false)]
    public async Task A_refused_or_broken_download_keeps_the_old_file(string status, int declared, int sent, bool secrets)
    {
        using var workspace = new TempWorkspace();
        var dest = workspace.File("video.mp4", Old);
        using var server = new OneShotServer(status, declared, sent);

        var result = await new PlainHttpGetClient().GetAsync(server.Url, dest, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(result.Cancelled);
        Assert.Equal(secrets, result.NeedsCredentials);
        Assert.Equal(Old, File.ReadAllBytes(dest));
        AssertNoLeftovers(dest);
    }

    [Fact]
    public async Task Cancelling_keeps_the_old_file()
    {
        using var workspace = new TempWorkspace();
        var dest = workspace.File("video.mp4", Old);
        using var server = new OneShotServer("200 OK", declared: 400_000, sent: 1_000, hold: true);
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        var result = await new PlainHttpGetClient().GetAsync(server.Url, dest, null, cancel.Token);

        Assert.True(result.Cancelled);
        Assert.Equal(Old, File.ReadAllBytes(dest));
        AssertNoLeftovers(dest);
    }

    [Fact]
    public async Task A_server_that_goes_silent_is_a_failure_not_an_endless_wait()
    {
        using var workspace = new TempWorkspace();
        var dest = workspace.File("video.mp4", Old);
        using var server = new OneShotServer("200 OK", declared: 400_000, sent: 1_000, hold: true);

        var result = await new PlainHttpGetClient(TimeSpan.FromMilliseconds(300)).GetAsync(server.Url, dest, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(result.Cancelled);
        Assert.Equal(Old, File.ReadAllBytes(dest));
        AssertNoLeftovers(dest);
    }

    [Fact]
    public async Task A_folder_that_cannot_be_written_is_named_not_blamed_on_the_network()
    {
        using var workspace = new TempWorkspace();
        var dest = Path.Combine(workspace.File("a-file-not-a-folder", Old), "video.mp4");
        using var server = new OneShotServer("200 OK", declared: 10, sent: 10);

        var result = await new PlainHttpGetClient().GetAsync(server.Url, dest, null, CancellationToken.None);

        Assert.False(result.Success);
        Assert.False(result.NeedsCredentials);
        Assert.Equal(UiCopy.SaveAsCannotWrite, result.Error);
    }

    private static void AssertNoLeftovers(string dest)
        => Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(dest)!, "*.part"));

    private sealed class OneShotServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();

        public OneShotServer(string status, int declared, int sent, bool hold = false)
        {
            _listener.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/video.mp4";
            _ = Task.Run(async () =>
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                var stream = client.GetStream();
                _ = await stream.ReadAsync(new byte[4096], _stop.Token);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: {declared}\r\nConnection: close\r\n\r\n"), _stop.Token);
                await stream.WriteAsync(new byte[sent], _stop.Token);
                if (hold)
                {
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                }
            });
        }

        public string Url { get; }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Stop();
        }
    }
}
