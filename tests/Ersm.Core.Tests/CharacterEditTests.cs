using System.Security.Cryptography;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class CharacterEditTests : EditorFixture
{
    private const int Slot = 10;
    private static int Player => Entry(Slot) + 16 + 0xA035;
    private static int Summary => SaveLayout.Profile(Slot);
    private SaveEditor Steam => new(Profile, Path.Combine(Root.FullName, "game"));

    // Nonempty variable-length sections and two characters with the same name.
    private int Prepare(bool upgraded = false)
    {
        int owner = Save.SetV251Character(Slot, olderHistory: upgraded);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(GlobalOffset + 16), 260);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Entry(Slot) + 16), 260);
        if (!upgraded)
        {
            WriteUInt32LittleEndian(Save.Bytes.AsSpan(owner - 16), 260);
            WriteUInt32LittleEndian(Save.Bytes.AsSpan(owner - 12), 260);
        }
        Save.Bytes.AsSpan(Summary, ProfileSize).CopyTo(Save.Bytes.AsSpan(owner + 4096));
        Save.Write(Profile.FilePath);
        return owner;
    }

    [Theory]
    [InlineData(false, "雪")]
    [InlineData(true, "12345678901234🐺")]
    public void RenameChangesOnlyTwoFieldsAndTheirChecksums(bool upgraded, string name)
    {
        Prepare(upgraded);
        var before = CurrentHash;
        var preview = Editor.PreviewCharacterEdit(before, Slot);
        var renamed = preview.WithName(name);
        Assert.False(preview.HasChanges);
        Assert.True(renamed.HasChanges);
        Assert.Equal("Mira", renamed.Original.Character!.Name);
        Assert.Equal(new Character(name, 71, TimeSpan.FromSeconds(600)), renamed.Proposed.Character);
        Editor.WriteCharacterEdit(renamed, Destination, true, Closed);
        Assert.Equal(before, CurrentHash);
        Assert.Equal(renamed.Proposed, SaveReader.Read(Destination).Slots[Slot - 1]);
        foreach (int offset in new[] { Player + 0x94, Summary })
        {
            Save.Bytes.AsSpan(offset, 32).Clear();
            Encoding.Unicode.GetBytes(name, Save.Bytes.AsSpan(offset, 32));
        }
        var entry = Save.Bytes.AsSpan(Entry(Slot), CharacterSize);
        MD5.HashData(entry[16..], entry[..16]);
        var global = Save.Bytes.AsSpan(GlobalOffset, GlobalSize);
        MD5.HashData(global[16..], global[..16]);
        Assert.True(Save.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Destination)));
    }

    [Fact]
    public void ResetPreservesEveryByteIncludingUnusedPadding()
    {
        Prepare();
        Save.Bytes[Player + 0x94 + 22] = Save.Bytes[Summary + 22] = 71;
        Save.Write(Profile.FilePath);
        var edit = Editor.PreviewCharacterEdit(CurrentHash, Slot).WithName("Changed").WithName("Mira");
        Assert.False(edit.HasChanges);
        Editor.WriteCharacterEdit(edit, Destination, true, Closed);
        Assert.Equal(CurrentHash, Hash(Destination));
    }

    [Fact]
    public void RejectsInvalidInputsAndUnconfirmedOrMisdirectedWrites()
    {
        Prepare();
        string before = CurrentHash;
        foreach (int slot in new[] { 0, 2, 11 })
            Assert.Throws<InvalidDataException>(() => Editor.PreviewCharacterEdit(before, slot));
        var edit = Editor.PreviewCharacterEdit(before, Slot);
        foreach (string name in new[] { "", "  ", "Test\0Name", "123456789012345🐺", "\uD800", "A\nB" })
            Assert.Throws<InvalidDataException>(() => edit.WithName(name));
        var renamed = edit.WithName("New");
        Assert.Throws<InvalidDataException>(() => Steam.WriteCharacterEdit(renamed, null, false, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.WriteCharacterEdit(renamed, null, true, Closed));
        Assert.Throws<InvalidDataException>(() => Editor.WriteCharacterEdit(renamed, Destination, true, () => GameState.Running));
        Assert.Throws<IOException>(() => Editor.ExportCharacterEdit(renamed, Profile.FilePath, true));
        var other = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        Assert.Throws<InvalidDataException>(() => other.WriteCharacterEdit(renamed, Destination, true, Closed));
        Assert.Equal(before, CurrentHash);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void RefusesMismatchesUnknownLayoutsAndAnUnconvertedSlot()
    {
        int owner = Prepare();
        foreach (int offset in new[] { owner, owner - 16, Player + 0x60, Player + 0x94, Summary + 22, Entry(Slot) + 51 })
        {
            Save.Bytes[offset] ^= 0x40;
            Save.Write(Profile.FilePath);
            Assert.Throws<InvalidDataException>(() => Editor.PreviewCharacterEdit(CurrentHash, Slot));
            Save.Bytes[offset] ^= 0x40;
        }
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Entry(Slot) + 16), 251);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Editor.PreviewCharacterEdit(CurrentHash, Slot));
    }

    [Fact]
    public void SteamWriteMatchesExportAndStaleDraftCannotOverwriteIt()
    {
        Prepare();
        var steam = Steam;
        string before = CurrentHash;
        var edit = steam.PreviewCharacterEdit(before, Slot).WithName("Edited");
        steam.WriteCharacterEdit(edit, Destination, true, Closed);
        steam.WriteCharacterEdit(edit, null, true, Closed);
        Assert.Equal(Hash(Destination), CurrentHash);
        Assert.Throws<InvalidDataException>(() => steam.PreviewCharacterEdit(before, Slot));
        Assert.Throws<InvalidDataException>(() => steam.WriteCharacterEdit(edit, null, true, Closed));
        Assert.Equal(edit.Proposed, steam.PreviewCharacterEdit(CurrentHash, Slot).Original);
    }

    [Fact]
    public void InterruptedExportLeavesNoPartialFile()
    {
        Prepare();
        var edit = Editor.PreviewCharacterEdit(CurrentHash, Slot).WithName("Edited");
        Assert.Throws<InvalidDataException>(() => Editor.WriteCharacterEdit(edit, Destination, true, Closed, () =>
        {
            Save.SetCharacter(4, "Another", 10, 3);
            Save.Write(Profile.FilePath);
        }));
        Assert.False(File.Exists(Destination));
        Assert.Empty(Root.GetFiles("*.tmp", SearchOption.AllDirectories));
    }
}
