using System.Security.Cryptography;
using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core.Tests;

[Collection("Steam profile edits")]
public sealed class StatEditTests : EditorFixture
{
    private const int Slot = 2;
    private static int Start => Entry(Slot);
    private static int Summary => SaveLayout.Profile(Slot);

    private CharacterEditPreview Prepare(byte id = 9, byte gift = 0)
    {
        var option = V260CreationOption.All.First(t => t.ClassId == id && t.Gift == gift);
        var payload = V260NativeStart.Build(option, Slot, "Aria", Profile.SteamId, new byte[16]);
        Save.Bytes[Flag(Slot)] = 1;
        payload.Entry.CopyTo(Save.Bytes, Start);
        payload.Profile.CopyTo(Save.Bytes, Summary);
        Save.Write(Profile.FilePath);
        return Editor.PreviewCharacterEdit(CurrentHash, Slot);
    }

    [Fact]
    public void FormulasMatchAllNinetyNinePublishedValues()
    {
        // Independent rolling fingerprints of each column of the Coremined stat table.
        static uint Fingerprint(Func<int, int> curve) => Enumerable.Range(1, 99)
            .Aggregate(0u, (value, level) => unchecked(value * 31 + (uint)curve(level)));
        Assert.Equal(198499592u, Fingerprint(CharacterStats.Health));
        Assert.Equal(3122307225u, Fingerprint(CharacterStats.Focus));
        Assert.Equal(2209875162u, Fingerprint(CharacterStats.Energy));
    }

    [Fact]
    public void EveryNativeStartSupportsItsClassMinimumsAndAllTargetLevels()
    {
        foreach (var option in V260CreationOption.All)
        {
            var payload = V260NativeStart.Build(option, Slot, "Test", Profile.SteamId, new byte[16]);
            var layout = CharacterLayout.Read(payload.Entry, Profile.SteamId, payload.Slot.Character, 260);
            var stats = Assert.IsType<CharacterStats>(V260Stats.Read(payload.Entry, payload.Profile, layout));
            var origin = option.Draft.Origin;
            Assert.Equal(origin, stats.Origin);
            Assert.Equal(origin.Level, stats.Level);
            Assert.Equal(CharacterAttributes.Minimums(origin), stats.Attributes);
            Assert.Equal(CharacterStats.Health(origin.Vigor), stats.Hp.Base);
            Assert.Equal(CharacterStats.Focus(origin.Mind), stats.Fp.Base);
            Assert.Equal(CharacterStats.Energy(origin.Endurance), stats.Stamina.Base);
            var maximum = stats.Attributes.SpreadToLevel(origin, 713);
            Assert.All(maximum.Values(), x => Assert.Equal(99, x));
            Assert.Equal(stats.Attributes, maximum.SpreadToLevel(origin, origin.Level));
            for (int level = origin.Level; level <= 713; level++)
            {
                var allocation = stats.Attributes.SpreadToLevel(origin, level);
                Assert.Equal(level, allocation.Level);
                Assert.Null(allocation.Error(origin));
            }
            for (int i = 0; i < 8; i++)
            {
                int[] values = stats.Attributes.Values();
                values[i]--;
                Assert.Throws<InvalidDataException>(() => stats.Allocate(CharacterAttributes.FromValues(values)));
                values[i] = 100;
                Assert.Throws<InvalidDataException>(() => stats.Allocate(CharacterAttributes.FromValues(values)));
            }
        }
    }

    [Fact]
    public void MaximumLevelUpdatesProfileBarsAndLifetimeRegardlessOfEditOrder()
    {
        var preview = Prepare();
        var edit = preview.WithAddedRunes(1000).WithName("Edited").WithLevel(713);
        var reversed = preview.WithLevel(713).WithName("Edited").WithAddedRunes(1000);
        Assert.Equal(reversed.Proposed, edit.Proposed);
        Assert.Equal(reversed.ProposedRunes, edit.ProposedRunes);
        Assert.Equal(713u, edit.Proposed.Character!.Level);
        Assert.Equal(new RuneBalance(1000, 1_692_567_842), edit.ProposedRunes);
        var stats = edit.ProposedStats!;
        Assert.Equal(new Vital(2100, 2100, 2100), stats.Hp);
        Assert.Equal(new Vital(450, 450, 450), stats.Fp);
        Assert.Equal(new Vital(170, 170, 170), stats.Stamina);
        Editor.WriteCharacterEdit(edit, Destination, true, Closed);
        var copy = new SaveEditor(new SteamProfile(Profile.SteamId, Destination));
        var reread = copy.PreviewCharacterEdit(Hash(Destination), Slot);
        Assert.Equal(edit.Proposed, reread.Original);
        Assert.Equal(stats, reread.OriginalStats);
        Assert.Equal(edit.ProposedRunes, reread.OriginalRunes);
        var lower = reread.WithLevel(1);
        Assert.False(lower.RunesChanged);
        Assert.Equal(preview.OriginalStats, lower.ProposedStats);
        string output = Path.Combine(Root.FullName, "lower.sl2");
        copy.WriteCharacterEdit(lower, output, true, Closed);
        Assert.Equal(1u, SaveReader.Read(output).Slots[1].Character!.Level);
        Assert.Equal(Hash(Profile.FilePath), preview.Before);
    }

    [Fact]
    public void OnePointChangesOnlyExpectedBytesAndChecksums()
    {
        var preview = Prepare();
        var draft = preview.WithAttributes(preview.OriginalStats!.Attributes with { Vigor = 11 });
        Assert.False(draft.NameChanged);
        Assert.Equal(new RuneBalance(0, 673), draft.ProposedRunes);
        Editor.WriteCharacterEdit(draft, Destination, true, Closed);
        // The Wretch's known player layout and tail are independent of the writer.
        int player = Start + 16 + 0xA40E;
        int checks = Start + 16 + 0x21613F + 0x6A;
        Assert.Equal(10u, ReadUInt32LittleEndian(Save.Bytes.AsSpan(player + 0x34)));
        void Put(int offset, uint value) => WriteUInt32LittleEndian(Save.Bytes.AsSpan(offset), value);
        foreach (int offset in new[] { 8, 12, 16 }) Put(player + offset, 434);
        Put(player + 0x34, 11);
        Put(player + 0x60, 2);
        Put(Summary + 0x22, 2);
        Put(player + 0x68, 673);
        Put(Summary + 0x2A, 673);
        Put(checks, 1572870);
        Put(checks + 4, 240124068);
        Put(checks + 24, 85721416);
        foreach (var (offset, size) in new[] { (Start, CharacterSize), (GlobalOffset, GlobalSize) })
            MD5.HashData(Save.Bytes.AsSpan(offset + 16, size - 16), Save.Bytes.AsSpan(offset, 16));
        Assert.True(Save.Bytes.AsSpan().SequenceEqual(File.ReadAllBytes(Destination)));
    }

    [Fact]
    public void ReallocationKeepsLevelAndRunesAndResetIsByteIdentical()
    {
        var preview = Prepare();
        var steam = new SaveEditor(Profile, Path.Combine(Root.FullName, "game"));
        Assert.Throws<InvalidDataException>(() => preview.WithLevel(0));
        Assert.Throws<InvalidDataException>(() => preview.WithLevel(714));
        var edit = preview.WithLevel(9);
        Assert.False(edit.WithLevel(1).HasChanges);
        Editor.WriteCharacterEdit(edit.WithLevel(1), Destination, true, Closed);
        Assert.Equal(CurrentHash, Hash(Destination));
        steam.WriteCharacterEdit(edit, null, true, Closed);
        var next = steam.PreviewCharacterEdit(CurrentHash, Slot);
        var respec = next.WithAttributes(next.OriginalStats!.Attributes with { Vigor = 12, Mind = 10 });
        Assert.True(respec.StatsChanged);
        Assert.False(respec.NameChanged || respec.RunesChanged);
        Assert.Equal(next.Original, respec.Proposed);
        steam.WriteCharacterEdit(respec, null, true, Closed);
        Assert.Equal(respec.ProposedStats, steam.PreviewCharacterEdit(CurrentHash, Slot).OriginalStats);
        Assert.Throws<InvalidDataException>(() => steam.WriteCharacterEdit(respec, null, true, Closed));
    }

    [Fact]
    public void ProtectsModifiedBarsAndPreservesPartialBars()
    {
        var stats = Prepare(0, 1).OriginalStats!;
        Assert.True(stats.CrimsonAmber);
        Assert.Equal(new Vital(1537, 1537, 1450), stats.Allocate(stats.Attributes with { Vigor = 40 }).Hp);
        var altered = stats with { Fp = new(33, 78, 78), Hp = new(100, 700, 522) };
        Assert.Equal(new Vital(33, 221, 221), altered.Allocate(stats.Attributes with { Mind = 38 }).Fp);
        Assert.Throws<InvalidDataException>(() => altered.Allocate(stats.Attributes with { Vigor = 40 }));
        Assert.Equal(altered.Hp, altered.Allocate(stats.Attributes with { Strength = 20 }).Hp);
        Assert.Equal(new Vital(78, 78, 78), new Vital(100, 221, 221).Adjust("Mind", 221, 78));
        Assert.Equal(new Vital(0, 221, 221), new Vital(0, 78, 78).Adjust("Mind", 78, 221));
    }

    [Fact]
    public void InvalidStatDataDoesNotDisableIndependentEdits()
    {
        var edit = Prepare();
        int checks = Start + edit.Layout.PlayerChecksumsOffset;
        foreach (int offset in new[] { checks, checks + 4, checks + 8, Start + edit.Layout.PlayerOffset + 0x34,
            Start + edit.Layout.PlayerOffset + 0x5C, Summary + 0x243 })
        {
            Save.Bytes[offset] ^= 1;
            Save.Write(Profile.FilePath);
            var bad = Editor.PreviewCharacterEdit(CurrentHash, Slot);
            Assert.Null(bad.OriginalStats);
            Assert.Throws<InvalidDataException>(() => bad.WithLevel(20));
            Assert.True(bad.WithAddedRunes(1).WithName("Valid").HasChanges);
            Save.Bytes[offset] ^= 1;
        }
    }
}
