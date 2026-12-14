using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

internal static class CharacterCopy
{
    // The tail moves with the variable-length sections. For copies we only accept
    // the observed v260 BaseVersion tuple and a consistent embedded Steam owner.
    // Never patch a match or use it as an offset for writing character fields.
    internal static void ValidateSlot(ReadOnlySpan<byte> entry, ulong steamId, bool occupied)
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

    internal static CharacterPayload Extract(FileStream input, SaveSlot slot, ulong steamId)
    {
        input.Position = Entry(slot.Number);
        byte[] entry = new byte[CharacterSize];
        input.ReadExactly(entry);
        ValidateSlot(entry, steamId, true);
        input.Position = Profile(slot.Number);
        byte[] profile = new byte[ProfileSize];
        input.ReadExactly(profile);
        return new(slot, entry, profile);
    }

    internal static string Stage(CharacterPayload payload, ulong steamId, string baseline, int slot, string temp)
    {
        byte[] bytes = File.ReadAllBytes(baseline);
        var destination = bytes.AsSpan(Entry(slot), CharacterSize);
        ValidateSlot(destination, steamId, bytes[Flag(slot)] == 1);
        payload.Entry.CopyTo(destination);
        payload.Profile.CopyTo(bytes.AsSpan(Profile(slot), ProfileSize));
        bytes[Flag(slot)] = 1;
        MD5.HashData(destination[16..], destination[..16]);
        return Finish(bytes, baseline, temp, steamId, new SaveSlot(slot, payload.Slot.Character));
    }

    internal static string StageSwap(string baseline, SaveRoster current, SwapPreview preview, string temp)
    {
        byte[] bytes = File.ReadAllBytes(baseline);
        foreach (var slot in new[] { preview.First, preview.Second })
        {
            if (current.Slots[slot.Number - 1] != slot)
                throw new InvalidDataException("The swap preview no longer matches the save.");
            ValidateSlot(bytes.AsSpan(Entry(slot.Number), CharacterSize), current.SteamId, slot.Character != null);
        }
        int a = preview.First.Number, b = preview.Second.Number;
        Exchange(Entry(a), Entry(b), CharacterSize);
        Exchange(Profile(a), Profile(b), ProfileSize);
        Exchange(Flag(a), Flag(b), 1);
        return Finish(bytes, baseline, temp, current.SteamId, preview.FirstAfter, preview.SecondAfter);

        void Exchange(int left, int right, int length)
        {
            var saved = bytes.AsSpan(left, length).ToArray();
            Array.Copy(bytes, right, bytes, left, length);
            saved.CopyTo(bytes, right);
        }
    }

    internal static string StageDeletion(string baseline, SaveRoster current, DeletionPreview preview, string temp)
    {
        int slot = preview.Selected.Number;
        if (current.Slots[slot - 1] != preview.Selected || preview.Selected.Character == null)
            throw new InvalidDataException("The deletion preview no longer matches the selected character.");
        byte[] bytes = File.ReadAllBytes(baseline);
        ValidateSlot(bytes.AsSpan(Entry(slot), CharacterSize), current.SteamId, true);
        // Experimental deactivation. Leave all inactive data and the profile intact.
        bytes[Flag(slot)] = 0;
        return Finish(bytes, baseline, temp, current.SteamId, preview.Proposed.Slots[slot - 1]);
    }

    private static string Finish(byte[] bytes, string baseline, string temp, ulong steamId, params SaveSlot[] changed)
    {
        MD5.HashData(bytes.AsSpan(GlobalOffset + 16, GlobalSize - 16), bytes.AsSpan(GlobalOffset, 16));
        using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            output.Write(bytes);
            output.Flush(flushToDisk: true);
        }
        var roster = SaveReader.ReadWithHash(temp, out string hash, steamId);
        if (changed.Any(s => roster.Slots[s.Number - 1] != s)
            || hash != Convert.ToHexStringLower(SHA256.HashData(bytes)))
            throw new InvalidDataException("Staged character verification failed.");

        // Compare every gap between the explicitly allowed byte ranges.
        byte[] before = File.ReadAllBytes(baseline);
        var ranges = new List<(int Start, int Length)> { (GlobalOffset, 16) };
        foreach (var slot in changed)
        {
            ranges.Add((Flag(slot.Number), 1));
            // A single slot becoming inactive may only change its flag and the global checksum.
            if (changed.Length == 1 && slot.Character == null) continue;
            ranges.Add((Entry(slot.Number), CharacterSize));
            ranges.Add((Profile(slot.Number), ProfileSize));
        }
        int offset = 0;
        foreach (var range in ranges.OrderBy(r => r.Start))
        {
            CheckRange(offset, range.Start);
            offset = range.Start + range.Length;
        }
        CheckRange(offset, FileSize);
        return hash;

        void CheckRange(int start, int end)
        {
            if (!bytes.AsSpan(start, end - start).SequenceEqual(before.AsSpan(start, end - start)))
                throw new InvalidDataException("Unexpected changes outside the selected character.");
        }
    }
}
