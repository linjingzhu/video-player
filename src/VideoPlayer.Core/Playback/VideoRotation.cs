namespace VideoPlayer.Core.Playback;

public static class VideoRotation
{
    public static int Normalize(int degrees)
    {
        var wrapped = degrees % 360;
        if (wrapped < 0)
        {
            wrapped += 360;
        }

        return wrapped - (wrapped % 90);
    }

    public static int NextQuarter(int degrees) => Normalize(degrees + 90);
}
