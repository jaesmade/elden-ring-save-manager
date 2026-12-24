namespace Ersm.Core.Tests;

public sealed class CreationComparisonTests : EditorFixture
{
    [Fact]
    public void VerifiesOneAdditionAndReportsGlobalTailChangesSeparately()
    {
        const int slot = 10;
        const int index = 0x19003A0 + 0x1344;
        const int profile = 0x1901D0E + 9 * 588;
        const int data = 784 + 9 * 2621456;
        var face = V260Appearance.Build(1, 140);
        var start = V260Start.Build(0, "Test", 1, 0, 0, 17, face.ProfileFace);
        var inventory = V260Inventory.Build(start, 123);
        Save.SetCharacter(slot, "Test", 9, 17);
        inventory.ItemTable.CopyTo(Save.Bytes, data + 32);
        int player = data + 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(Save.Bytes, player);
        face.SlotData.CopyTo(Save.Bytes, player + inventory.PlayerToFace.Length - 4);
        start.Profile.CopyTo(Save.Bytes, profile);
        Save.Bytes[index] = 9;
        Save.Bytes[profile + 588] = 1;
        Save.Bytes[0x19003A0 + 0x60010 - 1] = 2;
        Save.Write(Destination);
        string original = CurrentHash, created = Hash(Destination);
        int Check() => CreationComparison.VerifyRoster(Profile.FilePath, Destination, slot);
        Assert.Equal(2, Check());
        Assert.Equal(original, CurrentHash);
        Assert.Equal(created, Hash(Destination));

        // Keep entry checksums valid so each failure exercises the roster comparison.
        foreach (int offset in new[] { 767, 784 + 80, 0x1901D04 + 1, 0x1901D0E + 100,
                     index, index + 4, profile + 70, Save.Bytes.Length - 1 })
        {
            Save.Bytes[offset] ^= 1;
            Save.Write(Destination);
            Assert.Throws<InvalidDataException>(() => Check());
            Save.Bytes[offset] ^= 1;
        }
    }

    [Fact]
    public void ReportsCreationAndUnrelatedBytesWithoutChangingInputs()
    {
        Save.SetCharacter(10, "星", 1, 0);
        Save.Bytes[767] = 1;
        Save.Write(Destination);
        string original = CurrentHash, created = Hash(Destination);
        var ranges = CreationComparison.Compare(Profile.FilePath, Destination, 10).ToArray();
        Assert.Contains(new ChangedRange("Other", 767, 1), ranges);
        Assert.Contains(new ChangedRange("Occupancy", 0x1901D04 + 9, 1), ranges);
        Assert.Contains(ranges, r => r.Region == "Character");
        Assert.Contains(ranges, r => r.Region == "Profile");
        Assert.Equal(original, CurrentHash);
        Assert.Equal(created, Hash(Destination));
    }

    [Fact]
    public void VariantsIsolateProfileChanges()
    {
        Save.SetCharacter(1, "Miro", 128, 120);
        Save.Write(Destination);
        var ranges = CreationComparison.Compare(Profile.FilePath, Destination, 1, true).ToArray();
        Assert.Contains(new ChangedRange("Profile", 0x1901D0E + 6, 1), ranges);
        Assert.All(ranges, r => Assert.True(r.Region is "Profile" or "GlobalChecksum"));
    }

    [Fact]
    public void RejectsIncompatibleInputs()
    {
        void Reject(int slot, bool variants = false) => Assert.Throws<InvalidDataException>(() =>
            CreationComparison.Compare(Profile.FilePath, Destination, slot, variants).ToArray());
        Save.SetCharacter(2, "Luna", 1, 0);
        Save.Write(Destination);
        Reject(11);
        Reject(1);
        Reject(2, true);
        Reject(3);
        Save.Bytes[^1]++;
        File.WriteAllBytes(Destination, Save.Bytes);
        Reject(2);
        var foreign = new SampleSave(Profile.SteamId + 1);
        foreign.SetCharacter(2, "Luna", 1, 0);
        foreign.Write(Destination);
        Reject(2);
        Save.SetV251Character(2);
        Save.Write(Destination);
        Reject(2);
    }
}
