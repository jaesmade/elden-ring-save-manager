using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.BackupFiles;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record PackagePreview(string Destination, SaveRoster Current, string Before, string PackagePath,
    string PackageHash, SaveSlot Incoming)
{
    public int? SuggestedSlot => Current.Slots.FirstOrDefault(s => s.Character == null)?.Number;
}

public sealed partial class BackupStore
{
    public void ExportPackage(BackupRecord selected, string output)
    {
        if (selected.Checkpoint == null || selected.SaveVersion != 260 || selected.SteamId != SteamId)
            throw new InvalidDataException("Choose a version 260 checkpoint from this account.");
        string full = NewExportPath(output);
        using var accountLock = Lock();
        RequireRecord(selected);
        using var source = File.OpenRead(Snapshot(selected.Sha256));
        Verify(selected);
        var payload = CharacterCopy.Extract(source, selected);
        string temp = TemporaryPath(Path.GetDirectoryName(full)!);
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

    public PackagePreview PreviewPackage(string path)
    {
        using var file = File.OpenRead(path);
        var data = CharacterPackage.Read(file, SteamId, out string hash);
        var current = SaveReader.ReadWithHash(_profile.FilePath, out string before, SteamId);
        if (current.Version != 260)
            throw new InvalidDataException("Choose a version 260 Steam save to import this character.");
        return new(_profile.FilePath, current, before, file.Name, hash, data.Slot);
    }

    public void ExportCharacter(PackagePreview preview, int slot, string output, bool confirmed) =>
        ExportCharacter(preview, slot, output, confirmed, GameProcess.Check);

    internal void ExportCharacter(PackagePreview preview, int slot, string output, bool confirmed, Func<GameState> game)
    {
        if (!confirmed || slot is < 1 or > SlotCount || preview.Destination != _profile.FilePath
            || preview.Current.SteamId != SteamId || preview.Current.Version != 260)
            throw new InvalidDataException("Confirm an import into a compatible Steam save.");
        string full = NewExportPath(output);
        using var input = File.OpenRead(preview.PackagePath);
        var data = CharacterPackage.Read(input, SteamId, out string hash);
        if (preview.PackageHash != hash || preview.Incoming != data.Slot)
            throw new InvalidDataException("The package changed. Open it again to review the character.");
        WriteVerified(new ImportChange(data, slot), preview.Before, game, export: full);
    }
}

internal sealed record CharacterPayload(SaveSlot Slot, byte[] Entry, byte[] Profile);

// ERSMCHAR v1: fixed little-endian header, one checksummed PC entry, one profile,
// then SHA-256 over all preceding bytes. No snapshot path, labels or other slots.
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
