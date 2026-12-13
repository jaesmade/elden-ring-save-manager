using System.Security.Cryptography;

namespace Ersm.Core;

/// <summary>Edits a verified Steam save by publishing a separate file.</summary>
public sealed partial class SaveEditor(SteamProfile profile)
{
    private readonly SteamProfile _profile = profile;
    public ulong SteamId => _profile.SteamId;
    public string SaveFileName
    {
        get
        {
            string name = Path.GetFileName(_profile.FilePath);
            if (name.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                name = Path.GetFileNameWithoutExtension(name);
            return name.EndsWith(".sl2", StringComparison.OrdinalIgnoreCase) ? name : name + ".sl2";
        }
    }

    private SaveRoster ReadCurrent(string expectedHash)
    {
        var current = SaveReader.ReadWithHash(_profile.FilePath, out string hash, SteamId);
        if (hash != expectedHash || current.Version != 260)
            throw new InvalidDataException("Refresh and select an unchanged version 260 save.");
        return current;
    }

    private static void RequireHash(string path, string expected)
    {
        using var file = File.OpenRead(path);
        if (Convert.ToHexStringLower(SHA256.HashData(file)) != expected)
            throw new InvalidDataException("The file changed. Refresh and review the edit again.");
    }

    private static void RequireClosed(Func<GameState> game)
    {
        if (game() != GameState.Closed)
            throw new InvalidDataException("Close Elden Ring and wait for Steam Cloud to finish syncing.");
    }

    private static string NewExportPath(string output)
    {
        string full = Path.GetFullPath(output);
        if (File.Exists(full) || Directory.Exists(full))
            throw new IOException("Choose a new file. Existing files cannot be replaced.");
        for (var folder = Directory.GetParent(full); folder != null; folder = folder.Parent)
        {
            if (folder.FullName.Equals(SteamProfile.DefaultRoot, StringComparison.OrdinalIgnoreCase)
                || folder.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Choose a regular folder outside the EldenRing save directory.");
        }
        return full;
    }

    private void WriteVerified(string before, string output, Func<GameState> game,
        Func<SaveRoster, string, string> stage, Action? afterStage = null)
    {
        string full = NewExportPath(output);
        RequireClosed(game);
        string temp = TemporaryPath(full);
        try
        {
            string hash;
            // Keep the baseline stable across validation, editing and byte comparison.
            using (File.OpenRead(_profile.FilePath))
                hash = stage(ReadCurrent(before), temp);

            afterStage?.Invoke();
            RequireHash(temp, hash);
            RequireHash(_profile.FilePath, before);
            RequireClosed(game);
            File.Move(temp, full);
        }
        finally { File.Delete(temp); }
    }

    private static string TemporaryPath(string output) =>
        Path.Combine(Path.GetDirectoryName(output)!, $"{Guid.NewGuid():N}.tmp");
}
