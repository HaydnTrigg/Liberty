using System.Collections.Immutable;

namespace Liberty.Game.Content;

public static class StoryStates
{
    public const int End = 42;
    public static readonly ImmutableArray<NamedValue> Names =
    [
        new NamedValue { Name = "base_0_rank", Value = 0 },
        new NamedValue { Name = "mission_01a_loaded", Value = 1 },
        new NamedValue { Name = "mission_01a_accepted", Value = 2 },
        new NamedValue { Name = "mission_01b_loaded", Value = 3 },
        new NamedValue { Name = "mission_01b_accepted", Value = 4 },
        new NamedValue { Name = "freetime_01_02", Value = 5 },
        new NamedValue { Name = "mission_02_loaded", Value = 7 },
        new NamedValue { Name = "mission_02_accepted", Value = 8 },
        new NamedValue { Name = "freetime_02_03", Value = 9 },
        new NamedValue { Name = "mission_03_loaded", Value = 10 },
        new NamedValue { Name = "mission_03_accepted", Value = 11 },
        new NamedValue { Name = "freetime_03_04", Value = 12 },
        new NamedValue { Name = "mission_04_loaded", Value = 13 },
        new NamedValue { Name = "mission_04_accepted", Value = 14 },
        new NamedValue { Name = "freetime_04_05", Value = 15 },
        new NamedValue { Name = "mission_05_loaded", Value = 16 },
        new NamedValue { Name = "mission_05_accepted", Value = 17 },
        new NamedValue { Name = "freetime_05_06", Value = 18 },
        new NamedValue { Name = "mission_06_loaded", Value = 19 },
        new NamedValue { Name = "mission_06_accepted", Value = 20 },
        new NamedValue { Name = "freetime_06_07", Value = 21 },
        new NamedValue { Name = "mission_07_loaded", Value = 22 },
        new NamedValue { Name = "mission_07_accepted", Value = 23 },
        new NamedValue { Name = "freetime_07_08", Value = 24 },
        new NamedValue { Name = "mission_08_loaded", Value = 25 },
        new NamedValue { Name = "mission_08_accepted", Value = 26 },
        new NamedValue { Name = "freetime_08_09", Value = 27 },
        new NamedValue { Name = "mission_09_loaded", Value = 28 },
        new NamedValue { Name = "mission_09_accepted", Value = 29 },
        new NamedValue { Name = "freetime_09_10", Value = 30 },
        new NamedValue { Name = "mission_10_loaded", Value = 31 },
        new NamedValue { Name = "mission_10_accepted", Value = 32 },
        new NamedValue { Name = "freetime_10_11", Value = 33 },
        new NamedValue { Name = "mission_11_loaded", Value = 34 },
        new NamedValue { Name = "mission_11_accepted", Value = 35 },
        new NamedValue { Name = "freetime_11_12", Value = 36 },
        new NamedValue { Name = "mission_12_loaded", Value = 37 },
        new NamedValue { Name = "mission_12_accepted", Value = 38 },
        new NamedValue { Name = "freetime_12_13", Value = 39 },
        new NamedValue { Name = "mission_13_loaded", Value = 40 },
        new NamedValue { Name = "mission_13_accepted", Value = 41 },
        new NamedValue { Name = "mission_end", Value = End },
        new NamedValue { Name = null, Value = 0 },
    ];
}
