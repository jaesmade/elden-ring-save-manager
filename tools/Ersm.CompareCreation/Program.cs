using Ersm.Core;

bool verify = args is ["--verify-start", _, _, ..];
int? faceModel = null;
if (verify && args is [.., "--appearance", var input] && args.Length >= 5)
{
    faceModel = int.TryParse(input, out int model) ? model : V260Appearance.WarriorFaceModel(input);
    if (faceModel.HasValue) args = args[..^2];
}
StartCheck? check = args switch
{
    ["--verify-start", _, _] => StartCheck.Profile,
    ["--verify-start", _, _, "--inventory"] => StartCheck.Inventory,
    ["--verify-start", _, _, "--history"] => StartCheck.History,
    ["--verify-start", _, _, "--world"] => StartCheck.World,
    _ => null
};
bool compare = args is [not "--verify-start", _, _] or [not "--verify-start", _, _, "--variants"];
if ((check == null && !compare) || !int.TryParse(args[2], out int slot))
{
    Console.Error.WriteLine("Usage: Ersm.CompareCreation <first.sl2> <second.sl2> <slot 1-10> [--variants]");
    Console.Error.WriteLine("       Ersm.CompareCreation --verify-start <fresh.sl2> <slot 1-10> [--inventory|--history|--world] [--appearance <Young|Mature|Aged|0|1|2>]");
    return 1;
}

try
{
    if (check is StartCheck level)
    {
        byte id = CreationComparison.VerifyStart(args[1], slot, level, faceModel);
        Console.WriteLine($"Slot {slot:D2}, class ID {id}. Player data, equipped IDs and profile match.");
        if (faceModel.HasValue) Console.WriteLine($"Generated face model {faceModel} matches the slot and profile.");
        if (level >= StartCheck.Inventory) Console.WriteLine("Item table, equipment links, starting inventory and storage match.");
        if (level >= StartCheck.History) Console.WriteLine("Gestures, starting region and active item history match.");
        if (level == StartCheck.World) Console.WriteLine("Tutorials, event flags, area blocks and offline data including seven unlit Sites of Grace match. Spawn, weather and clock are within observed limits.");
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
