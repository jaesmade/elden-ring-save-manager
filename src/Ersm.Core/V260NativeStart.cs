using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// A single catalogue for native generation and recognition of local starts.
// Keep the combinations explicit: independently verified fields do not prove
// that arbitrary combinations of those fields work together.
internal sealed record V260CreationOption(CharacterDraft Draft, byte ClassId, byte Body, byte Voice, byte Gift)
{
    internal static IReadOnlyList<V260CreationOption> All { get; } = Array.AsReadOnly(Enumerate().ToArray());

    private static IEnumerable<V260CreationOption> Enumerate()
    {
        foreach (string preset in new[] { "Warrior", "Truth-Seeker", "Aristocrat" })
        foreach (byte body in new byte[] { 1, 0 })
        foreach (string age in new[] { "Young", "Mature", "Aged" })
        {
            byte voice = body == 1 && preset == "Aristocrat" ? (byte)2 : (byte)0;
            yield return Option(0, body, preset, age, voice, 0);
        }
        for (byte gift = 1; gift <= 9; gift++)
            yield return Option(0, 1, "Warrior", "Young", 0, gift);
        yield return Option(1, 1, "Warrior", "Young", 0, 3);
        yield return Option(3, 1, "Warrior", "Aged", 0, 0);
        foreach (byte id in new byte[] { 2, 4, 5, 6, 7, 8, 9, 10, 11 })
            yield return Option(id, 1, "Warrior", "Young", 0, 0);

        static V260CreationOption Option(byte id, byte body, string preset, string age, byte voice, byte gift)
        {
            var draft = new CharacterDraft(0, "", V260Start.OriginFor(id), body == 1 ? "Type A" : "Type B",
                preset, V260Keepsake.FromCode(gift).Name) { Age = age };
            return new(draft, id, body, voice, gift);
        }
    }
}

internal static class V260NativeStart
{
    // Use a complete observed combination of world parameters, map bounds
    // and first-cycle allocation for each class. These are scalar defaults,
    // not serialized character data. Playtime and random header words are new.
    private sealed record Defaults(int FirstIndex, float MapTop, float MapRight, V260StartingWorld.Parameters World);

    private static Defaults ForClass(byte id) => id switch
    {
        0 => new(2397, 6533.53125f, 3039.977294921875f,
            new(75, new(9800, true, false), -33.405804f, 39.083103f, -179.20007f, -2.0769417f, 5331, 23, 46, 56)),
        1 => new(4449, 6533.53076f, 3039.97754f,
            new(0, new(9802, true, true), -33.40536f, 39.083103f, -179.19983f, -2.0769417f, 5653, 23, 48, 16)),
        2 => new(3757, 6533.53076f, 3039.977294921875f,
            new(69, new(9802, false, false), -33.40562f, 39.083103f, -179.199966f, -2.0769417f, 6121, 23, 46, 0)),
        3 => new(1755, 6533.611f, 3039.833f,
            new(10, new(9805, true, true), -33.55f, 39.083103f, -179.28f, -2.0769417f, 5049, 23, 48, 28)),
        4 => new(565, 6533.53076f, 3039.977294921875f,
            new(63, new(9806, false, false), -33.405594f, 39.083103f, -179.19995f, -2.0769417f, 4225, 23, 46, 3)),
        5 => new(2553, 6533.53076f, 3039.977294921875f,
            new(79, new(9807, false, false), -33.4056f, 39.083107f, -179.19995f, -2.0769417f, 4011, 23, 46, 0)),
        6 => new(1621, 6533.53076f, 3039.977294921875f,
            new(63, new(9803, false, false), -33.4056f, 39.083107f, -179.19995f, -2.0769417f, 6907, 23, 45, 57)),
        7 => new(2413, 6533.611f, 3039.833f,
            new(1, new(9804, true, true), -33.55f, 39.083103f, -179.28f, -2.0769417f, 4702, 23, 48, 33)),
        8 => new(4973, 6533.53076f, 3039.97754f,
            new(47, new(9808, true, true), -33.405544f, 39.0831f, -179.19992f, -2.0769417f, 6708, 23, 47, 3)),
        9 => new(4399, 6533.53076f, 3039.97754f,
            new(97, new(9808, true, true), -33.405415f, 39.083103f, -179.19986f, -2.0769417f, 5720, 23, 48, 3)),
        10 => new(3519, 6533.53076f, 3039.97754f,
            new(25, new(9805, true, false), -33.40554f, 39.083103f, -179.19992f, -2.0769417f, 4345, 23, 46, 21)),
        11 => new(187, 6533.53076f, 3039.97754f,
            new(19, new(9802, true, false), -33.405544f, 39.083103f, -179.19992f, -2.0769417f, 3986, 23, 46, 17)),
        _ => throw new InvalidDataException("This class has no verified native start.")
    };

    internal static CharacterPayload Build(V260CreationOption option, int slot, string name, ulong owner,
        ReadOnlySpan<byte> header, AppearanceEdits? looks = null)
    {
        if (slot is < 1 or > SlotCount || header.Length != 16 || !V260CreationOption.All.Contains(option))
            throw new InvalidDataException("Choose a tested character start and a valid slot.");
        var defaults = ForClass(option.ClassId);
        var draft = option.Draft with { Name = name, Slot = slot, Looks = looks ?? AppearanceEdits.Empty };
        var appearance = V260Appearance.FromDraft(draft)
            ?? throw new InvalidDataException("Unknown starting appearance.");
        var start = V260Start.Build(option.ClassId, name, option.Body, option.Voice, option.Gift, 0, appearance.ProfileFace);
        var inventory = V260Inventory.Build(start, defaults.FirstIndex);
        var history = V260StartingHistory.Build(start);
        byte[] entry = new byte[CharacterSize];
        var data = entry.AsSpan(16);
        WriteInt32LittleEndian(data, 260);
        WriteInt32LittleEndian(data[4..], V260StartingWorld.Map);
        header.CopyTo(data[16..32]);

        var remaining = data[32..];
        Append(ref remaining, inventory.ItemTable);
        // PlayerToFace ends with the four-byte marker also emitted by SlotData.
        Append(ref remaining, inventory.PlayerToFace.AsSpan(0, inventory.PlayerToFace.Length - V260Appearance.MarkerSize));
        Append(ref remaining, appearance.SlotData);
        Append(ref remaining, inventory.Storage);
        Append(ref remaining, history.GesturesAndRegion);
        Append(ref remaining, V260StartingMenu.Build(defaults.MapTop, defaults.MapRight));
        history.ActiveItems.CopyTo(remaining[..V260StartingHistory.HistorySize]);
        remaining = remaining[V260StartingHistory.HistorySize..];
        Append(ref remaining, V260StartingWorld.Build(defaults.World, option.Gift, option.ClassId));
        Append(ref remaining, V260StartingTail.Build(start, owner));

        // Inactive history entries and the unused serializer buffer remain zero.
        MD5.HashData(data, entry.AsSpan(0, 16));
        CharacterCopy.ValidateSlot(entry, owner, true);
        CreationComparison.CheckBlocks(data, start.Profile, StartCheck.World, creationOwner: owner, reviewed: draft);
        var character = new Character(name, (uint)option.Draft.Origin.Level, TimeSpan.Zero);
        if (SaveReader.ReadCharacter(start.Profile) != character)
            throw new InvalidDataException("The generated profile differs from the proposed character.");
        return new(new(slot, character), entry, start.Profile);
    }

    private static void Append(ref Span<byte> destination, ReadOnlySpan<byte> section)
    {
        section.CopyTo(destination);
        destination = destination[section.Length..];
    }
}
