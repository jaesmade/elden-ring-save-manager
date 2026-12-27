using static System.Buffers.Binary.BinaryPrimitives;

namespace Ersm.Core;

public readonly record struct RuneBalance(uint Held, uint Lifetime)
{
    public const uint MaxHeld = 999_999_999;

    // Always calculate from the saved balance. Replacing or resetting an
    // uncommitted draft must not accumulate lifetime earnings.
    internal RuneBalance Set(ulong held, CharacterStats? raisedTo = null)
    {
        if (held > MaxHeld) throw new InvalidDataException($"Held runes cannot exceed {MaxHeld:N0}.");
        ulong earned = held > Held ? held - Held : 0;
        if (earned + Lifetime > uint.MaxValue)
            throw new InvalidDataException("This increase would overflow the saved lifetime rune total.");
        uint lifetime = Lifetime + (uint)earned;
        if (raisedTo != null)
            lifetime = Math.Max(lifetime, checked(raisedTo.LevelCost() + (uint)held));
        return new((uint)held, lifetime);
    }
}

internal static class V260Runes
{
    internal const int ProfileLifetime = 0x2A;

    // The load-screen profile mirrors lifetime earnings only. Refuse to
    // infer or repair a balance from inconsistent copies or checksums.
    internal static RuneBalance? Read(ReadOnlySpan<byte> entry, ReadOnlySpan<byte> profile, CharacterLayout layout)
    {
        var values = entry.Slice(layout.RunesOffset, 8);
        var checks = entry.Slice(layout.RuneChecksumsOffset, 8);
        uint held = ReadUInt32LittleEndian(values);
        uint lifetime = ReadUInt32LittleEndian(values[4..]);
        if (held > RuneBalance.MaxHeld || held > lifetime
            || lifetime != ReadUInt32LittleEndian(profile[ProfileLifetime..])
            || ReadUInt32LittleEndian(checks) != V260StartingTail.Checksum(values[..4])
            || ReadUInt32LittleEndian(checks[4..]) != V260StartingTail.Checksum(values[4..]))
            return null;
        return new(held, lifetime);
    }

    internal static void Write(Span<byte> entry, Span<byte> profile, CharacterLayout layout,
        RuneBalance original, RuneBalance proposed, CharacterStats? raisedTo)
    {
        if (Read(entry, profile, layout) != original || original.Set(proposed.Held, raisedTo) != proposed)
            throw new InvalidDataException("The rune balance differs from the reviewed edit.");
        var values = entry.Slice(layout.RunesOffset, 8);
        var checks = entry.Slice(layout.RuneChecksumsOffset, 8);
        if (proposed.Held != original.Held)
        {
            WriteUInt32LittleEndian(values, proposed.Held);
            WriteUInt32LittleEndian(checks, V260StartingTail.Checksum(values[..4]));
        }
        if (proposed.Lifetime == original.Lifetime) return;
        WriteUInt32LittleEndian(values[4..], proposed.Lifetime);
        WriteUInt32LittleEndian(checks[4..], V260StartingTail.Checksum(values[4..]));
        WriteUInt32LittleEndian(profile[ProfileLifetime..], proposed.Lifetime);
    }
}
