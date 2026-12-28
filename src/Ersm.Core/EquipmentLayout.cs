using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/#item-and-equipment-blocks
public sealed partial class EquipmentDraft
{
    private const int Indices = 0x280, ItemIds = 0x2F4, Handles = 0x34C;
    private const int ProfileTags = 0x17E, ProfileIds = 0x1D6;
    private const int HighestUpgrade = 0xDA;
    private const uint Empty = uint.MaxValue;

    internal static EquipmentDraft Read(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> profile, CharacterLayout layout)
    {
        try
        {
            var player = entry[layout.PlayerOffset..];
            var ids = player.Slice(ItemIds, V260Start.EquipmentSize);
            var checks = entry[layout.PlayerChecksumsOffset..];
            if (!ids.SequenceEqual(profile.Slice(ProfileIds, ids.Length))
                || ReadUInt32LittleEndian(checks[28..]) != V260StartingTail.WeaponChecksum(ids)
                || ReadUInt32LittleEndian(checks[32..]) != V260StartingTail.ArmorChecksum(ids))
                throw new InvalidDataException("Equipment differs from the profile or player checksums.");
            int peak = player[HighestUpgrade];
            int talismanSlots = player[0xBE] + 1;
            if (peak > 25 || talismanSlots > 4)
                throw new InvalidDataException("Unrecognized weapon level or talisman slot count.");

            // Attachment records can precede the gear. Physical record order
            // is independent of the low 16 bits used in live handles.
            var offsets = new Dictionary<uint, int>();
            var blanks = new List<int>();
            var attached = new HashSet<uint>();
            var shared = new HashSet<uint>();
            var used = new HashSet<int>();
            int pos = 16 + 32;
            for (int i = 0; i < V260Inventory.ItemCount; i++)
            {
                uint handle = ReadUInt32LittleEndian(entry[pos..]);
                int index = (int)(handle & 0xFFFF);
                if (handle != 0)
                {
                    if (index >= V260Inventory.ItemCount || !used.Add(index))
                        throw new InvalidDataException("Duplicate or invalid equipment record index.");
                    offsets.Add(handle, pos);
                    if (handle >> 28 == 8)
                    {
                        uint link = ReadUInt32LittleEndian(entry[(pos + 16)..]);
                        if (link is not (0 or Empty) && !attached.Add(link)) shared.Add(link);
                    }
                }
                else blanks.Add(pos);
                pos += (handle >> 28) switch { 8 => 21, 9 => 16, _ => 8 };
            }
            if (pos != layout.PlayerOffset) throw new InvalidDataException("Invalid equipment table length.");

            var assigned = new Dictionary<int, EquipmentSlot>();
            foreach (var slot in Enum.GetValues<EquipmentSlot>())
            {
                int word = 4 * (int)slot;
                int index = ReadInt32LittleEndian(player[(Indices + word)..]);
                uint id = ReadUInt32LittleEndian(ids[word..]);
                if (index == -1 && id == Empty)
                {
                    if (slot.Kind() is EquipmentKind.Hand or EquipmentKind.Head or EquipmentKind.Chest
                        or EquipmentKind.Arms or EquipmentKind.Legs
                        || ReadUInt32LittleEndian(player[(Handles + word)..]) is not (0 or Empty)
                        || ReadUInt32LittleEndian(entry[(layout.EquippedIdsOffset + word)..]) != Empty
                        || ReadUInt32LittleEndian(profile[(ProfileTags + word)..]) is not (0 or Empty))
                        throw new InvalidDataException($"Unrecognized empty {slot.Label()} slot.");
                    continue;
                }
                if (index is < 0x180 or >= 0xC00 || !assigned.TryAdd(index, slot)
                    || (slot.Kind() == EquipmentKind.Talisman && (int)slot - 17 >= talismanSlots))
                    throw new InvalidDataException($"Invalid {slot.Label()} inventory link.");
            }

            var pieces = new List<EquipmentPiece>();
            var seen = new HashSet<uint>();
            for (int location = 0; location < 2; location++)
            {
                bool stored = location == 1;
                int start = stored ? layout.StorageOffset : layout.PlayerOffset + V260Inventory.InventoryCount;
                int capacity = stored ? 0x780 : 0xA80;
                int count = 0;
                for (int i = 0; i < capacity; i++)
                {
                    int index = i + (stored ? 0x80 : 0x180);
                    int offset = start + 4 + i * 12;
                    var row = entry[offset..];
                    uint handle = ReadUInt32LittleEndian(row);
                    if (handle == 0) continue;
                    count++;
                    if (handle >> 28 == 12) shared.Add(handle);
                    EquipmentSlot? equipped = !stored && assigned.TryGetValue(index, out var assignedSlot) ? assignedSlot : null;
                    int record = 0;
                    uint tag;
                    if (handle >> 28 is 8 or 9)
                    {
                        if (!offsets.TryGetValue(handle, out record) || !seen.Add(handle))
                            throw new InvalidDataException("A gear handle is missing or shared by two items.");
                        tag = ReadUInt32LittleEndian(entry[(record + 4)..]);
                        if ((tag >> 28) != (handle >> 28) - 8)
                            throw new InvalidDataException("Equipment handle and item types disagree.");
                    }
                    else if (handle >> 28 == 10)
                        tag = 0x20000000 | (handle & 0x0FFFFFFF);
                    else continue;

                    var item = EquipmentCatalog.Find(tag);
                    if (item == null) continue;
                    uint quantity = ReadUInt32LittleEndian(row[4..]);
                    if (quantity == 0 || (quantity != 1 && item.Kind is not (EquipmentKind.Arrow or EquipmentKind.Bolt or EquipmentKind.Talisman)))
                        throw new InvalidDataException("Unexpected equipment quantity.");
                    uint gem = 0, ash = 0;
                    if (item.Kind == EquipmentKind.Hand)
                    {
                        gem = ReadUInt32LittleEndian(entry[(record + 16)..]);
                        if (gem == Empty) gem = 0;
                        if ((gem != 0 && (gem >> 28 != 12 || !offsets.ContainsKey(gem)))
                            || tag % 100 > item.Limit || tag % 10000 / 100 > 12
                            || (tag % 10000 >= 100 && (gem == 0 || item.Limit != 25)))
                            throw new InvalidDataException("Unrecognized weapon level, affinity or Ash of War link.");
                        if (gem != 0)
                        {
                            uint value = ReadUInt32LittleEndian(entry[(offsets[gem] + 4)..]);
                            ash = value & 0x0FFFFFFF;
                            if (ash == 0 || value >> 28 is not (0 or 8))
                                throw new InvalidDataException("Invalid Ash of War record.");
                        }
                    }
                    else if (item.Id != tag) continue;
                    var piece = new EquipmentPiece
                    {
                        Index = index, Stored = stored, Kind = item.Kind, Handle = handle, Quantity = quantity,
                        OriginalId = tag, TaggedId = tag,
                        RecordOffset = record, OriginalSlot = equipped, Slot = equipped, MaxUpgrade = item.Limit,
                        OriginalGem = gem, GemHandle = gem, AshId = ash, OriginalAshId = ash
                    };
                    if (equipped is { } target)
                    {
                        int word = 4 * (int)target;
                        if (target.Kind() != piece.Kind || ReadUInt32LittleEndian(ids[word..]) != piece.Id
                            || ReadUInt32LittleEndian(player[(Handles + word)..]) != handle
                            || ReadUInt32LittleEndian(entry[(layout.EquippedIdsOffset + word)..]) != tag
                            || ReadUInt32LittleEndian(profile[(ProfileTags + word)..]) != piece.ProfileTag)
                            throw new InvalidDataException($"The saved copies of {target.Label()} disagree.");
                        assigned.Remove(index);
                    }
                    pieces.Add(piece);
                }
                if (ReadUInt32LittleEndian(entry[start..]) != count)
                    throw new InvalidDataException("Equipment inventory counts disagree.");
            }
            if (assigned.Count != 0) throw new InvalidDataException("Unsupported equipped item or broken inventory link.");
            for (int i = 0; i < pieces.Count; i++)
                if (shared.Contains(pieces[i].GemHandle)) pieces[i] = pieces[i] with { SharedGem = true };
            return new(pieces.ToArray(), peak, talismanSlots, new EquipmentPool(offsets, blanks, entry, layout));
        }
        catch (InvalidDataException ex)
        {
            return new([], 0, 0, null, ex.Message);
        }
    }

    internal void Write(Span<byte> entry, Span<byte> profile, CharacterLayout layout, int slot,
        List<(int Start, int Length)> ranges)
    {
        if (Changes == 0) return;
        int start = Entry(slot);
        foreach (var item in Pieces.Where(p => !p.Added))
        {
            if (item.Kind == EquipmentKind.Talisman)
            {
                if (item.OriginalId != item.TaggedId)
                {
                    int bag = item.Stored ? layout.StorageOffset : layout.PlayerOffset + V260Inventory.InventoryCount;
                    int offset = bag + 4 + 12 * (item.Index - (item.Stored ? 0x80 : 0x180));
                    if (ReadUInt32LittleEndian(entry[offset..]) != TalismanHandle(item.OriginalId))
                        throw new InvalidDataException("The talisman inventory entry changed.");
                    Put(entry, start, offset, item.Handle);
                }
                continue;
            }
            if (item.OriginalId != item.TaggedId)
                Put(entry, start, item.RecordOffset + 4, item.TaggedId);
            if (item.OriginalGem != item.GemHandle)
                Put(entry, start, item.RecordOffset + 16, item.GemHandle);
        }
        if (Peak != SavedPeak)
        {
            int offset = layout.PlayerOffset + HighestUpgrade;
            entry[offset] = (byte)Peak;
            ranges.Add((start + offset, 1));
        }
        if (LegendaryBits != SavedLegendaryBits)
        {
            int offset = layout.LegendaryWeaponsOffset;
            WriteUInt16LittleEndian(entry[offset..], LegendaryBits);
            ranges.Add((start + offset, sizeof(ushort)));
        }
        if (TalismanBits != SavedTalismanBits)
        {
            entry[layout.LegendaryTalismansOffset] = TalismanBits;
            ranges.Add((start + layout.LegendaryTalismansOffset, 1));
        }
        foreach (var target in Enum.GetValues<EquipmentSlot>())
        {
            var old = Pieces.SingleOrDefault(p => p.OriginalSlot == target);
            var next = Pieces.SingleOrDefault(p => p.Slot == target);
            if (old?.Index == next?.Index && old?.OriginalId == next?.TaggedId) continue;
            int word = (int)target * 4;
            Put(entry, start, layout.PlayerOffset + Indices + word, next == null ? Empty : (uint)next.Index);
            Put(entry, start, layout.PlayerOffset + Handles + word, next?.Handle ?? 0);
            Put(entry, start, layout.PlayerOffset + ItemIds + word, next?.Id ?? Empty);
            Put(entry, start, layout.EquippedIdsOffset + word, next?.TaggedId ?? Empty);
            Put(profile, Profile(slot), ProfileTags + word, next?.ProfileTag ?? 0);
            Put(profile, Profile(slot), ProfileIds + word, next?.Id ?? Empty);
        }

        var ids = entry.Slice(layout.PlayerOffset + ItemIds, V260Start.EquipmentSize);
        Put(entry, start, layout.PlayerChecksumsOffset + 28, V260StartingTail.WeaponChecksum(ids));
        Put(entry, start, layout.PlayerChecksumsOffset + 32, V260StartingTail.ArmorChecksum(ids));

        void Put(Span<byte> data, int origin, int offset, uint value)
        {
            if (ReadUInt32LittleEndian(data[offset..]) == value) return;
            WriteUInt32LittleEndian(data[offset..], value);
            ranges.Add((origin + offset, 4));
        }
    }

    internal void Verify(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> profile, CharacterLayout layout,
        EquipmentExpansion? expansion)
    {
        if (Changes == 0) return;
        var result = Read(entry, profile, layout);
        int position = expansion?.NewGearOffset ?? 0;
        var expected = new List<EquipmentPiece>();
        foreach (var piece in Pieces)
        {
            int offset = piece.NewRecord ? position : expansion?.Translate(piece.RecordOffset) ?? piece.RecordOffset;
            if (piece.NewRecord) position += piece.Kind == EquipmentKind.Hand ? 21 : 16;
            expected.Add(piece with
            {
                OriginalId = piece.TaggedId, OriginalSlot = piece.Slot, RecordOffset = offset, Added = false,
                OriginalGem = piece.GemHandle, OriginalAshId = piece.AshId
            });
        }
        if (result.Error != null || result.SavedPeak != Peak || result.SavedLegendaryBits != LegendaryBits ||
            result.SavedTalismanBits != TalismanBits ||
            !result.Pieces.OrderBy(p => p.EditKey).SequenceEqual(expected.OrderBy(p => p.EditKey)))
            throw new InvalidDataException("The saved equipment differs from the reviewed loadout.");
    }
}
