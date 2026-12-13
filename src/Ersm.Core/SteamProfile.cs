using System.Globalization;

namespace Ersm.Core;

public sealed record SteamProfile(ulong SteamId, string FilePath)
{
    internal static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EldenRing");

    public static IReadOnlyList<SteamProfile> Discover(string? root = null)
    {
        root ??= DefaultRoot;
        if (!Directory.Exists(root))
            return [];

        var profiles = new List<SteamProfile>();
        foreach (var folder in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            if (!ulong.TryParse(Path.GetFileName(folder), NumberStyles.None, CultureInfo.InvariantCulture, out var id)
                || id == 0)
                continue;

            string path = Path.Combine(folder, "ER0000.sl2");
            if (File.Exists(path))
                profiles.Add(new SteamProfile(id, path));
        }
        return profiles;
    }
}
