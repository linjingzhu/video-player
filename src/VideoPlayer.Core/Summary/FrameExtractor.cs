using System.Globalization;

namespace VideoPlayer.Core.Summary;

public interface IFrameExtractor
{
    /// <summary>One JPEG of the video at the time, or null when it could not be taken.</summary>
    Task<byte[]?> ExtractAsync(string input, double seconds, CancellationToken cancel);
}

/// <summary>Takes one scaled picture with ffmpeg: a file path, or a plain https address from yt-dlp.</summary>
public sealed class FfmpegFrames(IToolProcess tools, string ffmpeg, string tempRoot) : IFrameExtractor
{
    public const int MaxWidth = 640;

    public static IReadOnlyList<string> Arguments(string input, double seconds, string output)
        =>
        [
            "-hide_banner", "-loglevel", "error", "-y",
            "-ss", Math.Max(0, seconds).ToString("0.###", CultureInfo.InvariantCulture),
            "-i", input,
            "-frames:v", "1",
            "-vf", $"scale='min({MaxWidth},iw)':-2",
            "-q:v", "5",
            output
        ];

    public async Task<byte[]?> ExtractAsync(string input, double seconds, CancellationToken cancel)
    {
        var output = Path.Combine(tempRoot, "ieseo-frame-" + Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            var result = await tools.RunAsync(ffmpeg, Arguments(input, seconds, output), cancel, timeout: TimeSpan.FromSeconds(90)).ConfigureAwait(false);
            if (result.Cancelled)
            {
                throw new OperationCanceledException(cancel);
            }

            return result.Success && File.Exists(output) ? await File.ReadAllBytesAsync(output, cancel).ConfigureAwait(false) : null;
        }
        finally
        {
            try
            {
                File.Delete(output);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
