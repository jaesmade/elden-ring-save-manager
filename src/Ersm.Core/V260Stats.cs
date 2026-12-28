using static System.Buffers.Binary.BinaryPrimitives;
using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

// Same player fields for fresh starts and progressed characters. The profile
// contains a second level, but no separate copy of the eight base attributes.
internal static class V260Stats
{
    internal static uint ClassChecksum(byte id)
    {
        Span<byte> word = stackalloc byte[4];
        WriteUInt32LittleEndian(word, id);
        return V260StartingTail.Checksum(word);
    }

    internal static uint AttributeChecksum(ReadOnlySpan<byte> player)
    {
        // PlayerGameDataHash word 1 skips the two intervening hero points.
        Span<byte> input = stackalloc byte[36];
        player.Slice(0x34, 32).CopyTo(input);
        player.Slice(0x5C, 4).CopyTo(input[32..]);
        return V260StartingTail.Checksum(input);
    }

    internal static CharacterStats? Read(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> profile, CharacterLayout layout)
    {
        var player = entry[layout.PlayerOffset..];
        var checks = entry[layout.PlayerChecksumsOffset..];
        byte id = player[0xB7];
        if (V260Start.FindOrigin(id) is not { } origin || profile[0x243] != id
            || ClassChecksum(id) != ReadUInt32LittleEndian(checks[8..])
            || V260StartingTail.Checksum(player.Slice(0x60, 4)) != ReadUInt32LittleEndian(checks)
            || AttributeChecksum(player) != ReadUInt32LittleEndian(checks[4..])) return null;

        Span<int> values = stackalloc int[8];
        for (int i = 0; i < values.Length; i++) values[i] = ReadInt32LittleEndian(player[(0x34 + i * 4)..]);
        var attributes = CharacterAttributes.FromValues(values);
        if (attributes.Error(origin) != null || attributes.Level != ReadInt32LittleEndian(player[0x60..])
            || attributes.Level != ReadInt32LittleEndian(profile[0x22..])) return null;
        var hp = ReadBar(player[0x08..]);
        var fp = ReadBar(player[0x14..]);
        var stamina = ReadBar(player[0x24..]);
        if (!hp.Valid || !fp.Valid || !stamina.Valid) return null;
        var effects = TalismanEffects.None;
        for (int i = 17; i <= 20; i++)
            effects = effects.With(ReadUInt32LittleEndian(player[(0x2F4 + i * 4)..]));
        return new(origin, attributes, hp, fp, stamina, effects.CrimsonAmber) { Effects = effects };

        static Vital ReadBar(ReadOnlySpan<byte> field) => new(ReadInt32LittleEndian(field),
            ReadInt32LittleEndian(field[4..]), ReadInt32LittleEndian(field[8..]));
    }

    internal static void Write(Span<byte> entry, Span<byte> profile, CharacterEditPreview preview,
        List<(int Start, int Length)> ranges)
    {
        var layout = preview.Layout;
        var original = preview.OriginalStats!;
        var next = preview.ProposedStats!;
        if (Read(entry, profile, layout) != original || original.Allocate(next.Attributes, next.Effects) != next)
            throw new InvalidDataException("The character attributes differ from the reviewed edit.");

        int slot = preview.Original.Number;
        int start = Entry(slot) + layout.PlayerOffset;
        var player = entry[layout.PlayerOffset..];
        var checks = entry[layout.PlayerChecksumsOffset..];
        int[] current = original.Attributes.Values(), proposed = next.Attributes.Values();
        for (int i = 0; i < proposed.Length; i++)
        {
            if (current[i] == proposed[i]) continue;
            int offset = 0x34 + i * 4;
            WriteInt32LittleEndian(player[offset..], proposed[i]);
            ranges.Add((start + offset, 4));
        }
        WriteUInt32LittleEndian(checks[4..], AttributeChecksum(player));
        ranges.Add((Entry(slot) + layout.PlayerChecksumsOffset + 4, 4));
        if (original.Level != next.Level)
        {
            WriteInt32LittleEndian(player[0x60..], next.Level);
            WriteInt32LittleEndian(profile[0x22..], next.Level);
            WriteUInt32LittleEndian(checks, V260StartingTail.Checksum(player.Slice(0x60, 4)));
            ranges.Add((start + 0x60, 4));
            ranges.Add((Profile(slot) + 0x22, 4));
            ranges.Add((Entry(slot) + layout.PlayerChecksumsOffset, 4));
        }
        WriteBar(player, 0x08, original.Hp, next.Hp);
        WriteBar(player, 0x14, original.Fp, next.Fp);
        WriteBar(player, 0x24, original.Stamina, next.Stamina);

        void WriteBar(Span<byte> data, int offset, Vital before, Vital after)
        {
            if (before == after) return;
            V260Start.Put(data, offset, [after.Current, after.Maximum, after.Base]);
            ranges.Add((start + offset, 12));
        }
    }
}
