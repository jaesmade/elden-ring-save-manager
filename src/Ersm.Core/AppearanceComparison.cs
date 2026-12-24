using static Ersm.Core.SaveLayout;

namespace Ersm.Core;

public readonly record struct SliderSample(int Slot, int Value);

// A comparison can identify a candidate field. It never registers controls in the editor.
public static class AppearanceComparison
{
    public static int FindStructureIndex(string path, SliderSample baseline, SliderSample low,
        SliderSample high, SliderSample check)
    {
        SliderSample[] samples = [baseline, low, high, check];
        if (samples.Any(s => s.Slot is < 1 or > SlotCount) || samples.Select(s => s.Slot).Distinct().Count() != 4)
            throw new InvalidDataException("Choose four different slots from 01 to 10.");
        if (low.Value < 0 || high.Value > 255 || baseline.Value < low.Value || baseline.Value > high.Value
            || check.Value <= low.Value || check.Value >= high.Value || check.Value == baseline.Value)
            throw new InvalidDataException("Check the displayed range, preset and independent middle value.");

        using var file = File.OpenRead(path);
        var roster = SaveReader.ReadWithHash(path, out string hash);
        if (roster.Version != 260) throw new InvalidDataException("Expected a v260 save.");
        var bytes = SaveReader.ReadVerified(file, hash);
        var preset = V260Appearance.Build(1, 0, "Warrior").SlotData;
        Match(baseline, Read(baseline), preset);
        var min = Read(low);
        var max = Read(high);
        int offset = min.CommonPrefixLength(max);
        if (offset == min.Length) throw new InvalidDataException("The minimum and maximum faces are identical.");
        int index = offset - V260Appearance.StructureOffset;
        if (index is < 0 or >= V260Appearance.StructureSize || preset[offset] != baseline.Value
            || min[offset] != low.Value || max[offset] != high.Value)
            throw new InvalidDataException($"The values at appearance +0x{offset:X} do not identify a direct facial slider.");

        preset[offset] = (byte)low.Value;
        Match(low, min, preset);
        preset[offset] = (byte)high.Value;
        Match(high, max, preset);
        preset[offset] = (byte)check.Value;
        Match(check, Read(check), preset);
        return index;

        static void Match(SliderSample sample, ReadOnlySpan<byte> actual, ReadOnlySpan<byte> predicted)
        {
            int difference = actual.CommonPrefixLength(predicted);
            if (difference != predicted.Length)
                throw new InvalidDataException($"Slot {sample.Slot:D2} differs from the prediction at appearance +0x{difference:X}.");
        }

        ReadOnlySpan<byte> Read(SliderSample sample)
        {
            int slot = sample.Slot;
            if (roster.Slots[slot - 1].Character is not { } character
                || character.Playtime.TotalSeconds > CreationTemplate.MaxSampleSeconds)
                throw new InvalidDataException($"Slot {slot:D2} must contain a fresh character.");
            var entry = bytes.AsSpan(Entry(slot), CharacterSize);
            CharacterCopy.ValidateSlot(entry, roster.SteamId, true);
            var data = entry[16..];
            int cursor = CreationComparison.PlayerOffset(data);
            var player = data[cursor..];
            if ((player[0xB6], player[0xB7], player[0xBA], player[0xBB]) != (1, 0, 0, 0))
                throw new InvalidDataException($"Expected a Type A Vagabond with default voice and no keepsake in slot {slot:D2}.");
            // Build the complete profile from the observed face before trusting either copy.
            CreationComparison.CheckBlocks(data, bytes.AsSpan(Profile(slot), ProfileSize), StartCheck.World,
                creationOwner: roster.SteamId);
            return data.Slice(CreationComparison.FaceOffset(data, cursor) - V260Appearance.MarkerSize, V260Appearance.Size);
        }
    }
}
