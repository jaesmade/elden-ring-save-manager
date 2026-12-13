using System.Globalization;

namespace Ersm.Core;

public sealed record SteamProfile(ulong SteamId, string FilePath)
{
    private static string DefaultRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EldenRing");

    // Stored history must remain available even if Steam removes the account folder.
    public static IEnumerable<SteamProfile> WithHistory(string? root = null, string? storage = null)
    {
        root ??= DefaultRoot;
        storage ??= BackupStore.DefaultRoot;
        var seen = new HashSet<ulong>();
        foreach (var profile in Discover(root))
            if (seen.Add(profile.SteamId)) yield return profile;
        if (!Directory.Exists(storage)) yield break;
        foreach (string folder in Directory.EnumerateDirectories(storage))
        {
            string name = Path.GetFileName(folder);
            if (ulong.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id)
                && id != 0 && name == id.ToString(CultureInfo.InvariantCulture)
                && Directory.Exists(Path.Combine(folder, "records")) && seen.Add(id))
                yield return new(id, Path.Combine(root, name, "ER0000.sl2"));
        }
    }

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
