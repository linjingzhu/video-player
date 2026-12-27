using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Core.Summary;

public sealed record WhisperPaths(string Executable, string ModelPath);

/// <summary>The speech model: a pinned public file, downloaded once and checked against its SHA-256.</summary>
public static class WhisperModel
{
    public const string Name = "small";
    public const string FileName = "ggml-small.bin";
    public const string Url = "https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-small.bin";
    public const string Sha256 = "1be3a9b2063867b937e64e2ec7483364a79917e157fa98c5d94b5c1fffea987b";
    public const long Bytes = 487_601_967;
    public const string ProgramFolder = "whisper";
    public const string ProgramName = "whisper-cli.exe";

    public static string ModelPath(string dataDirectory) => Path.Combine(dataDirectory, "models", FileName);

    public static string? FindProgram(string applicationDirectory)
    {
        var path = Path.Combine(applicationDirectory, ProgramFolder, ProgramName);
        return File.Exists(path) ? path : null;
    }

    public static bool ModelReady(string modelPath)
    {
        try
        {
            return File.Exists(modelPath) && new FileInfo(modelPath).Length == Bytes;
        }
        catch (IOException)
        {
            return false;
        }
    }

    /// <summary>Downloads to a .part file, checks size and SHA-256, and only then renames. A bad file is never kept.</summary>
    public static async Task<bool> DownloadAsync(
        HttpClient http,
        string modelPath,
        IProgress<double>? progress,
        CancellationToken cancel,
        string url = Url,
        string sha256 = Sha256,
        long bytes = Bytes)
    {
        var partial = modelPath + ".part";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(modelPath)!);
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            var total = response.Content.Headers.ContentLength ?? bytes;
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long received = 0;
            await using (var source = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false))
            await using (var target = new FileStream(partial, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20, useAsync: true))
            {
                var buffer = new byte[1 << 20];
                int read;
                while ((read = await source.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, read);
                    await target.WriteAsync(buffer.AsMemory(0, read), cancel).ConfigureAwait(false);
                    received += read;
                    progress?.Report(total > 0 ? Math.Min(1, (double)received / total) : 0);
                }
            }

            var actual = Convert.ToHexString(hash.GetHashAndReset());
            if (received != bytes || !actual.Equals(sha256, StringComparison.OrdinalIgnoreCase))
            {
                Delete(partial);
                return false;
            }

            File.Move(partial, modelPath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            Delete(partial);
            return false;
        }
        catch (OperationCanceledException)
        {
            Delete(partial);
            throw;
        }
    }

    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>Turns a video's sound into timed lines with a local whisper.cpp. The sound never leaves this computer.</summary>
public sealed partial class WhisperTranscriber(IToolProcess tools, string ffmpeg, string? ytdlp, WhisperPaths whisper)
{
    /// <summary>Speech recognition on the CPU can take as long as the film itself, and Esc stops it; the usual 30 minutes cut long films off.</summary>
    public static readonly TimeSpan SpeechTimeout = TimeSpan.FromHours(12);

    public static IReadOnlyList<string> AudioArguments(string input, string wav)
        => ["-hide_banner", "-loglevel", "error", "-y", "-i", input, "-vn", "-ac", "1", "-ar", "16000", "-c:a", "pcm_s16le", wav];

    public static IReadOnlyList<string> WhisperArguments(WhisperPaths paths, string wav, string outputBase, int threads)
        => ["-m", paths.ModelPath, "-f", wav, "-l", "auto", "-osrt", "-of", outputBase, "-pp", "-t", threads.ToString(CultureInfo.InvariantCulture)];

    public static IReadOnlyList<string> YouTubeAudioArguments(string videoId, string folder)
        => ["--ignore-config", "--no-playlist", "--no-warnings", "-f", "bestaudio", "-P", folder, "-o", "audio.%(ext)s", YouTubeUrlWatch(videoId)];

    /// <summary>The percentage whisper prints with -pp, or null.</summary>
    public static double? ParseProgress(string line)
    {
        var match = ProgressRegex().Match(line);
        return match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var percent)
            ? Math.Clamp(percent / 100, 0, 1)
            : null;
    }

    public async Task<(IReadOnlyList<SubtitleLine> Lines, string? Error)> TranscribeAsync(
        string? localPath,
        string? youtubeId,
        string tempRoot,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        var folder = Path.Combine(tempRoot, "ieseo-whisper-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            progress(SummaryCopy.StageAudio, null);
            var input = localPath;
            if (input is null)
            {
                if (string.IsNullOrEmpty(youtubeId) || string.IsNullOrWhiteSpace(ytdlp))
                {
                    return ([], SummaryCopy.AudioFailed);
                }

                var download = await tools.RunAsync(ytdlp, YouTubeAudioArguments(youtubeId, folder), cancel).ConfigureAwait(false);
                if (download.Cancelled)
                {
                    throw new OperationCanceledException(cancel);
                }

                input = Directory.GetFiles(folder, "audio.*").FirstOrDefault(path => !path.EndsWith(".part", StringComparison.OrdinalIgnoreCase));
                if (!download.Success || input is null)
                {
                    return ([], SummaryCopy.AudioFailed);
                }
            }

            var wav = Path.Combine(folder, "audio.wav");
            var extract = await tools.RunAsync(ffmpeg, AudioArguments(input, wav), cancel).ConfigureAwait(false);
            if (extract.Cancelled)
            {
                throw new OperationCanceledException(cancel);
            }

            if (!extract.Success || !File.Exists(wav))
            {
                return ([], SummaryCopy.AudioFailed);
            }

            progress(SummaryCopy.StageWhisper, 0);
            var outputBase = Path.Combine(folder, "speech");
            var threads = Math.Clamp(Environment.ProcessorCount / 2, 2, 8);
            var run = await tools.RunAsync(
                whisper.Executable,
                WhisperArguments(whisper, wav, outputBase, threads),
                cancel,
                line =>
                {
                    if (ParseProgress(line) is { } fraction)
                    {
                        progress(SummaryCopy.StageWhisper, fraction);
                    }
                },
                SpeechTimeout).ConfigureAwait(false);
            if (run.Cancelled)
            {
                throw new OperationCanceledException(cancel);
            }

            var srt = outputBase + ".srt";
            if (!run.Success || !File.Exists(srt))
            {
                return ([], SummaryCopy.WhisperFailed);
            }

            var lines = SubtitleText.ToLines(File.ReadAllText(srt, System.Text.Encoding.UTF8), "srt", dedupe: false);
            return lines.Count == 0 ? ([], SummaryCopy.NoSpeech) : (lines, null);
        }
        finally
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    private static string YouTubeUrlWatch(string id) => VideoPlayer.Core.Playback.YouTubeUrl.WatchUrl(id);

    [GeneratedRegex(@"progress\s*=\s*(\d{1,3})\s*%", RegexOptions.IgnoreCase)]
    private static partial Regex ProgressRegex();
}
