namespace Ersm.Core;

public sealed class SwapPreview
{
    public string Destination { get; }
    public string Before { get; }
    public ulong SteamId { get; }
    public SaveSlot First { get; }
    public SaveSlot Second { get; }
    public SaveSlot FirstAfter => new(First.Number, Second.Character);
    public SaveSlot SecondAfter => new(Second.Number, First.Character);

    public SwapPreview(string destination, SaveRoster current, string before, int first, int second)
    {
        if (current.Version != 260 || first == second || first is < 1 or > SaveLayout.SlotCount
            || second is < 1 or > SaveLayout.SlotCount)
            throw new InvalidDataException("Choose two different slots in a version 260 save.");
        Destination = destination;
        Before = before;
        SteamId = current.SteamId;
        First = current.Slots[first - 1];
        Second = current.Slots[second - 1];
        if (First.Number != first || Second.Number != second || First.Character == null && Second.Character == null)
            throw new InvalidDataException("Select at least one occupied character slot.");
    }
}

public sealed partial class BackupStore
{
    public void ExportSwap(SwapPreview preview, string output, bool confirmed) =>
        ExportSwap(preview, output, confirmed, GameProcess.Check);

    internal void ExportSwap(SwapPreview preview, string output, bool confirmed, Func<GameState> game) =>
        Swap(preview, confirmed, game, NewExportPath(output));

    internal void ReplaceSwapDisposable(SwapPreview preview, bool confirmed, Func<GameState> game) =>
        Swap(preview, confirmed, game, null);

    private void Swap(SwapPreview preview, bool confirmed, Func<GameState> game, string? export)
    {
        if (!confirmed || preview.Destination != _profile.FilePath || preview.SteamId != SteamId)
            throw new InvalidDataException("Confirm this swap for the selected Steam save.");
        WriteVerified(new SwapChange(preview), preview.Before, game, export: export);
    }
}
