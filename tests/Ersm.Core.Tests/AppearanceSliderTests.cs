using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class AppearanceSliderTests : EditorFixture
{
    // Synthetic controls exercise the pipeline without claiming an in-game mapping.
    private static readonly V260CreationOption Start = V260CreationOption.All.First();
    private static readonly AppearanceSlider Field = new(Start, "Test shape", 4, 0, 255);
    private static readonly AppearanceSlider Other = new(Start, "Test width", 5, 10, 230);
    private static int Marker(byte[] entry)
    {
        var data = entry.AsSpan(16);
        return 16 + CreationComparison.FaceOffset(data, CreationComparison.PlayerOffset(data)) - 4;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(73)]
    [InlineData(255)]
    public void OnlyChangesReviewedStructureBytesAndEntryChecksum(int value)
    {
        var looks = AppearanceEdits.Empty.WithValue(Field, value).WithValue(Other, 114);
        var standard = V260NativeStart.Build(Start, 2, "Test", Profile.SteamId, new byte[16]);
        var custom = V260NativeStart.Build(Start, 2, "Test", Profile.SteamId, new byte[16], looks);
        var reset = looks.WithValue(Field, Field.Default).WithValue(Other, Other.Default);
        Assert.Same(AppearanceEdits.Empty, reset);
        var restored = V260NativeStart.Build(Start, 2, "Test", Profile.SteamId, new byte[16], reset);
        Assert.True(restored.Entry.AsSpan().SequenceEqual(standard.Entry));
        Assert.Equal(standard.Profile, restored.Profile);
        int offset = Marker(standard.Entry) + 0x34;
        standard.Entry[offset] = standard.Profile[0x3A + 0x30] = (byte)value;
        standard.Entry[offset + 1] = standard.Profile[0x3A + 0x31] = 114;
        Assert.True(custom.Entry.AsSpan(16).SequenceEqual(standard.Entry.AsSpan(16)));
        Assert.Equal(standard.Profile, custom.Profile);
        Assert.Equal(118, Field.Default);
        Assert.Contains($"Test shape 118 → {value}", looks.Summary);
    }

    [Fact]
    public void RejectsInvalidFieldsAndIncompatibleStarts()
    {
        foreach (int value in new[] { -1, 9, 231, 256 })
            Assert.Throws<ArgumentOutOfRangeException>(() => AppearanceEdits.Empty.WithValue(Other, value));
        foreach (int index in new[] { -1, 64 })
            Assert.Throws<ArgumentException>(() => new AppearanceSlider(Start, "Test", index, 0, 255));
        var looks = AppearanceEdits.Empty.WithValue(Field, 73);
        foreach (var option in V260CreationOption.All.Skip(1))
            Assert.Throws<InvalidDataException>(() => V260Appearance.FromDraft(option.Draft with { Looks = looks }));
    }

    [Fact]
    public void ReviewedEditsAreImmutableExportOnlyAndVerifiedInBothCopies()
    {
        var steam = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        var template = CreationTemplate.NativeStarts(Profile.SteamId).First();
        var before = CurrentHash;
        var edits = AppearanceEdits.Empty.WithValue(Field, 73);
        var preview = steam.PreviewCreation(before, 2, template, "Test", edits);
        edits = edits.WithValue(Field, 0);
        Assert.Equal(0, edits.ValueFor(Field));
        Assert.Equal(73, preview.Draft.Looks.ValueFor(Field));
        Assert.Contains("Test shape 118 → 73", preview.Draft.Summary);
        Assert.Throws<InvalidDataException>(() => steam.WriteCreation(preview, null, true, Closed));
        steam.WriteCreation(preview, Destination, true, Closed);
        Assert.Equal(before, CurrentHash);
        Assert.Equal(0, CreationComparison.VerifyRoster(Profile.FilePath, Destination, 2));
        CreationComparison.VerifyDraft(Destination, preview.Draft);
        Assert.Throws<InvalidDataException>(() =>
            CreationComparison.VerifyPreset(Destination, 2, StartCheck.World, "Warrior", "Young"));
        var payload = preview.CreatePayload();
        void Verify() => CreationComparison.CheckBlocks(payload.Entry.AsSpan(16), payload.Profile,
            StartCheck.World, reviewed: preview.Draft);
        int marker = Marker(payload.Entry);
        foreach (var (bytes, offset) in new[] { (payload.Entry, marker + 0x34), (payload.Profile, 0x3A + 0x30),
            (payload.Entry, marker + V260Appearance.Size - 1) })
        {
            bytes[offset] ^= 1;
            Assert.Throws<InvalidDataException>(Verify);
            bytes[offset] ^= 1;
        }
        Verify();
    }

    [Fact]
    public void RejectsRepeatedSlotsAndNonIndependentCheckValuesBeforeOpeningSave()
    {
        foreach (var check in new SliderSample[] { new(1, 73), new(11, 73), new(4, 118), new(4, 255), new(4, -1) })
            Assert.Throws<InvalidDataException>(() => AppearanceComparison.FindStructureIndex("unused",
                new(1, 118), new(2, 0), new(3, 255), check));
    }

    [Fact]
    public void PredictsFourthSlotAndRejectsLinkedFieldsOrProfileDrift()
    {
        int offset = 0;
        foreach (var (slot, value) in new[] { (2, 118), (5, 0), (7, 255), (9, 73) })
        {
            var payload = V260NativeStart.Build(Start, slot, "Shape", Profile.SteamId, new byte[16],
                AppearanceEdits.Empty.WithValue(Field, value));
            Save.Bytes[Flag(slot)] = 1;
            payload.Entry.CopyTo(Save.Bytes, Entry(slot));
            payload.Profile.CopyTo(Save.Bytes, SaveLayout.Profile(slot));
            offset = Entry(slot) + Marker(payload.Entry);
        }
        Save.Write(Profile.FilePath);
        string hash = CurrentHash;
        int Compare(int check = 73) => AppearanceComparison.FindStructureIndex(Profile.FilePath,
            new(2, 118), new(5, 0), new(7, 255), new(9, check));
        Assert.Equal(4, Compare());
        Assert.Throws<InvalidDataException>(() => Compare(74));
        Assert.Equal(hash, CurrentHash);
        var sample = Assert.Single(CreationTemplate.Discover(Path.GetDirectoryName(Profile.FilePath)!, Profile.SteamId));
        Assert.Equal(2, sample.SourceSlot);
        Assert.Empty(sample.Sliders);
        Assert.Throws<InvalidDataException>(() => sample.Create(2, "Test", Profile.SteamId, [],
            AppearanceEdits.Empty.WithValue(Field, 10)));
        Save.Bytes[SaveLayout.Profile(9) + 0x3A + 0x31] ^= 1;
        Save.Write(Profile.FilePath);
        Assert.Contains("profile", Assert.Throws<InvalidDataException>(() => Compare()).Message);
        Save.Bytes[offset + 0x35] ^= 1;
        Save.Write(Profile.FilePath);
        Assert.Contains("prediction", Assert.Throws<InvalidDataException>(() => Compare()).Message);
    }
}
