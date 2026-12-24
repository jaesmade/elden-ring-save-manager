using Ersm.Core;

bool keepsakes = args is ["--keepsakes", _];
bool looks = args is ["--looks", _, _, _, _, _];
bool verify = args is ["--verify-start", _, _, ..];
int? faceModel = null;
string preset = "Warrior";
string? age = null;
if (verify && args is [.., "--appearance", var name, var label] && args.Length >= 6)
{
    preset = name;
    age = label;
    args = args[..^3];
}
else if (verify && args is [.., "--appearance", var input] && args.Length >= 5)
{
    if (int.TryParse(input, out int model)) faceModel = model;
    else age = input;
    args = args[..^2];
}
StartCheck? check = args switch
{
    ["--verify-start", _, _] => StartCheck.Profile,
    ["--verify-start", _, _, "--inventory"] => StartCheck.Inventory,
    ["--verify-start", _, _, "--history"] => StartCheck.History,
    ["--verify-start", _, _, "--world"] => StartCheck.World,
    _ => null
};
bool compare = args is [not ("--verify-start" or "--keepsakes" or "--looks"), _, _]
    or [not ("--verify-start" or "--keepsakes" or "--looks"), _, _, "--variants" or "--roster"];
int slot = 0;
if (!keepsakes && !looks && ((check == null && !compare) || !int.TryParse(args[2], out slot)))
{
    Console.Error.WriteLine("Usage: Ersm.CompareCreation <first.sl2> <second.sl2> <slot 1-10> [--variants|--roster]");
    Console.Error.WriteLine("       Ersm.CompareCreation --keepsakes <fresh.sl2>");
    Console.Error.WriteLine("       Ersm.CompareCreation --looks <fresh.sl2> <defaultSlot=value> <minSlot=value> <maxSlot=value> <checkSlot=value>");
    Console.Error.WriteLine("       Ersm.CompareCreation --verify-start <fresh.sl2> <slot 1-10> [--inventory|--history|--world] [--appearance [preset] <age> | --appearance <model>]");
    Console.Error.WriteLine("       Warrior (default), Truth-Seeker and Aristocrat support Young, Mature and Aged for both body types.");
    return 1;
}

try
{
    if (looks)
    {
        static SliderSample Parse(string pair) => pair.Split('=') is [var number, var text]
            && int.TryParse(number, out int index) && int.TryParse(text, out int value)
            ? new(index, value) : throw new InvalidDataException("Use slot=value for each capture.");

        int index = AppearanceComparison.FindStructureIndex(args[1], Parse(args[2]), Parse(args[3]), Parse(args[4]), Parse(args[5]));
        Console.WriteLine($"Structure[{index}] matches all four values. Both face copies, trailer and fresh starts verified.");
        return 0;
    }
    if (keepsakes)
    {
        var rows = KeepsakeComparison.Read(args[1]);
        if (rows.Count == 0) throw new InvalidDataException("No fresh starts found.");
        foreach (var row in rows)
        {
            string candidates = row.Items.Count == 0 ? "none" : string.Join(", ", row.Items.Select(item =>
                $"0x{item.Handle:X8} x{item.Quantity} order={item.Order} history={item.InHistory}"));
            Console.WriteLine($"Slot {row.Slot:D2} {row.Name} class={row.ClassId} code={row.Code} candidates={candidates}");
        }
        return 0;
    }
    if (check is StartCheck level)
    {
        byte id = age == null
            ? CreationComparison.VerifyStart(args[1], slot, level, faceModel)
            : CreationComparison.VerifyPreset(args[1], slot, level, preset, age);
        Console.WriteLine($"Slot {slot:D2}, class ID {id}. Player data, equipped IDs and profile match.");
        if (age != null) Console.WriteLine($"Generated {age} {preset} appearance matches the slot and profile.");
        if (faceModel.HasValue) Console.WriteLine($"Generated face model {faceModel} matches the slot and profile.");
        if (level >= StartCheck.Inventory) Console.WriteLine("Item table, equipment links, starting inventory and storage match.");
        if (level >= StartCheck.History) Console.WriteLine("Gestures, starting region and active item history match.");
        if (level == StartCheck.World) Console.WriteLine("Tutorials, event flags, area blocks and offline data including seven unlit Sites of Grace match. Spawn, weather and clock are within observed limits.");
        return 0;
    }
    if (args is [_, _, _, "--roster"])
    {
        int changed = CreationComparison.VerifyRoster(args[0], args[1], slot);
        Console.WriteLine($"Slot {slot:D2} was added. Its starting profile and slot index match. All other slots are unchanged.");
        Console.WriteLine($"Changed global bytes after the profile table, outside this check: {changed}");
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
