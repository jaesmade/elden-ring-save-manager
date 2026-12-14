using System.Security.Cryptography;

namespace Ersm.Core;

/// <summary>Exports edits, with explicit in-place operations for a selected Steam profile.</summary>
public sealed partial class SaveEditor(SteamProfile profile)
{
    private readonly SteamProfile _profile = profile;
    private readonly string? _steamRoot;
    public bool CanApply => _steamRoot != null;

    public static SaveEditor ForSteamProfile(SteamProfile profile) => new(profile, SteamProfile.DefaultRoot);

    internal SaveEditor(SteamProfile profile, string steamRoot) : this(profile)
    {
        string expected = Path.Combine(steamRoot, profile.SteamId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            "ER0000.sl2");
        if (Path.IsPathFullyQualified(profile.FilePath) &&
            string.Equals(profile.FilePath, expected, StringComparison.OrdinalIgnoreCase))
            _steamRoot = steamRoot;
    }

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

    // Only the explicit Apply operations can pass a null destination. Export paths
    // must pass NewExportPath first, even if the user picks their existing save.
    private void WriteVerified(string before, string? export, Func<GameState> game,
        Func<SaveRoster, string, string> stage, Action? afterStage = null)
    {
        if (export == null) RequireSteamTarget();
        RequireClosed(game);
        string temp = TemporaryPath(export ?? _profile.FilePath);
        try
        {
            string hash;
            // Keep the baseline stable across validation, editing and byte comparison.
            using (File.OpenRead(_profile.FilePath))
                hash = stage(ReadCurrent(before), temp);

            afterStage?.Invoke();
            RequireHash(temp, hash);
            if (export == null)
                ApplyVerified(temp, before, hash, game);
            else
            {
                RequireHash(_profile.FilePath, before);
                RequireClosed(game);
                File.Move(temp, export);
            }
        }
        finally { File.Delete(temp); }
    }

    private void RequireSteamTarget()
    {
        if (_steamRoot == null)
            throw new InvalidDataException("Select a Steam profile to apply edits in place.");
        foreach (var path in new[] { _steamRoot, Path.GetDirectoryName(_profile.FilePath)!, _profile.FilePath })
            if (File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Cannot replace a linked Steam save or folder.");
    }

    private void ApplyVerified(string temp, string before, string after, Func<GameState> game)
    {
        string path = _profile.FilePath;
        using var mutex = new Mutex(false, $"ERSM-Steam-{SteamId}");
        try
        {
            if (!mutex.WaitOne(0)) throw new IOException("Another editor is applying a change. Refresh and try again.");
        }
        catch (AbandonedMutexException) { /* We now own the lock. Revalidate the save below. */ }
        try
        {
            RequireSteamTarget();
            RequireClosed(game);
            using var original = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            RequireHash(path, before);
            // Keep the displaced file until both sides of the replacement have been verified.
            string displaced = $"{path}.{Guid.NewGuid():N}.previous";
            try
            {
                File.Replace(temp, path, displaced);
                RequireHash(displaced, before);
                ReadCurrent(after);
                File.Delete(displaced);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                if (File.Exists(displaced))
                    throw new IOException($"Check the Steam save before playing. The previous file is at {displaced}", ex);
                throw;
            }
        }
        finally { mutex.ReleaseMutex(); }
    }

    private static string TemporaryPath(string output) =>
        Path.Combine(Path.GetDirectoryName(output)!, $"{Guid.NewGuid():N}.tmp");
}
