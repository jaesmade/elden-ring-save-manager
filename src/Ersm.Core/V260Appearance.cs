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

    public static int? WarriorFaceModel(string? age) => WarriorFaceModel(1, age);

    // The save uses 1 for Type A and 0 for Type B.
    internal static int? WarriorFaceModel(byte bodyCode, string? age) => (bodyCode, age?.ToUpperInvariant()) switch
    {
        (1, "YOUNG") => 0,
        (1, "MATURE") => 1,
        (1, "AGED") => 2,
        (0, "YOUNG") => 10,
        (0, "MATURE") => 11,
        (0, "AGED") => 12,
        _ => null
    };

    public static V260Appearance? FromDraft(CharacterDraft draft)
    {
        if (draft.Appearance != "Warrior") return null;
        byte? body = draft.Body switch { "Type A" => 1, "Type B" => 0, _ => null };
        return body is byte code && WarriorFaceModel(code, draft.Age) is int model ? Build(code, model) : null;
    }

    internal static V260Appearance Build(byte bodyCode, int faceModel)
    {
        if ((bodyCode, faceModel) is not ((1, 0 or 1 or 2) or (0, 10 or 11 or 12)))
            throw new InvalidDataException("Unverified body and face model combination.");

        bool typeB = bodyCode == 0;
        var result = new V260Appearance();
        var slot = result.SlotData.AsSpan();
        WriteInt32LittleEndian(slot, -1);
        "FACE"u8.CopyTo(slot[4..]);
        V260Start.Put(slot, 8, [4, V260Start.FaceSize]);
        // Face, hair, eyes, brows, beard, accessory, decal and lashes.
        V260Start.Put(slot, 0x10, typeB ? [faceModel, 105, 0, 15, 0, 0, 0, 2] : [faceModel, 9, 0, 3, 1, 0, 0, 2]);

        ReadOnlySpan<byte> structure = typeB ?
        [
            75, 165, 0, 0, 120, 115, 178, 140, 105, 128, 108, 110, 128, 128, 128, 128,
            128, 128, 128, 188, 118, 228, 88, 128, 178, 0, 128, 78, 68, 92, 0, 38,
            120, 0, 128, 128, 120, 128, 125, 98, 95, 170, 208, 68, 158, 180, 128, 205,
            125, 175, 158, 128, 215, 125, 128, 60, 178, 130, 158, 91, 140, 128, 158, 160
        ] :
        [
            205, 108, 0, 0, 118, 168, 108, 88, 188, 98, 148, 78, 168, 98, 68, 128,
            138, 108, 108, 138, 138, 198, 58, 128, 178, 0, 128, 78, 68, 115, 0, 178,
            128, 0, 118, 108, 98, 118, 128, 168, 98, 140, 198, 138, 128, 168, 128, 118,
            105, 208, 138, 128, 128, 135, 198, 98, 198, 125, 38, 188, 85, 138, 158, 70
        ];
        structure.CopyTo(slot[0x30..]);
        var faceGen = slot.Slice(0x70, 64);
        faceGen[0] = 128;
        faceGen[5..10].Fill(128);
        faceGen[19..23].Fill(128);
        faceGen[27..63].Fill(128);
        slot.Slice(0xB0, 7).Fill(128); // neutral body scales

        ReadOnlySpan<byte> cosmetics = typeB ?
        [
            171, 125, 99, 160, 255, 0, 50, 20, 30, 25, 0, 255, 65, 65, 30, 0,
            0, 0, 65, 15, 9, 3, 40, 40, 20, 30, 0, 255, 87, 87, 128, 210,
            128, 128, 71, 37, 24, 128, 1, 0, 70, 48, 29
        ] :
        [
            143, 103, 79, 160, 255, 215, 80, 20, 30, 25, 0, 255, 65, 65, 0, 0,
            0, 0, 100, 50, 25, 0, 30, 40, 20, 30, 20, 255, 87, 87, 128, 210,
            128, 128, 71, 37, 24, 128, 1, 0, 70, 48, 29
        ];
        cosmetics.CopyTo(slot[SkinOffset..]);
        ReadOnlySpan<byte> eye = typeB
            ? [78, 103, 44, 220, 0, 100, 100, 100, 255, 255, 255, 128]
            : [26, 15, 5, 200, 0, 100, 100, 100, 255, 255, 255, 138];
        eye.CopyTo(slot[EyeOffset..]);
        eye.CopyTo(slot[0xEE..]);
        ReadOnlySpan<byte> hair = typeB ? [70, 48, 29, 148, 128, 30] : [70, 48, 29, 78, 128, 80];
        hair.CopyTo(slot[HairOffset..]);
        hair.CopyTo(slot[0x100..]);
        hair.CopyTo(slot[0x106..]);
        slot[0x10F..0x112].Fill(60);

        // Override flags and inactive override IDs only occur in the slot.
        slot[0x124..0x127].Fill(1);
        slot[0x127..].Fill(0xFF);
        return result;
    }
}
