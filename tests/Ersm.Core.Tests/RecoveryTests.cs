namespace Ersm.Core.Tests;

public sealed class RecoveryTests : BackupFixture
{
    private static GameState Closed() => GameState.Closed;

    private RecoveryPreview Prepare()
    {
        var backup = Store.Capture();
        Save.SetCharacter(3, "Rowan", 150, 1200);
        Save.Write(Profile.FilePath);
        return Store.PreviewRecovery(backup);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RestartDistinguishesBothSidesOfReplacementAndUndo(bool after)
    {
        var preview = Prepare();
        Assert.Equal(10, preview.Incoming.Slots.Count);
        Assert.NotNull(preview.Current!.Slots[2].Character);
        var step = after ? RecoveryStep.Replaced : RecoveryStep.Journaled;
        void Interrupt(RecoveryStep at)
        {
            if (at == step) throw new IOException("Simulated crash");
        }

        Assert.Throws<IOException>(() => Store.ReplaceDisposable(preview, true, Closed, checkpoint: Interrupt));
        var reopened = Restart();
        Assert.Equal(after ? RecoveryState.Applied : RecoveryState.Unapplied, reopened.InspectRecovery());
        Assert.Equal(after ? preview.Source.Sha256 : preview.Before, BackupFiles.Hash(Profile.FilePath));
        if (!after) reopened.ReplaceDisposable(preview, true, Closed);
        Assert.Equal(preview.Source.Sha256, BackupFiles.Hash(Profile.FilePath));
        Assert.Contains(reopened.History().Entries, e => e.Record.Trigger == BackupTrigger.BeforeChange
            && e.Record.Sha256 == preview.Before && e.Error == null);

        var undo = reopened.PreviewUndo();
        Assert.Throws<IOException>(() => reopened.ReplaceDisposable(undo, true, Closed, undo: true, checkpoint: Interrupt));
        var restarted = Restart();
        Assert.Equal(after ? RecoveryState.Applied : RecoveryState.Unapplied, restarted.InspectRecovery());
        if (!after) restarted.ReplaceDisposable(restarted.PreviewUndo(), true, Closed, undo: true);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Throws<InvalidDataException>(() => restarted.PreviewUndo());
    }

    [Fact]
    public void RejectsUnconfirmedUnknownBusyAndStaleRequests()
    {
        var preview = Prepare();
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, false, Closed));
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, true, () => GameState.Unknown));
        using (Restart().Lock())
            Assert.ThrowsAny<IOException>(() => Store.ReplaceDisposable(preview, true, Closed));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Save.SetCharacter(4, "New", 10, 600);
        Save.Write(Profile.FilePath);
        string newer = BackupFiles.Hash(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, true, Closed));
        Assert.Equal(newer, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(RecoveryState.None, Store.InspectRecovery());
    }

    [Fact]
    public void FailedProtectionBlocksReplacementEvenWithSchedulingOff()
    {
        var preview = Prepare();
        var failed = new BackupStore(Profile, Storage)
        {
            CopySource = (_, _) => throw new UnauthorizedAccessException("Cannot protect current save")
        };
        Assert.Throws<UnauthorizedAccessException>(() => failed.ReplaceDisposable(preview, true, Closed));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Equal(RecoveryState.None, Restart().InspectRecovery());
        Assert.Single(Store.History().Entries);
    }

    [Fact]
    public void IncompatibleVersionsRemainPreviewOnly()
    {
        var backup = Store.Capture();
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32LittleEndian(Save.Bytes.AsSpan(0x19003B0), 251);
        Save.Write(Profile.FilePath);
        var preview = Store.PreviewRecovery(backup);
        Assert.Equal(251u, preview.Current!.Version);
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, true, Closed));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
    }

    [Fact]
    public void JournalWriteFailureCannotReplaceDestination()
    {
        var preview = Prepare();
        Directory.CreateDirectory(Path.Combine(AccountFolder, "recovery.json"));
        var failure = Record.Exception(() => Store.ReplaceDisposable(preview, true, Closed));
        Assert.True(failure is IOException or UnauthorizedAccessException);
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Assert.Empty(Directory.GetFiles(Root.FullName, "*.tmp", SearchOption.AllDirectories));
    }

    [Fact]
    public void RefusesAChangeImmediatelyBeforeReplacementAndNeverReplaysOnRestart()
    {
        var preview = Prepare();
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, true, Closed, checkpoint: step =>
        {
            if (step != RecoveryStep.Journaled) return;
            Save.SetCharacter(5, "Unexpected", 120, 99);
            Save.Write(Profile.FilePath);
        }));
        var newer = BackupFiles.Hash(Profile.FilePath);
        Assert.Equal(RecoveryState.Unexpected, Restart().InspectRecovery());
        Assert.Throws<InvalidDataException>(() => Restart().PreviewUndo());
        Assert.Equal(newer, BackupFiles.Hash(Profile.FilePath));
    }

    [Fact]
    public void GameRestartAndFurtherPlayBlockReplacementAndUndo()
    {
        var preview = Prepare();
        int checks = 0;
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(preview, true,
            () => ++checks == 1 ? GameState.Closed : GameState.Running));
        Assert.Equal(preview.Before, BackupFiles.Hash(Profile.FilePath));
        Store.ReplaceDisposable(preview, true, Closed);
        Save.SetCharacter(6, "Later", 33, 120);
        Save.Write(Profile.FilePath);
        Assert.Throws<InvalidDataException>(() => Restart().PreviewUndo());
    }

    [Fact]
    public void PreservesUnverifiedBytesAndStillExportsWhenLiveSaveDisappears()
    {
        var record = Store.Capture();
        File.WriteAllText(Profile.FilePath, "damaged");
        var damaged = Store.PreviewRecovery(record);
        Assert.Equal("damaged", File.ReadAllText(damaged.UnverifiedCopy!));
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(damaged, true, Closed));
        Assert.Equal("damaged", File.ReadAllText(Profile.FilePath));
        File.Delete(Profile.FilePath);
        Assert.Equal(Profile, Assert.Single(SteamProfile.WithHistory(Path.Combine(Root.FullName, "game"), Storage)));
        var missing = Restart().PreviewRecovery(record);
        Assert.Null(missing.Before);
        Assert.Null(missing.UnverifiedCopy);
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(missing, true, Closed));
        Store.Export(record, Destination);
        Assert.Equal(record.Sha256, BackupFiles.Hash(Destination));
        Assert.False(File.Exists(Profile.FilePath));
    }

    [Fact]
    public void RechecksSourceAndProtectsAutomaticRecordDuringPendingRecovery()
    {
        var monitor = new BackupMonitor(Store);
        monitor.Configure(new(true, 1, 1));
        var source = Store.Latest()!;
        Save.SetCharacter(3, "Rowan", 150, 1200);
        Save.Write(Profile.FilePath);
        var preview = Store.PreviewRecovery(source);
        Assert.Throws<IOException>(() => Store.ReplaceDisposable(preview, true, Closed, checkpoint: step =>
        {
            if (step == RecoveryStep.Journaled) throw new IOException("Stopped");
        }));
        Save.SetCharacter(4, "New", 5, 60);
        Save.Write(Profile.FilePath);
        monitor.Poll(GameState.Closed, retry: true);
        Assert.Contains(Store.History().Entries, entry => entry.Record == source);
        var current = Store.PreviewRecovery(source);
        File.WriteAllText(Path.Combine(AccountFolder, "snapshots", source.Sha256 + ".sl2"), "changed");
        Assert.Throws<InvalidDataException>(() => Store.ReplaceDisposable(current, true, Closed));
        Assert.Equal(current.Before, BackupFiles.Hash(Profile.FilePath));
    }
}
