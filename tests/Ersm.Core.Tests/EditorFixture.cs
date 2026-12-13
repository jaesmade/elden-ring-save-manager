using System.Security.Cryptography;

namespace Ersm.Core.Tests;

public abstract class EditorFixture : IDisposable
{
    protected readonly DirectoryInfo Root = Directory.CreateTempSubdirectory("ersm-editor-");
    protected readonly SteamProfile Profile;
    protected readonly SampleSave Save = new();
    protected readonly SaveEditor Editor;
    protected string Destination => Path.Combine(Root.FullName, "export.sl2");
    protected string CurrentHash => Hash(Profile.FilePath);
    protected static GameState Closed() => GameState.Closed;

    protected EditorFixture()
    {
        var folder = Root.CreateSubdirectory("game/76561198000000001");
        Save.SetCharacter(1, "Mira", 128, 120);
        Save.Write(Path.Combine(folder.FullName, "ER0000.sl2"));
        Profile = SteamProfile.Discover(folder.Parent!.FullName).Single();
        Editor = new SaveEditor(Profile);
    }

    protected static string Hash(string path)
    {
        using var file = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    public void Dispose() => Root.Delete(recursive: true);
}
