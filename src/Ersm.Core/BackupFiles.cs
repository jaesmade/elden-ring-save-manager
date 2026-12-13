using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ersm.Core;

internal static class BackupFiles
{
    private static readonly JsonSerializerOptions Json = new()
    {
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    internal static T ReadJson<T>(string path) where T : class
    {
        using var input = File.OpenRead(path);
        return JsonSerializer.Deserialize<T>(input, Json)
            ?? throw new InvalidDataException("Empty backup metadata.");
    }

    internal static void WriteJson<T>(string path, T value, bool overwrite = false)
    {
        string temp = TemporaryPath(Directory.CreateDirectory(Path.GetDirectoryName(path)!).FullName);
        try
        {
            using (var output = NewFile(temp))
            {
                JsonSerializer.Serialize(output, value, Json);
                output.Flush(flushToDisk: true);
            }
            File.Move(temp, path, overwrite);
        }
        finally { File.Delete(temp); }
    }

    internal static string TemporaryPath(string folder) => Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");

    private static FileStream NewFile(string path) =>
        new(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);

    private static FileStream OpenSource(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete,
            81920, FileOptions.SequentialScan);

    internal static string Hash(string path)
    {
        using var file = OpenSource(path);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }

    internal static void Copy(string source, string temp)
    {
        using var input = OpenSource(source);
        using var output = NewFile(temp);
        input.CopyTo(output);
        output.Flush(flushToDisk: true);
    }

    internal static bool IsHash(string? value) =>
        value is { Length: 64 } && value.All(char.IsAsciiHexDigitLower);

    internal static bool IsFileError(Exception ex) =>
        ex is IOException or UnauthorizedAccessException or InvalidDataException or JsonException;
}
