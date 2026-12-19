namespace VideoPlayer.Uninstall;

/// <summary>
/// <c>--quiet</c> (or <c>/S</c>) shows no dialog and does not ask; the resume
/// records and settings are then kept unless <c>--purge-data</c> is also given.
/// <c>--relocated &lt;folder&gt;</c> is passed by the first run to its temp copy.
/// </summary>
public sealed record UninstallOptions(bool Quiet, bool PurgeData, string? RelocatedInstallDirectory)
{
    public const string QuietFlag = "--quiet";
    public const string PurgeDataFlag = "--purge-data";
    public const string RelocatedFlag = "--relocated";

    public static UninstallOptions Parse(IReadOnlyList<string> args)
    {
        var quiet = false;
        var purge = false;
        string? relocated = null;
        for (var i = 0; i < args.Count; i++)
        {
            var arg = args[i];
            if (arg.Equals(QuietFlag, StringComparison.OrdinalIgnoreCase) || arg.Equals("/S", StringComparison.OrdinalIgnoreCase))
            {
                quiet = true;
            }
            else if (arg.Equals(PurgeDataFlag, StringComparison.OrdinalIgnoreCase))
            {
                purge = true;
            }
            else if (arg.Equals(RelocatedFlag, StringComparison.OrdinalIgnoreCase) && i + 1 < args.Count)
            {
                relocated = args[++i];
            }
        }

        return new UninstallOptions(quiet, purge, relocated);
    }
}
