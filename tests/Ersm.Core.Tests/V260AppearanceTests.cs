using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class V260AppearanceTests
{
    private static readonly CharacterDraft Warrior = new(2, "Test",
        StartingClass.BaseClasses.Single(c => c.Name == "Vagabond"), "Type A", "Warrior", "None");

    [Theory]
    [InlineData("Young", 0)]
    [InlineData("Mature", 1)]
    [InlineData("Aged", 2)]
    public void WarriorAgeChangesOnlyTheModelInBothCopies(string age, int model)
    {
        var draft = Warrior with { Age = age };
        var appearance = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        Assert.Equal(model, V260Appearance.WarriorFaceModel(age.ToLowerInvariant()));
        var expected = V260Appearance.Build(1, 0).SlotData;
        expected[0x10] = (byte)model;
        Assert.Equal(expected, appearance.SlotData);

        var start = V260Start.Build(0, draft.Name, 1, 0, 0, 0, appearance.ProfileFace);
        Assert.True(start.Profile.AsSpan(0x3A, 288).SequenceEqual(expected.AsSpan(4, 288)));
        Assert.Equal(model, ReadInt32LittleEndian(start.Profile.AsSpan(0x46)));
        Assert.Equal(((byte)143, (byte)103, (byte)79), appearance.Skin);
        Assert.Equal(((byte)70, (byte)48, (byte)29), appearance.Hair);
        Assert.Equal(((byte)26, (byte)15, (byte)5), appearance.Eyes);
    }

    [Fact]
    public void UnsupportedDraftsDoNotFallBackToDefaultAppearance()
    {
        Assert.Null(V260Appearance.FromDraft(Warrior with { Body = "Type B" }));
        Assert.Null(V260Appearance.FromDraft(Warrior with { Appearance = "Loner" }));
        Assert.Null(V260Appearance.FromDraft(Warrior with { Age = "Unknown" }));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(1, -1));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(1, 3));
    }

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
