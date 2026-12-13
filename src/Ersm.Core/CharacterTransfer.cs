using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record CharacterPreview(string Destination, BackupRecord Source, SaveRoster Current, string Before)
{
    public int? SuggestedSlot => Current.Slots.FirstOrDefault(s => s.Character == null)?.Number;
}

public sealed partial class BackupStore
{
    public CharacterPreview PreviewCharacter(BackupRecord source)
    {
        using var accountLock = Lock();
        if (source.Checkpoint == null || source.SteamId != SteamId || source.SaveVersion != 260)
            throw new InvalidDataException("Select a version 260 checkpoint from the destination Steam account.");
        VerifySelection(source);
        CharacterCopy.ValidateSource(Snapshot(source.Sha256), source);
        var current = SaveReader.ReadWithHash(_profile.FilePath, out string hash, SteamId);
        if (current.Version != source.SaveVersion)
            throw new InvalidDataException("The current save and checkpoint versions must match.");
        return new(_profile.FilePath, source, current, hash);
    }

    public void ExportCharacter(CharacterPreview preview, int slot, string output, bool confirmed) =>
        ExportCharacter(preview, slot, output, confirmed, GameProcess.Check);

    internal void ExportCharacter(CharacterPreview preview, int slot, string output, bool confirmed, Func<GameState> game)
    {
        ValidateTransfer(preview, slot, confirmed);
        WriteVerified(preview.Source, preview.Before, game, slot: slot, export: NewExportPath(output));
    }

    internal void ReplaceCharacterDisposable(CharacterPreview preview, int slot, bool confirmed, Func<GameState> game,
        Action<RecoveryStep>? checkpoint = null)
    {
        ValidateTransfer(preview, slot, confirmed);
        WriteVerified(preview.Source, preview.Before, game, slot: slot, checkpoint: checkpoint);
    }

    private void ValidateTransfer(CharacterPreview preview, int slot, bool confirmed)
    {
        if (!confirmed || slot is < 1 or > SlotCount || preview.Destination != _profile.FilePath
            || preview.Source.Checkpoint == null || preview.Source.SteamId != SteamId
            || preview.Current.SteamId != SteamId || preview.Source.SaveVersion != 260 || preview.Current.Version != 260)
            throw new InvalidDataException("Confirm a compatible same-account checkpoint and destination slot.");
    }
}

internal static class CharacterCopy
{
    private static int Entry(int number) => HeaderSize + (number - 1) * CharacterSize;
    private static int Flag(int number) => GlobalOffset + SummaryOffset + number - 1;
    private static int Profile(int number) => GlobalOffset + SummaryOffset + SlotCount + (number - 1) * ProfileSize;

    // The tail moves with the variable-length sections. For copies we only accept
    // the observed v260 BaseVersion tuple and a consistent embedded Steam owner.
    // Never patch a match or use it as an offset for writing character fields.
    private static void ValidateSlot(ReadOnlySpan<byte> entry, ulong steamId, bool occupied)
    {
        var data = entry[16..];
        uint version = ReadUInt32LittleEndian(data);
        if (!occupied && version == 0) return;
        if (version != 260)
            throw new InvalidDataException("The selected character slot is not version 260.");
        ReadOnlySpan<byte> marker = [4, 1, 0, 0, 4, 1, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0];
        bool matched = false;
        int offset;
        while ((offset = data.IndexOf(marker)) >= 0)
        {
            data = data[(offset + marker.Length)..];
            if (data.Length < 8) break;
            ulong owner = ReadUInt64LittleEndian(data);
            if (owner >> 32 != 0x01100001) continue;
            if (owner != steamId)
                throw new InvalidDataException("The selected slot contains a different Steam account.");
            matched = true;
        }
        if (!matched) throw new InvalidDataException("Cannot verify the selected slot's Steam account.");
    }

    internal static void ValidateSource(string path, BackupRecord source)
    {
        using var input = File.OpenRead(path);
        input.Position = Entry(source.Checkpoint!.Slot.Number);
        byte[] entry = new byte[CharacterSize];
        input.ReadExactly(entry);
        ValidateSlot(entry, source.SteamId, true);
    }

    internal static string Stage(string source, BackupRecord record, string baseline, int slot, string temp)
    {
        int from = record.Checkpoint!.Slot.Number;
        byte[] bytes = File.ReadAllBytes(baseline);
        var destination = bytes.AsSpan(Entry(slot), CharacterSize);
        ValidateSlot(destination, record.SteamId, bytes[Flag(slot)] == 1);
        using var input = File.OpenRead(source);
        input.Position = Entry(from);
        input.ReadExactly(destination);
        ValidateSlot(destination, record.SteamId, true);
        input.Position = Profile(from);
        input.ReadExactly(bytes.AsSpan(Profile(slot), ProfileSize));
        bytes[Flag(slot)] = 1;
        MD5.HashData(destination[16..], destination[..16]);
        MD5.HashData(bytes.AsSpan(GlobalOffset + 16, GlobalSize - 16), bytes.AsSpan(GlobalOffset, 16));

        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            output.Write(bytes);
            output.Flush(flushToDisk: true);
        }
        var roster = SaveReader.ReadWithHash(temp, out string hash, record.SteamId);
        if (roster.Slots[slot - 1].Character != record.Checkpoint.Slot.Character
            || hash != Convert.ToHexStringLower(SHA256.HashData(bytes)))
            throw new InvalidDataException("Staged character verification failed.");

        // Only the entry, global checksum, flag and one full profile may differ.
        byte[] before = File.ReadAllBytes(baseline);
        CheckRange(0, Entry(slot));
        CheckRange(Entry(slot) + CharacterSize, GlobalOffset);
        CheckRange(GlobalOffset + 16, Flag(slot));
        CheckRange(Flag(slot) + 1, Profile(slot));
        CheckRange(Profile(slot) + ProfileSize, FileSize);
        return hash;

        void CheckRange(int start, int end)
        {
            if (!bytes.AsSpan(start, end - start).SequenceEqual(before.AsSpan(start, end - start)))
                throw new InvalidDataException("Unexpected changes outside the selected character.");
        }
    }
}
