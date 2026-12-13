using Ersm.Core;

if (args.Length != 3 || !int.TryParse(args[2], out int slot))
{
    Console.Error.WriteLine("Usage: Ersm.CompareDeletion <before.sl2> <after.sl2> <slot 1-10>");
    return 1;
}

try
{
    var report = DeletionComparison.Compare(args[0], args[1], slot);
    Console.WriteLine($"Slot {slot:D2}   ·   Active flag 1 → 0   ·   Last character: {report.LastCharacter}");
    Console.WriteLine("Both saves passed checksum verification. Loading and slot reuse still require in-game checks.");
    Print("Character data", report.EntryData);
    Print("Character checksum", report.EntryChecksum);
    Print("Load-screen profile", report.LoadProfile);
    Print("Global checksum", report.GlobalChecksum);
    if (report.FirstOtherOffset is int offset)
    {
        Console.Error.WriteLine($"Other bytes changed: {report.OtherChangedBytes}, starting at 0x{offset:X}. Investigate separately.");
        return 2;
    }
    Console.WriteLine("All other bytes match.");
    return 0;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

static void Print(string name, RegionDifference diff)
{
    string change = diff.ChangedBytes == 0 ? "unchanged"
        : $"bytes changed: {diff.ChangedBytes}, first 0x{diff.FirstOffset:X}, last 0x{diff.LastOffset:X}";
    Console.WriteLine($"{name}: {change}. All zero after: {diff.AllZeroAfter}");
}
