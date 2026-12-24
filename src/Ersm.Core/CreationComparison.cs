using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public sealed record ChangedRange(string Region, int Offset, int Length);

public enum StartCheck { Profile, Inventory, History, World }

public static class CreationComparison
{
    public static byte VerifyStart(string path, int slot, bool inventory = false, bool history = false,
        int? faceModel = null) => VerifyStart(path, slot,
            history ? StartCheck.History : inventory ? StartCheck.Inventory : StartCheck.Profile, faceModel);

    public static byte VerifyStart(string path, int slot, StartCheck check, int? faceModel = null,
        string? warriorAge = null)
        => VerifyCore(path, slot, check, faceModel, warriorAge, "Warrior");

    public static byte VerifyPreset(string path, int slot, StartCheck check, string preset, string age)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(age);
        return VerifyCore(path, slot, check, null, age, preset);
    }

    internal static void VerifyDraft(string path, CharacterDraft draft)
        => VerifyCore(path, draft.Slot, StartCheck.World, null, null, draft.Appearance, draft);

    private static byte VerifyCore(string path, int slot, StartCheck check, int? faceModel, string? age, string preset,
        CharacterDraft? reviewed = null)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");
        using var file = File.OpenRead(path);
        var roster = SaveReader.ReadWithHash(path, out string hash);
        if (roster.Version != 260 || roster.Slots[slot - 1].Character == null)
            throw new InvalidDataException("Choose an occupied slot in a v260 save.");
        var bytes = SaveReader.ReadVerified(file, hash);
        var entry = bytes.AsSpan(Entry(slot), CharacterSize);
        CharacterCopy.ValidateSlot(entry, roster.SteamId, true);
        return CheckBlocks(entry[16..], bytes.AsSpan(Profile(slot), ProfileSize), check, faceModel, age, preset,
            reviewed == null ? null : roster.SteamId, reviewed);
    }

    internal static int PlayerOffset(ReadOnlySpan<byte> data)
    {
        if (data.Length != CharacterSize - 16 || ReadUInt32LittleEndian(data) != 260)
            throw new InvalidDataException("Expected a complete v260 slot.");

        // All 5120 item records fit in a full slot even at their maximum size.
        int cursor = 32;
        for (int i = 0; i < V260Inventory.ItemCount; i++)
        {
            cursor += (ReadUInt32LittleEndian(data[cursor..]) >> 28) switch
            {
                0 or 12 => 8,
                8 => 21,
                9 => 16,
                _ => throw new InvalidDataException("Unknown item record in the starting slot.")
            };
        }
        return cursor;
    }

    internal static int FaceOffset(ReadOnlySpan<byte> data, int cursor)
    {
        var projectiles = data[(cursor + V260Inventory.ProjectileCount)..];
        uint count = ReadUInt32LittleEndian(projectiles);
        const int faceBase = 4 + V260Inventory.AfterProjectiles;
        if (count > (projectiles.Length - faceBase - V260Start.FaceSize) / 8)
            throw new InvalidDataException("Invalid projectile list length.");
        return cursor + V260Inventory.ProjectileCount + faceBase + (int)count * 8;
    }

    internal static byte CheckBlocks(ReadOnlySpan<byte> data, ReadOnlySpan<byte> profile,
        StartCheck check = StartCheck.Profile, int? faceModel = null, string? age = null, string preset = "Warrior",
        ulong? creationOwner = null, CharacterDraft? reviewed = null)
    {
        if (!Enum.IsDefined(check)) throw new InvalidDataException("Unknown starting check.");
        if (profile.Length != ProfileSize) throw new InvalidDataException("Expected a complete profile.");
        int cursor = PlayerOffset(data);
        var player = data.Slice(cursor, V260Start.PlayerSize);
        var equipment = data.Slice(cursor + 0x2F4, V260Start.EquipmentSize);
        int faceOffset = FaceOffset(data, cursor);
        ReadOnlySpan<byte> face;
        if (age != null)
        {
            if (faceModel.HasValue) throw new InvalidDataException("Specify either an age or a face model.");
            faceModel = V260Appearance.FaceModel(player[0xB6], preset, age)
                ?? throw new InvalidDataException("Unverified appearance preset, body type or age.");
        }
        V260Appearance? expected = null;
        if (reviewed != null)
        {
            var basis = reviewed.StartingOptions;
            var option = V260CreationOption.All.SingleOrDefault(o => o.Draft == basis);
            if (option == null || (player[0xB6], player[0xB7], player[0xBA], player[0xBB])
                != (option.Body, option.ClassId, option.Voice, option.Gift) || SaveReader.ReadName(player[0x94..]) != reviewed.Name)
                throw new InvalidDataException("The character differs from the reviewed starting options.");
            expected = V260Appearance.FromDraft(reviewed) ?? throw new InvalidDataException("Unknown reviewed appearance.");
        }
        if (expected != null || faceModel.HasValue)
        {
            int marker = faceOffset - V260Appearance.MarkerSize;
            if (marker > data.Length - V260Appearance.Size)
                throw new InvalidDataException("Truncated appearance data.");
            var observed = data.Slice(marker, V260Appearance.Size);
            var appearance = expected ?? V260Appearance.Build(player[0xB6], faceModel!.Value, age == null ? null : preset, observed);
            Check("Appearance", observed, appearance.SlotData);
            face = appearance.ProfileFace;
        }
        else face = data.Slice(faceOffset, V260Start.FaceSize);
        ulong seconds = ReadUInt64LittleEndian(data[8..]) / 1000;
        if (seconds > uint.MaxValue) throw new InvalidDataException("Invalid slot playtime.");
        byte classId = player[0xB7];
        var built = V260Start.Build(classId, SaveReader.ReadName(player[0x94..]), player[0xB6],
            player[0xBA], player[0xBB], (uint)seconds, face);
        Check("Player data", player, built.Player);
        Check("Equipment IDs", equipment, built.Equipment);
        Check("Load-screen profile", profile, built.Profile);
        if (check >= StartCheck.Inventory)
        {
            var table = data[32..cursor];
            var playerToFace = data[cursor..faceOffset];
            var generated = V260Inventory.ForComparison(built, playerToFace, table);
            Check("Item table", table, generated.ItemTable);
            Check("Player and inventory", playerToFace, generated.PlayerToFace);
            int storage = faceOffset + V260Start.FaceSize + V260Appearance.TrailerSize;
            if (storage > data.Length - generated.Storage.Length)
                throw new InvalidDataException("Truncated starting storage.");
            Check("Storage", data.Slice(storage, generated.Storage.Length), generated.Storage);
            if (check >= StartCheck.History)
            {
                bool world = check == StartCheck.World;
                if (world && ReadInt32LittleEndian(data[4..]) != V260StartingWorld.Map)
                    throw new InvalidDataException("Unexpected starting map.");
                V260StartingHistory.Build(built).Verify(data[(storage + generated.Storage.Length)..], world, creationOwner);
            }
        }
        return classId;

        static void Check(string region, ReadOnlySpan<byte> actual, ReadOnlySpan<byte> expected)
        {
            int match = actual.CommonPrefixLength(expected);
            if (match != expected.Length || match != actual.Length)
                throw new InvalidDataException($"{region} differs from starting defaults at +0x{match:X}.");
        }
    }

    private static (byte[] Before, byte[] After) ReadPair(string first, string second, int slot, bool variants)
    {
        if (slot is < 1 or > SlotCount)
            throw new InvalidDataException("Choose a slot from 01 to 10.");

        using var original = File.OpenRead(first);
        using var result = File.OpenRead(second);
        var before = SaveReader.ReadWithHash(first, out string initialHash);
        var after = SaveReader.ReadWithHash(second, out string finalHash, before.SteamId);
        if (before.Version != 260 || after.Version != 260)
            throw new InvalidDataException("Compare two version 260 Steam saves.");
        if ((before.Slots[slot - 1].Character != null) != variants || after.Slots[slot - 1].Character == null)
            throw new InvalidDataException(variants ? "Both variants must occupy the selected slot."
                : "The selected slot must go from empty to occupied.");

        byte[] left = SaveReader.ReadVerified(original, initialHash);
        byte[] right = SaveReader.ReadVerified(result, finalHash);
        if (variants) CharacterCopy.ValidateSlot(left.AsSpan(Entry(slot), CharacterSize), before.SteamId, true);
        CharacterCopy.ValidateSlot(right.AsSpan(Entry(slot), CharacterSize), after.SteamId, true);
        return (left, right);
    }

    // Compare an isolated creation. Return the number of changed bytes in
    // the global data following the profile table, whose contents can vary.
    public static int VerifyRoster(string first, string second, int slot)
    {
        var (left, right) = ReadPair(first, second, slot, variants: false);
        if (!Same(0, HeaderSize) || !Same(GlobalOffset + GlobalSize, RegulationSize))
            throw new InvalidDataException("The container header or regulation data changed.");
        for (int other = 1; other <= SlotCount; other++)
        {
            if (other == slot) continue;
            if (!Same(Entry(other), CharacterSize) || !Same(Flag(other), 1) || !Same(Profile(other), ProfileSize))
                throw new InvalidDataException($"Slot {other:D2} also changed. Use an isolated creation pair.");
        }

        // Across the captures this global field holds the zero-based index
        // of the newly created slot. Only check it on a before/after pair.
        const int index = SelectedSlot;
        if (ReadUInt32LittleEndian(right.AsSpan(index)) != slot - 1)
            throw new InvalidDataException("The observed global slot index differs from the new slot.");
        if (!Same(GlobalOffset + 16, index - GlobalOffset - 16) || !Same(index + 4, Flag(1) - index - 4))
            throw new InvalidDataException("Other global data ahead of the roster changed.");

        CheckBlocks(right.AsSpan(Entry(slot) + 16, CharacterSize - 16), right.AsSpan(Profile(slot), ProfileSize));
        int changed = 0;
        for (int i = Profile(SlotCount) + ProfileSize; i < GlobalOffset + GlobalSize; i++)
            if (left[i] != right[i]) changed++;
        return changed;

        bool Same(int offset, int size) => left.AsSpan(offset, size).SequenceEqual(right.AsSpan(offset, size));
    }

    // Stream offsets only. Even highly fragmented differences need bounded memory.
    public static IEnumerable<ChangedRange> Compare(string first, string second, int slot, bool variants = false)
    {
        var (left, right) = ReadPair(first, second, slot, variants);
        int cursor = 0;
        foreach (var (region, end) in new (string, int)[]
        {
            ("Other", Entry(slot)),
            ("EntryChecksum", Entry(slot) + 16),
            ("Character", Entry(slot) + CharacterSize),
            ("Other", GlobalOffset),
            ("GlobalChecksum", GlobalOffset + 16),
            ("Other", Flag(slot)),
            ("Occupancy", Flag(slot) + 1),
            ("Other", Profile(slot)),
            ("Profile", Profile(slot) + ProfileSize),
            ("Other", FileSize)
        })
        {
            while (cursor < end)
            {
                if (left[cursor] == right[cursor])
                {
                    cursor++;
                    continue;
                }
                int start = cursor++;
                while (cursor < end && left[cursor] != right[cursor]) cursor++;
                yield return new(region, start, cursor - start);
            }
        }
    }
}
