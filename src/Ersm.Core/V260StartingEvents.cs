namespace Ersm.Core;

// Storage positions within the v260 event block. These are not game flag IDs.
internal static class V260StartingEvents
{
    internal const int Size = 0x1BF99F + 1; // includes a zero terminator
    internal readonly record struct Variant(int Choice, bool Flag950, bool PairedFlags);

    // The same choice can occur with different flags. Only generate complete
    // combinations seen in fresh captures, regardless of slot, body or age.
    private static readonly Variant[] Observed =
    [
        new(9800, true, false), new(9800, true, true),
        new(9801, true, false),
        new(9802, false, false), new(9802, true, true),
        new(9803, false, false), new(9803, true, false), new(9803, true, true),
        new(9804, false, false), new(9804, true, false), new(9804, true, true),
        new(9805, true, false), new(9805, true, true),
        new(9806, true, false), new(9806, true, true),
        new(9807, true, false),
        new(9808, true, false), new(9808, true, true)
    ];

    internal static Variant ReadVariant(ReadOnlySpan<byte> events)
    {
        int choice = -1;
        for (int bit = 9800; bit <= 9809; bit++)
        {
            if (!IsSet(events, bit)) continue;
            if (choice != -1) throw new InvalidDataException("Multiple starting event variants are set.");
            choice = bit;
        }
        bool paired = IsSet(events, 11076792);
        if (paired != IsSet(events, 11084200))
            throw new InvalidDataException("Inconsistent starting event flags.");
        return new(choice, IsSet(events, 950), paired);

        static bool IsSet(ReadOnlySpan<byte> data, int bit) => (data[bit / 8] & (0x80 >> (bit % 8))) != 0;
    }

    internal static void Initialize(Span<byte> events, Variant variant, byte gift = 0, byte classId = 0)
    {
        // Additional combinations observed only on specific starts.
        bool captured = (classId, gift, variant) is
            (0, 2, (9800, false, false)) or (0, 5, (9801, true, true)) or (0, 6, (9806, false, false))
            or (0, 7, (9807, false, false)) or (0, 9, (9809, true, false))
            or (4, 0, (9806, false, false)) or (5, 0, (9807, false, false)) or (11, 0, (9802, true, false));
        if (events.Length != Size || (!Observed.Contains(variant) && !captured))
            throw new InvalidDataException("Unsupported starting event data.");
        events.Clear();
        if (gift == V260Keepsake.CrackedPot)
        {
            Set(events, 1, 460);
            Set(events, 9, 560, 561);
            Set(events, 16, 150, 170, 180);
        }
        Set(events, 0, 50, 100, 160, 180, 200, 532, 551, 571, 700, 701, 705, 707, 710, 720,
            730, 740, 750, 780, 810, 980);
        if (variant.Flag950) Set(events, 0, 950);
        Set(events, 1, 400, 401, 402, 403, 700);
        Set(events, 2, 0, 30, 100);
        Set(events, 3, 41, 58, 100, 105, 160, 165, 179, 180, 185, 220, 225, 260, 265, 280, 285,
            299, 360, 365, 380, 385, 400, 405, 420, 425, 440, 445, 460, 465, 480, 485, 499,
            540, 545, 559, 560, 565, 580, 585, 600, 605, 620, 626, 640, 645, 660, 665, 680,
            685, 700, 705, 720, 725, 740, 745, 760, 765, 780, 785, 800, 805, 820, 825, 840,
            845, 859, 860, 865, 880, 885, 900, 905, 940, 945, 959, 960, 965);
        Set(events, 4, 40, 45, 60, 65, 100, 105, 119, 120, 125, 140, 145, 160, 165, 180, 185,
            200, 205, 220, 225, 240, 245, 260, 265, 280, 285, 300, 305, 320, 325, 340, 345,
            360, 365, 380, 385, 400, 405, 420, 425, 440, 445, 460, 465, 480, 485, 500, 505,
            519, 560, 565, 600, 608, 612, 613, 614, 615, 616, 617, 620, 621, 622, 623, 624,
            625, 626, 627, 700, 705, 720, 725, 730, 735, 739, 740, 745, 750, 755, 760, 765,
            770, 775, 780, 785, 790, 795, 800, 805, 810, 845, 846, 847, 849, 851, 853, 859,
            890, 892, 908, 931, 932);
        Set(events, 6, 1, 700, 901, 905, 906, 907, 908, 909, 910, 950, 951, 952, 953);
        events.Slice(6800 / 8, 4).Fill(0xFF);
        Set(events, 9, 360, variant.Choice - 9000);
        Set(events, 10, 800, 806, 807, 811, 812, 813, 814, 815, 820, 827, 831, 834, 849, 862);
        Set(events, 12, 0);
        Set(events, 15, 600);
        Set(events, 80, 357);
        Set(events, 111, 580);
        Set(events, 112, 0, 10, 20, 30, 40, 50, 60, 90, 100, 110, 120, 130, 140, 150, 160,
            170, 180, 190, 200, 210, 220, 230);
        Set(events, 580, 300);
        Set(events, 1546, 733);
        Set(events, 3121, 349);
        Set(events, 4178, 270);
        Set(events, 7517, 209, 259);
        Set(events, 7930, 201);
        Set(events, 11061, 980);
        Set(events, 11067, 515, 516, 519);
        Set(events, 11069, 423, 424, 425, 426, 480, 510, 580, 690, 849, 889);
        Set(events, 11070, 745);
        Set(events, 11072, 10, 11, 27, 67);
        Set(events, 11073, 452);
        Set(events, 11075, 514, 614);
        Set(events, 11076, 20, 790, 791);
        Set(events, 11078, 849);
        if (variant.PairedFlags)
        {
            Set(events, 11076, 792);
            Set(events, 11084, 200);
        }
        Set(events, 11336, 464);
        Set(events, 12065, 219);
        Set(events, 12434, 253);
    }

    private static void Set(Span<byte> events, int block, params ReadOnlySpan<int> offsets)
    {
        foreach (int offset in offsets)
            events[block * 125 + offset / 8] |= (byte)(0x80 >> (offset % 8));
    }
}
