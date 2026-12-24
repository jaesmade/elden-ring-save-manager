using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record KeepsakeItem(uint Handle, uint Quantity, uint Order, bool InHistory);
public sealed record KeepsakeCapture(int Slot, string Name, byte ClassId, byte Code, IReadOnlyList<KeepsakeItem> Items);

// Inspect candidate items independently of the verified starts. A reported
// item is evidence for a comparison, never a new option in the editor.
public static class KeepsakeComparison
{
    public static IReadOnlyList<KeepsakeCapture> Read(string path)
    {
        using var file = File.OpenRead(path);
        var roster = SaveReader.ReadWithHash(path, out string hash);
        if (roster.Version != 260) throw new InvalidDataException("Expected a v260 save.");
        var bytes = SaveReader.ReadVerified(file, hash);
        var captures = new List<KeepsakeCapture>();
        foreach (var slot in roster.Slots)
        {
            if (slot.Character is not { } character || character.Playtime.TotalSeconds > CreationTemplate.MaxSampleSeconds)
                continue;
            var entry = bytes.AsSpan(Entry(slot.Number), CharacterSize);
            CharacterCopy.ValidateSlot(entry, roster.SteamId, true);
            var data = entry[16..];
            int cursor = CreationComparison.PlayerOffset(data);
            var player = data[cursor..];
            var profile = bytes.AsSpan(Profile(slot.Number), ProfileSize);
            if (player[0xBB] != profile[0x244] || player[0xB7] != profile[0x243] || player[0xB6] != profile[0x242]
                || !player.Slice(0x94, 32).SequenceEqual(profile[..32]))
                throw new InvalidDataException($"Slot {slot.Number:D2} and its profile disagree.");
            var history = ReadHistory(data, cursor);
            var items = ReadCandidates(player, history, V260Start.StartingSpells(player[0xB7]));
            captures.Add(new(slot.Number, character.Name, player[0xB7], player[0xBB], items));
        }
        return captures;
    }

    private static HashSet<uint> ReadHistory(ReadOnlySpan<byte> data, int cursor)
    {
        int face = CreationComparison.FaceOffset(data, cursor);
        int offset = face + V260Start.FaceSize + V260Appearance.TrailerSize + V260Inventory.StorageSize
            + V260StartingHistory.GesturesAndRegionSize + V260StartingMenu.Size;
        if (offset > data.Length - V260StartingHistory.HistorySize || !data[face..].StartsWith("FACE"u8)
            || ReadUInt32LittleEndian(data[(offset - V260StartingMenu.Size - 8)..]) != 1)
            throw new InvalidDataException("Unknown starting appearance or region layout.");
        var history = data.Slice(offset, V260StartingHistory.HistorySize);
        uint count = ReadUInt32LittleEndian(history);
        if (count > (history.Length - 8) / 8)
            throw new InvalidDataException("Invalid active history count.");
        var ids = new HashSet<uint>();
        for (int i = 0; i < count; i++)
            ids.Add(ReadUInt32LittleEndian(history[(8 + 8 * i)..]));
        return ids;
    }

    private static List<KeepsakeItem> ReadCandidates(ReadOnlySpan<byte> player, HashSet<uint> history,
        ReadOnlySpan<uint> spells)
    {
        uint count = ReadUInt32LittleEndian(player[V260Inventory.InventoryCount..]);
        uint keys = ReadUInt32LittleEndian(player[V260Inventory.KeyCount..]);
        // Only the initial compact inventory supported by the fresh-start writer.
        if (count > V260Inventory.InitialEntries || keys > 1)
            throw new InvalidDataException("Expected a fresh starting inventory.");
        var items = new List<KeepsakeItem>();
        for (int i = 0; i < count + keys; i++)
        {
            int offset = i == count ? V260Inventory.KeyEntries : V260Inventory.InventoryEntries + i * 12;
            var item = player[offset..];
            uint handle = ReadUInt32LittleEndian(item);
            // Skip the two standard flasks and allocated weapons/armor.
            if (handle is 0xB0000073 or 0xB00000A6 || handle >> 28 is 8 or 9) continue;
            if (handle >> 28 == 11 && spells.Contains(handle & 0x0FFFFFFF)) continue;
            uint kind = (handle >> 28) switch
            {
                10 => 0x20000000u, // talisman
                11 => 0x40000000u, // goods
                _ => throw new InvalidDataException($"Unexpected inventory handle 0x{handle:X8}.")
            };
            uint id = kind | (handle & 0x0FFFFFFF);
            items.Add(new(handle, ReadUInt32LittleEndian(item[4..]), ReadUInt32LittleEndian(item[8..]),
                history.Contains(id)));
        }
        return items;
    }
}
