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

    // Fixed expectations independent of the writer. Include a nonzero name
    // padding byte and a matching name elsewhere to catch accidental rewrites.
    private int PrepareRunes(bool upgraded = false)
    {
        int owner = Prepare(upgraded);
        int checks = owner + 0x6E;
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x64), 0);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x68), 57107);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Summary + 0x2A), 57107);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks), 524290);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks + 4), 98173414);
        Save.Bytes[Player + 0x94 + 22] = Save.Bytes[Summary + 22] = 71;
        Save.Write(Profile.FilePath);
        return checks;
    }

    [Theory]
    [InlineData(false, 4334u, 61441u, 131596798u, 95420900u)]
    [InlineData(true, 999999999u, 1000057106u, 261358908u, 124781348u)]
    public void GainUpdatesOnlyBalancesProfileAndChecksums(bool upgraded, uint amount, uint lifetime,
        uint heldCheck, uint lifetimeCheck)
    {
        int checks = PrepareRunes(upgraded);
        string hash = CurrentHash;
        var preview = Editor.PreviewCharacterEdit(hash, Slot);
        Assert.Equal(new RuneBalance(0, 57107), preview.OriginalRunes);
        var gain = preview.WithAddedRunes(amount);
        Assert.True(gain.HasChanges);
        Assert.False(gain.NameChanged);
        Assert.Equal(new RuneBalance(amount, lifetime), gain.ProposedRunes);
        Assert.Equal(gain.ProposedRunes, preview.WithHeldRunes(amount).ProposedRunes);
        Editor.WriteCharacterEdit(gain, Destination, true, Closed);
        Assert.Equal(hash, CurrentHash);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x64), amount);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x68), lifetime);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Summary + 0x2A), lifetime);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks), heldCheck);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks + 4), lifetimeCheck);
        AssertExpectedExport();
    }

    [Fact]
    public void SpendingChangesOnlyHeldValueAndSlotChecksums()
    {
        int checks = PrepareRunes();
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x64), 5671);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks), 29622396);
        Save.Write(Profile.FilePath);
        var preview = Editor.PreviewCharacterEdit(CurrentHash, Slot);
        Assert.Equal(new RuneBalance(5672, 57108), preview.WithAddedRunes(1).ProposedRunes);
        var spend = preview.WithHeldRunes(0);
        Assert.Equal(new RuneBalance(0, 57107), spend.ProposedRunes);
        Editor.WriteCharacterEdit(spend, Destination, true, Closed);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x64), 0);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks), 524290);
        AssertExpectedExport();
    }

    [Fact]
    public void CombinedEditsPreserveBothChangesAndCanBeResetIndependently()
    {
        PrepareRunes();
        var steam = Steam;
        string hash = CurrentHash;
        var preview = steam.PreviewCharacterEdit(hash, Slot);
        var draft = preview.WithAddedRunes(300).WithName("Test").WithAddedRunes(110);
        Assert.Equal(new RuneBalance(110, 57217), draft.ProposedRunes);
        Assert.Equal("Test", draft.Proposed.Character!.Name);
        Assert.Equal(preview.Original, draft.WithName("Mira").Proposed);
        Assert.True(draft.WithName("Mira").RunesChanged);
        var reset = draft.WithAddedRunes(0);
        Assert.True(reset.NameChanged);
        Assert.False(reset.RunesChanged);
        Assert.False(reset.WithName("Mira").HasChanges);
        steam.WriteCharacterEdit(reset.WithName("Mira"), Destination, true, Closed);
        Assert.Equal(hash, Hash(Destination));
        steam.WriteCharacterEdit(draft, null, true, Closed);
        var reopened = steam.PreviewCharacterEdit(CurrentHash, Slot);
        Assert.Equal(draft.ProposedRunes, reopened.OriginalRunes);
        Assert.Equal(draft.Proposed, reopened.Original);
        Assert.Throws<InvalidDataException>(() => steam.WriteCharacterEdit(draft, null, true, Closed));
    }

    [Fact]
    public void RejectsOverflowWithoutWrappingAndSupportsUnsignedLifetime()
    {
        int checks = PrepareRunes();
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x64), 1);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks), 1048580);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Player + 0x68), uint.MaxValue - 1);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(Summary + 0x2A), uint.MaxValue - 1);
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(checks + 4), 334235640);
        Save.Write(Profile.FilePath);
        var edit = Editor.PreviewCharacterEdit(CurrentHash, Slot);
        Assert.Equal(new RuneBalance(2, uint.MaxValue), edit.WithAddedRunes(1).ProposedRunes);
        Assert.Throws<InvalidDataException>(() => edit.WithHeldRunes(3));
        Assert.Throws<InvalidDataException>(() => edit.WithAddedRunes(uint.MaxValue));
        Assert.Throws<InvalidDataException>(() => edit.WithAddedRunes(999_999_999));
        Assert.Throws<InvalidDataException>(() => edit.WithHeldRunes(1_000_000_000));
        Assert.False(edit.HasChanges);
    }

    [Fact]
    public void UnverifiedBalancesBlockRuneChangesWithoutBlockingRenames()
    {
        int checks = PrepareRunes();
        foreach (int offset in new[] { Player + 0x64, Player + 0x68, Summary + 0x2A, checks, checks + 4 })
        {
            Save.Bytes[offset] ^= 1;
            Save.Write(Profile.FilePath);
            var preview = Editor.PreviewCharacterEdit(CurrentHash, Slot);
            Assert.Null(preview.OriginalRunes);
            Assert.Throws<InvalidDataException>(() => preview.WithHeldRunes(0));
            Assert.Throws<InvalidDataException>(() => preview.WithAddedRunes(5));
            Assert.True(preview.WithName("Rename").HasChanges);
            Save.Bytes[offset] ^= 1;
        }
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
        AssertExpectedExport();
    }

    private void AssertExpectedExport()
    {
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
