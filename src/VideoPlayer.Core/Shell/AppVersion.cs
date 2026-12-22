using System.Reflection;

namespace VideoPlayer.Core.Shell;

/// <summary>The version the 단축키 sheet shows: the number, and the commit it was built from when the build knows it.</summary>
public static class AppVersion
{
    private const int CommitLength = 7;

    public static string Of(Assembly assembly)
        => Format(assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

    /// <param name="informational">"0.5.0+1e3fefb77aa4…", as the .NET SDK writes it.</param>
    public static string Format(string? informational)
    {
        if (string.IsNullOrWhiteSpace(informational))
        {
            return "";
        }

        var parts = informational.Trim().Split('+', 2);
        var commit = parts.Length == 2 ? parts[1] : "";
        return commit.Length < CommitLength
            ? string.Format(UiCopy.VersionLabel, parts[0])
            : string.Format(UiCopy.VersionLabel, $"{parts[0]} ({commit[..CommitLength]})");
    }
}
