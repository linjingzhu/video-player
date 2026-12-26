namespace VideoPlayer.Core.Playback;

public readonly record struct MediaSubtitleTrack(
    int Id,
    string? Language,
    string? Title,
    bool Embedded);

/// <summary>Ids count from 1 in file order, the way mpv numbers them.</summary>
public readonly record struct MediaAudioTrack(
    int Id,
    string? Language,
    string? Title,
    string? Codec,
    int Channels);
