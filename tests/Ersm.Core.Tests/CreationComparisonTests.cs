namespace Ersm.Core.Tests;

public sealed class CreationComparisonTests : EditorFixture
{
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
