using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

internal static class CharacterCopy
{
    // The tail moves with the variable-length sections. For copies we only accept
    // the observed v260 BaseVersion tuple and a consistent embedded Steam owner.
    // Never patch a match or use it as an offset for writing character fields.
    internal static void ValidateSlot(ReadOnlySpan<byte> entry, ulong steamId, bool occupied, Character? swapProfile = null)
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
        if (matched) return;
        if (swapProfile == null) throw new InvalidDataException("Cannot verify the selected slot's Steam account.");
        V251Migration.ValidateUpgradedSwap(entry, steamId, swapProfile);
    }

    // A migrated slot can be moved, deleted or overwritten before its first
    // in-game save. Ordinary copy sources and packages still require v260.
    internal static void ValidateRosterSlot(ReadOnlySpan<byte> entry, ulong steamId, bool occupied,
        Character? swapProfile = null)
    {
        if (ReadUInt32LittleEndian(entry[16..]) == 251)
            V251Migration.OwnerOffset(entry, steamId);
        else
            ValidateSlot(entry, steamId, occupied, swapProfile);
    }

    internal static byte[] ReadEntry(FileStream input, SaveSlot slot)
    {
        input.Position = Entry(slot.Number);
        byte[] entry = new byte[CharacterSize];
        input.ReadExactly(entry);
        return entry;
    }

    internal static CharacterPayload Extract(FileStream input, SaveSlot slot, ulong steamId, ulong? migrateTo = null)
    {
        byte[] entry = ReadEntry(input, slot);
        if (migrateTo is ulong destination)
        {
            int offset = V251Migration.OwnerOffset(entry, steamId, slot.Character);
            if (destination != steamId)
                WriteUInt64LittleEndian(entry.AsSpan(offset), destination);
        }
        else ValidateSlot(entry, steamId, true);
        input.Position = Profile(slot.Number);
        byte[] profile = new byte[ProfileSize];
        input.ReadExactly(profile);
        return new(slot, entry, profile);
    }

    internal static string Stage(CharacterPayload payload, ulong steamId, string baseline, int slot, string temp,
        bool creating = false)
    {
        byte[] bytes = File.ReadAllBytes(baseline);
        var destination = bytes.AsSpan(Entry(slot), CharacterSize);
        if (creating)
        {
            if (bytes[Flag(slot)] != 0) throw new InvalidDataException("Creation requires an empty slot.");
            WriteInt32LittleEndian(bytes.AsSpan(SelectedSlot), slot - 1);
        }
        ValidateRosterSlot(destination, steamId, bytes[Flag(slot)] == 1);
        payload.Entry.CopyTo(destination);
        payload.Profile.CopyTo(bytes.AsSpan(Profile(slot), ProfileSize));
        bytes[Flag(slot)] = 1;
        MD5.HashData(destination[16..], destination[..16]);
        if (ReadUInt32LittleEndian(destination[16..]) == 251)
            V251Migration.OwnerOffset(destination, steamId, payload.Slot.Character);
        return Finish(bytes, baseline, temp, steamId, creating, new SaveSlot(slot, payload.Slot.Character));
    }

    internal static string StageSwap(string baseline, SaveRoster current, SwapPreview preview, string temp)
    {
        byte[] bytes = File.ReadAllBytes(baseline);
        foreach (var slot in new[] { preview.First, preview.Second })
        {
            if (current.Slots[slot.Number - 1] != slot)
                throw new InvalidDataException("The swap preview no longer matches the save.");
            ValidateRosterSlot(bytes.AsSpan(Entry(slot.Number), CharacterSize), current.SteamId,
                slot.Character != null, swapProfile: slot.Character);
        }
        int a = preview.First.Number, b = preview.Second.Number;
        Exchange(Entry(a), Entry(b), CharacterSize);
        Exchange(Profile(a), Profile(b), ProfileSize);
        Exchange(Flag(a), Flag(b), 1);
        return Finish(bytes, baseline, temp, current.SteamId, false, preview.FirstAfter, preview.SecondAfter);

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
        ValidateRosterSlot(bytes.AsSpan(Entry(slot), CharacterSize), current.SteamId, true);
        // Experimental deactivation. Leave all inactive data and the profile intact.
        bytes[Flag(slot)] = 0;
        return Finish(bytes, baseline, temp, current.SteamId, false, preview.Proposed.Slots[slot - 1]);
    }

    internal static string StageCharacterEdit(string baseline, SaveRoster current, CharacterEditPreview preview, string temp)
    {
        int slot = preview.Original.Number;
        if (current.Slots[slot - 1] != preview.Original)
            throw new InvalidDataException("The selected character changed. Review the edit again.");
        var bytes = File.ReadAllBytes(baseline);
        var entry = bytes.AsSpan(Entry(slot), CharacterSize);
        var profile = bytes.AsSpan(Profile(slot), ProfileSize);
        var ranges = new List<(int Start, int Length)>();
        if (preview.HasChanges) ranges.Add((Entry(slot), 16));
        if (preview.NameChanged)
        {
            preview.UpdateName(entry, profile);
            ranges.Add((Entry(slot) + preview.NameOffset, CharacterEditPreview.NameSize));
            ranges.Add((Profile(slot), CharacterEditPreview.NameSize));
        }
        bool lifetimeChanged = preview.OriginalRunes?.Lifetime != preview.ProposedRunes?.Lifetime;
        if (preview.StatsChanged) V260Stats.Write(entry, profile, preview, ranges);
        if (preview.RunesChanged)
        {
            var original = preview.OriginalRunes!.Value;
            var proposed = preview.ProposedRunes!.Value;
            V260Runes.Write(entry, profile, preview.Layout, original, proposed, preview.RaisedTo);
            int offset = original.Held == proposed.Held ? 4 : 0;
            int length = (lifetimeChanged ? 8 : 4) - offset;
            ranges.Add((Entry(slot) + preview.Layout.RunesOffset + offset, length));
            ranges.Add((Entry(slot) + preview.Layout.RuneChecksumsOffset + offset, length));
            if (lifetimeChanged) ranges.Add((Profile(slot) + V260Runes.ProfileLifetime, 4));
        }
        preview.Equipment.Write(entry, profile, preview.Layout, slot, ranges);
        preview.WriteSpells(entry, ranges);
        preview.WriteGraces(entry, ranges);
        preview.WriteMaps(entry, ranges);
        if (preview.NameChanged || lifetimeChanged || preview.Equipment.Changes > 0
            || preview.Original.Character!.Level != preview.Proposed.Character!.Level)
            ranges.Add((GlobalOffset, 16));
        int refill = preview.Goods.Write(entry, preview.Layout, slot, ranges, preview.Equipment);
        var expansion = preview.Equipment.Expansion(preview.Layout, refill);
        expansion?.Apply(entry);
        int growth = refill + preview.Equipment.Growth;
        var expected = preview.Layout with
        {
            PlayerOffset = preview.Layout.PlayerOffset + preview.Equipment.Growth,
            StorageOffset = preview.Layout.StorageOffset + growth,
            HistoryOffset = preview.Layout.HistoryOffset + growth,
            OwnerOffset = preview.Layout.OwnerOffset + growth
        };
        var regions = preview.AddRegions(entry, expected);
        if (regions is { } added)
        {
            ranges.Add((Entry(slot) + Grace.RegionCount(preview.Layout), 4));
            expected = expected with { HistoryOffset = expected.HistoryOffset + added.Size, OwnerOffset = expected.OwnerOffset + added.Size };
        }
        MD5.HashData(entry[16..], entry[..16]);
        var layout = CharacterLayout.Read(entry, current.SteamId, preview.Proposed.Character, 260);
        if (layout != expected ||
            !entry.Slice(layout.PlayerOffset + 0x94, CharacterEditPreview.NameSize).SequenceEqual(profile[..CharacterEditPreview.NameSize]))
            throw new InvalidDataException("The edited character name differs from the load-screen profile.");
        if (V260Runes.Read(entry, profile, layout) != preview.ProposedRunes)
            throw new InvalidDataException("The edited rune totals or checksums differ from the preview.");
        if (V260Stats.Read(entry, profile, layout) != preview.ProposedStats)
            throw new InvalidDataException("The edited attributes, level or resources differ from the preview.");
        preview.Goods.Verify(entry, layout, preview.Equipment);
        preview.VerifySpells(entry, layout);
        preview.VerifyGraces(entry, layout);
        preview.VerifyMaps(entry, layout);
        preview.Equipment.Verify(entry, profile, layout, expansion);
        return FinishWithRanges(bytes, baseline, temp, current.SteamId, [preview.Proposed], ranges,
            refill == 0 ? null : (Entry(slot) + preview.Layout.EquippedIdsOffset, Entry(slot) + preview.Layout.DataEnd, refill),
            expansion, regions);
    }

    private static string Finish(byte[] bytes, string baseline, string temp, ulong steamId, bool creating,
        params SaveSlot[] changed)
    {
        var ranges = new List<(int Start, int Length)> { (GlobalOffset, 16) };
        if (creating) ranges.Add((SelectedSlot, 4));
        foreach (var slot in changed)
        {
            ranges.Add((Flag(slot.Number), 1));
            // A single slot becoming inactive may only change its flag and the global checksum.
            if (changed.Length == 1 && slot.Character == null) continue;
            ranges.Add((Entry(slot.Number), CharacterSize));
            ranges.Add((Profile(slot.Number), ProfileSize));
        }
        return FinishWithRanges(bytes, baseline, temp, steamId, changed, ranges);
    }

    private static string FinishWithRanges(byte[] bytes, string baseline, string temp, ulong steamId,
        SaveSlot[] changed, List<(int Start, int Length)> ranges, (int Start, int End, int Size)? insertion = null,
        EquipmentExpansion? equipment = null, (int Start, int End, int Size)? regions = null)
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
        if (insertion is { } refill) Align(refill);
        void Align((int Start, int End, int Size) shift)
        {
            // Align the original bytes after the new records. Moved
            // world data, equipment, ownership and checksums still compare.
            before.AsSpan(shift.Start, shift.End - shift.Start).CopyTo(before.AsSpan(shift.Start + shift.Size));
            for (int i = 0; i < ranges.Count; i++)
            {
                var (start, length) = ranges[i];
                if (start >= shift.Start && start < shift.End) ranges[i] = (start + shift.Size, length);
            }
            ranges.Add((shift.Start, shift.Size));
        }
        if (equipment != null)
        {
            // Realign original records and suffix bytes, but still compare
            // every original weapon field outside the exact writes above.
            int start = Entry(changed.Single().Number);
            equipment.Apply(before.AsSpan(start, CharacterSize));
            for (int i = 0; i < ranges.Count; i++)
            {
                var (position, length) = ranges[i];
                ranges[i] = (start + equipment.Translate(position - start), length);
            }
        }
        if (regions is { } added) Align(added);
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
