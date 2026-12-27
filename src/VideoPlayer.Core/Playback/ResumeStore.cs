using System.Text.Json;
using VideoPlayer.Core.Safety;

namespace VideoPlayer.Core.Playback;

public sealed class ResumeStore
{
    private readonly Dictionary<string, ResumeEntry> _entries = new(StringComparer.Ordinal);
    private ContinueWatching? _continue;
    private string? _dismissedKey;

    public IReadOnlyDictionary<string, ResumeEntry> Entries => _entries;

    public ContinueWatching? Continue => _continue;

    /// <summary>Takes the 이어보기 row away. The saved position stays, and the video still playing does not bring the row back until something is opened.</summary>
    /// <param name="playingKey">Also keeps the video that is playing from getting a row of its own.</param>
    public void DismissContinue(string? playingKey = null)
    {
        _dismissedKey = playingKey ?? _continue?.Key;
        _continue = null;
    }

    public void AllowContinue() => _dismissedKey = null;

    /// <summary>Brings a dismissed 이어보기 row back, unless another video has taken its place or it was watched to the end since.</summary>
    public void RestoreContinue(ContinueWatching removed)
    {
        _dismissedKey = null;
        if (FindKey(removed.Key) is { Completed: false })
        {
            _continue ??= removed;
        }
    }

    /// <summary>Goes up with every saved position, so a view knows when to read the entries again.</summary>
    public int Revision { get; private set; }

    /// <param name="title">The name to show for an address that does not name its video. Null keeps the one already known.</param>
    public void Apply(CheckpointResult result, string? title = null)
    {
        _entries[result.Current.Key] = result.Current;
        Revision++;
        if (!result.CurrentCompleted)
        {
            if (result.Current.Key == _dismissedKey)
            {
                return;
            }

            _continue = new ContinueWatching(
                result.Current.Path,
                result.Current.Size,
                result.Current.PositionSeconds,
                result.Current.Key,
                title ?? (_continue?.Key == result.Current.Key ? _continue.Title : null));
            return;
        }

        if (_continue?.Key == result.Current.Key)
        {
            _continue = null;
        }
    }

    public ResumeEntry? Find(string path, long size)
        => FindKey(ResumeKey.From(path, size));

    public ResumeEntry? Find(MediaIdentity identity)
        => FindKey(identity.Key);

    public ResumeEntry? FindUrl(string url)
        => FindKey(ResumeKey.FromUrl(url));

    public double PositionOrZero(string path, long size)
        => Find(path, size) is { Completed: false } entry ? entry.PositionSeconds : 0;

    public double PositionOrZero(MediaIdentity identity)
        => Find(identity) is { Completed: false } entry ? entry.PositionSeconds : 0;

    private ResumeEntry? FindKey(string key)
        => _entries.TryGetValue(key, out var entry) ? entry : null;

    public string ToJson()
    {
        var state = new ResumeState
        {
            Entries = [.. _entries.Values],
            Continue = _continue
        };
        return JsonSerializer.Serialize(state, JsonOptions);
    }

    public static ResumeStore FromJson(string? json)
    {
        var store = new ResumeStore();
        if (string.IsNullOrWhiteSpace(json))
        {
            return store;
        }

        ResumeState? state;
        try
        {
            state = JsonSerializer.Deserialize<ResumeState>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return store;
        }

        if (state?.Entries is null)
        {
            return store;
        }

        foreach (var entry in state.Entries)
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Key) || string.IsNullOrWhiteSpace(entry.Path))
            {
                continue;
            }

            if (OpenUrlRules.IsAcceptedHttpUrl(entry.Path))
            {
                var expected = ResumeKey.FromUrl(entry.Path);
                if (!string.Equals(entry.Key, expected, StringComparison.Ordinal))
                {
                    continue;
                }

                store._entries[entry.Key] = entry;
                continue;
            }

            if (LooksLikeNonFileUri(entry.Path)
                || PathValidator.IsRemoteUri(entry.Path)
                || PathValidator.LooksLikeUnc(entry.Path))
            {
                continue;
            }

            store._entries[entry.Key] = entry;
        }

        if (state.Continue is { Key: not null, Path: not null } pointer && store._entries.ContainsKey(pointer.Key))
        {
            store._continue = pointer;
        }

        return store;
    }

    private static bool LooksLikeNonFileUri(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var trimmed = path.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal))
        {
            return true;
        }

        var colon = trimmed.IndexOf(':');
        return colon > 1 && Uri.CheckSchemeName(trimmed[..colon]);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    private sealed class ResumeState
    {
        public List<ResumeEntry> Entries { get; set; } = [];
        public ContinueWatching? Continue { get; set; }
    }
}

public sealed record ContinueWatching(string Path, long Size, double PositionSeconds, string Key, string? Title = null);
