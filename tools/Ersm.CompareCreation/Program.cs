using Ersm.Core;

bool inventory = args is ["--verify-start", _, _, "--inventory"];
bool verify = inventory || args is ["--verify-start", _, _];
if (args.Length is < 3 or > 4 || !int.TryParse(args[2], out int slot)
    || (!verify && (args[0] == "--verify-start" || (args.Length == 4 && args[3] != "--variants"))))
{
    Console.Error.WriteLine("Usage: Ersm.CompareCreation <first.sl2> <second.sl2> <slot 1-10> [--variants]");
    Console.Error.WriteLine("       Ersm.CompareCreation --verify-start <fresh.sl2> <slot 1-10> [--inventory]");
    return 1;
}

try
{
    if (verify)
    {
        byte id = CreationComparison.VerifyStart(args[1], slot, inventory);
        Console.WriteLine($"Slot {slot:D2}, class ID {id}. Player data, equipped IDs and profile match.");
        if (inventory) Console.WriteLine("Item table, equipment links and starting inventory match.");
        return 0;
    }
    int other = 0;
    Console.WriteLine("Region,AbsoluteOffset,Length");
    foreach (var range in CreationComparison.Compare(args[0], args[1], slot, args.Length == 4))
    {
        Console.WriteLine($"{range.Region},0x{range.Offset:X},{range.Length}");
        if (range.Region == "Other") other += range.Length;
    }
    Console.Error.WriteLine($"Changed bytes outside slot and checksums: {other}");
    return other == 0 ? 0 : 2;
}
catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
