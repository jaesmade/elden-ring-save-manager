using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Player, equipment and profile blocks shared by generation and comparison.
internal sealed record V260Start(byte[] Player, byte[] Equipment, byte[] Profile)
{
    internal const int PlayerSize = 0x1B0;
    internal const int FaceSize = 0x120;
    internal const int EquipmentSize = 22 * 4;
    internal V260Keepsake Keepsake => V260Keepsake.FromCode(Player[0xBB]);
    // Untagged goods IDs, in memorized slot order. The same list drives
    // carried goods, spell slots, acquisition history and the player checksum.
    internal ReadOnlySpan<uint> Spells => StartingSpells(Player[0xB7]);
    internal static ReadOnlySpan<uint> StartingSpells(byte classId) => classId switch
    {
        4 => [4000, 4070],
        5 => [6421, 6000],
        6 => [6420, 6510],
        8 => [4390],
        _ => []
    };

    // Observed fresh starts. IDs are independent of the order in the desktop menu.
    private sealed record Defaults(StartingClass Origin, int Hp, int Fp, int Stamina,
        int[] Defenses, int[] Weapons, int[] Armor);

    private static StartingClass Origin(string name) => StartingClass.All.Single(c => c.Name == name);

    private static readonly Dictionary<byte, Defaults> Starts = new()
    {
        [0] = new(Origin("Vagabond"), 522, 78, 97, [173, 173, 225, 152, 225, 145, 145],
            [31330000, 2000000, 110000, 18000000], [660000, 660100, 660200, 660300]),
        [1] = new(Origin("Warrior"), 434, 85, 97, [239, 239, 189, 217, 189, 208, 208],
            [7140000, 7140000, 30090000], [670000, 670100, 670200, 670300]),
        [2] = new(Origin("Hero"), 499, 75, 99, [208, 208, 165, 191, 165, 188, 188],
            [31230000, 14000000], [730000, 730100, 730200, 730300]),
        [3] = new(Origin("Bandit"), 414, 82, 96, [222, 222, 165, 227, 165, 211, 211],
            [30000000, 1090000, 40000000, 110000, 110000, 110000, 50030000],
            [1401000, 931100, 930200, 930300]),
        [4] = new(Origin("Astrologer"), 396, 95, 94, [204, 204, 146, 271, 146, 292, 292],
            [30080000, 33130000, 110000, 2010000], [630000, 630100, 630200, 630300]),
        [5] = new(Origin("Prophet"), 414, 91, 92, [178, 178, 136, 270, 136, 249, 249],
            [34000000, 16000000, 30030000], [620000, 622100, 10200, 620300]),
        [6] = new(Origin("Confessor"), 414, 88, 96, [239, 239, 208, 227, 208, 208, 208],
            [31300000, 2020000, 34000000], [880000, 880100, 880200, 880300]),
        [7] = new(Origin("Samurai"), 455, 82, 101, [227, 227, 204, 220, 204, 182, 182],
            [41000000, 9000000, 30070000, 110000, 110000, 110000, 50000000, -1, 50010000],
            [870000, 871100, 870200, 870300]),
        [8] = new(Origin("Prisoner"), 434, 85, 97, [189, 189, 173, 223, 173, 229, 229],
            [33000000, 5000000, 30110000], [890000, 890100, 10200, 890300]),
        [9] = new(Origin("Wretch"), 414, 78, 96, [90, 90, 90, 100, 90, 90, 90],
            [110000, 11010000], [10000, 10100, 10200, 10300]),
        [10] = new(Origin("Idus Knight"), 414, 85, 97, [151, 151, 188, 133, 188, 126, 126],
            [31540000, 67530000], [5350000, 5350100, 5350200, 5350300]),
        [11] = new(Origin("Heavy Knight"), 499, 72, 108, [189, 189, 272, 188, 272, 169, 169],
            [110000, 8530000], [5370000, 5370100, 5370200, 5370300])
    };

    internal static StartingClass OriginFor(byte id) => FindOrigin(id)
        ?? throw new InvalidDataException($"No verified starting data for class ID {id}.");
    internal static StartingClass? FindOrigin(byte id) => Starts.GetValueOrDefault(id)?.Origin;

    internal static V260Start Build(byte classId, string name, byte bodyCode, byte optionCode,
        byte keepsakeCode, uint seconds, ReadOnlySpan<byte> face)
    {
        if (!Starts.TryGetValue(classId, out var defaults))
            throw new InvalidDataException($"No verified starting data for class ID {classId}.");
        if (CharacterDraft.NameError(name) is string error) throw new InvalidDataException(error);
        // Code 2 has only been seen on Type A Vagabonds without a keepsake.
        bool knownOption = optionCode <= 1 || (optionCode, classId, bodyCode, keepsakeCode) == (2, 0, 1, 0);
        if (bodyCode > 1 || !knownOption)
            throw new InvalidDataException("Unrecognized starting options.");
        var gift = V260Keepsake.FromCode(keepsakeCode);
        if (keepsakeCode is not (0 or 3) && (classId, bodyCode, optionCode) != (0, 1, 0))
            throw new InvalidDataException("Unverified keepsake for this start.");
        if (face.Length != FaceSize || !face.StartsWith("FACE"u8)
            || ReadUInt32LittleEndian(face[4..]) != 4 || ReadUInt32LittleEndian(face[8..]) != FaceSize)
            throw new InvalidDataException("Unrecognized starting appearance.");

        var origin = defaults.Origin;
        var player = new byte[PlayerSize];
        var profile = new byte[ProfileSize];
        var equipment = new byte[EquipmentSize];
        int hp = keepsakeCode == 1 ? 553 : defaults.Hp;
        Put(player, 0x08, [hp, hp, defaults.Hp]);
        Put(player, 0x14, [defaults.Fp, defaults.Fp, defaults.Fp]);
        Put(player, 0x24, [defaults.Stamina, defaults.Stamina, defaults.Stamina]);
        Put(player, 0x34, [origin.Vigor, origin.Mind, origin.Endurance, origin.Strength,
            origin.Dexterity, origin.Intelligence, origin.Faith, origin.Arcane]);
        WriteInt32LittleEndian(player.AsSpan(0x60), origin.Level);
        Put(player, 0x70, defaults.Defenses);
        Encoding.Unicode.GetBytes(name, player.AsSpan(0x94, 32));
        player[0xB6] = bodyCode;
        player[0xB7] = classId;
        player[0xBA] = optionCode;
        player[0xBB] = keepsakeCode;
        player[0xF9] = 3;
        player[0xFA] = 1;

        player.AsSpan(0x94, 32).CopyTo(profile);
        WriteInt32LittleEndian(profile.AsSpan(0x22), origin.Level);
        WriteUInt32LittleEndian(profile.AsSpan(0x26), seconds);
        Put(profile, 0x2E, [0x0A010000, 10010, -1]);
        face.CopyTo(profile.AsSpan(0x3A));
        Put(profile, 0x15A, [-1, 0, 1]);
        equipment.AsSpan().Fill(0xFF);
        Put(equipment, 0, [110000, 110000, 110000, 110000, 110000, 110000]);
        Put(equipment, 0, defaults.Weapons);
        Put(equipment, 12 * 4, defaults.Armor);
        if (gift.Slot == V260Keepsake.Placement.Talisman)
        {
            WriteUInt32LittleEndian(equipment.AsSpan(17 * 4), gift.ItemId);
            WriteUInt32LittleEndian(profile.AsSpan(0x17E + 17 * 4), gift.Handle);
        }
        equipment.CopyTo(profile, 0x1D6);
        Put(profile, 0x22E, [-1, -1]);
        for (int i = 0; i < 16; i++)
        {
            int item = ReadInt32LittleEndian(equipment.AsSpan(i * 4));
            if (item == -1) continue;
            uint kind = i < 12 ? 0x80000000u : 0x90000000u;
            WriteUInt32LittleEndian(profile.AsSpan(0x17E + i * 4), kind | ((uint)item & 0x7FFFFF));
        }
        profile[0x242] = bodyCode;
        profile[0x243] = classId;
        profile[0x244] = keepsakeCode;
        profile[0x247] = 1;
        return new(player, equipment, profile);
    }

    internal static void Put(Span<byte> target, int offset, ReadOnlySpan<int> values)
    {
        foreach (int value in values)
        {
            WriteInt32LittleEndian(target[offset..], value);
            offset += 4;
        }
    }
}
