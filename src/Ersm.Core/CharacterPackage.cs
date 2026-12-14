using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record PackagePreview(string Destination, SaveRoster Current, string Before, string PackagePath,
    string PackageHash, SaveSlot Incoming)
{
    public int? SuggestedSlot => Current.Slots.FirstOrDefault(s => s.Character == null)?.Number;
}

public sealed partial class SaveEditor
{
    public void ExportPackage(string expectedHash, int slot, string output)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");
        string full = NewExportPath(output);
        using var source = File.OpenRead(_profile.FilePath);
        var selected = ReadCurrent(expectedHash).Slots[slot - 1];
        if (selected.Character == null) throw new InvalidDataException("Choose an occupied slot.");
        var payload = CharacterCopy.Extract(source, selected, SteamId);
        string temp = TemporaryPath(full);
        try
        {
            string hash = CharacterPackage.Write(temp, SteamId, payload);
            using (var check = File.OpenRead(temp))
            {
                var decoded = CharacterPackage.Read(check, SteamId, out string verified);
                if (decoded.Slot != payload.Slot || hash != verified)
                    throw new InvalidDataException("Character package verification failed.");
            }
            File.Move(temp, full);
        }
        finally { File.Delete(temp); }
    }

    public PackagePreview PreviewPackage(string path, string expectedHash)
    {
        using var file = File.OpenRead(path);
        var data = CharacterPackage.Read(file, SteamId, out string hash);
        var current = ReadCurrent(expectedHash);
        return new(_profile.FilePath, current, expectedHash, file.Name, hash, data.Slot);
    }

    public void ExportCharacter(PackagePreview preview, int slot, string output, bool confirmed, bool replace) =>
        ExportCharacter(preview, slot, output, confirmed, replace, GameProcess.Check);

    public void ApplyCharacter(PackagePreview preview, int slot, bool confirmed, bool replace) =>
        WriteCharacter(preview, slot, null, confirmed, replace, GameProcess.Check);

    internal void ExportCharacter(PackagePreview preview, int slot, string output, bool confirmed, bool replace,
        Func<GameState> game) =>
        WriteCharacter(preview, slot, NewExportPath(output), confirmed, replace, game);

    internal void WriteCharacter(PackagePreview preview, int slot, string? output, bool confirmed, bool replace,
        Func<GameState> game)
    {
        if (!confirmed || slot is < 1 or > SlotCount || preview.Destination != _profile.FilePath
            || preview.Current.SteamId != SteamId || preview.Current.Version != 260)
            throw new InvalidDataException("Confirm an import into a compatible Steam save.");
        using var input = File.OpenRead(preview.PackagePath);
        var data = CharacterPackage.Read(input, SteamId, out string hash);
        if (preview.PackageHash != hash || preview.Incoming != data.Slot)
            throw new InvalidDataException("The package changed. Open it again to review the character.");
        WriteVerified(preview.Before, output, game, (current, temp) =>
        {
            if (current.Slots[slot - 1].Character != null && !replace)
                throw new InvalidDataException("Confirm replacement of the occupied slot.");
            return CharacterCopy.Stage(data, SteamId, _profile.FilePath, slot, temp);
        });
    }
}

internal sealed record CharacterPayload(SaveSlot Slot, byte[] Entry, byte[] Profile);

// ERSMCHAR v1: fixed little-endian header, one checksummed PC entry, one profile,
// then SHA-256 over all preceding bytes.
internal static class CharacterPackage
{
    private const int HeaderBytes = 36;
    private const int Size = HeaderBytes + CharacterSize + ProfileSize + SHA256.HashSizeInBytes;

    internal static string Write(string path, ulong steamId, CharacterPayload data)
    {
        Span<byte> bytes = new byte[Size];
        "ERSMCHAR"u8.CopyTo(bytes);
        WriteUInt32LittleEndian(bytes[8..], 1);
        WriteUInt32LittleEndian(bytes[12..], 260);
        WriteUInt64LittleEndian(bytes[16..], steamId);
        WriteInt32LittleEndian(bytes[24..], data.Slot.Number);
        WriteInt32LittleEndian(bytes[28..], CharacterSize);
        WriteInt32LittleEndian(bytes[32..], ProfileSize);
        data.Entry.CopyTo(bytes[HeaderBytes..]);
        data.Profile.CopyTo(bytes[(HeaderBytes + CharacterSize)..]);
        SHA256.HashData(bytes[..^32], bytes[^32..]);
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(bytes);
        output.Flush(flushToDisk: true);
        return Convert.ToHexStringLower(bytes[^32..]);
    }

    internal static CharacterPayload Read(FileStream file, ulong steamId, out string hash)
    {
        if (file.Length != Size) throw new InvalidDataException("Unexpected character package size.");
        Span<byte> bytes = new byte[Size];
        file.ReadExactly(bytes);
        int number = ReadInt32LittleEndian(bytes[24..]);
        if (!bytes[..8].SequenceEqual("ERSMCHAR"u8) || ReadUInt32LittleEndian(bytes[8..]) != 1
            || ReadUInt32LittleEndian(bytes[12..]) != 260 || number is < 1 or > SlotCount
            || ReadInt32LittleEndian(bytes[28..]) != CharacterSize || ReadInt32LittleEndian(bytes[32..]) != ProfileSize)
            throw new InvalidDataException("Unsupported character package format or save version.");
        if (ReadUInt64LittleEndian(bytes[16..]) != steamId)
            throw new InvalidDataException("This character belongs to another Steam account.");
        var entry = bytes.Slice(HeaderBytes, CharacterSize);
        var profile = bytes.Slice(HeaderBytes + CharacterSize, ProfileSize);
        if (!bytes[^32..].SequenceEqual(SHA256.HashData(bytes[..^32]))
            || !entry[..16].SequenceEqual(MD5.HashData(entry[16..])))
            throw new InvalidDataException("Character package or slot checksum mismatch.");
        CharacterCopy.ValidateSlot(entry, steamId, true);
        hash = Convert.ToHexStringLower(bytes[^32..]);
        return new(new SaveSlot(number, SaveReader.ReadCharacter(profile)), entry.ToArray(), profile.ToArray());
    }
}
