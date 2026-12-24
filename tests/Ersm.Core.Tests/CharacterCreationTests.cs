using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class CharacterCreationTests : EditorFixture
{
    private string Folder => Path.Combine(Root.FullName, "starts");
    private string Source => Path.Combine(Folder, "fresh.sl2");

    private void Capture(byte classId = 9, int model = 0, bool wrongOwner = false, bool damagedWorld = false)
    {
        Directory.CreateDirectory(Folder);
        var sample = new SampleSave(Profile.SteamId);
        sample.SetCharacter(4, "Long initial", 1, 10);
        var face = V260Appearance.Build(1, model);
        var start = V260Start.Build(classId, "Long initial", 1, 0, 0, 10, face.ProfileFace);
        start.Profile.CopyTo(sample.Bytes, SaveLayout.Profile(4));
        var data = sample.Bytes.AsSpan(Entry(4) + 16, CharacterSize - 16);
        WriteInt32LittleEndian(data[4..], V260StartingWorld.Map);
        var inventory = V260Inventory.Build(start, 123);
        inventory.ItemTable.CopyTo(data[32..]);
        int player = 32 + inventory.ItemTable.Length;
        inventory.PlayerToFace.CopyTo(data[player..]);
        int marker = player + inventory.PlayerToFace.Length - 4;
        face.SlotData.CopyTo(data[marker..]);
        int storage = marker + V260Appearance.Size;
        inventory.Storage.CopyTo(data[storage..]);
        var history = V260StartingHistory.Build(start);
        history.GesturesAndRegion.CopyTo(data[(storage + inventory.Storage.Length)..]);
        int regionEnd = storage + inventory.Storage.Length + history.GesturesAndRegion.Length;
        data[regionEnd + 0x28] = 1;
        WriteInt32LittleEndian(data[(regionEnd + 0x79)..], 0x1000);
        history.ActiveItems.CopyTo(data[(regionEnd + 0x10B1)..]);
        int tutorials = regionEnd + 0x1C639;
        var world = V260StartingWorld.Build(new(28, new(9806, true, true),
            -33.405f, 39.083f, -179.2f, -2.07694f, 5000, 23, 48, 0));
        world.CopyTo(data[tutorials..]);
        if (damagedWorld) data[tutorials + 0x430] ^= 1;
        var tail = data[(tutorials + world.Length)..];
        V260Start.Put(tail, 0, [260, 260, 1, 0]);
        WriteUInt64LittleEndian(tail[16..], wrongOwner ? 0 : Profile.SteamId);
        // A valid-looking history elsewhere must not authorize the slot.
        tail[..24].CopyTo(tail[500..]);
        WriteUInt64LittleEndian(tail[516..], Profile.SteamId);
        tail[^1] = 0xAB;
        sample.Write(Source);
    }

    private CreationTemplate Start() => Assert.Single(CreationTemplate.Discover(Folder, Profile.SteamId));

    [Theory]
    [InlineData("雪", 2)]
    [InlineData("12345678901234🐺", 10)]
    public void CreatesOneSlotAndPreservesAllOtherData(string name, int slot)
    {
        Capture();
        Save.SetCharacter(slot, "Deleted", 4, 77, active: false);
        Save.Write(Profile.FilePath);
        string before = CurrentHash, original = Hash(Source);
        var preview = Editor.PreviewCreation(before, slot, Start(), name);
        Assert.Null(preview.Current.Slots[slot - 1].Character);
        Assert.Equal(new Character(name, 1, TimeSpan.FromSeconds(10)), preview.Proposed.Slots[slot - 1].Character);
        Editor.WriteCreation(preview, Destination, true, Closed);
        Assert.Equal(preview.Proposed.Slots, SaveReader.Read(Destination).Slots);
        Assert.Equal(0, CreationComparison.VerifyRoster(Profile.FilePath, Destination, slot));
        Assert.Equal(9, CreationComparison.VerifyPreset(Destination, slot, StartCheck.World, "Warrior", "Young"));
        Assert.Equal(0xAB, File.ReadAllBytes(Destination)[Entry(slot) + CharacterSize - 1]);
        Assert.Equal(before, CurrentHash);
        Assert.Equal(original, Hash(Source));
        Assert.Throws<IOException>(() => Editor.ExportCreation(preview, Destination, true));
    }

    [Fact]
    public void RejectsUnknownCombinationsOwnersAndDamagedWorlds()
    {
        Capture(model: 140); // Verified appearance, untested Wretch combination.
        Assert.Empty(CreationTemplate.Discover(Folder, Profile.SteamId));
        Capture(wrongOwner: true);
        Assert.Empty(CreationTemplate.Discover(Folder, Profile.SteamId));
        Capture(damagedWorld: true);
        Assert.Empty(CreationTemplate.Discover(Folder, Profile.SteamId));
        Capture();
        Assert.Empty(CreationTemplate.Discover(Folder, Profile.SteamId + 1));
    }

    [Fact]
    public void RejectsInvalidNamesOccupiedSlotsAndChangedInputs()
    {
        Capture();
        var source = Start();
        string before = CurrentHash;
        foreach (string name in new[] { " ", "A\0B", new string('a', 17) })
            Assert.Throws<InvalidDataException>(() => Editor.PreviewCreation(before, 2, source, name));
        foreach (int slot in new[] { 0, 1, 11 })
            Assert.Throws<InvalidDataException>(() => Editor.PreviewCreation(before, slot, source, "Mira"));
        var preview = Editor.PreviewCreation(before, 2, source, "Mira");
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, false, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, true, () => GameState.Running));
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, null, true, Closed));
        int checks = 0;
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, true,
            () => ++checks == 1 ? GameState.Closed : GameState.Unknown));
        Capture(classId: 7);
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, true, Closed));
        Assert.Equal(before, CurrentHash);
        Save.SetCharacter(2, "Occupied", 80, 500);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.WriteCreation(preview, Destination, true, Closed));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void AppliesOnlyToAnExplicitSteamTargetAndRejectsReplay()
    {
        Capture();
        var steam = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        var preview = steam.PreviewCreation(CurrentHash, 2, Start(), "Mira");
        steam.WriteCreation(preview, null, true, Closed);
        Assert.Equal(preview.Proposed.Slots, SaveReader.Read(Profile.FilePath).Slots);
        Assert.Throws<InvalidDataException>(() => steam.WriteCreation(preview, null, true, Closed));
        Assert.Empty(Root.GetFiles("*.previous", SearchOption.AllDirectories));
    }
}
