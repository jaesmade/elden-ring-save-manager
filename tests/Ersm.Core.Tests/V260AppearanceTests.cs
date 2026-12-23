using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class V260AppearanceTests
{
    [Fact]
    public void GeneratesIndependentSlotAndProfileDefaults()
    {
        var first = V260Appearance.Build(1, 0);
        var second = V260Appearance.Build(1, 2);
        Assert.Equal(303, first.SlotData.Length);
        Assert.Equal(-1, ReadInt32LittleEndian(first.SlotData));
        Assert.Equal(288, first.ProfileFace.Length);
        Assert.True(first.ProfileFace.StartsWith("FACE"u8));
        Assert.Equal(0, ReadInt32LittleEndian(first.ProfileFace[12..]));
        Assert.Equal(2, ReadInt32LittleEndian(second.ProfileFace[12..]));
        Assert.Equal(9, ReadInt32LittleEndian(second.ProfileFace[16..]));
        Assert.Equal(1, first.SlotData[0x125]);
        Assert.Equal(-1, ReadInt32LittleEndian(first.SlotData.AsSpan(0x12B)));
        first.SlotData[16] = 2;
        Assert.Equal(first.SlotData, second.SlotData);
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(0, 0));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(1, 50));
    }

    [Fact]
    public void DetectsChangesInEitherCopyEvenWhenTheyAgree()
    {
        var appearance = V260Appearance.Build(1, 2);
        var start = V260Start.Build(3, "Test", 1, 0, 0, 0, appearance.ProfileFace);
        var inv = V260Inventory.Build(start, 123);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inv.ItemTable.CopyTo(data, 32);
        inv.PlayerToFace.CopyTo(data, 32 + inv.ItemTable.Length);
        int face = 32 + inv.ItemTable.Length + inv.PlayerToFace.Length;
        appearance.SlotData.CopyTo(data, face - 4);
        void Reject() => Assert.Throws<InvalidDataException>(() =>
            CreationComparison.CheckBlocks(data, start.Profile, faceModel: 2));
        Assert.Equal(3, CreationComparison.CheckBlocks(data, start.Profile, faceModel: 2));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, faceModel: 0));
        foreach (int offset in new[] { -4, 12, 48, 179, 289, 298 })
        {
            data[face + offset] ^= 1;
            Reject();
            data[face + offset] ^= 1;
        }
        start.Profile[58 + 179] ^= 1;
        Reject();
        data[face + 179] ^= 1;
        Assert.Equal(3, CreationComparison.CheckBlocks(data, start.Profile));
        Reject();
    }
}
