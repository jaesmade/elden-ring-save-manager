namespace Ersm.Core;

// The option code, inventory handle and acquisition history ID are different
// representations of the same selection. Class support stays in the start catalogue.
internal sealed record V260Keepsake(string Name, uint Handle, uint Quantity, uint HistoryId)
{
    private static readonly V260Keepsake None = new("None", 0, 0, 0);
    private static readonly V260Keepsake GoldenSeed = new("Golden Seed", 0xB000271A, 1, 0x4000271A);

    internal static V260Keepsake FromCode(byte code) => code switch
    {
        0 => None,
        3 => GoldenSeed,
        _ => throw new InvalidDataException($"Unverified starting keepsake code {code}.")
    };
}
