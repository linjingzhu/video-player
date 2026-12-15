namespace VideoPlayer.Core.Playback;

/// <summary>
/// Runs a command once and remembers the answer by its arguments, so a pass done on a worker thread
/// can be replayed on the UI thread without starting yt-dlp again. A command that throws is remembered
/// as a failed run.
/// </summary>
public sealed class RecordingYouTubeProcess(IYouTubeTextProcess inner) : IYouTubeTextProcess
{
    private readonly Dictionary<string, (int ExitCode, string Output)> _answers = new(StringComparer.Ordinal);

    public int RunCount { get; private set; }

    public (int ExitCode, string Output) Run(string executable, IReadOnlyList<string> arguments)
    {
        var key = string.Join('\n', arguments);
        if (_answers.TryGetValue(key, out var known))
        {
            return known;
        }

        RunCount++;
        (int ExitCode, string Output) answer;
        try
        {
            answer = inner.Run(executable, arguments);
        }
        catch (Exception)
        {
            answer = (-1, "");
        }

        _answers[key] = answer;
        return answer;
    }
}
