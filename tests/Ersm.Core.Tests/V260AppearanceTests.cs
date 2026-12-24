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
    public void TypeBUsesItsOwnWarriorDefaults()
    {
        var draft = Warrior with { Body = "Type B" };
        var young = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        Assert.Equal(10, ReadInt32LittleEndian(young.ProfileFace[12..]));
        Assert.Equal(105, ReadInt32LittleEndian(young.ProfileFace[16..]));
        Assert.Equal(15, ReadInt32LittleEndian(young.ProfileFace[24..]));
        Assert.Equal(0, ReadInt32LittleEndian(young.ProfileFace[28..]));
        Assert.Equal(75, young.SlotData[0x30]);
        Assert.Equal(160, young.SlotData[0x6F]);
        Assert.Equal(((byte)171, (byte)125, (byte)99), young.Skin);
        Assert.Equal(((byte)70, (byte)48, (byte)29), young.Hair);
        Assert.Equal(((byte)78, (byte)103, (byte)44), young.Eyes);
        Assert.True(young.SlotData.AsSpan(0xE2, 12).SequenceEqual(young.SlotData.AsSpan(0xEE, 12)));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(1, 10));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(0, 13));
    }

    [Theory]
    [InlineData("Young", 10)]
    [InlineData("Mature", 11)]
    [InlineData("Aged", 12)]
    public void ResolvesTypeBAgeFromBodyAndChecksBothCopies(string age, int model)
    {
        var draft = Warrior with { Body = "Type B", Age = age };
        var appearance = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        var expected = V260Appearance.Build(0, 10, "Warrior").SlotData;
        expected[0x10] = (byte)model;
        Assert.Equal(expected, appearance.SlotData);
        var start = V260Start.Build(0, draft.Name, 0, 0, 0, 0, appearance.ProfileFace);
        Assert.Equal(model, ReadInt32LittleEndian(start.Profile.AsSpan(0x46)));
        var inv = V260Inventory.Build(start, 123);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inv.ItemTable.CopyTo(data, 32);
        inv.PlayerToFace.CopyTo(data, 32 + inv.ItemTable.Length);
        int marker = 32 + inv.ItemTable.Length + inv.PlayerToFace.Length - 4;
        appearance.SlotData.CopyTo(data, marker);
        Assert.Equal(0, CreationComparison.CheckBlocks(data, start.Profile, age: age.ToLowerInvariant()));
        Assert.Equal(0, CreationComparison.CheckBlocks(data, start.Profile, faceModel: model));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, faceModel: model - 10));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, age: "Unknown"));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, age: age == "Young" ? "Mature" : "Young"));
        start.Profile[0x46] ^= 1;
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, age: age));
    }

    [Fact]
    public void GeneratesYoungTypeATruthSeekerAndChecksBothCopies()
    {
        var draft = Warrior with { Appearance = "Truth-Seeker" };
        var appearance = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        Assert.Equal(140, ReadInt32LittleEndian(appearance.ProfileFace[12..]));
        Assert.Equal(113, ReadInt32LittleEndian(appearance.ProfileFace[16..]));
        Assert.Equal(7, ReadInt32LittleEndian(appearance.ProfileFace[24..]));
        Assert.Equal(155, appearance.SlotData[0x30]);
        Assert.Equal(235, appearance.SlotData[0x6F]);
        Assert.Equal(88, appearance.SlotData[0xB0]);
        Assert.Equal(((byte)103, (byte)70, (byte)52), appearance.Skin);
        Assert.Equal(((byte)25, (byte)14, (byte)5), appearance.Hair);
        Assert.Equal(((byte)11, (byte)5, (byte)2), appearance.Eyes);
        Assert.Equal(new byte[] { 30, 20, 5 }, appearance.SlotData[0x10C..0x10F]);

        var start = V260Start.Build(0, draft.Name, 1, 0, 0, 0, appearance.ProfileFace);
        var inv = V260Inventory.Build(start, 1234, V260Inventory.Allocation.AlternateOrder);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inv.ItemTable.CopyTo(data, 32);
        inv.PlayerToFace.CopyTo(data, 32 + inv.ItemTable.Length);
        int marker = 32 + inv.ItemTable.Length + inv.PlayerToFace.Length - 4;
        appearance.SlotData.CopyTo(data, marker);
        inv.Storage.CopyTo(data, marker + V260Appearance.Size);
        int Check() => CreationComparison.CheckBlocks(data, start.Profile, StartCheck.Inventory,
            age: "young", preset: "truth-seeker");
        Assert.Equal(0, Check());
        Assert.Equal(0, CreationComparison.CheckBlocks(data, start.Profile, faceModel: 140));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, age: "Young"));
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile,
            age: "Mature", preset: "Truth-Seeker"));
        data[marker + 0xB0] ^= 1;
        Assert.Throws<InvalidDataException>(() => Check());
        data[marker + 0xB0] ^= 1;
        start.Profile[0x46] ^= 1;
        Assert.Throws<InvalidDataException>(() => Check());
    }

    [Theory]
    [InlineData("Type A", 1, "Young", 140)]
    [InlineData("Type A", 1, "Mature", 141)]
    [InlineData("Type A", 1, "Aged", 142)]
    [InlineData("Type B", 0, "Young", 140)]
    [InlineData("Type B", 0, "Mature", 141)]
    [InlineData("Type B", 0, "Aged", 142)]
    public void TruthSeekerSharesAgeModelsButChecksBodySpecificDefaults(string body, byte code, string age, int model)
    {
        var draft = Warrior with { Body = body, Age = age, Appearance = "Truth-Seeker" };
        var appearance = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        var expected = V260Appearance.Build(code, 140).SlotData;
        WriteInt32LittleEndian(expected.AsSpan(0x10), model);
        Assert.Equal(expected, appearance.SlotData);
        Assert.Equal(((byte)103, (byte)70, (byte)52), appearance.Skin);
        if (code == 0)
        {
            Assert.Equal(115, ReadInt32LittleEndian(appearance.ProfileFace[16..]));
            Assert.Equal(11, ReadInt32LittleEndian(appearance.ProfileFace[24..]));
            Assert.Equal(127, appearance.SlotData[0x70]);
            Assert.Equal(new byte[] { 128, 88, 88, 128, 128, 128, 128 }, appearance.SlotData[0xB0..0xB7]);
            Assert.Equal(((byte)35, (byte)27, (byte)19), appearance.Hair);
            Assert.Equal(((byte)37, (byte)15, (byte)5), appearance.Eyes);
        }

        var start = V260Start.Build(0, draft.Name, code, 0, 0, 0, appearance.ProfileFace);
        var inv = V260Inventory.Build(start, 123);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inv.ItemTable.CopyTo(data, 32);
        inv.PlayerToFace.CopyTo(data, 32 + inv.ItemTable.Length);
        int marker = 32 + inv.ItemTable.Length + inv.PlayerToFace.Length - V260Appearance.MarkerSize;
        appearance.SlotData.CopyTo(data, marker);
        int Check() => CreationComparison.CheckBlocks(data, start.Profile, age: age, preset: "truth-seeker");
        Assert.Equal(0, Check());
        Assert.Equal(0, CreationComparison.CheckBlocks(data, start.Profile, faceModel: model));

        // The same model ID with both copies from the other body must fail.
        var other = V260Appearance.Build((byte)(1 - code), model);
        other.SlotData.CopyTo(data, marker);
        other.ProfileFace.CopyTo(start.Profile.AsSpan(0x3A));
        Assert.Equal(0, CreationComparison.CheckBlocks(data, start.Profile));
        Assert.Throws<InvalidDataException>(() => Check());
        Assert.Throws<InvalidDataException>(() => CreationComparison.CheckBlocks(data, start.Profile, faceModel: model));
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(code, 143));
    }

    [Theory]
    [InlineData("Type A", 1, "Young", 110)]
    [InlineData("Type A", 1, "Mature", 111)]
    [InlineData("Type A", 1, "Aged", 112)]
    [InlineData("Type B", 0, "Young", 10)]
    [InlineData("Type B", 0, "Mature", 11)]
    [InlineData("Type B", 0, "Aged", 12)]
    public void GeneratesAristocratByPresetAndChecksSharedModels(string body, byte code, string age, int model)
    {
        var draft = Warrior with { Body = body, Age = age, Appearance = "Aristocrat" };
        var appearance = Assert.IsType<V260Appearance>(V260Appearance.FromDraft(draft));
        Assert.Equal(model, ReadInt32LittleEndian(appearance.ProfileFace[12..]));
        Assert.Equal(code == 1 ? 5 : 106, ReadInt32LittleEndian(appearance.ProfileFace[16..]));
        Assert.Equal(code == 1 ? 123 : 105, appearance.SlotData[0x8E]);
        Assert.Equal(((byte)209, (byte)177, (byte)157), appearance.Skin);
        Assert.Equal(((byte)114, (byte)89, (byte)57), appearance.Hair);
        Assert.Equal(((byte)71, (byte)48, (byte)24), appearance.Eyes);

        var start = V260Start.Build(0, draft.Name, code, 0, 0, 0, appearance.ProfileFace);
        var inv = V260Inventory.Build(start, 123);
        var data = new byte[2621440];
        WriteInt32LittleEndian(data, 260);
        inv.ItemTable.CopyTo(data, 32);
        inv.PlayerToFace.CopyTo(data, 32 + inv.ItemTable.Length);
        int marker = 32 + inv.ItemTable.Length + inv.PlayerToFace.Length - V260Appearance.MarkerSize;
        appearance.SlotData.CopyTo(data, marker);
        int Named(string preset) => CreationComparison.CheckBlocks(data, start.Profile, age: age, preset: preset);
        int Numeric() => CreationComparison.CheckBlocks(data, start.Profile, faceModel: model);
        Assert.Equal(0, Named("aristocrat"));
        Assert.Equal(0, Numeric());
        Assert.Throws<InvalidDataException>(() => Named("Warrior"));
        data[marker + 0x8E] ^= 1;
        start.Profile[0x3A + 0x8E - V260Appearance.MarkerSize] ^= 1;
        Assert.Throws<InvalidDataException>(() => Numeric());
        Assert.Throws<InvalidDataException>(() => Named("Aristocrat"));

        if (code != 0) return;
        Assert.Throws<InvalidDataException>(() => V260Appearance.Build(code, model));
        var warrior = V260Appearance.Build(code, model, "Warrior");
        warrior.SlotData.CopyTo(data, marker);
        Assert.Throws<InvalidDataException>(() => Numeric());
        warrior.ProfileFace.CopyTo(start.Profile.AsSpan(0x3A));
        Assert.Equal(0, Numeric());
        Assert.Equal(0, Named("Warrior"));
        Assert.Throws<InvalidDataException>(() => Named("Aristocrat"));
    }

    [Fact]
    public void UnsupportedDraftsDoNotFallBackToDefaultAppearance()
    {
        Assert.Null(V260Appearance.FromDraft(Warrior with { Body = "Unknown" }));
        Assert.Null(V260Appearance.FromDraft(Warrior with { Body = "Type B", Appearance = "Loner" }));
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
