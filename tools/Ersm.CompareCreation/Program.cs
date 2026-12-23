using Ersm.Core;

int? faceModel = args is ["--verify-start", _, _, "--appearance", var input] && int.TryParse(input, out int model)
    ? model : null;
bool verify = faceModel.HasValue || args is ["--verify-start", _, _] or ["--verify-start", _, _, "--inventory" or "--history"];
bool compare = args is [not "--verify-start", _, _] or [not "--verify-start", _, _, "--variants"];
if ((!verify && !compare) || !int.TryParse(args[2], out int slot))
{
    Console.Error.WriteLine("Usage: Ersm.CompareCreation <first.sl2> <second.sl2> <slot 1-10> [--variants]");
    Console.Error.WriteLine("       Ersm.CompareCreation --verify-start <fresh.sl2> <slot 1-10> [--inventory|--history]");
    Console.Error.WriteLine("       Ersm.CompareCreation --verify-start <fresh.sl2> <slot 1-10> --appearance <model>");
    return 1;
}

try
{
    if (verify)
    {
        bool inventory = args.Length == 4;
        bool history = inventory && args[3] == "--history";
        byte id = CreationComparison.VerifyStart(args[1], slot, inventory, history, faceModel);
        Console.WriteLine($"Slot {slot:D2}, class ID {id}. Player data, equipped IDs and profile match.");
        if (faceModel.HasValue) Console.WriteLine($"Generated face model {faceModel} matches the slot and profile.");
        if (inventory) Console.WriteLine("Item table, equipment links, starting inventory and storage match.");
        if (history) Console.WriteLine("Gestures, starting region and active item history match.");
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
