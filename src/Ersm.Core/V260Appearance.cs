using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

// Observed fresh-start defaults only. Face model IDs are independent of UI list order.
// Field layout: https://elden-ring-save-manager.readthedocs.io/en/main/technical/save-format/elden-ring/
public sealed class V260Appearance
{
    private V260Appearance() { }

    internal const int MarkerSize = 4;
    internal const int TrailerSize = 11;
    internal const int Size = MarkerSize + V260Start.FaceSize + TrailerSize;
    internal byte[] SlotData { get; } = new byte[Size];
    internal ReadOnlySpan<byte> ProfileFace => SlotData.AsSpan(MarkerSize, V260Start.FaceSize);

    private const int SkinOffset = 0xB7, EyeOffset = 0xE2, HairOffset = 0xFA;
    public (byte R, byte G, byte B) Skin => ColorAt(SkinOffset);
    public (byte R, byte G, byte B) Hair => ColorAt(HairOffset);
    public (byte R, byte G, byte B) Eyes => ColorAt(EyeOffset);

    private (byte, byte, byte) ColorAt(int offset)
        => (SlotData[offset], SlotData[offset + 1], SlotData[offset + 2]);

    // The save uses 1 for Type A and 0 for Type B. An absent model means
    // that the preset has not been verified for that age.
    private sealed record Template(byte BodyCode, string Name, int Young, int? Mature, int? Aged,
        int[] Models, byte Head, byte[] Structure, byte[] Cosmetics, byte[] Eye, byte[] Hair, byte[] FinalColors);

    // Model order after the face is hair, eyes, brows, beard, accessory, decal and lashes.
    private static readonly Template[] Templates =
    [
        new(1, "Warrior", 0, 1, 2, Models: [9, 0, 3, 1, 0, 0, 2], Head: 128,
            Structure: [
                205, 108, 0, 0, 118, 168, 108, 88, 188, 98, 148, 78, 168, 98, 68, 128,
                138, 108, 108, 138, 138, 198, 58, 128, 178, 0, 128, 78, 68, 115, 0, 178,
                128, 0, 118, 108, 98, 118, 128, 168, 98, 140, 198, 138, 128, 168, 128, 118,
                105, 208, 138, 128, 128, 135, 198, 98, 198, 125, 38, 188, 85, 138, 158, 70
            ],
            Cosmetics: [
                143, 103, 79, 160, 255, 215, 80, 20, 30, 25, 0, 255, 65, 65, 0, 0,
                0, 0, 100, 50, 25, 0, 30, 40, 20, 30, 20, 255, 87, 87, 128, 210,
                128, 128, 71, 37, 24, 128, 1, 0, 70, 48, 29
            ],
            Eye: [26, 15, 5, 200, 0, 100, 100, 100, 255, 255, 255, 138],
            Hair: [70, 48, 29, 78, 128, 80], FinalColors: [0, 0, 0, 60, 60, 60]),
        new(0, "Warrior", 10, 11, 12, Models: [105, 0, 15, 0, 0, 0, 2], Head: 128,
            Structure: [
                75, 165, 0, 0, 120, 115, 178, 140, 105, 128, 108, 110, 128, 128, 128, 128,
                128, 128, 128, 188, 118, 228, 88, 128, 178, 0, 128, 78, 68, 92, 0, 38,
                120, 0, 128, 128, 120, 128, 125, 98, 95, 170, 208, 68, 158, 180, 128, 205,
                125, 175, 158, 128, 215, 125, 128, 60, 178, 130, 158, 91, 140, 128, 158, 160
            ],
            Cosmetics: [
                171, 125, 99, 160, 255, 0, 50, 20, 30, 25, 0, 255, 65, 65, 30, 0,
                0, 0, 65, 15, 9, 3, 40, 40, 20, 30, 0, 255, 87, 87, 128, 210,
                128, 128, 71, 37, 24, 128, 1, 0, 70, 48, 29
            ],
            Eye: [78, 103, 44, 220, 0, 100, 100, 100, 255, 255, 255, 128],
            Hair: [70, 48, 29, 148, 128, 30], FinalColors: [0, 0, 0, 60, 60, 60]),
        new(1, "Truth-Seeker", 140, null, null, Models: [113, 0, 7, 1, 0, 0, 1], Head: 88,
            Structure: [
                155, 60, 0, 0, 100, 148, 75, 135, 138, 108, 210, 48, 128, 128, 128, 128,
                128, 128, 138, 120, 138, 0, 190, 128, 10, 0, 141, 80, 188, 148, 0, 158,
                128, 0, 128, 128, 131, 128, 128, 120, 165, 168, 0, 88, 88, 125, 8, 130,
                98, 110, 208, 200, 158, 128, 118, 98, 118, 28, 50, 128, 128, 150, 30, 235
            ],
            Cosmetics: [
                103, 70, 52, 130, 255, 255, 70, 39, 29, 41, 0, 255, 65, 65, 0, 0,
                0, 0, 0, 50, 25, 0, 20, 70, 69, 69, 20, 255, 189, 122, 128, 210,
                128, 128, 71, 37, 24, 128, 1, 0, 25, 14, 5
            ],
            Eye: [11, 5, 2, 220, 0, 100, 100, 100, 255, 255, 255, 158],
            Hair: [25, 14, 5, 88, 128, 0], FinalColors: [30, 20, 5, 60, 60, 60])
    ];

    public static int? WarriorFaceModel(string? age) => FaceModel(1, "Warrior", age);

    internal static int? FaceModel(byte bodyCode, string preset, string? age)
    {
        var template = Templates.SingleOrDefault(t => t.BodyCode == bodyCode
            && t.Name.Equals(preset, StringComparison.OrdinalIgnoreCase));
        return age?.ToUpperInvariant() switch
        {
            "YOUNG" => template?.Young,
            "MATURE" => template?.Mature,
            "AGED" => template?.Aged,
            _ => null
        };
    }

    public static V260Appearance? FromDraft(CharacterDraft draft)
    {
        byte? body = draft.Body switch { "Type A" => 1, "Type B" => 0, _ => null };
        return body is byte code && FaceModel(code, draft.Appearance, draft.Age) is int model
            ? Build(code, model) : null;
    }

    internal static V260Appearance Build(byte bodyCode, int faceModel)
    {
        var template = Templates.SingleOrDefault(t => t.BodyCode == bodyCode
            && (t.Young == faceModel || t.Mature == faceModel || t.Aged == faceModel))
            ?? throw new InvalidDataException("Unverified body and face model combination.");

        var result = new V260Appearance();
        var slot = result.SlotData.AsSpan();
        WriteInt32LittleEndian(slot, -1);
        "FACE"u8.CopyTo(slot[4..]);
        V260Start.Put(slot, 8, [4, V260Start.FaceSize, faceModel]);
        V260Start.Put(slot, 0x14, template.Models);
        template.Structure.CopyTo(slot[0x30..]);
        var faceGen = slot.Slice(0x70, 64);
        faceGen[0] = 128;
        faceGen[5..10].Fill(128);
        faceGen[19..23].Fill(128);
        faceGen[27..63].Fill(128);
        slot[0xB0] = template.Head;
        slot[0xB1..0xB7].Fill(128);

        template.Cosmetics.CopyTo(slot[SkinOffset..]);
        template.Eye.CopyTo(slot[EyeOffset..]);
        template.Eye.CopyTo(slot[0xEE..]);
        template.Hair.CopyTo(slot[HairOffset..]);
        template.Hair.CopyTo(slot[0x100..]);
        template.Hair.CopyTo(slot[0x106..]);
        template.FinalColors.CopyTo(slot[0x10C..]);

        // Override flags and inactive override IDs only occur in the slot.
        slot[0x124..0x127].Fill(1);
        slot[0x127..].Fill(0xFF);
        return result;
    }
}
