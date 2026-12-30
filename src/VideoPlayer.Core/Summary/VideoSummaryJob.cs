using System.Text;
using VideoPlayer.Core.Playback;
using VideoPlayer.Core.Subtitles;
using VideoPlayer.Core.Transcripts;

namespace VideoPlayer.Core.Summary;

/// <summary>What to summarise: a local file, or a YouTube video by its id.</summary>
/// <param name="SubtitlePath">The subtitle file showing under a local video. It may have any name, so it is not found by looking beside the video.</param>
public sealed record SummarySource(string? LocalPath, string? VideoId, string Title, double DurationSeconds, string? SubtitlePath = null)
{
    public bool IsYouTube => !string.IsNullOrEmpty(VideoId);
}

public sealed record SummaryRunResult(bool Success, string Status, string? Path, IReadOnlyList<string> Notes)
{
    public static SummaryRunResult Fail(string status) => new(false, status, null, []);
}

/// <summary>The tools and callbacks one run uses. Everything outside this computer is opt-in and absent by default.</summary>
public sealed class SummaryEnvironment
{
    public required IToolProcess Tools { get; init; }
    public string? Ffmpeg { get; init; }
    public string? YtDlp { get; init; }
    public string? WhisperProgram { get; init; }
    public required string ModelPath { get; init; }
    public required string TempRoot { get; init; }

    /// <summary>The subtitles of a YouTube video (blocking; the job runs it off the UI thread).</summary>
    public Func<string, CancellationToken, TranscriptFetch>? FetchYouTube { get; init; }

    /// <summary>The summary model, or null with the reason shown on the page when there is none.</summary>
    public required Func<CancellationToken, Task<(ISummaryModel? Model, string? Note)>> ResolveModel { get; init; }

    /// <summary>Asks whether a page without AI text is wanted; gets the reason why there is no summary model.</summary>
    public required Func<string, CancellationToken, Task<bool>> ConfirmWithoutModel { get; init; }

    /// <summary>Asks the person whether the speech model may be downloaded.</summary>
    public required Func<CancellationToken, Task<bool>> ConfirmModelDownload { get; init; }

    public required Func<IProgress<double>, CancellationToken, Task<bool>> DownloadModel { get; init; }

    public IFrameExtractor? Frames { get; init; }
}

public sealed class VideoSummaryJob(SummaryEnvironment environment)
{
    private const int GiveUpAfterModelFailures = 2;

    public async Task<SummaryRunResult> RunAsync(
        SummarySource source,
        string outputFolder,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        try
        {
            return await RunCoreAsync(source, outputFolder, progress, cancel).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
            return SummaryRunResult.Fail(SummaryCopy.Cancelled);
        }
    }

    private async Task<SummaryRunResult> RunCoreAsync(
        SummarySource source,
        string outputFolder,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        // Looked for first: without it the person decides before a large download and minutes of speech recognition, not after them.
        var (model, missing) = await environment.ResolveModel(cancel).ConfigureAwait(false);
        if (model is null && !await environment.ConfirmWithoutModel(missing ?? SummaryCopy.OllamaOff, cancel).ConfigureAwait(false))
        {
            return SummaryRunResult.Fail(SummaryCopy.Cancelled);
        }

        var notes = new List<string>();
        progress(SummaryCopy.StageTranscript, null);

        var transcript = await GetTranscriptAsync(source, progress, cancel).ConfigureAwait(false);
        if (transcript.Lines.Count == 0)
        {
            return SummaryRunResult.Fail(transcript.Error ?? SummaryCopy.NoTranscript);
        }

        var title = string.IsNullOrWhiteSpace(source.Title) ? (transcript.Title ?? source.VideoId ?? "영상") : source.Title;
        var duration = source.DurationSeconds > 0 ? source.DurationSeconds : transcript.Lines.Max(line => line.Start) + 30;
        var sections = TranscriptSections.Build(transcript.Lines, duration);
        if (sections.Count == 0)
        {
            return SummaryRunResult.Fail(SummaryCopy.NoTranscript);
        }

        if (model is null)
        {
            // It may have been turned on while the transcript was made.
            (model, missing) = await environment.ResolveModel(cancel).ConfigureAwait(false);
        }

        if (model is null)
        {
            notes.Add(missing ?? SummaryCopy.NothingSummarised);
        }

        var headings = new string?[sections.Count];
        var summaries = new string?[sections.Count];
        string? overview = null;
        IReadOnlyList<string> points = [];
        if (model is not null)
        {
            (overview, points) = await SummariseAsync(model, title, sections, headings, summaries, notes, progress, cancel).ConfigureAwait(false);
        }

        var frames = await TakeFramesAsync(source, sections, duration, notes, progress, cancel).ConfigureAwait(false);

        progress(SummaryCopy.StageWrite, null);
        var results = new List<SummarySectionResult>(sections.Count);
        for (var i = 0; i < sections.Count; i++)
        {
            results.Add(new SummarySectionResult(sections[i], headings[i], summaries[i], frames[i]));
        }

        var document = new SummaryDocument(
            title,
            transcript.SourceLabel,
            duration,
            source.VideoId,
            summaries.Any(text => text is not null) ? model?.ModelName : null,
            overview,
            points,
            results,
            notes,
            DateTimeOffset.Now);

        try
        {
            Directory.CreateDirectory(outputFolder);
            var path = SummaryHtml.UniquePath(outputFolder, SummaryHtml.FileName(title, source.VideoId));
            await File.WriteAllTextAsync(path, SummaryHtml.Render(document), new UTF8Encoding(false), cancel).ConfigureAwait(false);
            var done = SummaryCopy.Done(Path.GetFileName(path));
            // Without any AI text this must not read as a finished summary: the first note is then the reason, and it says what was saved.
            var status = summaries.All(text => text is null) ? notes[0]
                : notes.Count == 0 ? done
                : $"{done} · {notes[0]}";
            return new SummaryRunResult(true, status, path, notes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return SummaryRunResult.Fail(SummaryCopy.WriteFailed);
        }
    }

    private sealed record TranscriptResult(IReadOnlyList<SubtitleLine> Lines, string SourceLabel, string? Title, string? Error);

    private async Task<TranscriptResult> GetTranscriptAsync(SummarySource source, Action<string, double?> progress, CancellationToken cancel)
    {
        string? title = null;
        string? error = null;
        if (source.IsYouTube)
        {
            if (environment.FetchYouTube is { } fetch)
            {
                var fetched = await Task.Run(() => fetch(source.VideoId!, cancel), cancel).ConfigureAwait(false);
                if (fetched.Success)
                {
                    return new TranscriptResult(fetched.Lines, fetched.SourceLabel ?? TranscriptDocument.SourceManual, fetched.Title, null);
                }

                title = fetched.Title;
                error = fetched.Status;
                if (!fetched.NoSubtitles)
                {
                    return new TranscriptResult([], "", title, error);
                }
            }
        }
        else if (source.LocalPath is { } path)
        {
            var local = await LocalSubtitlesAsync(path, source.SubtitlePath, cancel).ConfigureAwait(false);
            if (local is not null)
            {
                return new TranscriptResult(local.Value.Lines, local.Value.Label, null, null);
            }
        }

        var spoken = await SpeechAsync(source, progress, cancel).ConfigureAwait(false);
        return spoken.Lines.Count > 0
            ? new TranscriptResult(spoken.Lines, TranscriptDocument.SourceTranscript, title, null)
            : new TranscriptResult([], "", title, spoken.Error ?? error);
    }

    private async Task<(IReadOnlyList<SubtitleLine> Lines, string Label)?> LocalSubtitlesAsync(string path, string? showing, CancellationToken cancel)
    {
        var tracks = SubtitleLocator.FindAllTracks(path);
        var chosen = showing ?? SubtitleLocator.PreferPrimary(tracks) ?? tracks.FirstOrDefault();
        if (chosen is not null)
        {
            var parsed = SubtitleParser.ParseFile(chosen);
            var lines = parsed.Cues
                .Select(cue => new SubtitleLine(cue.Start.TotalSeconds, cue.Text))
                .ToList();
            if (lines.Count > 0)
            {
                return (lines, "출처: 자막 파일");
            }
        }

        if (environment.Ffmpeg is { } ffmpeg)
        {
            var folder = Path.Combine(environment.TempRoot, "ieseo-embedded-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                var output = Path.Combine(folder, "embedded.srt");
                var run = await environment.Tools.RunAsync(
                    ffmpeg,
                    ["-hide_banner", "-loglevel", "error", "-y", "-i", path, "-map", "0:s:0", "-c:s", "srt", output],
                    cancel,
                    timeout: TimeSpan.FromMinutes(2)).ConfigureAwait(false);
                if (run.Cancelled)
                {
                    throw new OperationCanceledException(cancel);
                }

                if (run.Success && File.Exists(output))
                {
                    var lines = SubtitleText.ToLines(await File.ReadAllTextAsync(output, Encoding.UTF8, cancel).ConfigureAwait(false), "srt", dedupe: false);
                    if (lines.Count > 0)
                    {
                        return (lines, "출처: 내장 자막");
                    }
                }
            }
            finally
            {
                TryDelete(folder);
            }
        }

        return null;
    }

    private async Task<(IReadOnlyList<SubtitleLine> Lines, string? Error)> SpeechAsync(
        SummarySource source,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        if (environment.Ffmpeg is not { } ffmpeg)
        {
            return ([], SummaryCopy.SpeechNeedsFfmpeg);
        }

        if (environment.WhisperProgram is not { } program)
        {
            return ([], SummaryCopy.WhisperMissing);
        }

        if (!WhisperModel.ModelReady(environment.ModelPath))
        {
            if (!await environment.ConfirmModelDownload(cancel).ConfigureAwait(false))
            {
                return ([], SummaryCopy.ModelDeclined);
            }

            var report = new Progress<double>(fraction => progress(SummaryCopy.StageModel, fraction));
            if (!await environment.DownloadModel(report, cancel).ConfigureAwait(false))
            {
                return ([], SummaryCopy.ModelDownloadFailed);
            }
        }

        var transcriber = new WhisperTranscriber(environment.Tools, ffmpeg, environment.YtDlp, new WhisperPaths(program, environment.ModelPath));
        return await transcriber.TranscribeAsync(source.LocalPath, source.VideoId, environment.TempRoot, progress, cancel).ConfigureAwait(false);
    }

    private async Task<(string? Overview, IReadOnlyList<string> Points)> SummariseAsync(
        ISummaryModel model,
        string title,
        IReadOnlyList<TranscriptSection> sections,
        string?[] headings,
        string?[] summaries,
        List<string> notes,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        var failures = 0;
        for (var i = 0; i < sections.Count; i++)
        {
            progress(SummaryCopy.StageSummary, (double)i / sections.Count);
            if (failures >= GiveUpAfterModelFailures)
            {
                break;
            }

            try
            {
                var answer = await model.CompleteAsync(SummaryPrompts.System, SummaryPrompts.Section(title, sections[i]), cancel).ConfigureAwait(false);
                var parsed = SummaryPrompts.ParseSection(answer);
                if (parsed.Summary.Length > 0)
                {
                    headings[i] = parsed.Heading;
                    summaries[i] = parsed.Summary;
                    failures = 0;
                    continue;
                }

                failures++;
            }
            catch (SummaryModelException)
            {
                failures++;
            }
        }

        if (summaries.Any(text => text is null))
        {
            notes.Add(summaries.All(text => text is null) ? SummaryCopy.NothingSummarised : SummaryCopy.OllamaFailed);
        }

        var parts = new List<(TranscriptSection, string?, string)>();
        for (var i = 0; i < sections.Count; i++)
        {
            if (summaries[i] is { } text)
            {
                parts.Add((sections[i], headings[i], text));
            }
        }

        if (parts.Count == 0)
        {
            return (null, []);
        }

        if (parts.Count == 1)
        {
            // One section: its own summary is the whole story, an overview would only repeat it.
            return (null, []);
        }

        progress(SummaryCopy.StageOverview, null);
        try
        {
            var answer = await model.CompleteAsync(SummaryPrompts.System, SummaryPrompts.Overview(title, parts), cancel).ConfigureAwait(false);
            var parsed = SummaryPrompts.ParseOverview(answer);
            return (parsed.Overview.Length > 0 ? parsed.Overview : null, parsed.Points);
        }
        catch (SummaryModelException)
        {
            if (!notes.Contains(SummaryCopy.OllamaFailed))
            {
                notes.Add(SummaryCopy.OllamaFailed);
            }

            return (null, []);
        }
    }

    private async Task<byte[]?[]> TakeFramesAsync(
        SummarySource source,
        IReadOnlyList<TranscriptSection> sections,
        double duration,
        List<string> notes,
        Action<string, double?> progress,
        CancellationToken cancel)
    {
        var frames = new byte[]?[sections.Count];
        if (environment.Frames is not { } extractor)
        {
            notes.Add(SummaryCopy.NoFfmpeg);
            return frames;
        }

        var input = source.LocalPath;
        if (input is null)
        {
            input = await StreamUrlAsync(source.VideoId, cancel).ConfigureAwait(false);
            if (input is null)
            {
                notes.Add(SummaryCopy.FramesFailed);
                return frames;
            }
        }

        var missed = 0;
        for (var i = 0; i < sections.Count; i++)
        {
            progress(SummaryCopy.StageFrames, (double)i / sections.Count);
            frames[i] = await extractor.ExtractAsync(input, TranscriptSections.FrameTime(sections[i], duration), cancel).ConfigureAwait(false);
            if (frames[i] is null)
            {
                missed++;
            }
        }

        if (missed > 0)
        {
            notes.Add(SummaryCopy.FramesFailed);
        }

        return frames;
    }

    private async Task<string?> StreamUrlAsync(string? videoId, CancellationToken cancel)
    {
        if (string.IsNullOrEmpty(videoId) || string.IsNullOrWhiteSpace(environment.YtDlp))
        {
            return null;
        }

        var run = await environment.Tools.RunAsync(
            environment.YtDlp,
            ["--ignore-config", "--no-playlist", "--no-warnings", "-g", "-f", "b[height<=480]/b/bv*[height<=480]", YouTubeUrl.WatchUrl(videoId)],
            cancel,
            timeout: TimeSpan.FromMinutes(2)).ConfigureAwait(false);
        if (run.Cancelled)
        {
            throw new OperationCanceledException(cancel);
        }

        return run.Success
            ? run.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .FirstOrDefault(line => line.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            : null;
    }

    private static void TryDelete(string folder)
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

/// <summary>Builds the model client from the settings: local address only, wanted model or the first installed.</summary>
public static class SummaryModelResolver
{
    public static async Task<(ISummaryModel? Model, string? Note)> ResolveAsync(
        HttpClient http,
        string? address,
        string? wantedModel,
        CancellationToken cancel)
    {
        var uri = OllamaClient.ParseLocalAddress(address);
        if (uri is null)
        {
            return (null, SummaryCopy.RemoteOllamaRefused);
        }

        var probe = await new OllamaClient(http, uri, wantedModel ?? OllamaClient.DefaultModel).ProbeAsync(cancel).ConfigureAwait(false);
        if (!probe.Reachable)
        {
            return (null, SummaryCopy.OllamaOff);
        }

        var name = OllamaClient.PickModel(wantedModel, probe.Models);
        return name is null ? (null, SummaryCopy.OllamaNoModel) : (new OllamaClient(http, uri, name), null);
    }
}
