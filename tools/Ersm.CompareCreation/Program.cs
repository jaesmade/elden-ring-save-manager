using Ersm.Core;

if (args.Length is < 3 or > 4 || !int.TryParse(args[2], out int slot)
    || (args.Length == 4 && args[3] != "--variants"))
{
    Console.Error.WriteLine("Usage: Ersm.CompareCreation <first.sl2> <second.sl2> <slot 1-10> [--variants]");
    return 1;
}

try
{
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
