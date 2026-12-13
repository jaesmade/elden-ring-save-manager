using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core.Tests;

public sealed class DeletionPreviewTests : BackupFixture
{
    private string Hash => BackupFiles.Hash(Profile.FilePath);
    private static GameState Closed() => GameState.Closed;

    [Fact]
    public void ProtectsOnlyTheSelectedMiraAndRecoversHerAfterSimulatedReuse()
    {
        Save.SetCharacter(3, "Mira", 40, 7800);
        Save.SetCharacter(7, "Rowan", 90, 30000);
        Save.Write(Profile.FilePath);
        byte[] original = Save.Bytes.ToArray();
        var manual = Store.Capture();
        var earlier = Store.SaveCheckpoint(manual, 1, "Keep me");
        var preview = Store.PreviewDeletion(manual.Sha256, 3);
        Assert.False(preview.LastCharacter);
        Assert.Equal(new SaveSlot(3, new Character("Mira", 40, TimeSpan.FromSeconds(7800))), preview.Selected);
        Assert.Null(preview.Proposed.Slots[2].Character);
        Assert.Equal(preview.Current.Slots.Where(s => s.Number != 3), preview.Proposed.Slots.Where(s => s.Number != 3));
        var archive = Store.ProtectBeforeDeletion(preview, true, Closed);
        Assert.Equal(preview.Before, Hash);
        Assert.False(File.Exists(Destination));
        Assert.Equal(RecoveryState.None, Store.InspectRecovery());
        Assert.Equal("Before deletion · Mira · Slot 03", archive.Label);
        Assert.Equal(preview.Selected, archive.Checkpoint!.Slot);
        Assert.Equal(preview.Before, archive.Sha256);
        Assert.Equal(BackupTrigger.Checkpoint, archive.Trigger);
        var records = Restart().History().Entries.Select(e => e.Record).ToList();
        Assert.Contains(manual, records);
        Assert.Equal(preview.Before, Assert.Single(records, r => r.Trigger == BackupTrigger.BeforeChange).Sha256);

        // Supply a synthetic later roster. This does not establish the game's deletion format.
        Save.SetCharacter(3, "Mira", 40, 7800, active: false);
        Save.SetCharacter(7, "Rowan", 91, 31200);
        Save.Write(Profile.FilePath);
        var restarted = Restart();
        var reuse = restarted.PreviewCopy(Hash).Select(1, 3);
        Assert.False(reuse.ReplacesCharacter);
        restarted.ExportCopy(reuse, Destination, true, false, Closed);
        File.Copy(Destination, Profile.FilePath, overwrite: true);
        var library = restarted.Library();
        Assert.Contains(earlier, library.Entries);
        Assert.Contains(archive, library.Entries);
        string recovered = Path.Combine(Root.FullName, "recovered.sl2");
        restarted.ExportCharacter(restarted.PreviewCharacter(archive), 5, recovered, true, Closed);
        CharacterTransferTests.AssertTransfer(File.ReadAllBytes(Destination), original, 3, 5, recovered);
        var roster = SaveReader.Read(recovered);
        Assert.Equal(128u, roster.Slots[2].Character!.Level);
        Assert.Equal(preview.Selected.Character, roster.Slots[4].Character);
        Assert.Equal(91u, roster.Slots[6].Character!.Level);
    }

    [Fact]
    public void LastCharacterCanBeProtectedWithoutPublishingAnEmptyRoster()
    {
        var preview = Store.PreviewDeletion(Hash, 1);
        Assert.True(preview.LastCharacter);
        Assert.Empty(Store.History().Entries);
        Assert.Empty(Store.Library().Entries);
        var archive = Store.ProtectBeforeDeletion(preview, true, Closed);
        Assert.Equal(preview.Before, Hash);
        Assert.NotNull(SaveReader.Read(Profile.FilePath).Slots[0].Character);
        Assert.Equal(preview.Selected, Restart().PreviewCharacter(archive).Source.Checkpoint!.Slot);
        Assert.False(File.Exists(Destination));
    }

    [Fact]
    public void RejectsUnconfirmedEmptyStaleOrIncompatibleSelections()
    {
        var preview = Store.PreviewDeletion(Hash, 1);
        Assert.Throws<InvalidDataException>(() => Store.PreviewDeletion(Hash, 2));
        Assert.Throws<InvalidDataException>(() => Store.PreviewDeletion(Hash, 11));
        Assert.Throws<InvalidDataException>(() => Store.ProtectBeforeDeletion(preview, false, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ProtectBeforeDeletion(preview, true, () => GameState.Unknown));
        var other = new BackupStore(Profile with { FilePath = Destination }, Storage);
        Assert.Throws<InvalidDataException>(() => other.ProtectBeforeDeletion(preview, true, Closed));
        Save.SetCharacter(7, "Later", 1, 2);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.PreviewDeletion(preview.Before, 1));
        Assert.Throws<InvalidDataException>(() => Store.ProtectBeforeDeletion(preview, true, Closed));
        WriteUInt32LittleEndian(Save.Bytes.AsSpan(784), 251);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.PreviewDeletion(Hash, 1));
        Assert.Empty(Store.History().Entries);
        Assert.Empty(Store.Library().Entries);
    }

    [Fact]
    public void FailedProtectionLeavesTheOriginalAndPreviousRecordsAlone()
    {
        var full = Store.Capture();
        var original = Store.SaveCheckpoint(full, 1, "Original");
        var preview = Store.PreviewDeletion(Hash, 1);
        var unavailable = new BackupStore(Profile, Storage)
        {
            CopySource = (_, _) => throw new UnauthorizedAccessException("Storage unavailable")
        };
        Assert.Throws<UnauthorizedAccessException>(() => unavailable.ProtectBeforeDeletion(preview, true, Closed));
        Assert.Equal(full, Assert.Single(Store.History().Entries).Record);
        Assert.Equal(original, Assert.Single(Store.Library().Entries));
        Assert.Equal(preview.Before, Hash);
        Assert.False(File.Exists(Destination));
    }
}
